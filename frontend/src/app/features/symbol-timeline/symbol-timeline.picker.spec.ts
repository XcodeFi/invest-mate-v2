import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { BehaviorSubject, of } from 'rxjs';
import { SymbolTimelineComponent } from './symbol-timeline.component';
import { RECENT_SYMBOLS_KEY } from './recent-symbols';
import { JournalEntryService } from '../../core/services/journal-entry.service';
import { MarketDataService } from '../../core/services/market-data.service';
import { MarketEventService } from '../../core/services/market-event.service';
import { NotificationService } from '../../core/services/notification.service';
import { PositionsService } from '../../core/services/positions.service';
import { WatchlistService } from '../../core/services/watchlist.service';

describe('SymbolTimelineComponent: chưa có mã (mở từ menu)', () => {
  let fixture: ComponentFixture<SymbolTimelineComponent>;
  let http: HttpTestingController;
  let market: jasmine.SpyObj<MarketDataService>;
  let journal: jasmine.SpyObj<JournalEntryService>;
  const el = () => fixture.nativeElement as HTMLElement;

  function setup(params: Record<string, string> = {}) {
    const route = { snapshot: { paramMap: convertToParamMap(params), queryParams: {} }, queryParamMap: new BehaviorSubject(convertToParamMap({})).asObservable() } as any;
    market = jasmine.createSpyObj<MarketDataService>('MarketDataService', ['getTechnicalSeries', 'getTechnicalAnalysis']);
    market.getTechnicalSeries.and.returnValue(of({} as any));
    market.getTechnicalAnalysis.and.returnValue(of({} as any));
    journal = jasmine.createSpyObj<JournalEntryService>('JournalEntryService', ['getTimeline', 'create']);
    journal.getTimeline.and.returnValue(of({ symbol: 'VNM', items: [], holdingPeriods: [], emotionSummary: null, behavioralPatterns: [] } as any));
    TestBed.configureTestingModule({
      imports: [SymbolTimelineComponent],
      providers: [
        provideRouter([]), provideHttpClient(), provideHttpClientTesting(),
        { provide: ActivatedRoute, useValue: route },
        { provide: MarketDataService, useValue: market },
        { provide: JournalEntryService, useValue: journal },
        { provide: MarketEventService, useValue: jasmine.createSpyObj<MarketEventService>('MarketEventService', ['create']) },
        { provide: NotificationService, useValue: jasmine.createSpyObj<NotificationService>('NotificationService', ['error', 'success', 'warning']) },
        { provide: PositionsService, useValue: { getAll: () => of([]) } },
        { provide: WatchlistService, useValue: { getAll: () => of([]), getDetail: () => of({ items: [] }) } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(SymbolTimelineComponent);
    fixture.detectChanges();
    fixture.detectChanges();
  }

  beforeEach(() => { try { localStorage.removeItem(RECENT_SYMBOLS_KEY); } catch { /* bỏ qua */ } });
  afterEach(() => { fixture?.destroy(); try { localStorage.removeItem(RECENT_SYMBOLS_KEY); } catch { /* bỏ qua */ } });

  it('shows the picker landing instead of an empty page', () => {
    setup();

    expect(el().querySelector('[data-testid="picker"]')).not.toBeNull();
    expect(el().querySelector('h1')!.textContent!.trim()).toBe('Dòng thời gian mã');
    expect(el().textContent).not.toContain('— Dòng thời gian');
  });

  it('makes NO data call at all with an empty symbol (series, analysis, timeline, HTTP)', () => {
    setup();

    expect(market.getTechnicalSeries).not.toHaveBeenCalled();
    expect(market.getTechnicalAnalysis).not.toHaveBeenCalled();
    expect(journal.getTimeline).not.toHaveBeenCalled();
    http.expectNone(() => true);
  });

  it('shows none of the chart, timeline, thesis panel or action buttons', () => {
    setup();

    const text = el().textContent ?? '';
    expect(el().querySelector('app-indicator-chart')).toBeNull();
    expect(el().querySelector('app-thesis-card')).toBeNull();
    expect(el().querySelector('app-ai-chat-panel')).toBeNull();
    expect(text).not.toContain('Đang tải biểu đồ');
    expect(text).not.toContain('Chưa có dữ liệu timeline');
    for (const label of ['Ghi nhật ký', 'Sự kiện', 'Cập nhật tin tức', 'AI Review', 'Xuất dữ liệu']) expect(text).withContext(label).not.toContain(label);
    expect(Array.from(el().querySelectorAll('button')).map(b => (b.textContent ?? '').trim()).filter(t => ['1T', '3T', '6T', '1N'].includes(t))).toEqual([]);
  });

  it('a whitespace-only or missing symbol param still lands on the picker', () => {
    setup({ symbol: '' });

    expect(el().querySelector('[data-testid="picker"]')).not.toBeNull();
  });

  it('with a symbol the normal page shows and the picker does not; the symbol is remembered as recent', () => {
    setup({ symbol: 'vnm' });

    expect(el().querySelector('[data-testid="picker"]')).toBeNull();
    expect(el().querySelector('h1')!.textContent).toContain('VNM — Dòng thời gian');
    expect(journal.getTimeline).toHaveBeenCalled();
    expect(JSON.parse(localStorage.getItem(RECENT_SYMBOLS_KEY)!)).toEqual(['VNM']);
  });

  it('the picker landing does not record anything as recent', () => {
    setup();

    expect(localStorage.getItem(RECENT_SYMBOLS_KEY)).toBeNull();
  });
});
