import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MarketCompareCardComponent } from './market-compare-card.component';
import { SymbolVsMarket } from '../../core/services/vs-market.service';

const full = (over: Partial<SymbolVsMarket> = {}): SymbolVsMarket => ({
  symbol: 'FPT', available: true, unavailableReason: null, unavailableCode: null,
  market: { available: true, state: 'nghich', stateLabel: 'Thị trường nghịch', banner: 'Thị trường nghịch, số liệu tới phiên 05/12', asOf: '2026-12-05T00:00:00Z' },
  alignedSessions: 62, overlapReturns: 61,
  return20: { stockPct: -1.5, indexPct: -4, differencePoints: 2.5, note: null },
  return60: { stockPct: null, indexPct: null, differencePoints: null, note: 'chưa đủ dữ liệu' },
  beta: { value: 1.12, source: 'nhà cung cấp dữ liệu', note: null },
  correlation: { value: 0.64, sessions: 60, shown: true, note: null },
  relativeStrength20: { changePct: 3.1, trend: 'manh-hon', trendLabel: 'Mạnh hơn thị trường', note: null },
  downDays: { sessions: 3, shown: false, avgStockReturnPct: null, avgIndexReturnPct: null, note: 'chưa đủ phiên' },
  situation: 'Thị trường đang nghịch; mã này giảm ít hơn thị trường 20 phiên qua. Đây là bối cảnh, không phải khuyến nghị.',
  disclaimer: 'Đây là bối cảnh, không phải khuyến nghị.',
  rules: ['Lợi suất 20 phiên: đóng cửa phiên mới nhất so với 20 phiên trước, trên các ngày cả hai cùng có nến.'],
  ...over
});

describe('MarketCompareCardComponent', () => {
  let fixture: ComponentFixture<MarketCompareCardComponent>;
  const el = () => fixture.nativeElement as HTMLElement;
  const q = (id: string) => el().querySelector(`[data-testid="${id}"]`) as HTMLElement | null;
  const text = (id: string) => (q(id)?.textContent ?? '').replace(/\s+/g, ' ').trim();

  function render(data: SymbolVsMarket | null, state: 'loading' | 'ready' | 'error' = 'ready') {
    fixture = TestBed.createComponent(MarketCompareCardComponent);
    fixture.componentRef.setInput('data', data);
    fixture.componentRef.setInput('state', state);
    fixture.detectChanges();
  }

  beforeEach(() => TestBed.configureTestingModule({ imports: [MarketCompareCardComponent] }));

  it('tiêu đề "So với thị trường"; đang tải và lỗi chỉ hiện một dòng, không có số', () => {
    render(null, 'loading');
    expect(text('market-compare-card')).toContain('So với thị trường');
    expect(text('mc-loading')).toContain('Đang tải');
    expect(q('mc-ret20')).toBeNull();
    render(null, 'error');
    expect(text('mc-error')).toContain('Chưa tải được');
    expect(q('mc-ret20')).toBeNull();
  });

  it('trạng thái thị trường: nhãn và dòng số liệu tới phiên nào', () => {
    render(full());
    expect(text('mc-market')).toContain('Thị trường nghịch');
    expect(text('mc-market')).toContain('số liệu tới phiên 05/12');
  });

  it('lợi suất 20 phiên: mã, VN-Index, chênh điểm % có dấu; 60 phiên thiếu dữ liệu thì ghi "chưa đủ dữ liệu", không in 0', () => {
    render(full());
    const r20 = text('mc-ret20');
    expect(r20).toContain('−1,50%');
    expect(r20).toContain('−4,00%');
    expect(r20).toContain('+2,50');
    const r60 = text('mc-ret60');
    expect(r60).toContain('chưa đủ dữ liệu');
    expect(r60).not.toMatch(/0,00/);
  });

  it('beta ghi nguồn và nói không phải tương quan; tương quan luôn in n', () => {
    render(full());
    expect(text('mc-beta')).toContain('1,12');
    expect(text('mc-beta')).toContain('nhà cung cấp dữ liệu');
    expect(text('mc-beta')).toContain('không phải tương quan');
    expect(text('mc-corr')).toContain('0,64');
    expect(text('mc-corr')).toContain('n = 60');
  });

  it('mã mới có 21 đến 60 phiên chung: từng dòng tự ghi "chưa đủ dữ liệu" kèm n, dòng đủ dữ liệu vẫn hiện số, không dòng nào in 0 hay NaN', () => {
    const none = { stockPct: null, indexPct: null, differencePoints: null };
    render(full({
      alignedSessions: 35, overlapReturns: 34,
      return20: { stockPct: 2.5, indexPct: 1, differencePoints: 1.5, note: null },
      return60: { ...none, note: 'chưa đủ dữ liệu' },
      correlation: { value: null, sessions: 34, shown: false, note: 'chưa đủ dữ liệu' },
      relativeStrength20: { changePct: 1.4, trend: 'tuong-duong', trendLabel: 'Tương đương thị trường', note: null },
      downDays: { sessions: 1, shown: false, avgStockReturnPct: null, avgIndexReturnPct: null, note: 'chưa đủ phiên' }
    }));
    expect(text('mc-ret20')).toContain('+2,50%');
    expect(text('mc-ret60')).toContain('chưa đủ dữ liệu');
    expect(text('mc-corr')).toContain('chưa đủ dữ liệu');
    expect(text('mc-corr')).toContain('n = 34');
    expect(text('mc-rs')).toContain('Tương đương thị trường');
    expect(text('mc-down')).toContain('1 phiên');
    expect(text('mc-down')).toContain('chưa đủ');
    const all = ['mc-ret60', 'mc-corr', 'mc-down'].map(text).join(' ');
    expect(all).not.toMatch(/NaN|undefined|null|0,00/);
  });

  it('beta: câu nguồn của backend đã nói "không phải tương quan" thì không lặp lại, không dấu chấm thừa', () => {
    render(full({ beta: { value: 0.59, source: 'Beta do nhà cung cấp dữ liệu (24hmoney) công bố; không tự tính và không phải tương quan.', note: null } }));
    const t = text('mc-beta');
    expect(t.split('không phải tương quan').length - 1).toBe(1);
    expect(t).not.toContain('.;');
    expect(t).toContain('24hmoney');
  });

  it('tương quan chưa đủ dữ liệu: ẩn số, vẫn in n và "chưa đủ dữ liệu"', () => {
    render(full({ correlation: { value: null, sessions: 25, shown: false, note: 'chưa đủ dữ liệu' } }));
    expect(text('mc-corr')).toContain('chưa đủ dữ liệu');
    expect(text('mc-corr')).toContain('n = 25');
    expect(text('mc-corr')).not.toMatch(/0,\d\d/);
  });

  it('beta không có số: hiện ghi chú của nguồn, không in 0', () => {
    render(full({ beta: { value: null, source: 'nhà cung cấp dữ liệu', note: 'nguồn không có beta' } }));
    expect(text('mc-beta')).toContain('nguồn không có beta');
    expect(text('mc-beta')).not.toMatch(/\b0,00\b/);
  });

  it('sức mạnh tương đối: nhãn xu hướng và đổi %', () => {
    render(full());
    expect(text('mc-rs')).toContain('Mạnh hơn thị trường');
    expect(text('mc-rs')).toContain('+3,10%');
  });

  it('ngày VN-Index giảm mạnh: in n; chưa đủ phiên thì ẩn trung bình và nói rõ', () => {
    render(full());
    expect(text('mc-down')).toContain('3 phiên');
    expect(text('mc-down')).toContain('chưa đủ');
    render(full({ downDays: { sessions: 8, shown: true, avgStockReturnPct: -0.8, avgIndexReturnPct: -1.6, note: null } }));
    expect(text('mc-down')).toContain('8 phiên');
    expect(text('mc-down')).toContain('−0,80%');
    expect(text('mc-down')).toContain('−1,60%');
  });

  it('câu tình huống kèm "không phải khuyến nghị"; thiếu câu thì không hiện khối; không lặp câu miễn trừ khi đã nằm trong câu tình huống', () => {
    render(full());
    expect(text('mc-situation')).toContain('mã này giảm ít hơn thị trường');
    expect(text('mc-situation')).toContain('không phải khuyến nghị');
    expect(el().textContent!.split('không phải khuyến nghị').length - 1).toBe(1);
    render(full({ situation: 'Thị trường đang nghịch; mã này giảm ít hơn thị trường 20 phiên qua.' }));
    expect(text('mc-disclaimer')).toContain('không phải khuyến nghị');
    render(full({ situation: null }));
    expect(q('mc-situation')).toBeNull();
    expect(text('mc-disclaimer')).toContain('không phải khuyến nghị');
  });

  it('quy tắc cố định nằm trong khối "Cách tính" có thể mở', () => {
    render(full());
    const d = q('mc-rules') as HTMLDetailsElement;
    expect(d.tagName).toBe('DETAILS');
    expect(d.textContent).toContain('Lợi suất 20 phiên');
  });

  it('không so sánh được: hiện lý do, không hiện bảng số, vẫn có miễn trừ', () => {
    render(full({ available: false, unavailableCode: 'stock-stale', unavailableReason: 'Nến của mã cũ hơn 4 ngày so với VN-Index.', situation: null, disclaimer: null }));
    expect(text('mc-unavailable')).toContain('cũ hơn 4 ngày');
    expect(q('mc-ret20')).toBeNull();
    expect(q('mc-corr')).toBeNull();
    expect(text('mc-disclaimer')).toContain('không phải khuyến nghị');
  });

  it('không có chữ khuyến nghị hành động (mua/bán/chờ) trong thẻ', () => {
    render(full());
    const t = el().textContent!.toLowerCase();
    expect(t).not.toMatch(/nên (mua|bán)|hãy (mua|bán)|khuyên/);
  });
});
