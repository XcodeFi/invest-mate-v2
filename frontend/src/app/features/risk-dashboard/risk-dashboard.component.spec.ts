import { TestBed } from '@angular/core/testing';
import { RouterTestingModule } from '@angular/router/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { of } from 'rxjs';
import { RiskDashboardComponent } from './risk-dashboard.component';
import { RiskService, PortfolioRiskSummary, PositionRiskItem, DrawdownResult } from '../../core/services/risk.service';
import { PortfolioService } from '../../core/services/portfolio.service';
import { NotificationService } from '../../core/services/notification.service';

/**
 * "Sức khỏe rủi ro" trước đây chấm độ phủ SL bằng activeSLCount — đếm từ collection
 * stop_loss_targets. Vị thế có SL trong kế hoạch vẫn bị trừ 20 điểm và dán nhãn
 * "Thiếu cắt lỗ". Chấm theo ngưỡng THẬT của vị thế. Xem ADR-0017.
 */
describe('RiskDashboardComponent — độ phủ stop-loss', () => {
  let component: RiskDashboardComponent;

  const position = (over: Partial<PositionRiskItem> = {}): PositionRiskItem => ({
    symbol: 'HHV', quantity: 300, currentPrice: 10250, marketValue: 3075000,
    positionSizePercent: 100, stopLossPrice: 9000, targetPrice: null,
    riskRewardRatio: null, riskPerShare: 2700, riskAmount: 810000,
    distanceToStopLossPercent: 12.2, distanceToTargetPercent: 0,
    sector: null, beta: null, positionVaR: null,
    stopLossSource: 'Plan', tradePlanId: 'plan-1', ...over
  });

  const summary = (positions: PositionRiskItem[]): PortfolioRiskSummary => ({
    portfolioId: 'p1', totalValue: 3075000, positions,
    maxDrawdown: 0, valueAtRisk95: 0, largestPositionPercent: 100,
    positionCount: positions.length
  });

  const drawdown: DrawdownResult = {
    maxDrawdownPercent: 0, currentDrawdownPercent: 0
  } as DrawdownResult;

  beforeEach(async () => {
    const riskSpy = jasmine.createSpyObj('RiskService', [
      'getPortfolioRiskSummary', 'getDrawdown', 'getCorrelation',
      'getStopLossTargets', 'getRiskProfile', 'setRiskProfile'
    ]);
    const portfolioSpy = jasmine.createSpyObj('PortfolioService', ['getAll']);
    const notifSpy = jasmine.createSpyObj('NotificationService', ['success', 'error', 'warning', 'info']);
    portfolioSpy.getAll.and.returnValue(of([]));

    await TestBed.configureTestingModule({
      imports: [RiskDashboardComponent, RouterTestingModule],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: RiskService, useValue: riskSpy },
        { provide: PortfolioService, useValue: portfolioSpy },
        { provide: NotificationService, useValue: notifSpy }
      ]
    }).compileComponents();

    component = TestBed.createComponent(RiskDashboardComponent).componentInstance;
  });

  function labels(): string[] {
    return component.healthItems.map(i => i.label);
  }

  describe('saveRiskProfile — xóa giới hạn tuỳ chọn', () => {
    let setSpy: jasmine.Spy;
    beforeEach(() => {
      setSpy = (TestBed.inject(RiskService) as any).setRiskProfile;
      setSpy.and.returnValue(of({ id: 'x' }));
      component.selectedPortfolioId = 'p1';
      spyOn(component, 'loadDashboard');
    });

    it('ô trống → gửi cờ xóa, không gửi giá trị', () => {
      component.riskProfileForm.maxDailyTrades = null;
      component.riskProfileForm.dailyLossLimitPercent = null;

      component.saveRiskProfile();

      const body = setSpy.calls.mostRecent().args[1];
      expect(body.clearMaxDailyTrades).toBeTrue();
      expect(body.clearDailyLossLimit).toBeTrue();
      expect(body.maxDailyTrades).toBeUndefined();
      expect(body.dailyLossLimitPercent).toBeUndefined();
    });

    it('ô có giá trị → gửi giá trị, không gửi cờ xóa', () => {
      component.riskProfileForm.maxDailyTrades = 4;
      component.riskProfileForm.dailyLossLimitPercent = 2.5;

      component.saveRiskProfile();

      const body = setSpy.calls.mostRecent().args[1];
      expect(body.maxDailyTrades).toBe(4);
      expect(body.dailyLossLimitPercent).toBe(2.5);
      expect(body.clearMaxDailyTrades).toBeFalsy();
      expect(body.clearDailyLossLimit).toBeFalsy();
    });
  });

  it('không báo thiếu cắt lỗ khi SL đến từ kế hoạch (activeSLCount = 0)', () => {
    component.overview.activeSLCount = 0;

    component.calculateHealthScore(summary([position()]), drawdown, null);

    expect(labels()).toContain('Có cắt lỗ');
    expect(labels()).not.toContain('Thiếu cắt lỗ');
  });

  it('vẫn báo thiếu cắt lỗ khi không vị thế nào có ngưỡng', () => {
    component.overview.activeSLCount = 0;

    component.calculateHealthScore(
      summary([position({ stopLossPrice: null, stopLossSource: null, tradePlanId: null })]),
      drawdown, null);

    expect(labels()).toContain('Thiếu cắt lỗ');
  });

  it('không báo thiếu cắt lỗ khi danh mục chưa có vị thế nào', () => {
    component.overview.activeSLCount = 0;

    component.calculateHealthScore(summary([]), drawdown, null);

    expect(labels()).not.toContain('Thiếu cắt lỗ');
  });

  it('đủ phủ khi một phần vị thế có ngưỡng', () => {
    component.overview.activeSLCount = 0;

    component.calculateHealthScore(
      summary([position(), position({ symbol: 'T2TEST', stopLossPrice: null, stopLossSource: null })]),
      drawdown, null);

    expect(labels()).toContain('Có cắt lỗ');
  });
});

/** Đầu trang ở màn 400px: nút Hướng dẫn trang này + nút AI + ô chọn danh mục không được tràn ngang (nút nowrap ≥ 44px nên phải xuống dòng, không bóp tiêu đề). */
describe('RiskDashboardComponent — đầu trang ở 400px', () => {
  it('does not overflow horizontally and keeps every header control inside the viewport', async () => {
    const portfolioSpy = jasmine.createSpyObj('PortfolioService', ['getAll']);
    portfolioSpy.getAll.and.returnValue(of([]));
    await TestBed.configureTestingModule({
      imports: [RiskDashboardComponent, RouterTestingModule],
      providers: [
        provideHttpClient(), provideHttpClientTesting(),
        { provide: RiskService, useValue: jasmine.createSpyObj('RiskService', ['getPortfolioRiskSummary', 'getDrawdown', 'getCorrelation', 'getStopLossTargets', 'getRiskProfile']) },
        { provide: PortfolioService, useValue: portfolioSpy },
        { provide: NotificationService, useValue: jasmine.createSpyObj('NotificationService', ['success', 'error', 'warning', 'info']) }
      ]
    }).compileComponents();
    const fixture = TestBed.createComponent(RiskDashboardComponent);
    const host: HTMLElement = fixture.nativeElement;
    host.style.cssText = 'display:block;width:400px;overflow:visible';
    document.body.appendChild(host);
    const c = fixture.componentInstance;
    c.portfolios = [{ id: 'p1', name: 'Danh mục dài hạn của tôi' } as any];
    c.selectedPortfolioId = 'p1';
    c.loading = true;
    fixture.detectChanges();

    const header = host.querySelector('h1')!.parentElement!;
    const controls = Array.from(header.querySelectorAll('app-tour-button button, button, select')) as HTMLElement[];
    expect(controls.length).toBeGreaterThanOrEqual(3);
    for (const el of controls) expect(el.getBoundingClientRect().right).withContext(el.textContent?.trim() || el.tagName).toBeLessThanOrEqual(400.5);
    expect(host.scrollWidth).toBeLessThanOrEqual(host.clientWidth + 0.5);
    expect(host.querySelector('h1')!.getBoundingClientRect().width).toBeGreaterThan(120);
    host.remove();
  });
});

/**
 * VaR 95% từ backend là PHẦN TRĂM giá trị danh mục ((μ − 1,645σ) × 100 trên lợi suất ngày).
 * Thẻ VaR từng in số đó qua vndCurrency nên 2,35% hiện thành "2 đ". Hiện đúng đơn vị như trang Rủi ro chi tiết và Phân tích.
 */
describe('RiskDashboardComponent — thẻ VaR (95%)', () => {
  async function render(valueAtRisk: number): Promise<HTMLElement> {
    const portfolioSpy = jasmine.createSpyObj('PortfolioService', ['getAll']);
    portfolioSpy.getAll.and.returnValue(of([]));
    await TestBed.configureTestingModule({
      imports: [RiskDashboardComponent, RouterTestingModule],
      providers: [
        provideHttpClient(), provideHttpClientTesting(),
        { provide: RiskService, useValue: jasmine.createSpyObj('RiskService', ['getPortfolioRiskSummary', 'getDrawdown', 'getCorrelation', 'getStopLossTargets', 'getRiskProfile']) },
        { provide: PortfolioService, useValue: portfolioSpy },
        { provide: NotificationService, useValue: jasmine.createSpyObj('NotificationService', ['success', 'error', 'warning', 'info']) }
      ]
    }).compileComponents();
    const fixture = TestBed.createComponent(RiskDashboardComponent);
    const c = fixture.componentInstance;
    c.selectedPortfolioId = 'p1';
    c.loading = false;
    c.overview.valueAtRisk = valueAtRisk;
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  function varCard(host: HTMLElement): string {
    // Cả thẻ lẫn nhãn đều có chữ bắt đầu bằng "VaR (95%)"; lấy phần tử SÂU NHẤT (nhãn) để cha của nó đúng là thẻ, không phải lưới các thẻ.
    const label = Array.from(host.querySelectorAll('div')).filter(d => d.textContent?.trim().startsWith('VaR (95%)')).pop()!;
    return label.parentElement!.textContent!.replace(/\s+/g, ' ').trim();
  }

  it('hiện VaR là phần trăm giá trị danh mục, không phải tiền', async () => {
    const text = varCard(await render(2.345));

    expect(text).toContain('2.35%');
    // vndCurrency in "12 đ" (chữ đ thường, không phải ký hiệu ₫); \b của JS chỉ hiểu ASCII nên bắt "chữ số rồi đ".
    expect(text).not.toMatch(/\d\s?đ/);
    expect(text).toContain('giá trị danh mục');
  });
});
