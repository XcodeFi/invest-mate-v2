import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink } from '@angular/router';
import { catchError } from 'rxjs/operators';
import { of } from 'rxjs';
import { MarketContext, MarketDataService } from '../../../core/services/market-data.service';
import { INDEX_SYMBOL } from '../../../shared/market/index-symbol';
import { sparklinePoints } from '../../../shared/charts/sparkline';
import { signedPercent, vnNumber } from '../../screener/screener-sector';

/** Số phiên giá đóng cửa vẽ ở đường mini, và số tháng xin để chắc đủ chừng đó phiên. */
const MINI_SESSIONS = 60;
const MINI_MONTHS = 4;
const MINI_W = 240;
const MINI_H = 56;

/**
 * Ô VN-Index ở đầu trang Dữ liệu Thị trường: trạng thái thị trường (cùng bối cảnh với biểu ngữ của trang Sàng lọc) kèm quy tắc cố định,
 * đường mini giá đóng cửa 60 phiên và vài con số chính. Chỉ là bối cảnh, không phải khuyến nghị. Thiếu dữ liệu thì đóng (nêu lý do), số nào vắng in "—", không in 0.
 */
@Component({
  selector: 'app-vn-index-panel',
  standalone: true,
  imports: [CommonModule, RouterLink],
  template: `
    <section class="bg-white rounded-lg shadow p-4 mb-6" data-testid="vnindex-panel" aria-labelledby="vnindex-title">
      <div class="flex flex-wrap items-center justify-between gap-2 mb-2">
        <h2 id="vnindex-title" class="text-lg font-semibold text-gray-700">VN-Index</h2>
        <a [routerLink]="['/symbol-timeline', symbol]" data-testid="vnindex-detail-link"
          class="inline-flex items-center min-h-[44px] text-sm text-blue-600 underline">Xem chi tiết VN-Index</a>
      </div>

      <p *ngIf="loading" class="text-sm text-gray-500" data-testid="vnindex-loading">Đang tải VN-Index...</p>
      <p *ngIf="failed" role="alert" class="text-sm text-red-600" data-testid="vnindex-error">Không tải được VN-Index, thử lại sau.</p>

      <ng-container *ngIf="ctx as c">
        <p *ngIf="!c.available" class="text-sm text-gray-700 bg-gray-50 border border-gray-200 rounded-lg px-3 py-2" data-testid="vnindex-unavailable">{{ c.unavailableReason || 'Chưa có dữ liệu VN-Index' }}</p>

        <ng-container *ngIf="c.available">
          <div class="flex flex-wrap items-center gap-x-3 gap-y-1 mb-1">
            <span class="font-semibold text-sm rounded-lg border px-2 py-0.5" [ngClass]="stateClass(c)" data-testid="vnindex-state">{{ c.stateLabel }}</span>
            <span class="text-sm text-gray-600" data-testid="vnindex-banner">{{ c.banner }}</span>
          </div>
          <p class="text-xs text-gray-600 mb-3" data-testid="vnindex-rule">{{ c.rule }}</p>

          <div class="flex flex-col sm:flex-row gap-4">
            <svg *ngIf="miniPoints" data-testid="vnindex-mini-chart" role="img" [attr.viewBox]="'0 0 ' + w + ' ' + h" preserveAspectRatio="none"
              aria-label="Giá đóng cửa VN-Index 60 phiên gần nhất" class="w-full sm:w-60 h-14 flex-shrink-0 text-indigo-600 bg-gray-50 rounded">
              <polyline [attr.points]="miniPoints" fill="none" stroke="currentColor" stroke-width="2" vector-effect="non-scaling-stroke" stroke-linejoin="round" stroke-linecap="round" />
            </svg>
            <dl class="grid grid-cols-2 min-[480px]:grid-cols-3 gap-x-4 gap-y-2 text-sm flex-1 min-w-0">
              <div><dt class="text-xs text-gray-500">Đóng cửa (điểm)</dt><dd class="font-semibold text-gray-800" data-testid="vnindex-close">{{ num(c.close, 2) }}</dd></div>
              <div><dt class="text-xs text-gray-500">MA20</dt><dd class="font-semibold text-gray-800" data-testid="vnindex-sma20">{{ num(c.sma20, 1) }}</dd></div>
              <div><dt class="text-xs text-gray-500">MA50</dt><dd class="font-semibold text-gray-800" data-testid="vnindex-sma50">{{ num(c.sma50, 1) }}</dd></div>
              <div><dt class="text-xs text-gray-500">20 phiên</dt><dd class="font-semibold text-gray-800" data-testid="vnindex-return20">{{ pct(c.return20Pct) }}</dd></div>
              <div class="col-span-2 min-[480px]:col-span-1"><dt class="text-xs text-gray-500">Cách đỉnh 50 phiên</dt><dd class="font-semibold text-gray-800" data-testid="vnindex-drawdown">{{ pct(c.drawdownFrom50HighPct) }}</dd></div>
            </dl>
          </div>
        </ng-container>
      </ng-container>

      <p class="mt-3 text-xs text-gray-500" data-testid="vnindex-disclaimer">Đây là bối cảnh, không phải khuyến nghị.</p>
    </section>
  `
})
export class VnIndexPanelComponent implements OnInit {
  readonly symbol = INDEX_SYMBOL;
  readonly w = MINI_W;
  readonly h = MINI_H;
  ctx: MarketContext | null = null;
  miniPoints = '';
  loading = true;
  failed = false;

  constructor(private readonly market: MarketDataService) {}

  ngOnInit(): void {
    this.market.getVnIndexOverview().subscribe({
      next: o => {
        this.ctx = o.context;
        this.loading = false;
        if (o.context.available) this.loadMini();
      },
      error: () => { this.loading = false; this.failed = true; }
    });
  }

  private loadMini(): void {
    this.market.getTechnicalSeries(INDEX_SYMBOL, MINI_MONTHS).pipe(catchError(() => of(null))).subscribe(s => {
      this.miniPoints = s ? sparklinePoints(s.close.slice(-MINI_SESSIONS), MINI_W, MINI_H) : '';
    });
  }

  stateClass(c: MarketContext): string {
    if (c.state === 'nghich') return 'bg-red-50 border-red-200 text-red-800';
    if (c.state === 'thuan') return 'bg-green-50 border-green-200 text-green-800';
    return 'bg-gray-50 border-gray-200 text-gray-700';
  }

  num(v: number | null | undefined, digits: number): string { return v == null ? '—' : vnNumber(v, digits); }
  pct(v: number | null | undefined): string { return v == null ? '—' : signedPercent(v); }
}
