import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { BehaviorSubject, of } from 'rxjs';
import { SymbolTimelineComponent } from './symbol-timeline.component';
import { IndicatorChartComponent } from '../../shared/components/indicator-chart/indicator-chart.component';
import { JournalEntryService } from '../../core/services/journal-entry.service';
import { CurrentScenario, MarketDataService, TechnicalAnalysis, TechnicalSeries } from '../../core/services/market-data.service';
import { MarketEventService } from '../../core/services/market-event.service';
import { NotificationService } from '../../core/services/notification.service';
import { INDEX_EVENTS_NOTE } from '../../shared/market/index-symbol';

const N = 60;
const iso = (d: Date) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
const daysAgo = (n: number) => { const d = new Date(); d.setDate(d.getDate() - n); return d; };
const flat = (v: number) => Array.from({ length: N }, () => v);
const dates = Array.from({ length: N }, (_, i) => `${iso(daysAgo(N - 1 - i))}T00:00:00Z`);

const series = (symbol: string): TechnicalSeries => ({
  adjusted: true, symbol, dates,
  open: flat(1650), high: flat(1660), low: flat(1640), close: flat(1650), volume: flat(1000),
  ema20: flat(1640), ema50: flat(1600), ema200: flat(1500), bollingerUpper: flat(1700), bollingerMiddle: flat(1650), bollingerLower: flat(1600),
  rsi14: flat(55), stochK: flat(50), stochD: flat(50), macdLine: flat(2), macdSignal: flat(1), macdHistogram: flat(1),
  adx: flat(18), plusDi: flat(20), minusDi: flat(15), atr14: flat(2), obv: flat(1000), mfi14: flat(50), volumeSma20: flat(1000),
});

const scenario = (): CurrentScenario => ({
  label: 'Nhãn kịch bản thử', asOfDate: '2026-11-27T00:00:00', isVn30: false, vn30Note: null, reason: null, reasonText: null,
  states: [], caveats: [], disclaimer: 'Tần suất lịch sử, không phải xác suất hay dự đoán.',
});

/** VN-Index xem như một mã: có biểu đồ và chỉ báo, nhưng không phải thứ giao dịch (không nhật ký, hồ sơ, luận điểm, định giá, kịch bản) và nguồn tin sự kiện chưa có cho chỉ số. */
describe('SymbolTimelineComponent: VN-Index như một mã', () => {
  let fixture: ComponentFixture<SymbolTimelineComponent>;
  let market: jasmine.SpyObj<MarketDataService>;
  let events: jasmine.SpyObj<MarketEventService>;
  let navigate: jasmine.Spy;
  let component: SymbolTimelineComponent;

  function setup(symbol: string) {
    TestBed.resetTestingModule();
    const route = { snapshot: { paramMap: convertToParamMap({ symbol }), queryParams: {} }, queryParamMap: new BehaviorSubject(convertToParamMap({})).asObservable() } as any;
    market = jasmine.createSpyObj<MarketDataService>('MarketDataService', ['getTechnicalSeries', 'getTechnicalAnalysis']);
    market.getTechnicalSeries.and.callFake(() => of(series(symbol.toUpperCase())));
    market.getTechnicalAnalysis.and.callFake(() => of({
      symbol: symbol.toUpperCase(), currentPrice: 1650, supportLevels: [1600], resistanceLevels: [1700], suggestedEntry: 1650, suggestedStopLoss: 1600, suggestedTarget: 1700,
      overallSignal: 'neutral', overallSignalVi: 'TRUNG LẬP', currentScenario: scenario(), confluenceScore: 72,
    } as unknown as TechnicalAnalysis));
    const journal = jasmine.createSpyObj<JournalEntryService>('JournalEntryService', ['getTimeline', 'create']);
    journal.getTimeline.and.callFake(() => of({ symbol: symbol.toUpperCase(), items: [], holdingPeriods: [], emotionSummary: null, behavioralPatterns: [] } as any));
    events = jasmine.createSpyObj<MarketEventService>('MarketEventService', ['create', 'crawl']);
    TestBed.configureTestingModule({
      imports: [SymbolTimelineComponent],
      providers: [
        provideRouter([]), provideHttpClient(), provideHttpClientTesting(),
        { provide: ActivatedRoute, useValue: route },
        { provide: MarketDataService, useValue: market },
        { provide: JournalEntryService, useValue: journal },
        { provide: MarketEventService, useValue: events },
        { provide: NotificationService, useValue: jasmine.createSpyObj<NotificationService>('NotificationService', ['error', 'success', 'warning']) },
      ],
    });
    navigate = spyOn(TestBed.inject(Router), 'navigate').and.resolveTo(true);
    fixture = TestBed.createComponent(SymbolTimelineComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
    fixture.detectChanges();
  }

  const el = (): HTMLElement => fixture.nativeElement;
  const q = (id: string): HTMLElement | null => el().querySelector(`[data-testid="${id}"]`);
  const buttonTexts = (): string[] => Array.from(el().querySelectorAll('button')).map(b => (b.textContent ?? '').trim());
  const openGroup = (g: string) => { (el().querySelector(`button[data-group="${g}"]`) as HTMLButtonElement).click(); fixture.detectChanges(); };

  afterEach(() => fixture?.destroy());

  it('still draws the chart and loads the indicators for VNINDEX (symbol in any case)', () => {
    setup('vnindex');

    expect(market.getTechnicalSeries).toHaveBeenCalledWith('VNINDEX', jasmine.anything());
    expect(market.getTechnicalAnalysis).toHaveBeenCalledWith('VNINDEX');
    expect(fixture.debugElement.query(sel => sel.componentInstance instanceof IndicatorChartComponent)).not.toBeNull();
  });

  it('hides every action that does not apply to an index: journal, AI review, news crawl and the company dossier link', () => {
    setup('VNINDEX');

    const texts = buttonTexts();
    expect(texts).not.toContain('+ Ghi nhật ký');
    expect(texts).not.toContain('AI Review');
    expect(texts).not.toContain('Cập nhật tin tức');
    expect(q('header-dossier-link')).toBeNull();
  });

  it('hides the thesis and valuation cards and the scenario card in the Tổng hợp group even when the analysis carries a scenario', () => {
    setup('VNINDEX');
    openGroup('tong-hop');

    expect(el().querySelector('app-thesis-card')).toBeNull();
    expect(el().querySelector('app-valuation-card')).toBeNull();
    expect(q('scenario-card')).toBeNull();
  });

  it('says on screen that the news source has no index feed, and offers the manual event button instead of the crawl', () => {
    setup('VNINDEX');

    const note = q('index-events-note');
    expect(note).not.toBeNull();
    expect(note!.textContent).toContain(INDEX_EVENTS_NOTE);
    expect(buttonTexts()).toContain('+ Sự kiện');
  });

  it('the empty state of the index never points to the journal, only to the manual event button', () => {
    setup('VNINDEX');

    const empty = (el().textContent ?? '').replace(/\s+/g, ' ');
    expect(empty).toContain('Chưa có dữ liệu timeline cho VNINDEX');
    expect(empty).not.toContain('ghi nhật ký');
    expect(empty).toContain('Chưa có sự kiện nào được ghi cho VN-Index');
  });

  it('redirects the VN-INDEX spelling to the canonical /VNINDEX URL and uses VNINDEX for every call', () => {
    setup('vn-index');

    expect(navigate).toHaveBeenCalledWith(['/symbol-timeline', 'VNINDEX'], { replaceUrl: true, queryParamsHandling: 'preserve' });
    expect(market.getTechnicalSeries).toHaveBeenCalledWith('VNINDEX', jasmine.anything());
    expect(market.getTechnicalAnalysis).toHaveBeenCalledWith('VNINDEX');
    expect(market.getTechnicalSeries).not.toHaveBeenCalledWith('VN-INDEX', jasmine.anything());
  });

  it('does not redirect when the URL is already canonical, nor for a normal stock', () => {
    setup('VNINDEX');
    expect(navigate).not.toHaveBeenCalledWith(['/symbol-timeline', 'VNINDEX'], jasmine.anything());
    setup('fpt');
    expect(navigate).not.toHaveBeenCalledWith(['/symbol-timeline', jasmine.anything()], jasmine.anything());
  });

  it('in Tổng hợp the index shows no entry / stop-loss / target: no price lines on the chart, no "Gợi ý của hệ thống" sentence, but the confluence score stays', () => {
    setup('VNINDEX');
    openGroup('tong-hop');

    const text = (el().textContent ?? '').replace(/\s+/g, ' ');
    expect(component.groupLayers.priceLines.map(l => l.label)).not.toContain('Giá vào');
    expect(component.groupLayers.priceLines.map(l => l.label)).not.toContain('Cắt lỗ');
    expect(component.groupLayers.priceLines.map(l => l.label)).not.toContain('Chốt lời');
    expect(component.groupLayers.notes).not.toContain('Chưa có gợi ý giao dịch');
    expect(text).not.toContain('Gợi ý của hệ thống');
    expect(text).toContain('Điểm Confluence 72');
  });

  it('leaves a normal stock exactly as before: all actions, cards and no index note', () => {
    setup('FPT');
    openGroup('tong-hop');

    const texts = buttonTexts();
    expect(texts).toContain('+ Ghi nhật ký');
    expect(texts).toContain('AI Review');
    expect(texts).toContain('Cập nhật tin tức');
    expect(q('header-dossier-link')).not.toBeNull();
    expect(el().querySelector('app-thesis-card')).not.toBeNull();
    expect(el().querySelector('app-valuation-card')).not.toBeNull();
    expect(q('scenario-card')).not.toBeNull();
    expect(q('index-events-note')).toBeNull();
    expect(component.groupLayers.priceLines.map(l => l.label)).toEqual(['Giá vào', 'Cắt lỗ', 'Chốt lời']);
    expect((el().textContent ?? '').replace(/\s+/g, ' ')).toContain('Gợi ý của hệ thống');
    expect((el().textContent ?? '').replace(/\s+/g, ' ')).toContain('Hãy ghi nhật ký đầu tiên');
  });
});
