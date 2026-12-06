#!/usr/bin/env python3
"""Migration J2 (FIFO #35, ADR-0031): copy legacy TradeJournal rows into JournalEntry (the single journal source).

Source  trade_journals  (one row per trade: 4 text fields, English emotion, rating 0-5)
Target  journal_entries (Symbol, EntryType, Title, Content, MarketContext, EmotionalState, ...)

Mapping (Ruling J / J Rev 2)
  * Symbol            = the symbol of the journal's trade (orphan trade -> skipped + logged)
  * EntryType         = PostTrade if PostTradeReview or LessonsLearned has text, else Observation. NEVER PreTrade, so FOMO
                        detection and the revenge-trading suppression (both read PreTrade) do not change.
  * Timestamp         = the journal's own CreatedAt (not the trade date); CreatedAt/UpdatedAt are kept too
  * Title             = "Nhật ký {SYMBOL} {dd/MM/yyyy}"
  * Content           = the non-empty texts under fixed headings: Lý do vào lệnh / Thiết lập kỹ thuật / Nhìn lại sau lệnh / Bài học
  * EmotionalState    = one of the 7 canonical values (same aliases as the app's JournalEmotion); an unknown value is
                        NOT dropped silently: EmotionalState stays null and "Cảm xúc (gốc): X" goes into Content
  * ConfidenceLevel   = clamp 1..10, 0 or less -> null;  Rating 0 -> null, else clamp 1..5
  * PriceAtTime/VnIndexAtTime = null
  * Dedupe            = a live, non-migrated PostTrade entry of the same TradeId absorbs the journal: non-empty existing
                        values win, empty ones are filled, text is appended once.
  * Idempotency       = tags "migrated:trade_journal" + "migrated-from:<journalId>" and a deterministic _id (uuid5 of the
                        journal id). Soft-deleted migrated entries still count as migrated (never resurrected).
  * Skipped (logged)  = deleted journal, orphan trade, deleted portfolio, journal/trade portfolio mismatch, owner mismatch,
                        plan of another user/portfolio. (Trades have no soft-delete in this schema; a trade removed from
                        the collection is an orphan.)

DRY-RUN by default: prints counts, emotion remaps, behavioural-pattern counts before/after (FOMO, PanicSell, Revenge) and the
SELL trades that will LEAVE the pending-review queue, and writes a plan file to --plan-out (required, must be outside the repo:
it holds full personal journal text). NOTE PanicSell does not filter by EntryType
(only emotion Sợ hãi/Lo lắng + a SELL within 24h after the entry's Timestamp), so migrated fearful journals CAN add PanicSell
patterns; the dry-run shows exactly how many.

Dry-run:   python <script> --env <env> --plan-out <file outside the repo>      (prod additionally needs --i-know-this-is-prod)
Writing:   python <script> --env <env> --apply --backup <new file>   (never overwrites; the backup is re-read and verified before any write)
Rollback:  python <script> --env <env> --rollback <backup file>   (deletes inserted entries, restores merged originals)
The script never touches trade_journals (the collection stays; the owner decides later).
"""
from __future__ import annotations

import argparse
import copy
import json
import re
import sys
import uuid
from dataclasses import dataclass, field
from datetime import datetime, timedelta, timezone
from pathlib import Path

POST_TRADE, OBSERVATION, PRE_TRADE, DURING_TRADE = 3, 0, 1, 2   # JournalEntryType ints (enums are stored as ints)
BUY, SELL = 0, 1                                                  # TradeType ints
MARK = "migrated:trade_journal"
MARK_FROM = "migrated-from:"
ID_NAMESPACE = uuid.UUID("5a1d0c33-7f0e-4a52-9a47-0d6a9a3c1b21")

CANONICAL = ["Tự tin", "Bình tĩnh", "Hào hứng", "Lo lắng", "Sợ hãi", "Tham lam", "FOMO"]
_ALIASES = {"confident": "Tự tin", "calm": "Bình tĩnh", "excited": "Hào hứng", "hưng phấn": "Hào hứng",
            "anxious": "Lo lắng", "fearful": "Sợ hãi", "greedy": "Tham lam"}
FOMO_EMOTIONS = {"fomo", "hào hứng", "tham lam"}
PANIC_EMOTIONS = {"sợ hãi", "lo lắng"}


def canonical_emotion(raw):
    """-> (value | None, status) with status in canonical / remapped / blank / unknown."""
    if raw is None or not str(raw).strip():
        return None, "blank"
    s = str(raw).strip()
    for c in CANONICAL:
        if s.lower() == c.lower():
            return c, "canonical"
    alias = _ALIASES.get(s.lower())
    if alias:
        return alias, "remapped"
    return None, "unknown"


def _utcnow():
    return datetime.now(timezone.utc).replace(tzinfo=None)   # BSON dates read back as naive UTC


def _txt(v) -> str:
    return (v or "").strip() if isinstance(v, str) else ""


def _num(v) -> float:
    if v is None:
        return 0.0
    if hasattr(v, "to_decimal"):
        return float(v.to_decimal())
    return float(v)


def _entry_id(journal_id) -> str:
    return str(uuid.uuid5(ID_NAMESPACE, str(journal_id)))


def _flatten(j, emotion_note):
    parts = []
    for heading, field_name in (("Lý do vào lệnh", "EntryReason"), ("Thiết lập kỹ thuật", "TechnicalSetup"),
                                ("Nhìn lại sau lệnh", "PostTradeReview"), ("Bài học", "LessonsLearned")):
        t = _txt(j.get(field_name))
        if t:
            parts.append(f"{heading}:\n{t}")
    if emotion_note:
        parts.append(f"Cảm xúc (gốc): {emotion_note}")
    return "\n\n".join(parts)


def _confidence(v):
    if v is None or v <= 0:
        return None
    return max(1, min(10, int(v)))


def _rating(v):
    if v is None or v <= 0:
        return None
    return max(1, min(5, int(v)))


@dataclass
class Plan:
    inserts: list = field(default_factory=list)
    merges: list = field(default_factory=list)      # {"before": doc, "after": doc}
    skips: list = field(default_factory=list)       # {"journalId", "reason"}
    report: dict = field(default_factory=dict)


def _tags(entry):
    return list(entry.get("Tags") or [])


def _is_marked(entry) -> bool:
    return any(t == MARK or str(t).startswith(MARK_FROM) for t in _tags(entry))


def plan_migration(journals, trades, portfolios, plans, entries) -> Plan:
    """Pure planning step. trades/portfolios/plans: dicts keyed by _id. entries: ALL existing journal_entries docs
    (including soft-deleted, so a deleted migrated entry is not resurrected)."""
    p = Plan()
    migrated_from = {t[len(MARK_FROM):] for e in entries for t in _tags(e) if str(t).startswith(MARK_FROM)}
    existing_ids = {e["_id"] for e in entries}
    # merge targets: live, never-migrated PostTrade entries, first per trade (by Timestamp)
    targets = {}
    for e in sorted(entries, key=lambda x: (x.get("Timestamp") or datetime.min, str(x["_id"]))):
        if (e.get("EntryType") == POST_TRADE and not e.get("IsDeleted") and e.get("TradeId")
                and not _is_marked(e) and e["TradeId"] not in targets):
            targets[e["TradeId"]] = e
    merged_after = {}   # entry id -> evolving doc

    remaps, unmapped, skipped = {}, {}, {}
    orphans = 0
    merge_rejected = 0

    def skip(j, reason):
        nonlocal orphans
        p.skips.append({"journalId": j["_id"], "reason": reason})
        skipped[reason] = skipped.get(reason, 0) + 1
        if reason == "orphan_trade":
            orphans += 1

    for j in sorted(journals, key=lambda x: (x.get("CreatedAt") or datetime.min, str(x["_id"]))):
        jid = str(j["_id"])
        if j.get("IsDeleted"):
            skip(j, "journal_deleted"); continue
        if jid in migrated_from or _entry_id(jid) in existing_ids:
            skip(j, "already_migrated"); continue
        t = trades.get(j.get("TradeId"))
        if t is None:
            skip(j, "orphan_trade"); continue
        pf = portfolios.get(t["PortfolioId"])
        if pf is None or pf.get("IsDeleted"):
            skip(j, "portfolio_deleted"); continue
        if j.get("PortfolioId") and j["PortfolioId"] != t["PortfolioId"]:
            skip(j, "portfolio_mismatch"); continue
        if pf["UserId"] != j["UserId"]:
            skip(j, "owner_mismatch"); continue
        plan_id = j.get("TradePlanId")
        plan_doc = plans.get(plan_id) if plan_id else None
        if plan_doc is not None and (plan_doc.get("UserId") != j["UserId"] or plan_doc.get("PortfolioId") != t["PortfolioId"]):
            skip(j, "plan_owner_mismatch"); continue

        raw_emotion = j.get("EmotionalState")
        emotion, status = canonical_emotion(raw_emotion)
        if status == "remapped":
            key = f"{str(raw_emotion).strip()}→{emotion}"
            remaps[key] = remaps.get(key, 0) + 1
        elif status == "unknown":
            unmapped[str(raw_emotion).strip()] = unmapped.get(str(raw_emotion).strip(), 0) + 1
        content = _flatten(j, str(raw_emotion).strip() if status == "unknown" else None)
        has_review = bool(_txt(j.get("PostTradeReview")) or _txt(j.get("LessonsLearned")))
        created = j.get("CreatedAt") or _utcnow()
        markers = [MARK, MARK_FROM + jid]
        conf, rating, ctx = _confidence(j.get("ConfidenceLevel")), _rating(j.get("Rating")), (_txt(j.get("MarketContext")) or None)

        target = targets.get(j.get("TradeId"))
        if target is not None and not (target.get("UserId") == j["UserId"]
                                       and (not target.get("PortfolioId") or target["PortfolioId"] == t["PortfolioId"])):
            merge_rejected += 1     # another user's / portfolio's entry is never touched; fall through to a fresh insert
            target = None
        if target is not None:
            before = target
            after = merged_after.get(target["_id"]) or copy.deepcopy(target)
            sep = "--- Chuyển từ nhật ký giao dịch cũ ---"
            after["Content"] = ((after.get("Content") or "").rstrip() + "\n\n" + sep + "\n" + content).strip()
            if not after.get("EmotionalState") and emotion:
                after["EmotionalState"] = emotion
            if after.get("ConfidenceLevel") in (None, 0) and conf:
                after["ConfidenceLevel"] = conf
            if not after.get("Rating") and rating:
                after["Rating"] = rating
            if not (after.get("MarketContext") or "").strip() and ctx:
                after["MarketContext"] = ctx
            after["Tags"] = _tags(after) + [m for m in markers if m not in _tags(after) or m.startswith(MARK_FROM)]
            after["Tags"] = list(dict.fromkeys(after["Tags"]))
            after["UpdatedAt"] = _utcnow()
            if target["_id"] not in merged_after:
                p.merges.append({"before": before, "after": after})
            else:
                for m in p.merges:
                    if m["after"]["_id"] == target["_id"]:
                        m["after"] = after
            merged_after[target["_id"]] = after
            continue

        symbol = str(t["Symbol"]).strip().upper()
        p.inserts.append({
            "_id": _entry_id(jid), "UserId": j["UserId"], "Symbol": symbol, "PortfolioId": t["PortfolioId"],
            "TradeId": j["TradeId"], "TradePlanId": plan_id if plan_doc is not None else None,
            "EntryType": POST_TRADE if has_review else OBSERVATION,
            "Title": f"Nhật ký {symbol} {created.strftime('%d/%m/%Y')}", "Content": content, "MarketContext": ctx,
            "EmotionalState": emotion, "ConfidenceLevel": conf, "PriceAtTime": None, "VnIndexAtTime": None,
            "Timestamp": created, "Tags": list(dict.fromkeys(_tags(j) + markers)), "Rating": rating,
            "IsDeleted": False, "CreatedAt": created, "UpdatedAt": j.get("UpdatedAt") or created,
        })

    after_entries = [e for e in entries if e["_id"] not in merged_after] + list(merged_after.values()) + p.inserts
    before_patterns = simulate_patterns(entries, trades, portfolios)
    after_patterns = simulate_patterns(after_entries, trades, portfolios)
    reviewed_before = {e["TradeId"] for e in entries if e.get("EntryType") == POST_TRADE and not e.get("IsDeleted") and e.get("TradeId")}
    leaving = []
    for e in p.inserts:
        t = trades[e["TradeId"]]
        if e["EntryType"] == POST_TRADE and t.get("TradeType") == SELL and e["TradeId"] not in reviewed_before:
            if all(x["tradeId"] != e["TradeId"] for x in leaving):
                leaving.append({"tradeId": e["TradeId"], "symbol": e["Symbol"], "userId": e["UserId"],
                                "tradeDate": str(t.get("TradeDate"))})
    p.report = {
        "total": len(journals), "to_insert": len(p.inserts), "to_merge": len(p.merges), "orphans": orphans,
        "skipped": skipped, "merge_targets_rejected": merge_rejected, "emotion_remaps": remaps, "emotion_unmapped": unmapped,
        "by_type": {"PostTrade": sum(1 for e in p.inserts if e["EntryType"] == POST_TRADE),
                    "Observation": sum(1 for e in p.inserts if e["EntryType"] == OBSERVATION)},
        "patterns_before": before_patterns, "patterns_after": after_patterns,
        "leaving_pending_review": leaving,
    }
    return p


def simulate_patterns(entries, trades, portfolios):
    """Port of BehavioralAnalysisService.DetectFomoEntries / DetectPanicSells / DetectRevengeTrading, per user."""
    counts = {"FOMO": 0, "PanicSell": 0, "RevengeTrading": 0}
    by_user_trades = {}
    for t in trades.values():
        pf = portfolios.get(t["PortfolioId"])
        if pf is not None:
            by_user_trades.setdefault(pf["UserId"], []).append(t)
    users = set(by_user_trades) | {e["UserId"] for e in entries}
    for u in users:
        ts = sorted(by_user_trades.get(u, []), key=lambda t: t["TradeDate"])
        es = sorted([e for e in entries if e["UserId"] == u and not e.get("IsDeleted")], key=lambda e: e["Timestamp"])
        buys = [t for t in ts if t["TradeType"] == BUY]
        sells = [t for t in ts if t["TradeType"] == SELL]
        h24 = timedelta(hours=24)
        for e in es:
            emo = (e.get("EmotionalState") or "").strip().lower()
            if not emo:
                continue
            if emo in FOMO_EMOTIONS and e["EntryType"] in (PRE_TRADE, DURING_TRADE):
                if any(e["Timestamp"] <= t["TradeDate"] <= e["Timestamp"] + h24 for t in buys):
                    counts["FOMO"] += 1
            if emo in PANIC_EMOTIONS:   # no EntryType filter in the real code
                if any(e["Timestamp"] <= t["TradeDate"] <= e["Timestamp"] + h24 for t in sells):
                    counts["PanicSell"] += 1
        qty = avg = 0.0
        for i, t in enumerate(ts):
            q, price = _num(t.get("Quantity")), _num(t.get("Price"))
            if t["TradeType"] == BUY:
                avg = (avg * qty + price * q) / (qty + q) if qty + q > 0 else price
                qty += q
                continue
            is_loss = price < avg and qty > 0
            qty -= q
            if qty <= 0:
                qty, avg = 0.0, 0.0
            if not is_loss:
                continue
            nxt = next((x for x in ts[i + 1:] if x["TradeType"] == BUY and t["TradeDate"] <= x["TradeDate"] <= t["TradeDate"] + timedelta(hours=4)), None)
            if nxt is None:
                continue
            planned = any(e["EntryType"] == PRE_TRADE and t["TradeDate"] - timedelta(hours=1) <= e["Timestamp"] <= nxt["TradeDate"] for e in es)
            if not planned:
                counts["RevengeTrading"] += 1
    return counts


def backup_doc(plan: Plan) -> dict:
    return {"insertedIds": [e["_id"] for e in plan.inserts], "mergedOriginals": [m["before"] for m in plan.merges]}


def write_backup(path, plan: Plan) -> None:
    """Write the backup, flushed and fsynced. NEVER overwrites: an existing file (possibly a real backup of an earlier
    apply) aborts the run, so a second apply cannot replace it with an empty one."""
    import os
    from bson import json_util
    path = Path(path)
    if path.exists():
        raise SystemExit(f"Backup file already exists, refusing to overwrite it: {path.name}. Pick a new path.")
    with open(path, "x", encoding="utf-8") as fh:        # "x" = fail if it appears between the check and the open
        fh.write(json_util.dumps(backup_doc(plan), indent=2))
        fh.flush()
        os.fsync(fh.fileno())


def verify_backup(path, plan: Plan) -> None:
    """Re-read the backup from disk and compare it with the plan (ids and field counts). Exit on any mismatch so that
    apply_plan is never reached with a backup that cannot restore."""
    from bson import json_util
    got = json_util.loads(Path(path).read_text(encoding="utf-8"))
    want = backup_doc(plan)
    if got.get("insertedIds") != want["insertedIds"]:
        raise SystemExit("Backup verification failed: insertedIds differ from the plan. Nothing was written.")
    g, w = got.get("mergedOriginals", []), want["mergedOriginals"]
    if len(g) != len(w) or any(x.get("_id") != y["_id"] or len(x) != len(y) for x, y in zip(g, w)):
        raise SystemExit("Backup verification failed: mergedOriginals differ from the plan. Nothing was written.")


def apply_plan(db, plan: Plan) -> dict:
    """Pre-checks that none of the ids to insert exists yet (RuntimeError before any write), then inserts and replaces
    the merged docs by _id. Returns the backup document. Callers write + verify the backup file BEFORE calling this."""
    coll = db["journal_entries"]
    ids = [e["_id"] for e in plan.inserts]
    if ids and list(coll.find({"_id": {"$in": ids}})):
        raise RuntimeError("Refusing to apply: at least one entry to insert already exists (plan is stale?). Nothing written.")
    if plan.inserts:
        coll.insert_many(plan.inserts)
    for m in plan.merges:
        coll.replace_one({"_id": m["after"]["_id"]}, m["after"])
    return backup_doc(plan)


def rollback(db, backup: dict) -> None:
    coll = db["journal_entries"]
    if backup["insertedIds"]:
        coll.delete_many({"_id": {"$in": backup["insertedIds"]}})
    for doc in backup["mergedOriginals"]:
        coll.replace_one({"_id": doc["_id"]}, doc)


def parse_args(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--env", required=True, choices=["dev", "test", "prod"])
    ap.add_argument("--i-know-this-is-prod", action="store_true", dest="prod_ok")
    ap.add_argument("--apply", action="store_true", help="perform the write (default: dry-run)")
    ap.add_argument("--backup", help="file the backup is written to before --apply (required with --apply)")
    ap.add_argument("--rollback", help="backup file to roll back")
    ap.add_argument("--plan-out", help="dry-run only: file for the plan JSON; REQUIRED and must be outside the repo "
                                       "(it holds full personal journal text)")
    a = ap.parse_args(argv)
    if a.env == "prod" and not a.prod_ok:
        raise SystemExit("Refusing prod without --i-know-this-is-prod.")
    if not a.apply and not a.rollback:
        if not a.plan_out:
            raise SystemExit("Dry-run needs --plan-out <file outside the repo> (the plan holds personal journal text).")
        repo = Path(__file__).resolve().parents[2]
        out = Path(a.plan_out).resolve()
        if out == repo or repo in out.parents:
            raise SystemExit("--plan-out is inside the repo working tree; choose a path outside it.")
    if a.apply and not a.backup:
        raise SystemExit("--apply needs --backup <file> (written before the first write; also the rollback input).")
    return a


def _json_default(o):
    if isinstance(o, datetime):
        return o.isoformat() + "Z"
    if hasattr(o, "to_decimal"):
        return str(o.to_decimal())
    return str(o)


def main(argv=None, db_factory=None) -> None:
    a = parse_args(argv)
    if db_factory is not None:
        db, dbname = db_factory(a), "(injected)"
        return _run(a, db, dbname)
    from pymongo import MongoClient   # imported here so the unit tests need no DB driver
    import importlib.util
    dbq = Path(__file__).resolve().parents[1] / "db-query" / "db_query.py"
    spec = importlib.util.spec_from_file_location("db_query", dbq)
    mod = importlib.util.module_from_spec(spec); spec.loader.exec_module(mod)
    uri, dbname = mod.load_env_config(a.env)
    db = MongoClient(uri)[dbname]
    _run(a, db, dbname)


def _run(a, db, dbname) -> None:
    if a.rollback:
        from bson import json_util
        backup = json_util.loads(Path(a.rollback).read_text(encoding="utf-8"))
        rollback(db, backup)
        print(f"[{a.env}] rolled back: removed {len(backup['insertedIds'])}, restored {len(backup['mergedOriginals'])}")
        return

    journals = list(db["trade_journals"].find({}))
    trades = {t["_id"]: t for t in db["trades"].find({})}
    portfolios = {x["_id"]: x for x in db["portfolios"].find({})}
    plans = {x["_id"]: x for x in db["trade_plans"].find({})}
    entries = list(db["journal_entries"].find({}))
    p = plan_migration(journals, trades, portfolios, plans, entries)

    r = p.report
    print(f"[{a.env}] {dbname}: {r['total']} trade_journals -> insert {r['to_insert']} "
          f"(PostTrade {r['by_type']['PostTrade']}, Observation {r['by_type']['Observation']}), merge {r['to_merge']}, "
          f"orphans {r['orphans']}, skipped {r['skipped']}")
    print(f"emotion remaps: {r['emotion_remaps']}   unmapped (kept as text): {r['emotion_unmapped']}")
    print(f"behavioural patterns before: {r['patterns_before']}  after: {r['patterns_after']}")
    print(f"SELL trades leaving the pending-review queue: {len(r['leaving_pending_review'])}")
    for x in r["leaving_pending_review"]:
        print(f"  {x['symbol']:>6} {x['tradeId']} {x['tradeDate']}")

    if not a.apply:
        out = Path(a.plan_out)
        out.write_text(json.dumps({"report": r, "skips": p.skips, "inserts": p.inserts, "merges": [m["after"] for m in p.merges]},
                                  indent=2, ensure_ascii=False, default=_json_default), encoding="utf-8")
        print(f"\nDRY-RUN — nothing written. Plan: {out}")
        print("WARNING: the plan file contains personal journal text; keep it outside the repo and delete it when done.")
        return

    write_backup(a.backup, p)
    verify_backup(a.backup, p)
    apply_plan(db, p)
    after = db["journal_entries"].count_documents({"Tags": MARK})
    print(f"\nAPPLIED. backup: {a.backup}. entries tagged {MARK}: {after} (expected >= {len(p.inserts)})")


if __name__ == "__main__":
    main()
