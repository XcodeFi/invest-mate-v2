import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { EvStatusBucketDto, ExpectancyStatsDto, StrategyExpectancyDto, TradePlanService } from '../../../core/services/trade-plan.service';

/** Dưới ngưỡng này, % thắng dao động quá mạnh để tin (khoảng Wilson rất rộng). */
const MIN_RELIABLE_SAMPLE = 10;

/**
 * Khối "Kỳ vọng theo R": thống kê các chiến dịch ĐÃ ĐÓNG (kế hoạch Mua đã review), mỗi chiến lược một dòng, kèm số mẫu n
 * và khoảng tin cậy 95% của % thắng. Dữ liệu thiếu hiện n/a (không phải 0); mẫu nhỏ ghi rõ "chưa đủ mẫu để tin".
 * Không thay các chỉ số tiền cũ — đó là con số theo lệnh, gồm cả lãi/lỗ chưa chốt.
 */
interface EvRow { key: string; label: string; hint: string; bucket: EvStatusBucketDto }

@Component({
  selector: 'app-expectancy-r-block',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="border rounded-lg p-4 bg-white" data-testid="expectancy-r-block">
      <h3 class="text-base font-semibold text-gray-900">Kỳ vọng theo R (chiến dịch đã đóng)</h3>
      <p class="text-xs text-gray-500 mb-3">
        Chỉ tính kế hoạch lệnh Mua đã review. 1R = rủi ro ban đầu (|giá vào − cắt lỗ| × số lượng lúc chốt kế hoạch);
        thắng khi R &gt; +0,1, thua khi R &lt; −0,1, còn lại là hoà. Kỳ vọng R là trung bình R của mọi chiến dịch, kể cả hoà.
      </p>

      <div *ngIf="loading" class="text-sm text-gray-500 py-4 text-center">Đang tải...</div>
      <div *ngIf="error" role="alert" class="text-sm text-red-600 bg-red-50 rounded-lg px-3 py-2" data-testid="expectancy-error">{{ error }}</div>

      <ng-container *ngIf="!loading && !error && data">
        <div *ngIf="data.total.n === 0" class="text-sm text-gray-500 py-2" data-testid="expectancy-empty">
          Chưa có chiến dịch đã đóng nào tính được R. Kế hoạch cần được chốt (Sẵn sàng) trước khi vào lệnh và review sau khi đóng.
        </div>

        <div *ngIf="data.total.n > 0" class="overflow-x-auto">
          <table class="min-w-full text-sm">
            <thead>
              <tr class="text-left text-xs text-gray-500 border-b">
                <th class="py-1 pr-3">Chiến lược</th>
                <th class="py-1 pr-3 text-right">Mẫu</th>
                <th class="py-1 pr-3 text-right">% thắng (95%)</th>
                <th class="py-1 pr-3 text-right">Thắng / thua / hoà</th>
                <th class="py-1 pr-3 text-right">R thắng TB</th>
                <th class="py-1 pr-3 text-right">R thua TB</th>
                <th class="py-1 pr-3 text-right">Kỳ vọng R</th>
                <th class="py-1 text-right">PF (R)</th>
              </tr>
            </thead>
            <tbody>
              <tr *ngFor="let s of rowsOf(data)" data-testid="expectancy-row" class="border-b last:border-0" [class.font-semibold]="s.strategyName === 'Tất cả'">
                <td class="py-1.5 pr-3">{{ s.strategyName }}</td>
                <td class="py-1.5 pr-3 text-right">
                  n = {{ s.n }}
                  <div *ngIf="s.n < minSample" class="text-xs text-amber-600">chưa đủ mẫu để tin</div>
                </td>
                <td class="py-1.5 pr-3 text-right">
                  {{ formatPct(s.winRate) }}
                  <div *ngIf="s.winRateLow95 != null && s.winRateHigh95 != null" class="text-xs text-gray-500">
                    {{ formatPct(s.winRateLow95) }} – {{ formatPct(s.winRateHigh95) }}
                  </div>
                </td>
                <td class="py-1.5 pr-3 text-right">{{ s.wins }} thắng · {{ s.losses }} thua · {{ s.draws }} hoà</td>
                <td class="py-1.5 pr-3 text-right">{{ formatR(s.avgWinR) }}</td>
                <td class="py-1.5 pr-3 text-right">{{ formatR(s.avgLossR) }}</td>
                <td class="py-1.5 pr-3 text-right font-medium"
                  [class.text-green-600]="(s.expectancyR ?? 0) > 0" [class.text-red-600]="(s.expectancyR ?? 0) < 0">
                  {{ formatR(s.expectancyR) }}
                </td>
                <td class="py-1.5 text-right">{{ s.profitFactorR == null ? 'n/a' : (s.profitFactorR | number:'1.2-2') }}</td>
              </tr>
            </tbody>
          </table>
        </div>

        <!-- Theo cổng kỳ vọng: cùng các chiến dịch, tách theo việc đã qua cổng lúc chốt thế nào -->
        <section *ngIf="data.evStatus && data.total.n > 0" class="mt-5" data-testid="ev-status-section">
          <h4 class="text-sm font-semibold text-gray-900">Theo cổng kỳ vọng lúc chốt</h4>
          <p class="text-xs text-gray-600 mb-2">
            Cùng các chiến dịch ở trên, tách theo việc kế hoạch đã qua cổng kỳ vọng thế nào. Đây là số mô tả quá khứ để bạn tự xem lại kỷ luật chọn kèo,
            không phải kết luận về chất lượng quyết định; nhóm có ít chiến dịch thì chưa đủ để suy ra xu hướng.
          </p>
          <div class="overflow-x-auto">
            <table class="w-full table-fixed text-sm" data-testid="ev-status-table">
              <colgroup><col style="width:27%"><col style="width:12%"><col style="width:11%"><col style="width:20%"><col style="width:15%"><col style="width:15%"></colgroup>
              <thead>
                <tr class="text-left text-xs text-gray-600 border-b">
                  <th class="py-1 pr-1 sm:pr-3 break-words">Trạng thái cổng</th>
                  <th class="py-1 pr-1 sm:pr-3 break-words text-right">Mẫu</th>
                  <th class="py-1 pr-1 sm:pr-3 break-words text-right">% thắng</th>
                  <th class="py-1 pr-1 sm:pr-3 break-words text-right">Thắng / thua / hoà</th>
                  <th class="py-1 pr-1 sm:pr-3 break-words text-right">R trung bình</th>
                  <th class="py-1 text-right">Tổng R</th>
                </tr>
              </thead>
              <tbody>
                <tr *ngFor="let b of evRows; trackBy: trackByKey" data-testid="ev-status-row" [attr.data-status]="b.key" class="border-b last:border-0">
                  <td class="py-1.5 pr-1 sm:pr-3 break-words">
                    {{ b.label }}
                    <div class="text-xs text-gray-600">{{ b.hint }}</div>
                  </td>
                  <td class="py-1.5 pr-1 sm:pr-3 break-words text-right">
                    n = {{ b.bucket.n }}
                    <div *ngIf="b.bucket.n > 0 && b.bucket.n < minSample" class="text-xs text-amber-700">chưa đủ mẫu để tin</div>
                  </td>
                  <td class="py-1.5 pr-1 sm:pr-3 break-words text-right">{{ formatPct(b.bucket.winRate) }}</td>
                  <td class="py-1.5 pr-1 sm:pr-3 break-words text-right">{{ b.bucket.wins }} thắng · {{ b.bucket.losses }} thua · {{ b.bucket.draws }} hoà</td>
                  <td class="py-1.5 pr-1 sm:pr-3 break-words text-right">{{ formatR(b.bucket.avgR) }}</td>
                  <td class="py-1.5 text-right font-medium break-words">{{ formatR(b.bucket.totalR) }}</td>
                </tr>
              </tbody>
            </table>
          </div>

          <details *ngIf="data.evStatus.overrideReasons.length > 0" class="mt-3" data-testid="override-reasons">
            <summary class="cursor-pointer text-sm text-gray-800">Lý do đã ghi khi vượt cổng ({{ data.evStatus.overrideReasons.length }})</summary>
            <ul class="mt-2 text-sm text-gray-800 divide-y divide-gray-100">
              <li *ngFor="let r of data.evStatus.overrideReasons" data-testid="override-reason" class="py-1.5 flex flex-wrap gap-x-3">
                <span class="font-semibold">{{ r.symbol }}</span>
                <span class="flex-1 min-w-[12rem]">{{ r.reason }}</span>
                <span class="tabular-nums text-gray-700">{{ formatR(r.realizedR) }}</span>
              </li>
            </ul>
          </details>
          <!-- TODO(FIFO #23 P1b, sau khi #237 merge): loại các kế hoạch Experiment đã khoá khỏi bốn nhóm này và hiện riêng một dòng "Thử nghiệm". -->
        </section>
      </ng-container>
    </div>
  `
})
export class ExpectancyRBlockComponent implements OnInit {
  readonly minSample = MIN_RELIABLE_SAMPLE;
  data: StrategyExpectancyDto | null = null;
  loading = true;
  /** Dựng một lần khi dữ liệu về (không dựng trong template: đối tượng mới mỗi vòng sẽ làm ngFor huỷ và tạo lại cả hàng). */
  evRows: EvRow[] = [];
  error: string | null = null;

  constructor(private planService: TradePlanService) {}

  ngOnInit(): void {
    this.planService.getExpectancy().subscribe({
      next: result => { this.data = result; this.evRows = this.evBuckets(result); this.loading = false; },
      error: () => { this.error = 'Không tải được thống kê kỳ vọng'; this.loading = false; }
    });
  }

  /** Các chiến lược, rồi dòng tổng cuối cùng (chỉ khi có từ 2 nhóm trở lên, nếu không dòng tổng trùng nhóm duy nhất). */
  rowsOf(d: StrategyExpectancyDto): ExpectancyStatsDto[] {
    return d.strategies.length > 1 ? [...d.strategies, d.total] : d.strategies;
  }

  /** Bốn nhóm theo thứ tự cố định; nhóm "không có dữ liệu" chỉ hiện khi có kế hoạch cũ rơi vào đó. */
  evBuckets(d: StrategyExpectancyDto): EvRow[] {
    const ev = d.evStatus;
    if (!ev) return [];
    const rows = [
      { key: 'passed', label: 'Qua cổng', hint: 'EV > 0 lúc khoá', bucket: ev.passed },
      { key: 'overridden', label: 'Vượt cổng có lý do', hint: 'EV ≤ 0 hoặc chưa ước lượng lúc khoá, bạn đã ghi lý do', bucket: ev.overridden },
      { key: 'skipped', label: 'Bỏ qua cổng', hint: 'Vào lệnh khi EV ≤ 0 hoặc chưa ước lượng, không có lý do', bucket: ev.skipped },
    ];
    if (ev.noGateData.n > 0) rows.push({ key: 'noGateData', label: 'Không có dữ liệu cổng', hint: 'Kế hoạch cũ, trước khi có cổng kỳ vọng', bucket: ev.noGateData });
    return rows;
  }

  trackByKey(_: number, row: EvRow): string { return row.key; }

  formatR(r: number | null | undefined): string {
    if (r == null) return 'n/a';
    return `${r > 0 ? '+' : ''}${r.toFixed(2)}R`;
  }

  formatPct(p: number | null | undefined): string {
    return p == null ? 'n/a' : `${Math.round(p * 100)}%`;
  }
}
