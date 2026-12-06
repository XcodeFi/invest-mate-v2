/**
 * Danh sách cảm xúc duy nhất của nhật ký. Khớp bộ chuẩn của backend
 * (`JournalEmotion.Canonical`, xem ADR-0031) và bộ mà BehavioralAnalysisService so khớp.
 * Backend từ chối giá trị ngoài bộ này (400), nên mọi ô chọn cảm xúc phải đi qua đây.
 */
export interface JournalEmotionOption {
  /** Giá trị gửi lên backend. */
  value: string;
  /** Nhãn hiển thị. */
  label: string;
}

export const JOURNAL_EMOTIONS: readonly JournalEmotionOption[] = [
  { value: 'Tự tin', label: '😎 Tự tin' },
  { value: 'Bình tĩnh', label: '😌 Bình tĩnh' },
  { value: 'Hào hứng', label: '🤩 Hào hứng' },
  { value: 'Lo lắng', label: '😟 Lo lắng' },
  { value: 'Sợ hãi', label: '😰 Sợ hãi' },
  { value: 'Tham lam', label: '🤑 Tham lam' },
  { value: 'FOMO', label: '😱 FOMO' }
];

// Nhật ký cũ (TradeJournal) lưu tiếng Anh; "Hưng phấn" là nhãn cũ của wizard.
const ALIASES: Record<string, string> = {
  confident: 'Tự tin',
  calm: 'Bình tĩnh',
  excited: 'Hào hứng',
  'hưng phấn': 'Hào hứng',
  anxious: 'Lo lắng',
  fearful: 'Sợ hãi',
  greedy: 'Tham lam'
};

/**
 * Đổi bí danh / chữ hoa-thường về giá trị chuẩn. Trống → ''. Chuỗi lạ giữ nguyên (để hiển thị dữ liệu cũ;
 * khi ghi thì backend sẽ từ chối).
 */
export function normalizeJournalEmotion(value: string | null | undefined): string {
  const v = (value ?? '').trim();
  if (!v) return '';
  const lower = v.toLowerCase();
  const canonical = JOURNAL_EMOTIONS.find(e => e.value.toLowerCase() === lower);
  if (canonical) return canonical.value;
  return ALIASES[lower] ?? v;
}

/** Nhãn có biểu tượng cho một giá trị (đã hoặc chưa chuẩn hoá). */
export function journalEmotionLabel(value: string | null | undefined): string {
  const n = normalizeJournalEmotion(value);
  return JOURNAL_EMOTIONS.find(e => e.value === n)?.label ?? n;
}
