/** Khoá localStorage nhớ các mã đã mở gần đây ở trang Dòng thời gian mã. */
export const RECENT_SYMBOLS_KEY = 'imv2.timeline.recent';
export const MAX_RECENT_SYMBOLS = 8;

const VALID = /^[A-Z0-9]{1,10}$/;

/** Mã chuẩn hoá (cắt, chữ hoa) hoặc null nếu không hợp lệ (chỉ chữ và số, tối đa 10 ký tự). */
export function normalizeSymbol(raw: string | null | undefined): string | null {
  const s = (raw ?? '').trim().toUpperCase();
  return VALID.test(s) ? s : null;
}

/** Mã đã mở gần đây, mới nhất trước. Mọi truy cập localStorage nằm trong try/catch (chế độ riêng tư, dữ liệu hỏng): hỏng thì coi như rỗng. */
export function readRecentSymbols(): string[] {
  try {
    const parsed: unknown = JSON.parse(localStorage.getItem(RECENT_SYMBOLS_KEY) ?? '[]');
    if (!Array.isArray(parsed)) return [];
    const seen = new Set<string>();
    const out: string[] = [];
    for (const item of parsed) {
      const s = typeof item === 'string' ? normalizeSymbol(item) : null;
      if (s && !seen.has(s)) { seen.add(s); out.push(s); }
      if (out.length >= MAX_RECENT_SYMBOLS) break;
    }
    return out;
  } catch { return []; }
}

/** Đưa mã lên đầu danh sách (bỏ trùng, tối đa 8). Không ném lỗi khi lưu trữ bị chặn. */
export function pushRecentSymbol(raw: string | null | undefined): void {
  const s = normalizeSymbol(raw);
  if (!s) return;
  try {
    const next = [s, ...readRecentSymbols().filter(x => x !== s)].slice(0, MAX_RECENT_SYMBOLS);
    localStorage.setItem(RECENT_SYMBOLS_KEY, JSON.stringify(next));
  } catch { /* lưu trữ bị chặn: bỏ qua, danh sách gần đây chỉ là tiện ích */ }
}
