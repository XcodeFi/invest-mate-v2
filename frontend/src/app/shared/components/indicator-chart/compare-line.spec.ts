import { alignCompare, relativeStrength, formatPercent } from './compare-line';

const dates = ['2026-01-01T00:00:00Z', '2026-01-02T00:00:00Z', '2026-01-03T00:00:00Z', '2026-01-04T00:00:00Z'];
const pts = (...v: [string, number][]) => v.map(([time, value]) => ({ time, value }));

describe('alignCompare', () => {
  it('xếp điểm theo ngày vào đúng vị trí của dates, ngày thiếu là null', () => {
    const out = alignCompare(dates, { label: 'VN-Index', points: pts(['2026-01-01', 1000], ['2026-01-03', 1020]) });
    expect(out).toEqual([1000, null, 1020, null]);
  });

  it('nhận time dạng ISO đầy đủ (lấy 10 ký tự đầu)', () => {
    const out = alignCompare(dates, { label: 'X', points: pts(['2026-01-02T05:00:00Z', 7]) });
    expect(out).toEqual([null, 7, null, null]);
  });

  it('không điểm nào khớp ngày, hoặc null/rỗng: trả null (không so sánh)', () => {
    expect(alignCompare(dates, null)).toBeNull();
    expect(alignCompare(dates, { label: 'X', points: [] })).toBeNull();
    expect(alignCompare(dates, { label: 'X', points: pts(['2025-12-31', 5]) })).toBeNull();
  });

  it('bỏ điểm không hữu hạn (NaN, Infinity) thay vì vẽ ra rác', () => {
    const out = alignCompare(dates, { label: 'X', points: pts(['2026-01-01', NaN], ['2026-01-02', Infinity], ['2026-01-03', 9]) });
    expect(out).toEqual([null, null, 9, null]);
  });
});

describe('relativeStrength', () => {
  const line = { label: 'VN-Index', points: pts(['2026-01-01', 1000], ['2026-01-02', 1100], ['2026-01-03', 1100], ['2026-01-04', 1000]) };

  it('chuẩn hoá về 100 ở phiên đầu có cả mã và chỉ số; mã mạnh hơn thì tăng', () => {
    // mã: 10, 12, 11, 10 → so với chỉ số 1000, 1100, 1100, 1000
    const rs = relativeStrength(dates, [10, 12, 11, 10], line);
    expect(rs[0]).toBe(100);
    expect(rs[1]).toBeCloseTo((12 / 1100) / (10 / 1000) * 100, 6);
    expect(rs[1]!).toBeGreaterThan(100);
    expect(rs[2]!).toBeCloseTo(100, 6);
    expect(rs[3]).toBe(100);
  });

  it('phiên thiếu một bên là null; điểm gốc lấy ở phiên đầu có cả hai', () => {
    const partial = { label: 'X', points: pts(['2026-01-02', 200], ['2026-01-03', 220]) };
    const rs = relativeStrength(dates, [10, 20, 22, 30], partial);
    expect(rs[0]).toBeNull();
    expect(rs[1]).toBe(100);
    expect(rs[2]).toBeCloseTo(100, 6);
    expect(rs[3]).toBeNull();
  });

  it('chỉ số bằng 0 hoặc giá mã bằng 0: null, không chia cho 0', () => {
    const z = { label: 'X', points: pts(['2026-01-01', 1000], ['2026-01-02', 0], ['2026-01-03', 1000]) };
    const rs = relativeStrength(dates, [10, 10, 0, 10], z);
    expect(rs[1]).toBeNull();
    expect(rs[2]).toBeNull();
  });

  it('không có đường so sánh dùng được: mọi phiên null', () => {
    expect(relativeStrength(dates, [1, 2, 3, 4], null)).toEqual([null, null, null, null]);
  });
});

describe('formatPercent', () => {
  it('có dấu +/− và hai chữ số lẻ kiểu vi-VN', () => {
    expect(formatPercent(0.386138)).toBe('+0,39%');
    expect(formatPercent(-0.0512)).toBe('−0,05%');
    expect(formatPercent(0)).toBe('+0,00%');
  });
});
