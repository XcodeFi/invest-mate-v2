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
import { TOURS } from '../../shared/tour/tour-config';
import { TOUR_ANCHORS } from '../../shared/tour/tour-anchors';

const N = 120;
const iso = (d: Date) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
const dates = () => Array.from({ length: N }, (_, i) => { const d = new Date(); d.setDate(d.getDate() - (N - 1 - i)); return `${iso(d)}T00:00:00Z`; });
const series = (): TechnicalSeries => {
  const flat = (v: number) => Array.from({ length: N }, () => v);
  return {
    adjusted: true, symbol: 'VNM', dates: dates(), open: flat(100), high: flat(101), low: flat(99), close: flat(100), volume: flat(1000),
    ema20: flat(100), ema50: flat(100), ema200: flat(100), bollingerUpper: flat(110), bollingerMiddle: flat(100), bollingerLower: flat(90),
    rsi14: flat(50), stochK: flat(50), stochD: flat(50), macdLine: flat(1), macdSignal: flat(1), macdHistogram: flat(0),
    adx: flat(18), plusDi: flat(20), minusDi: flat(15), atr14: flat(2), obv: flat(1000), mfi14: flat(50), volumeSma20: flat(1000),
  } as unknown as TechnicalSeries;
};

/** Mỗi mỏ neo của tour phải HIỆN THẬT (có hộp, không bị ẩn) ở 400px, nếu không tour âm thầm bỏ bước đó. */
describe('SymbolTimelineComponent — tour hướng dẫn', () => {
  let fixture: ComponentFixture<SymbolTimelineComponent>;
  let host: HTMLElement;

  function setup(symbol: string) {
    const market = jasmine.createSpyObj<MarketDataService>('MarketDataService', ['getTechnicalSeries', 'getTechnicalAnalysis']);
    market.getTechnicalSeries.and.returnValue(of(series()));
    market.getTechnicalAnalysis.and.returnValue(of({ symbol, currentPrice: 100 } as unknown as TechnicalAnalysis));
    const vs = jasmine.createSpyObj<VsMarketService>('VsMarketService', ['getSymbolVsMarket']);
    vs.getSymbolVsMarket.and.returnValue(of({ symbol, available: false, unavailableReason: 'x' } as any));
    const journal = jasmine.createSpyObj<JournalEntryService>('JournalEntryService', ['getTimeline', 'create']);
    journal.getTimeline.and.returnValue(of({ symbol, items: [], holdingPeriods: [], emotionSummary: null, behavioralPatterns: [] } as any));
    TestBed.configureTestingModule({
      imports: [SymbolTimelineComponent],
      providers: [
        provideRouter([]), provideHttpClient(), provideHttpClientTesting(),
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ symbol }), queryParams: {} }, queryParamMap: of(convertToParamMap({})) } },
        { provide: MarketDataService, useValue: market },
        { provide: VsMarketService, useValue: vs },
        { provide: JournalEntryService, useValue: journal },
        { provide: MarketEventService, useValue: jasmine.createSpyObj<MarketEventService>('MarketEventService', ['create']) },
        { provide: NotificationService, useValue: jasmine.createSpyObj<NotificationService>('NotificationService', ['error', 'success', 'warning']) },
      ],
    });
    fixture = TestBed.createComponent(SymbolTimelineComponent);
    host = document.createElement('div');
    host.style.width = '400px';
    document.body.appendChild(host);
    host.appendChild(fixture.nativeElement);
    fixture.detectChanges();
    fixture.detectChanges();
  }

  const visible = (anchor: string) => {
    const el = host.querySelector(`[data-tour="${anchor}"]`);
    return el instanceof HTMLElement && el.getClientRects().length > 0;
  };

  afterEach(() => { fixture?.destroy(); host?.remove(); });

  it('mã cổ phiếu ở 400px: cả năm mỏ neo hiện, mỏ neo sẵn sàng (biểu đồ) có mặt, đúng một nút hướng dẫn', () => {
    setup('VNM');

    for (const step of TOURS['symbol-timeline'].steps) expect(visible(step.anchor)).withContext(step.anchor).toBeTrue();
    expect(visible(TOURS['symbol-timeline'].readyAnchor!)).toBeTrue();
    expect(host.querySelectorAll('app-tour-button').length).toBe(1);

    // Sáu nút khoảng (1T..5N) phải nằm gọn trong 400px, không tràn ngang.
    const range = host.querySelector(`[data-tour="${TOUR_ANCHORS.symbolTimeline.range}"]`) as HTMLElement;
    expect(range.querySelectorAll('button').length).toBe(6);
    expect(range.scrollWidth).withContext('hàng nút khoảng tràn ngang').toBeLessThanOrEqual(range.clientWidth);
    // Bề rộng riêng của hàng nút phải vừa khung 400px trừ lề trang (px-4 mỗi bên): đủ chỗ dù trang xuống dòng thành một cột.
    expect(range.getBoundingClientRect().width).toBeLessThanOrEqual(400 - 32);
  });

  it('VN-Index: khoảng thời gian, nhóm chỉ báo và biểu đồ hiện; nút so sánh và thẻ so sánh không có, nên tour bỏ qua hai bước đó', () => {
    setup('VNINDEX');

    expect(visible(TOUR_ANCHORS.symbolTimeline.range)).toBeTrue();
    expect(visible(TOUR_ANCHORS.symbolTimeline.groupBar)).toBeTrue();
    expect(visible(TOUR_ANCHORS.symbolTimeline.chart)).toBeTrue();
    expect(host.querySelector(`[data-tour="${TOUR_ANCHORS.symbolTimeline.compareToggle}"]`)).toBeNull();
    expect(host.querySelector(`[data-tour="${TOUR_ANCHORS.symbolTimeline.compareCard}"]`)).toBeNull();
  });
});
