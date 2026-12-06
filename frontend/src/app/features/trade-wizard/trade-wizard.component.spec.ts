import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router } from '@angular/router';
import { RouterTestingModule } from '@angular/router/testing';
import { of, throwError } from 'rxjs';
import { TradeWizardComponent } from './trade-wizard.component';
import { PortfolioService } from '../../core/services/portfolio.service';
import { RiskService } from '../../core/services/risk.service';
import { TradeService } from '../../core/services/trade.service';
import { JournalEntryService } from '../../core/services/journal-entry.service';
import { TradePlanService } from '../../core/services/trade-plan.service';
import { NotificationService } from '../../core/services/notification.service';

describe('TradeWizardComponent — thực hiện một kế hoạch (E2)', () => {
  let component: TradeWizardComponent;
  let planSpy: jasmine.SpyObj<TradePlanService>;
  let tradeSpy: jasmine.SpyObj<TradeService>;
  let riskSpy: jasmine.SpyObj<RiskService>;
  let notif: jasmine.SpyObj<NotificationService>;
  let router: Router;

  const tradePlan = (over: any = {}) => ({
    id: 'plan-1', symbol: 'VNM', direction: 'Buy', entryPrice: 80000, stopLoss: 75000, target: 90000,
    quantity: 300, portfolioId: 'p1', lots: [], ...over
  });

  function setup(query: Record<string, string>, plan: any = tradePlan()) {
    planSpy = jasmine.createSpyObj('TradePlanService', ['getById', 'updateStatus', 'create']);
    planSpy.getById.and.returnValue(plan instanceof Error ? throwError(() => plan) : of(plan));
    tradeSpy = jasmine.createSpyObj('TradeService', ['create']);
    tradeSpy.create.and.returnValue(of({ id: 't1' } as any));
    riskSpy = jasmine.createSpyObj('RiskService', ['setStopLossTarget']);
    riskSpy.setStopLossTarget.and.returnValue(of({} as any));
    notif = jasmine.createSpyObj('NotificationService', ['success', 'error', 'info', 'warning']);
    const portfolios = jasmine.createSpyObj('PortfolioService', ['getAll']);
    portfolios.getAll.and.returnValue(of([{ id: 'p1', name: 'Danh mục A', currentCapital: 1 }]));
    TestBed.configureTestingModule({
      imports: [TradeWizardComponent, RouterTestingModule],
      providers: [
        { provide: TradePlanService, useValue: planSpy }, { provide: TradeService, useValue: tradeSpy },
        { provide: RiskService, useValue: riskSpy }, { provide: NotificationService, useValue: notif },
        { provide: PortfolioService, useValue: portfolios },
        { provide: JournalEntryService, useValue: jasmine.createSpyObj('JournalEntryService', ['create']) },
        { provide: ActivatedRoute, useValue: { snapshot: { queryParams: query } } },
      ]
    });
    router = TestBed.inject(Router);
    spyOn(router, 'navigate').and.resolveTo(true);
    const fixture = TestBed.createComponent(TradeWizardComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  }

  it('không có planId: chuyển sang trang Kế hoạch giao dịch, không tải gì', () => {
    setup({});
    expect(router.navigate).toHaveBeenCalledWith(['/trade-plan']);
    expect(planSpy.getById).not.toHaveBeenCalled();
    expect(notif.info).toHaveBeenCalled();
  });

  it('chỉ còn 4 bước (không có Chiến lược); không tạo kế hoạch, không đổi trạng thái kế hoạch lúc mở', () => {
    setup({ planId: 'plan-1' });
    expect(component.steps).toEqual(['Kế hoạch', 'Checklist', 'Xác nhận', 'Nhật ký']);
    expect(planSpy.updateStatus).not.toHaveBeenCalled();
    expect(planSpy.create).not.toHaveBeenCalled();
  });

  it('đọc kế hoạch từ server; số lượng mặc định theo kế hoạch', () => {
    setup({ planId: 'plan-1' });
    expect(component.planLoaded).toBeTrue();
    expect(component.plan).toEqual({ portfolioId: 'p1', symbol: 'VNM', direction: 'Buy', entryPrice: 80000, stopLoss: 75000, takeProfit: 90000 });
    expect(component.quantity).toBe(300);
    expect(component.riskReward).toBe(2);
  });

  it('có lô: số lượng và giá mặc định theo lô; lô không tồn tại thì báo lỗi, không cho đi tiếp', () => {
    const lots = [{ lotNumber: 2, plannedPrice: 78000, plannedQuantity: 100, status: 'Pending' }];
    setup({ planId: 'plan-1', lotNumber: '2' }, tradePlan({ lots }));
    expect(component.quantity).toBe(100);
    expect(component.plan.entryPrice).toBe(78000);

    TestBed.resetTestingModule();
    setup({ planId: 'plan-1', lotNumber: '9' }, tradePlan({ lots }));
    expect(component.planLoaded).toBeFalse();
    expect(component.planLoadError).toContain('lô 9');
    expect(component.canProceed()).toBeFalse();
  });

  it('tải kế hoạch lỗi: báo lỗi, không cho đi tiếp', () => {
    setup({ planId: 'plan-1' }, new Error('boom'));
    expect(component.planLoadError).toContain('Không thể tải kế hoạch');
    expect(component.canProceed()).toBeFalse();
  });

  it('số lượng sửa được; lệnh MUA phải là lô chẵn, số lượng phải > 0', () => {
    setup({ planId: 'plan-1' });
    component.quantity = 250;
    expect(component.quantityError).toContain('lô chẵn');
    expect(component.canProceed()).toBeFalse();
    component.quantity = 0;
    expect(component.quantityError).toContain('lớn hơn 0');
    component.quantity = 200;
    expect(component.quantityError).toBe('');
    expect(component.canProceed()).toBeTrue();
  });

  it('ghi lệnh: một lời gọi với planId + lô + số lượng đã sửa, không gửi phí/thuế (server tự tính)', () => {
    const lots = [{ lotNumber: 2, plannedPrice: 78000, plannedQuantity: 100, status: 'Pending' }];
    setup({ planId: 'plan-1', lotNumber: '2' }, tradePlan({ lots }));
    component.quantity = 200;

    component.recordTrade();

    expect(tradeSpy.create).toHaveBeenCalledTimes(1);
    const p = tradeSpy.create.calls.mostRecent().args[0];
    expect(p).toEqual(jasmine.objectContaining({ planId: 'plan-1', lotNumber: 2, quantity: 200, price: 78000, symbol: 'VNM', tradeType: 'Buy', portfolioId: 'p1' }));
    expect(p.fee).toBeUndefined();
    expect(p.tax).toBeUndefined();
    expect(component.createdTradeId).toBe('t1');
    expect(riskSpy.setStopLossTarget).toHaveBeenCalledWith(jasmine.objectContaining({ tradeId: 't1', stopLossPrice: 75000, targetPrice: 90000 }));
    expect(planSpy.create).not.toHaveBeenCalled();
  });

  it('server từ chối: hiện lý do ở `detail` (ProblemDetails), không báo thành công, không ghi stop-loss', () => {
    setup({ planId: 'plan-1' });
    tradeSpy.create.and.returnValue(throwError(() => ({ error: { title: 'Bad Request', detail: 'Kế hoạch chưa qua cổng kỷ luật' } })));

    component.recordTrade();

    expect(notif.error).toHaveBeenCalledWith('Lỗi', 'Kế hoạch chưa qua cổng kỷ luật');
    expect(notif.success).not.toHaveBeenCalled();
    expect(component.isRecording).toBeFalse();
    expect(component.createdTradeId).toBeNull();
    expect(riskSpy.setStopLossTarget).not.toHaveBeenCalled();
  });

  it('không ghi lệnh khi số lượng sai hoặc đang ghi', () => {
    setup({ planId: 'plan-1' });
    component.quantity = 150;
    component.recordTrade();
    expect(tradeSpy.create).not.toHaveBeenCalled();
  });
});
