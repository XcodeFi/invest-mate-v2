import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { ScreenerComponent } from './screener.component';
import { IndustryComparison, MarketDataService, ScreenerPassedRow, ScreenerResult, ValuationPicture } from '../../core/services/market-data.service';
import { WatchlistService } from '../../core/services/watchlist.service';

const industry = (group = '2000'): IndustryComparison => ({
  group, groupSize: 34, isFinance: false, hasGroup: true, capRank: 3,
  metrics: [
    { key: 'pe4q', value: 7, peerCount: 20, comparable: true, median: 9.8, p25: 7, p75: 14, percentile: 20, vsMedianPct: -28.6 },
    { key: 'pb4q', value: 1, peerCount: 20, comparable: true, median: 1.2, p25: 1, p75: 2, percentile: 30, vsMedianPct: -16.7 },
    { key: 'roe', value: 18, peerCount: 30, comparable: true, median: 12, p25: 8, p75: 16, percentile: 80, vsMedianPct: 50 },
    { key: 'marketCap', value: 20000, peerCount: 34, comparable: true, median: 3000, p25: 900, p75: 8000, percentile: 90, vsMedianPct: 566 }
  ]
});

const row = (symbol: string, over: Partial<ScreenerPassedRow> = {}): ScreenerPassedRow => ({
  symbol, floor: 'HOSE', sector: '2000', adtvBn: 12.5, marketCapBn: 20000, priceVnd: 50000, roe: 18, pe: 7, rs3m: 70,
  reasons: ['Thanh khoản đạt'], flags: [], notes: [], industry: industry(), ...over
});

const result = (passed: ScreenerPassedRow[], over: Partial<ScreenerResult> = {}): ScreenerResult => ({
  status: 'ok', stale: false, asOf: '2026-11-28T12:00:00+00:00', hoseListsStale: false, universeCount: 1800, passed,
  unverifiedHose: [], excludedCounts: {}, sectorCounts: {}, tradeoffCount: 0, notes: [], disclaimer: 'd',
  industryNote: 'So sánh thô theo nhóm ngành cấp 1; chưa có ngành chi tiết.', ...over
});

const PICTURE: ValuationPicture = {
  symbol: 'AAA', industry: industry(), growth: {
    latestQuarter: 'Q2/2026',
    netProfitQuarterYoY: { status: 'ok', huge: false, current: 12, base: 10, changePct: 20, absChange: 2 },
    netProfitFourQuarters: { status: 'unavailable', huge: false },
    revenueQuarterYoY: { status: 'unavailable', huge: false },
    revenueFourQuarters: { status: 'unavailable', huge: false }
  },
  facts: [], summary: 'P/E 4 quý ở P20 nhóm ngành cấp 1 (n=20)', incomeDataThrough: 'Q2/2026', notes: []
};

describe('ScreenerComponent: so sánh nhóm ngành', () => {
  let fixture: ComponentFixture<ScreenerComponent>;
  let market: jasmine.SpyObj<MarketDataService>;
  const el = () => fixture.nativeElement as HTMLElement;
  const qa = (id: string) => Array.from(el().querySelectorAll(`[data-testid="${id}"]`)) as HTMLElement[];
  const q = (id: string) => el().querySelector(`[data-testid="${id}"]`) as HTMLElement | null;

  function setup(res: ScreenerResult) {
    market = jasmine.createSpyObj<MarketDataService>('MarketDataService', ['getScreener', 'getValuationPicture']);
    market.getScreener.and.returnValue(of(res));
    market.getValuationPicture.and.returnValue(of(PICTURE));
    const watchlists = jasmine.createSpyObj<WatchlistService>('WatchlistService', ['getAll', 'addItemsBulk']);
    watchlists.getAll.and.returnValue(of([]));
    TestBed.configureTestingModule({
      imports: [ScreenerComponent],
      providers: [provideRouter([]), { provide: MarketDataService, useValue: market }, { provide: WatchlistService, useValue: watchlists }]
    });
    fixture = TestBed.createComponent(ScreenerComponent);
    fixture.detectChanges();
  }
  afterEach(() => fixture?.destroy());

  it('shows the fixed coarse-industry note above the table', () => {
    setup(result([row('AAA')]));

    expect(q('screener-industry-note')!.textContent).toContain('So sánh thô theo nhóm ngành cấp 1; chưa có ngành chi tiết.');
    expect(q('screener-industry-note')!.textContent).toContain('không phải điểm hay kết luận');
  });

  it('the P/E column is labelled as the 4-quarter P/E', () => {
    setup(result([row('AAA')]));

    expect(el().textContent).toContain('P/E 4 quý');
  });

  it('puts a compact text tag under P/E, ROE and market cap taken from the row (no extra call)', () => {
    setup(result([row('AAA')]));

    expect(qa('screener-tag-pe')[0].textContent).toContain('nhóm ngành 9,8 · thấp hơn 28,6% · P20 (n=20)');
    expect(qa('screener-tag-roe')[0].textContent).toContain('cao hơn 50% · P80 (n=30)');
    expect(qa('screener-tag-cap')[0].textContent).toContain('lớn thứ 3/34 trong nhóm ngành');
    expect(market.getValuationPicture).not.toHaveBeenCalled();
  });

  it('the P/E tag lives in the SAME cell as the P/E value, the ROE tag with ROE and the cap tag with the cap', () => {
    setup(result([row('AAA')]));

    const cellOf = (id: string) => qa(id)[0].closest('td') as HTMLElement;
    expect(cellOf('screener-tag-pe').textContent).toContain('7');
    expect(cellOf('screener-tag-pe').textContent).toContain('P20 (n=20)');
    expect(cellOf('screener-tag-pe')).not.toBe(cellOf('screener-tag-roe'));
    expect(cellOf('screener-tag-roe').textContent).toContain('18');
    expect(cellOf('screener-tag-roe').textContent).toContain('P80');
    expect(cellOf('screener-tag-cap').textContent).toContain('lớn thứ 3/34');
    expect(cellOf('screener-tag-pe').textContent).not.toContain('P80');
  });

  it('the P/E cell renders the pe4q metric of the row, never the ROE or P/B metric (distinct values prove which one is read)', () => {
    const ind = industry();
    ind.metrics = [
      { key: 'pe4q', value: 7, peerCount: 21, comparable: true, median: 9.8, p25: 7, p75: 14, percentile: 11, vsMedianPct: -28.6 },
      { key: 'pb4q', value: 1, peerCount: 22, comparable: true, median: 1.2, p25: 1, p75: 2, percentile: 33, vsMedianPct: -16.7 },
      { key: 'roe', value: 18, peerCount: 23, comparable: true, median: 12, p25: 8, p75: 16, percentile: 88, vsMedianPct: 50 },
      { key: 'marketCap', value: 20000, peerCount: 24, comparable: true, median: 3000, p25: 900, p75: 8000, percentile: 99, vsMedianPct: 566 }
    ];
    setup(result([row('AAA', { industry: ind })]));

    const pe = qa('screener-tag-pe')[0].textContent!;
    expect(pe).toContain('P11 (n=21)');
    expect(pe).not.toContain('P88');
    expect(pe).not.toContain('P33');
    expect(qa('screener-tag-roe')[0].textContent).toContain('P88 (n=23)');
  });

  it('a row without P/E shows a dash with no number, and still shows why it cannot be compared', () => {
    const ind = industry();
    ind.metrics[0] = { key: 'pe4q', value: null, peerCount: 20, comparable: false, reason: 'not_applicable_loss' };
    setup(result([row('AAA', { pe: null as any, industry: ind })]));

    const cell = qa('screener-tag-pe')[0].closest('td') as HTMLElement;
    expect(cell.textContent).toContain('—');
    expect(cell.textContent).toContain('không áp dụng (lỗ hoặc vốn chủ âm)');
  });

  it('the P/E value keeps one decimal and each row carries its own tag', () => {
    const ind2 = industry();
    ind2.metrics[0] = { key: 'pe4q', value: 12.34, peerCount: 20, comparable: true, median: 9.8, p25: 7, p75: 14, percentile: 77, vsMedianPct: 25.9 };
    setup(result([row('AAA'), row('BBB', { pe: 12.34, industry: ind2 })]));

    const tags = qa('screener-tag-pe');
    expect(tags.length).toBe(2);
    expect(tags[0].textContent).toContain('P20');
    expect(tags[1].textContent).toContain('P77');
    expect((tags[1].closest('td') as HTMLElement).textContent).toMatch(/12[.,]3(?!\d)/);
  });

  it('a row from an older backend without industry shows no tags and does not break', () => {
    setup(result([row('AAA', { industry: undefined })]));

    expect(qa('screener-tag-pe').length).toBe(0);
    expect(qa('screener-symbol').length).toBe(1);
  });

  it('a metric that cannot be compared shows the reason instead of a position', () => {
    const ind = industry();
    ind.metrics[0] = { key: 'pe4q', value: null, peerCount: 3, comparable: false, reason: 'too_few_peers' };
    setup(result([row('AAA', { industry: ind })]));

    expect(qa('screener-tag-pe')[0].textContent).toContain('nhóm ngành quá ít mã để so (n=3)');
    expect(qa('screener-tag-pe')[0].textContent).not.toMatch(/P\d/);
  });

  it('expanding a row loads that ONE symbol; collapsing hides the block; the list never fans out', () => {
    setup(result([row('AAA'), row('BBB'), row('CCC')]));

    (qa('screener-compare-toggle')[1] as HTMLButtonElement).click();
    fixture.detectChanges();

    expect(market.getValuationPicture).toHaveBeenCalledTimes(1);
    expect(market.getValuationPicture).toHaveBeenCalledWith('BBB');
    expect(qa('screener-compare-row').length).toBe(1);
    expect(qa('screener-compare-toggle')[1].getAttribute('aria-expanded')).toBe('true');
    expect(q('val-summary')!.textContent).toContain('P20');

    (qa('screener-compare-toggle')[1] as HTMLButtonElement).click();
    fixture.detectChanges();

    expect(qa('screener-compare-row').length).toBe(0);
    expect(market.getValuationPicture).toHaveBeenCalledTimes(1);
  });

  it('the opened comparison card is NOT inside the table scroll box, so it can use the full width at 400px', () => {
    setup(result([row('AAA'), row('BBB')]));
    const host = el();
    host.style.display = 'block';
    host.style.width = '400px';
    document.body.appendChild(host);

    (qa('screener-compare-toggle')[0] as HTMLButtonElement).click();
    fixture.detectChanges();

    const card = qa('screener-compare-row')[0];
    expect(card.closest('.overflow-x-auto')).toBeNull();
    expect(card.closest('table')).toBeNull();
    expect(card.querySelector('[data-testid="val-card"]')).not.toBeNull();
    expect(card.getBoundingClientRect().width).toBeLessThanOrEqual(400);
    expect(card.scrollWidth).toBeLessThanOrEqual(card.clientWidth + 1);
    host.remove();
  });

  it('each opened card says which symbol it belongs to, and closing it removes only that card', () => {
    setup(result([row('AAA'), row('BBB')]));

    (qa('screener-compare-toggle')[0] as HTMLButtonElement).click();
    (qa('screener-compare-toggle')[1] as HTMLButtonElement).click();
    fixture.detectChanges();

    const cards = qa('screener-compare-row');
    expect(cards.length).toBe(2);
    expect(cards[0].textContent).toContain('AAA');
    expect(cards[1].textContent).toContain('BBB');

    (cards[0].querySelector('[data-testid="screener-compare-close"]') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(qa('screener-compare-row').length).toBe(1);
    expect(qa('screener-compare-row')[0].textContent).toContain('BBB');
  });

  it('two rows can be open at once, each fetching only itself', () => {
    setup(result([row('AAA'), row('BBB')]));

    (qa('screener-compare-toggle')[0] as HTMLButtonElement).click();
    (qa('screener-compare-toggle')[1] as HTMLButtonElement).click();
    fixture.detectChanges();

    expect(market.getValuationPicture.calls.allArgs().map(a => a[0]).sort()).toEqual(['AAA', 'BBB']);
  });

  it('no tag text contains advice or verdict words', () => {
    setup(result([row('AAA')]));

    const text = [...qa('screener-tag-pe'), ...qa('screener-tag-roe'), ...qa('screener-tag-cap'), q('screener-industry-note')!].map(n => n.textContent).join(' ');
    expect(text).not.toMatch(/\b(mua|bán|nên|khuyến nghị|rẻ|đắt|hấp dẫn|tốt|xấu)\b/i);
  });
});
