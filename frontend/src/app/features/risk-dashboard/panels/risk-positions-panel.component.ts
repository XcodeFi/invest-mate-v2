import { Component, EventEmitter, Input, Output } from '@angular/core';
import { CommonModule } from '@angular/common';
import { PortfolioRiskSummary, PositionRiskItem, RiskProfile } from '../../../core/services/risk.service';
import { TradePlanService } from '../../../core/services/trade-plan.service';
import { NotificationService } from '../../../core/services/notification.service';
import { VndCurrencyPipe } from '../../../shared/pipes/vnd-currency.pipe';
import { MoveStopLossModalComponent } from '../../../shared/components/move-stop-loss-modal/move-stop-loss-modal.component';
import { SymbolLinkDirective } from '../../../shared/directives/symbol-link.directive';

/** Rủi ro theo vị thế (bảng + thẻ điện thoại) kèm nút "Dời" stop-loss cho vị thế có ngưỡng từ kế hoạch. Dữ liệu do trang cha truyền vào. */
@Component({
  selector: 'app-risk-positions-panel',
  standalone: true,
  imports: [CommonModule, VndCurrencyPipe, SymbolLinkDirective, MoveStopLossModalComponent],
  template: `
    <div data-testid="risk-positions-panel">
      <h3 class="text-lg font-semibold mb-4">Rủi ro theo vị thế</h3>
      <!-- Desktop table -->
      <div class="hidden md:block overflow-x-auto">
        <table class="min-w-full divide-y divide-gray-200">
          <thead class="bg-gray-50">
            <tr>
              <th class="px-4 py-3 text-left text-xs font-medium text-gray-500 uppercase">Mã CK</th>
              <th class="px-4 py-3 text-right text-xs font-medium text-gray-500 uppercase">KL</th>
              <th class="px-4 py-3 text-right text-xs font-medium text-gray-500 uppercase">Giá hiện tại</th>
              <th class="px-4 py-3 text-right text-xs font-medium text-gray-500 uppercase">Giá trị</th>
              <th class="px-4 py-3 text-right text-xs font-medium text-gray-500 uppercase">Tỷ trọng</th>
              <th class="px-4 py-3 text-right text-xs font-medium text-gray-500 uppercase">SL</th>
              <th class="px-4 py-3 text-right text-xs font-medium text-gray-500 uppercase">TP</th>
              <th class="px-4 py-3 text-right text-xs font-medium text-gray-500 uppercase">R:R</th>
            </tr>
          </thead>
          <tbody class="bg-white divide-y divide-gray-200">
            <tr *ngFor="let pos of riskSummary?.positions || []">
              <td class="px-4 py-3 font-medium text-blue-600" [appSymbolLink]="pos.symbol">{{ pos.symbol }}</td>
              <td class="px-4 py-3 text-right">{{ pos.quantity | number:'1.0-0' }}</td>
              <td class="px-4 py-3 text-right">{{ pos.currentPrice | vndCurrency }}</td>
              <td class="px-4 py-3 text-right">{{ pos.marketValue | vndCurrency }}</td>
              <td class="px-4 py-3 text-right">
                <span class="px-2 py-1 rounded text-xs font-medium"
                  [class.bg-red-100]="pos.positionSizePercent > (riskProfile?.maxPositionSizePercent || 20)"
                  [class.text-red-700]="pos.positionSizePercent > (riskProfile?.maxPositionSizePercent || 20)"
                  [class.bg-green-100]="pos.positionSizePercent <= (riskProfile?.maxPositionSizePercent || 20)"
                  [class.text-green-700]="pos.positionSizePercent <= (riskProfile?.maxPositionSizePercent || 20)">
                  {{ pos.positionSizePercent | number:'1.1-1' }}%
                </span>
              </td>
              <td class="px-4 py-3 text-right text-red-500">
                <div class="flex items-center justify-end gap-1.5">
                  <span>{{ pos.stopLossPrice ? (pos.stopLossPrice | vndCurrency) : '-' }}</span>
                  <span *ngIf="pos.stopLossSource === 'Plan'" data-test="sl-source-badge"
                    title="Ngưỡng lấy từ kế hoạch"
                    class="px-1 py-0.5 text-[10px] font-medium bg-amber-100 text-amber-800 rounded">KH</span>
                  <button *ngIf="canMoveStopLoss(pos)" (click)="openMoveSl(pos)"
                    data-test="move-sl-position" title="Dời stop-loss"
                    class="px-1.5 py-0.5 text-[11px] bg-white border border-amber-500 text-amber-700 hover:bg-amber-50 rounded">
                    Dời
                  </button>
                </div>
              </td>
              <td class="px-4 py-3 text-right text-green-500">{{ pos.targetPrice ? (pos.targetPrice | vndCurrency) : '-' }}</td>
              <td class="px-4 py-3 text-right">{{ pos.riskRewardRatio ? (pos.riskRewardRatio | number:'1.1-1') : '-' }}</td>
            </tr>
            <tr *ngIf="!riskSummary?.positions?.length">
              <td colspan="8" class="px-4 py-8 text-center text-gray-500">Chưa có vị thế nào</td>
            </tr>
          </tbody>
        </table>
      </div>
      <!-- Mobile cards -->
      <div class="md:hidden space-y-3">
        <div *ngFor="let pos of riskSummary?.positions || []"
          class="bg-gray-50 rounded-lg p-3 space-y-2">
          <div class="flex items-center justify-between">
            <span class="font-bold text-blue-600" [appSymbolLink]="pos.symbol">{{ pos.symbol }}</span>
            <span class="px-2 py-0.5 rounded text-xs font-medium"
              [class.bg-red-100]="pos.positionSizePercent > (riskProfile?.maxPositionSizePercent || 20)"
              [class.text-red-700]="pos.positionSizePercent > (riskProfile?.maxPositionSizePercent || 20)"
              [class.bg-green-100]="pos.positionSizePercent <= (riskProfile?.maxPositionSizePercent || 20)"
              [class.text-green-700]="pos.positionSizePercent <= (riskProfile?.maxPositionSizePercent || 20)">
              {{ pos.positionSizePercent | number:'1.1-1' }}%
            </span>
          </div>
          <div class="grid grid-cols-2 gap-x-4 gap-y-1 text-sm">
            <div><span class="text-gray-500">KL:</span> <span class="font-medium">{{ pos.quantity | number:'1.0-0' }}</span></div>
            <div><span class="text-gray-500">Giá:</span> <span class="font-medium">{{ pos.currentPrice | vndCurrency }}</span></div>
            <div><span class="text-gray-500">GT:</span> <span class="font-medium">{{ pos.marketValue | vndCurrency }}</span></div>
            <div><span class="text-gray-500">R:R:</span> <span class="font-medium">{{ pos.riskRewardRatio ? (pos.riskRewardRatio | number:'1.1-1') : '-' }}</span></div>
            <div class="flex items-center gap-1.5">
              <span class="text-red-500">SL:</span>
              <span class="font-medium text-red-500">{{ pos.stopLossPrice ? (pos.stopLossPrice | vndCurrency) : '-' }}</span>
              <button *ngIf="canMoveStopLoss(pos)" (click)="openMoveSl(pos)" title="Dời stop-loss"
                class="px-1.5 py-0.5 text-[11px] bg-white border border-amber-500 text-amber-700 rounded">Dời</button>
            </div>
            <div><span class="text-green-500">TP:</span> <span class="font-medium text-green-500">{{ pos.targetPrice ? (pos.targetPrice | vndCurrency) : '-' }}</span></div>
          </div>
        </div>
        <div *ngIf="!riskSummary?.positions?.length" class="py-8 text-center text-gray-500">Chưa có vị thế nào</div>
      </div>
    </div>
    <app-move-stop-loss-modal
      [open]="!!slMovePosition"
      [symbol]="slMovePosition?.symbol || ''"
      [currentStopLoss]="slMoveCurrent"
      direction="Buy"
      [submitting]="slMoveSubmitting"
      (confirm)="submitMoveSl($event)"
      (cancel)="closeMoveSl()"></app-move-stop-loss-modal>
  `
})
export class RiskPositionsPanelComponent {
  @Input() riskSummary: PortfolioRiskSummary | null = null;
  @Input() riskProfile: RiskProfile | null = null;
  /** Đã dời SL xong: trang cha tải lại dữ liệu. */
  @Output() changed = new EventEmitter<void>();

  // Dời SL cho vị thế mà ngưỡng đến từ kế hoạch — gửi tới kế hoạch, KHÔNG ghi
  // stop_loss_targets, tránh dựng thêm nguồn cạnh tranh. Xem ADR-0017.
  // Hướng cố định 'Buy': PositionRiskItem không mang hướng, và vị thế ở đây luôn là long
  // (RiskCalculationService bỏ qua quantity <= 0). Hỗ trợ short thì phải thêm hướng vào DTO.
  slMovePosition: PositionRiskItem | null = null;
  slMoveCurrent = 0;
  slMoveSubmitting = false;

  constructor(
    private tradePlanService: TradePlanService,
    private notification: NotificationService
  ) {}

  canMoveStopLoss(pos: PositionRiskItem): boolean {
    return pos.stopLossSource === 'Plan' && !!pos.tradePlanId && !!pos.stopLossPrice;
  }

  openMoveSl(pos: PositionRiskItem): void {
    this.slMovePosition = pos;
    this.slMoveCurrent = pos.stopLossPrice ?? 0;
    this.slMoveSubmitting = false;
  }

  closeMoveSl(): void {
    this.slMovePosition = null;
    this.slMoveSubmitting = false;
  }

  submitMoveSl(payload: { newStopLoss: number; reason?: string }): void {
    const planId = this.slMovePosition?.tradePlanId;
    if (!planId) return;
    this.slMoveSubmitting = true;
    this.tradePlanService.updateStopLoss(planId, payload).subscribe({
      next: () => {
        this.notification.success('Đã dời SL', `SL mới ${payload.newStopLoss.toLocaleString('vi-VN')}`);
        this.closeMoveSl();
        this.changed.emit();
      },
      error: () => {
        this.notification.error('Không dời được SL', 'Thử lại sau ít phút.');
        this.slMoveSubmitting = false;
      }
    });
  }
}
