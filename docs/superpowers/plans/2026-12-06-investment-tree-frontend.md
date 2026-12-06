# Cây đầu tư — PR-2 Frontend Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans (owner rule: lane executes inline, no sub-agents). Steps use checkbox (`- [ ]`) syntax.

**Goal:** Draw the tree from the PR-1 DTO: a picture in the home patience hero, and a page `/investment-tree` with the panels that print every number.

**Architecture:** `InvestmentTreeService` fetches the DTO (attaches the auth header itself). Pure functions in `shared/investment-tree/` turn the DTO into a draw model (`treeGeometry`) and into Vietnamese text (`tree-text`). `TreeSceneComponent` only renders a model. The patience hero swaps the fishing scene for the tree scene and adds one status line plus one suggestion link; the page adds Rễ, Cành, Lá, Quả, Thời tiết, Gợi ý panels.

**Tech Stack:** Angular 19 standalone + inline templates, Tailwind (dark mapped globally), Karma/Jasmine.

**Spec:** `docs/superpowers/specs/2026-12-06-investment-tree-design.md` (backend: `2026-12-06-investment-tree-backend.md`).

## Global Constraints

- Vietnamese with full diacritics; dark default + light; 400px with no horizontal scroll; aria-label on the SVG summarising the state in words.
- Every visual channel has its exact number printed beside it; no hidden loss: a wilt/droop is never excused by weather. Weather TEXT is hidden when `weatherTextSuppressed`; the sky is still drawn.
- Rendered clamps: size [0.55, 1.6]; branches 3–12; root strands 2–12 (`clamp(round(log2(1+total))*2)`); sweet fruit ≤ 12, fallen ≤ 6, green ≤ 8; leaf density `0.35 + 0.65 * careDays/14`.
- Young: base size, text "Cây non — chưa đủ 12 tháng dữ liệu". Seedling: sapling, text "Chưa có kết quả". Stale: badge "Dữ liệu cũ (dd/MM)", no extrapolation.
- Mood `dim` only darkens the sky one step (never rewrites a fact channel). CSS-only motion, off under `prefers-reduced-motion`.
- New route → `NAV_GROUPS`; help topic md registered; tour anchors via `TOUR_ANCHORS`; docs and CHANGELOG synced; commit messages in Vietnamese, no trailers.

## Review Focus

1. DTO null channels (every nullable field null) still render without error or "NaN%/undefined" text.
2. Breach + good weather: wilt and symbols shown, weather line absent, sky still drawn.
3. Month-to-date ≥ 0 or null: no droop; MTD < 0: droop and the exact negative number printed.
4. Fetch error on the home page: hero still shows quote/mood/days; tree area degrades to a plain notice, never breaks the page.
5. Period chips (Tháng/Quý/Năm) change the printed sums and the drawn fruit together.

## Tasks

### Task 1: Service + DTO types
**Files:** Create `core/services/investment-tree.service.ts` (+ spec). `InvestmentTreeDto` mirrors the PR-1 JSON (camelCase). `getTree(): Observable<InvestmentTreeDto>` → `GET {apiUrl}/me/investment-tree` with Bearer header.
- [ ] Spec: hits the URL with the Authorization header; propagates errors. Red, implement, green.

### Task 2: Pure model (`treeGeometry`, `tree-text`)
**Files:** Create `shared/investment-tree/tree-geometry.ts`, `tree-text.ts` (+ specs).
Produces: `treeGeometry(dto, { calm, period, dim }) → TreeModel` (scale, droopDeg, branches[], leaves[], sweet[], green[], fallen[], rootStrands, thickRoots, leafColor, density, weather, sky colours, swayDeg, wilted); `statusLine(dto)`, `weatherLine(dto)`, `staleBadge(dto)`, `ariaSummary(dto)`, `fmtPct(n)`.
- [ ] Specs (red first): size clamp both ends + Young/Seedling base; droop only when MTD < 0 and capped; wilt overrides colour; fruit caps; branch/root clamps; density formula; all-null DTO yields a valid model; text never contains "NaN"/"undefined"; breach hides weather line.

### Task 3: `TreeSceneComponent`
**Files:** Create `shared/investment-tree/tree-scene.component.ts` (+ spec). Inputs: `dto`, `calm`, `dim`, `period`, `compact`. Renders SVG from the model; `role="img"` + aria-label.
- [ ] Spec: renders trunk + expected number of branch paths; aria-label present; reduced-motion class; null dto renders nothing harmful.

### Task 4: Patience hero
**Files:** Modify `features/dashboard/widgets/patience-hero.component.ts` (+ spec); delete `fishing-scene.component.ts` + spec (grep: only the hero uses it).
- [ ] Specs: tree area links to `/investment-tree`; status line + suggestion link shown from DTO; service error → quote/mood/days still render and a one-line notice shows; suggestion without route renders as text.

### Task 5: Page, route, nav, help, tour
**Files:** Create `features/investment-tree/investment-tree.component.ts` (+ spec), `assets/docs/cay-dau-tu.md`; modify `app.routes.ts`, `shared/nav/nav-config.ts`, `features/help/help.component.ts`, `shared/tour/tour-anchors.ts`, `tour-config.ts`, `tour-config.spec.ts`.
- [ ] Specs: panels print exact numbers (Rễ three counts, Cành count, Lá discipline + "Tưới n/14 ngày", Quả per period with chips, Thời tiết, Gợi ý); period chip switch; null channels show "chưa đủ dữ liệu"; nav-config and tour specs green.

### Task 6: Docs, verify, ship
- [ ] features.md, architecture.md, project-context (nếu có pitfall), CHANGELOG, help md; `ng test` (affected + full), `ng build`; secret scan; push; report sha.
