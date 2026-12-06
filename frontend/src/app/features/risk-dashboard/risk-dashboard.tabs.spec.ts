import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap } from '@angular/router';
import { RouterTestingModule } from '@angular/router/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { BehaviorSubject, EMPTY, Subject, of, throwError } from 'rxjs';
import { RiskDashboardComponent } from './risk-dashboard.component';
import { RiskService } from '../../core/services/risk.service';
import { PortfolioService } from '../../core/services/portfolio.service';
import { NotificationService } from '../../core/services/notification.service';
import { TourService } from '../../core/services/tour.service';

describe('RiskDashboardComponent: bốn tab theo ?tab=', () => {
  let fixture: ComponentFixture<RiskDashboardComponent>;
  let component: RiskDashboardComponent;
  let params: BehaviorSubject<ReturnType<typeof convertToParamMap>>;
  let navigate: jasmine.Spy;

  const el = () => fixture.nativeElement as HTMLElement;
  const panel = (key: string) => el().querySelector(`[data-testid="risk-panel-${key}"]`) as HTMLElement;
  const visiblePanels = () => ['overview', 'positions', 'portfolio', 'profile'].filter(k => !panel(k).classList.contains('hidden'));

  function setup(initialTab: string | null) {
    params = new BehaviorSubject(convertToParamMap(initialTab ? { tab: initialTab } : {}));
    const riskSpy = jasmine.createSpyObj('RiskService', ['getPortfolioRiskSummary', 'getDrawdown', 'getCorrelation', 'getStopLossTargets', 'getRiskProfile', 'getPortfolioOptimization', 'getRiskBudget', 'getTrailingStopAlerts']);
    [riskSpy.getPortfolioRiskSummary, riskSpy.getDrawdown, riskSpy.getCorrelation, riskSpy.getStopLossTargets, riskSpy.getRiskProfile, riskSpy.getPortfolioOptimization, riskSpy.getRiskBudget, riskSpy.getTrailingStopAlerts].forEach(s => s.and.returnValue(EMPTY));
    const portfolioSpy = jasmine.createSpyObj('PortfolioService', ['getAll']);
    portfolioSpy.getAll.and.returnValue(of([]));
    TestBed.configureTestingModule({
      imports: [RiskDashboardComponent, RouterTestingModule],
      providers: [
        provideHttpClient(), provideHttpClientTesting(),
        { provide: RiskService, useValue: riskSpy },
        { provide: PortfolioService, useValue: portfolioSpy },
        { provide: NotificationService, useValue: jasmine.createSpyObj('NotificationService', ['success', 'error', 'warning', 'info']) },
        { provide: ActivatedRoute, useValue: { queryParamMap: params.asObservable() } }
      ]
    });
    navigate = spyOn(TestBed.inject(Router), 'navigate').and.resolveTo(true);
    fixture = TestBed.createComponent(RiskDashboardComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
    component.selectedPortfolioId = 'p1';
    component.loading = false;
    fixture.detectChanges();
  }

  it('không có ?tab= thì mở Tổng quan, chỉ panel đó hiện', () => {
    setup(null);

    expect(visiblePanels()).toEqual(['overview']);
  });

  it('?tab=profile mở thẳng Hồ sơ & mô phỏng; giá trị sai quay về Tổng quan', () => {
    setup('profile');
    expect(visiblePanels()).toEqual(['profile']);

    params.next(convertToParamMap({ tab: 'bậy' }));
    fixture.detectChanges();
    expect(visiblePanels()).toEqual(['overview']);
  });

  it('đổi ?tab= khi đang ở trang (điều hướng sau) cũng đổi tab', () => {
    setup(null);

    params.next(convertToParamMap({ tab: 'portfolio' }));
    fixture.detectChanges();

    expect(visiblePanels()).toEqual(['portfolio']);
  });

  it('bấm tab thì đổi panel và ghi ?tab= (Tổng quan thì bỏ khoá), thay lịch sử', () => {
    setup(null);

    (el().querySelector('[data-testid="risk-tab-positions"]') as HTMLElement).click();
    fixture.detectChanges();

    expect(visiblePanels()).toEqual(['positions']);
    expect(navigate).toHaveBeenCalledWith([], jasmine.objectContaining({ queryParams: { tab: 'positions' }, queryParamsHandling: 'merge', replaceUrl: true }));

    (el().querySelector('[data-testid="risk-tab-overview"]') as HTMLElement).click();
    expect(navigate.calls.mostRecent().args[1]).toEqual(jasmine.objectContaining({ queryParams: { tab: null } }));
  });

  it('thanh tab có đủ bốn nút với nhãn ngắn, cuộn ngang được ở màn hẹp', () => {
    setup(null);

    const labels = Array.from(el().querySelectorAll('[role="tab"]')).map(b => b.textContent!.trim());
    expect(labels).toEqual(['Tổng quan', 'Vị thế & SL/TP', 'Danh mục', 'Hồ sơ & mô phỏng']);
    expect(el().querySelector('[role="tablist"]')!.parentElement!.className).toContain('overflow-x-auto');
  });

  it('chỉ MỘT khối tương quan và MỘT form hồ sơ trên cả trang', () => {
    setup(null);

    expect(el().querySelectorAll('app-risk-correlation-panel').length).toBe(1);
    expect(el().querySelectorAll('app-risk-profile-form').length).toBe(1);
    expect(el().textContent).not.toContain('Cảnh báo tương quan');
    expect(el().textContent).not.toContain('Cặp tương quan cao');
  });

  it('các khối nằm đúng tab: SL/TP ở Vị thế, tương quan + drawdown ở Danh mục, hồ sơ + stress test ở Hồ sơ', () => {
    setup(null);

    expect(panel('positions').querySelector('app-risk-sltp-panel')).not.toBeNull();
    expect(panel('positions').querySelector('app-risk-positions-panel')).not.toBeNull();
    expect(panel('portfolio').querySelector('app-risk-correlation-panel')).not.toBeNull();
    expect(panel('portfolio').querySelector('app-risk-drawdown-panel')).not.toBeNull();
    expect(panel('profile').querySelector('app-risk-profile-form')).not.toBeNull();
    expect(panel('profile').textContent).toContain('Stress');
  });

  it('đăng ký hàm hiện tab cho tour khi mở trang và huỷ khi đóng; gọi hàm đó đổi tab ngay', () => {
    const reg = spyOn(TourService.prototype, 'registerTabActivator').and.callThrough();
    setup(null);

    expect(reg).toHaveBeenCalledTimes(1);
    reg.calls.mostRecent().args[0]('profile');
    expect(visiblePanels()).toEqual(['profile']);
  });

  it('làm mới sau khi lưu / dời SL (loadDashboard(true)) không gỡ các panel: giữ trạng thái đang mở', () => {
    setup('profile');
    const profilePanel = panel('profile');

    component.loadDashboard(true);
    fixture.detectChanges();

    expect(component.loading).toBeFalse();
    expect(panel('profile')).toBe(profilePanel);
    expect(visiblePanels()).toEqual(['profile']);
  });

  it('đổi danh mục giữa lúc đang tải: phản hồi cũ về muộn không ghi đè phản hồi của danh mục mới', () => {
    setup(null);
    const risk = TestBed.inject(RiskService) as jasmine.SpyObj<RiskService>;
    const old$ = new Subject<any>();
    const new$ = new Subject<any>();
    const summary = (value: number) => ({ totalValue: value, positionCount: 0, valueAtRisk95: 0, largestPositionPercent: 0, positions: [] });
    const quiet = (s: jasmine.Spy, v: any) => s.and.returnValue(of(v));
    quiet(risk.getDrawdown as any, { maxDrawdownPercent: 0, currentDrawdownPercent: 0 });
    quiet(risk.getCorrelation as any, { pairs: [] });
    quiet(risk.getStopLossTargets as any, { items: [] });
    quiet(risk.getRiskProfile as any, { maxPositionSizePercent: 20, maxDrawdownAlertPercent: 15 });
    (risk.getPortfolioRiskSummary as jasmine.Spy).and.callFake((id: string) => id === 'p1' ? old$ : new$);

    component.selectedPortfolioId = 'p1';
    component.loadDashboard();
    component.selectedPortfolioId = 'p2';
    component.loadDashboard();

    new$.next(summary(222)); new$.complete();
    old$.next(summary(111)); old$.complete();

    expect(component.overview.totalValue).toBe(222);
    expect(component.riskSummary?.totalValue).toBe(222);
    expect(component.loading).toBeFalse();
  });

  it('đổi danh mục (loadDashboard() không tham số) vẫn hiện "Đang tải..."', () => {
    setup(null);

    component.loadDashboard();
    fixture.detectChanges();

    expect(component.loading).toBeTrue();
    expect(el().textContent).toContain('Đang tải');
  });

  it('đổi A→B mà B lỗi: không còn dữ liệu của A trên màn hình, ô hồ sơ không điền sẵn theo A', () => {
    setup(null);
    const risk = TestBed.inject(RiskService) as jasmine.SpyObj<RiskService>;
    const summary = { totalValue: 111, positionCount: 0, valueAtRisk95: 0, largestPositionPercent: 0, positions: [] };
    (risk.getPortfolioRiskSummary as jasmine.Spy).and.returnValue(of(summary));
    (risk.getDrawdown as jasmine.Spy).and.returnValue(of({ maxDrawdownPercent: 0, currentDrawdownPercent: 0 }));
    (risk.getCorrelation as jasmine.Spy).and.returnValue(of({ pairs: [] }));
    (risk.getStopLossTargets as jasmine.Spy).and.returnValue(of({ items: [] }));
    (risk.getRiskProfile as jasmine.Spy).and.returnValue(of({ maxPositionSizePercent: 20, maxDrawdownAlertPercent: 15 }));

    component.selectedPortfolioId = 'A';
    component.loadDashboard();
    expect(component.riskSummary).not.toBeNull();
    expect(component.riskProfile).not.toBeNull();

    (risk.getPortfolioRiskSummary as jasmine.Spy).and.returnValue(throwError(() => new Error('boom')));
    component.selectedPortfolioId = 'B';
    component.loadDashboard();

    expect(component.riskSummary).toBeNull();
    expect(component.drawdownResult).toBeNull();
    expect(component.correlationMatrix).toBeNull();
    expect(component.slTargets).toBeNull();
    expect(component.riskProfile).toBeNull();
    expect(component.loading).toBeFalse();
  });

  it('đổi danh mục: dữ liệu của danh mục cũ bị xoá ngay khi bắt đầu tải (không hiện tạm số của A dưới tên B)', () => {
    setup(null);
    const risk = TestBed.inject(RiskService) as jasmine.SpyObj<RiskService>;
    (risk.getPortfolioRiskSummary as jasmine.Spy).and.returnValue(of({ totalValue: 111, positionCount: 0, valueAtRisk95: 0, largestPositionPercent: 0, positions: [] }));
    (risk.getDrawdown as jasmine.Spy).and.returnValue(of({ maxDrawdownPercent: 0, currentDrawdownPercent: 0 }));
    (risk.getCorrelation as jasmine.Spy).and.returnValue(of({ pairs: [] }));
    (risk.getStopLossTargets as jasmine.Spy).and.returnValue(of({ items: [] }));
    (risk.getRiskProfile as jasmine.Spy).and.returnValue(of({ maxPositionSizePercent: 20, maxDrawdownAlertPercent: 15 }));
    component.selectedPortfolioId = 'A';
    component.loadDashboard();

    (risk.getPortfolioRiskSummary as jasmine.Spy).and.returnValue(new Subject<any>());
    component.selectedPortfolioId = 'B';
    component.loadDashboard();

    expect(component.riskSummary).toBeNull();
    expect(component.riskProfile).toBeNull();
  });

  it('làm mới im lặng (loadDashboard(true)) giữ dữ liệu cũ trong lúc tải', () => {
    setup(null);
    const risk = TestBed.inject(RiskService) as jasmine.SpyObj<RiskService>;
    (risk.getPortfolioRiskSummary as jasmine.Spy).and.returnValue(of({ totalValue: 111, positionCount: 0, valueAtRisk95: 0, largestPositionPercent: 0, positions: [] }));
    (risk.getDrawdown as jasmine.Spy).and.returnValue(of({ maxDrawdownPercent: 0, currentDrawdownPercent: 0 }));
    (risk.getCorrelation as jasmine.Spy).and.returnValue(of({ pairs: [] }));
    (risk.getStopLossTargets as jasmine.Spy).and.returnValue(of({ items: [] }));
    (risk.getRiskProfile as jasmine.Spy).and.returnValue(of({ maxPositionSizePercent: 20, maxDrawdownAlertPercent: 15 }));
    component.selectedPortfolioId = 'A';
    component.loadDashboard();

    (risk.getPortfolioRiskSummary as jasmine.Spy).and.returnValue(new Subject<any>());
    component.loadDashboard(true);

    expect(component.riskSummary).not.toBeNull();
  });
});
