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

  beforeAll(async () => {
    for (const def of Object.values(TOURS)) {
      const res = await fetch('/tour-sources/' + def.page);
      expect(res.ok).withContext(`${def.page} phải được karma phục vụ ở /tour-sources (xem angular.json)`).toBeTrue();
      const text = await res.text();
      expect(text.length).withContext(`${def.page} rỗng`).toBeGreaterThan(1000);
      sources.set(def.page, text.replace(/<!--[\s\S]*?-->/g, ''));
    }
  });

  it('has the four page tours, and the source list is not empty', () => {
    expect(Object.keys(TOURS).sort()).toEqual(['daily-routine', 'risk-dashboard', 'screener', 'trade-plan']);
    expect(sources.size).toBe(Object.keys(TOURS).length);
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
        expect(src).withContext(`tour ${id}: mỏ neo ${s.anchor} không còn được gắn trong ${def.page}`).toContain(`[attr.data-tour]="${expr}"`);
      }
    }
  });

  it('the page exposes TOUR_ANCHORS to its template, and each anchor is bound exactly once', () => {
    for (const [id, def] of Object.entries(TOURS)) {
      const src = sources.get(def.page)!;
      expect(src).withContext(id).toContain('readonly TOUR_ANCHORS = TOUR_ANCHORS');
      for (const s of def.steps) {
        const expr = flat.find(f => f.value === s.anchor)!.expr;
        expect(src.split(`[attr.data-tour]="${expr}"`).length - 1).withContext(`${id}: ${expr}`).toBe(1);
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
