import { Component, Input } from '@angular/core';
import { HistoricalKindStats, HistoricalStats, OutcomeStat } from '../../core/services/market-data.service';

const num = (v: number, digits = 1): string => v.toLocaleString('vi-VN', { minimumFractionDigits: digits, maximumFractionDigits: digits });

/**
 * Thẻ thu gọn "Khi giá vượt đỉnh 20 / 55 phiên": TẦN SUẤT LỊCH SỬ của mẫu giá trên rổ VN30 từ một lần chạy back-test tĩnh.
 * Chỉ HIỂN THỊ số server đã tính (tỉ lệ chỉ có khi đủ mẫu, khoảng 95% theo số cụm), không tự tính, không điểm số, không xác suất.
 * Loại chưa đủ mẫu chỉ hiện số lần bằng lời. Mọi chuỗi (kể cả từ server) hiển thị dạng văn bản. Chỉ dùng class màu đã có trong bảng ánh xạ chế độ tối.
 */
@Component({
  selector: 'app-pattern-stats-card',
  standalone: true,
  host: { class: 'block' },
  template: `
    @if (stats; as s) {
      <section class="mb-4 rounded-lg border border-gray-200 bg-white text-sm text-gray-700" data-testid="stats-card">
        <button type="button" class="w-full flex items-center justify-between gap-2 px-4 py-3 text-left font-semibold text-gray-800"
                data-testid="stats-toggle" [attr.aria-expanded]="open" (click)="open = !open">
          <span>Khi giá vượt đỉnh 20 / 55 phiên <span class="font-normal text-gray-600">· tần suất lịch sử</span></span>
          <span aria-hidden="true" class="text-gray-600">{{ open ? '▲' : '▼' }}</span>
        </button>

        @if (open) {
          <div class="px-4 pb-4 space-y-3" data-testid="stats-body">
            <p class="font-semibold text-gray-800" data-testid="stats-label">{{ s.label }}</p>
            @if (s.isStale && s.staleWarning) {
              <p role="alert" class="rounded-lg border border-amber-200 bg-amber-50 px-3 py-2 text-amber-800" data-testid="stats-stale">{{ s.staleWarning }}</p>
            }
            <p class="text-xs text-gray-600" data-testid="stats-meta">{{ s.universe }} · dữ liệu {{ date(s.windowStart) }}–{{ date(s.windowEnd) }} · chạy ngày {{ date(s.runDate) }}</p>

            @for (k of s.kinds; track k.key) {
              <div class="rounded-lg border border-gray-200 bg-gray-50 px-3 py-2" data-testid="stats-kind" [attr.data-key]="k.key">
                <h4 class="font-semibold text-gray-800">{{ k.titleVi }}</h4>
                @if (!k.ratesShown) {
                  <p data-testid="stats-counts">{{ k.countsText }}</p>
                } @else {
                  <p class="text-xs text-gray-600" data-testid="stats-n">{{ sample(k) }}</p>
                  <ul class="mt-1 space-y-0.5">
                    @for (o of k.outcomes; track o.key) {
                      <li data-testid="stats-outcome" [attr.data-key]="o.key">{{ line(o) }}</li>
                    }
                  </ul>
                  @if (k.noClearEdge && k.noClearEdgeText) {
                    <p class="mt-1 font-semibold text-amber-800" data-testid="stats-no-edge">{{ k.noClearEdgeText }}</p>
                  }
                  @if (k.failedBreakout; as f) {
                    <p class="mt-1" data-testid="stats-failed-breakout">{{ line(f) }}</p>
                  }
                  @if (k.adverseExcursion; as a) {
                    <p class="mt-1" data-testid="stats-excursion">{{ a.labelVi }}: 2 phiên đầu: p50 {{ n(a.twoSessions.p50) }}% · p90 {{ n(a.twoSessions.p90) }}%; cả lệnh: p50 {{ n(a.wholeTrade.p50) }}% · p90 {{ n(a.wholeTrade.p90) }}%</p>
                  }
                }
              </div>
            }

            <p class="text-xs text-gray-600" data-testid="stats-excursion-legend">p50: một nửa số lần giảm ít hơn mức này; p90: chín trên mười lần giảm ít hơn mức này (tính theo % giá vào, tại đáy trong thời gian giữ lệnh).</p>
            <ul class="list-disc pl-5 space-y-0.5 text-xs text-gray-600">
              @for (c of s.caveats; track $index) {
                <li data-testid="stats-caveat">{{ c }}</li>
              }
            </ul>
            <p class="text-xs text-gray-600" data-testid="stats-method">{{ s.method }}</p>
          </div>
        }
      </section>
    }
  `
})
export class PatternStatsCardComponent {
  @Input() stats: HistoricalStats | null | undefined = null;
  open = false;

  n = (v: number): string => num(v);

  date(iso: string): string {
    return new Date(iso).toLocaleDateString('vi-VN', { day: '2-digit', month: '2-digit', year: 'numeric' });
  }

  sample(k: HistoricalKindStats): string {
    const base = `${k.episodes} lần độc lập, dồn thành ${k.clusters} cụm ngày`;
    return k.skipped > 0 || k.censored > 0 ? `${base}; bỏ qua ${k.skipped}, chưa đủ phiên quan sát ${k.censored}` : base;
  }

  line(o: OutcomeStat): string {
    return `${num(o.pct ?? 0)}% (khoảng 95%: ${num(o.low95 ?? 0)}–${num(o.high95 ?? 0)}%) · ${o.labelVi} · ${o.count} lần`;
  }
}
