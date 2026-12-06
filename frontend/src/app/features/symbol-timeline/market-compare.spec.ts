import { buildCompareLine, withRelativeStrengthPane, COMPARE_LABEL } from './market-compare';
import { TechnicalSeries } from '../../core/services/market-data.service';
import { GroupLayers } from '../../shared/components/indicator-chart/indicator-chart.types';

const idx = (dates: string[], close: number[]): TechnicalSeries => ({ symbol: 'VNINDEX', dates, close } as unknown as TechnicalSeries);
const empty = (): GroupLayers => ({ overlays: [], panes: [], priceLines: [], notes: [] });

describe('buildCompareLine', () => {
  it('cắt chuỗi VN-Index từ ngày bắt đầu khung nhìn, giữ giá trị gốc (điểm chỉ số), nhãn VN-Index', () => {
    const line = buildCompareLine('FPT', idx(['2026-11-01T00:00:00Z', '2026-12-01T00:00:00Z', '2026-12-02T00:00:00Z'], [1200, 1250, 1260]), '2026-12-01')!;
    expect(line.label).toBe(COMPARE_LABEL);
    expect(line.label).toBe('VN-Index');
    expect(line.stockLabel).toBe('FPT');
    expect(line.points).toEqual([{ time: '2026-12-01', value: 1250 }, { time: '2026-12-02', value: 1260 }]);
  });

  it('bỏ điểm không dương hoặc không hữu hạn (không bịa điểm, không 0)', () => {
    const line = buildCompareLine('FPT', idx(['2026-12-01', '2026-12-02', '2026-12-03'], [1250, 0, NaN]), '2026-12-01')!;
    expect(line.points).toEqual([{ time: '2026-12-01', value: 1250 }]);
  });

  it('không có chuỗi, chuỗi rỗng, hoặc không còn điểm nào trong khung nhìn: null (không so sánh)', () => {
    expect(buildCompareLine('FPT', null, '2026-12-01')).toBeNull();
    expect(buildCompareLine('FPT', idx([], []), '2026-12-01')).toBeNull();
    expect(buildCompareLine('FPT', idx(['2026-11-01'], [1200]), '2026-12-01')).toBeNull();
  });
});

describe('withRelativeStrengthPane', () => {
  const dates = ['2026-12-01', '2026-12-02', '2026-12-03'];
  const line = { label: 'VN-Index', points: [{ time: '2026-12-01', value: 1000 }, { time: '2026-12-02', value: 1010 }, { time: '2026-12-03', value: 1000 }] };

  it('thêm một tầng "Sức mạnh tương đối" chuẩn hoá 100 ở phiên đầu, kèm vạch 100, không đổi các tầng sẵn có', () => {
    const base = empty();
    base.panes = [{ title: 'RSI', lines: [] }];
    const out = withRelativeStrengthPane(base, dates, [50, 50.5, 55], line);
    expect(out.panes.length).toBe(2);
    expect(out.panes[0].title).toBe('RSI');
    const pane = out.panes[1];
    expect(pane.title).toBe('Sức mạnh tương đối (mã ÷ VN-Index, 100 = phiên đầu khoảng đã chọn)');
    expect(pane.lines[0].values[0]).toBeCloseTo(100, 6);
    expect(pane.lines[0].values[2]!).toBeCloseTo(110, 6);
    expect(pane.guides).toEqual([{ value: 100, label: 'Bằng thị trường' }]);
    expect(base.panes.length).toBe(1);
  });

  it('không có đường so sánh, hoặc không tính được điểm nào: trả nguyên bố cục (cùng tham chiếu)', () => {
    const base = empty();
    expect(withRelativeStrengthPane(base, dates, [50, 51, 52], null)).toBe(base);
    expect(withRelativeStrengthPane(base, dates, [0, 0, 0], line)).toBe(base);
  });
});
