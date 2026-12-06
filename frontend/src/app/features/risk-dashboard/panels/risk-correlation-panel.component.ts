import { Component, Input } from '@angular/core';
import { CommonModule } from '@angular/common';
import { CorrelationMatrix } from '../../../core/services/risk.service';

/** Mức tương quan theo đúng ngưỡng của máy chủ (RiskCalculationService.GetPortfolioOptimization): cao > 0,7, trung bình > 0,5. Một ngưỡng duy nhất cho cả trang. */
export function correlationLevel(corr: number): 'high' | 'medium' | 'low' {
  const abs = Math.abs(corr);
  if (abs > 0.7) return 'high';
  if (abs > 0.5) return 'medium';
  return 'low';
}

/** Khối tương quan DUY NHẤT của trang Quản lý rủi ro: mọi cặp mã, mức độ tính theo ngưỡng của máy chủ. */
@Component({
  selector: 'app-risk-correlation-panel',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div data-testid="risk-correlation-panel">
      <h3 class="text-lg font-semibold mb-4">Ma trận tương quan</h3>
      <div *ngIf="correlationMatrix && correlationMatrix.pairs.length > 0">
        <div class="overflow-x-auto">
          <table class="min-w-full divide-y divide-gray-200">
            <thead class="bg-gray-50">
              <tr>
                <th class="px-4 py-3 text-left text-xs font-medium text-gray-500 uppercase">Cặp mã</th>
                <th class="px-4 py-3 text-right text-xs font-medium text-gray-500 uppercase">Tương quan</th>
                <th class="px-4 py-3 text-left text-xs font-medium text-gray-500 uppercase">Mức độ</th>
              </tr>
            </thead>
            <tbody class="bg-white divide-y divide-gray-200">
              <tr *ngFor="let pair of correlationMatrix.pairs">
                <td class="px-4 py-3 font-medium">{{ pair.symbol1 }} / {{ pair.symbol2 }}</td>
                <td class="px-4 py-3 text-right">
                  <span [class.text-red-600]="correlationLevel(pair.correlation) === 'high'"
                        [class.text-yellow-600]="correlationLevel(pair.correlation) === 'medium'"
                        [class.text-green-600]="correlationLevel(pair.correlation) === 'low'"
                        class="font-mono font-medium">
                    {{ pair.correlation | number:'1.3-3' }}
                  </span>
                </td>
                <td class="px-4 py-3">
                  <span class="px-2 py-1 rounded text-xs font-medium"
                    [class.bg-red-100]="correlationLevel(pair.correlation) === 'high'"
                    [class.text-red-700]="correlationLevel(pair.correlation) === 'high'"
                    [class.bg-yellow-100]="correlationLevel(pair.correlation) === 'medium'"
                    [class.text-yellow-700]="correlationLevel(pair.correlation) === 'medium'"
                    [class.bg-green-100]="correlationLevel(pair.correlation) === 'low'"
                    [class.text-green-700]="correlationLevel(pair.correlation) === 'low'">
                    {{ correlationLabel(pair.correlation) }}
                  </span>
                </td>
              </tr>
            </tbody>
          </table>
        </div>
      </div>
      <div *ngIf="!correlationMatrix || correlationMatrix.pairs.length === 0" class="text-center py-8 text-gray-500">
        Cần ít nhất 2 mã cổ phiếu có dữ liệu giá để tính tương quan.
      </div>
      <p *ngIf="correlationMatrix && correlationMatrix.pairs.length > 0" class="mt-3 text-xs text-gray-500">
        Mức độ: Cao khi |r| &gt; 0,7, Trung bình khi |r| &gt; 0,5 (cùng ngưỡng cảnh báo của hệ thống). Cặp tương quan cao làm tăng rủi ro tập trung.
      </p>
    </div>
  `
})
export class RiskCorrelationPanelComponent {
  @Input() correlationMatrix: CorrelationMatrix | null = null;

  correlationLevel = correlationLevel;

  correlationLabel(corr: number): string {
    const level = correlationLevel(corr);
    return level === 'high' ? 'Cao' : level === 'medium' ? 'Trung bình' : 'Thấp';
  }
}
