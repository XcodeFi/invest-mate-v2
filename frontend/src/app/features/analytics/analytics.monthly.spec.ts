import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { BehaviorSubject, of, EMPTY, Subject } from 'rxjs';

import { AnalyticsComponent } from './analytics.component';
import { PnlService } from '../../core/services/pnl.service';
import { AnalyticsService } from '../../core/services/analytics.service';
import { AdvancedAnalyticsService } from '../../core/services/advanced-analytics.service';
import { PortfolioService } from '../../core/services/portfolio.service';
import { CapitalFlowService } from '../../core/services/capital-flow.service';

const ZEROS = {
  portfolioId: 'p', cagr: 0, sharpeRatio: 0, sortinoRatio: 0, winRate: 0, profitFactor: 0, expectancy: 0, maxDrawdown: 0, totalReturn: 0,
  totalTrades: 0, winningTrades: 0, losingTrades: 0, averageWin: 0, averageLoss: 0, grossProfit: 0, grossLoss: 0
} as any;

// 2025-12: -2.5, 2026-01: +4, 2026-02: -1, 2026-03: +6.5 (tháng mới nhất có dữ liệu)
const MONTHLY = {
  portfolioId: 'p1', years: [2025, 2026],
  returns: [
    { year: 2025, month: 12, returnPercent: -2.5 }, { year: 2026, month: 1, returnPercent: 4 },
    { year: 2026, month: 2, returnPercent: -1 }, { year: 2026, month: 3, returnPercent: 6.5 },
  ]
};

describe('AnalyticsComponent — tab "Theo tháng" (gộp Báo cáo tháng)', () => {
  let fixture: ComponentFixture<AnalyticsComponent>;
  let cmp: AnalyticsComponent;
  let query$: BehaviorSubject<ReturnType<typeof convertToParamMap>>;
  const text = () => (fixture.nativeElement as HTMLElement).textContent!.replace(/\s+/g, ' ');
  const q = (id: string) => (fixture.nativeElement as HTMLElement).querySelector(`[data-testid="${id}"]`) as HTMLElement | null;
  const settle = () => new Promise(r => setTimeout(r, 30));

  function setup(query: Record<string, string> = {}, monthly: any = MONTHLY) {
    const pnl = jasmine.createSpyObj('PnlService', ['getSummary']);
    pnl.getSummary.and.returnValue(of({
      totalValue: 0, totalCost: 0, totalPnL: 0, totalPnLPercent: 0,
      portfolios: [{ portfolioId: 'p1', portfolioName: 'A', positions: [] }, { portfolioId: 'p2', portfolioName: 'B', positions: [] }]
    } as any));
    const analytics = jasmine.createSpyObj('AnalyticsService', ['getPerformance', 'getRiskSummary']);
    analytics.getPerformance.and.returnValue(of(ZEROS));
    analytics.getRiskSummary.and.returnValue(of({ portfolioId: 'p', totalValue: 0, maxDrawdown: 0, valueAtRisk95: 0, largestPositionPercent: 0, positionCount: 0 } as any));
    const adv = jasmine.createSpyObj('AdvancedAnalyticsService', ['getPerformance', 'getEquityCurve', 'getMonthlyReturns', 'getSavingsComparison', 'getBankRates']);
    adv.getPerformance.and.returnValue(of(ZEROS));
    adv.getEquityCurve.and.returnValue(of({ portfolioId: 'p1', points: [] } as any));
    adv.getMonthlyReturns.and.returnValue(of(monthly));
    const portfolios = jasmine.createSpyObj('PortfolioService', ['getAll']);
    portfolios.getAll.and.returnValue(of([]));
    const flows = jasmine.createSpyObj('CapitalFlowService', ['getTimeWeightedReturn', 'getFlowHistory']);
    flows.getTimeWeightedReturn.and.returnValue(EMPTY);
    flows.getFlowHistory.and.returnValue(EMPTY);
    query$ = new BehaviorSubject(convertToParamMap(query));
    TestBed.configureTestingModule({
      imports: [AnalyticsComponent],
      providers: [
        provideRouter([]), provideHttpClient(), provideHttpClientTesting(),
        { provide: ActivatedRoute, useValue: { snapshot: { get queryParamMap() { return query$.value; } }, queryParamMap: query$.asObservable() } },
        { provide: PnlService, useValue: pnl }, { provide: AnalyticsService, useValue: analytics },
        { provide: AdvancedAnalyticsService, useValue: adv }, { provide: PortfolioService, useValue: portfolios },
        { provide: CapitalFlowService, useValue: flows },
      ],
    });
    fixture = TestBed.createComponent(AnalyticsComponent);
    cmp = fixture.componentInstance;
    document.body.appendChild(fixture.nativeElement);
    fixture.detectChanges();
  }

  afterEach(() => { fixture?.destroy(); fixture?.nativeElement.remove(); });

  it('tải thẳng ?tab=monthly: mở tab Theo tháng và biểu đồ cột được vẽ (không cần bấm đổi tab)', async () => {
    setup({ tab: 'monthly' });
    fixture.detectChanges();
    await settle();
    expect(cmp.activeTab).toBe('monthly');
    expect((cmp as any).monthlyBarChart).not.toBeNull();
  });

  it('chuyển trang sau đó (?tab đổi khi component đang mở) cũng đổi tab và vẽ biểu đồ; tab lạ bị bỏ qua', async () => {
    setup();
    expect(cmp.activeTab).toBe('overview');

    query$.next(convertToParamMap({ tab: 'khong-co' }));
    expect(cmp.activeTab).toBe('overview');

    query$.next(convertToParamMap({ tab: 'monthly' }));
    fixture.detectChanges();
    await settle();
    expect(cmp.activeTab).toBe('monthly');
    expect((cmp as any).monthlyBarChart).not.toBeNull();
  });

  it('hàng KPI thật từ lợi suất tháng: số tháng lãi, tháng lỗ, tốt nhất, xấu nhất; không còn số giao dịch/win rate/P&L/drawdown theo tháng', () => {
    setup({ tab: 'monthly' });
    fixture.detectChanges();

    expect(q('kpi-profit-months')!.textContent).toContain('2');
    expect(q('kpi-losing-months')!.textContent).toContain('2');
    expect(q('kpi-best-month')!.textContent).toContain('+6,50%');
    expect(q('kpi-worst-month')!.textContent).toContain('-2,50%');
    const t = q('monthly-tab')!.textContent!;
    expect(t).not.toContain('Số giao dịch');
    expect(t).not.toContain('Max Drawdown');
    expect(t).not.toContain('Win Rate');
  });

  it('tháng chọn mặc định là tháng mới nhất có dữ liệu; bấm một ô trong bảng đổi tháng chọn và thẻ tháng chọn', () => {
    setup({ tab: 'monthly' });
    fixture.detectChanges();
    expect(cmp.selectedMonth).toEqual({ year: 2026, month: 3 });
    expect(q('kpi-selected-month')!.textContent).toContain('Tháng 3/2026');
    expect(q('kpi-selected-month')!.textContent).toContain('+6,50%');

    (q('month-cell-2025-12') as HTMLElement).click();
    fixture.detectChanges();
    expect(cmp.selectedMonth).toEqual({ year: 2025, month: 12 });
    expect(q('kpi-selected-month')!.textContent).toContain('Tháng 12/2025');
    expect(q('kpi-selected-month')!.textContent).toContain('-2,50%');
    expect(q('month-cell-2025-12')!.getAttribute('aria-pressed')).toBe('true');
    expect(q('month-cell-2026-3')!.getAttribute('aria-pressed')).toBe('false');
  });

  it('nút "AI Tổng kết" mở khung với năm/tháng ĐÃ CHỌN và danh mục đang xem dữ liệu', () => {
    setup({ tab: 'monthly', portfolioId: 'p2' });
    fixture.detectChanges();
    (q('month-cell-2026-1') as HTMLElement).click();
    fixture.detectChanges();

    expect(cmp.aiMonthContext()).toEqual({ portfolioId: 'p2', year: 2026, month: 1 });
    (q('monthly-ai-summary') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(cmp.showMonthlyAi).toBeTrue();
  });

  it('không có dữ liệu tháng: không có hàng KPI, không có nút AI Tổng kết, giữ thông báo thiếu dữ liệu', () => {
    setup({ tab: 'monthly', portfolioId: 'p1' }, { portfolioId: 'p1', years: [], returns: [] });
    fixture.detectChanges();
    expect(cmp.selectedMonth).toBeNull();
    expect(q('kpi-selected-month')).toBeNull();
    expect(q('monthly-ai-summary')).toBeNull();
    expect(q('monthly-tab')!.textContent).toContain('Chưa đủ dữ liệu');
  });

  it('đổi danh mục: tháng chọn và ngữ cảnh AI không bao giờ ghép danh mục mới với tháng của danh mục cũ, kể cả khi dữ liệu mới chưa về hoặc về lệch thứ tự', () => {
    setup({ tab: 'monthly', portfolioId: 'p1' });
    fixture.detectChanges();
    (q('month-cell-2025-12') as HTMLElement).click();
    expect(cmp.aiMonthContext()).toEqual({ portfolioId: 'p1', year: 2025, month: 12 });

    const adv = TestBed.inject(AdvancedAnalyticsService) as jasmine.SpyObj<AdvancedAnalyticsService>;
    const p2 = new Subject<any>();
    adv.getMonthlyReturns.and.returnValue(p2.asObservable());
    cmp.selectedPortfolioId = 'p2';
    cmp.onPortfolioChangeNew();
    fixture.detectChanges();

    expect(cmp.selectedMonth).toBeNull();
    expect(cmp.aiMonthContext()).toEqual({ portfolioId: 'p2', year: undefined, month: undefined });

    p2.next({ portfolioId: 'p2', years: [2026], returns: [{ year: 2026, month: 2, returnPercent: 1 }] });
    expect(cmp.aiMonthContext()).toEqual({ portfolioId: 'p2', year: 2026, month: 2 });
  });

  it('phản hồi tháng của danh mục cũ về muộn bị bỏ, không ghi đè danh mục đang xem', () => {
    setup({ tab: 'monthly', portfolioId: 'p1' });
    const adv = TestBed.inject(AdvancedAnalyticsService) as jasmine.SpyObj<AdvancedAnalyticsService>;
    const slow = new Subject<any>();
    adv.getMonthlyReturns.and.returnValue(slow.asObservable());
    cmp.selectedPortfolioId = 'p2';
    cmp.onPortfolioChangeNew();
    const slowP2 = slow;
    const slowP3 = new Subject<any>();
    adv.getMonthlyReturns.and.returnValue(slowP3.asObservable());
    cmp.selectedPortfolioId = 'p3';
    cmp.onPortfolioChangeNew();

    slowP3.next({ portfolioId: 'p3', years: [2026], returns: [{ year: 2026, month: 5, returnPercent: 2 }] });
    slowP2.next({ portfolioId: 'p2', years: [2026], returns: [{ year: 2026, month: 4, returnPercent: 9 }] });

    expect(cmp.selectedMonth).toEqual({ year: 2026, month: 5 });
    expect(cmp.aiMonthContext()).toEqual({ portfolioId: 'p3', year: 2026, month: 5 });
  });

  it('"Tháng tốt nhất" đổi màu theo dấu: âm thì đỏ, dương thì xanh', () => {
    setup({ tab: 'monthly', portfolioId: 'p1' }, { portfolioId: 'p1', years: [2026], returns: [{ year: 2026, month: 1, returnPercent: -3 }, { year: 2026, month: 2, returnPercent: -1 }] });
    fixture.detectChanges();
    expect(q('kpi-best-month')!.className).toContain('text-red-600');
    expect(q('kpi-best-month')!.className).not.toContain('text-green-600');

    cmp.monthlyReturns = MONTHLY as any;
    fixture.detectChanges();
    expect(q('kpi-best-month')!.className).toContain('text-green-600');
  });

  it('"Tháng xấu nhất" đổi màu theo dấu: toàn tháng dương thì xanh, có tháng âm thì đỏ', () => {
    setup({ tab: 'monthly', portfolioId: 'p1' }, { portfolioId: 'p1', years: [2026], returns: [{ year: 2026, month: 1, returnPercent: 3 }, { year: 2026, month: 2, returnPercent: 1 }] });
    fixture.detectChanges();
    expect(q('kpi-worst-month')!.className).toContain('text-green-600');
    expect(q('kpi-worst-month')!.className).not.toContain('text-red-600');

    cmp.monthlyReturns = MONTHLY as any;
    fixture.detectChanges();
    expect(q('kpi-worst-month')!.className).toContain('text-red-600');
  });

  it('không hiện "-0,00%": số âm làm tròn về 0 và -0 đều ra "0,00%"', () => {
    setup();
    expect(cmp.pctVi(-0)).toBe('0,00%');
    expect(cmp.pctVi(-0.001)).toBe('0,00%');
    expect(cmp.pctVi(0.001)).toBe('0,00%');
    expect(cmp.pctVi(-0.24)).toBe('-0,24%');
    expect(cmp.pctVi(6.5)).toBe('+6,50%');
  });

  it('gợi ý "Bấm vào một điểm" ở Equity Curve chỉ hiện khi đã chọn một danh mục (chế độ tất cả danh mục bấm không làm gì)', () => {
    setup({ tab: 'equity' });
    adv_curve(cmp);
    fixture.detectChanges();
    expect(q('equity-click-hint')).toBeNull();

    cmp.selectedPortfolioId = 'p1';
    fixture.detectChanges();
    expect(q('equity-click-hint')).not.toBeNull();
  });

  it('tooltip dùng dấu phẩy thập phân kiểu Việt cho phần trăm, như bảng', () => {
    setup();
    const t = cmp.tooltipLines({
      date: '2026-08-14T00:00:00Z', portfolioValue: 1, dailyReturn: -0.2424, cumulativeReturn: 12.5,
      cashBalance: 0, investedValue: 0, unrealizedPnL: 0
    }).join(' | ');
    expect(t).toContain('-0,24%');
    expect(t).toContain('+12,50%');
    expect(t).not.toContain('-0.24%');
  });
});

function adv_curve(c: AnalyticsComponent) {
  c.equityCurve = { portfolioId: 'p1', points: [{ date: '2026-08-14T00:00:00Z', portfolioValue: 1, dailyReturn: 0, cumulativeReturn: 0, cashBalance: 0, investedValue: 0, unrealizedPnL: 0 }] };
}
