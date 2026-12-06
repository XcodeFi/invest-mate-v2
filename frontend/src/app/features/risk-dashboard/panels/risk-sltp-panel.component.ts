import { Component, EventEmitter, Input, OnChanges, Output, SimpleChanges } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { PortfolioRiskSummary, RiskService, SetStopLossTargetRequest, StopLossTargetsResponse } from '../../../core/services/risk.service';
import { PortfolioService, TradeResponseItem } from '../../../core/services/portfolio.service';
import { NotificationService } from '../../../core/services/notification.service';
import { NumMaskDirective } from '../../../shared/directives/num-mask.directive';
import { VndCurrencyPipe } from '../../../shared/pipes/vnd-currency.pipe';
import { SymbolLinkDirective } from '../../../shared/directives/symbol-link.directive';

/**
 * Danh sách Stop-Loss / Take-Profit và form thiết lập. Form chọn một LỆNH MUA đang giữ (mã · ngày · SL · giá) thay vì gõ tay Trade ID:
 * StopLossTarget cần TradeId + EntryPrice + Symbol (SetStopLossTargetCommand), cả ba lấy từ lệnh được chọn.
 */
@Component({
  selector: 'app-risk-sltp-panel',
  standalone: true,
  imports: [CommonModule, FormsModule, NumMaskDirective, VndCurrencyPipe, SymbolLinkDirective],
  template: `
    <div data-testid="risk-sltp-panel">
      <div class="flex justify-between items-center mb-4">
        <h3 class="text-lg font-semibold">Stop-Loss / Take-Profit</h3>
        <button (click)="toggleForm()"
          class="bg-blue-600 hover:bg-blue-700 text-white px-4 py-2 rounded-lg text-sm font-medium">
          {{ showSlForm ? 'Đóng' : '+ Thiết lập SL/TP' }}
        </button>
      </div>

      <!-- SL/TP Form -->
      <div *ngIf="showSlForm" class="bg-gray-50 rounded-lg p-4 mb-4">
        <div class="grid grid-cols-1 md:grid-cols-3 lg:grid-cols-4 gap-4">
          <div class="md:col-span-3 lg:col-span-4">
            <label class="block text-sm font-medium text-gray-700 mb-1" for="sltp-trade">Lệnh mua đang giữ</label>
            <select id="sltp-trade" data-testid="sltp-trade-picker" [ngModel]="selectedTradeId" (ngModelChange)="pickTrade($event)"
              class="w-full px-3 py-2 border border-gray-300 rounded-lg text-sm">
              <option value="">-- Chọn lệnh mua --</option>
              <option *ngFor="let t of openBuyTrades" [value]="t.id">{{ tradeLabel(t) }}</option>
            </select>
            <p *ngIf="!tradesLoading && openBuyTrades.length === 0" data-testid="sltp-no-trades" class="mt-1 text-xs text-gray-500">
              Chưa có lệnh mua nào của vị thế đang giữ để gắn SL/TP.
            </p>
            <p *ngIf="newSl.tradeId" data-testid="sltp-entry" class="mt-1 text-xs text-gray-500">
              {{ newSl.symbol }} · giá vào {{ newSl.entryPrice | vndCurrency }}
            </p>
          </div>
          <div>
            <label class="block text-sm font-medium text-gray-700 mb-1">Stop-Loss</label>
            <input type="text" inputmode="numeric" appNumMask [(ngModel)]="newSl.stopLossPrice"
              class="w-full px-3 py-2 border border-gray-300 rounded-lg text-sm">
            <p *ngIf="newSl.stopLossPrice > 0" class="mt-1 text-xs text-gray-500">{{ newSl.stopLossPrice | vndCurrency }}</p>
          </div>
          <div>
            <label class="block text-sm font-medium text-gray-700 mb-1">Target</label>
            <input type="text" inputmode="numeric" appNumMask [(ngModel)]="newSl.targetPrice"
              class="w-full px-3 py-2 border border-gray-300 rounded-lg text-sm">
            <p *ngIf="newSl.targetPrice > 0" class="mt-1 text-xs text-gray-500">{{ newSl.targetPrice | vndCurrency }}</p>
          </div>
          <div>
            <label class="block text-sm font-medium text-gray-700 mb-1">Trailing Stop %</label>
            <input type="text" inputmode="numeric" appNumMask [decimals]="1" [(ngModel)]="newSl.trailingStopPercent" placeholder="Tuỳ chọn"
              class="w-full px-3 py-2 border border-gray-300 rounded-lg text-sm">
          </div>
        </div>
        <div class="mt-4 flex justify-end">
          <button (click)="saveStopLoss()" [disabled]="saving || !newSl.tradeId"
            class="bg-green-600 hover:bg-green-700 text-white px-6 py-2 rounded-lg text-sm font-medium disabled:opacity-50">
            {{ saving ? 'Đang lưu...' : 'Lưu' }}
          </button>
        </div>
      </div>

      <!-- SL/TP Table (desktop) -->
      <div class="hidden md:block overflow-x-auto">
        <table class="min-w-full divide-y divide-gray-200">
          <thead class="bg-gray-50">
            <tr>
              <th class="px-4 py-3 text-left text-xs font-medium text-gray-500 uppercase">Mã CK</th>
              <th class="px-4 py-3 text-right text-xs font-medium text-gray-500 uppercase">Giá vào</th>
              <th class="px-4 py-3 text-right text-xs font-medium text-gray-500 uppercase">Stop-Loss</th>
              <th class="px-4 py-3 text-right text-xs font-medium text-gray-500 uppercase">Target</th>
              <th class="px-4 py-3 text-right text-xs font-medium text-gray-500 uppercase">R:R</th>
              <th class="px-4 py-3 text-right text-xs font-medium text-gray-500 uppercase">Rủi ro/CP</th>
              <th class="px-4 py-3 text-center text-xs font-medium text-gray-500 uppercase">Trạng thái</th>
            </tr>
          </thead>
          <tbody class="bg-white divide-y divide-gray-200">
            <tr *ngFor="let sl of slTargets?.items || []">
              <td class="px-4 py-3 font-medium text-blue-600" [appSymbolLink]="sl.symbol">{{ sl.symbol }}</td>
              <td class="px-4 py-3 text-right">{{ sl.entryPrice | vndCurrency }}</td>
              <td class="px-4 py-3 text-right text-red-500">{{ sl.stopLossPrice | vndCurrency }}</td>
              <td class="px-4 py-3 text-right text-green-500">{{ sl.targetPrice | vndCurrency }}</td>
              <td class="px-4 py-3 text-right">{{ sl.riskRewardRatio | number:'1.1-1' }}</td>
              <td class="px-4 py-3 text-right">{{ sl.riskPerShare | vndCurrency }}</td>
              <td class="px-4 py-3 text-center">
                <span *ngIf="sl.isStopLossTriggered" class="px-2 py-1 bg-red-100 text-red-700 rounded text-xs font-medium">SL Triggered</span>
                <span *ngIf="sl.isTargetTriggered" class="px-2 py-1 bg-green-100 text-green-700 rounded text-xs font-medium">TP Reached</span>
                <span *ngIf="!sl.isStopLossTriggered && !sl.isTargetTriggered" class="px-2 py-1 bg-blue-100 text-blue-700 rounded text-xs font-medium">Active</span>
              </td>
            </tr>
            <tr *ngIf="!slTargets?.items?.length">
              <td colspan="7" class="px-4 py-8 text-center text-gray-500">Chưa thiết lập SL/TP nào</td>
            </tr>
          </tbody>
        </table>
      </div>
      <!-- Mobile cards -->
      <div class="md:hidden space-y-3">
        <div *ngFor="let sl of slTargets?.items || []"
          class="bg-gray-50 rounded-lg p-3 space-y-2">
          <div class="flex items-center justify-between">
            <span class="font-bold text-blue-600" [appSymbolLink]="sl.symbol">{{ sl.symbol }}</span>
            <span *ngIf="sl.isStopLossTriggered" class="px-2 py-0.5 bg-red-100 text-red-700 rounded text-xs font-medium">SL Triggered</span>
            <span *ngIf="sl.isTargetTriggered" class="px-2 py-0.5 bg-green-100 text-green-700 rounded text-xs font-medium">TP Reached</span>
            <span *ngIf="!sl.isStopLossTriggered && !sl.isTargetTriggered" class="px-2 py-0.5 bg-blue-100 text-blue-700 rounded text-xs font-medium">Active</span>
          </div>
          <div class="grid grid-cols-2 gap-x-4 gap-y-1 text-sm">
            <div><span class="text-gray-500">Giá vào:</span> <span class="font-medium">{{ sl.entryPrice | vndCurrency }}</span></div>
            <div><span class="text-gray-500">R:R:</span> <span class="font-medium">{{ sl.riskRewardRatio | number:'1.1-1' }}</span></div>
            <div><span class="text-red-500">SL:</span> <span class="font-medium text-red-500">{{ sl.stopLossPrice | vndCurrency }}</span></div>
            <div><span class="text-green-500">TP:</span> <span class="font-medium text-green-500">{{ sl.targetPrice | vndCurrency }}</span></div>
          </div>
        </div>
        <div *ngIf="!slTargets?.items?.length" class="py-8 text-center text-gray-500">Chưa thiết lập SL/TP nào</div>
      </div>
    </div>
  `
})
export class RiskSltpPanelComponent implements OnChanges {
  @Input() portfolioId = '';
  @Input() slTargets: StopLossTargetsResponse | null = null;
  /** Vị thế đang giữ: chỉ lệnh mua của các mã này được đưa vào danh sách chọn. */
  @Input() riskSummary: PortfolioRiskSummary | null = null;
  /** Đã lưu SL/TP: trang cha tải lại dữ liệu. */
  @Output() changed = new EventEmitter<void>();

  showSlForm = false;
  saving = false;
  tradesLoading = false;
  buyTrades: TradeResponseItem[] = [];
  selectedTradeId = '';
  newSl: SetStopLossTargetRequest = this.emptySl();

  constructor(
    private riskService: RiskService,
    private portfolioService: PortfolioService,
    private notification: NotificationService
  ) {}

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['portfolioId']) {
      this.buyTrades = [];
      this.resetForm();
      if (this.showSlForm) this.loadTrades();
    }
  }

  /** Lệnh mua của các mã còn nắm giữ (số lượng vị thế > 0). */
  get openBuyTrades(): TradeResponseItem[] {
    const held = new Set((this.riskSummary?.positions ?? []).filter(p => p.quantity > 0).map(p => p.symbol));
    return this.buyTrades.filter(t => held.has(t.symbol));
  }

  tradeLabel(t: TradeResponseItem): string {
    const d = new Date(t.tradeDate);
    const date = `${String(d.getUTCDate()).padStart(2, '0')}/${String(d.getUTCMonth() + 1).padStart(2, '0')}/${d.getUTCFullYear()}`;
    return `${t.symbol} · ${date} · ${t.quantity.toLocaleString('vi-VN')} CP · ${t.price.toLocaleString('vi-VN')} đ`;
  }

  toggleForm(): void {
    this.showSlForm = !this.showSlForm;
    if (this.showSlForm && this.buyTrades.length === 0) this.loadTrades();
  }

  pickTrade(id: string): void {
    this.selectedTradeId = id;
    const trade = this.buyTrades.find(t => t.id === id);
    this.newSl.tradeId = trade?.id ?? '';
    this.newSl.symbol = trade?.symbol ?? '';
    this.newSl.entryPrice = trade?.price ?? 0;
  }

  saveStopLoss(): void {
    if (!this.newSl.tradeId) return;
    this.saving = true;
    this.newSl.portfolioId = this.portfolioId;
    this.riskService.setStopLossTarget(this.newSl).subscribe({
      next: () => {
        this.notification.success('Thành công', 'Đã thiết lập SL/TP');
        this.saving = false;
        this.showSlForm = false;
        this.resetForm();
        this.changed.emit();
      },
      error: () => {
        this.notification.error('Lỗi', 'Không thể thiết lập SL/TP');
        this.saving = false;
      }
    });
  }

  private loadTrades(): void {
    if (!this.portfolioId) return;
    this.tradesLoading = true;
    this.portfolioService.getTrades(this.portfolioId, { tradeType: 'BUY', pageSize: 200 }).subscribe({
      next: res => { this.buyTrades = res.items.filter(t => t.tradeType === 'BUY'); this.tradesLoading = false; },
      error: () => { this.buyTrades = []; this.tradesLoading = false; }
    });
  }

  private resetForm(): void {
    this.selectedTradeId = '';
    this.newSl = this.emptySl();
  }

  private emptySl(): SetStopLossTargetRequest {
    return { tradeId: '', portfolioId: '', symbol: '', entryPrice: 0, stopLossPrice: 0, targetPrice: 0 };
  }
}
