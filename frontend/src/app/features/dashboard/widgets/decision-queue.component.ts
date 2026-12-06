import { Component, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterModule } from '@angular/router';
import { catchError, finalize, of } from 'rxjs';
import {
  DecisionAction,
  DecisionItemDto,
  DecisionService,
  DecisionSeverity,
  DecisionType,
} from '../../../core/services/decision.service';
import { DisciplineService } from '../../../core/services/discipline.service';
import { SymbolLinkDirective } from '../../../shared/directives/symbol-link.directive';
import { TradePlanService } from '../../../core/services/trade-plan.service';
import { MoveStopLossModalComponent } from '../../../shared/components/move-stop-loss-modal/move-stop-loss-modal.component';

/**
 * Decision Queue — vị trí #1 trên Home (P3 + P4 Decision Engine v1.1).
 * Gộp 3 nguồn alert (StopLoss + Scenario trigger + Thesis review) thành 1 widget duy nhất.
 *
 * Empty state positive (v1.1): khi 0 alert → "✅ Hôm nay đang kỷ luật + 🔥 streak X ngày"
 * thay vì widget biến mất hoàn toàn.
 *
 * Inline action (P4): mỗi item có 2 button BÁN THEO KẾ HOẠCH / GIỮ + GHI LÝ DO.
 *  - BÁN: chỉ enable khi item có `tradePlanId` → điều hướng sang `/trades/create` với form điền sẵn
 *    theo kế hoạch (sửa được số lượng). KHÔNG tạo lệnh và KHÔNG resolve lúc bấm.
 *  - GIỮ: expand inline note form → ≥ 20 chars → POST /resolve {action: HoldWithJournal}.
 *  - Optimistic remove item khỏi list sau khi resolve thành công (chỉ còn đường GIỮ).
 */
const MIN_HOLD_NOTE_LENGTH = 20;

@Component({
  selector: 'app-decision-queue',
  standalone: true,
  imports: [SymbolLinkDirective, CommonModule, FormsModule, RouterModule, MoveStopLossModalComponent],
  template: `
    <!-- Loading skeleton -->
    <div *ngIf="loading" data-test="decision-queue-loading"
         class="bg-white rounded-xl border border-gray-200 shadow-sm p-4 mb-6 animate-pulse">
      <div class="h-4 w-40 bg-gray-200 rounded mb-3"></div>
      <div class="h-3 w-64 bg-gray-100 rounded"></div>
    </div>

    <!-- Empty state — kể câu chuyện thắng (v1.1) -->
    <div *ngIf="!loading && items.length === 0"
         data-test="decision-queue-empty"
         class="bg-emerald-50 rounded-xl border-2 border-emerald-200 shadow-sm p-4 mb-6">
      <div class="flex items-center justify-between">
        <div>
          <h2 class="text-sm font-bold text-emerald-900 flex items-center gap-2">
            ✅ Hôm nay đang kỷ luật
          </h2>
          <p class="text-xs text-emerald-700 mt-1">
            Không có SL bị chạm, không có thesis quá hạn review.
          </p>
        </div>
        <div *ngIf="streakDays !== null && streakDays > 0"
             data-test="streak-badge"
             class="text-right">
          <div class="text-2xl">🔥</div>
          <div class="text-xs font-semibold text-emerald-700">{{ streakDays }} ngày</div>
        </div>
      </div>
    </div>

    <!-- Active queue — có alert -->
    <div *ngIf="!loading && items.length > 0"
         data-test="decision-queue-active"
         class="bg-white rounded-xl border-2 border-red-200 shadow-md mb-6">
      <div class="px-4 py-3 bg-red-50 border-b border-red-200 rounded-t-xl flex items-center justify-between">
        <h2 class="text-base font-bold text-red-900 flex items-center gap-2">
          🚨 Việc cần xử lý hôm nay
          <span class="bg-red-600 text-white text-xs font-bold px-2 py-0.5 rounded-full"
                data-test="decision-queue-count">
            {{ items.length }}
          </span>
        </h2>
      </div>
      <div class="divide-y divide-gray-100" data-test="decision-list"
           [class.max-h-[70vh]]="showAll" [class.overflow-y-auto]="showAll">
        <div *ngFor="let item of visibleItems; trackBy: trackById"
             data-test="decision-item"
             class="p-4 hover:bg-gray-50 transition-colors"
             [class.bg-red-50]="item.severity === 'Critical'">
          <div class="flex items-start justify-between gap-3 mb-1">
            <div class="flex-1 min-w-0">
              <div class="flex items-center gap-2 mb-1 flex-wrap">
                <span class="font-bold text-gray-900" [appSymbolLink]="item.symbol">{{ item.symbol }}</span>
                <span class="text-xs px-2 py-0.5 rounded-full font-medium"
                      [ngClass]="severityBadgeClass(item.severity)">
                  {{ severityLabel(item.severity) }}
                </span>
                <span class="text-xs text-gray-500">{{ typeLabel(item.type) }}</span>
                <span *ngIf="item.portfolioName" class="text-xs text-gray-400">· {{ item.portfolioName }}</span>
              </div>
              <div class="text-sm text-gray-800">{{ item.headline }}</div>
              <div *ngIf="item.thesisOrReason" class="text-xs text-gray-500 italic mt-1">
                Lý do gốc: {{ item.thesisOrReason }}
              </div>
            </div>
          </div>

          <!-- Inline note form (GIỮ + GHI LÝ DO expanded) -->
          <div *ngIf="expandedNoteFor === item.id" class="mt-3 space-y-2"
               data-test="note-form">
            <textarea [(ngModel)]="noteDraft"
                      data-test="note-textarea"
                      placeholder="Vì sao giữ? Ít nhất 20 ký tự — buộc bạn nghĩ kỹ trước khi bỏ qua tín hiệu."
                      rows="3"
                      [disabled]="resolving"
                      class="w-full text-sm border border-amber-300 rounded-md px-3 py-2 focus:ring-2 focus:ring-amber-400 disabled:bg-gray-50"></textarea>
            <div class="text-xs text-gray-500">
              {{ (noteDraft || '').trim().length }}/{{ minNoteLength }} ký tự
            </div>
            <div class="flex justify-end gap-2">
              <button (click)="cancelNote()"
                      [disabled]="resolving"
                      class="px-3 py-1.5 text-xs text-gray-600 hover:text-gray-900 disabled:opacity-50">
                Hủy
              </button>
              <button (click)="submitHold(item)"
                      [disabled]="!canSubmitHold || resolving"
                      data-test="btn-submit-hold"
                      class="px-3 py-1.5 text-xs bg-amber-600 hover:bg-amber-700 disabled:bg-gray-300 disabled:cursor-not-allowed text-white rounded-md font-medium">
                {{ resolving ? 'Đang lưu...' : 'Lưu lý do + Giữ' }}
              </button>
            </div>
          </div>

          <!-- Action buttons (default) -->
          <div *ngIf="expandedNoteFor !== item.id" class="flex flex-wrap justify-end gap-2 mt-2">
            <button *ngIf="canExecuteSell(item)"
                    (click)="onExecuteSell(item)"
                    [disabled]="resolving"
                    data-test="btn-sell"
                    title="Mở màn hình bán, form điền sẵn theo kế hoạch — sửa được số lượng trước khi ghi"
                    class="px-3 py-1.5 text-xs bg-red-600 hover:bg-red-700 disabled:bg-gray-300 text-white rounded-md font-bold transition-colors">
              🔪 BÁN THEO KẾ HOẠCH
            </button>
            <button (click)="expandNote(item)"
                    [disabled]="resolving"
                    data-test="btn-hold"
                    class="px-3 py-1.5 text-xs bg-amber-100 hover:bg-amber-200 disabled:opacity-50 text-amber-900 border border-amber-300 rounded-md font-medium transition-colors">
              ✋ GIỮ + GHI LÝ DO
            </button>
            <button *ngIf="canMoveStopLoss(item)"
                    (click)="openMoveSl(item)"
                    [disabled]="resolving"
                    data-test="btn-move-sl"
                    class="px-3 py-1.5 text-xs bg-white hover:bg-amber-50 disabled:opacity-50 text-amber-700 border border-amber-500 rounded-md font-medium transition-colors">
              🛡 DỜI SL
            </button>
            <a [routerLink]="getActionRoute(item)" [queryParams]="getActionParams(item)"
               data-test="btn-process"
               class="px-3 py-1.5 text-xs bg-blue-600 hover:bg-blue-700 text-white rounded-md font-medium transition-colors">
              Xử lý →
            </a>
          </div>

          <!-- Resolve error — hiện cho cả BÁN lẫn GIỮ flow, gắn theo item.id -->
          <div *ngIf="errorFor(item.id)"
               data-test="resolve-error"
               class="mt-2 text-xs text-red-700 bg-red-50 border border-red-200 rounded-md px-3 py-2">
            ⚠️ {{ errorFor(item.id) }}
          </div>
        </div>
      </div>
      <div *ngIf="items.length > maxVisible"
           data-test="overflow-link"
           class="px-4 py-2 text-xs text-center text-gray-500 border-t">
        {{ showAll ? 'Hiển thị tất cả ' + items.length + ' việc' : 'Hiển thị ' + maxVisible + '/' + items.length }} ·
        <button type="button" (click)="showAll = !showAll" [attr.aria-expanded]="showAll"
                class="text-blue-600 hover:text-blue-800 font-medium">
          {{ showAll ? 'Thu gọn ▴' : 'Xem thêm ' + (items.length - maxVisible) + ' ▾' }}
        </button>
      </div>
    </div>

    <app-move-stop-loss-modal
      [open]="!!slMoveItem"
      [symbol]="slMoveItem?.symbol || ''"
      [currentStopLoss]="slMoveItem?.plannedExitPrice || 0"
      direction="Buy"
      [submitting]="slMoveSubmitting"
      (confirm)="submitMoveSl($event)"
      (cancel)="closeMoveSl()"></app-move-stop-loss-modal>
  `,
})
export class DecisionQueueComponent implements OnInit {
  private decisionService = inject(DecisionService);
  private disciplineService = inject(DisciplineService);
  private tradePlanService = inject(TradePlanService);
  private router = inject(Router);

  items: DecisionItemDto[] = [];
  streakDays: number | null = null;
  loading = true;
  readonly maxVisible = 5;
  /** Mở rộng ngay trong thẻ (không lưu: tải lại trang thì thu gọn). Giữ nguyên qua loadQueue() và sau khi xử lý một việc. */
  showAll = false;
  readonly minNoteLength = MIN_HOLD_NOTE_LENGTH;

  expandedNoteFor: string | null = null;
  noteDraft = '';
  resolving = false;
  /** Error map by item.id — surface BÁN errors at item-level (BÁN không expand note form). */
  resolveErrors: Record<string, string> = {};

  errorFor(itemId: string): string | null {
    return this.resolveErrors[itemId] ?? null;
  }

  /** Thẻ đang mở modal dời SL. Vị thế trong queue luôn là long nên hướng cố định 'Buy'. */
  slMoveItem: DecisionItemDto | null = null;
  slMoveSubmitting = false;

  /**
   * Chỉ dời được khi có kế hoạch cấp ngưỡng. Thẻ MissingStopLoss theo định nghĩa không có
   * ngưỡng ở đâu cả nên cũng không có gì để dời — xử lý ở trang rủi ro. Xem ADR-0017.
   */
  canMoveStopLoss(item: DecisionItemDto): boolean {
    return !!item.tradePlanId && !!item.plannedExitPrice;
  }

  openMoveSl(item: DecisionItemDto): void {
    this.slMoveItem = item;
    this.slMoveSubmitting = false;
    delete this.resolveErrors[item.id];
  }

  closeMoveSl(): void {
    this.slMoveItem = null;
    this.slMoveSubmitting = false;
  }

  submitMoveSl(payload: { newStopLoss: number; reason?: string }): void {
    const item = this.slMoveItem;
    if (!item?.tradePlanId) return;
    this.slMoveSubmitting = true;
    this.tradePlanService.updateStopLoss(item.tradePlanId, payload).subscribe({
      next: () => {
        this.closeMoveSl();
        this.loadQueue();
      },
      error: () => {
        this.resolveErrors[item.id] = 'Không dời được SL. Thử lại sau ít phút.';
        this.slMoveSubmitting = false;
      }
    });
  }

  ngOnInit(): void {
    this.loadQueue();
    this.loadStreak();
  }

  get visibleItems(): DecisionItemDto[] {
    return this.showAll ? this.items : this.items.slice(0, this.maxVisible);
  }

  get canSubmitHold(): boolean {
    return (this.noteDraft || '').trim().length >= this.minNoteLength;
  }

  trackById(_: number, item: DecisionItemDto): string {
    return item.id;
  }

  severityBadgeClass(s: DecisionSeverity): Record<string, boolean> {
    return {
      'bg-red-100 text-red-800': s === 'Critical',
      'bg-amber-100 text-amber-800': s === 'Warning',
      'bg-blue-100 text-blue-800': s === 'Info',
    };
  }

  severityLabel(s: DecisionSeverity): string {
    if (s === 'Critical') return 'Khẩn cấp';
    if (s === 'Warning') return 'Lưu ý';
    return 'Thông tin';
  }

  /** Record thay vì chuỗi if: thêm DecisionType mới mà quên nhãn sẽ lỗi biên dịch,
   *  thay vì âm thầm dán nhãn sai như bản fallthrough trước đây. */
  private static readonly TYPE_LABELS: Record<DecisionType, string> = {
    StopLossHit: 'Stop-loss',
    ScenarioTrigger: 'Kịch bản',
    ThesisReviewDue: 'Review thesis',
    BuyOpportunity: 'Cơ hội mua',
    MissingStopLoss: 'Thiếu stop-loss',
  };

  private static readonly TYPE_ROUTES: Record<DecisionType, string[]> = {
    StopLossHit: ['/risk-dashboard'],
    ScenarioTrigger: ['/trade-plan'],
    ThesisReviewDue: ['/symbol-timeline'],
    BuyOpportunity: ['/watchlist'],
    MissingStopLoss: ['/risk-dashboard'],
  };

  /** Fallback cho trường hợp FE cache cũ gặp API đã thêm type mới — hiện "Khác"
   *  còn hơn nhãn rỗng. Record vẫn giữ nguyên tính exhaustive lúc biên dịch. */
  typeLabel(t: DecisionType): string {
    return DecisionQueueComponent.TYPE_LABELS[t] ?? 'Khác';
  }

  /** BÁN chỉ áp được khi item có tradePlanId — backend cần plan để tính quantity. */
  canExecuteSell(item: DecisionItemDto): boolean {
    return !!item.tradePlanId;
  }

  getActionRoute(item: DecisionItemDto): string[] {
    return DecisionQueueComponent.TYPE_ROUTES[item.type] ?? ['/symbol-timeline'];
  }

  getActionParams(item: DecisionItemDto): Record<string, string> {
    if (item.type === 'ScenarioTrigger' && item.tradePlanId) {
      return { loadPlan: item.tradePlanId };
    }
    if (item.type === 'ThesisReviewDue' && item.tradePlanId) {
      return { symbol: item.symbol, planId: item.tradePlanId };
    }
    // Mặc định symbol thay vì {}: mọi item đều có symbol, nên type mới thêm sau này
    // tự có param đúng thay vì âm thầm điều hướng tới trang trống.
    return { symbol: item.symbol };
  }

  expandNote(item: DecisionItemDto): void {
    this.expandedNoteFor = item.id;
    this.noteDraft = '';
    delete this.resolveErrors[item.id];
  }

  cancelNote(): void {
    if (this.expandedNoteFor) delete this.resolveErrors[this.expandedNoteFor];
    this.expandedNoteFor = null;
    this.noteDraft = '';
  }

  /**
   * Mở màn hình bán với form điền sẵn theo kế hoạch, KHÔNG tạo lệnh ngay.
   *
   * Bản cũ hỏi `window.confirm` rồi POST `ExecuteSell`: lệnh bán được tạo với giá hiện tại và
   * khối lượng lấy cứng từ kế hoạch, người dùng không sửa được bán bao nhiêu. Nó còn ghi kèm
   * một journal `Decision` làm cờ dập thẻ cho hết ngày VN — xoá lệnh bán ở trang giao dịch
   * không xoá cờ đó, nên hành động đã hoàn tác mà cảnh báo vẫn mất. Điều hướng thì không ghi
   * gì lúc bấm, nên không có gì phải dọn.
   */
  onExecuteSell(item: DecisionItemDto): void {
    if (!this.canExecuteSell(item) || this.resolving) return;
    const queryParams: Record<string, string | number> = {
      symbol: item.symbol,
      portfolioId: item.portfolioId,
      direction: 'Sell',
    };
    if (item.currentPrice) queryParams['price'] = item.currentPrice;

    // Khối lượng chỉ để điền sẵn — lấy không được thì vẫn mở màn hình, người dùng tự nhập.
    this.tradePlanService.getById(item.tradePlanId!)
      .pipe(catchError(() => of(null)))
      .subscribe((plan) => {
        if (plan?.quantity) queryParams['quantity'] = plan.quantity;
        // Chỉ kế hoạch BÁN được gắn thẳng. Kế hoạch Mua: màn hình bán tự liệt kê các kế hoạch Mua đang giữ mã và chỉ chọn sẵn
        // khi có đúng một (tradePlanId của thẻ lấy từ nguồn SL, có thể không phải kế hoạch đang giữ vị thế).
        if (plan?.direction?.toLowerCase() === 'sell') {
          queryParams['planId'] = item.tradePlanId!;
          queryParams['planDirection'] = plan.direction;
        }
        this.router.navigate(['/trades/create'], { queryParams });
      });
  }

  submitHold(item: DecisionItemDto): void {
    if (!this.canSubmitHold || this.resolving) return;
    this.runResolve(item, {
      action: 'HoldWithJournal' as DecisionAction,
      tradePlanId: item.tradePlanId,
      symbol: item.symbol,
      portfolioId: item.portfolioId,
      note: this.noteDraft.trim(),
    });
  }

  private runResolve(item: DecisionItemDto, request: {
    action: DecisionAction;
    tradePlanId?: string | null;
    symbol?: string | null;
    portfolioId?: string | null;
    note?: string | null;
  }): void {
    this.resolving = true;
    delete this.resolveErrors[item.id];
    this.decisionService
      .resolve(item.id, request)
      .pipe(
        catchError((err) => {
          this.resolveErrors[item.id] = err?.error?.message ?? 'Không thể xử lý — thử lại sau.';
          return of(null);
        }),
        finalize(() => { this.resolving = false; })
      )
      .subscribe((result) => {
        if (!result) return;
        // Optimistic remove khỏi list — server-side đã persist trade/journal entry.
        this.items = this.items.filter((i) => i.id !== item.id);
        delete this.resolveErrors[item.id];
        this.expandedNoteFor = null;
        this.noteDraft = '';
      });
  }

  private loadQueue(): void {
    this.decisionService
      .getQueue()
      .pipe(catchError(() => of({ items: [], totalCount: 0 })))
      .subscribe((q) => {
        this.items = q.items ?? [];
        this.loading = false;
      });
  }

  private loadStreak(): void {
    this.disciplineService
      .getStreak()
      .pipe(catchError(() => of({ daysWithoutViolation: 0, hasData: false })))
      .subscribe((s) => {
        this.streakDays = s.hasData ? s.daysWithoutViolation : null;
      });
  }
}
