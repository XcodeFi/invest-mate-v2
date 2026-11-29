import { GrowthChange, IndustryComparison, IndustryMetric } from '../../core/services/market-data.service';
import { INDUSTRY_NOTE, capRankTag, growthText, industryTag, metric, metricLabel, reasonText } from './valuation-text';

const m = (over: Partial<IndustryMetric>): IndustryMetric =>
  ({ key: 'pe4q', value: 7, peerCount: 34, comparable: true, median: 9.8, p25: 7, p75: 14, percentile: 20, vsMedianPct: -28.6, ...over });

describe('valuation text', () => {
  it('the fixed note says the comparison is coarse and has no detailed industry', () => {
    expect(INDUSTRY_NOTE).toBe('So sánh thô theo nhóm ngành cấp 1; chưa có ngành chi tiết.');
  });

  it('labels the P/E as the 4-quarter P/E', () => {
    expect(metricLabel('pe4q')).toBe('P/E 4 quý');
    expect(metricLabel('pb4q')).toBe('P/B');
    expect(metricLabel('roe')).toBe('ROE');
    expect(metricLabel('marketCap')).toBe('Vốn hoá');
  });

  it('the compact tag states median, direction in words, percentile and n (text, not colour)', () => {
    expect(industryTag(m({}))).toBe('nhóm ngành 9,8 · thấp hơn 28,6% · P20 (n=34)');
    expect(industryTag(m({ vsMedianPct: 12.34, percentile: 80 }))).toBe('nhóm ngành 9,8 · cao hơn 12,3% · P80 (n=34)');
    expect(industryTag(m({ vsMedianPct: 0 }))).toContain('bằng trung vị');
  });

  it('omits the vs-median part when the median is not positive', () => {
    expect(industryTag(m({ vsMedianPct: null, median: -1 }))).toBe('nhóm ngành -1 · P20 (n=34)');
  });

  it('a metric that cannot be compared says why, with n for too few peers and never a percentile', () => {
    expect(industryTag(m({ comparable: false, reason: 'too_few_peers', peerCount: 3, percentile: null }))).toBe('nhóm ngành quá ít mã để so (n=3)');
    expect(industryTag(m({ comparable: false, reason: 'not_applicable_loss' }))).toBe('không áp dụng (lỗ hoặc vốn chủ âm)');
    expect(industryTag(m({ comparable: false, reason: 'no_value' }))).toBe('chưa có dữ liệu');
    expect(industryTag(m({ comparable: false, reason: 'out_of_range' }))).toBe('ngoài khoảng so (trên 100)');
    expect(industryTag(m({ comparable: false, reason: 'no_value' }))).not.toMatch(/P\d/);
  });

  it('no metric means no tag', () => {
    expect(industryTag(undefined)).toBe('');
    expect(industryTag(null)).toBe('');
  });

  it('reason texts', () => {
    expect(reasonText('too_few_peers')).toContain('quá ít mã');
    expect(reasonText(undefined)).toBe('chưa có dữ liệu');
  });

  it('market cap rank tag reads "lớn thứ k/n trong nhóm ngành" and is empty without a group', () => {
    const c: IndustryComparison = { group: '2000', groupSize: 689, isFinance: false, hasGroup: true, metrics: [], capRank: 12 };
    expect(capRankTag(c)).toBe('lớn thứ 12/689 trong nhóm ngành');
    expect(capRankTag({ ...c, hasGroup: false })).toBe('');
    expect(capRankTag(null)).toBe('');
  });

  it('finds a metric by key', () => {
    const c: IndustryComparison = { group: '2000', groupSize: 5, isFinance: false, hasGroup: true, metrics: [m({}), m({ key: 'roe' })] };
    expect(metric(c, 'roe')?.key).toBe('roe');
    expect(metric(c, 'zzz')).toBeUndefined();
    expect(metric(undefined, 'roe')).toBeUndefined();
  });

  const g = (over: Partial<GrowthChange>): GrowthChange => ({ status: 'ok', huge: false, current: 56, base: 40, changePct: 40, absChange: 16, ...over });

  it('growth: signed percentage with the absolute figures in billions', () => {
    expect(growthText(g({}))).toBe('+40% (56 tỷ so với 40 tỷ)');
    expect(growthText(g({ changePct: -12.5 }))).toContain('−12,5%');
  });

  it('growth: a huge swing is flagged in words', () => {
    expect(growthText(g({ changePct: 900, huge: true }))).toContain('biến động rất lớn');
  });

  it('growth: a non-positive or tiny base shows no percentage, only the absolute change', () => {
    const t = growthText(g({ status: 'base_not_positive', changePct: null, base: -5, current: 10, absChange: 15 }));
    expect(t).toContain('không so được');
    expect(t).toContain('chênh +15 tỷ đồng');
    expect(t).not.toContain('%');
  });

  it('growth: unavailable says there is no data, never zero', () => {
    expect(growthText(g({ status: 'unavailable', changePct: null }))).toBe('chưa có dữ liệu để so');
    expect(growthText(undefined)).toBe('chưa có dữ liệu để so');
  });

  it('no generated text contains advice, verdict or causal words', () => {
    const banned = /\b(mua|bán|nên|khuyến nghị|rẻ|đắt|dù|đi kèm|đổi lại|vì vậy|do đó|hấp dẫn|tốt|xấu|an toàn|rủi ro|cơ hội)\b/i;
    const texts = [
      INDUSTRY_NOTE, metricLabel('pe4q'), reasonText('too_few_peers'), reasonText('not_applicable_loss'), reasonText('out_of_range'), reasonText(null),
      industryTag(m({})), industryTag(m({ vsMedianPct: 30 })), industryTag(m({ comparable: false, reason: 'too_few_peers' })),
      growthText(g({})), growthText(g({ status: 'base_tiny', changePct: null })), growthText(g({ huge: true, changePct: 999 })), growthText(undefined)
    ];
    texts.forEach(t => expect(t).withContext(t).not.toMatch(banned));
  });
});
