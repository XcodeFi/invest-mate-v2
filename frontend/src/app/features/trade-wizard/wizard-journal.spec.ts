import { buildWizardJournalEntry, WizardJournalInput } from './wizard-journal';

const base: WizardJournalInput = {
  symbol: 'fpt', portfolioId: 'pf-1', tradeId: 't-1', tradePlanId: 'plan-1',
  entryReason: '', marketContext: '', technicalSetup: '', emotionalState: '', confidenceLevel: null,
  now: new Date(2026, 11, 6, 15, 0)
};

describe('buildWizardJournalEntry — nhật ký bước 5 của wizard', () => {
  it('không điền gì thì KHÔNG tạo nhật ký (null), không có mặc định Bình tĩnh / 5', () => {
    expect(buildWizardJournalEntry(base)).toBeNull();
  });

  it('chỉ toàn khoảng trắng cũng tính là chưa điền', () => {
    expect(buildWizardJournalEntry({ ...base, entryReason: '   ', technicalSetup: '\n' })).toBeNull();
  });

  it('điền lý do thì tạo PreTrade gắn đúng mã (viết hoa), lệnh, kế hoạch, danh mục', () => {
    const r = buildWizardJournalEntry({ ...base, entryReason: 'Breakout khối lượng lớn' })!;
    expect(r.entryType).toBe('PreTrade');
    expect(r.symbol).toBe('FPT');
    expect(r.tradeId).toBe('t-1');
    expect(r.tradePlanId).toBe('plan-1');
    expect(r.portfolioId).toBe('pf-1');
    expect(r.title).toBe('Nhật ký FPT 06/12/2026');
  });

  it('gộp các ô văn bản vào Content dưới tiêu đề cố định, chỉ ô không rỗng', () => {
    const r = buildWizardJournalEntry({ ...base, entryReason: 'Lý do A', technicalSetup: 'RSI 55' })!;
    expect(r.content).toBe('Lý do vào lệnh:\nLý do A\n\nThiết lập kỹ thuật:\nRSI 55');
  });

  it('bối cảnh thị trường đi vào trường riêng marketContext, không lẫn vào Content', () => {
    const r = buildWizardJournalEntry({ ...base, entryReason: 'x', marketContext: 'VN-Index tăng' })!;
    expect(r.marketContext).toBe('VN-Index tăng');
    expect(r.content).not.toContain('VN-Index');
  });

  it('chỉ điền cảm xúc/tự tin (không có chữ) vẫn tạo, nội dung rỗng và cảm xúc chuẩn hoá', () => {
    const r = buildWizardJournalEntry({ ...base, emotionalState: 'Fearful', confidenceLevel: 3 })!;
    expect(r.emotionalState).toBe('Sợ hãi');
    expect(r.confidenceLevel).toBe(3);
    expect(r.content).toBe('');
  });

  it('trường không điền thì không gửi (undefined), không gửi chuỗi rỗng hay 0', () => {
    const r = buildWizardJournalEntry({ ...base, entryReason: 'x' })!;
    expect(r.emotionalState).toBeUndefined();
    expect(r.confidenceLevel).toBeUndefined();
    expect(r.marketContext).toBeUndefined();
    expect(r.tradePlanId).toBe('plan-1');
  });

  it('không có kế hoạch thì không gửi tradePlanId', () => {
    const r = buildWizardJournalEntry({ ...base, tradePlanId: null, entryReason: 'x' })!;
    expect(r.tradePlanId).toBeUndefined();
  });
});
