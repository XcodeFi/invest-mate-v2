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

/** Toàn màn hình (FIFO #33): có tổng chiều cao truyền vào thì tầng giá lấy ≥ 55% vùng vẽ, các tầng dưới chia đều phần còn lại, không còn trần 120px. */
describe('computeHeights khi được cấp tổng chiều cao (chế độ lớn)', () => {
  const sum = (n: number, total: number) => { const h = computeHeights(n, total, true); return h.price + n * h.pane + 20 * (n + 1); };

  it('chế độ thường (không truyền tham số) giữ nguyên số cũ', () => {
    expect(computeHeights(3)).toEqual({ price: 189, pane: 77 });
    expect(computeHeights(3, 500, false)).toEqual({ price: 189, pane: 77 });
    expect(computeHeights(0)).toEqual({ price: 300, pane: 0 });
  });

  it('không có tầng dưới thì tầng giá lấy hết vùng vẽ (không bị chặn ở 300px)', () => {
    expect(computeHeights(0, 800, true)).toEqual({ price: 780, pane: 0 });
  });

  it('3 tầng dưới ở 800px: giá 396 (55%), mỗi tầng 108, vượt trần 120 cũ không bị chặn khi tầng ít', () => {
    expect(computeHeights(3, 800, true)).toEqual({ price: 396, pane: 108 });
    expect(computeHeights(1, 800, true).pane).toBeGreaterThan(120);
  });

  it('tầng giá luôn ≥ 55% vùng vẽ và tổng không vượt ngân sách khi còn chỗ', () => {
    for (let n = 1; n <= 4; n++) {
      const canvas = 900 - 20 * (n + 1);
      const h = computeHeights(n, 900, true);
      expect(h.price).toBeGreaterThanOrEqual(Math.floor(canvas * 0.55));
      expect(sum(n, 900)).toBeLessThanOrEqual(900);
    }
  });

  it('khung quá thấp thì mỗi tầng dưới giữ mức tối thiểu 60px (40px khi hơn 4 tầng) và tầng giá không dưới 120px', () => {
    expect(computeHeights(3, 400, true).pane).toBeGreaterThanOrEqual(60);
    expect(computeHeights(6, 500, true).pane).toBeGreaterThanOrEqual(40);
    expect(computeHeights(3, 300, true).price).toBeGreaterThanOrEqual(120);
  });
});
