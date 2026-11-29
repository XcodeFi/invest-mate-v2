import { By } from '@angular/platform-browser';
import { IndicatorChartComponent } from '../../shared/components/indicator-chart/indicator-chart.component';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { BehaviorSubject, of } from 'rxjs';
import { SymbolTimelineComponent } from './symbol-timeline.component';
import { JournalEntryService } from '../../core/services/journal-entry.service';
import { CurrentScenario, MarketDataService, TechnicalAnalysis, TechnicalSeries } from '../../core/services/market-data.service';
import { MarketEventService } from '../../core/services/market-event.service';
import { NotificationService } from '../../core/services/notification.service';

const N = 60;
const iso = (d: Date) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
const daysAgo = (n: number) => { const d = new Date(); d.setDate(d.getDate() - n); return d; };
const flat = (v: number) => Array.from({ length: N }, () => v);
const dates = Array.from({ length: N }, (_, i) => `${iso(daysAgo(N - 1 - i))}T00:00:00Z`);

const series = (): TechnicalSeries => ({
  adjusted: true, symbol: 'VNM', dates,
  open: flat(100), high: flat(101), low: flat(99), close: flat(100), volume: flat(1000),
  ema20: flat(112), ema50: flat(100), ema200: flat(98), bollingerUpper: flat(110), bollingerMiddle: flat(100), bollingerLower: flat(90),
  rsi14: flat(72), stochK: flat(50), stochD: flat(50), macdLine: flat(2), macdSignal: flat(1), macdHistogram: flat(1),
  adx: flat(18), plusDi: flat(20), minusDi: flat(15), atr14: flat(2), obv: flat(1000), mfi14: flat(50), volumeSma20: flat(1000),
});

const scenario = (): CurrentScenario => ({
  label: 'Nhãn kịch bản thử', asOfDate: '2026-11-27T00:00:00', isVn30: true, vn30Note: null, reason: null, reasonText: null,
  states: [{
    key: 'breakout-55', titleVi: 'Vừa vượt đỉnh 55 phiên', definition: 'Định nghĩa thử.', signalDate: '2026-11-25T00:00:00', ageSessions: 2, bucket: '1-5',
    level: 100.4, invalidationLevel: 100.4, invalidationRule: 'Kịch bản sai nếu đóng cửa dưới 100,4.', sessionsLeftInWindow: 3, historicalMatch: null,
    historicalMatchNote: 'Chưa có số liệu lịch sử cho kịch bản này.', ownEpisodes: { count: 1, dates: ['2026-05-04T00:00:00'], note: 'Chỉ đếm.' }
  }],
  caveats: [], disclaimer: 'Tần suất lịch sử, không phải xác suất hay dự đoán.',
});

describe('SymbolTimelineComponent: thẻ Kịch bản hiện tại so với lịch sử', () => {
  let fixture: ComponentFixture<SymbolTimelineComponent>;
  let component: SymbolTimelineComponent;

  function setup(withStats: boolean) {
    TestBed.resetTestingModule();
    const route = { snapshot: { paramMap: convertToParamMap({ symbol: 'vnm' }), queryParams: {} }, queryParamMap: new BehaviorSubject(convertToParamMap({})).asObservable() } as any;
    const market = jasmine.createSpyObj<MarketDataService>('MarketDataService', ['getTechnicalSeries', 'getTechnicalAnalysis']);
    market.getTechnicalSeries.and.callFake(() => of(series()));
    market.getTechnicalAnalysis.and.callFake(() => of({
      symbol: 'VNM', currentPrice: 100, supportLevels: [95], resistanceLevels: [105], suggestedEntry: 100, suggestedStopLoss: 95, suggestedTarget: 110,
      overallSignal: 'buy', overallSignalVi: 'MUA', ...(withStats ? { currentScenario: scenario() } : {}),
    } as unknown as TechnicalAnalysis));
    const journal = jasmine.createSpyObj<JournalEntryService>('JournalEntryService', ['getTimeline', 'create']);
    journal.getTimeline.and.callFake(() => of({ symbol: 'VNM', items: [], holdingPeriods: [], emotionSummary: null, behavioralPatterns: [] } as any));
    TestBed.configureTestingModule({
      imports: [SymbolTimelineComponent],
      providers: [
        provideRouter([]), provideHttpClient(), provideHttpClientTesting(),
        { provide: ActivatedRoute, useValue: route },
        { provide: MarketDataService, useValue: market },
        { provide: JournalEntryService, useValue: journal },
        { provide: MarketEventService, useValue: jasmine.createSpyObj<MarketEventService>('MarketEventService', ['create']) },
        { provide: NotificationService, useValue: jasmine.createSpyObj<NotificationService>('NotificationService', ['error', 'success', 'warning']) },
      ],
    });
    spyOn(TestBed.inject(Router), 'navigate').and.resolveTo(true);
    fixture = TestBed.createComponent(SymbolTimelineComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
    fixture.detectChanges();
  }

  const click = (group: string) => {
    (fixture.nativeElement.querySelector(`button[data-group="${group}"]`) as HTMLButtonElement).click();
    fixture.detectChanges();
  };
  const q = (id: string): HTMLElement | null => fixture.nativeElement.querySelector(`[data-testid="${id}"]`);

  afterEach(() => fixture?.destroy());

  it('exposes the analysis stats through the getter', () => {
    setup(true);
    expect(component.currentScenario?.label).toBe('Nhãn kịch bản thử');
  });

  it('the getter is null, not undefined, when the backend sends no stats', () => {
    setup(false);
    expect(component.currentScenario).toBeNull();
  });

  it('shows the card in the Tổng hợp group and binds the getter value into it', () => {
    setup(true);
    click('tong-hop');

    expect(q('scenario-card')).not.toBeNull();
    expect((q('scenario-title')!.textContent ?? '').trim()).toBe('Nhãn kịch bản thử');
  });

  it('shows no card before a group is chosen or in any other group', () => {
    setup(true);
    expect(q('scenario-card')).toBeNull();
    for (const g of ['xu-huong', 'dong-luong', 'bien-dong', 'dong-tien', 'moc-gia']) {
      click(g);
      expect(q('scenario-card')).withContext(g).toBeNull();
    }
  });

  it('shows no card in the Tổng hợp group when the analysis carries no stats (old backend)', () => {
    setup(false);
    click('tong-hop');
    expect(q('scenario-card')).toBeNull();
  });

  it('clicking an earlier episode date of the symbol moves the chart focus to that date', async () => {
    setup(true);
    click('tong-hop');
    const chart = fixture.debugElement.query(By.directive(IndicatorChartComponent)).componentInstance as IndicatorChartComponent;
    expect(chart.focusDate).toBeNull();

    (fixture.nativeElement.querySelector('[data-testid="scenario-own-date"]') as HTMLElement).click();
    fixture.detectChanges();

    expect(chart.focusDate).toEqual({ date: '2026-05-04T00:00:00', seq: 1 });
  });

  it('clicking the same past date again hands the chart a new request so it can focus again', () => {
    setup(true);
    click('tong-hop');
    const chart = fixture.debugElement.query(By.directive(IndicatorChartComponent)).componentInstance as IndicatorChartComponent;
    const button = () => fixture.nativeElement.querySelector('[data-testid="scenario-own-date"]') as HTMLElement;

    button().click();
    fixture.detectChanges();
    const first = chart.focusDate;
    button().click();
    fixture.detectChanges();

    expect(chart.focusDate!.date).toBe(first!.date);
    expect(chart.focusDate!.seq).toBe(first!.seq + 1);
    expect(chart.focusDate).not.toBe(first);
  });
});
