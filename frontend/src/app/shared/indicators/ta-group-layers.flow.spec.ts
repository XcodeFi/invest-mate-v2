import { TechnicalAnalysis, TechnicalSeries } from '../../core/services/market-data.service';
import { buildGroupLayers, FLOW_COLORS } from './ta-group-layers';
import { sliceSeriesFrom } from './slice-series';

const N = 10;
const nums = (): number[] => Array.from({ length: N }, (_, i) => 100 + i);
const filled = (): (number | null)[] => nums();
const dates = () => Array.from({ length: N }, (_, i) => `2026-11-${String(10 + i).padStart(2, '0')}T00:00:00Z`);

function series(over: Partial<TechnicalSeries> = {}): TechnicalSeries {
  return {
    symbol: 'FPT', dates: dates(), open: nums(), high: nums(), low: nums(), close: nums(), volume: nums(),
    ema20: filled(), ema50: filled(), ema200: filled(), bollingerUpper: filled(), bollingerMiddle: filled(), bollingerLower: filled(),
    rsi14: filled(), stochK: filled(), stochD: filled(), macdLine: filled(), macdSignal: filled(), macdHistogram: filled(),
    adx: filled(), plusDi: filled(), minusDi: filled(), atr14: filled(), obv: filled(), mfi14: filled(), volumeSma20: filled(),
    ...over,
  };
}
const analysis = {} as TechnicalAnalysis;

const flowSeries = (over: Partial<TechnicalSeries> = {}) => series({
  flowStatus: 'ok', flowAsOf: '2026-11-19T00:00:00Z',
  foreignNetVal: [null, 1_500_000_000, -2_340_000_000, 0, 5_000_000_000, null, null, null, null, -700_000_000],
  propNetVal: [100_000_000, null, -50_000_000, 200_000_000, null, null, null, null, null, 30_000_000],
  putThroughVal: [null, 12_000_000_000, null, null, 4_000_000_000, null, null, null, null, null],
  ...over,
});

const layers = (s: TechnicalSeries) => buildGroupLayers('dong-tien', s, analysis);
const titles = (s: TechnicalSeries) => layers(s).panes.map(p => p.title);

describe('Dòng tiền khối ngoại và tự doanh trên biểu đồ (FIFO #18 F2a)', () => {
  it('adds three flow panes AFTER volume, OBV and MFI when the flow is ok', () => {
    expect(titles(flowSeries())).toEqual([
      'Khối lượng', 'OBV (dòng tiền tích luỹ)', 'MFI 14 (dòng tiền)',
      'Khối ngoại ròng (tỷ đồng)', 'Tự doanh ròng (tỷ đồng)', 'Thoả thuận (tỷ đồng)',
    ]);
  });

  it('shows values in billions of dong (full VND / 1e9, two decimals) and keeps null as null, never 0', () => {
    const foreign = layers(flowSeries()).panes[3].lines[0];

    expect(foreign.kind).toBe('histogram');
    expect(foreign.values).toEqual([null, 1.5, -2.34, 0, 5, null, null, null, null, -0.7]);
    expect(foreign.values[0]).toBeNull();
    expect(foreign.values[3]).toBe(0);
  });

  it('colours each bar by its sign: net buy green, net sell red, a missing day gets no colour', () => {
    const line = layers(flowSeries()).panes[3].lines[0];

    expect(line.colors).toEqual([null, FLOW_COLORS.buy, FLOW_COLORS.sell, FLOW_COLORS.buy, FLOW_COLORS.buy, null, null, null, null, FLOW_COLORS.sell]);
    const prop = layers(flowSeries()).panes[4].lines[0];
    expect(prop.colors![2]).toBe(FLOW_COLORS.sell);
    expect(prop.colors![3]).toBe(FLOW_COLORS.buy);
  });

  it('the put-through pane has one neutral colour for every bar (no direction is published)', () => {
    const put = layers(flowSeries()).panes[5].lines[0];

    expect(put.values).toEqual([null, 12, null, null, 4, null, null, null, null, null]);
    expect(put.color).toBe(FLOW_COLORS.neutral);
    expect(put.colors).toBeUndefined();
  });

  it('the legend names the colours in words, not only by colour', () => {
    const foreign = layers(flowSeries()).panes[3].lines[0];

    expect(foreign.label).toContain('xanh = mua ròng');
    expect(foreign.label).toContain('đỏ = bán ròng');
  });

  it('notes say it is a published FACT, up to which date, and that it shows who traded, not who is right', () => {
    const notes = layers(flowSeries()).notes.join(' ');

    expect(notes).toContain('SỰ THẬT đã công bố');
    expect(notes).toContain('19/11/2026');
    expect(notes).toContain('không cho biết ai đúng');
  });

  it('a source that is down hides the panes quietly with one plain note, never an error', () => {
    const l = layers(series({ flowStatus: 'unavailable' }));

    expect(l.panes.map(p => p.title)).toEqual(['Khối lượng', 'OBV (dòng tiền tích luỹ)', 'MFI 14 (dòng tiền)']);
    expect(l.notes).toEqual(['Nguồn dòng tiền khối ngoại và tự doanh tạm không có.']);
  });

  it('a symbol without stored flow says so in one note and draws no flow pane', () => {
    const l = layers(series({ flowStatus: 'none' }));

    expect(l.panes.length).toBe(3);
    expect(l.notes).toEqual(['Chưa có dữ liệu dòng tiền khối ngoại và tự doanh cho mã này.']);
  });

  it('a symbol whose flow is being fetched says so in one plain note and draws no flow pane', () => {
    const l = layers(series({ flowStatus: 'pending' }));

    expect(l.panes.length).toBe(3);
    expect(l.notes).toEqual(['Đang lấy dữ liệu dòng tiền khối ngoại và tự doanh, có sau lượt làm mới kế tiếp (tối đa ~15 phút trong giờ làm việc).']);
  });

  it('pending is not an error: no flow pane, and the note differs from the "none" note so the user can tell the two apart', () => {
    const pending = layers(series({ flowStatus: 'pending' })).notes[0];
    const none = layers(series({ flowStatus: 'none' })).notes[0];

    expect(pending).not.toBe(none);
    expect(pending).toContain('Đang lấy');
  });

  it('an older backend that sends no flow fields changes nothing (no panes, no note)', () => {
    const l = layers(series());

    expect(l.panes.length).toBe(3);
    expect(l.notes).toEqual([]);
  });

  it('a flow series that is all null in one pane drops only that pane with the standard note', () => {
    const l = layers(flowSeries({ propNetVal: Array(N).fill(null) }));

    expect(l.panes.map(p => p.title)).not.toContain('Tự doanh ròng (tỷ đồng)');
    expect(l.panes.map(p => p.title)).toContain('Khối ngoại ròng (tỷ đồng)');
    expect(l.notes).toContain('Tự doanh ròng (tỷ đồng): Không đủ dữ liệu');
  });

  it('an empty put-through series (flow ok) says so in a note and draws no put-through pane', () => {
    const l = layers(flowSeries({ putThroughVal: Array(N).fill(null) }));

    expect(l.panes.map(p => p.title)).not.toContain('Thoả thuận (tỷ đồng)');
    expect(l.notes).toContain('Thoả thuận (tỷ đồng): Không đủ dữ liệu');
    expect(l.panes.map(p => p.title)).toContain('Khối ngoại ròng (tỷ đồng)');
  });

  it('a missing put-through array behaves the same as an empty one', () => {
    const l = layers(flowSeries({ putThroughVal: undefined }));

    expect(l.panes.map(p => p.title)).not.toContain('Thoả thuận (tỷ đồng)');
    expect(l.notes).toContain('Thoả thuận (tỷ đồng): Không đủ dữ liệu');
  });

  it('the put-through no-data note does NOT show when there is put-through data', () => {
    const l = layers(flowSeries());

    expect(l.notes.join(' ')).not.toContain('Thoả thuận (tỷ đồng): Không đủ dữ liệu');
    expect(l.panes.map(p => p.title)).toContain('Thoả thuận (tỷ đồng)');
  });

  it('other groups never get flow panes', () => {
    for (const g of ['tong-hop', 'xu-huong', 'dong-luong', 'bien-dong', 'moc-gia'] as const) {
      expect(buildGroupLayers(g, flowSeries(), analysis).panes.map(p => p.title).join()).not.toContain('Khối ngoại');
    }
  });

  it('the flow arrays are cut with the prices when the display range is shorter than the fetched series', () => {
    const cut = sliceSeriesFrom(flowSeries(), '2026-11-15');

    expect(cut.dates.length).toBe(5);
    expect(cut.foreignNetVal!.length).toBe(5);
    expect(cut.propNetVal!.length).toBe(5);
    expect(cut.putThroughVal!.length).toBe(5);
    expect(cut.foreignNetVal![4]).toBe(-700_000_000);
    expect(cut.flowStatus).toBe('ok');
  });

  /** Màu đồ hoạ (cột) cần tương phản >= 3:1 với nền biểu đồ ở cả hai chế độ (WCAG 1.4.11). */
  const lum = (hex: string): number => {
    const [r, g, b] = [1, 3, 5].map(i => parseInt(hex.substring(i, i + 2), 16) / 255)
      .map(v => (v <= 0.03928 ? v / 12.92 : Math.pow((v + 0.055) / 1.055, 2.4)));
    return 0.2126 * r + 0.7152 * g + 0.0722 * b;
  };
  const ratio = (a: string, b: string): number => {
    const [hi, lo] = [lum(a), lum(b)].sort((x, y) => y - x);
    return (hi + 0.05) / (lo + 0.05);
  };

  it('the bar colours reach 3:1 against the light (#ffffff) and the dark (#111827) chart background', () => {
    for (const [name, color] of Object.entries(FLOW_COLORS)) {
      expect(ratio(color, '#ffffff')).withContext(`sáng ${name}`).toBeGreaterThanOrEqual(3);
      expect(ratio(color, '#111827')).withContext(`tối ${name}`).toBeGreaterThanOrEqual(3);
    }
  });
});
