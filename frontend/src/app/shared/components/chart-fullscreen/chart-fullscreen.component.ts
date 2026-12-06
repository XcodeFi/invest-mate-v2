import {
  ChangeDetectorRef, Component, ElementRef, Input, OnDestroy, inject, signal
} from '@angular/core';
import { TourService } from '../../../core/services/tour.service';
import { TaGroup } from '../../indicators/ta-group-layers';
import { IndicatorGuideComponent } from '../indicator-guide/indicator-guide.component';

/** Màn từ 1025px: khung Cách đọc nằm bên phải; hẹp hơn thì là ngăn kéo dưới. Cùng ngưỡng với thẻ Luận điểm của trang Dòng thời gian. */
const WIDE_QUERY = '(min-width: 1025px)';
/** Cột có p-2 (16px dọc, nằm trong clientHeight) + 8px dự phòng. */
const CHART_PADDING = 24;
/** Khối biểu đồ trong cột (trực tiếp hoặc bọc bên trong); mọi con khác của cột bị trừ khỏi chiều cao cấp cho biểu đồ. */
const CHART_BLOCK = 'app-indicator-chart, [data-fs-chart]';
/** Phần của khối biểu đồ nhận chiều cao cấp (các tầng và chú giải nằm trong đó); phần còn lại của khối (ghi chú) là cố định. */
const CHART_ROOT = '[data-testid="indicator-chart-root"]';
const FOCUSABLE = 'button:not([disabled]), a[href], input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])';

/**
 * Vỏ "toàn màn hình" bọc thanh chọn nhóm chỉ báo + biểu đồ (hai khe chiếu nội dung). KHÔNG dựng biểu đồ thứ hai và KHÔNG tải lại dữ liệu:
 * nội dung chiếu là cùng một cây DOM, vỏ chỉ đổi lớp CSS (cố định kín màn hình, z-[60] cao hơn header z-50) nên zoom, so sánh, mốc đều còn nguyên.
 * Mở: khoá cuộn trang kiểu iOS (body cố định, nhớ vị trí cuộn), tiêu điểm vào hộp thoại và bị nhốt ở đó (Tab/Shift+Tab), Esc hoặc nút "Thu nhỏ"
 * đóng và trả tiêu điểm về nút mở; Esc bị bỏ qua khi đang có tour hướng dẫn. Khung "Cách đọc" có `<app-indicator-guide>` riêng theo nhóm đang chọn.
 * Không dùng Fullscreen API (iOS Safari không hỗ trợ cho phần tử thường) và không ghi lên URL. Tiêu đề là chữ thường, không phải liên kết mã.
 * Trang nối `chartHeight()` vào `[totalHeight]` của biểu đồ để biểu đồ lấp đầy khung.
 */
@Component({
  selector: 'app-chart-fullscreen',
  standalone: true,
  imports: [IndicatorGuideComponent],
  host: { class: 'block' },
  template: `
    <div [class]="rootClass()" [attr.role]="open() ? 'dialog' : null" [attr.aria-modal]="open() ? 'true' : null"
      [attr.aria-labelledby]="open() ? 'fs-title' : null" data-testid="fs-root">
      @if (open()) {
        <div class="shrink-0 flex items-center gap-2 px-3 py-2 border-b border-gray-200">
          <h2 id="fs-title" data-testid="fs-title" class="min-w-0 flex-1 truncate text-base font-bold text-gray-900">{{ title }}</h2>
          @if (wide()) {
            <button type="button" data-testid="fs-guide-toggle" [attr.aria-expanded]="panelOpen()" (click)="togglePanel()"
              class="inline-flex items-center min-h-[44px] px-3 rounded-lg border border-gray-300 text-sm font-semibold text-gray-700 hover:bg-gray-100">
              📖 {{ panelOpen() ? 'Ẩn cách đọc' : 'Hiện cách đọc' }}
            </button>
          }
          <button type="button" data-testid="fs-close" aria-label="Thu nhỏ biểu đồ" (click)="close()"
            class="inline-flex items-center min-h-[44px] px-3 rounded-lg bg-blue-600 text-sm font-semibold text-white hover:bg-blue-700">
            ✕ Thu nhỏ
          </button>
        </div>
      }
      <div [class]="bodyClass()">
        <div #chartCol [class]="chartColClass()">
          <div #toolbarRow class="flex items-start gap-2">
            <div class="min-w-0 flex-1"><ng-content select="[chartToolbar]"></ng-content></div>
            @if (!open()) {
              <button type="button" data-testid="fs-open" [attr.data-tour]="tourAnchor" aria-label="Xem biểu đồ toàn màn hình" aria-haspopup="dialog" (click)="openFullscreen()"
                class="inline-flex shrink-0 items-center gap-1 min-h-[44px] px-3 rounded-full border border-gray-300 bg-white text-sm font-semibold text-gray-700 hover:bg-gray-100">
                ⛶ Toàn màn hình
              </button>
            }
          </div>
          <ng-content></ng-content>
        </div>
        @if (open()) {
          @if (wide()) {
            @if (panelOpen()) {
              <aside data-testid="fs-guide-panel" aria-label="Cách đọc" class="w-96 shrink-0 overflow-y-auto overscroll-y-contain border-l border-gray-200 p-3">
                @if (group) {
                  <app-indicator-guide [group]="group" [readNowLines]="readNowLines"></app-indicator-guide>
                } @else {
                  <p class="text-sm text-gray-600" data-testid="fs-guide-hint">Chọn một nhóm chỉ báo để xem cách đọc.</p>
                }
              </aside>
            }
          } @else {
            <section data-testid="fs-guide-panel" aria-label="Cách đọc" class="shrink-0 border-t border-gray-200 bg-white">
              <button type="button" data-testid="fs-guide-toggle" [attr.aria-expanded]="panelOpen()" (click)="togglePanel()"
                class="w-full flex items-center justify-between gap-2 min-h-[44px] px-3 text-left text-sm font-semibold text-gray-800">
                <span>📖 Cách đọc</span><span class="text-xs text-blue-600">{{ panelOpen() ? '▼' : '▲' }}</span>
              </button>
              @if (panelOpen()) {
                <div data-testid="fs-guide-body" class="max-h-[50vh] overflow-y-auto overscroll-y-contain p-3">
                  @if (group) {
                    <app-indicator-guide [group]="group" [readNowLines]="readNowLines"></app-indicator-guide>
                  } @else {
                    <p class="text-sm text-gray-600" data-testid="fs-guide-hint">Chọn một nhóm chỉ báo để xem cách đọc.</p>
                  }
                </div>
              }
            </section>
          }
        }
      </div>
    </div>
  `,
  // Chỉ trong lớp phủ: hàng chip nhóm là MỘT hàng cuộn ngang (màn thấp/hẹp không để chip xuống 4 dòng nuốt chiều cao biểu đồ). Trang thường giữ nguyên.
  styles: [`
    .fs-overlay ::ng-deep [chartToolbar] [role="group"] { flex-wrap: nowrap; overflow-x: auto; overscroll-behavior-x: contain; -webkit-overflow-scrolling: touch; }
    .fs-overlay ::ng-deep [chartToolbar] [role="group"] > * { flex-shrink: 0; }
  `]
})
export class ChartFullscreenComponent implements OnDestroy {
  /** Tiêu đề lớp phủ: mã (hoặc VN-Index), chữ thường. */
  @Input() title = '';
  /** Nhóm chỉ báo đang chọn: khung Cách đọc đi theo. null = chưa chọn. */
  @Input() group: TaGroup | null = null;
  /** Các dòng "Đọc nhanh hiện tại" của nhóm (trang tính sẵn, như khối Cách đọc của trang). */
  @Input() readNowLines: string[] = [];
  /** Giá trị `data-tour` đặt lên nút mở (tour hướng dẫn chỉ vào nút này); null = không có. */
  @Input() tourAnchor: string | null = null;

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly tour = inject(TourService);
  private readonly cdr = inject(ChangeDetectorRef);

  readonly open = signal(false);
  readonly wide = signal(typeof window !== 'undefined' && window.matchMedia(WIDE_QUERY).matches);
  /** Khung Cách đọc đang mở: màn rộng mặc định mở, màn hẹp (ngăn kéo) mặc định thu gọn. */
  readonly panelOpen = signal(true);
  /** Chiều cao (px) cấp cho biểu đồ khi đang mở; null khi đóng (biểu đồ dùng chiều cao thường). Trang nối vào `[totalHeight]`. */
  readonly chartHeight = signal<number | null>(null);

  private mediaQuery: MediaQueryList | null = null;
  private readonly onMedia = (e: MediaQueryListEvent) => { this.wide.set(e.matches); if (this.open()) this.measureSoon(); };
  private observer: ResizeObserver | null = null;
  private mutations: MutationObserver | null = null;
  private scrollY = 0;
  private locked = false;

  constructor() {
    if (typeof window !== 'undefined') {
      this.mediaQuery = window.matchMedia(WIDE_QUERY);
      this.mediaQuery.addEventListener?.('change', this.onMedia);
    }
  }

  rootClass(): string {
    return this.open() ? 'fs-overlay fixed inset-0 z-[60] flex flex-col bg-white' : 'relative';
  }
  bodyClass(): string {
    return this.open() ? `flex min-h-0 flex-1 ${this.wide() ? '' : 'flex-col'}` : '';
  }
  chartColClass(): string {
    return this.open() ? 'flex min-h-0 min-w-0 flex-1 flex-col overflow-y-auto p-2 [scrollbar-gutter:stable]' : '';
  }

  private readonly onKeydown = (e: KeyboardEvent) => {
    if (e.key === 'Escape') {
      if (this.tour.isActive) return;   // Esc đó là của tour
      e.preventDefault();
      this.close();
      return;
    }
    if (e.key !== 'Tab') return;
    if (this.tour.isActive) return;   // tiêu điểm được phép sang popover của tour (cùng lý do với Esc)
    const root = this.host.nativeElement.querySelector<HTMLElement>('[data-testid="fs-root"]');
    if (!root) return;
    const items = Array.from(root.querySelectorAll<HTMLElement>(FOCUSABLE)).filter(i => i.getClientRects().length > 0);
    if (items.length === 0) return;
    const first = items[0];
    const last = items[items.length - 1];
    const active = document.activeElement as HTMLElement | null;
    if (!active || !root.contains(active)) { e.preventDefault(); (e.shiftKey ? last : first).focus({ preventScroll: true }); return; }
    if (e.shiftKey && active === first) { e.preventDefault(); last.focus({ preventScroll: true }); }
    else if (!e.shiftKey && active === last) { e.preventDefault(); first.focus({ preventScroll: true }); }
  };

  openFullscreen(): void {
    if (this.open()) return;
    if (this.tour.isActive) this.tour.stop();   // neo của bước hiện tại (nút mở) sắp biến mất: kết thúc tour trước, tránh popover trỏ vào chỗ trống
    const host = this.host.nativeElement;
    host.style.height = `${host.getBoundingClientRect().height}px`;   // giữ chỗ để nội dung bên dưới không nhảy lên khi lớp phủ rời dòng chảy
    this.panelOpen.set(this.wide());
    this.lockScroll();
    this.open.set(true);
    this.cdr.detectChanges();
    this.startMeasuring();
    this.focusInside('[data-testid="fs-close"]');
    document.addEventListener('keydown', this.onKeydown, true);
  }

  close(): void {
    if (!this.open()) return;
    document.removeEventListener('keydown', this.onKeydown, true);
    this.stopMeasuring();
    this.open.set(false);
    this.chartHeight.set(null);
    this.unlockScroll();
    this.host.nativeElement.style.height = '';
    this.cdr.detectChanges();
    this.focusInside('[data-testid="fs-open"]');
  }

  togglePanel(): void {
    this.panelOpen.update(v => !v);
    this.cdr.detectChanges();
    this.measure();
  }

  ngOnDestroy(): void {
    document.removeEventListener('keydown', this.onKeydown, true);
    this.mediaQuery?.removeEventListener?.('change', this.onMedia);
    this.stopMeasuring();
    this.unlockScroll(false);
  }

  private focusInside(selector: string): void {
    (this.host.nativeElement.querySelector(selector) as HTMLElement | null)?.focus({ preventScroll: true });   // trang đã được trả đúng vị trí cuộn; focus() thường kéo trang nhảy
  }

  /** Khoá cuộn kiểu iOS: body cố định, nhớ vị trí cuộn để trả lại khi đóng (overflow:hidden không đủ trên Safari iOS). */
  private lockScroll(): void {
    if (this.locked) return;
    this.scrollY = window.scrollY;
    const s = document.body.style;
    s.position = 'fixed';
    s.top = `-${this.scrollY}px`;
    s.width = '100%';
    this.locked = true;
  }

  /** restore=false khi bị huỷ lúc đang mở (đổi route): chỉ gỡ khoá, không kéo trang mới về vị trí cuộn của trang cũ. */
  private unlockScroll(restore = true): void {
    if (!this.locked) return;
    const s = document.body.style;
    s.position = '';
    s.top = '';
    s.width = '';
    this.locked = false;
    if (restore) window.scrollTo(0, this.scrollY);
  }

  private startMeasuring(): void {
    const col = this.host.nativeElement.querySelector<HTMLElement>('[data-testid="fs-root"] > div:last-child > div:first-child');
    this.measure();
    if (col && typeof ResizeObserver !== 'undefined') {
      this.observer = new ResizeObserver(() => this.measure());
      this.observeColumn(col);
    }
    if (col && typeof MutationObserver !== 'undefined') {
      // Con mới được chiếu vào (ghi chú xuất hiện, nhánh đang tải đổi sang biểu đồ): quan sát con đó và đo lại.
      this.mutations = new MutationObserver(() => { this.observeColumn(col); this.measure(); });
      this.mutations.observe(col, { childList: true });
    }
  }

  private observeColumn(col: HTMLElement): void {
    if (!this.observer) return;
    this.observer.disconnect();
    this.observer.observe(col);
    for (const child of Array.from(col.children)) this.observer.observe(child);
  }

  private stopMeasuring(): void {
    this.observer?.disconnect();
    this.observer = null;
    this.mutations?.disconnect();
    this.mutations = null;
  }

  private measureSoon(): void {
    setTimeout(() => this.measure());
  }

  /** Chiều cao cấp cho biểu đồ = chiều cao cột biểu đồ trừ mọi con khác của cột (thanh công cụ, hàng so sánh, ghi chú, kể cả lề) và đệm. Đọc lại khi đổi cỡ khung, xoay màn hình, mở/đóng ngăn kéo. */
  private measure(): void {
    if (!this.open()) return;
    const root = this.host.nativeElement;
    const col = root.querySelector<HTMLElement>('[data-testid="fs-root"] > div:last-child > div:first-child');
    if (!col) return;
    let others = 0;
    for (const child of Array.from(col.children) as HTMLElement[]) {
      const st = getComputedStyle(child);
      if (child.matches(CHART_BLOCK) || child.querySelector(CHART_BLOCK)) {
        // Khối biểu đồ: chỉ phần "root" (các tầng + chú giải) nhận chiều cao cấp; ghi chú dưới biểu đồ và khoảng cách là phần cố định, phải trừ.
        const chartRoot = child.querySelector<HTMLElement>(CHART_ROOT);
        if (chartRoot) others += child.offsetHeight - chartRoot.offsetHeight + (parseFloat(st.marginTop) || 0) + (parseFloat(st.marginBottom) || 0);
        continue;
      }
      others += child.offsetHeight + (parseFloat(st.marginTop) || 0) + (parseFloat(st.marginBottom) || 0);
    }
    const h = Math.max(0, Math.floor(col.clientHeight - others - CHART_PADDING));
    if (h !== this.chartHeight()) this.chartHeight.set(h);
  }
}
