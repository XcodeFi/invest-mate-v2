import { routes } from '../../app.routes';
import { TOUR_ANCHORS } from './tour-anchors';
import { TOURS } from './tour-config';

/**
 * Chốt chặn mỏ neo: một bước tour chỉ vào phần tử không còn trong trang thì test này đỏ (không đợi người dùng bấm thật).
 * Karma build bằng webpack nên không có `?raw`; angular.json phục vụ mã nguồn trang ở /tour-sources (cùng cách /theme-fixtures).
 */
describe('tour-config: mỏ neo và route', () => {
  const routePaths = routes.map(r => r.path).filter((p): p is string => p !== undefined);
  const flat: { expr: string; value: string }[] = [];
  for (const [page, anchors] of Object.entries(TOUR_ANCHORS))
    for (const [name, value] of Object.entries(anchors)) flat.push({ expr: `TOUR_ANCHORS.${page}.${name}`, value });
  const sources = new Map<string, string>();
  /** Số chỗ gắn một mỏ neo: `[attr.data-tour]="expr"` trên phần tử, hoặc `[tourAnchor]="expr"` truyền cho vỏ toàn màn hình (vỏ đặt data-tour lên nút bên trong nó). */
  const bindCount = (src: string, expr: string) => src.split(`[attr.data-tour]="${expr}"`).length - 1 + src.split(`[tourAnchor]="${expr}"`).length - 1;

  beforeAll(async () => {
    for (const def of Object.values(TOURS)) {
      const res = await fetch('/tour-sources/' + def.page);
      expect(res.ok).withContext(`${def.page} phải được karma phục vụ ở /tour-sources (xem angular.json)`).toBeTrue();
      const text = await res.text();
      expect(text.length).withContext(`${def.page} rỗng`).toBeGreaterThan(1000);
      sources.set(def.page, text.replace(/<!--[\s\S]*?-->/g, ''));
    }
  });

  it('has the six page tours, and the source list is not empty', () => {
    expect(Object.keys(TOURS).sort()).toEqual(['daily-routine', 'investment-tree', 'risk-dashboard', 'screener', 'symbol-timeline', 'trade-plan']);
    expect(sources.size).toBe(Object.keys(TOURS).length);
  });

  it('readyAnchor (nếu có) là mỏ neo của chính một bước trong tour đó; đúng với bốn tour hiện có', () => {
    for (const [id, def] of Object.entries(TOURS))
      if (def.readyAnchor !== undefined) expect(def.steps.map(s => s.anchor)).withContext(`tour ${id}`).toContain(def.readyAnchor);
    expect(TOURS['risk-dashboard'].readyAnchor).toBe(TOUR_ANCHORS.riskDashboard.health);
    expect(TOURS['screener'].readyAnchor).toBe(TOUR_ANCHORS.screener.results);
    expect(TOURS['daily-routine'].readyAnchor).toBe(TOUR_ANCHORS.dailyRoutine.history);
    expect(TOURS['symbol-timeline'].readyAnchor).toBe(TOUR_ANCHORS.symbolTimeline.chart);
    expect(TOURS['trade-plan'].readyAnchor).toBeUndefined();
  });

  it('every tour route is a real route', () => {
    for (const [id, def] of Object.entries(TOURS)) expect(routePaths).withContext(`tour ${id}`).toContain(def.route);
  });

  it('every step anchor is a TOUR_ANCHORS constant', () => {
    for (const [id, def] of Object.entries(TOURS))
      for (const s of def.steps) expect(flat.map(f => f.value)).withContext(`tour ${id}: ${s.anchor}`).toContain(s.anchor);
  });

  it('anchor values are unique across the app, and a tour never repeats a step', () => {
    const values = flat.map(f => f.value);
    expect(new Set(values).size).toBe(values.length);
    for (const [id, def] of Object.entries(TOURS)) expect(new Set(def.steps.map(s => s.anchor)).size).withContext(id).toBe(def.steps.length);
  });

  it('every step anchor is bound in the page template through the constant (a removed anchor fails here)', () => {
    for (const [id, def] of Object.entries(TOURS)) {
      const src = sources.get(def.page)!;
      for (const s of def.steps) {
        const expr = flat.find(f => f.value === s.anchor)!.expr;
        expect(bindCount(src, expr)).withContext(`tour ${id}: mỏ neo ${s.anchor} không còn được gắn trong ${def.page}`).toBeGreaterThan(0);
      }
    }
  });

  it('the page exposes TOUR_ANCHORS to its template, and each anchor is bound exactly once', () => {
    for (const [id, def] of Object.entries(TOURS)) {
      const src = sources.get(def.page)!;
      expect(src).withContext(id).toContain('readonly TOUR_ANCHORS = TOUR_ANCHORS');
      for (const s of def.steps) {
        const expr = flat.find(f => f.value === s.anchor)!.expr;
        expect(bindCount(src, expr)).withContext(`${id}: ${expr}`).toBe(1);
      }
    }
  });

  it('pages never hard-code a data-tour literal (use the constants)', () => {
    for (const [id, def] of Object.entries(TOURS)) expect(sources.get(def.page)).withContext(id).not.toMatch(/\sdata-tour="/);
  });

  it('the screener tour says it is not a recommendation and names the downturn mode', () => {
    const text = TOURS['screener'].steps.map(s => `${s.title} ${s.body}`).join(' ');

    expect(text).toContain('không phải khuyến nghị');
    expect(text).toContain('Thị trường giảm');
  });

  it('every page renders its own tour button for exactly its tour id', () => {
    for (const [id, def] of Object.entries(TOURS)) {
      const src = sources.get(def.page)!;
      expect(src.split(`<app-tour-button tourId="${id}"></app-tour-button>`).length - 1).withContext(`${def.page} phải có đúng một <app-tour-button tourId="${id}">`).toBe(1);
      expect(src).withContext(`${def.page} phải import TourButtonComponent`).toContain('TourButtonComponent');
    }
  });

  const stepBody = (tour: string, anchor: string) => TOURS[tour].steps.find(s => s.anchor === anchor)!.body;

  it('risk health step describes the fixed app thresholds, not limits the user set', () => {
    const body = stepBody('risk-dashboard', TOUR_ANCHORS.riskDashboard.health);

    expect(body).toContain('ngưỡng cố định của ứng dụng');
    for (const t of ['8%', '15%', '20%', '30%', 'tương quan', 'cắt lỗ']) expect(body).withContext(t).toContain(t);
    expect(body).toContain('Không phải giới hạn bạn đặt');
    expect(body).not.toMatch(/vượt giới hạn bạn đặt/);
  });

  it('risk stop-loss step names the active count, the triggered count and the nearest positions', () => {
    const body = stepBody('risk-dashboard', TOUR_ANCHORS.riskDashboard.stopLoss);

    expect(body).toContain('mức cắt lỗ đang hoạt động');
    expect(body).toContain('đã kích hoạt');
    expect(body).toContain('gần mức cắt lỗ nhất');
  });

  it('risk budget step names order count, daily loss limit and the Bình thường / Tạm khóa states, and stops only when locked', () => {
    const body = stepBody('risk-dashboard', TOUR_ANCHORS.riskDashboard.budget);

    expect(body).toContain('Số lệnh hôm nay');
    expect(body).toContain('giới hạn lỗ ngày');
    expect(body).toContain('Bình thường');
    expect(body).toContain('Tạm khóa');
    expect(body).toMatch(/chỉ khi .*Tạm khóa/i);
  });

  it('screener tour uses the real button label "Lọc" and the real result actions', () => {
    const criteria = stepBody('screener', TOUR_ANCHORS.screener.criteria);
    const results = stepBody('screener', TOUR_ANCHORS.screener.results);

    expect(criteria).toContain('bấm Lọc');
    expect(criteria).not.toContain('bấm Sàng lọc');
    expect(results).toContain('Bấm So sánh dưới mã để xem định giá so với ngành');
    expect(results).toContain('watchlist');
    expect(results).toContain('Bảng giá nhanh');
    expect(results).not.toContain('lập kế hoạch');
    expect(results).not.toContain('Bấm một mã');
  });

  it('the symbol-timeline tour is a param route, names the compare toggle and card, and is context not a recommendation', () => {
    const def = TOURS['symbol-timeline'];
    const text = def.steps.map(s => `${s.title} ${s.body}`).join(' ');

    expect(def.route).toBe('symbol-timeline/:symbol');
    expect(def.steps.map(s => s.anchor)).toEqual([
      TOUR_ANCHORS.symbolTimeline.range, TOUR_ANCHORS.symbolTimeline.groupBar, TOUR_ANCHORS.symbolTimeline.chart,
      TOUR_ANCHORS.symbolTimeline.fullscreen, TOUR_ANCHORS.symbolTimeline.compareToggle, TOUR_ANCHORS.symbolTimeline.compareCard
    ]);
    const step = (anchor: string) => def.steps.find(s => s.anchor === anchor)!;
    expect(step(TOUR_ANCHORS.symbolTimeline.compareToggle).title).toBe('So với VN-Index');
    expect(step(TOUR_ANCHORS.symbolTimeline.fullscreen).title).toBe('Toàn màn hình');
    expect(stepBody('symbol-timeline', TOUR_ANCHORS.symbolTimeline.fullscreen)).toContain('Cách đọc');
    expect(stepBody('symbol-timeline', TOUR_ANCHORS.symbolTimeline.compareToggle)).toContain('%');
    expect(step(TOUR_ANCHORS.symbolTimeline.compareCard).title).toContain('So với thị trường');
    expect(stepBody('symbol-timeline', TOUR_ANCHORS.symbolTimeline.compareCard)).toContain('không phải khuyến nghị');
    expect(text).not.toMatch(/nên (mua|bán)|hãy (mua|bán)|chờ mua/i);
  });

  it('every step has a Vietnamese title and body with diacritics', () => {
    for (const def of Object.values(TOURS)) {
      expect(def.steps.length).toBeGreaterThanOrEqual(4);
      expect(def.steps.length).toBeLessThanOrEqual(7);
      for (const s of def.steps) {
        expect(s.title.trim().length).toBeGreaterThan(0);
        expect(s.body.trim().length).toBeGreaterThan(20);
        expect(s.title).withContext(s.title).toMatch(/[^\x00-\x7F]/);
        expect(s.body).withContext(s.anchor).toMatch(/[^\x00-\x7F]/);
      }
    }
  });
});
