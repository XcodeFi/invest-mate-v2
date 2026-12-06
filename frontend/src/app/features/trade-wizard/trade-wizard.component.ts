import { Component, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, ActivatedRoute } from '@angular/router';
import { PortfolioService, PortfolioSummary } from '../../core/services/portfolio.service';
import { RiskService } from '../../core/services/risk.service';
import { TradeService, CreateTradeRequest } from '../../core/services/trade.service';
import { JournalEntryService } from '../../core/services/journal-entry.service';
import { JOURNAL_EMOTIONS } from '../../shared/constants/journal-emotions';
import { buildWizardJournalEntry } from './wizard-journal';
import { TradePlanService } from '../../core/services/trade-plan.service';
import { NotificationService } from '../../core/services/notification.service';
import { VndCurrencyPipe } from '../../shared/pipes/vnd-currency.pipe';
import { NumMaskDirective } from '../../shared/directives/num-mask.directive';
import { UppercaseDirective } from '../../shared/directives/uppercase.directive';
import { isBuyTrade, getTradeTypeDisplay } from '../../shared/constants/trade-types';

interface ChecklistItem {
  label: string;
  checked: boolean;
  critical: boolean;
}

@Component({
  selector: 'app-trade-wizard',
  standalone: true,
  imports: [CommonModule, FormsModule, VndCurrencyPipe, NumMaskDirective, UppercaseDirective],
  template: `
    <div class="container mx-auto px-4 py-6 max-w-4xl">
      <h1 class="text-2xl font-bold text-gray-800 mb-2">Wizard Giao dịch</h1>
      <p class="text-gray-500 mb-6">Thực hiện một kế hoạch đã lập, có kiểm tra kỷ luật từng bước</p>

      <!-- Step Indicator -->
      <div class="flex items-center justify-center mb-8">
        <div *ngFor="let step of steps; let i = index; let last = last"
          class="flex items-center">
          <!-- Step circle -->
          <div class="flex flex-col items-center">
            <div
              [class]="getStepCircleClass(i)"
              class="w-10 h-10 rounded-full flex items-center justify-center text-sm font-bold transition-all duration-300 cursor-pointer"
              (click)="goToStep(i)">
              <span *ngIf="i < currentStep">&#10003;</span>
              <span *ngIf="i >= currentStep">{{ i + 1 }}</span>
            </div>
            <span class="text-xs mt-1 text-center max-w-[80px] leading-tight"
              [class.text-blue-600]="i === currentStep"
              [class.text-green-600]="i < currentStep"
              [class.text-gray-400]="i > currentStep">
              {{ step }}
            </span>
          </div>
          <!-- Connector line -->
          <div *ngIf="!last"
            class="w-8 sm:w-12 h-0.5 mx-1 mb-5"
            [class.bg-green-400]="i < currentStep"
            [class.bg-gray-300]="i >= currentStep">
          </div>
        </div>
      </div>

      <!-- Step Content -->
      <div class="bg-white rounded-xl shadow-lg p-6 min-h-[400px]">


        <!-- ===== STEP 1: Kế hoạch (tóm tắt chỉ đọc; số lượng sửa được) ===== -->
        <div *ngIf="currentStep === 0">
          <h2 class="text-xl font-semibold text-gray-800 mb-1">Kế hoạch sẽ thực hiện</h2>
          <p class="text-gray-500 text-sm mb-4">Wizard thực hiện một kế hoạch đã lập ở trang Kế hoạch giao dịch. Muốn đổi giá vào, cắt lỗ hay chốt lời thì sửa kế hoạch trước.</p>

          <div *ngIf="loadingPlan" class="flex justify-center py-12">
            <div class="animate-spin rounded-full h-8 w-8 border-b-2 border-blue-600"></div>
          </div>

          <div *ngIf="planLoadError" class="bg-red-50 border border-red-200 rounded-lg p-4 text-sm text-red-700" data-testid="plan-load-error">
            {{ planLoadError }}
            <a href="/trade-plan" class="underline font-medium ml-1">Về Kế hoạch giao dịch</a>
          </div>

          <div *ngIf="planLoaded" class="max-w-lg mx-auto space-y-4">
            <div class="bg-gray-50 rounded-lg p-5 space-y-3" data-testid="plan-summary">
              <div class="flex justify-between text-sm">
                <span class="text-gray-500">Danh mục</span>
                <span class="font-medium">{{ getPortfolioName() }}</span>
              </div>
              <div class="flex justify-between text-sm">
                <span class="text-gray-500">Mã CK</span>
                <span class="font-bold text-lg">{{ plan.symbol | uppercase }}</span>
              </div>
              <div class="flex justify-between text-sm">
                <span class="text-gray-500">Hướng</span>
                <span class="font-medium" [class.text-green-600]="isBuyTrade(plan.direction)" [class.text-red-600]="!isBuyTrade(plan.direction)">
                  {{ getTradeTypeDisplay(plan.direction) }}
                </span>
              </div>
              <div *ngIf="lotNumber" class="flex justify-between text-sm">
                <span class="text-gray-500">Lô</span>
                <span class="font-medium">Lô {{ lotNumber }}</span>
              </div>
              <hr class="border-gray-200">
              <div class="flex justify-between text-sm">
                <span class="text-gray-500">Giá vào lệnh</span>
                <span class="font-medium">{{ plan.entryPrice | vndCurrency }}</span>
              </div>
              <div class="flex justify-between text-sm">
                <span class="text-gray-500">Stop-Loss</span>
                <span class="font-medium text-red-600">{{ plan.stopLoss | vndCurrency }}</span>
              </div>
              <div class="flex justify-between text-sm">
                <span class="text-gray-500">Take-Profit</span>
                <span class="font-medium text-green-600">{{ plan.takeProfit | vndCurrency }}</span>
              </div>
              <div *ngIf="riskReward" class="flex justify-between text-sm">
                <span class="text-gray-500">Tỷ lệ R:R</span>
                <span class="font-medium">1 : {{ riskReward | number:'1.1-1' }}</span>
              </div>
            </div>

            <div>
              <label for="wizardQty" class="block text-sm font-medium text-gray-700 mb-1">Số lượng</label>
              <input id="wizardQty" name="wizardQty" [(ngModel)]="quantity" type="text" inputmode="numeric" appNumMask
                class="w-full px-3 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-blue-500 focus:border-blue-500">
              <p class="text-xs text-gray-500 mt-1">Mặc định theo {{ lotNumber ? 'lô ' + lotNumber + ' của kế hoạch' : 'kế hoạch' }}; sửa nếu khớp khác. Phí và thuế do hệ thống tự tính khi ghi lệnh.</p>
              <p *ngIf="quantityError" class="text-sm text-red-600 mt-1" data-testid="qty-error">{{ quantityError }}</p>
            </div>
          </div>
        </div>


        <!-- ===== STEP 2: Checklist ===== -->
        <div *ngIf="currentStep === 1">
          <h2 class="text-xl font-semibold text-gray-800 mb-1">Checklist Trước Giao dịch</h2>
          <p class="text-gray-500 text-sm mb-4">Kiểm tra tất cả các điều kiện trước khi vào lệnh</p>

          <div class="space-y-3 max-w-xl">
            <div *ngFor="let item of checklist; let i = index"
              (click)="item.checked = !item.checked"
              class="flex items-center gap-3 p-3 rounded-lg border cursor-pointer transition-colors"
              [class.bg-green-50]="item.checked"
              [class.border-green-300]="item.checked"
              [class.bg-white]="!item.checked"
              [class.border-gray-200]="!item.checked"
              [class.hover:bg-gray-50]="!item.checked">
              <div class="w-6 h-6 rounded border-2 flex items-center justify-center shrink-0 transition-colors"
                [class.bg-green-500]="item.checked"
                [class.border-green-500]="item.checked"
                [class.border-gray-300]="!item.checked">
                <span *ngIf="item.checked" class="text-white text-sm">&#10003;</span>
              </div>
              <div class="flex-1">
                <span class="text-sm font-medium text-gray-700">{{ item.label }}</span>
                <span *ngIf="item.critical" class="ml-2 text-xs bg-red-100 text-red-600 px-1.5 py-0.5 rounded">Bắt buộc</span>
              </div>
            </div>
          </div>

          <!-- Go/No-Go Status -->
          <div class="mt-6 p-4 rounded-lg text-center"
            [class.bg-green-50]="isChecklistPassed()"
            [class.bg-red-50]="!isChecklistPassed()">
            <div *ngIf="isChecklistPassed()" class="text-green-700">
              <span class="text-2xl">&#10003;</span>
              <p class="font-bold text-lg mt-1">GO - Sẵn sàng giao dịch</p>
              <p class="text-sm text-green-600">Tất cả điều kiện bắt buộc đã được đáp ứng</p>
            </div>
            <div *ngIf="!isChecklistPassed()" class="text-red-700">
              <span class="text-2xl">&#10007;</span>
              <p class="font-bold text-lg mt-1">NO-GO - Chưa đủ điều kiện</p>
              <p class="text-sm text-red-600">Vui lòng hoàn thành tất cả mục bắt buộc ({{ getCriticalRemaining() }} còn lại)</p>
            </div>
          </div>
        </div>

        <!-- ===== STEP 3: Xác nhận & Ghi giao dịch ===== -->
        <div *ngIf="currentStep === 2">
          <h2 class="text-xl font-semibold text-gray-800 mb-1">Xác nhận & Ghi Giao dịch</h2>
          <p class="text-gray-500 text-sm mb-4">Kiểm tra lại thông tin và ghi nhận giao dịch</p>

          <!-- Trade recorded success -->
          <div *ngIf="createdTradeId" class="bg-green-50 border border-green-200 rounded-lg p-6 text-center mb-6">
            <span class="text-4xl">&#10003;</span>
            <p class="text-lg font-bold text-green-800 mt-2">Giao dịch đã được ghi nhận!</p>
            <p class="text-sm text-green-600 mt-1">Mã giao dịch: <span class="font-mono">{{ createdTradeId }}</span></p>
          </div>

          <!-- Summary -->
          <div *ngIf="!createdTradeId" class="max-w-lg mx-auto">
            <div class="bg-gray-50 rounded-lg p-5 space-y-3">
              <h3 class="font-semibold text-gray-800 border-b border-gray-200 pb-2">Tóm tắt lệnh</h3>

              <div class="flex justify-between text-sm">
                <span class="text-gray-500">Danh mục</span>
                <span class="font-medium">{{ getPortfolioName() }}</span>
              </div>
              <div class="flex justify-between text-sm">
                <span class="text-gray-500">Mã CK</span>
                <span class="font-bold text-lg">{{ plan.symbol | uppercase }}</span>
              </div>
              <div class="flex justify-between text-sm">
                <span class="text-gray-500">Hướng</span>
                <span class="font-medium"
                  [class.text-green-600]="isBuyTrade(plan.direction)"
                  [class.text-red-600]="!isBuyTrade(plan.direction)">
                  {{ getTradeTypeDisplay(plan.direction) }}
                </span>
              </div>
              <hr class="border-gray-200">
              <div class="flex justify-between text-sm">
                <span class="text-gray-500">Giá vào lệnh</span>
                <span class="font-medium">{{ plan.entryPrice | vndCurrency }}</span>
              </div>
              <div class="flex justify-between text-sm">
                <span class="text-gray-500">Stop-Loss</span>
                <span class="font-medium text-red-600">{{ plan.stopLoss | vndCurrency }}</span>
              </div>
              <div class="flex justify-between text-sm">
                <span class="text-gray-500">Take-Profit</span>
                <span class="font-medium text-green-600">{{ plan.takeProfit | vndCurrency }}</span>
              </div>
              <hr class="border-gray-200">
              <div class="flex justify-between text-sm">
                <span class="text-gray-500">Số lượng</span>
                <span class="font-bold">{{ quantity | number }}</span>
              </div>
              <div *ngIf="riskReward" class="flex justify-between text-sm">
                <span class="text-gray-500">Tỷ lệ R:R</span>
                <span class="font-medium">1 : {{ riskReward | number:'1.1-1' }}</span>
              </div>
              <div class="flex justify-between text-sm">
                <span class="text-gray-500">Checklist</span>
                <span class="font-medium text-green-600">{{ getCheckedCount() }} / {{ checklist.length }} đạt</span>
              </div>
            </div>

            <div class="mt-6 text-center">
              <button (click)="recordTrade()"
                [disabled]="isRecording || !canRecordTrade()"
                class="bg-blue-600 hover:bg-blue-700 disabled:bg-gray-400 text-white px-8 py-3 rounded-lg font-semibold text-lg transition-colors">
                <span *ngIf="!isRecording">Ghi Giao dịch</span>
                <span *ngIf="isRecording" class="flex items-center gap-2">
                  <span class="animate-spin inline-block w-5 h-5 border-2 border-white border-t-transparent rounded-full"></span>
                  Đang xử lý...
                </span>
              </button>
              <p *ngIf="!canRecordTrade()" class="text-red-500 text-sm mt-2">Vui lòng điền đầy đủ thông tin ở bước trước</p>
            </div>
          </div>
        </div>

        <!-- ===== STEP 4: Nhật ký ===== -->
        <div *ngIf="currentStep === 3">
          <h2 class="text-xl font-semibold text-gray-800 mb-1">Nhật ký Giao dịch</h2>
          <p class="text-gray-500 text-sm mb-4">Ghi lại suy nghĩ và lý do vào lệnh để rút kinh nghiệm sau này. Để trống nếu chưa muốn ghi: nhật ký chỉ được tạo khi bạn điền ít nhất một ô.</p>

          <div class="max-w-2xl mx-auto space-y-4">
            <!-- Entry Reason -->
            <div>
              <label class="block text-sm font-medium text-gray-700 mb-1">Lý do vào lệnh</label>
              <textarea [(ngModel)]="journal.entryReason" rows="3"
                class="w-full px-3 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-blue-500 focus:border-blue-500"
                placeholder="Tại sao bạn quyết định vào lệnh này?"></textarea>
            </div>

            <!-- Market Context -->
            <div>
              <label class="block text-sm font-medium text-gray-700 mb-1">Bối cảnh thị trường</label>
              <textarea [(ngModel)]="journal.marketContext" rows="2"
                class="w-full px-3 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-blue-500 focus:border-blue-500"
                placeholder="Xu hướng thị trường, tin tức, sự kiện liên quan..."></textarea>
            </div>

            <!-- Technical Setup -->
            <div>
              <label class="block text-sm font-medium text-gray-700 mb-1">Thiết lập kỹ thuật <sup class="text-violet-400 font-bold">5</sup></label>
              <textarea [(ngModel)]="journal.technicalSetup" rows="2"
                class="w-full px-3 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-blue-500 focus:border-blue-500"
                placeholder="Mô hình giá, chỉ báo kỹ thuật sử dụng..."></textarea>
            </div>

            <!-- Emotional State + Confidence -->
            <div class="grid grid-cols-2 gap-4">
              <div>
                <label class="block text-sm font-medium text-gray-700 mb-1">Trạng thái cảm xúc <sup class="text-pink-400 font-bold">6</sup></label>
                <select [(ngModel)]="journal.emotionalState"
                  class="w-full px-3 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-blue-500 focus:border-blue-500">
                  <option value="">-- Chọn --</option>
                  <option *ngFor="let e of emotions" [value]="e.value">{{ e.label }}</option>
                </select>
              </div>
              <div>
                <label class="block text-sm font-medium text-gray-700 mb-1">Mức độ tự tin (1-10)</label>
                <input [(ngModel)]="journal.confidenceLevel" type="number" min="1" max="10"
                  class="w-full px-3 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-blue-500 focus:border-blue-500">
              </div>
            </div>

            <!-- Glossary step 5 -->
            <div class="rounded-lg bg-gray-50 border border-gray-200 px-4 py-3 text-xs text-gray-500 space-y-1">
              <div><sup class="text-violet-400 font-bold">5</sup> <strong>Thiết lập kỹ thuật (Technical Setup):</strong> Mô tả các tín hiệu phân tích kỹ thuật đã dùng để ra quyết định: mô hình nến, đường MA, RSI, MACD, vùng hỗ trợ/kháng cự…</div>
              <div><sup class="text-pink-400 font-bold">6</sup> <strong>FOMO (Fear Of Missing Out):</strong> Tâm lý sợ bỏ lỡ — vào lệnh vì thấy giá tăng mạnh, không theo kế hoạch. Là một trong những nguyên nhân thua lỗ phổ biến nhất.</div>
            </div>

            <!-- Journal saved success -->
            <div *ngIf="journalSaved" class="bg-green-50 border border-green-200 rounded-lg p-4 text-center">
              <span class="text-green-600 font-semibold">&#10003; Nhật ký đã được lưu thành công!</span>
            </div>

            <div class="flex justify-center gap-4 mt-6">
              <button *ngIf="!journalSaved" (click)="saveJournal()"
                [disabled]="isSavingJournal || !hasJournalContent"
                class="bg-blue-600 hover:bg-blue-700 disabled:bg-gray-400 text-white px-6 py-2.5 rounded-lg font-medium transition-colors">
                <span *ngIf="!isSavingJournal">Lưu Nhật ký</span>
                <span *ngIf="isSavingJournal" class="flex items-center gap-2">
                  <span class="animate-spin inline-block w-4 h-4 border-2 border-white border-t-transparent rounded-full"></span>
                  Đang lưu...
                </span>
              </button>
              <button (click)="goToDashboard()"
                class="bg-green-600 hover:bg-green-700 text-white px-6 py-2.5 rounded-lg font-medium transition-colors">
                Hoàn thành
              </button>
            </div>
          </div>
        </div>
      </div>

      <!-- Navigation Buttons -->
      <div class="flex justify-between mt-6">
        <button *ngIf="currentStep > 0" (click)="prevStep()"
          class="flex items-center gap-2 px-5 py-2.5 border border-gray-300 rounded-lg text-gray-700 hover:bg-gray-50 font-medium transition-colors">
          &larr; Quay lại
        </button>
        <div *ngIf="currentStep === 0"></div>

        <button *ngIf="currentStep < steps.length - 1" (click)="nextStep()"
          [disabled]="!canProceed()"
          class="flex items-center gap-2 px-5 py-2.5 bg-blue-600 hover:bg-blue-700 disabled:bg-gray-400 text-white rounded-lg font-medium transition-colors">
          Tiếp tục &rarr;
        </button>
      </div>
    </div>
  `
})
export class TradeWizardComponent implements OnInit {
  private portfolioService = inject(PortfolioService);
  private riskService = inject(RiskService);
  private tradeService = inject(TradeService);
  private journalEntryService = inject(JournalEntryService);
  readonly emotions = JOURNAL_EMOTIONS;
  private tradePlanService = inject(TradePlanService);
  private notificationService = inject(NotificationService);
  private router = inject(Router);
  private route = inject(ActivatedRoute);

  /** Wizard luôn thực hiện MỘT kế hoạch đã có: không có planId thì chuyển sang trang Kế hoạch giao dịch. */
  planId: string | null = null;
  lotNumber: number | null = null;

  isBuyTrade = isBuyTrade;
  getTradeTypeDisplay = getTradeTypeDisplay;

  steps = ['Kế hoạch', 'Checklist', 'Xác nhận', 'Nhật ký'];
  currentStep = 0;

  // Step 1: tóm tắt kế hoạch (đọc từ server, không sửa ở đây) + số lượng
  portfolios: PortfolioSummary[] = [];
  loadingPlan = false;
  planLoaded = false;
  planLoadError = '';
  plan = {
    portfolioId: '',
    symbol: '',
    direction: 'Buy' as 'Buy' | 'Sell',
    entryPrice: 0,
    stopLoss: 0,
    takeProfit: 0
  };
  quantity = 0;

  // Step 2
  checklist: ChecklistItem[] = [
    { label: 'Đã xác định xu hướng thị trường chung', checked: false, critical: true },
    { label: 'Tín hiệu vào lệnh rõ ràng theo chiến lược', checked: false, critical: true },
    { label: 'Đã đặt Stop-Loss hợp lý', checked: false, critical: true },
    { label: 'Tỷ lệ R:R tối thiểu 1:2', checked: false, critical: true },
    { label: 'Khối lượng giao dịch trong giới hạn rủi ro', checked: false, critical: true },
    { label: 'Không bị ảnh hưởng bởi cảm xúc (FOMO, sợ hãi)', checked: false, critical: false },
    { label: 'Đã kiểm tra lịch sự kiện / tin tức quan trọng', checked: false, critical: false },
    { label: 'Thanh khoản đủ cho mã chứng khoán này', checked: false, critical: false },
  ];

  // Step 3
  createdTradeId: string | null = null;
  isRecording = false;

  // Step 4
  journal = {
    entryReason: '',
    marketContext: '',
    technicalSetup: '',
    emotionalState: '',
    confidenceLevel: null as number | null
  };
  journalSaved = false;
  isSavingJournal = false;

  ngOnInit(): void {
    this.loadPortfolios();
    this.applyQueryParams();
  }

  private applyQueryParams(): void {
    const params = this.route.snapshot.queryParams;
    this.planId = params['planId'] || null;
    this.lotNumber = params['lotNumber'] ? +params['lotNumber'] : null;

    if (!this.planId) {
      this.notificationService.info('Cần kế hoạch', 'Wizard thực hiện một kế hoạch đã lập. Chọn hoặc tạo kế hoạch trước.');
      this.router.navigate(['/trade-plan']);
      return;
    }

    this.loadingPlan = true;
    // Kế hoạch trên server là nguồn duy nhất; server tự chuyển trạng thái kế hoạch khi ghi lệnh (không còn gọi "đang chạy" lúc mở trang).
    this.tradePlanService.getById(this.planId).subscribe({
      next: (tp) => {
        this.loadingPlan = false;
        this.plan = {
          portfolioId: tp.portfolioId || '',
          symbol: tp.symbol,
          direction: tp.direction as 'Buy' | 'Sell',
          entryPrice: tp.entryPrice,
          stopLoss: tp.stopLoss,
          takeProfit: tp.target
        };
        this.quantity = tp.quantity;
        if (this.lotNumber) {
          const lot = tp.lots?.find(l => l.lotNumber === this.lotNumber);
          if (!lot) {
            this.planLoadError = `Kế hoạch không có lô ${this.lotNumber}.`;
            return;
          }
          this.quantity = lot.plannedQuantity;
          this.plan.entryPrice = lot.plannedPrice;
        }
        this.planLoaded = true;
      },
      error: () => {
        this.loadingPlan = false;
        this.planLoadError = 'Không thể tải kế hoạch.';
        this.notificationService.error('Lỗi', 'Không thể tải kế hoạch');
      }
    });
  }

  loadPortfolios(): void {
    this.portfolioService.getAll().subscribe({
      next: (data) => { this.portfolios = data; },
      error: () => { this.notificationService.error('Lỗi', 'Không thể tải danh sách danh mục'); }
    });
  }

  // --- Step 1 ---

  /** R:R của kế hoạch (|chốt lời − vào| ÷ |vào − cắt lỗ|); 0 khi thiếu giá. */
  get riskReward(): number {
    const { entryPrice, stopLoss, takeProfit } = this.plan;
    const risk = Math.abs(entryPrice - stopLoss);
    return entryPrice && stopLoss && takeProfit && risk > 0 ? Math.abs(takeProfit - entryPrice) / risk : 0;
  }

  get quantityError(): string {
    if (!this.planLoaded) return '';
    if (!(this.quantity > 0)) return 'Nhập số lượng lớn hơn 0';
    if (this.plan.direction === 'Buy' && this.quantity % 100 !== 0) return 'Lệnh MUA phải là lô chẵn (bội số của 100)';
    return '';
  }

  getPortfolioName(): string {
    const p = this.portfolios.find(p => p.id === this.plan.portfolioId);
    return p ? p.name : '';
  }

  // --- Step 2: Checklist ---

  isChecklistPassed(): boolean {
    return this.checklist.filter(i => i.critical).every(i => i.checked);
  }

  getCriticalRemaining(): number {
    return this.checklist.filter(i => i.critical && !i.checked).length;
  }

  getCheckedCount(): number {
    return this.checklist.filter(i => i.checked).length;
  }

  // --- Step 3: Record Trade ---

  canRecordTrade(): boolean {
    return this.planLoaded && !this.quantityError && !!(this.planId && this.plan.portfolioId && this.plan.symbol && this.plan.entryPrice);
  }

  recordTrade(): void {
    if (!this.canRecordTrade() || this.isRecording) return;
    this.isRecording = true;

    const request: CreateTradeRequest = {
      portfolioId: this.plan.portfolioId,
      symbol: this.plan.symbol.toUpperCase(),
      tradeType: this.plan.direction,
      quantity: this.quantity,
      price: this.plan.entryPrice,
      // fee/tax bỏ trống: server tự tính (cùng cách trade-create)
      tradeDate: new Date().toISOString(),
      // Một lời gọi: server ghi lệnh VÀ chuyển kế hoạch (lô nếu có); lỗi hiện ở nhánh error, không báo thành công
      planId: this.planId!,
      lotNumber: this.lotNumber || undefined
    };

    this.tradeService.create(request).subscribe({
      next: (result) => {
        this.createdTradeId = result.id;
        this.isRecording = false;
        this.notificationService.success('Thành công', `Giao dịch ${this.plan.symbol.toUpperCase()} đã được ghi nhận`);

        // Ghi stop-loss/target cho lệnh vừa tạo
        if (this.plan.stopLoss && this.plan.takeProfit && this.createdTradeId) {
          this.riskService.setStopLossTarget({
            tradeId: this.createdTradeId,
            portfolioId: this.plan.portfolioId,
            symbol: this.plan.symbol.toUpperCase(),
            entryPrice: this.plan.entryPrice,
            stopLossPrice: this.plan.stopLoss,
            targetPrice: this.plan.takeProfit
          }).subscribe();
        }
      },
      error: (err) => {
        this.isRecording = false;
        // ProblemDetails của server đặt lý do ở `detail`
        this.notificationService.error('Lỗi', err?.error?.detail || err?.error?.message || 'Không thể ghi giao dịch. Vui lòng thử lại.');
      }
    });
  }

  // --- Step 4: Journal ---

  /** Người dùng đã điền gì ở bước nhật ký chưa (nút Lưu chỉ bật khi có). */
  get hasJournalContent(): boolean {
    return this.buildJournal() !== null;
  }

  private buildJournal() {
    if (!this.createdTradeId) return null;
    return buildWizardJournalEntry({
      symbol: this.plan.symbol,
      portfolioId: this.plan.portfolioId,
      tradeId: this.createdTradeId,
      tradePlanId: this.planId,
      entryReason: this.journal.entryReason,
      marketContext: this.journal.marketContext,
      technicalSetup: this.journal.technicalSetup,
      emotionalState: this.journal.emotionalState,
      confidenceLevel: this.journal.confidenceLevel,
      now: new Date()
    });
  }

  saveJournal(onDone?: () => void): void {
    const request = this.buildJournal();
    if (!request) return;
    this.isSavingJournal = true;
    this.journalEntryService.create(request).subscribe({
      next: () => {
        this.journalSaved = true;
        this.isSavingJournal = false;
        this.notificationService.success('Thành công', 'Nhật ký đã được lưu');
        onDone?.();
      },
      error: () => {
        this.isSavingJournal = false;
        this.notificationService.error('Lỗi', 'Không thể lưu nhật ký. Vui lòng thử lại.');
      }
    });
  }

  goToDashboard(): void {
    // Chỉ hỏi khi người dùng ĐÃ điền gì đó mà chưa lưu; bỏ trống = không có nhật ký, không hỏi.
    if (this.createdTradeId && !this.journalSaved && this.hasJournalContent) {
      const save = confirm('Bạn chưa lưu nhật ký giao dịch. Bạn có muốn lưu trước khi rời không?');
      if (save) {
        this.saveJournal(() => this.router.navigate(['/dashboard']));
        return;
      }
    }
    this.router.navigate(['/dashboard']);
  }

  // --- Navigation ---

  canProceed(): boolean {
    switch (this.currentStep) {
      case 0: return this.planLoaded && !this.quantityError;
      case 1: return this.isChecklistPassed();
      case 2: return !!this.createdTradeId;
      default: return true;
    }
  }

  nextStep(): void {
    if (this.currentStep < this.steps.length - 1 && this.canProceed()) {
      this.currentStep++;
    }
  }

  prevStep(): void {
    if (this.currentStep > 0) {
      this.currentStep--;
    }
  }

  goToStep(step: number): void {
    if (step < this.currentStep) {
      this.currentStep = step;
    }
  }

  getStepCircleClass(index: number): string {
    if (index < this.currentStep) {
      return 'bg-green-500 text-white';
    }
    if (index === this.currentStep) {
      return 'bg-blue-600 text-white ring-4 ring-blue-100';
    }
    return 'bg-gray-200 text-gray-500';
  }
}
