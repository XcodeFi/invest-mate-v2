import { Component, OnInit, OnDestroy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterModule, Router, ActivatedRoute } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { Subject, Subscription } from 'rxjs';
import { debounceTime, distinctUntilChanged, switchMap, tap, filter } from 'rxjs/operators';
import { TradeService, CreateTradeRequest } from '../../../core/services/trade.service';
import { PortfolioService, PortfolioSummary } from '../../../core/services/portfolio.service';
import { FeeService, FeeCalculationRequest, FeeCalculationResponse } from '../../../core/services/fee.service';
import { TradePlanService, OpenExitPlan, OpenExitTarget } from '../../../core/services/trade-plan.service';
import { PnlService, PositionPnL, OverallPnLSummary } from '../../../core/services/pnl.service';
import { NotificationService } from '../../../core/services/notification.service';
import { MarketDataService, StockSearchResult } from '../../../core/services/market-data.service';
import { TradeType, isSellTrade } from '../../../shared/constants/trade-types';
import { VndCurrencyPipe } from '../../../shared/pipes/vnd-currency.pipe';
import { NumMaskDirective } from '../../../shared/directives/num-mask.directive';
import { UppercaseDirective } from '../../../shared/directives/uppercase.directive';
import { SymbolLinkDirective } from '../../../shared/directives/symbol-link.directive';

@Component({
  selector: 'app-trade-create',
  standalone: true,
  imports: [SymbolLinkDirective, CommonModule, RouterModule, FormsModule, VndCurrencyPipe, NumMaskDirective, UppercaseDirective],
  template: `
    <div class="min-h-screen bg-gray-50">
      <div class="bg-white shadow-sm border-b border-gray-200">
        <div class="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8">
          <div class="flex items-center py-6">
            <button routerLink="/trades" class="mr-4 text-gray-500 hover:text-gray-700">
              <svg class="w-6 h-6" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M15 19l-7-7 7-7"></path>
              </svg>
            </button>
            <div>
              <h1 class="text-3xl font-bold text-gray-900">Thêm Giao dịch Mới</h1>
              <p class="text-gray-600 mt-1">Tạo lệnh mua hoặc bán cổ phiếu</p>
            </div>
          </div>
        </div>
      </div>

      <div class="max-w-2xl mx-auto px-4 sm:px-6 lg:px-8 py-8">
        <div class="bg-white rounded-lg shadow-sm border border-gray-200 p-6">
          <form (ngSubmit)="onSubmit()" #tradeForm="ngForm">
            <!-- Sell Mismatch Alert Banner -->
            <div *ngIf="sellMismatchAlert" class="mb-6 bg-red-50 border border-red-300 rounded-lg p-4 flex items-start gap-3">
              <svg class="w-5 h-5 text-red-500 mt-0.5 shrink-0" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M12 9v2m0 4h.01m-6.938 4h13.856c1.54 0 2.502-1.667 1.732-2.5L13.732 4.5c-.77-.833-2.694-.833-3.464 0L3.34 16.5c-.77.833.192 2.5 1.732 2.5z"></path>
              </svg>
              <p class="text-sm text-red-700 font-medium">{{ sellMismatchAlert }}</p>
            </div>

            <div class="space-y-6">
              <!-- Portfolio Selection -->
              <div>
                <label for="portfolioId" class="block text-sm font-medium text-gray-700 mb-1">Danh mục <span class="text-red-500">*</span></label>
                <select id="portfolioId" name="portfolioId" [(ngModel)]="form.portfolioId" required
                  (ngModelChange)="loadPositionInfo(); updatePortfolioPositions()"
                  class="w-full px-4 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-blue-500 focus:border-transparent"
                  #portfolioInput="ngModel">
                  <option value="">-- Chọn danh mục --</option>
                  <option *ngFor="let p of portfolios" [value]="p.id">{{ p.name }} — {{ p.currentCapital | vndCurrency }}{{ matchingPortfolioIds.has(p.id) ? ' ✓ Có vị thế' : '' }}</option>
                </select>
                <p *ngIf="portfolioInput.invalid && portfolioInput.touched" class="mt-1 text-sm text-red-600">Vui lòng chọn danh mục</p>
              </div>

              <!-- Trade Type -->
              <div>
                <label class="block text-sm font-medium text-gray-700 mb-2">Loại giao dịch <span class="text-red-500">*</span></label>
                <div class="flex space-x-4">
                  <label class="flex-1 cursor-pointer">
                    <input type="radio" name="tradeType" [value]="TradeType.BUY" [(ngModel)]="form.tradeType" required class="sr-only" (change)="onFormChange(); validateQuantity(); updatePortfolioPositions(); loadExitPlans()" />
                    <div class="text-center py-3 px-4 rounded-lg border-2 transition-colors"
                      [class]="form.tradeType === TradeType.BUY ? 'border-green-500 bg-green-50 text-green-700' : 'border-gray-300 hover:border-gray-400'">
                      <span class="font-semibold text-lg">MUA</span>
                    </div>
                  </label>
                  <label class="flex-1 cursor-pointer">
                    <input type="radio" name="tradeType" [value]="TradeType.SELL" [(ngModel)]="form.tradeType" required class="sr-only" (change)="onFormChange(); validateQuantity(); updatePortfolioPositions(); loadExitPlans()" />
                    <div class="text-center py-3 px-4 rounded-lg border-2 transition-colors"
                      [class]="form.tradeType === TradeType.SELL ? 'border-red-500 bg-red-50 text-red-700' : 'border-gray-300 hover:border-gray-400'">
                      <span class="font-semibold text-lg">BÁN</span>
                    </div>
                  </label>
                </div>
              </div>

              <!-- Symbol with Autocomplete -->
              <div class="relative">
                <label for="symbol" class="block text-sm font-medium text-gray-700 mb-1">Mã chứng khoán <span class="text-red-500">*</span></label>
                <div class="relative">
                  <input type="text" id="symbol" name="symbol" [(ngModel)]="form.symbol" required appUppercase
                    class="w-full px-4 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-blue-500 focus:border-transparent"
                    placeholder="VD: VNM, VIC, FPT..."
                    (input)="onSymbolInput(); onFormChange()"
                    (focus)="onSymbolFocus()"
                    (blur)="onSymbolBlur()"
                    autocomplete="off"
                    #symbolInput="ngModel" />
                  <div *ngIf="isSearchingSymbol" class="absolute right-3 top-1/2 -translate-y-1/2">
                    <svg class="animate-spin h-4 w-4 text-gray-400" xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24">
                      <circle class="opacity-25" cx="12" cy="12" r="10" stroke="currentColor" stroke-width="4"></circle>
                      <path class="opacity-75" fill="currentColor" d="M4 12a8 8 0 018-8V0C5.373 0 0 5.373 0 12h4z"></path>
                    </svg>
                  </div>
                </div>
                <p *ngIf="symbolInput.invalid && symbolInput.touched" class="mt-1 text-sm text-red-600">Mã chứng khoán là bắt buộc</p>
                <!-- Autocomplete Dropdown -->
                <div *ngIf="showSymbolDropdown && filteredSymbols.length > 0"
                  class="absolute z-10 w-full mt-1 bg-white border border-gray-300 rounded-lg shadow-lg max-h-60 overflow-y-auto">
                  <div *ngFor="let s of filteredSymbols"
                    class="px-4 py-2 hover:bg-blue-50 cursor-pointer text-sm flex items-center"
                    (mousedown)="selectSymbol(s.symbol)">
                    <span class="font-semibold text-gray-900 min-w-[60px]" [appSymbolLink]="s.symbol">{{ s.symbol }}</span>
                    <span class="text-gray-500 ml-2 truncate">{{ s.companyName }}</span>
                    <span class="text-xs text-gray-400 ml-auto pl-2 shrink-0">{{ s.exchange }}</span>
                  </div>
                </div>
              </div>

              <!-- Position Chips (auto-suggest from portfolio) -->
              <div *ngIf="currentPortfolioPositions.length > 0" class="flex flex-wrap gap-2 -mt-3">
                <span class="text-xs text-gray-500 w-full">{{ form.tradeType === TradeType.SELL ? 'Cổ phiếu có thể bán:' : 'Cổ phiếu trong danh mục:' }}</span>
                <button *ngFor="let pos of currentPortfolioPositions" type="button"
                  (click)="selectPositionChip(pos.symbol)"
                  class="inline-flex items-center gap-1 px-3 py-1 rounded-full text-xs font-medium transition-colors"
                  [class]="form.symbol === pos.symbol
                    ? 'bg-blue-600 text-white'
                    : 'bg-gray-100 text-gray-700 hover:bg-blue-50 hover:text-blue-700 border border-gray-200'">
                  <span class="font-bold">{{ pos.symbol }}</span>
                  <span class="opacity-75">{{ pos.quantity | number:'1.0-0' }} CP</span>
                </button>
              </div>

              <!-- Position Info (when selling) -->
              <div *ngIf="positionLoading" class="bg-gray-50 rounded-lg p-3 text-sm text-gray-500 text-center">
                Đang tải thông tin vị thế...
              </div>
              <div *ngIf="positionInfo && positionInfo.quantity > 0" class="bg-gradient-to-r from-blue-50 to-indigo-50 rounded-lg p-4 border border-blue-100">
                <div class="flex items-center justify-between mb-2">
                  <span class="text-sm font-semibold text-blue-800">Thông tin vị thế {{ positionInfo.symbol }}</span>
                  <span class="text-xs px-2 py-0.5 rounded-full font-medium"
                    [class.bg-green-100]="positionInfo.unrealizedPnL >= 0" [class.text-green-700]="positionInfo.unrealizedPnL >= 0"
                    [class.bg-red-100]="positionInfo.unrealizedPnL < 0" [class.text-red-700]="positionInfo.unrealizedPnL < 0">
                    {{ positionInfo.unrealizedPnL >= 0 ? '+' : '' }}{{ positionInfo.unrealizedPnLPercent | number:'1.2-2' }}%
                  </span>
                </div>
                <div class="grid grid-cols-2 md:grid-cols-4 gap-3 text-sm">
                  <div>
                    <div class="text-xs text-gray-500">Đang nắm giữ</div>
                    <div class="font-bold text-blue-800">{{ positionInfo.quantity | number:'1.0-0' }} CP</div>
                  </div>
                  <div>
                    <div class="text-xs text-gray-500">Giá TB</div>
                    <div class="font-medium">{{ positionInfo.averageCost | number:'1.0-0' }}đ</div>
                  </div>
                  <div>
                    <div class="text-xs text-gray-500">Giá hiện tại</div>
                    <div class="font-medium">{{ positionInfo.currentPrice | number:'1.0-0' }}đ</div>
                  </div>
                  <div>
                    <div class="text-xs text-gray-500">Lãi/lỗ chưa hiện thực</div>
                    <div class="font-medium" [class.text-green-600]="positionInfo.unrealizedPnL >= 0" [class.text-red-600]="positionInfo.unrealizedPnL < 0">
                      {{ positionInfo.unrealizedPnL >= 0 ? '+' : '' }}{{ positionInfo.unrealizedPnL | vndCurrency }}
                    </div>
                  </div>
                </div>
                <div *ngIf="form.tradeType === TradeType.SELL" class="mt-2 flex gap-2">
                  <button type="button" (click)="form.quantity = positionInfo!.quantity; onFormChange()"
                    class="text-xs px-2 py-1 bg-blue-600 text-white rounded hover:bg-blue-700 transition-colors">
                    Bán toàn bộ ({{ positionInfo.quantity | number:'1.0-0' }})
                  </button>
                  <button type="button" (click)="form.quantity = Math.floor(positionInfo!.quantity / 2 / 100) * 100; onFormChange()"
                    class="text-xs px-2 py-1 border border-blue-300 text-blue-700 rounded hover:bg-blue-50 transition-colors">
                    Bán 50%
                  </button>
                </div>
              </div>
              <div *ngIf="positionInfo && positionInfo.quantity === 0 && form.tradeType === TradeType.SELL"
                class="bg-yellow-50 border border-yellow-200 rounded-lg p-3 text-sm text-yellow-700">
                Không có vị thế {{ form.symbol }} trong danh mục này
              </div>

              <!-- Kế hoạch của lệnh BÁN: bán là lần thoát của một kế hoạch Mua đang giữ -->
              <div *ngIf="needsExitPlanPicker && form.portfolioId && form.symbol" class="rounded-lg border border-gray-200 p-3 space-y-2" data-testid="exit-plan-picker">
                <label for="exitPlan" class="block text-sm font-medium text-gray-700">Kế hoạch của lệnh bán</label>
                <p *ngIf="exitPlansLoading" class="text-sm text-gray-500">Đang tải kế hoạch...</p>
                <p *ngIf="exitPlansError" class="text-sm text-amber-700">{{ exitPlansError }}</p>
                <p *ngIf="!exitPlansLoading && !exitPlansError && exitPlans.length === 0" class="text-sm text-gray-500">
                  Không có kế hoạch Mua nào đang giữ {{ form.symbol }} trong danh mục này — lệnh bán sẽ không gắn kế hoạch.
                </p>
                <select *ngIf="exitPlans.length > 0" id="exitPlan" name="exitPlan" [ngModel]="exitPlanId" (ngModelChange)="selectExitPlan($event)"
                  class="w-full px-3 py-2 border border-gray-300 rounded-lg text-sm focus:ring-2 focus:ring-blue-500">
                  <option [ngValue]="null">Không gắn kế hoạch</option>
                  <!-- Phần phân biệt các kế hoạch (còn N CP) đứng đầu: ô chọn đóng ở 400px bị cắt đuôi; đủ chuỗi nằm trong title -->
                  <ng-container *ngFor="let p of exitPlans">
                    <ng-container *ngIf="'còn ' + (p.openQuantity | number:'1.0-0') + ' CP · mua ' + (p.entryPrice | number:'1.0-0') + 'đ · ' + (p.createdAt | date:'dd/MM/yy') as label">
                      <option [ngValue]="p.planId" [title]="label">{{ label }}</option>
                    </ng-container>
                  </ng-container>
                </select>
                <div *ngIf="availableExitTargets.length > 0">
                  <label for="exitLevel" class="block text-sm font-medium text-gray-700 mb-1">Mốc chốt lời</label>
                  <select id="exitLevel" name="exitLevel" [(ngModel)]="exitLevel"
                    class="w-full px-3 py-2 border border-gray-300 rounded-lg text-sm focus:ring-2 focus:ring-blue-500">
                    <option [ngValue]="null">Không theo mốc nào</option>
                    <option *ngFor="let t of availableExitTargets" [ngValue]="t.level">
                      Mốc {{ t.level }}{{ t.label ? ' · ' + t.label : '' }} · {{ t.price | number:'1.0-0' }}đ
                    </option>
                  </select>
                  <p class="mt-1 text-xs text-gray-500">Mỗi mốc chỉ dùng được một lần.</p>
                </div>
              </div>

              <!-- Trade Date -->
              <div>
                <label for="tradeDate" class="block text-sm font-medium text-gray-700 mb-1">Ngày giao dịch</label>
                <input type="datetime-local" id="tradeDate" name="tradeDate" [(ngModel)]="form.tradeDate"
                  class="w-full px-4 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-blue-500 focus:border-transparent" />
                <p class="mt-1 text-xs text-gray-500">Mặc định là ngày giờ hiện tại nếu để trống</p>
              </div>

              <!-- Quantity & Price -->
              <div class="grid grid-cols-2 gap-4">
                <div>
                  <label for="quantity" class="block text-sm font-medium text-gray-700 mb-1">Số lượng <span class="text-red-500">*</span></label>
                  <input type="text" inputmode="numeric" appNumMask id="quantity" name="quantity" [(ngModel)]="form.quantity" required min="100" step="100"
                    class="w-full px-4 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-blue-500 focus:border-transparent"
                    placeholder="100" (input)="onFormChange()" #qtyInput="ngModel" />
                  <p *ngIf="qtyInput.invalid && qtyInput.touched" class="mt-1 text-sm text-red-600">Tối thiểu 100, bước nhảy 100</p>
                  <p *ngIf="quantityError" class="mt-1 text-sm text-red-600 font-medium">{{ quantityError }}</p>
                  <p *ngIf="settlementWarning" class="mt-1 text-sm text-amber-700">{{ settlementWarning }}</p>
                </div>
                <div>
                  <label for="price" class="block text-sm font-medium text-gray-700 mb-1">Giá <span class="text-red-500">*</span></label>
                  <input type="text" inputmode="numeric" appNumMask id="price" name="price" [(ngModel)]="form.price" required min="0.01" step="0.01"
                    class="w-full px-4 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-blue-500 focus:border-transparent"
                    placeholder="0.00" (input)="onFormChange()" #priceInput="ngModel" />
                  <p *ngIf="priceInput.invalid && priceInput.touched" class="mt-1 text-sm text-red-600">Phải lớn hơn 0</p>
                </div>
              </div>

              <!-- Fee & Tax (Auto-calculated) -->
              <div class="grid grid-cols-2 gap-4">
                <div>
                  <label class="block text-sm font-medium text-gray-700 mb-1">Phí giao dịch</label>
                  <div class="w-full px-4 py-2 border border-gray-300 rounded-lg bg-gray-50 text-gray-700">
                    {{ isCalculatingFees ? 'Đang tính...' : (feeCalculation ? (feeCalculation.totalFees | vndCurrency) : '0 VND') }}
                  </div>
                </div>
                <div>
                  <label class="block text-sm font-medium text-gray-700 mb-1">Thuế</label>
                  <div class="w-full px-4 py-2 border border-gray-300 rounded-lg bg-gray-50 text-gray-700">
                    {{ isCalculatingFees ? 'Đang tính...' : (feeCalculation ? (feeCalculation.breakdown.tax | vndCurrency) : '0 VND') }}
                  </div>
                </div>
              </div>

              <!-- Order Summary -->
              <div *ngIf="form.quantity > 0 && form.price > 0" class="bg-gray-50 rounded-lg p-4">
                <h4 class="text-sm font-medium text-gray-700 mb-2">Tóm tắt lệnh</h4>
                <div class="space-y-1 text-sm">
                  <div class="flex justify-between"><span class="text-gray-600">Giá trị giao dịch:</span><span class="font-medium">{{ form.quantity * form.price | vndCurrency }}</span></div>
                  <div *ngIf="feeCalculation" class="space-y-1">
                    <div class="flex justify-between"><span class="text-gray-600">Phí giao dịch:</span><span>{{ feeCalculation.breakdown.transactionFee | vndCurrency }}</span></div>
                    <div class="flex justify-between"><span class="text-gray-600">VAT:</span><span>{{ feeCalculation.breakdown.vat | vndCurrency }}</span></div>
                    <div class="flex justify-between"><span class="text-gray-600">Thuế thu nhập:</span><span>{{ feeCalculation.breakdown.tax | vndCurrency }}</span></div>
                  </div>
                  <div *ngIf="!feeCalculation && !isCalculatingFees" class="text-yellow-600 text-xs">Không thể tính phí - vui lòng kiểm tra thông tin</div>
                  <hr class="my-1" />
                  <div class="flex justify-between font-bold"><span>Tổng chi phí:</span><span>{{ feeCalculation ? (form.quantity * form.price + feeCalculation.totalFees | vndCurrency) : (form.quantity * form.price | vndCurrency) }}</span></div>
                </div>
              </div>

              <div class="flex justify-end space-x-3 pt-4 border-t border-gray-200">
                <button type="button" routerLink="/trades" class="px-6 py-2 border border-gray-300 rounded-lg text-gray-700 hover:bg-gray-50 font-medium">
                  Hủy
                </button>
                <button type="submit" [disabled]="tradeForm.invalid || isSubmitting || !!quantityError || isSellMismatch"
                  class="px-6 py-2 rounded-lg font-medium text-white disabled:opacity-50 disabled:cursor-not-allowed"
                  [class]="form.tradeType === TradeType.SELL ? 'bg-red-600 hover:bg-red-700' : 'bg-green-600 hover:bg-green-700'">
                  {{ isSubmitting ? 'Đang xử lý...' : (form.tradeType === TradeType.SELL ? 'Đặt lệnh BÁN' : 'Đặt lệnh MUA') }}
                </button>
              </div>
            </div>
          </form>
        </div>
      </div>
    </div>
  `,
  styles: []
})
export class TradeCreateComponent implements OnInit, OnDestroy {
  portfolios: PortfolioSummary[] = [];
  form: CreateTradeRequest = {
    portfolioId: '',
    symbol: '',
    tradeType: TradeType.BUY,
    quantity: 0,
    price: 0,
    fee: 0,
    tax: 0,
    tradeDate: ''
  };
  isSubmitting = false;
  isCalculatingFees = false;
  feeCalculation: FeeCalculationResponse | null = null;

  // Symbol autocomplete
  filteredSymbols: StockSearchResult[] = [];
  showSymbolDropdown = false;
  isSearchingSymbol = false;
  private symbolSearch$ = new Subject<string>();
  private searchSub!: Subscription;

  planId: string | null = null;
  lotNumber: number | null = null;
  /** Hướng của kế hoạch từ URL: kế hoạch BÁN thì gắn thẳng; lệnh BÁN còn lại chọn kế hoạch Mua đang giữ ở danh sách bên dưới (E1b). */
  planDirection: string | null = null;

  // Lệnh BÁN vào kế hoạch Mua = lần thoát của kế hoạch (server kiểm số đang giữ).
  exitPlans: OpenExitPlan[] = [];
  exitPlanId: string | null = null;
  exitLevel: number | null = null;
  exitPlansLoading = false;
  exitPlansError = '';
  private exitPlansToken = 0;

  // Position info for sell validation
  positionInfo: PositionPnL | null = null;
  positionLoading = false;
  quantityError = '';

  /**
   * Cảnh báo mềm, KHÔNG chặn lưu: form này ghi lệnh ĐÃ KHỚP, có thể đã dùng dịch vụ
   * ứng trước tiền bán. Tách khỏi quantityError vì chuỗi đó khoá nút submit.
   */
  settlementWarning = '';

  // Bidirectional auto-suggest
  portfolioSymbolsMap = new Map<string, PositionPnL[]>();
  symbolPortfoliosMap = new Map<string, string[]>();
  currentPortfolioPositions: PositionPnL[] = [];
  matchingPortfolioIds = new Set<string>();
  sellMismatchAlert = '';
  isSellMismatch = false;

  constructor(
    private tradeService: TradeService,
    private portfolioService: PortfolioService,
    private feeService: FeeService,
    private pnlService: PnlService,
    private tradePlanService: TradePlanService,
    private notificationService: NotificationService,
    private marketDataService: MarketDataService,
    private router: Router,
    private route: ActivatedRoute
  ) {}

  // Trade type enum
  TradeType = TradeType;
  Math = Math;

  ngOnInit(): void {
    this.portfolioService.getAll().subscribe({
      next: (data) => this.portfolios = data,
      error: () => this.notificationService.error('Lỗi', 'Không thể tải danh sách danh mục')
    });

    // Load PnL summary for bidirectional auto-suggest
    this.pnlService.getSummary().subscribe({
      next: (summary) => this.buildPortfolioSymbolMaps(summary),
      error: () => {} // Non-critical, auto-suggest just won't work
    });

    // Setup symbol search with debounce
    this.searchSub = this.symbolSearch$.pipe(
      debounceTime(300),
      distinctUntilChanged(),
      filter(keyword => keyword.length >= 1),
      tap(() => this.isSearchingSymbol = true),
      switchMap(keyword => this.marketDataService.searchStocks(keyword))
    ).subscribe({
      next: (results) => {
        this.filteredSymbols = results.slice(0, 15);
        this.showSymbolDropdown = this.filteredSymbols.length > 0;
        this.isSearchingSymbol = false;
      },
      error: () => {
        this.filteredSymbols = [];
        this.isSearchingSymbol = false;
      }
    });

    // Set default trade date to now
    const now = new Date();
    now.setMinutes(now.getMinutes() - now.getTimezoneOffset());
    this.form.tradeDate = now.toISOString().slice(0, 16);

    // Auto-fill from query params (from Trade Plan page)
    const params = this.route.snapshot.queryParams;
    this.planId = params['planId'] || null;
    this.lotNumber = params['lotNumber'] ? +params['lotNumber'] : null;
    this.planDirection = params['planDirection'] || null;
    if (params['symbol']) this.form.symbol = params['symbol'];
    if (params['direction']) this.form.tradeType = isSellTrade(params['direction']) ? TradeType.SELL : TradeType.BUY;
    if (params['price']) this.form.price = +params['price'];
    if (params['quantity']) this.form.quantity = +params['quantity'];
    if (params['portfolioId']) this.form.portfolioId = params['portfolioId'];
    if (this.form.symbol && this.form.price && this.form.quantity) {
      this.calculateFees();
    }
    // Load position info when symbol + portfolio are pre-filled
    if (this.form.symbol && this.form.portfolioId) {
      this.loadPositionInfo();
    }
  }

  ngOnDestroy(): void {
    this.searchSub?.unsubscribe();
  }

  onSymbolInput(): void {
    const value = this.form.symbol; // already uppercased by appUppercase directive
    if (value && value.length > 0) {
      this.symbolSearch$.next(value);
    } else {
      this.filteredSymbols = [];
      this.showSymbolDropdown = false;
      this.isSearchingSymbol = false;
    }
  }

  onSymbolFocus(): void {
    if (this.form.symbol && this.filteredSymbols.length > 0) {
      this.showSymbolDropdown = true;
    } else if (this.form.symbol) {
      this.symbolSearch$.next(this.form.symbol.toUpperCase());
    }
  }

  selectSymbol(symbol: string): void {
    this.form.symbol = symbol;
    this.filteredSymbols = [];
    this.showSymbolDropdown = false;
    this.updateMatchingPortfolioIds();
    this.autoSuggestPortfolio();
    this.checkSellMismatch();
    this.onFormChange();
    this.loadPositionInfo();
  }

  onSymbolBlur(): void {
    this.hideDropdownDelayed();
    // Trigger auto-suggest and mismatch check when user types symbol directly
    setTimeout(() => {
      if (this.form.symbol) {
        const portfolioBefore = this.form.portfolioId;
        this.updateMatchingPortfolioIds();
        this.autoSuggestPortfolio();
        this.checkSellMismatch();
        // Gõ tay đổi mã: tải lại thông tin vị thế và danh sách kế hoạch của mã mới (nếu danh mục vừa được gợi ý thì đã tải rồi).
        if (this.form.portfolioId === portfolioBefore) this.loadPositionInfo();
      }
    }, 250);
  }

  hideDropdownDelayed(): void {
    setTimeout(() => this.showSymbolDropdown = false, 200);
  }

  calculateFees(): void {
    if (!this.form.symbol || this.form.quantity <= 0 || this.form.price <= 0) {
      this.feeCalculation = null;
      return;
    }

    this.isCalculatingFees = true;
    const request: FeeCalculationRequest = {
      symbol: this.form.symbol.toUpperCase(),
      tradeType: this.form.tradeType,
      quantity: this.form.quantity,
      price: this.form.price
    };

    this.feeService.calculateFees(request).subscribe({
      next: (response) => {
        this.feeCalculation = response;
        this.isCalculatingFees = false;
      },
      error: (err) => {
        console.error('Fee calculation error:', err);
        this.feeCalculation = null;
        this.isCalculatingFees = false;
        // Don't show error notification for fee calculation failures
      }
    });
  }

  onFormChange(): void {
    // Trigger fee calculation when form changes
    setTimeout(() => this.calculateFees(), 300); // Simple debounce
    this.validateQuantity();
  }

  /** Lệnh BÁN cần chọn kế hoạch Mua (không phải kế hoạch BÁN từ URL, vốn đã biết planId). */
  get needsExitPlanPicker(): boolean {
    return this.form.tradeType === TradeType.SELL && this.planDirection?.toLowerCase() !== 'sell';
  }

  get selectedExitPlan(): OpenExitPlan | null {
    return this.exitPlans.find(p => p.planId === this.exitPlanId) ?? null;
  }

  /** Mốc chốt lời của kế hoạch đã chọn mà chưa kích hoạt (mỗi mốc chỉ dùng một lần). */
  get availableExitTargets(): OpenExitTarget[] {
    return (this.selectedExitPlan?.exitTargets ?? []).filter(t => !t.isTriggered);
  }

  selectExitPlan(planId: string | null): void {
    this.exitPlanId = planId || null;
    this.exitLevel = null;
  }

  loadExitPlans(): void {
    const token = ++this.exitPlansToken;
    this.exitPlans = [];
    this.exitPlanId = null;
    this.exitLevel = null;
    this.exitPlansError = '';
    this.exitPlansLoading = false;
    if (!this.needsExitPlanPicker || !this.form.portfolioId || !this.form.symbol) return;

    this.exitPlansLoading = true;
    this.tradePlanService.getOpenForExit(this.form.portfolioId, this.form.symbol.toUpperCase()).subscribe({
      next: (plans) => {
        if (token !== this.exitPlansToken) return;   // mã/danh mục đã đổi trong lúc tải
        this.exitPlansLoading = false;
        this.exitPlans = plans;
        // Chỉ chọn sẵn khi đúng một kế hoạch: nhiều hơn thì đoán sai là gắn nhầm lần thoát.
        if (plans.length === 1) this.exitPlanId = plans[0].planId;
      },
      error: () => {
        if (token !== this.exitPlansToken) return;
        this.exitPlansLoading = false;
        this.exitPlansError = 'Không tải được danh sách kế hoạch — lệnh bán sẽ không gắn kế hoạch nào.';
      }
    });
  }

  loadPositionInfo(): void {
    this.loadExitPlans();
    if (!this.form.portfolioId || !this.form.symbol) {
      this.positionInfo = null;
      return;
    }
    this.positionLoading = true;
    this.pnlService.getPositionPnL(this.form.portfolioId, this.form.symbol.toUpperCase()).subscribe({
      next: (pos) => {
        this.positionInfo = pos;
        this.positionLoading = false;
        this.validateQuantity();
      },
      error: () => {
        this.positionInfo = null;
        this.positionLoading = false;
      }
    });
  }

  validateQuantity(): void {
    this.quantityError = '';
    this.settlementWarning = '';
    if (this.form.tradeType === TradeType.BUY && this.form.quantity > 0) {
      if (this.form.quantity % 100 !== 0) {
        this.quantityError = 'Lệnh MUA phải là lô chẵn (bội số của 100)';
      } else if (this.form.price > 0) {
        const tradeValue = this.form.quantity * this.form.price;
        const portfolio = this.portfolios.find(p => p.id === this.form.portfolioId);
        if (portfolio) {
          const remainingCash = portfolio.currentCapital - portfolio.totalInvested + portfolio.totalSold;
          if (tradeValue > remainingCash) {
            this.quantityError = `Giá trị lệnh (${tradeValue.toLocaleString('vi-VN')}đ) vượt quá tiền còn lại của danh mục (${remainingCash.toLocaleString('vi-VN')}đ)`;
          } else {
            // Trong tổng tiền nhưng vượt phần ĐÃ VỀ (T+2) → chỉ nhắc, vẫn cho lưu.
            const settledCash = remainingCash - (portfolio.pendingSettlementCash || 0);
            if (tradeValue > settledCash) {
              const shortfall = tradeValue - settledCash;
              this.settlementWarning =
                `Vượt tiền đã về ${shortfall.toLocaleString('vi-VN')}đ — cần ứng trước tiền bán.`;
            }
          }
        }
      }
    }
    if (this.form.tradeType === TradeType.SELL && this.positionInfo && this.form.quantity > 0) {
      if (this.form.quantity > this.positionInfo.quantity) {
        this.quantityError = `Vượt quá số lượng đang nắm giữ (${this.positionInfo.quantity.toLocaleString('vi-VN')} CP)`;
      }
    }
  }

  // --- Bidirectional auto-suggest ---

  buildPortfolioSymbolMaps(summary: OverallPnLSummary): void {
    this.portfolioSymbolsMap.clear();
    this.symbolPortfoliosMap.clear();
    for (const portfolio of summary.portfolios) {
      this.portfolioSymbolsMap.set(portfolio.portfolioId, portfolio.positions);
      for (const pos of portfolio.positions) {
        const ids = this.symbolPortfoliosMap.get(pos.symbol) || [];
        ids.push(portfolio.portfolioId);
        this.symbolPortfoliosMap.set(pos.symbol, ids);
      }
    }
    // Refresh chips if portfolio already selected (e.g. from query params)
    if (this.form.portfolioId) {
      this.updatePortfolioPositions();
    }
  }

  updatePortfolioPositions(): void {
    if (!this.form.portfolioId) {
      this.currentPortfolioPositions = [];
      return;
    }
    const positions = this.portfolioSymbolsMap.get(this.form.portfolioId) || [];
    if (this.form.tradeType === TradeType.SELL) {
      this.currentPortfolioPositions = positions.filter(p => p.quantity > 0);
    } else {
      this.currentPortfolioPositions = positions;
    }
    this.checkSellMismatch();
  }

  autoSuggestPortfolio(): void {
    if (this.form.portfolioId || !this.form.symbol) return;
    const matchingIds = this.symbolPortfoliosMap.get(this.form.symbol.toUpperCase()) || [];
    if (matchingIds.length === 1) {
      this.form.portfolioId = matchingIds[0];
      this.updatePortfolioPositions();
      this.loadPositionInfo();
    }
  }

  getMatchingPortfolioIds(): string[] {
    if (!this.form.symbol) return [];
    return this.symbolPortfoliosMap.get(this.form.symbol.toUpperCase()) || [];
  }

  private updateMatchingPortfolioIds(): void {
    const ids = this.getMatchingPortfolioIds();
    this.matchingPortfolioIds = new Set(ids);
  }

  checkSellMismatch(): void {
    this.sellMismatchAlert = '';
    this.isSellMismatch = false;
    if (this.form.tradeType !== TradeType.SELL || !this.form.portfolioId || !this.form.symbol) return;

    const positions = this.portfolioSymbolsMap.get(this.form.portfolioId) || [];
    const pos = positions.find(p => p.symbol === this.form.symbol.toUpperCase());
    if (!pos || pos.quantity === 0) {
      const portfolio = this.portfolios.find(p => p.id === this.form.portfolioId);
      const portfolioName = portfolio?.name || this.form.portfolioId;
      this.sellMismatchAlert = `Không thể bán — ${this.form.symbol.toUpperCase()} không có vị thế trong danh mục "${portfolioName}". Vui lòng chọn đúng danh mục hoặc mã chứng khoán.`;
      this.isSellMismatch = true;
    }
  }

  selectPositionChip(symbol: string): void {
    this.form.symbol = symbol;
    this.filteredSymbols = [];
    this.showSymbolDropdown = false;
    this.updateMatchingPortfolioIds();
    this.checkSellMismatch();
    this.onFormChange();
    this.loadPositionInfo();
  }

  onSubmit(): void {
    if (this.isSubmitting) return;

    if (!this.feeCalculation) {
      this.notificationService.error('Lỗi', 'Không thể tính phí giao dịch. Vui lòng kiểm tra thông tin và thử lại.');
      return;
    }

    this.isSubmitting = true;

    // BÁN kèm kế hoạch BÁN từ URL: gắn thẳng. BÁN còn lại: chỉ gắn kế hoạch Mua người dùng chọn (hoặc đúng một kế hoạch được chọn sẵn);
    // không chọn thì lệnh không gắn kế hoạch. Số đang giữ do server kiểm lại.
    const planIdToSend = this.needsExitPlanPicker ? this.exitPlanId : this.planId;
    const exitLevelToSend = this.needsExitPlanPicker && planIdToSend ? this.exitLevel : null;

    const payload: CreateTradeRequest = {
      portfolioId: this.form.portfolioId,
      symbol: this.form.symbol.toUpperCase(),
      tradeType: this.form.tradeType,
      quantity: this.form.quantity,
      price: this.form.price,
      // Fee = broker cost only (phí giao dịch + VAT). Thuế TNCN lưu riêng ở `tax`; consumers trừ
      // `- Fee - Tax`, nên KHÔNG gộp tax vào fee (dùng totalFees sẽ trừ thuế 2 lần). Xem ADR-0006.
      fee: this.feeCalculation.breakdown.transactionFee + this.feeCalculation.breakdown.vat,
      tax: this.feeCalculation.breakdown.tax,
      tradeDate: this.form.tradeDate || undefined,
      // Một lời gọi: server ghi lệnh VÀ chuyển kế hoạch (hoặc từ chối, không ghi gì). Không còn lời gọi nối tiếp bỏ qua lỗi.
      planId: planIdToSend || undefined,
      lotNumber: planIdToSend && this.lotNumber && !this.needsExitPlanPicker ? this.lotNumber : undefined,
      exitLevel: exitLevelToSend ?? undefined
    };

    this.tradeService.create(payload).subscribe({
      next: (result) => {
        this.notificationService.success('Thành công', `Lệnh ${this.form.tradeType === TradeType.BUY ? 'MUA' : 'BÁN'} ${this.form.symbol.toUpperCase()} đã được tạo`);
        this.router.navigate(['/trades']);
      },
      error: (err) => {
        this.isSubmitting = false;
        this.notificationService.error('Lỗi', err.error?.detail || err.error?.message || 'Không thể tạo giao dịch');
      }
    });
  }

}