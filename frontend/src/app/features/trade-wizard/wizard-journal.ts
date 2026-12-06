import { CreateJournalEntryRequest } from '../../core/services/journal-entry.service';
import { normalizeJournalEmotion } from '../../shared/constants/journal-emotions';

export interface WizardJournalInput {
  symbol: string;
  portfolioId: string;
  tradeId: string;
  tradePlanId: string | null;
  entryReason: string;
  marketContext: string;
  technicalSetup: string;
  emotionalState: string;
  confidenceLevel: number | null;
  now: Date;
}

const pad = (n: number) => String(n).padStart(2, '0');

/**
 * Bước 5 của wizard → một mục nhật ký PreTrade (JournalEntry, nguồn nhật ký duy nhất).
 *
 * Trả null khi người dùng chưa điền gì: không dựng nhật ký mặc định (trước đây wizard tự ghi
 * "Bình tĩnh / 5" và một dòng lý do sinh sẵn, làm nhật ký đầy dữ liệu không ai nhập và làm lệch
 * thống kê cảm xúc/tự tin). Văn bản gộp vào Content dưới tiêu đề cố định; bối cảnh thị trường
 * có trường riêng.
 */
export function buildWizardJournalEntry(i: WizardJournalInput): CreateJournalEntryRequest | null {
  const reason = i.entryReason.trim();
  const setup = i.technicalSetup.trim();
  const market = i.marketContext.trim();
  const emotion = normalizeJournalEmotion(i.emotionalState);
  const confidence = i.confidenceLevel && i.confidenceLevel > 0 ? i.confidenceLevel : null;

  if (!reason && !setup && !market && !emotion && confidence == null) return null;

  const parts: string[] = [];
  if (reason) parts.push(`Lý do vào lệnh:\n${reason}`);
  if (setup) parts.push(`Thiết lập kỹ thuật:\n${setup}`);

  const symbol = i.symbol.trim().toUpperCase();
  const d = i.now;
  return {
    symbol,
    entryType: 'PreTrade',
    title: `Nhật ký ${symbol} ${pad(d.getDate())}/${pad(d.getMonth() + 1)}/${d.getFullYear()}`,
    content: parts.join('\n\n'),
    portfolioId: i.portfolioId || undefined,
    tradeId: i.tradeId,
    tradePlanId: i.tradePlanId || undefined,
    marketContext: market || undefined,
    emotionalState: emotion || undefined,
    confidenceLevel: confidence ?? undefined
  };
}
