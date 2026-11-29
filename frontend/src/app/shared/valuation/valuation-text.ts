import { GrowthChange, IndustryComparison, IndustryMetric } from '../../core/services/market-data.service';

/** Ghi chú cố định: nhóm ngành chỉ có 11 mã cấp 1 nên so sánh thô (đo 29/11/2026). Hiện ở thẻ, bảng sàng lọc và MCP. */
export const INDUSTRY_NOTE = 'So sánh thô theo nhóm ngành cấp 1; chưa có ngành chi tiết.';

const num = (v: number, max = 1): string => v.toLocaleString('vi-VN', { maximumFractionDigits: max });

export function metricLabel(key: string): string {
  switch (key) {
    case 'pe4q': return 'P/E 4 quý';
    case 'pb4q': return 'P/B';
    case 'roe': return 'ROE';
    case 'marketCap': return 'Vốn hoá';
    default: return key;
  }
}

export function reasonText(reason: string | null | undefined): string {
  switch (reason) {
    case 'not_applicable_loss': return 'không áp dụng (lỗ hoặc vốn chủ âm)';
    case 'out_of_range': return 'ngoài khoảng so (trên 100)';
    case 'too_few_peers': return 'nhóm ngành quá ít mã để so';
    default: return 'chưa có dữ liệu';
  }
}

/** Thẻ chữ ngắn dưới một giá trị trong bảng: "nhóm ngành 9,8 · thấp hơn 29% · P20 (n=34)". Chữ, không chỉ màu. */
export function industryTag(m: IndustryMetric | undefined | null): string {
  if (!m) return '';
  if (!m.comparable) return m.reason === 'too_few_peers' ? `${reasonText(m.reason)} (n=${m.peerCount})` : reasonText(m.reason);
  const parts = [`nhóm ngành ${num(m.median ?? 0, 2)}`];
  if (m.vsMedianPct != null) {
    const abs = num(Math.abs(m.vsMedianPct));
    parts.push(m.vsMedianPct > 0 ? `cao hơn ${abs}%` : m.vsMedianPct < 0 ? `thấp hơn ${abs}%` : 'bằng trung vị');
  }
  parts.push(`P${m.percentile} (n=${m.peerCount})`);
  return parts.join(' · ');
}

export function capRankTag(c: IndustryComparison | undefined | null): string {
  return c?.hasGroup && c.capRank != null ? `lớn thứ ${c.capRank}/${c.groupSize} trong nhóm ngành` : '';
}

export function metric(c: IndustryComparison | undefined | null, key: string): IndustryMetric | undefined {
  return c?.metrics?.find(m => m.key === key);
}

/** Một dòng tăng trưởng: "+40% (56 tỷ so với 40 tỷ)"; cơ sở âm/gần 0 thì không có %, chỉ chênh tuyệt đối. */
export function growthText(g: GrowthChange | undefined | null): string {
  if (!g || g.status === 'unavailable') return 'chưa có dữ liệu để so';
  const cur = g.current != null ? `${num(g.current, 0)} tỷ` : '';
  const bas = g.base != null ? `${num(g.base, 0)} tỷ` : '';
  if (g.status === 'ok' && g.changePct != null) {
    const sign = g.changePct > 0 ? '+' : g.changePct < 0 ? '−' : '';
    return `${sign}${num(Math.abs(g.changePct))}% (${cur} so với ${bas})${g.huge ? ' · biến động rất lớn' : ''}`;
  }
  const abs = g.absChange != null ? `, chênh ${g.absChange > 0 ? '+' : g.absChange < 0 ? '−' : ''}${num(Math.abs(g.absChange), 0)} tỷ đồng` : '';
  return `không so được (cơ sở âm hoặc gần 0)${abs} (${cur} so với ${bas})`;
}
