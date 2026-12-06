import { JOURNAL_EMOTIONS, normalizeJournalEmotion } from './journal-emotions';

/**
 * Một danh sách cảm xúc cho cả ứng dụng, khớp bộ chuẩn của backend (JournalEmotion.Canonical) và bộ mà
 * BehavioralAnalysisService so khớp. Lệch một giá trị = mẫu hành vi hụt âm thầm hoặc backend trả 400.
 */
describe('journal-emotions', () => {
  it('đúng 7 giá trị tiếng Việt chuẩn, cùng thứ tự với backend', () => {
    expect(JOURNAL_EMOTIONS.map(e => e.value)).toEqual(
      ['Tự tin', 'Bình tĩnh', 'Hào hứng', 'Lo lắng', 'Sợ hãi', 'Tham lam', 'FOMO']);
  });

  it('mỗi giá trị có nhãn hiển thị chứa chính giá trị đó', () => {
    for (const e of JOURNAL_EMOTIONS) expect(e.label).toContain(e.value);
  });

  it('bí danh tiếng Anh và "Hưng phấn" đổi về giá trị chuẩn (nhật ký cũ đọc ra tiếng Anh)', () => {
    expect(normalizeJournalEmotion('Fearful')).toBe('Sợ hãi');
    expect(normalizeJournalEmotion('Confident')).toBe('Tự tin');
    expect(normalizeJournalEmotion('Calm')).toBe('Bình tĩnh');
    expect(normalizeJournalEmotion('Excited')).toBe('Hào hứng');
    expect(normalizeJournalEmotion('Hưng phấn')).toBe('Hào hứng');
    expect(normalizeJournalEmotion('Anxious')).toBe('Lo lắng');
    expect(normalizeJournalEmotion('Greedy')).toBe('Tham lam');
    expect(normalizeJournalEmotion('  fomo ')).toBe('FOMO');
  });

  it('giá trị chuẩn giữ nguyên, trống thành chuỗi rỗng, chuỗi lạ giữ nguyên để hiển thị', () => {
    expect(normalizeJournalEmotion('Sợ hãi')).toBe('Sợ hãi');
    expect(normalizeJournalEmotion('')).toBe('');
    expect(normalizeJournalEmotion(null)).toBe('');
    expect(normalizeJournalEmotion('Vui vẻ')).toBe('Vui vẻ');
  });
});
