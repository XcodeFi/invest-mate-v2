import { makeEmptyTreeDto, makeTreeDto } from './tree-test-data';
import { treeGeometry, VIEW } from './tree-geometry';

describe('treeGeometry', () => {
  const opts = { calm: 1, period: 'month' as const, dim: false };
  const fruit = (n: number) => ({ sweetCount: n, sweetSum: n * 100, fallenCount: n, fallenSum: -n * 50 });

  describe('kích thước', () => {
    it('scale = 1 + TWR12/100, kẹp trong [0.55, 1.6]', () => {
      expect(treeGeometry(makeTreeDto({ twr12m: 20 }), opts).scale).toBeCloseTo(1.2, 5);
      expect(treeGeometry(makeTreeDto({ twr12m: 500 }), opts).scale).toBe(1.6);
      expect(treeGeometry(makeTreeDto({ twr12m: -90 }), opts).scale).toBe(0.55);
    });

    it('Young dùng kích thước cơ sở dù có số TWR; Seedling là cây con', () => {
      expect(treeGeometry(makeTreeDto({ growthState: 'Young', twr12m: 80 }), opts).scale).toBe(1);
      expect(treeGeometry(makeTreeDto({ growthState: 'Seedling', twr12m: null }), opts).scale).toBe(0.55);
    });

    it('TWR 12 tháng bất thường: không rút ra kích thước từ số đó, dùng kích thước cơ sở', () => {
      expect(treeGeometry(makeTreeDto({ twr12m: -150, twr12mSuspect: true }), opts).scale).toBe(1);
      expect(treeGeometry(makeTreeDto({ twr12m: 900, twr12mSuspect: true }), opts).scale).toBe(1);
    });

    it('Growing nhưng TWR null (nguồn lỗi): kích thước cơ sở, không NaN', () => {
      expect(treeGeometry(makeTreeDto({ twr12m: null }), opts).scale).toBe(1);
    });
  });

  describe('cành rủ', () => {
    it('chỉ rủ khi tháng này âm; ≥ 0 hoặc null thì thẳng', () => {
      expect(treeGeometry(makeTreeDto({ mtdReturn: 3 }), opts).droopDeg).toBe(0);
      expect(treeGeometry(makeTreeDto({ mtdReturn: 0 }), opts).droopDeg).toBe(0);
      expect(treeGeometry(makeTreeDto({ mtdReturn: null }), opts).droopDeg).toBe(0);
      expect(treeGeometry(makeTreeDto({ mtdReturn: -4 }), opts).droopDeg).toBeGreaterThan(0);
    });

    it('rủ nhiều hơn khi lỗ nhiều hơn, có trần', () => {
      const a = treeGeometry(makeTreeDto({ mtdReturn: -2 }), opts).droopDeg;
      const b = treeGeometry(makeTreeDto({ mtdReturn: -6 }), opts).droopDeg;
      const c = treeGeometry(makeTreeDto({ mtdReturn: -60 }), opts).droopDeg;
      expect(b).toBeGreaterThan(a);
      expect(c).toBe(25);
    });

    it('mọi cành đều dưới mức ngang khi rủ tối đa (đầu cành thấp hơn gốc cành)', () => {
      const m = treeGeometry(makeTreeDto({ mtdReturn: -60 }), opts);
      expect(m.branches.every(b => b.y2 > b.y1)).toBeTrue();
    });
  });

  describe('cành rủ khi số tháng này bất thường', () => {
    it('không rủ theo số bất thường (droop 0), số thường vẫn rủ', () => {
      expect(treeGeometry(makeTreeDto({ mtdReturn: -324.7, mtdSuspect: true }), opts).droopDeg).toBe(0);
      expect(treeGeometry(makeTreeDto({ mtdReturn: -4, mtdSuspect: false }), opts).droopDeg).toBeGreaterThan(0);
    });
  });

  describe('cây lớn nhất vẫn nằm trọn khung vẽ', () => {
    it('ngọn tán không vượt đỉnh khung, mặt đất trong khung', () => {
      const m = treeGeometry(makeTreeDto({ twr12m: 500, branches: 12 }), opts);
      const top = Math.min(...m.branches.map(b => Math.min(b.y1, b.y2)), ...m.leaves.map(l => l.cy - l.r));
      expect(top).toBeGreaterThan(0);
      expect(VIEW.ground).toBeLessThan(VIEW.h);
    });
  });

  describe('chỉ MỘT cờ bất thường: chỉ kênh bị cờ quay về cơ sở', () => {
    it('cờ 12 tháng bật, tháng này thường: kích thước cơ sở nhưng cành vẫn rủ theo tháng này', () => {
      const m = treeGeometry(makeTreeDto({ twr12m: -150, twr12mSuspect: true, mtdReturn: -4, mtdSuspect: false }), opts);
      expect(m.scale).toBe(1);
      expect(m.droopDeg).toBeGreaterThan(0);
    });

    it('cờ tháng này bật, 12 tháng thường: cành không rủ nhưng kích thước vẫn theo 12 tháng', () => {
      const m = treeGeometry(makeTreeDto({ twr12m: 20, twr12mSuspect: false, mtdReturn: -324.7, mtdSuspect: true }), opts);
      expect(m.droopDeg).toBe(0);
      expect(m.scale).toBeCloseTo(1.2, 5);
    });
  });

  describe('lá', () => {
    it('màu theo điểm kỷ luật: ≥70 xanh, 40–69 vàng-xanh, <40 vàng, null trung tính', () => {
      expect(treeGeometry(makeTreeDto({ discipline: 70 }), opts).leafTone).toBe('green');
      expect(treeGeometry(makeTreeDto({ discipline: 69 }), opts).leafTone).toBe('yellowGreen');
      expect(treeGeometry(makeTreeDto({ discipline: 40 }), opts).leafTone).toBe('yellowGreen');
      expect(treeGeometry(makeTreeDto({ discipline: 39 }), opts).leafTone).toBe('yellow');
      expect(treeGeometry(makeTreeDto({ discipline: null }), opts).leafTone).toBe('neutral');
    });

    it('cắt lỗ bị bỏ qua thì lá nâu héo bất kể điểm kỷ luật', () => {
      const m = treeGeometry(makeTreeDto({ discipline: 95, breachedSymbols: ['HPG'] }), opts);
      expect(m.leafTone).toBe('wilted');
      expect(m.wilted).toBeTrue();
    });

    it('mật độ = 0.35 + 0.65 * ngày chăm / 14, không vượt 1 và không dưới 0.35', () => {
      expect(treeGeometry(makeTreeDto({ careDays: 0 }), opts).leafDensity).toBeCloseTo(0.35, 5);
      expect(treeGeometry(makeTreeDto({ careDays: 7 }), opts).leafDensity).toBeCloseTo(0.675, 5);
      expect(treeGeometry(makeTreeDto({ careDays: 14 }), opts).leafDensity).toBeCloseTo(1, 5);
      expect(treeGeometry(makeTreeDto({ careDays: 99 }), opts).leafDensity).toBeCloseTo(1, 5);
      expect(treeGeometry(makeTreeDto({ careDays: -3 }), opts).leafDensity).toBeCloseTo(0.35, 5);
    });
  });

  describe('cành và rễ', () => {
    it('số cành vẽ kẹp [3, 12]', () => {
      expect(treeGeometry(makeTreeDto({ branches: 0 }), opts).branches.length).toBe(3);
      expect(treeGeometry(makeTreeDto({ branches: 7 }), opts).branches.length).toBe(7);
      expect(treeGeometry(makeTreeDto({ branches: 80 }), opts).branches.length).toBe(12);
    });

    it('rễ = clamp(round(log2(1 + tổng)) * 2, 2, 12); rễ dày = số review lỗ, không vượt số rễ', () => {
      expect(treeGeometry(makeEmptyTreeDto(), opts).rootStrands).toBe(2);
      const m = treeGeometry(makeTreeDto({ roots: { lessons: 3, reviews: 4, lossReviews: 2 } }), opts); // total 7 -> log2(8)=3 -> 6
      expect(m.rootStrands).toBe(6);
      expect(m.thickRoots).toBe(2);
      expect(treeGeometry(makeTreeDto({ roots: { lessons: 5000, reviews: 5000, lossReviews: 900 } }), opts).rootStrands).toBe(12);
      expect(treeGeometry(makeTreeDto({ roots: { lessons: 0, reviews: 1, lossReviews: 1 } }), opts).thickRoots).toBeLessThanOrEqual(2);
    });
  });

  describe('trái', () => {
    it('trần vẽ: ngọt 12, rụng 6, xanh 8; số in ra vẫn là số thật (không nằm ở model)', () => {
      const m = treeGeometry(makeTreeDto({ periods: { month: fruit(40), quarter: fruit(40), year: fruit(40) }, greenCount: 30 }), opts);
      expect(m.sweet.length).toBe(12);
      expect(m.fallen.length).toBe(6);
      expect(m.green.length).toBe(8);
    });

    it('ít hơn trần thì vẽ đúng bằng số thật', () => {
      const m = treeGeometry(makeTreeDto({ periods: { month: fruit(2), quarter: fruit(0), year: fruit(0) }, greenCount: 3 }), opts);
      expect(m.sweet.length).toBe(2);
      expect(m.fallen.length).toBe(2);
      expect(m.green.length).toBe(3);
    });

    it('đổi kỳ thì đổi trái vẽ', () => {
      const dto = makeTreeDto({ periods: { month: fruit(1), quarter: fruit(4), year: fruit(9) } });
      expect(treeGeometry(dto, { ...opts, period: 'quarter' }).sweet.length).toBe(4);
      expect(treeGeometry(dto, { ...opts, period: 'year' }).sweet.length).toBe(9);
    });
  });

  describe('trời và gió', () => {
    it('thời tiết theo DTO kể cả khi chữ bị ẩn; dim làm tối trời một bậc', () => {
      const dto = makeTreeDto({ weather: 'storm', weatherTextSuppressed: true });
      const m = treeGeometry(dto, opts);
      expect(m.weather).toBe('storm');
      const dimmed = treeGeometry(dto, { ...opts, dim: true });
      expect(dimmed.skyTop).not.toBe(m.skyTop);
    });

    it('dim không đổi kênh sự thật (kích thước, rủ, màu lá)', () => {
      const dto = makeTreeDto({ twr12m: 30, mtdReturn: -5 });
      const a = treeGeometry(dto, opts); const b = treeGeometry(dto, { ...opts, dim: true });
      expect([b.scale, b.droopDeg, b.leafTone]).toEqual([a.scale, a.droopDeg, a.leafTone]);
    });

    it('calm 1 = đứng yên, calm 0 = lắc mạnh nhất', () => {
      expect(treeGeometry(makeTreeDto(), { ...opts, calm: 1 }).swayDeg).toBe(0);
      expect(treeGeometry(makeTreeDto(), { ...opts, calm: 0 }).swayDeg).toBeGreaterThan(treeGeometry(makeTreeDto(), { ...opts, calm: 0.5 }).swayDeg);
    });
  });

  it('DTO toàn null vẫn cho model hợp lệ: không NaN trong toạ độ', () => {
    const m = treeGeometry(makeEmptyTreeDto(), opts);
    const nums = [m.scale, m.droopDeg, m.leafDensity, ...m.branches.flatMap(b => [b.x1, b.y1, b.x2, b.y2]), ...m.leaves.flatMap(l => [l.cx, l.cy, l.r])];
    expect(nums.every(n => Number.isFinite(n))).toBeTrue();
  });
});
