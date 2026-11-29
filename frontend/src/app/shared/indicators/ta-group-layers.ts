import { TechnicalAnalysis, TechnicalSeries } from '../../core/services/market-data.service';
import {
  GroupLayers, GuideLine, LineLayer, PaneLayer, PriceLineLayer
} from '../components/indicator-chart/indicator-chart.types';

/** Sáu khối của panel Phân tích kỹ thuật — trùng giá trị data-group trên tiêu đề khối. */
export type TaGroup = 'tong-hop' | 'xu-huong' | 'dong-luong' | 'bien-dong' | 'dong-tien' | 'moc-gia';

/** Sáu nhóm chỉ báo, theo thứ tự hiện trên thanh chọn (trang Thị trường và trang Dòng thời gian mã dùng chung). */
export const TA_GROUPS: readonly { key: TaGroup; label: string }[] = [
  { key: 'tong-hop', label: '🎯 Tổng hợp' },
  { key: 'xu-huong', label: '📈 Xu hướng' },
  { key: 'dong-luong', label: '⚡ Động lượng' },
  { key: 'bien-dong', label: '📏 Biến động' },
  { key: 'dong-tien', label: '💰 Dòng tiền' },
  { key: 'moc-gia', label: '🧱 Mốc giá' },
];

export type { GroupLayers, GuideLine, LineLayer, PaneLayer, PriceLineLayer };

const NO_DATA = 'Không đủ dữ liệu';

const COLOR = {
  ema20: '#2563eb',
  ema50: '#f59e0b',
  ema200: '#0d9488',
  bandOuter: '#94a3b8',
  bandMiddle: '#64748b',
  adx: '#7c3aed',
  plusDi: '#16a34a',
  minusDi: '#dc2626',
  rsi: '#7c3aed',
  macd: '#2563eb',
  macdSignal: '#f59e0b',
  macdHist: '#94a3b8',
  stochK: '#2563eb',
  stochD: '#f59e0b',
  atr: '#0891b2',
  volume: '#94a3b8',
  volumeSma: '#f59e0b',
  obv: '#2563eb',
  mfi: '#7c3aed',
  donchianHigh20: '#ec4899',
  donchianHigh55: '#a855f7',
  exitLow10: '#f97316',
  exitLow20: '#14b8a6',
};

/**
 * Màu cột dòng tiền: mua ròng xanh, bán ròng đỏ, thoả thuận trung tính (không có hướng). Là đồ hoạ nên cần >= 3:1 với nền biểu đồ ở cả sáng (#ffffff) và tối (#111827);
 * test ghim điều này. Nghĩa luôn có chữ trong chú giải ("xanh = mua ròng"), không chỉ màu.
 */
export const FLOW_COLORS = { buy: '#16a34a', sell: '#dc2626', neutral: '#64748b' } as const;

const BILLION = 1_000_000_000;

/** "19/11/2026" từ ngày ISO; không đọc được thì chuỗi gốc (không bao giờ ném lỗi). */
function dayText(iso: string | null | undefined): string {
  const m = /^(\d{4})-(\d{2})-(\d{2})/.exec(iso ?? '');
  return m ? `${m[3]}/${m[2]}/${m[1]}` : (iso ?? '');
}

/** Đồng đầy đủ → tỷ đồng, hai chữ số lẻ; null giữ nguyên (ngày thiếu dữ liệu, không phải 0). */
const toBillions = (values: (number | null)[]): (number | null)[] =>
  values.map(v => (v === null || v === undefined ? null : Math.round(v / BILLION * 100) / 100));

/** Các tầng dòng tiền khối ngoại, tự doanh, thoả thuận (chỉ khi backend báo flowStatus = ok); trạng thái khác thì một ghi chú êm, không bao giờ là lỗi. */
function flowPanes(s: TechnicalSeries, out: GroupLayers): void {
  if (s.flowStatus === 'unavailable') { out.notes.push('Nguồn dòng tiền khối ngoại và tự doanh tạm không có.'); return; }
  if (s.flowStatus === 'pending') { out.notes.push('Đang lấy dữ liệu dòng tiền khối ngoại và tự doanh, có sau lượt làm mới kế tiếp (tối đa ~15 phút trong giờ làm việc).'); return; }
  if (s.flowStatus === 'none') { out.notes.push('Chưa có dữ liệu dòng tiền khối ngoại và tự doanh cho mã này.'); return; }
  if (s.flowStatus !== 'ok') return;   // backend cũ: không đổi gì

  const signed = (title: string, label: string, raw: (number | null)[] | undefined) => {
    const values = toBillions(raw ?? []);
    if (!hasData(values)) { out.notes.push(`${title}: ${NO_DATA}`); return; }
    out.panes.push({
      title,
      lines: [{
        label: `${label} (xanh = mua ròng, đỏ = bán ròng)`, values, color: FLOW_COLORS.buy, kind: 'histogram',
        colors: values.map(v => (v === null ? null : v >= 0 ? FLOW_COLORS.buy : FLOW_COLORS.sell))
      }]
    });
  };
  signed('Khối ngoại ròng (tỷ đồng)', 'Khối ngoại ròng', s.foreignNetVal);
  signed('Tự doanh ròng (tỷ đồng)', 'Tự doanh ròng', s.propNetVal);

  const put = toBillions(s.putThroughVal ?? []);
  if (hasData(put)) {
    out.panes.push({ title: 'Thoả thuận (tỷ đồng)', lines: [{ label: 'Giá trị thoả thuận (không có hướng mua bán)', values: put, color: FLOW_COLORS.neutral, kind: 'histogram' }] });
  } else {
    out.notes.push(`Thoả thuận (tỷ đồng): ${NO_DATA}`);
  }
  out.notes.push(`Khối ngoại và tự doanh: SỰ THẬT đã công bố (không phải suy luận), dữ liệu đến ngày ${dayText(s.flowAsOf)}. Cho biết ai đã giao dịch, không cho biết ai đúng.`);
}

/** Vạch tham chiếu dùng chung: trên ngưỡng trên là quá mua, dưới ngưỡng dưới là quá bán. */
const overboughtOversold = (high: number, low: number): GuideLine[] => [
  { value: high, label: 'Quá mua' },
  { value: low, label: 'Quá bán' },
];

const hasData = (values: (number | null)[]): boolean => values.some(v => v !== null && v !== undefined);

const empty = (): GroupLayers => ({ overlays: [], panes: [], priceLines: [], notes: [] });

/**
 * Giữ các đường có dữ liệu; mỗi đường toàn null thì thành một ghi chú "<tên>: Không đủ dữ liệu".
 * Tầng không còn đường nào có dữ liệu thì bị bỏ, và ghi chú lấy theo tên tầng thay vì lặp từng đường.
 */
function keepWithData(lines: LineLayer[], notes: string[]): LineLayer[] {
  const kept = lines.filter(l => hasData(l.values));
  lines.filter(l => !hasData(l.values)).forEach(l => notes.push(`${l.label}: ${NO_DATA}`));
  return kept;
}

function pane(title: string, lines: LineLayer[], notes: string[], guides?: GuideLine[]): PaneLayer | null {
  if (!lines.some(l => hasData(l.values))) {
    notes.push(`${title}: ${NO_DATA}`);
    return null;
  }
  const kept = keepWithData(lines, notes);
  return { title, lines: kept, ...(guides ? { guides } : {}) };
}

/**
 * Ánh xạ nhóm chỉ báo → lớp vẽ. Hàm thuần: không đụng DOM hay HTTP.
 * `group === null` (chưa chọn nhóm nào) → mọi mảng rỗng, chỉ còn nến.
 */
export function buildGroupLayers(group: TaGroup | null, s: TechnicalSeries, a: TechnicalAnalysis): GroupLayers {
  const out = empty();
  if (group === null) return out;

  const addPane = (p: PaneLayer | null) => { if (p) out.panes.push(p); };

  switch (group) {
    case 'tong-hop': {
      if (a.suggestedEntry === undefined || a.suggestedEntry === null) {
        out.notes.push('Chưa có gợi ý giao dịch');
        break;
      }
      out.priceLines.push({ label: 'Giá vào', price: a.suggestedEntry });
      if (a.suggestedStopLoss != null) out.priceLines.push({ label: 'Cắt lỗ', price: a.suggestedStopLoss });
      if (a.suggestedTarget != null) out.priceLines.push({ label: 'Chốt lời', price: a.suggestedTarget });
      break;
    }

    case 'xu-huong': {
      out.overlays = keepWithData([
        { label: 'EMA 20 (TB 20 phiên)', values: s.ema20, color: COLOR.ema20 },
        { label: 'EMA 50 (TB 50 phiên)', values: s.ema50, color: COLOR.ema50 },
        // Backend cũ không gửi ema200: bỏ hẳn (không ghi chú) để biểu đồ giữ nguyên như trước.
        ...(s.ema200 ? [{ label: 'EMA 200 (TB 200 phiên)', values: s.ema200, color: COLOR.ema200 }] : []),
      ], out.notes);
      addPane(pane('ADX 14 (độ mạnh)', [
        { label: 'ADX 14', values: s.adx, color: COLOR.adx },
        { label: '+DI 14 (lực tăng)', values: s.plusDi, color: COLOR.plusDi },
        { label: '−DI 14 (lực giảm)', values: s.minusDi, color: COLOR.minusDi },
      ], out.notes, [{ value: 25, label: 'Có xu hướng' }]));
      break;
    }

    case 'dong-luong': {
      addPane(pane('RSI 14 (sức mạnh)', [{ label: 'RSI 14', values: s.rsi14, color: COLOR.rsi }], out.notes, overboughtOversold(70, 30)));
      addPane(pane('MACD 12 26 9', [
        { label: 'Histogram', values: s.macdHistogram, color: COLOR.macdHist, kind: 'histogram' },
        { label: 'MACD 12 26', values: s.macdLine, color: COLOR.macd },
        { label: 'Signal 9 (tín hiệu)', values: s.macdSignal, color: COLOR.macdSignal },
      ], out.notes));
      addPane(pane('Stoch 14 3 (dao động)', [
        { label: '%K 14 (nhanh)', values: s.stochK, color: COLOR.stochK },
        { label: '%D 3 (chậm)', values: s.stochD, color: COLOR.stochD },
      ], out.notes, overboughtOversold(80, 20)));
      break;
    }

    case 'bien-dong': {
      out.overlays = keepWithData([
        { label: 'Bollinger 20 2 trên', values: s.bollingerUpper, color: COLOR.bandOuter },
        { label: 'Bollinger 20 2 giữa', values: s.bollingerMiddle, color: COLOR.bandMiddle },
        { label: 'Bollinger 20 2 dưới', values: s.bollingerLower, color: COLOR.bandOuter },
      ], out.notes);
      addPane(pane('ATR 14 (biên độ)', [{ label: 'ATR 14', values: s.atr14, color: COLOR.atr }], out.notes));
      break;
    }

    case 'dong-tien': {
      addPane(pane('Khối lượng', [
        { label: 'Khối lượng', values: s.volume, color: COLOR.volume, kind: 'histogram' },
        { label: 'KL SMA 20', values: s.volumeSma20, color: COLOR.volumeSma },
      ], out.notes));
      addPane(pane('OBV (dòng tiền tích luỹ)', [{ label: 'OBV', values: s.obv, color: COLOR.obv }], out.notes));
      addPane(pane('MFI 14 (dòng tiền)', [{ label: 'MFI 14', values: s.mfi14, color: COLOR.mfi }], out.notes, overboughtOversold(80, 20)));
      flowPanes(s, out);
      break;
    }

    case 'moc-gia': {
      // Kênh Donchian (đỉnh/đáy các phiên TRƯỚC): backend cũ không gửi thì bỏ hẳn, không ghi chú.
      out.overlays = keepWithData([
        ...(s.donchian20High ? [{ label: 'Donchian: đỉnh 20 phiên', values: s.donchian20High, color: COLOR.donchianHigh20 }] : []),
        ...(s.donchian55High ? [{ label: 'Donchian: đỉnh 55 phiên', values: s.donchian55High, color: COLOR.donchianHigh55 }] : []),
        ...(s.exitLow10 ? [{ label: 'Thoát: đáy 10 phiên', values: s.exitLow10, color: COLOR.exitLow10 }] : []),
        ...(s.donchian20Low ? [{ label: 'Thoát: đáy 20 phiên', values: s.donchian20Low, color: COLOR.exitLow20 }] : []),
      ], out.notes);
      (a.supportLevels ?? []).forEach((price, i) => out.priceLines.push({ label: `Hỗ trợ ${i + 1}`, price }));
      (a.resistanceLevels ?? []).forEach((price, i) => out.priceLines.push({ label: `Kháng cự ${i + 1}`, price }));
      const fib = a.fibonacci;
      if (fib) {
        out.priceLines.push(
          { label: 'Đỉnh swing', price: fib.swingHigh },
          { label: 'Fib 23.6%', price: fib.retracement236 },
          { label: 'Fib 38.2%', price: fib.retracement382 },
          { label: 'Fib 50%', price: fib.retracement500 },
          { label: 'Fib 61.8%', price: fib.retracement618 },
          { label: 'Fib 78.6%', price: fib.retracement786 },
          { label: 'Đáy swing', price: fib.swingLow },
        );
      }
      if (a.week52High != null) out.priceLines.push({ label: 'Đỉnh 52 tuần', price: a.week52High });
      if (a.week52Low != null) out.priceLines.push({ label: 'Đáy 52 tuần', price: a.week52Low });
      if (out.priceLines.length === 0) out.notes.push('Chưa có mốc giá');
      break;
    }
  }

  return out;
}
