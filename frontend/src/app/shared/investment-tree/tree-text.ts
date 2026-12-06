import { InvestmentTreeDto } from '../../core/services/investment-tree.service';

const MINUS = '−';

function finite(n: number | null | undefined): n is number {
  return typeof n === 'number' && Number.isFinite(n);
}

/** Phần trăm kiểu Việt: dấu rõ ràng, dấu phẩy thập phân, một chữ số. Không có số thì "—", không bao giờ "NaN%". */
export function fmtPct(n: number | null | undefined): string {
  if (!finite(n)) return '—';
  const r = Math.round(n * 10) / 10;
  const sign = r > 0 ? '+' : r < 0 ? MINUS : '';
  return sign + Math.abs(r).toFixed(1).replace('.', ',') + '%';
}

export function fmtMoney(n: number | null | undefined): string {
  if (!finite(n)) return '—';
  const r = Math.round(n);
  const sign = r > 0 ? '+' : r < 0 ? MINUS : '';
  return sign + Math.abs(r).toString().replace(/\B(?=(\d{3})+(?!\d))/g, '.') + ' ₫';
}

/** Ghi chú in cạnh một lợi suất < −100% (người chỉ mua không thể lỗ quá mức đó): số vẫn in thật, không giấu, không sửa. */
export const SUSPECT_NOTE = '(bất thường — kiểm tra dữ liệu nạp/rút)';

function withNote(text: string, suspect: boolean): string {
  return suspect ? `${text} ${SUSPECT_NOTE}` : text;
}

function monthPart(dto: InvestmentTreeDto): string {
  if (!finite(dto.mtdReturn)) return ' · Chưa đủ dữ liệu tháng này';
  const vn = finite(dto.vnIndexMtd) ? ` (VN-Index ${fmtPct(dto.vnIndexMtd)})` : '';
  return ` · Tháng này ${withNote(fmtPct(dto.mtdReturn), dto.mtdSuspect)}${vn}`;
}

/** Dòng trạng thái: luôn in con số thật của kênh kết quả; cắt lỗ bị bỏ qua đứng đầu nhưng không thay số tháng này. */
export function statusLine(dto: InvestmentTreeDto): string {
  if (dto.breachedSymbols.length > 0) {
    return `Cắt lỗ bị bỏ qua: ${dto.breachedSymbols.join(', ')}${monthPart(dto)}`;
  }
  if (dto.growthState === 'Seedling') return 'Chưa có kết quả';
  if (dto.growthState === 'Young') return `Cây non — chưa đủ 12 tháng dữ liệu${monthPart(dto)}`;
  const twr = finite(dto.twr12m) ? `12 tháng ${withNote(fmtPct(dto.twr12m), dto.twr12mSuspect)}` : '12 tháng: chưa tính được';
  return twr + monthPart(dto);
}

/** Dòng thời tiết; ẩn khi có cắt lỗ bị bỏ qua (không có cớ "do thị trường") hoặc khi không có dữ liệu thị trường. */
export function weatherLine(dto: InvestmentTreeDto): string | null {
  if (dto.weatherTextSuppressed) return null;
  switch (dto.weather) {
    case 'sunny': return 'Trời nắng — VN-Index đang thuận';
    case 'cloudy': return 'Trời nhiều mây — VN-Index đi ngang';
    case 'storm': return 'Trời giông — VN-Index đang nghịch';
    default: return null;
  }
}

function vnDayMonth(iso: string): string | null {
  const t = Date.parse(iso);
  if (!Number.isFinite(t)) return null;
  const d = new Date(t + 7 * 3600 * 1000);
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${pad(d.getUTCDate())}/${pad(d.getUTCMonth() + 1)}`;
}

export function staleBadge(dto: InvestmentTreeDto): string | null {
  if (!dto.isStale) return null;
  const day = dto.latestSnapshotDate ? vnDayMonth(dto.latestSnapshotDate) : null;
  return day ? `Dữ liệu cũ (${day})` : 'Dữ liệu cũ';
}

export function careLine(dto: InvestmentTreeDto): string {
  return `Tưới ${Math.max(0, Math.min(14, dto.careDays))}/14 ngày`;
}

/** Tóm tắt bằng lời cho trình đọc màn hình. */
export function ariaSummary(dto: InvestmentTreeDto): string {
  const parts = [`Cây đầu tư. ${statusLine(dto)}`];
  parts.push(`${dto.branches} cành, ${dto.roots.lessons + dto.roots.reviews} rễ, ${careLine(dto).toLowerCase()}`);
  const stale = staleBadge(dto);
  if (stale) parts.push(stale);
  const weather = weatherLine(dto);
  if (weather) parts.push(weather);
  return parts.join('. ') + '.';
}
