import { computeHeights } from './indicator-chart.component';

/** Khối biểu đồ dính trên trang phải vừa một màn hình máy tính: tổng canvas + tiêu đề các tầng không vượt ~560px dù có tới 6 tầng (nhóm Dòng tiền có dòng tiền khối ngoại). */
describe('computeHeights', () => {
  const total = (n: number) => { const h = computeHeights(n); return h.price + n * h.pane + 20 * (n + 1); };

  it('keeps the existing layout for 0 to 4 panes', () => {
    expect(computeHeights(0)).toEqual({ price: 300, pane: 0 });
    expect(computeHeights(3)).toEqual({ price: 189, pane: 77 });
    expect(computeHeights(4)).toEqual({ price: 180, pane: 60 });
  });

  it('shrinks each pane to 40px at the lowest once there are more than 4, so 5 and 6 panes still fit the sticky block', () => {
    expect(computeHeights(5).pane).toBeGreaterThanOrEqual(40);
    expect(computeHeights(6).pane).toBe(40);
    expect(total(5)).toBeLessThanOrEqual(560);
    expect(total(6)).toBeLessThanOrEqual(560);
    expect(computeHeights(6).price).toBeGreaterThanOrEqual(120);
  });

  it('never gives a pane less than 40px or more than 120px', () => {
    for (let n = 1; n <= 8; n++) {
      const p = computeHeights(n).pane;
      expect(p).toBeGreaterThanOrEqual(40);
      expect(p).toBeLessThanOrEqual(120);
    }
  });
});
