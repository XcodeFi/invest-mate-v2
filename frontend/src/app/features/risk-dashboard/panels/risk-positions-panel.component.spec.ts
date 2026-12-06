import { ComponentFixture, TestBed } from '@angular/core/testing';
import { RouterTestingModule } from '@angular/router/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { By } from '@angular/platform-browser';
import { of, throwError } from 'rxjs';
import { RiskPositionsPanelComponent } from './risk-positions-panel.component';
import { PositionRiskItem, PortfolioRiskSummary } from '../../../core/services/risk.service';
import { NotificationService } from '../../../core/services/notification.service';
import { TradePlanService } from '../../../core/services/trade-plan.service';

/**
 * Dời SL trên trang Quản lý rủi ro phải gửi tới KẾ HOẠCH khi ngưỡng đến từ kế hoạch —
 * ghi vào stop_loss_targets sẽ dựng thêm một nguồn cạnh tranh. Xem ADR-0017.
 */
describe('RiskPositionsPanelComponent — dời SL theo nguồn ngưỡng', () => {
  let fixture: ComponentFixture<RiskPositionsPanelComponent>;
  let component: RiskPositionsPanelComponent;
  let planSpy: jasmine.SpyObj<TradePlanService>;

  const position = (over: Partial<PositionRiskItem> = {}): PositionRiskItem => ({
    symbol: 'MWG',
    quantity: 100,
    currentPrice: 74100,
    marketValue: 7410000,
    positionSizePercent: 10,
    stopLossPrice: 64700,
    targetPrice: 85000,
    riskRewardRatio: 1.03,
    riskPerShare: 10000,
    riskAmount: 1000000,
    distanceToStopLossPercent: 12.7,
    distanceToTargetPercent: 14.7,
    sector: null,
    beta: null,
    positionVaR: null,
    stopLossSource: 'Plan',
    tradePlanId: 'plan-1',
    ...over
  });

  beforeEach(async () => {
    planSpy = jasmine.createSpyObj('TradePlanService', ['updateStopLoss']);
    const notifSpy = jasmine.createSpyObj('NotificationService', ['success', 'error', 'warning', 'info']);
    planSpy.updateStopLoss.and.returnValue(of(undefined as void));

    await TestBed.configureTestingModule({
      imports: [RiskPositionsPanelComponent, RouterTestingModule],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: NotificationService, useValue: notifSpy },
        { provide: TradePlanService, useValue: planSpy }
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(RiskPositionsPanelComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  function givenPositions(...positions: PositionRiskItem[]): void {
    component.riskSummary = {
      portfolioId: 'p1', totalValue: 7410000, positions, maxDrawdown: 0, valueAtRisk95: 0,
      largestPositionPercent: 10, positionCount: positions.length
    } as PortfolioRiskSummary;
    fixture.detectChanges();
  }

  it('hiện nút dời SL khi ngưỡng đến từ kế hoạch', () => {
    givenPositions(position());

    expect(fixture.debugElement.query(By.css('[data-test="move-sl-position"]'))).toBeTruthy();
  });

  it('không hiện nút khi ngưỡng đến từ bản ghi stop_loss_targets', () => {
    givenPositions(position({ stopLossSource: 'Target', tradePlanId: null }));

    expect(fixture.debugElement.query(By.css('[data-test="move-sl-position"]'))).toBeNull();
  });

  it('không hiện nút khi vị thế chưa có SL ở đâu cả', () => {
    givenPositions(position({ stopLossSource: null, tradePlanId: null, stopLossPrice: null }));

    expect(fixture.debugElement.query(By.css('[data-test="move-sl-position"]'))).toBeNull();
  });

  it('gửi tới kế hoạch, KHÔNG ghi vào stop_loss_targets', () => {
    givenPositions(position());

    component.openMoveSl(position());
    component.submitMoveSl({ newStopLoss: 71000, reason: 'pyramid xong' });

    expect(planSpy.updateStopLoss).toHaveBeenCalledWith('plan-1', {
      newStopLoss: 71000, reason: 'pyramid xong'
    });
  });

  it('dời SL thành công thì phát changed để trang cha tải lại', () => {
    let emitted = 0;
    component.changed.subscribe(() => emitted++);

    component.openMoveSl(position());
    component.submitMoveSl({ newStopLoss: 71000 });

    expect(emitted).toBe(1);
    expect(component.slMovePosition).toBeNull();
  });

  it('mở modal nạp đúng SL hiện tại', () => {
    component.openMoveSl(position({ stopLossPrice: 64700 }));

    expect(component.slMoveCurrent).toBe(64700);
    expect(component.slMovePosition?.tradePlanId).toBe('plan-1');
  });

  it('lỗi API thì giữ modal mở và báo lỗi', () => {
    const notif = TestBed.inject(NotificationService) as jasmine.SpyObj<NotificationService>;
    planSpy.updateStopLoss.and.returnValue(throwError(() => new Error('boom')));

    component.openMoveSl(position());
    component.submitMoveSl({ newStopLoss: 71000 });

    expect(notif.error).toHaveBeenCalled();
    expect(component.slMovePosition).not.toBeNull();
    expect(component.slMoveSubmitting).toBe(false);
  });

  it('nhãn nguồn ngưỡng hiện "KH" khi SL đến từ kế hoạch', () => {
    givenPositions(position());

    const badge = fixture.debugElement.query(By.css('[data-test="sl-source-badge"]'));
    expect(badge?.nativeElement.textContent).toContain('KH');
  });
});
