import { TechnicalSeries } from '../../core/services/market-data.service';
import { relativeStrength } from '../../shared/components/indicator-chart/compare-line';
import { GroupLayers, IndicatorChartCompareLine } from '../../shared/components/indicator-chart/indicator-chart.types';

export const COMPARE_LABEL = 'VN-Index';

/**
 * Đường so sánh VN-Index cho biểu đồ giá: chuỗi VN-Index (điểm chỉ số do backend đã quy đổi, không chia ở giao diện) cắt từ ngày
 * bắt đầu khung nhìn. Điểm không dương hoặc không hữu hạn bị bỏ (không bịa điểm). Không còn điểm nào thì null: coi như không so sánh.
 */
export function buildCompareLine(symbol: string, index: TechnicalSeries | null, fromDay: string): IndicatorChartCompareLine | null {
  if (!index?.dates?.length) return null;
  const points: { time: string; value: number }[] = [];
  index.dates.forEach((d, i) => {
    const day = (d ?? '').substring(0, 10);
    const v = index.close[i];
    if (day >= fromDay && Number.isFinite(v) && v > 0) points.push({ time: day, value: v });
  });
  return points.length ? { label: COMPARE_LABEL, stockLabel: symbol, points } : null;
}

/** Thêm tầng "Sức mạnh tương đối" (giá mã ÷ VN-Index, 100 ở phiên đầu) dưới các tầng sẵn có; không tính được điểm nào thì trả nguyên bố cục. */
export function withRelativeStrengthPane(layers: GroupLayers, dates: string[], closes: number[], line: IndicatorChartCompareLine | null): GroupLayers {
  if (!line) return layers;
  const values = relativeStrength(dates, closes, line);
  if (!values.some(v => v !== null)) return layers;
  return {
    ...layers,
    panes: [...layers.panes, {
      title: 'Sức mạnh tương đối (mã ÷ VN-Index, 100 = phiên đầu khoảng đã chọn)',
      lines: [{ label: `Mã ÷ ${COMPARE_LABEL}`, values }],
      guides: [{ value: 100, label: 'Bằng thị trường' }]
    }]
  };
}
