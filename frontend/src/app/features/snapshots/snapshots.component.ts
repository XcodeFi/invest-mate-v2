import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterModule } from '@angular/router';
import { SnapshotService, Snapshot, SnapshotComparison } from '../../core/services/snapshot.service';
import { PortfolioService, PortfolioSummary } from '../../core/services/portfolio.service';
import { NotificationService } from '../../core/services/notification.service';
import { VndCurrencyPipe } from '../../shared/pipes/vnd-currency.pipe';
import { SymbolLinkDirective } from '../../shared/directives/symbol-link.directive';

@Component({
  selector: 'app-snapshots',
  standalone: true,
  imports: [SymbolLinkDirective, CommonModule, FormsModule, RouterModule, VndCurrencyPipe],
  template: `
    <div class="container mx-auto px-4 py-6">
      <h1 class="text-2xl font-bold text-gray-800 mb-6">Lịch sử & Time Travel</h1>

      <!-- Portfolio Selector -->
      <div class="bg-white rounded-lg shadow p-4 mb-6">
        <div class="flex flex-wrap items-center gap-4">
          <label class="text-sm font-medium text-gray-700">Danh mục:</label>
          <select
            [(ngModel)]="selectedPortfolioId"
            (ngModelChange)="onPortfolioChange()"
            class="px-4 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-blue-500 min-w-[200px]">
            <option value="">-- Chọn danh mục --</option>
            <option *ngFor="let p of portfolios" [value]="p.id">{{ p.name }}</option>
          </select>
          <button
            *ngIf="selectedPortfolioId"
            (click)="takeSnapshot()"
            [disabled]="takingSnapshot"
            class="bg-green-600 hover:bg-green-700 text-white px-4 py-2 rounded-lg font-medium transition-colors disabled:opacity-50 ml-auto">
            {{ takingSnapshot ? 'Đang chụp...' : '📸 Chụp Snapshot' }}
          </button>
        </div>
      </div>

      <p *ngIf="selectedPortfolioId" class="mb-4 text-sm text-gray-600" data-testid="equity-link-row">
        <a [routerLink]="['/analytics']" [queryParams]="{ portfolioId: selectedPortfolioId, tab: 'equity' }" class="text-blue-600 hover:underline" data-testid="equity-link">Xem diễn biến theo thời gian ở Phân tích → Equity Curve</a>
      </p>

      <!-- Tab Navigation -->
      <div *ngIf="selectedPortfolioId" class="bg-white rounded-lg shadow mb-6">
        <div class="border-b border-gray-200 overflow-x-auto scrollbar-hide">
          <nav class="flex -mb-px min-w-max">
            <button
              (click)="activeTab = 'lookup'"
              [ngClass]="activeTab === 'lookup' ? 'border-blue-500 text-blue-600' : 'border-transparent text-gray-500 hover:text-gray-700'"
              class="px-6 py-3 border-b-2 font-medium text-sm transition-colors">
              🔍 Tra cứu ngày
            </button>
            <button
              (click)="activeTab = 'compare'"
              [ngClass]="activeTab === 'compare' ? 'border-blue-500 text-blue-600' : 'border-transparent text-gray-500 hover:text-gray-700'"
              class="px-6 py-3 border-b-2 font-medium text-sm transition-colors">
              ⚖️ So sánh
            </button>
          </nav>
        </div>

        <!-- Lookup Tab -->
        <div *ngIf="activeTab === 'lookup'" class="p-6">
          <div class="flex gap-3 mb-6">
            <input
              type="date"
              [(ngModel)]="lookupDate"
              class="px-4 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-blue-500">
            <button
              (click)="lookupSnapshot()"
              [disabled]="loadingLookup"
              class="bg-blue-600 hover:bg-blue-700 text-white px-6 py-2 rounded-lg font-medium transition-colors disabled:opacity-50">
              {{ loadingLookup ? 'Đang tải...' : 'Tra cứu' }}
            </button>
          </div>

          <div *ngIf="lookupSnapshot_result" class="space-y-6">
            <!-- Snapshot Overview -->
            <div class="grid grid-cols-1 sm:grid-cols-2 md:grid-cols-4 gap-4">
              <div class="border rounded-lg p-4">
                <div class="text-xs text-gray-500">Tổng giá trị</div>
                <div class="text-xl font-bold">{{ lookupSnapshot_result.totalValue | vndCurrency }}</div>
              </div>
              <div class="border rounded-lg p-4">
                <div class="text-xs text-gray-500">Tiền mặt</div>
                <div class="text-xl font-bold">{{ lookupSnapshot_result.cashBalance | vndCurrency }}</div>
              </div>
              <div class="border rounded-lg p-4">
                <div class="text-xs text-gray-500">Unrealized P&L</div>
                <div class="text-xl font-bold" [ngClass]="lookupSnapshot_result.unrealizedPnL >= 0 ? 'text-green-600' : 'text-red-600'">
                  {{ lookupSnapshot_result.unrealizedPnL | vndCurrency }}
                </div>
              </div>
              <div class="border rounded-lg p-4">
                <div class="text-xs text-gray-500">Realized P&L</div>
                <div class="text-xl font-bold" [ngClass]="lookupSnapshot_result.realizedPnL >= 0 ? 'text-green-600' : 'text-red-600'">
                  {{ lookupSnapshot_result.realizedPnL | vndCurrency }}
                </div>
              </div>
            </div>

            <!-- Positions Table -->
            <div *ngIf="lookupSnapshot_result.positions.length > 0">
              <h3 class="text-md font-semibold text-gray-700 mb-3">Danh sách vị thế</h3>
              <div class="overflow-x-auto hidden md:block">
                <table class="min-w-full table-auto">
                  <thead>
                    <tr class="bg-gray-50 border-b">
                      <th class="px-4 py-3 text-left text-xs font-medium text-gray-500 uppercase">Mã CP</th>
                      <th class="px-4 py-3 text-right text-xs font-medium text-gray-500 uppercase">SL</th>
                      <th class="px-4 py-3 text-right text-xs font-medium text-gray-500 uppercase">Giá TB</th>
                      <th class="px-4 py-3 text-right text-xs font-medium text-gray-500 uppercase">Giá TT</th>
                      <th class="px-4 py-3 text-right text-xs font-medium text-gray-500 uppercase">GT thị trường</th>
                      <th class="px-4 py-3 text-right text-xs font-medium text-gray-500 uppercase">Lãi/Lỗ</th>
                      <th class="px-4 py-3 text-right text-xs font-medium text-gray-500 uppercase">Tỷ trọng</th>
                    </tr>
                  </thead>
                  <tbody>
                    <tr *ngFor="let pos of lookupSnapshot_result.positions" class="border-b hover:bg-gray-50">
                      <td class="px-4 py-3 text-sm font-bold" [appSymbolLink]="pos.symbol">{{ pos.symbol }}</td>
                      <td class="px-4 py-3 text-sm text-right">{{ pos.quantity | number }}</td>
                      <td class="px-4 py-3 text-sm text-right">{{ pos.averageCost | vndCurrency }}</td>
                      <td class="px-4 py-3 text-sm text-right">{{ pos.marketPrice | vndCurrency }}</td>
                      <td class="px-4 py-3 text-sm text-right font-semibold">{{ pos.marketValue | vndCurrency }}</td>
                      <td class="px-4 py-3 text-sm text-right font-medium" [ngClass]="pos.unrealizedPnL >= 0 ? 'text-green-600' : 'text-red-600'">
                        {{ pos.unrealizedPnL | vndCurrency }}
                      </td>
                      <td class="px-4 py-3 text-sm text-right">{{ pos.weight.toFixed(1) }}%</td>
                    </tr>
                  </tbody>
                </table>
              </div>
              <!-- Mobile cards for Positions Lookup -->
              <div class="md:hidden divide-y divide-gray-200">
                <div *ngFor="let pos of lookupSnapshot_result.positions" class="p-4 space-y-2">
                  <div class="flex items-center justify-between">
                    <span class="font-bold text-gray-800" [appSymbolLink]="pos.symbol">{{ pos.symbol }}</span>
                    <span class="font-medium" [ngClass]="pos.unrealizedPnL >= 0 ? 'text-green-600' : 'text-red-600'">{{ pos.unrealizedPnL | vndCurrency }}</span>
                  </div>
                  <div class="grid grid-cols-2 gap-x-4 gap-y-1 text-sm">
                    <div><span class="text-gray-500">SL:</span> <span class="font-medium">{{ pos.quantity | number }}</span></div>
                    <div><span class="text-gray-500">Giá TB:</span> <span class="font-medium">{{ pos.averageCost | vndCurrency }}</span></div>
                    <div><span class="text-gray-500">GT thị trường:</span> <span class="font-medium">{{ pos.marketValue | vndCurrency }}</span></div>
                    <div><span class="text-gray-500">Tỷ trọng:</span> <span class="font-medium">{{ pos.weight.toFixed(1) }}%</span></div>
                  </div>
                </div>
              </div>
            </div>
          </div>

          <div *ngIf="lookupNotFound" class="text-center text-gray-500 py-8">
            Không tìm thấy snapshot cho ngày đã chọn
          </div>
        </div>

        <!-- Compare Tab -->
        <div *ngIf="activeTab === 'compare'" class="p-6">
          <div class="flex flex-wrap gap-3 mb-6">
            <div>
              <label class="block text-xs text-gray-500 mb-1">Ngày 1</label>
              <input
                type="date"
                [(ngModel)]="compareDate1"
                class="px-4 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-blue-500">
            </div>
            <div>
              <label class="block text-xs text-gray-500 mb-1">Ngày 2</label>
              <input
                type="date"
                [(ngModel)]="compareDate2"
                class="px-4 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-blue-500">
            </div>
            <div class="flex items-end">
              <button
                (click)="compareSnapshots()"
                [disabled]="loadingCompare"
                class="bg-blue-600 hover:bg-blue-700 text-white px-6 py-2 rounded-lg font-medium transition-colors disabled:opacity-50">
                {{ loadingCompare ? 'Đang so sánh...' : 'So sánh' }}
              </button>
            </div>
          </div>

          <div *ngIf="comparison" class="space-y-6">
            <!-- Comparison Summary -->
            <div class="grid grid-cols-1 md:grid-cols-3 gap-4">
              <div class="border-2 rounded-lg p-4" [ngClass]="comparison.valueChange >= 0 ? 'border-green-200 bg-green-50' : 'border-red-200 bg-red-50'">
                <div class="text-sm text-gray-600">Thay đổi giá trị</div>
                <div class="text-2xl font-bold" [ngClass]="comparison.valueChange >= 0 ? 'text-green-600' : 'text-red-600'">
                  {{ comparison.valueChange >= 0 ? '+' : '' }}{{ comparison.valueChange | vndCurrency }}
                </div>
              </div>
              <div class="border-2 rounded-lg p-4" [ngClass]="comparison.valueChangePercent >= 0 ? 'border-green-200 bg-green-50' : 'border-red-200 bg-red-50'">
                <div class="text-sm text-gray-600">Thay đổi %</div>
                <div class="text-2xl font-bold" [ngClass]="comparison.valueChangePercent >= 0 ? 'text-green-600' : 'text-red-600'">
                  {{ comparison.valueChangePercent >= 0 ? '+' : '' }}{{ comparison.valueChangePercent.toFixed(2) }}%
                </div>
              </div>
              <div class="border-2 rounded-lg p-4" [ngClass]="comparison.returnDifference >= 0 ? 'border-green-200 bg-green-50' : 'border-red-200 bg-red-50'">
                <div class="text-sm text-gray-600">Chênh lệch lợi suất</div>
                <div class="text-2xl font-bold" [ngClass]="comparison.returnDifference >= 0 ? 'text-green-600' : 'text-red-600'">
                  {{ comparison.returnDifference >= 0 ? '+' : '' }}{{ comparison.returnDifference.toFixed(2) }}%
                </div>
              </div>
            </div>

            <!-- Side by Side Comparison -->
            <div class="grid grid-cols-1 md:grid-cols-2 gap-6">
              <!-- Snapshot 1 -->
              <div class="border rounded-lg p-4">
                <h3 class="font-semibold text-gray-700 mb-3">
                  📅 {{ comparison.snapshot1?.snapshotDate | date:'dd/MM/yyyy' }}
                </h3>
                <div *ngIf="comparison.snapshot1" class="space-y-2">
                  <div class="flex justify-between"><span class="text-gray-500">Tổng GT:</span><span class="font-semibold">{{ comparison.snapshot1.totalValue | vndCurrency }}</span></div>
                  <div class="flex justify-between"><span class="text-gray-500">Tiền mặt:</span><span>{{ comparison.snapshot1.cashBalance | vndCurrency }}</span></div>
                  <div class="flex justify-between"><span class="text-gray-500">Đầu tư:</span><span>{{ comparison.snapshot1.investedValue | vndCurrency }}</span></div>
                  <div class="flex justify-between"><span class="text-gray-500">Unrealized P&L:</span>
                    <span [ngClass]="comparison.snapshot1.unrealizedPnL >= 0 ? 'text-green-600' : 'text-red-600'" class="font-semibold">
                      {{ comparison.snapshot1.unrealizedPnL | vndCurrency }}
                    </span>
                  </div>
                  <div class="flex justify-between"><span class="text-gray-500">Lợi suất:</span>
                    <span [ngClass]="comparison.snapshot1.cumulativeReturn >= 0 ? 'text-green-600' : 'text-red-600'" class="font-semibold">
                      {{ comparison.snapshot1.cumulativeReturn.toFixed(2) }}%
                    </span>
                  </div>
                  <div class="text-xs text-gray-400">{{ comparison.snapshot1.positions?.length || 0 }} vị thế</div>
                </div>
                <div *ngIf="!comparison.snapshot1" class="text-center text-gray-400 py-4">Không có dữ liệu</div>
              </div>

              <!-- Snapshot 2 -->
              <div class="border rounded-lg p-4">
                <h3 class="font-semibold text-gray-700 mb-3">
                  📅 {{ comparison.snapshot2?.snapshotDate | date:'dd/MM/yyyy' }}
                </h3>
                <div *ngIf="comparison.snapshot2" class="space-y-2">
                  <div class="flex justify-between"><span class="text-gray-500">Tổng GT:</span><span class="font-semibold">{{ comparison.snapshot2.totalValue | vndCurrency }}</span></div>
                  <div class="flex justify-between"><span class="text-gray-500">Tiền mặt:</span><span>{{ comparison.snapshot2.cashBalance | vndCurrency }}</span></div>
                  <div class="flex justify-between"><span class="text-gray-500">Đầu tư:</span><span>{{ comparison.snapshot2.investedValue | vndCurrency }}</span></div>
                  <div class="flex justify-between"><span class="text-gray-500">Unrealized P&L:</span>
                    <span [ngClass]="comparison.snapshot2.unrealizedPnL >= 0 ? 'text-green-600' : 'text-red-600'" class="font-semibold">
                      {{ comparison.snapshot2.unrealizedPnL | vndCurrency }}
                    </span>
                  </div>
                  <div class="flex justify-between"><span class="text-gray-500">Lợi suất:</span>
                    <span [ngClass]="comparison.snapshot2.cumulativeReturn >= 0 ? 'text-green-600' : 'text-red-600'" class="font-semibold">
                      {{ comparison.snapshot2.cumulativeReturn.toFixed(2) }}%
                    </span>
                  </div>
                  <div class="text-xs text-gray-400">{{ comparison.snapshot2.positions?.length || 0 }} vị thế</div>
                </div>
                <div *ngIf="!comparison.snapshot2" class="text-center text-gray-400 py-4">Không có dữ liệu</div>
              </div>
            </div>
          </div>
        </div>
      </div>

      <!-- Empty State -->
      <div *ngIf="!selectedPortfolioId" class="bg-white rounded-lg shadow p-12 text-center">
        <div class="text-gray-400 text-lg mb-2">Vui lòng chọn danh mục đầu tư</div>
        <div class="text-gray-400 text-sm">Chọn một danh mục ở phía trên để xem lịch sử và so sánh</div>
      </div>
    </div>
  `
})
export class SnapshotsComponent implements OnInit {
  portfolios: PortfolioSummary[] = [];
  selectedPortfolioId = '';
  activeTab: 'lookup' | 'compare' = 'lookup';

  // Lookup
  lookupDate = '';
  lookupSnapshot_result: Snapshot | null = null;
  loadingLookup = false;
  lookupNotFound = false;

  // Compare
  compareDate1 = '';
  compareDate2 = '';
  comparison: SnapshotComparison | null = null;
  loadingCompare = false;

  // Take snapshot
  takingSnapshot = false;

  constructor(
    private snapshotService: SnapshotService,
    private portfolioService: PortfolioService,
    private notificationService: NotificationService,
    private route: ActivatedRoute
  ) {}

  ngOnInit(): void {
    this.loadPortfolios();

    const today = new Date();
    this.lookupDate = today.toISOString().split('T')[0];

    const thirtyDaysAgo = new Date(today);
    thirtyDaysAgo.setDate(today.getDate() - 30);
    this.compareDate1 = thirtyDaysAgo.toISOString().split('T')[0];
    this.compareDate2 = today.toISOString().split('T')[0];

    // Liên kết sâu từ Equity Curve: ?portfolioId=..&date=YYYY-MM-DD → chọn danh mục, mở Tra cứu ngày và tra cứu luôn (ngày UTC, không qua Date).
    const query = this.route.snapshot.queryParamMap;
    const portfolioId = query.get('portfolioId');
    const date = query.get('date');
    if (portfolioId) this.selectedPortfolioId = portfolioId;
    if (portfolioId && date && /^\d{4}-\d{2}-\d{2}$/.test(date)) {
      this.lookupDate = date;
      this.activeTab = 'lookup';
      this.lookupSnapshot();
    }
  }

  loadPortfolios(): void {
    this.portfolioService.getAll().subscribe({
      next: data => this.portfolios = data,
      error: () => this.notificationService.error('Lỗi', 'Lỗi khi tải danh sách danh mục')
    });
  }

  onPortfolioChange(): void {
    this.lookupSnapshot_result = null;
    this.lookupNotFound = false;
    this.comparison = null;
  }

  takeSnapshot(): void {
    this.takingSnapshot = true;
    this.snapshotService.takeSnapshot(this.selectedPortfolioId).subscribe({
      next: () => {
        this.notificationService.success('Thành công', 'Đã chụp snapshot thành công!');
        this.takingSnapshot = false;
      },
      error: () => {
        this.notificationService.error('Lỗi', 'Lỗi khi chụp snapshot');
        this.takingSnapshot = false;
      }
    });
  }

  lookupSnapshot(): void {
    if (!this.lookupDate) return;
    this.loadingLookup = true;
    this.lookupNotFound = false;
    this.lookupSnapshot_result = null;

    this.snapshotService.getSnapshotAtDate(this.selectedPortfolioId, this.lookupDate).subscribe({
      next: data => {
        this.lookupSnapshot_result = data;
        this.loadingLookup = false;
      },
      error: () => {
        this.lookupNotFound = true;
        this.loadingLookup = false;
      }
    });
  }

  compareSnapshots(): void {
    if (!this.compareDate1 || !this.compareDate2) return;
    this.loadingCompare = true;
    this.snapshotService.compareSnapshots(this.selectedPortfolioId, this.compareDate1, this.compareDate2).subscribe({
      next: data => {
        this.comparison = data;
        this.loadingCompare = false;
      },
      error: () => {
        this.notificationService.error('Lỗi', 'Lỗi khi so sánh snapshots');
        this.loadingCompare = false;
      }
    });
  }
}
