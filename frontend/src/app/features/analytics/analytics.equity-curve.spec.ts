import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { of, EMPTY } from 'rxjs';

import { AnalyticsComponent } from './analytics.component';
import { PnlService } from '../../core/services/pnl.service';
import { AnalyticsService } from '../../core/services/analytics.service';
import { AdvancedAnalyticsService, EquityCurvePoint } from '../../core/services/advanced-analytics.service';
import { PortfolioService } from '../../core/services/portfolio.service';
import { CapitalFlowService } from '../../core/services/capital-flow.service';

const point = (over: Partial<EquityCurvePoint> = {}): EquityCurvePoint => ({
  date: '2026-08-14T00:00:00Z', portfolioValue: 49_878_795, dailyReturn: -0.2424, cumulativeReturn: -0.2424,
  cashBalance: 9_000_000, investedValue: 40_878_795, unrealizedPnL: -121_205, ...over
});

const ZEROS = {
  portfolioId: 'p', cagr: 0, sharpeRatio: 0, sortinoRatio: 0, winRate: 0, profitFactor: 0, expectancy: 0, maxDrawdown: 0, totalReturn: 0,
  totalTrades: 0, winningTrades: 0, losingTrades: 0, averageWin: 0, averageLoss: 0, grossProfit: 0, grossLoss: 0
} as any;

describe('AnalyticsComponent — Equity Curve gộp lịch sử snapshot', () => {
  let fixture: ComponentFixture<AnalyticsComponent>;
  let cmp: AnalyticsComponent;
  let adv: jasmine.SpyObj<AdvancedAnalyticsService>;
  let router: Router;
  const text = () => (fixture.nativeElement as HTMLElement).textContent!.replace(/\s+/g, ' ');

  function setup(query: Record<string, string> = {}) {
    const pnl = jasmine.createSpyObj('PnlService', ['getSummary']);
    pnl.getSummary.and.returnValue(of({
      totalValue: 0, totalCost: 0, totalPnL: 0, totalPnLPercent: 0,
      portfolios: [{ portfolioId: 'p1', portfolioName: 'A', positions: [] }, { portfolioId: 'p2', portfolioName: 'B', positions: [] }]
    } as any));
    const analytics = jasmine.createSpyObj('AnalyticsService', ['getPerformance', 'getRiskSummary']);
    analytics.getPerformance.and.returnValue(of(ZEROS));
    analytics.getRiskSummary.and.returnValue(of({ portfolioId: 'p', totalValue: 0, maxDrawdown: 0, valueAtRisk95: 0, largestPositionPercent: 0, positionCount: 0 } as any));
    adv = jasmine.createSpyObj('AdvancedAnalyticsService', ['getPerformance', 'getEquityCurve', 'getMonthlyReturns', 'getSavingsComparison', 'getBankRates']);
    adv.getPerformance.and.returnValue(of(ZEROS));
    adv.getEquityCurve.and.returnValue(of({ portfolioId: 'p2', points: [point({ date: '2026-08-13T00:00:00Z', portfolioValue: 50_000_000, unrealizedPnL: 1_000_000, cashBalance: 10_000_000, investedValue: 40_000_000 }), point()] } as any));
    adv.getMonthlyReturns.and.returnValue(of({ portfolioId: 'p2', returns: [], years: [] } as any));
    const portfolios = jasmine.createSpyObj('PortfolioService', ['getAll']);
    portfolios.getAll.and.returnValue(of([]));
    const flows = jasmine.createSpyObj('CapitalFlowService', ['getTimeWeightedReturn', 'getFlowHistory']);
    flows.getTimeWeightedReturn.and.returnValue(EMPTY);
    flows.getFlowHistory.and.returnValue(EMPTY);
    TestBed.configureTestingModule({
      imports: [AnalyticsComponent],
      providers: [
        provideRouter([]), provideHttpClient(), provideHttpClientTesting(),
        { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap: convertToParamMap(query) }, queryParamMap: of(convertToParamMap(query)) } },
        { provide: PnlService, useValue: pnl }, { provide: AnalyticsService, useValue: analytics },
        { provide: AdvancedAnalyticsService, useValue: adv }, { provide: PortfolioService, useValue: portfolios },
        { provide: CapitalFlowService, useValue: flows },
      ],
    });
    router = TestBed.inject(Router);
    fixture = TestBed.createComponent(AnalyticsComponent);
    cmp = fixture.componentInstance;
    document.body.appendChild(fixture.nativeElement);
    fixture.detectChanges();
  }

  afterEach(() => { fixture?.destroy(); fixture?.nativeElement.remove(); });

  it('đọc query portfolioId + tab=equity: chọn đúng danh mục, mở tab Equity Curve và tải đường cong của danh mục đó', () => {
    setup({ portfolioId: 'p2', tab: 'equity' });
    expect(cmp.selectedPortfolioId).toBe('p2');
    expect(cmp.activeTab).toBe('equity');
    expect(adv.getEquityCurve).toHaveBeenCalledWith('p2');
    expect(adv.getEquityCurve).not.toHaveBeenCalledWith('p1');
  });

  it('portfolioId trong query không nằm trong danh sách danh mục đã tải thì bị bỏ, quay về lựa chọn mặc định (danh mục đầu tiên)', () => {
    setup({ portfolioId: 'khong-phai-cua-ban', tab: 'equity' });
    expect(cmp.selectedPortfolioId).toBe('');
    expect(adv.getEquityCurve).toHaveBeenCalledWith('p1');
    expect(adv.getEquityCurve).not.toHaveBeenCalledWith('khong-phai-cua-ban');
  });

  it('tab lạ trong query bị bỏ qua (giữ Tổng quan), không có query thì hành vi cũ', () => {
    setup({ tab: 'khong-co-tab' });
    expect(cmp.activeTab).toBe('overview');
    expect(cmp.selectedPortfolioId).toBe('');
  });

  it('bấm một điểm: sang /snapshots?portfolioId&date với NGÀY UTC của điểm (không lệch múi giờ, kể cả chuỗi không có Z)', () => {
    setup({ portfolioId: 'p2', tab: 'equity' });
    const nav = spyOn(router, 'navigate').and.resolveTo(true);
    cmp.equityCurve = { portfolioId: 'p2', points: [point({ date: '2026-08-14T00:00:00Z' }), point({ date: '2026-08-15T00:00:00' })] };

    cmp.openSnapshotAt(0);
    expect(nav).toHaveBeenCalledWith(['/snapshots'], { queryParams: { portfolioId: 'p2', date: '2026-08-14' } });
    cmp.openSnapshotAt(1);
    expect(nav).toHaveBeenCalledWith(['/snapshots'], { queryParams: { portfolioId: 'p2', date: '2026-08-15' } });
    nav.calls.reset();
    cmp.openSnapshotAt(9);   // chỉ số ngoài đường cong: không làm gì
    expect(nav).not.toHaveBeenCalled();
  });

  it('chú giải điểm có đủ cột của bảng snapshot cũ: giá trị, tiền mặt, đầu tư, lãi/lỗ chưa thực hiện, lợi suất ngày (chưa loại trừ nạp/rút), tích luỹ', () => {
    setup({ portfolioId: 'p2', tab: 'equity' });
    const t = cmp.tooltipLines(point()).join(' | ');
    expect(t).toContain('Tiền mặt');
    expect(t).toContain('9.000.000');
    expect(t).toContain('Đầu tư');
    expect(t).toContain('40.878.795');
    expect(t).toContain('chưa thực hiện');
    expect(t).toContain('-121.205');
    expect(t).toContain('chưa loại trừ nạp/rút');
    expect(t).toContain('-0,24%');
  });

  it('bảng Equity Curve có thêm cột Tiền mặt, Đầu tư, Lãi/lỗ chưa thực hiện với số liệu của từng snapshot', () => {
    setup({ portfolioId: 'p2', tab: 'equity' });
    const t = text();
    expect(t).toContain('Tiền mặt');
    expect(t).toContain('Đầu tư');
    expect(t).toContain('9.000.000 đ');
    expect(t).toContain('40.878.795 đ');
    expect(t).toContain('-121.205 đ');
  });

  it('đường giá trị là đường gấp khúc thật (tension 0), không làm mượt thành giá trị không có', () => {
    setup({ portfolioId: 'p2', tab: 'equity' });
    cmp.renderEquityCurveChart();
    const chart = (cmp as any).equityCurveChart;
    expect(chart.data.datasets[0].tension).toBe(0);
  });

  it('bấm/trỏ trúng điểm được cả khi đường có trên 30 điểm (điểm ẩn): chế độ tương tác theo trục x, không đòi trúng đúng chấm', () => {
    setup({ portfolioId: 'p2', tab: 'equity' });
    cmp.renderEquityCurveChart();
    const opts = (cmp as any).equityCurveChart.options;
    expect(opts.interaction.mode).toBe('index');
    expect(opts.interaction.intersect).toBeFalse();
  });

  it('nhãn trục giá không lặp: các mốc sát nhau dưới 100 triệu có một chữ số thập phân, từ 100 triệu trở lên là số nguyên', () => {
    setup();
    const f = (v: number) => cmp.formatVndShort(v);
    expect(new Set([f(49_500_000), f(49_600_000), f(49_700_000)]).size).toBe(3);
    expect(f(49_500_000)).toBe('49.5M');
    expect(f(50_000_000)).toBe('50M');
    expect(f(150_000_000)).toBe('150M');
    expect(f(1_500_000_000)).toBe('1.5B');
    expect(f(2_000_000_000)).toBe('2B');
    expect(f(12_000)).toBe('12K');
  });

  it('thẻ "Tổng lợi nhuận" nói rõ phạm vi là tất cả danh mục (biểu đồ bên dưới chỉ của danh mục đang chọn)', () => {
    setup();
    expect(text()).toContain('Tất cả danh mục');
  });
});
