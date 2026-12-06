import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { of } from 'rxjs';
import { SymbolTimelineComponent } from './symbol-timeline.component';
import { JournalEntryService } from '../../core/services/journal-entry.service';
import { MarketDataService, TechnicalAnalysis, TechnicalSeries } from '../../core/services/market-data.service';
import { VsMarketService } from '../../core/services/vs-market.service';
import { MarketEventService } from '../../core/services/market-event.service';
import { NotificationService } from '../../core/services/notification.service';

const iso = (d: Date) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
const daysAgo = (n: number) => { const d = new Date(); d.setDate(d.getDate() - n); return d; };

/** Chuỗi N nến, nến đầu cách hôm nay `firstDaysAgo` ngày. */
const series = (firstDaysAgo: number, n = 120): TechnicalSeries => {
  const flat = (v: number) => Array.from({ length: n }, () => v);
  const dates = Array.from({ length: n }, (_, i) => `${iso(daysAgo(Math.round(firstDaysAgo * (1 - i / (n - 1)))))}T00:00:00Z`);
  return {
    adjusted: true, symbol: 'VNM', dates, open: flat(100), high: flat(101), low: flat(99), close: flat(100), volume: flat(1000),
    ema20: flat(100), ema50: flat(100), ema200: flat(100), bollingerUpper: flat(110), bollingerMiddle: flat(100), bollingerLower: flat(90),
    rsi14: flat(50), stochK: flat(50), stochD: flat(50), macdLine: flat(1), macdSignal: flat(1), macdHistogram: flat(0),
    adx: flat(18), plusDi: flat(20), minusDi: flat(15), atr14: flat(2), obv: flat(1000), mfi14: flat(50), volumeSma20: flat(1000),
  } as unknown as TechnicalSeries;
};

describe('SymbolTimelineComponent — khoảng 3N và 5N, ghi chú nến đầu', () => {
  let fixture: ComponentFixture<SymbolTimelineComponent>;
  let market: jasmine.SpyObj<MarketDataService>;
  let journal: jasmine.SpyObj<JournalEntryService>;

  function setup(firstDaysAgo: number, query: Record<string, string> = {}) {
    market = jasmine.createSpyObj<MarketDataService>('MarketDataService', ['getTechnicalSeries', 'getTechnicalAnalysis']);
    market.getTechnicalSeries.and.callFake(() => of(series(firstDaysAgo)));
    market.getTechnicalAnalysis.and.returnValue(of({ symbol: 'VNM', currentPrice: 100 } as unknown as TechnicalAnalysis));
    const vs = jasmine.createSpyObj<VsMarketService>('VsMarketService', ['getSymbolVsMarket']);
    vs.getSymbolVsMarket.and.returnValue(of({ symbol: 'VNM', available: false, unavailableReason: 'x' } as any));
    journal = jasmine.createSpyObj<JournalEntryService>('JournalEntryService', ['getTimeline', 'create']);
    journal.getTimeline.and.returnValue(of({ symbol: 'VNM', items: [], holdingPeriods: [], emotionSummary: null, behavioralPatterns: [] } as any));
    TestBed.configureTestingModule({
      imports: [SymbolTimelineComponent],
      providers: [
        provideRouter([]), provideHttpClient(), provideHttpClientTesting(),
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ symbol: 'vnm' }), queryParams: {} }, queryParamMap: of(convertToParamMap(query)) } },
        { provide: MarketDataService, useValue: market },
        { provide: VsMarketService, useValue: vs },
        { provide: JournalEntryService, useValue: journal },
        { provide: MarketEventService, useValue: jasmine.createSpyObj<MarketEventService>('MarketEventService', ['create']) },
        { provide: NotificationService, useValue: jasmine.createSpyObj<NotificationService>('NotificationService', ['error', 'success', 'warning']) },
      ],
    });
    fixture = TestBed.createComponent(SymbolTimelineComponent);
    fixture.detectChanges();
    fixture.detectChanges();
  }

  const el = () => fixture.nativeElement as HTMLElement;
  const note = () => el().querySelector('[data-testid="timeline-first-bar-note"]') as HTMLElement | null;
  const rangeButtons = () => Array.from(el().querySelectorAll('[data-tour="symbol-timeline-range"] button')) as HTMLButtonElement[];

  afterEach(() => fixture?.destroy());

  it('hàng nút khoảng có sáu nút 1T 3T 6T 1N 3N 5N, 3N = 36 tháng và 5N = 60 tháng', () => {
    setup(400);

    expect(rangeButtons().map(b => b.textContent!.trim())).toEqual(['1T', '3T', '6T', '1N', '3N', '5N']);
    const ranges = (fixture.componentInstance as any).dateRanges as { label: string; months: number }[];
    expect(ranges.find(r => r.label === '3N')!.months).toBe(36);
    expect(ranges.find(r => r.label === '5N')!.months).toBe(60);
  });

  it('chuỗi giá tải một lần 60 tháng cho mọi khoảng; bấm 5N tải dòng thời gian cho cả 5 năm', () => {
    setup(400);
    expect(market.getTechnicalSeries).toHaveBeenCalledWith('VNM', 60);

    rangeButtons()[5].click();
    fixture.detectChanges();

    expect(market.getTechnicalSeries).toHaveBeenCalledTimes(1);
    const from = journal.getTimeline.calls.mostRecent().args[1] as string;
    const years = (Date.now() - new Date(from).getTime()) / (365.25 * 86400000);
    expect(years).toBeGreaterThan(4.9);
    expect(years).toBeLessThan(5.1);
  });

  it('khoảng bắt đầu trước nến đầu của nguồn thì ghi "Nguồn chỉ có dữ liệu từ dd/mm/yyyy" theo nến đầu', () => {
    setup(400, { range: '5N' });

    const first = daysAgo(400);
    const dd = `${String(first.getDate()).padStart(2, '0')}/${String(first.getMonth() + 1).padStart(2, '0')}/${first.getFullYear()}`;
    expect(note()).not.toBeNull();
    expect(note()!.textContent!.trim()).toBe(`Nguồn chỉ có dữ liệu từ ${dd}`);
  });

  it('nguồn phủ đủ khoảng xem thì không có ghi chú', () => {
    setup(1900, { range: '5N' });

    expect(note()).toBeNull();
  });

  // Nến đầu cách đầu khoảng 3N đúng `k` ngày về sau (k = 1: lệch một ngày; ≤ 7: cuối tuần/lễ liền nhau; 8: quá dung sai).
  const startOf3N = () => { const s = new Date(); s.setMonth(s.getMonth() - 36); return s; };
  const firstBarAfterStart = (k: number) => Math.round((Date.now() - startOf3N().getTime()) / 86400000) - k;

  [1, 3, 7].forEach(k => it(`3N: nến đầu chỉ muộn hơn đầu khoảng ${k} ngày (trong dung sai 7 ngày) thì KHÔNG ghi chú`, () => {
    setup(firstBarAfterStart(k), { range: '3N' });

    expect(note()).toBeNull();
  }));

  it('3N: nến đầu muộn hơn đầu khoảng 8 ngày (quá dung sai) thì có ghi chú', () => {
    setup(firstBarAfterStart(8), { range: '3N' });

    expect(note()).not.toBeNull();
  });

  it('khoảng ngắn nằm gọn trong chuỗi thì không có ghi chú dù chuỗi ngắn hơn 5 năm', () => {
    setup(400, { range: '1T' });

    expect(note()).toBeNull();
  });
});
