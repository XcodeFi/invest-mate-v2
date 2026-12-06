"""Tests cho 2026-12-06-tradejournal-to-journalentry.py (J2 của FIFO #35, ADR-0031).

Chạy:  python -m unittest discover -s scripts/migrations/tests -v
Không cần MongoDB: phần lập kế hoạch là hàm thuần trên dict; apply/rollback chạy trên DB giả trong bộ nhớ.
"""
import importlib.util
import sys
import unittest
from datetime import datetime, timedelta
from pathlib import Path

_SCRIPT = Path(__file__).resolve().parents[1] / "2026-12-06-tradejournal-to-journalentry.py"
_spec = importlib.util.spec_from_file_location("j2", _SCRIPT)
j2 = importlib.util.module_from_spec(_spec)
sys.modules["j2"] = j2   # dataclass needs the module registered
_spec.loader.exec_module(j2)

T0 = datetime(2026, 8, 15, 10, 0, 0)

POST_TRADE, OBSERVATION, PRE_TRADE, DURING_TRADE = 3, 0, 1, 2
BUY, SELL = 0, 1


def journal(id="j1", trade="t1", user="u1", pf="pf1", plan=None, reason="", ctx="", setup="", emotion="Calm",
            conf=5, review="", lessons="", rating=0, tags=None, created=T0, deleted=False):
    return {"_id": id, "TradeId": trade, "UserId": user, "PortfolioId": pf, "TradePlanId": plan,
            "EntryReason": reason, "MarketContext": ctx, "TechnicalSetup": setup, "EmotionalState": emotion,
            "ConfidenceLevel": conf, "PostTradeReview": review, "LessonsLearned": lessons, "Rating": rating,
            "Tags": tags or [], "IsDeleted": deleted, "CreatedAt": created, "UpdatedAt": created}


def trade(id="t1", pf="pf1", symbol="fpt", kind=BUY, at=T0):
    return {"_id": id, "PortfolioId": pf, "Symbol": symbol, "TradeType": kind, "TradeDate": at}


def entry(id="e1", user="u1", symbol="FPT", etype=OBSERVATION, trade_id=None, emotion=None, ts=T0, content="",
          tags=None, deleted=False, conf=None, rating=None, ctx=None):
    return {"_id": id, "UserId": user, "Symbol": symbol, "EntryType": etype, "TradeId": trade_id,
            "EmotionalState": emotion, "Timestamp": ts, "Content": content, "Title": "t", "Tags": tags or [],
            "IsDeleted": deleted, "ConfidenceLevel": conf, "Rating": rating, "MarketContext": ctx,
            "CreatedAt": ts, "UpdatedAt": ts}


PF = {"pf1": {"_id": "pf1", "UserId": "u1", "IsDeleted": False}}
BASE_TRADES = {"t1": trade()}


def plan(journals, trades=None, portfolios=None, plans=None, entries=None):
    return j2.plan_migration(journals, trades or BASE_TRADES, portfolios or PF, plans or {}, entries or [])


class EmotionTests(unittest.TestCase):
    def test_aliases_map_to_the_seven_canonical_values(self):
        cases = {"Confident": "Tự tin", "Calm": "Bình tĩnh", "Excited": "Hào hứng", "Hưng phấn": "Hào hứng",
                 "Anxious": "Lo lắng", "Fearful": "Sợ hãi", "Greedy": "Tham lam", "FOMO": "FOMO",
                 " fearful ": "Sợ hãi", "Sợ hãi": "Sợ hãi"}
        for raw, want in cases.items():
            self.assertEqual(j2.canonical_emotion(raw)[0], want, raw)

    def test_blank_is_none_and_unknown_is_flagged(self):
        self.assertEqual(j2.canonical_emotion("  "), (None, "blank"))
        self.assertEqual(j2.canonical_emotion(None), (None, "blank"))
        self.assertEqual(j2.canonical_emotion("Neutral"), (None, "unknown"))


class MappingTests(unittest.TestCase):
    def one(self, **kw):
        p = plan([journal(**kw)])
        self.assertEqual(len(p.inserts), 1, p.skips)
        return p.inserts[0]

    def test_content_flattens_only_non_empty_texts_under_fixed_headings(self):
        e = self.one(reason="Breakout", setup="", review="Chốt đúng", lessons="Đợi xác nhận")
        self.assertEqual(e["Content"], "Lý do vào lệnh:\nBreakout\n\nNhìn lại sau lệnh:\nChốt đúng\n\nBài học:\nĐợi xác nhận")

    def test_all_four_headings_in_order(self):
        e = self.one(reason="a", setup="b", review="c", lessons="d")
        heads = [l for l in e["Content"].split("\n") if l.endswith(":")]
        self.assertEqual(heads, ["Lý do vào lệnh:", "Thiết lập kỹ thuật:", "Nhìn lại sau lệnh:", "Bài học:"])

    def test_review_or_lessons_become_posttrade_otherwise_observation_never_pretrade(self):
        self.assertEqual(self.one(review="x")["EntryType"], POST_TRADE)
        self.assertEqual(self.one(lessons="x")["EntryType"], POST_TRADE)
        self.assertEqual(self.one(reason="x")["EntryType"], OBSERVATION)
        self.assertEqual(self.one()["EntryType"], OBSERVATION)
        self.assertEqual(self.one(review="   ", lessons="\n")["EntryType"], OBSERVATION)

    def test_timestamp_is_the_journals_own_created_at_and_history_is_kept(self):
        e = self.one(created=datetime(2026, 3, 2, 8, 30))
        self.assertEqual(e["Timestamp"], datetime(2026, 3, 2, 8, 30))
        self.assertEqual(e["CreatedAt"], datetime(2026, 3, 2, 8, 30))

    def test_title_symbol_upper_and_links(self):
        e = self.one(created=datetime(2026, 3, 2), plan=None)
        self.assertEqual(e["Title"], "Nhật ký FPT 02/03/2026")
        self.assertEqual(e["Symbol"], "FPT")
        self.assertEqual((e["UserId"], e["PortfolioId"], e["TradeId"]), ("u1", "pf1", "t1"))

    def test_numbers_rating_zero_null_confidence_clamped_snapshots_null(self):
        e = self.one(rating=0, conf=0)
        self.assertIsNone(e["Rating"]); self.assertIsNone(e["ConfidenceLevel"])
        self.assertIsNone(e["PriceAtTime"]); self.assertIsNone(e["VnIndexAtTime"])
        self.assertEqual(self.one(rating=4, conf=15)["Rating"], 4)
        self.assertEqual(self.one(conf=15)["ConfidenceLevel"], 10)
        self.assertEqual(self.one(conf=-3)["ConfidenceLevel"], None)

    def test_market_context_blank_is_null(self):
        self.assertIsNone(self.one(ctx="  ")["MarketContext"])
        self.assertEqual(self.one(ctx="VNINDEX tăng")["MarketContext"], "VNINDEX tăng")

    def test_emotion_remapped_and_unknown_kept_as_text_not_lost(self):
        self.assertEqual(self.one(emotion="Fearful")["EmotionalState"], "Sợ hãi")
        e = self.one(emotion="Neutral", reason="x")
        self.assertIsNone(e["EmotionalState"])
        self.assertIn("Cảm xúc (gốc): Neutral", e["Content"])

    def test_markers_and_deterministic_id(self):
        e = self.one(id="J-1", tags=["breakout"])
        self.assertIn("migrated:trade_journal", e["Tags"])
        self.assertIn("migrated-from:J-1", e["Tags"])
        self.assertIn("breakout", e["Tags"])
        self.assertEqual(e["_id"], plan([journal(id="J-1")]).inserts[0]["_id"])
        self.assertFalse(e["IsDeleted"])


class SkipTests(unittest.TestCase):
    def reasons(self, p):
        return [s["reason"] for s in p.skips]

    def test_soft_deleted_journal_skipped(self):
        p = plan([journal(deleted=True)])
        self.assertEqual((len(p.inserts), self.reasons(p)), (0, ["journal_deleted"]))

    def test_orphan_trade_skipped(self):
        p = plan([journal(trade="missing")])
        self.assertEqual(self.reasons(p), ["orphan_trade"])
        self.assertEqual(p.report["orphans"], 1)

    def test_portfolio_owner_differs_skipped(self):
        p = plan([journal(user="intruder")])
        self.assertEqual(self.reasons(p), ["owner_mismatch"])

    def test_trade_in_other_portfolio_than_journal_skipped(self):
        p = plan([journal(pf="pf2")], portfolios={**PF, "pf2": {"_id": "pf2", "UserId": "u1", "IsDeleted": False}})
        self.assertEqual(self.reasons(p), ["portfolio_mismatch"])

    def test_deleted_portfolio_skipped(self):
        p = plan([journal()], portfolios={"pf1": {"_id": "pf1", "UserId": "u1", "IsDeleted": True}})
        self.assertEqual(self.reasons(p), ["portfolio_deleted"])

    def test_plan_of_other_user_or_portfolio_skipped(self):
        plans = {"pl1": {"_id": "pl1", "UserId": "other", "PortfolioId": "pf1", "IsDeleted": False}}
        self.assertEqual(self.reasons(plan([journal(plan="pl1")], plans=plans)), ["plan_owner_mismatch"])
        plans = {"pl1": {"_id": "pl1", "UserId": "u1", "PortfolioId": "pf9", "IsDeleted": False}}
        self.assertEqual(self.reasons(plan([journal(plan="pl1")], plans=plans)), ["plan_owner_mismatch"])

    def test_missing_plan_keeps_row_without_plan_link(self):
        p = plan([journal(plan="gone")])
        self.assertEqual(len(p.inserts), 1)
        self.assertIsNone(p.inserts[0]["TradePlanId"])

    def test_valid_plan_is_linked(self):
        plans = {"pl1": {"_id": "pl1", "UserId": "u1", "PortfolioId": "pf1", "IsDeleted": False}}
        self.assertEqual(plan([journal(plan="pl1")], plans=plans).inserts[0]["TradePlanId"], "pl1")


class IdempotencyAndDedupeTests(unittest.TestCase):
    def test_rerun_after_insert_is_a_noop(self):
        first = plan([journal(id="j1", review="r")])
        again = plan([journal(id="j1", review="r")], entries=first.inserts)
        self.assertEqual((len(again.inserts), len(again.merges)), (0, 0))
        self.assertEqual([s["reason"] for s in again.skips], ["already_migrated"])

    def test_marker_alone_is_enough_even_if_id_differs(self):
        e = entry(id="other", tags=["migrated-from:j1"])
        self.assertEqual([s["reason"] for s in plan([journal(id="j1")], entries=[e]).skips], ["already_migrated"])

    def test_dedupe_into_existing_posttrade_of_same_trade_keeps_values_and_appends_once(self):
        existing = entry(id="e1", etype=POST_TRADE, trade_id="t1", emotion=None, content="Ghi tay", conf=None, ctx=None)
        p = plan([journal(id="j1", reason="Lý do", emotion="Fearful", conf=7, rating=3, ctx="Thị trường xấu")],
                 entries=[existing])
        self.assertEqual((len(p.inserts), len(p.merges)), (0, 1))
        merged = p.merges[0]["after"]
        self.assertEqual(merged["_id"], "e1")
        self.assertTrue(merged["Content"].startswith("Ghi tay"))
        self.assertIn("Lý do vào lệnh:\nLý do", merged["Content"])
        self.assertEqual(merged["EmotionalState"], "Sợ hãi")
        self.assertEqual(merged["ConfidenceLevel"], 7)
        self.assertEqual(merged["Rating"], 3)
        self.assertEqual(merged["MarketContext"], "Thị trường xấu")
        self.assertIn("migrated-from:j1", merged["Tags"])
        # chạy lại trên kết quả đã gộp: không gộp lần hai
        again = plan([journal(id="j1", reason="Lý do", emotion="Fearful", conf=7)], entries=[merged])
        self.assertEqual((len(again.inserts), len(again.merges)), (0, 0))

    def test_dedupe_never_overwrites_existing_non_empty_values(self):
        existing = entry(id="e1", etype=POST_TRADE, trade_id="t1", emotion="Tự tin", conf=9, rating=5, ctx="giữ")
        merged = plan([journal(reason="x", emotion="Fearful", conf=2, rating=1, ctx="đè")], entries=[existing]).merges[0]["after"]
        self.assertEqual((merged["EmotionalState"], merged["ConfidenceLevel"], merged["Rating"], merged["MarketContext"]),
                         ("Tự tin", 9, 5, "giữ"))

    def test_deleted_or_non_posttrade_entries_are_not_merge_targets(self):
        for e in (entry(etype=POST_TRADE, trade_id="t1", deleted=True), entry(etype=PRE_TRADE, trade_id="t1")):
            p = plan([journal(reason="x")], entries=[e])
            self.assertEqual((len(p.inserts), len(p.merges)), (1, 0))

    def test_two_journals_for_one_trade_both_migrate_without_clashing(self):
        p = plan([journal(id="j1", review="a"), journal(id="j2", review="b")])
        self.assertEqual(len(p.inserts), 2)
        self.assertEqual(len({e["_id"] for e in p.inserts}), 2)


class ReportTests(unittest.TestCase):
    def test_counts_and_emotion_remaps(self):
        p = plan([journal(id="a", emotion="Fearful"), journal(id="b", emotion="Neutral"), journal(id="c", trade="x"),
                  journal(id="d", deleted=True), journal(id="e", emotion="Confident")])
        r = p.report
        self.assertEqual(r["total"], 5)
        self.assertEqual(r["to_insert"], 3)
        self.assertEqual(r["orphans"], 1)
        self.assertEqual(r["skipped"]["journal_deleted"], 1)
        self.assertEqual(r["emotion_remaps"], {"Fearful→Sợ hãi": 1, "Confident→Tự tin": 1})
        self.assertEqual(r["emotion_unmapped"], {"Neutral": 1})

    def test_panic_sell_pattern_appears_when_migrated_fear_precedes_a_sell_within_24h(self):
        sell = trade(id="s1", kind=SELL, at=T0 + timedelta(hours=5))
        trades = {"t1": trade(), "s1": sell}
        p = plan([journal(id="j1", trade="t1", emotion="Fearful", created=T0)], trades=trades)
        self.assertEqual(p.report["patterns_before"], {"FOMO": 0, "PanicSell": 0, "RevengeTrading": 0})
        self.assertEqual(p.report["patterns_after"]["PanicSell"], 1)
        self.assertEqual(p.report["patterns_after"]["FOMO"], 0)

    def test_no_new_fomo_or_revenge_because_nothing_becomes_pretrade(self):
        buy = trade(id="b2", kind=BUY, at=T0 + timedelta(hours=2))
        trades = {"t1": trade(), "b2": buy}
        p = plan([journal(id="j1", emotion="FOMO", created=T0)], trades=trades)
        self.assertEqual(p.report["patterns_after"]["FOMO"], p.report["patterns_before"]["FOMO"])

    def test_sells_leaving_pending_review_are_listed_only_for_new_posttrade_on_sells(self):
        trades = {"t1": trade(id="t1", kind=SELL), "t2": trade(id="t2", kind=SELL), "t3": trade(id="t3", kind=BUY)}
        js = [journal(id="a", trade="t1", review="r"), journal(id="b", trade="t2", reason="only"),
              journal(id="c", trade="t3", review="r")]
        p = plan(js, trades=trades)
        self.assertEqual([x["tradeId"] for x in p.report["leaving_pending_review"]], ["t1"])

    def test_sell_already_reviewed_does_not_count_as_leaving(self):
        trades = {"t1": trade(id="t1", kind=SELL)}
        existing = entry(etype=POST_TRADE, trade_id="t1")
        p = plan([journal(trade="t1", review="r")], trades=trades, entries=[existing])
        self.assertEqual(p.report["leaving_pending_review"], [])


class FakeColl:
    def __init__(self, docs=None):
        self.docs = {d["_id"]: dict(d) for d in (docs or [])}

    def insert_many(self, docs):
        for d in docs:
            assert d["_id"] not in self.docs, "duplicate _id"
            self.docs[d["_id"]] = dict(d)

    def replace_one(self, flt, doc):
        assert flt["_id"] in self.docs
        self.docs[flt["_id"]] = dict(doc)

    def delete_many(self, flt):
        for i in flt["_id"]["$in"]:
            self.docs.pop(i, None)


class FakeDb(dict):
    pass


class ApplyRollbackTests(unittest.TestCase):
    def test_apply_writes_and_rollback_restores_exactly(self):
        existing = entry(id="e1", etype=POST_TRADE, trade_id="t1", content="Ghi tay")
        trades = {"t1": trade(), "t2": trade(id="t2")}
        p = plan([journal(id="j1", trade="t1", reason="a"), journal(id="j2", trade="t2", review="b")],
                 trades=trades, entries=[existing])
        db = FakeDb(journal_entries=FakeColl([existing]))
        backup = j2.apply_plan(db, p)
        self.assertEqual(len(db["journal_entries"].docs), 2)
        self.assertIn("Lý do vào lệnh", db["journal_entries"].docs["e1"]["Content"])
        j2.rollback(db, backup)
        self.assertEqual(list(db["journal_entries"].docs), ["e1"])
        self.assertEqual(db["journal_entries"].docs["e1"], existing)

    def test_apply_refuses_when_inserted_id_already_exists(self):
        p = plan([journal(id="j1", review="a")])
        db = FakeDb(journal_entries=FakeColl([{"_id": p.inserts[0]["_id"]}]))
        with self.assertRaises(AssertionError):
            j2.apply_plan(db, p)


class CliGuardTests(unittest.TestCase):
    def test_prod_requires_explicit_flag(self):
        with self.assertRaises(SystemExit) as cm:
            j2.parse_args(["--env", "prod"])
        self.assertIn("prod", str(cm.exception).lower())

    def test_dry_run_is_default_and_apply_needs_flag(self):
        a = j2.parse_args(["--env", "dev"])
        self.assertFalse(a.apply)
        self.assertTrue(j2.parse_args(["--env", "dev", "--apply", "--backup", "b.json"]).apply)
        with self.assertRaises(SystemExit):
            j2.parse_args(["--env", "dev", "--apply"])

    def test_prod_apply_needs_both_flags_and_a_backup_path(self):
        with self.assertRaises(SystemExit):
            j2.parse_args(["--env", "prod", "--i-know-this-is-prod", "--apply"])
        a = j2.parse_args(["--env", "prod", "--i-know-this-is-prod", "--apply", "--backup", "b.json"])
        self.assertTrue(a.apply)


if __name__ == "__main__":
    unittest.main()
