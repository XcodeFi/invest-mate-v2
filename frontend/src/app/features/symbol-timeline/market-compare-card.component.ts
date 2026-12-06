import { Component, Input } from '@angular/core';
import { CommonModule } from '@angular/common';
import { SymbolVsMarket, VsMarketReturn } from '../../core/services/vs-market.service';
import { formatPercent } from '../../shared/components/indicator-chart/compare-line';

const NO_DATA = 'chưa đủ dữ liệu';
const FALLBACK_DISCLAIMER = 'Đây là bối cảnh, không phải khuyến nghị.';

/**
 * Thẻ "So với thị trường" của một mã: sự kiện đo được so với VN-Index, mỗi số kèm n hoặc "chưa đủ dữ liệu", một câu bối cảnh theo
 * luật cố định và lời miễn trừ. KHÔNG điểm số, KHÔNG xếp hạng, KHÔNG lời mua/bán/chờ. Số thiếu thì ẩn kèm lý do, không bao giờ in 0.
 */
@Component({
  selector: 'app-market-compare-card',
  standalone: true,
  imports: [CommonModule],
  template: `
    <section class="mt-4 rounded-lg border border-gray-200 bg-gray-50 p-3 text-sm text-gray-700" data-testid="market-compare-card" aria-label="So với thị trường">
      <h3 class="text-sm font-semibold text-gray-900">So với thị trường</h3>

      <p *ngIf="state === 'loading'" class="mt-2 text-xs text-gray-500" data-testid="mc-loading">Đang tải so sánh với VN-Index...</p>
      <p *ngIf="state === 'error'" class="mt-2 text-xs text-gray-500" role="status" data-testid="mc-error">Chưa tải được so sánh với thị trường, thử lại sau.</p>

      <ng-container *ngIf="state === 'ready' && data as d">
        <p *ngIf="!d.available" class="mt-2 text-xs text-gray-700" data-testid="mc-unavailable">{{ d.unavailableReason || 'Chưa so sánh được mã này với thị trường.' }}</p>

        <dl *ngIf="d.available" class="mt-2 space-y-2">
          <div data-testid="mc-market" *ngIf="d.market.available">
            <dt class="text-xs text-gray-500">Thị trường hiện tại</dt>
            <dd class="break-words"><strong>{{ d.market.stateLabel }}</strong><span *ngIf="d.market.banner"> · {{ d.market.banner }}</span></dd>
          </div>

          <div data-testid="mc-ret20">
            <dt class="text-xs text-gray-500">Lợi suất 20 phiên</dt>
            <dd class="break-words">{{ returnText(d.return20) }}</dd>
          </div>
          <div data-testid="mc-ret60">
            <dt class="text-xs text-gray-500">Lợi suất 60 phiên</dt>
            <dd class="break-words">{{ returnText(d.return60) }}</dd>
          </div>

          <div data-testid="mc-rs">
            <dt class="text-xs text-gray-500">Sức mạnh tương đối 20 phiên</dt>
            <dd class="break-words">
              <ng-container *ngIf="d.relativeStrength20.trendLabel && d.relativeStrength20.changePct !== null; else rsNone">
                <strong>{{ d.relativeStrength20.trendLabel }}</strong> (tỷ lệ giá mã / VN-Index đổi {{ pct(d.relativeStrength20.changePct) }})
              </ng-container>
              <ng-template #rsNone>{{ d.relativeStrength20.note || noData }}</ng-template>
            </dd>
          </div>

          <div data-testid="mc-beta">
            <dt class="text-xs text-gray-500">Beta</dt>
            <dd class="break-words">
              <ng-container *ngIf="d.beta.value !== null; else betaNone">{{ num(d.beta.value) }}</ng-container>
              <ng-template #betaNone>{{ d.beta.note || noData }}</ng-template>
              <span class="text-xs text-gray-500"> ({{ betaSource(d.beta.source) }})</span>
            </dd>
          </div>
          <div data-testid="mc-corr">
            <dt class="text-xs text-gray-500">Tương quan lợi suất ngày</dt>
            <dd class="break-words">
              <ng-container *ngIf="d.correlation.shown && d.correlation.value !== null; else corrNone">{{ num(d.correlation.value) }}</ng-container>
              <ng-template #corrNone>{{ d.correlation.note || noData }}</ng-template>
              <span class="text-xs text-gray-500"> (n = {{ d.correlation.sessions }} phiên)</span>
            </dd>
          </div>

          <div data-testid="mc-down">
            <dt class="text-xs text-gray-500">Ngày VN-Index giảm hơn 1%</dt>
            <dd class="break-words">
              {{ d.downDays.sessions }} phiên<ng-container *ngIf="d.downDays.shown && d.downDays.avgStockReturnPct !== null && d.downDays.avgIndexReturnPct !== null; else downNone">:
                mã trung bình {{ pct(d.downDays.avgStockReturnPct) }}, VN-Index trung bình {{ pct(d.downDays.avgIndexReturnPct) }}</ng-container>
              <ng-template #downNone> ({{ d.downDays.note || 'chưa đủ phiên để tính trung bình' }})</ng-template>
            </dd>
          </div>
        </dl>

        <p *ngIf="d.situation" class="mt-3 rounded-md bg-white border border-gray-200 px-3 py-2 text-gray-900 break-words" data-testid="mc-situation">{{ d.situation }}</p>
        <p *ngIf="showDisclaimer(d)" class="mt-2 text-xs text-gray-500" data-testid="mc-disclaimer">{{ d.disclaimer || fallbackDisclaimer }}</p>

        <details *ngIf="d.rules?.length" class="mt-2 text-xs text-gray-600" data-testid="mc-rules">
          <summary class="cursor-pointer min-h-[44px] flex items-center">Cách tính</summary>
          <ul class="list-disc pl-5 space-y-1">
            <li *ngFor="let r of d.rules" class="break-words">{{ r }}</li>
          </ul>
        </details>
      </ng-container>
    </section>
  `
})
export class MarketCompareCardComponent {
  @Input() data: SymbolVsMarket | null = null;
  @Input() state: 'loading' | 'ready' | 'error' = 'loading';

  readonly noData = NO_DATA;
  readonly fallbackDisclaimer = FALLBACK_DISCLAIMER;

  pct(v: number | null): string {
    return v === null ? NO_DATA : formatPercent(v);
  }

  num(v: number | null): string {
    return v === null ? NO_DATA : v.toLocaleString('vi-VN', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
  }

  /** Nguồn của beta kèm lời nhắc beta không phải tương quan; không lặp lại khi chính câu nguồn đã nói. */
  betaSource(source: string): string {
    const base = (source ?? '').trim().replace(/\.$/, '');
    const note = 'beta không phải tương quan';
    return /không phải tương quan/i.test(base) ? `nguồn: ${base}` : `nguồn: ${base}; ${note}`;
  }

  /** "Mã −1,50% · VN-Index −4,00% · mã hơn +2,50 điểm %"; thiếu số thì chỉ còn lý do (không in 0). */
  returnText(r: VsMarketReturn): string {
    if (r.stockPct === null || r.indexPct === null || r.differencePoints === null) return r.note || NO_DATA;
    const diff = formatPercent(r.differencePoints).replace('%', '');
    return `Mã ${formatPercent(r.stockPct)} · VN-Index ${formatPercent(r.indexPct)} · chênh ${diff} điểm %`;
  }

  /** Miễn trừ riêng chỉ hiện khi câu tình huống chưa tự mang nó (không lặp hai lần). Không có câu tình huống thì miễn trừ luôn hiện. */
  showDisclaimer(d: SymbolVsMarket): boolean {
    const text = d.disclaimer || FALLBACK_DISCLAIMER;
    return !d.situation || !d.situation.includes(text);
  }
}
