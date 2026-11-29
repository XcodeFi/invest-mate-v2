import { ChangeDetectorRef, Component, Input, OnChanges, SimpleChanges } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { IndustryMetric, MarketDataService, ValuationPicture } from '../../../core/services/market-data.service';
import { INDUSTRY_NOTE, growthText, industryTag, capRankTag, metric, metricLabel } from '../../valuation/valuation-text';

/**
 * Thẻ "Đắt hay rẻ — số đo": vị trí so với NHÓM NGÀNH CẤP 1 (P/E 4 quý, P/B, ROE, vốn hoá) và tăng trưởng LNST, doanh thu so cùng kỳ.
 * Chỉ số đo và sự kiện, KHÔNG có điểm số, kết luận hay khuyến nghị. Thiếu dữ liệu thì ghi lý do, không bao giờ là 0.
 * Tải khi người dùng bấm (hoặc autoLoad), mỗi lần chỉ MỘT mã: không toả ra cả danh sách.
 */
const GENERIC_ERROR = 'Không tải được số đo, thử lại sau.';

/**
 * 404 (mã ngoài dữ liệu sàng lọc) và 503 (kho sàng lọc tạm thời chưa có) là câu có nghĩa với người dùng nên hiện đúng chữ của API (`detail`);
 * mọi lỗi khác (500, mất mạng, không có detail) chỉ hiện câu chung, không lộ chi tiết máy chủ.
 */
export function errorText(err: unknown): string {
  if (err instanceof HttpErrorResponse && (err.status === 404 || err.status === 503)) {
    const detail = (err.error as { detail?: unknown } | null)?.detail;
    if (typeof detail === 'string' && detail.trim()) return detail.trim();
  }
  return GENERIC_ERROR;
}

@Component({
  selector: 'app-valuation-card',
  standalone: true,
  host: { class: 'block' },
  template: `
    <section class="mb-4 rounded-lg border border-gray-200 bg-white px-2 sm:px-4 py-3" data-testid="val-card">
      <h3 class="text-sm font-bold text-gray-800">Đắt hay rẻ: số đo so với nhóm ngành cấp 1 và cùng kỳ</h3>
      <p class="mt-0.5 text-xs text-gray-600" data-testid="val-note">{{ note }}</p>

      @if (!loaded && !loading) {
        <button type="button" data-testid="val-load" (click)="load()"
          class="mt-2 border border-gray-300 bg-white hover:bg-gray-50 text-gray-700 px-3 py-1 rounded text-sm">Xem số đo</button>
      }
      @if (loading) { <p class="mt-2 text-xs text-gray-600" data-testid="val-loading">Đang tải...</p> }
      @if (error) { <p class="mt-2 text-sm text-red-700" data-testid="val-error" role="alert">{{ error }}</p> }

      @if (picture; as p) {
        <p class="mt-2 text-sm text-gray-800" data-testid="val-summary">{{ p.summary }}</p>

        @if (p.industry.hasGroup) {
          <p class="mt-2 text-xs text-gray-600" data-testid="val-group">
            Nhóm ngành cấp 1 mã {{ p.industry.group }}{{ groupName ? ' (' + groupName + ')' : '' }}, {{ p.industry.groupSize }} mã trong kho dữ liệu
            @if (capRank(p)) { · {{ capRank(p) }} }
          </p>
          <div class="overflow-x-auto">
            <table class="mt-1 w-full table-fixed text-xs sm:text-sm" data-testid="val-metrics">
              <thead><tr class="text-left text-gray-600 border-b">
                <th class="w-[19%] py-1 pr-1 sm:pr-3 font-medium break-words">Chỉ số</th><th class="w-[17%] py-1 pr-1 sm:pr-3 text-right font-medium break-words">Của mã</th>
                <th class="w-[18%] py-1 pr-1 sm:pr-3 text-right font-medium break-words">Trung vị nhóm</th><th class="w-[21%] py-1 pr-1 sm:pr-3 text-right font-medium break-words">P25 – P75</th>
                <th class="w-[25%] py-1 font-medium break-words">Vị trí <br>trong nhóm</th>
              </tr></thead>
              <tbody>
                @for (m of metricRows(p); track m.key) {
                  <tr class="border-b border-gray-100" data-testid="val-metric-row" [attr.data-key]="m.key">
                    <td class="break-words py-1 pr-1 sm:pr-3 text-gray-800">{{ label(m.key) }}</td>
                    <td class="break-words py-1 pr-1 sm:pr-3 text-right tabular-nums text-gray-800">{{ m.value != null ? fmt(m.value) : '—' }}</td>
                    <td class="break-words py-1 pr-1 sm:pr-3 text-right tabular-nums text-gray-700">{{ m.comparable && m.median != null ? fmt(m.median) : '—' }}</td>
                    <td class="break-words py-1 pr-1 sm:pr-3 text-right tabular-nums text-gray-700">{{ m.comparable && m.p25 != null && m.p75 != null ? fmt(m.p25) + ' – ' + fmt(m.p75) : '—' }}</td>
                    <td class="py-1 text-gray-700 whitespace-normal break-words min-w-0" data-testid="val-metric-tag">{{ tag(m.key, p) }}</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
          @if (p.industry.isFinance) {
            <p class="mt-1 text-xs text-gray-600" data-testid="val-finance">Nhóm tài chính: P/B đứng đầu, P/E ít ý nghĩa hơn. Ngân hàng (mã 8301) chỉ so trong nhóm ngân hàng.</p>
          }
        } @else {
          <p class="mt-2 text-xs text-gray-600" data-testid="val-nogroup">Chưa có mã nhóm ngành để so.</p>
        }

        <h4 class="mt-3 text-xs font-bold text-gray-800">LNST và doanh thu so với cùng kỳ{{ p.incomeDataThrough ? ' (đến ' + p.incomeDataThrough + ')' : '' }}</h4>
        <ul class="mt-1 text-sm divide-y divide-gray-100" data-testid="val-growth">
          <li class="py-1" data-testid="val-growth-row"><span class="text-gray-600">LNST {{ p.growth.latestQuarter ?? 'quý gần nhất' }} so với cùng quý năm trước: </span><span class="text-gray-800">{{ growth(p.growth.netProfitQuarterYoY) }}</span></li>
          <li class="py-1" data-testid="val-growth-row"><span class="text-gray-600">LNST 4 quý so với 4 quý trước: </span><span class="text-gray-800">{{ growth(p.growth.netProfitFourQuarters) }}</span></li>
          <li class="py-1" data-testid="val-growth-row"><span class="text-gray-600">{{ p.revenueLabel ?? 'Doanh thu' }} {{ p.growth.latestQuarter ?? 'quý gần nhất' }} so với cùng quý năm trước: </span><span class="text-gray-800">{{ growth(p.growth.revenueQuarterYoY) }}</span></li>
          <li class="py-1" data-testid="val-growth-row"><span class="text-gray-600">{{ p.revenueLabel ?? 'Doanh thu' }} 4 quý so với 4 quý trước: </span><span class="text-gray-800">{{ growth(p.growth.revenueFourQuarters) }}</span></li>
        </ul>
        @for (n of extraNotes(p); track n) { <p class="mt-1 text-xs text-gray-600" data-testid="val-extra-note">{{ n }}</p> }
        <p class="mt-2 text-xs text-gray-600">
          P/E là P/E 4 quý của nguồn (số 0 từ nguồn là chưa có dữ liệu, số âm là lỗ; chỉ so P/E từ 0 đến 100). Vị trí là số đo, không phải điểm hay kết luận về giá.
          Nguồn có thể chậm một quý.
        </p>
      }
    </section>
  `
})
export class ValuationCardComponent implements OnChanges {
  @Input() symbol = '';
  /** Tải ngay khi có mã (dùng khi người dùng đã chủ động mở, như hàng mở rộng ở trang sàng lọc). */
  @Input() autoLoad = false;
  /** Tên nhóm ngành (khi có từ #19); thiếu thì chỉ hiện mã. */
  @Input() groupName: string | null = null;

  readonly note = INDUSTRY_NOTE;
  picture: ValuationPicture | null = null;
  loading = false;
  loaded = false;
  error = '';

  constructor(private marketData: MarketDataService, private cdr: ChangeDetectorRef) {}

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['symbol']) {
      this.picture = null; this.loaded = false; this.error = '';
      if (this.autoLoad && this.symbol) this.load();
    }
  }

  load(): void {
    if (!this.symbol || this.loading) return;
    this.loading = true;
    this.error = '';
    this.marketData.getValuationPicture(this.symbol).subscribe({
      next: p => { this.picture = p; this.loaded = true; this.loading = false; this.cdr.markForCheck(); },
      error: err => { this.loading = false; this.error = errorText(err); this.cdr.markForCheck(); }
    });
  }

  /** Nhóm tài chính (8xxx) dẫn bằng P/B như câu tóm tắt: P/B lên đầu, còn lại giữ thứ tự máy chủ. */
  metricRows(p: ValuationPicture): IndustryMetric[] {
    const metrics = p.industry.metrics ?? [];
    if (!p.industry.isFinance) return metrics;
    return [...metrics.filter(m => m.key === 'pb4q'), ...metrics.filter(m => m.key !== 'pb4q')];
  }

  label = metricLabel;
  growth = growthText;
  fmt(v: number): string { return v.toLocaleString('vi-VN', { maximumFractionDigits: 2 }); }
  tag(key: string, p: ValuationPicture): string { return key === 'marketCap' ? capRankTag(p.industry) || industryTag(metric(p.industry, key)) : industryTag(metric(p.industry, key)); }
  capRank(p: ValuationPicture): string { return capRankTag(p.industry); }

  /** Ghi chú từ máy chủ ngoài câu cố định đã hiện ở đầu thẻ (ví dụ chưa lấy được số liệu quý). */
  extraNotes(p: ValuationPicture): string[] { return (p.notes ?? []).filter(n => n !== INDUSTRY_NOTE); }
}
