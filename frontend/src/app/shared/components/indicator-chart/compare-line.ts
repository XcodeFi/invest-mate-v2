import { IndicatorChartCompareLine } from './indicator-chart.types';

/**
 * Xếp các điểm của đường so sánh vào đúng vị trí của `dates` (khớp theo 10 ký tự đầu YYYY-MM-DD).
 * Ngày không có điểm là null (không phải 0); điểm không hữu hạn bị bỏ. Không điểm nào khớp thì trả null: coi như không so sánh.
 */
export function alignCompare(dates: string[], line: IndicatorChartCompareLine | null | undefined): (number | null)[] | null {
  if (!line || !line.points?.length) return null;
  const byDay = new Map<string, number>();
  for (const p of line.points) {
    if (Number.isFinite(p.value)) byDay.set((p.time ?? '').substring(0, 10), p.value);
  }
  let matched = 0;
  const out = dates.map(d => {
    const v = byDay.get((d ?? '').substring(0, 10));
    if (v === undefined) return null;
    matched++;
    return v;
  });
  return matched > 0 ? out : null;
}

/**
 * Sức mạnh tương đối = giá mã / đường so sánh, chuẩn hoá về 100 ở phiên đầu có cả hai (tăng = mạnh hơn đường so sánh).
 * Phiên thiếu một bên, hoặc có giá trị ≤ 0, là null: không chia cho 0 và không bịa điểm.
 */
export function relativeStrength(dates: string[], closes: number[], line: IndicatorChartCompareLine | null | undefined): (number | null)[] {
  const aligned = alignCompare(dates, line);
  const out: (number | null)[] = dates.map(() => null);
  if (!aligned) return out;
  let base: number | null = null;
  for (let i = 0; i < dates.length; i++) {
    const c = closes[i];
    const x = aligned[i];
    if (!(Number.isFinite(c) && c > 0) || x === null || !(x > 0)) continue;
    const ratio = c / x;
    base ??= ratio;
    out[i] = (ratio / base) * 100;
  }
  return out;
}

/** "+8,91%" / "−0,05%": dấu rõ ràng và hai chữ số lẻ kiểu vi-VN. Đối số đã là phần trăm (8,91 nghĩa là 8,91%). */
export function formatPercent(percent: number): string {
  const sign = percent >= 0 ? '+' : '−';
  return `${sign}${Math.abs(percent).toLocaleString('vi-VN', { minimumFractionDigits: 2, maximumFractionDigits: 2 })}%`;
}
