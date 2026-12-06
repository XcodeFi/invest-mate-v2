import { Component, Input } from '@angular/core';
import { CommonModule } from '@angular/common';
import { DrawdownResult } from '../../../core/services/risk.service';
import { VndCurrencyPipe } from '../../../shared/pipes/vnd-currency.pipe';

/** Phân tích drawdown chi tiết: đỉnh, đáy, drawdown hiện tại và chuỗi theo ngày. */
@Component({
  selector: 'app-risk-drawdown-panel',
  standalone: true,
  imports: [CommonModule, VndCurrencyPipe],
  template: `
    <div data-testid="risk-drawdown-panel">
      <h3 class="text-lg font-semibold mb-4">Phân tích Drawdown</h3>
      <div *ngIf="drawdownResult" class="space-y-4">
        <div class="grid grid-cols-1 md:grid-cols-3 gap-4">
          <div class="bg-red-50 rounded-lg p-4">
            <div class="text-sm text-red-600">Max Drawdown</div>
            <div class="text-2xl font-bold text-red-700">{{ drawdownResult.maxDrawdownPercent | number:'1.2-2' }}%</div>
            <div class="text-xs text-gray-500 mt-1" *ngIf="drawdownResult.peakDate">
              Đỉnh: {{ drawdownResult.peakDate | date:'dd/MM/yyyy' }} ({{ (drawdownResult.peakValue || 0) | vndCurrency }})
            </div>
            <div class="text-xs text-gray-500" *ngIf="drawdownResult.troughDate">
              Đáy: {{ drawdownResult.troughDate | date:'dd/MM/yyyy' }} ({{ (drawdownResult.troughValue || 0) | vndCurrency }})
            </div>
          </div>
          <div class="bg-yellow-50 rounded-lg p-4">
            <div class="text-sm text-yellow-600">Current Drawdown</div>
            <div class="text-2xl font-bold text-yellow-700">{{ drawdownResult.currentDrawdownPercent | number:'1.2-2' }}%</div>
          </div>
          <div class="bg-blue-50 rounded-lg p-4">
            <div class="text-sm text-blue-600">Số điểm dữ liệu</div>
            <div class="text-2xl font-bold text-blue-700">{{ drawdownResult.drawdownSeries.length }}</div>
          </div>
        </div>

        <!-- Drawdown Series Table -->
        <div *ngIf="drawdownResult.drawdownSeries.length" class="overflow-x-auto max-h-96 overflow-y-auto">
          <table class="min-w-full divide-y divide-gray-200">
            <thead class="bg-gray-50 sticky top-0">
              <tr>
                <th class="px-4 py-3 text-left text-xs font-medium text-gray-500 uppercase">Ngày</th>
                <th class="px-4 py-3 text-right text-xs font-medium text-gray-500 uppercase">Giá trị</th>
                <th class="px-4 py-3 text-right text-xs font-medium text-gray-500 uppercase">Drawdown</th>
              </tr>
            </thead>
            <tbody class="bg-white divide-y divide-gray-200">
              <tr *ngFor="let point of drawdownResult.drawdownSeries">
                <td class="px-4 py-2 text-sm">{{ point.date | date:'dd/MM/yyyy' }}</td>
                <td class="px-4 py-2 text-right text-sm">{{ point.value | vndCurrency }}</td>
                <td class="px-4 py-2 text-right text-sm">
                  <span [class.text-red-600]="point.drawdownPercent > 5"
                        [class.text-yellow-600]="point.drawdownPercent > 0 && point.drawdownPercent <= 5"
                        [class.text-green-600]="point.drawdownPercent === 0">
                    -{{ point.drawdownPercent | number:'1.2-2' }}%
                  </span>
                </td>
              </tr>
            </tbody>
          </table>
        </div>
      </div>
      <div *ngIf="!drawdownResult" class="text-center py-8 text-gray-500">
        Cần ít nhất 2 snapshot để tính drawdown. Hãy chụp snapshot trước.
      </div>
    </div>
  `
})
export class RiskDrawdownPanelComponent {
  @Input() drawdownResult: DrawdownResult | null = null;
}
