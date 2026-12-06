import { Component, OnInit, OnDestroy, ViewChild, ElementRef, AfterViewInit, effect, inject, untracked } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { Chart, registerables } from 'chart.js';

Chart.register(...registerables);
import { ThemeService } from '../../core/services/theme.service';
import { applyChartJsDefaults, chartJsColors } from '../../shared/theme/chartjs-theme';
import { PnlService, OverallPnLSummary, PositionPnL } from '../../core/services/pnl.service';
import { AnalyticsService, PerformanceSummary, PortfolioRiskSummary } from '../../core/services/analytics.service';
import {
  AdvancedAnalyticsService,
  PerformanceSummary as AdvPerformanceSummary,
  EquityCurveData,
  EquityCurvePoint,
  MonthlyReturnsData,
  SavingsComparisonDto,
  BankRateSnapshot
} from '../../core/services/advanced-analytics.service';
import { PortfolioService, PortfolioSummary } from '../../core/services/portfolio.service';
import { CapitalFlowService, AdjustedReturn, CapitalFlowItem } from '../../core/services/capital-flow.service';
import { ExpectancyRBlockComponent } from '../../shared/components/expectancy-r-block/expectancy-r-block.component';
import { CalibrationBlockComponent } from '../../shared/components/calibration-block/calibration-block.component';
import { VndCurrencyPipe } from '../../shared/pipes/vnd-currency.pipe';
import { catchError, of, Subscription } from 'rxjs';
import { AiChatPanelComponent } from '../../shared/components/ai-chat-panel/ai-chat-panel.component';
import { SymbolLinkDirective } from '../../shared/directives/symbol-link.directive';

@Component({
  selector: 'app-analytics',
  standalone: true,
  imports: [SymbolLinkDirective, CommonModule, FormsModule, VndCurrencyPipe, ExpectancyRBlockComponent, CalibrationBlockComponent, AiChatPanelComponent],
  template: `
    <div class="min-h-screen bg-gray-50">
      <!-- Header -->
      <div class="bg-white shadow-sm border-b border-gray-200">
        <div class="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8">
          <div class="flex justify-between items-center py-6">
            <div>
              <h1 class="text-3xl font-bold text-gray-900">Phân tích Đầu tư</h1>
              <p class="text-gray-600 mt-1">Phân tích hiệu suất và phân bổ danh mục</p>
            </div>
            <div class="flex space-x-3">
              <select class="px-4 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-blue-500 focus:border-transparent"
                [(ngModel)]="selectedPortfolioId"
                (ngModelChange)="onPortfolioChangeNew()">
                <option value="">Tất cả danh mục</option>
                <option *ngFor="let p of portfolios" [value]="p.id">{{ p.name }}</option>
              </select>
            </div>
          </div>
        </div>
      </div>

      <!-- Main Content -->
      <div class="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-8">
        <!-- Performance Overview Cards -->
        <div class="grid grid-cols-1 sm:grid-cols-2 md:grid-cols-3 lg:grid-cols-6 gap-4 mb-8">
          <div class="bg-white rounded-lg shadow-sm border border-gray-200 p-4 text-center">
            <div class="text-xs text-gray-500 uppercase tracking-wide">Tổng lợi nhuận</div>
            <div class="text-[10px] text-gray-400" data-testid="total-pnl-scope">Tất cả danh mục</div>
            <div class="text-xl font-bold mt-1" [class]="totalPnLPercent >= 0 ? 'text-green-600' : 'text-red-600'">
              {{ totalPnLPercent >= 0 ? '+' : '' }}{{ totalPnLPercent.toFixed(1) }}%
            </div>
            <div class="text-xs text-gray-500 mt-1">{{ totalPnL | vndCurrency }}</div>
          </div>
          <div class="bg-white rounded-lg shadow-sm border border-gray-200 p-4 text-center">
            <div class="tooltip-trigger text-xs text-gray-500 uppercase tracking-wide">
              CAGR <svg xmlns="http://www.w3.org/2000/svg" class="w-3.5 h-3.5 text-blue-400 flex-shrink-0" viewBox="0 0 20 20" fill="currentColor"><path fill-rule="evenodd" d="M18 10a8 8 0 11-16 0 8 8 0 0116 0zm-7-4a1 1 0 11-2 0 1 1 0 012 0zM9 9a1 1 0 000 2v3a1 1 0 001 1h1a1 1 0 100-2v-3a1 1 0 00-1-1H9z" clip-rule="evenodd"/></svg>
              <div class="tooltip-box"><strong>CAGR — Tăng trưởng kép hàng năm:</strong> Mức lợi nhuận trung bình mỗi năm nếu danh mục tăng đều đặn. VD: CAGR 12% = vốn nhân đôi sau ~6 năm. &gt; 15%/năm là tốt trên TTCK VN.</div>
            </div>
            <div class="text-xl font-bold mt-1"
              [class.text-green-600]="advPerformance && advPerformance.cagr >= 0"
              [class.text-red-600]="advPerformance && advPerformance.cagr < 0">
              {{ advPerformance ? (advPerformance.cagr | number:'1.2-2') + '%' : '--' }}
            </div>
          </div>
          <div class="bg-white rounded-lg shadow-sm border border-gray-200 p-4 text-center">
            <div class="tooltip-trigger text-xs text-gray-500 uppercase tracking-wide">
              Sharpe <svg xmlns="http://www.w3.org/2000/svg" class="w-3.5 h-3.5 text-blue-400 flex-shrink-0" viewBox="0 0 20 20" fill="currentColor"><path fill-rule="evenodd" d="M18 10a8 8 0 11-16 0 8 8 0 0116 0zm-7-4a1 1 0 11-2 0 1 1 0 012 0zM9 9a1 1 0 000 2v3a1 1 0 001 1h1a1 1 0 100-2v-3a1 1 0 00-1-1H9z" clip-rule="evenodd"/></svg>
              <div class="tooltip-box"><strong>Sharpe Ratio:</strong> Lợi nhuận vượt trội ÷ độ biến động toàn phần. ≥ 1 = tốt; ≥ 2 = rất tốt; &lt; 0 = thua lãi suất phi rủi ro (tiết kiệm ngân hàng).</div>
            </div>
            <div class="text-xl font-bold mt-1"
              [class.text-green-600]="advPerformance && advPerformance.sharpeRatio >= 1"
              [class.text-yellow-600]="advPerformance && advPerformance.sharpeRatio >= 0 && advPerformance.sharpeRatio < 1"
              [class.text-red-600]="advPerformance && advPerformance.sharpeRatio < 0">
              {{ advPerformance ? (advPerformance.sharpeRatio | number:'1.2-2') : '--' }}
            </div>
          </div>
          <div class="bg-white rounded-lg shadow-sm border border-gray-200 p-4 text-center">
            <div class="tooltip-trigger text-xs text-gray-500 uppercase tracking-wide">
              Sortino <svg xmlns="http://www.w3.org/2000/svg" class="w-3.5 h-3.5 text-blue-400 flex-shrink-0" viewBox="0 0 20 20" fill="currentColor"><path fill-rule="evenodd" d="M18 10a8 8 0 11-16 0 8 8 0 0116 0zm-7-4a1 1 0 11-2 0 1 1 0 012 0zM9 9a1 1 0 000 2v3a1 1 0 001 1h1a1 1 0 100-2v-3a1 1 0 00-1-1H9z" clip-rule="evenodd"/></svg>
              <div class="tooltip-box"><strong>Sortino Ratio:</strong> Giống Sharpe nhưng chỉ đo rủi ro sụt giảm (downside), bỏ qua biến động tăng. Phản ánh chính xác hơn mức độ kiểm soát thua lỗ. ≥ 1.5 = tốt.</div>
            </div>
            <div class="text-xl font-bold mt-1"
              [class.text-green-600]="advPerformance && advPerformance.sortinoRatio >= 1"
              [class.text-red-600]="advPerformance && advPerformance.sortinoRatio < 1">
              {{ advPerformance ? (advPerformance.sortinoRatio | number:'1.2-2') : '--' }}
            </div>
          </div>
          <div class="bg-white rounded-lg shadow-sm border border-gray-200 p-4 text-center">
            <div class="tooltip-trigger text-xs text-gray-500 uppercase tracking-wide">
              Max Drawdown <svg xmlns="http://www.w3.org/2000/svg" class="w-3.5 h-3.5 text-blue-400 flex-shrink-0" viewBox="0 0 20 20" fill="currentColor"><path fill-rule="evenodd" d="M18 10a8 8 0 11-16 0 8 8 0 0116 0zm-7-4a1 1 0 11-2 0 1 1 0 012 0zM9 9a1 1 0 000 2v3a1 1 0 001 1h1a1 1 0 100-2v-3a1 1 0 00-1-1H9z" clip-rule="evenodd"/></svg>
              <div class="tooltip-box"><strong>Max Drawdown — Sụt giảm tối đa:</strong> Mức giảm vốn lớn nhất từ đỉnh xuống đáy trong lịch sử. VD: -20% = danh mục từng mất 20% so với đỉnh cao nhất trước đó.</div>
            </div>
            <div class="text-xl font-bold mt-1 text-red-600">
              {{ advPerformance ? (advPerformance.maxDrawdown | number:'1.2-2') + '%' : '--' }}
            </div>
          </div>
          <div class="bg-white rounded-lg shadow-sm border border-gray-200 p-4 text-center">
            <div class="tooltip-trigger text-xs text-gray-500 uppercase tracking-wide">
              Win Rate <svg xmlns="http://www.w3.org/2000/svg" class="w-3.5 h-3.5 text-blue-400 flex-shrink-0" viewBox="0 0 20 20" fill="currentColor"><path fill-rule="evenodd" d="M18 10a8 8 0 11-16 0 8 8 0 0116 0zm-7-4a1 1 0 11-2 0 1 1 0 012 0zM9 9a1 1 0 000 2v3a1 1 0 001 1h1a1 1 0 100-2v-3a1 1 0 00-1-1H9z" clip-rule="evenodd"/></svg>
              <div class="tooltip-box"><strong>Win Rate — Tỷ lệ thắng:</strong> % số lệnh có lãi trên tổng lệnh đã đóng. Win Rate 50% không có nghĩa hòa vốn — cần kết hợp với Profit Factor và R:R để đánh giá toàn diện.</div>
            </div>
            <div class="text-xl font-bold mt-1"
              [class.text-green-600]="advPerformance && advPerformance.winRate >= 50"
              [class.text-red-600]="advPerformance && advPerformance.winRate < 50">
              {{ advPerformance ? (advPerformance.winRate | number:'1.1-1') + '%' : '--' }}
            </div>
          </div>
        </div>

        <!-- TWR/MWR - Hiệu suất điều chỉnh dòng vốn -->
        <div *ngIf="adjustedReturn && adjustedReturn.flowCount > 0" class="bg-white rounded-lg shadow-sm border border-gray-200 p-4 mb-8">
          <div class="flex flex-col sm:flex-row items-start sm:items-center justify-between gap-4">
            <div class="flex items-center gap-6">
              <div class="text-center">
                <div class="tooltip-trigger text-xs text-gray-500 uppercase tracking-wide">
                  TWR <svg xmlns="http://www.w3.org/2000/svg" class="w-3.5 h-3.5 text-blue-400 flex-shrink-0" viewBox="0 0 20 20" fill="currentColor"><path fill-rule="evenodd" d="M18 10a8 8 0 11-16 0 8 8 0 0116 0zm-7-4a1 1 0 11-2 0 1 1 0 012 0zM9 9a1 1 0 000 2v3a1 1 0 001 1h1a1 1 0 100-2v-3a1 1 0 00-1-1H9z" clip-rule="evenodd"/></svg>
                  <div class="tooltip-box"><strong>TWR — Time-Weighted Return:</strong> Đo hiệu suất chiến lược đầu tư, loại bỏ ảnh hưởng của nạp/rút tiền. Dùng để đánh giá kỹ năng chọn mã, thời điểm mua bán.</div>
                </div>
                <div class="text-xl font-bold mt-1"
                  [class.text-green-600]="adjustedReturn.timeWeightedReturn >= 0"
                  [class.text-red-600]="adjustedReturn.timeWeightedReturn < 0">
                  {{ adjustedReturn.timeWeightedReturn >= 0 ? '+' : '' }}{{ adjustedReturn.timeWeightedReturn.toFixed(2) }}%
                </div>
                <div class="text-xs text-gray-400 mt-0.5">Kỹ năng đầu tư</div>
              </div>
              <div class="text-gray-300 text-lg">vs</div>
              <div class="text-center">
                <div class="tooltip-trigger text-xs text-gray-500 uppercase tracking-wide">
                  MWR <svg xmlns="http://www.w3.org/2000/svg" class="w-3.5 h-3.5 text-blue-400 flex-shrink-0" viewBox="0 0 20 20" fill="currentColor"><path fill-rule="evenodd" d="M18 10a8 8 0 11-16 0 8 8 0 0116 0zm-7-4a1 1 0 11-2 0 1 1 0 012 0zM9 9a1 1 0 000 2v3a1 1 0 001 1h1a1 1 0 100-2v-3a1 1 0 00-1-1H9z" clip-rule="evenodd"/></svg>
                  <div class="tooltip-box"><strong>MWR — Money-Weighted Return:</strong> Lợi nhuận thực tế bao gồm ảnh hưởng thời điểm nạp/rút tiền. Nếu nạp tiền đúng lúc thị trường thấp → MWR cao hơn TWR.</div>
                </div>
                <div class="text-xl font-bold mt-1"
                  [class.text-green-600]="adjustedReturn.moneyWeightedReturn >= 0"
                  [class.text-red-600]="adjustedReturn.moneyWeightedReturn < 0">
                  {{ adjustedReturn.moneyWeightedReturn >= 0 ? '+' : '' }}{{ adjustedReturn.moneyWeightedReturn.toFixed(2) }}%
                </div>
                <div class="text-xs text-gray-400 mt-0.5">Lợi nhuận thực tế</div>
              </div>
            </div>
            <div class="text-sm text-gray-500 bg-gray-50 rounded-lg px-3 py-2 max-w-md">
              <span *ngIf="adjustedReturn.timeWeightedReturn > adjustedReturn.moneyWeightedReturn" class="text-amber-600">
                TWR > MWR: Bạn nạp tiền vào lúc thị trường cao hoặc rút khi thấp
              </span>
              <span *ngIf="adjustedReturn.timeWeightedReturn < adjustedReturn.moneyWeightedReturn" class="text-emerald-600">
                MWR > TWR: Bạn nạp tiền đúng lúc thị trường thấp, timing tốt!
              </span>
              <span *ngIf="adjustedReturn.timeWeightedReturn === adjustedReturn.moneyWeightedReturn" class="text-gray-500">
                TWR = MWR: Dòng vốn không ảnh hưởng đáng kể đến hiệu suất
              </span>
              <span class="block text-xs text-gray-400 mt-1">{{ adjustedReturn.flowCount }} lần nạp/rút · Dòng vốn ròng: {{ adjustedReturn.netCashFlow >= 0 ? '+' : '' }}{{ (adjustedReturn.netCashFlow / 1000000).toFixed(1) }} triệu</span>
            </div>
          </div>
        </div>

        <!-- Tabs -->
        <div class="bg-white rounded-lg shadow-sm border border-gray-200 mb-8">
          <div class="border-b border-gray-200 overflow-x-auto scrollbar-hide">
            <nav class="flex space-x-4 px-4 min-w-max">
              <button *ngFor="let tab of tabs" (click)="onTabChange(tab.key)"
                [class.border-blue-500]="activeTab === tab.key"
                [class.text-blue-600]="activeTab === tab.key"
                [class.border-transparent]="activeTab !== tab.key"
                [class.text-gray-500]="activeTab !== tab.key"
                class="py-3 px-1 border-b-2 font-medium text-sm whitespace-nowrap">
                {{ tab.label }}
              </button>
            </nav>
          </div>

          <div class="p-6">
            <!-- Tổng quan Tab -->
            <div *ngIf="activeTab === 'overview'">
              <!-- Charts Row -->
              <div class="grid grid-cols-1 lg:grid-cols-2 gap-8 mb-8">
                <!-- P&L Bar Chart -->
                <div class="bg-gray-50 rounded-lg p-6">
                  <h3 class="text-lg font-semibold text-gray-900 mb-4">Lãi/Lỗ theo cổ phiếu</h3>
                  <div class="h-64">
                    <canvas #pnlBarCanvas></canvas>
                  </div>
                  <div *ngIf="topHoldings.length === 0" class="h-64 flex items-center justify-center text-gray-400">
                    Chưa có dữ liệu
                  </div>
                </div>

                <!-- Pie Allocation Chart -->
                <div class="bg-gray-50 rounded-lg p-6">
                  <h3 class="text-lg font-semibold text-gray-900 mb-4">Phân bổ theo cổ phiếu</h3>
                  <div class="h-64" *ngIf="topHoldings.length > 0">
                    <canvas #pieCanvas></canvas>
                  </div>
                  <div *ngIf="topHoldings.length === 0" class="h-64 flex items-center justify-center text-gray-500">
                    Chưa có vị thế nào
                  </div>
                </div>
              </div>

              <!-- Top Holdings Table -->
              <div class="border border-gray-200 rounded-lg overflow-hidden">
                <div class="px-6 py-4 border-b border-gray-200 bg-gray-50">
                  <h3 class="text-lg font-semibold text-gray-900">Cổ phiếu nắm giữ nhiều nhất</h3>
                </div>
                <!-- Desktop table -->
                <div class="hidden md:block overflow-x-auto">
                  <table class="min-w-full divide-y divide-gray-200">
                    <thead class="bg-gray-50">
                      <tr>
                        <th class="px-6 py-3 text-left text-xs font-medium text-gray-500 uppercase tracking-wider">Mã CK</th>
                        <th class="px-6 py-3 text-left text-xs font-medium text-gray-500 uppercase tracking-wider">Số lượng</th>
                        <th class="px-6 py-3 text-left text-xs font-medium text-gray-500 uppercase tracking-wider">Giá trung bình</th>
                        <th class="px-6 py-3 text-left text-xs font-medium text-gray-500 uppercase tracking-wider">Giá hiện tại</th>
                        <th class="px-6 py-3 text-left text-xs font-medium text-gray-500 uppercase tracking-wider">Giá trị thị trường</th>
                        <th class="px-6 py-3 text-left text-xs font-medium text-gray-500 uppercase tracking-wider">Lãi/Lỗ</th>
                        <th class="px-6 py-3 text-left text-xs font-medium text-gray-500 uppercase tracking-wider">% Lãi/Lỗ</th>
                      </tr>
                    </thead>
                    <tbody class="bg-white divide-y divide-gray-200">
                      <tr *ngFor="let holding of topHoldings" class="hover:bg-gray-50">
                        <td class="px-6 py-4 whitespace-nowrap">
                          <div class="text-sm font-medium text-gray-900" [appSymbolLink]="holding.symbol">{{ holding.symbol }}</div>
                        </td>
                        <td class="px-6 py-4 whitespace-nowrap text-sm text-gray-900">
                          {{ holding.quantity }}
                        </td>
                        <td class="px-6 py-4 whitespace-nowrap text-sm text-gray-900">
                          {{ holding.averageCost | vndCurrency }}
                        </td>
                        <td class="px-6 py-4 whitespace-nowrap text-sm text-gray-900">
                          {{ holding.currentPrice | vndCurrency }}
                        </td>
                        <td class="px-6 py-4 whitespace-nowrap text-sm text-gray-900">
                          {{ holding.marketValue | vndCurrency }}
                        </td>
                        <td class="px-6 py-4 whitespace-nowrap text-sm" [class]="(holding.totalPnL ?? 0) >= 0 ? 'text-green-600' : 'text-red-600'">
                          {{ (holding.totalPnL ?? 0) | vndCurrency }}
                        </td>
                        <td class="px-6 py-4 whitespace-nowrap text-sm" [class]="(holding.totalPnLPercent ?? 0) >= 0 ? 'text-green-600' : 'text-red-600'">
                          {{ (holding.totalPnLPercent ?? 0).toFixed(2) }}%
                        </td>
                      </tr>
                    </tbody>
                  </table>
                </div>
                <!-- Mobile cards -->
                <div class="md:hidden divide-y divide-gray-200">
                  <div *ngFor="let holding of topHoldings" class="p-4 space-y-2">
                    <div class="flex items-center justify-between">
                      <span class="font-bold text-gray-900" [appSymbolLink]="holding.symbol">{{ holding.symbol }}</span>
                      <span class="text-sm font-semibold"
                        [class]="(holding.totalPnLPercent ?? 0) >= 0 ? 'text-green-600' : 'text-red-600'">
                        {{ (holding.totalPnLPercent ?? 0).toFixed(2) }}%
                      </span>
                    </div>
                    <div class="grid grid-cols-2 gap-x-4 gap-y-1 text-sm">
                      <div><span class="text-gray-500">SL:</span> <span class="font-medium">{{ holding.quantity }}</span></div>
                      <div><span class="text-gray-500">Giá TB:</span> <span class="font-medium">{{ holding.averageCost | vndCurrency }}</span></div>
                      <div><span class="text-gray-500">Giá HT:</span> <span class="font-medium">{{ holding.currentPrice | vndCurrency }}</span></div>
                      <div><span class="text-gray-500">GT TT:</span> <span class="font-medium">{{ holding.marketValue | vndCurrency }}</span></div>
                    </div>
                    <div class="text-sm" [class]="(holding.totalPnL ?? 0) >= 0 ? 'text-green-600' : 'text-red-600'">
                      Lãi/Lỗ: {{ (holding.totalPnL ?? 0) | vndCurrency }}
                    </div>
                  </div>
                </div>
              </div>

              <!-- Risk Metrics -->
              <div class="mt-8 bg-gray-50 rounded-lg p-6">
                <h3 class="text-lg font-semibold text-gray-900 mb-4">Chỉ số rủi ro</h3>
                <div class="grid grid-cols-1 md:grid-cols-4 gap-6">
                  <div class="text-center">
                    <div class="text-2xl font-bold text-gray-900">{{ performanceData ? performanceData.winRate.toFixed(1) + '%' : '--' }}</div>
                    <div class="tooltip-trigger text-sm text-gray-600 mt-1">
                      Win Rate <svg xmlns="http://www.w3.org/2000/svg" class="w-3.5 h-3.5 text-blue-400 flex-shrink-0" viewBox="0 0 20 20" fill="currentColor"><path fill-rule="evenodd" d="M18 10a8 8 0 11-16 0 8 8 0 0116 0zm-7-4a1 1 0 11-2 0 1 1 0 012 0zM9 9a1 1 0 000 2v3a1 1 0 001 1h1a1 1 0 100-2v-3a1 1 0 00-1-1H9z" clip-rule="evenodd"/></svg>
                      <div class="tooltip-box"><strong>Win Rate — Tỷ lệ thắng:</strong> % số lệnh có lãi trên tổng lệnh đã đóng. Cần kết hợp với Profit Factor và R:R để đánh giá toàn diện.</div>
                    </div>
                  </div>
                  <div class="text-center">
                    <div class="text-2xl font-bold text-gray-900">{{ performanceData ? performanceData.profitFactor.toFixed(2) : '--' }}</div>
                    <div class="tooltip-trigger text-sm text-gray-600 mt-1">
                      Profit Factor <svg xmlns="http://www.w3.org/2000/svg" class="w-3.5 h-3.5 text-blue-400 flex-shrink-0" viewBox="0 0 20 20" fill="currentColor"><path fill-rule="evenodd" d="M18 10a8 8 0 11-16 0 8 8 0 0116 0zm-7-4a1 1 0 11-2 0 1 1 0 012 0zM9 9a1 1 0 000 2v3a1 1 0 001 1h1a1 1 0 100-2v-3a1 1 0 00-1-1H9z" clip-rule="evenodd"/></svg>
                      <div class="tooltip-box"><strong>Profit Factor:</strong> Tổng lãi gộp ÷ Tổng lỗ gộp. PF &gt; 1.5 = tốt; PF = 1 = hòa vốn; PF &lt; 1 = chiến lược lỗ ròng tổng thể.</div>
                    </div>
                  </div>
                  <div class="text-center">
                    <div class="text-2xl font-bold text-gray-900">{{ riskData ? riskData.valueAtRisk95.toFixed(1) + '%' : '--' }}</div>
                    <div class="tooltip-trigger text-sm text-gray-600 mt-1">
                      Value at Risk (95%) <svg xmlns="http://www.w3.org/2000/svg" class="w-3.5 h-3.5 text-blue-400 flex-shrink-0" viewBox="0 0 20 20" fill="currentColor"><path fill-rule="evenodd" d="M18 10a8 8 0 11-16 0 8 8 0 0116 0zm-7-4a1 1 0 11-2 0 1 1 0 012 0zM9 9a1 1 0 000 2v3a1 1 0 001 1h1a1 1 0 100-2v-3a1 1 0 00-1-1H9z" clip-rule="evenodd"/></svg>
                      <div class="tooltip-box"><strong>VaR 95%:</strong> Mức lỗ tối đa dự kiến trong 1 ngày với xác suất 95%. VD: VaR 2% = 95% khả năng không mất quá 2% tổng danh mục trong 1 ngày.</div>
                    </div>
                  </div>
                  <div class="text-center">
                    <div class="text-2xl font-bold text-gray-900">{{ performanceData ? (performanceData.expectancy | vndCurrency) : '--' }}</div>
                    <div class="tooltip-trigger text-sm text-gray-600 mt-1">
                      Expectancy (theo lệnh, gồm chưa chốt) <svg xmlns="http://www.w3.org/2000/svg" class="w-3.5 h-3.5 text-blue-400 flex-shrink-0" viewBox="0 0 20 20" fill="currentColor"><path fill-rule="evenodd" d="M18 10a8 8 0 11-16 0 8 8 0 0116 0zm-7-4a1 1 0 11-2 0 1 1 0 012 0zM9 9a1 1 0 000 2v3a1 1 0 001 1h1a1 1 0 100-2v-3a1 1 0 00-1-1H9z" clip-rule="evenodd"/></svg>
                      <div class="tooltip-box"><strong>Expectancy — Kỳ vọng lợi nhuận:</strong> Lãi/lỗ trung bình mỗi giao dịch = (WinRate × AvgWin) − (LossRate × AvgLoss). Dương = chiến lược sinh lời dài hạn.</div>
                    </div>
                  </div>
                </div>
              </div>
            </div>

            <!-- Trade Statistics Tab -->
            <div *ngIf="activeTab === 'trades'">
              <div *ngIf="advPerformance">
                <h3 class="text-lg font-semibold mb-4">Thống kê Giao dịch</h3>
                <app-expectancy-r-block class="block mb-6"></app-expectancy-r-block>
                <app-calibration-block class="block mb-6"></app-calibration-block>
                <div class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-6">
                  <div class="bg-gray-50 rounded-lg p-4">
                    <div class="text-sm text-gray-500">Tổng giao dịch</div>
                    <div class="text-2xl font-bold text-gray-800">{{ advPerformance.totalTrades }}</div>
                    <div class="flex justify-between mt-2 text-sm">
                      <span class="text-green-600">Thắng: {{ advPerformance.winningTrades }}</span>
                      <span class="text-red-600">Thua: {{ advPerformance.losingTrades }}</span>
                    </div>
                  </div>
                  <div class="bg-gray-50 rounded-lg p-4">
                    <div class="text-sm text-gray-500">Expectancy</div>
                    <div class="text-2xl font-bold" [class.text-green-600]="advPerformance.expectancy > 0" [class.text-red-600]="advPerformance.expectancy <= 0">
                      {{ advPerformance.expectancy | vndCurrency }}
                    </div>
                    <div class="text-xs text-gray-500 mt-1">Kỳ vọng lợi nhuận trung bình / giao dịch (theo lệnh, gồm cả lãi/lỗ chưa chốt)</div>
                  </div>
                  <div class="bg-gray-50 rounded-lg p-4">
                    <div class="text-sm text-gray-500">Total Return</div>
                    <div class="text-2xl font-bold" [class.text-green-600]="advPerformance.totalReturn > 0" [class.text-red-600]="advPerformance.totalReturn <= 0">
                      {{ advPerformance.totalReturn | number:'1.2-2' }}%
                    </div>
                  </div>
                  <div class="bg-gray-50 rounded-lg p-4">
                    <div class="text-sm text-gray-500">Trung bình thắng</div>
                    <div class="text-xl font-bold text-green-600">{{ advPerformance.averageWin | vndCurrency }}</div>
                  </div>
                  <div class="bg-gray-50 rounded-lg p-4">
                    <div class="text-sm text-gray-500">Trung bình thua</div>
                    <div class="text-xl font-bold text-red-600">{{ advPerformance.averageLoss | vndCurrency }}</div>
                  </div>
                  <div class="bg-gray-50 rounded-lg p-4">
                    <div class="text-sm text-gray-500">Gross P/L</div>
                    <div class="flex justify-between">
                      <span class="text-green-600 font-medium">+{{ advPerformance.grossProfit | vndCurrency }}</span>
                      <span class="text-red-600 font-medium">{{ advPerformance.grossLoss | vndCurrency }}</span>
                    </div>
                  </div>
                </div>

                <!-- Win Rate Bar -->
                <div class="mt-6">
                  <div class="text-sm font-medium text-gray-700 mb-2">Win Rate: {{ advPerformance.winRate | number:'1.1-1' }}%</div>
                  <div class="w-full bg-gray-200 rounded-full h-4">
                    <div class="bg-green-500 h-4 rounded-full transition-all duration-500"
                      [style.width.%]="advPerformance.winRate"></div>
                  </div>
                </div>
              </div>
              <div *ngIf="!advPerformance && selectedPortfolioId" class="text-center py-8 text-gray-500">
                Đang tải dữ liệu thống kê...
              </div>
              <div *ngIf="!selectedPortfolioId" class="text-center py-8 text-gray-500">
                Chọn danh mục để xem thống kê giao dịch
              </div>
            </div>

            <!-- Equity Curve Tab -->
            <div *ngIf="activeTab === 'equity'">
              <div class="flex items-center gap-2 mb-4">
                <h3 class="text-lg font-semibold">Equity Curve</h3>
                <span class="tooltip-trigger text-gray-400 cursor-help">
                  <svg xmlns="http://www.w3.org/2000/svg" class="w-4 h-4 text-gray-400 flex-shrink-0" viewBox="0 0 20 20" fill="currentColor"><path fill-rule="evenodd" d="M18 10a8 8 0 11-16 0 8 8 0 0116 0zm-7-4a1 1 0 11-2 0 1 1 0 012 0zM9 9a1 1 0 000 2v3a1 1 0 001 1h1a1 1 0 100-2v-3a1 1 0 00-1-1H9z" clip-rule="evenodd"/></svg>
                  <div class="tooltip-box"><strong>Equity Curve — Đường cong vốn:</strong> Biểu đồ thể hiện sự thay đổi tổng giá trị danh mục theo thời gian. Đường đi lên đều = chiến lược ổn định; đường gấp khúc mạnh = rủi ro cao, drawdown lớn.</div>
                </span>
              </div>
              <div *ngIf="equityCurve && equityCurve.points.length > 0" class="mb-6">
                <div class="bg-gray-50 rounded-lg p-4 h-72">
                  <canvas #equityCurveCanvas></canvas>
                </div>
                <p *ngIf="selectedPortfolioId" class="mt-2 text-xs text-gray-500" data-testid="equity-click-hint">Bấm vào một điểm để xem snapshot của ngày đó ở trang Lịch sử snapshot.</p>
              </div>
              <div *ngIf="equityCurve && equityCurve.points.length > 0">
                <div class="overflow-x-auto max-h-96 overflow-y-auto">
                  <table class="min-w-full divide-y divide-gray-200">
                    <thead class="bg-gray-50 sticky top-0">
                      <tr>
                        <th class="px-4 py-3 text-left text-xs font-medium text-gray-500 uppercase">Ngày</th>
                        <th class="px-4 py-3 text-right text-xs font-medium text-gray-500 uppercase">Giá trị DM</th>
                        <th class="px-4 py-3 text-right text-xs font-medium text-gray-500 uppercase">Tiền mặt</th>
                        <th class="px-4 py-3 text-right text-xs font-medium text-gray-500 uppercase">Đầu tư</th>
                        <th class="px-4 py-3 text-right text-xs font-medium text-gray-500 uppercase">Lãi/lỗ chưa thực hiện</th>
                        <th class="px-4 py-3 text-right text-xs font-medium text-gray-500 uppercase">
                          <span class="tooltip-trigger normal-case font-medium text-gray-500">
                            Lợi nhuận ngày <svg xmlns="http://www.w3.org/2000/svg" class="w-3.5 h-3.5 text-blue-400 flex-shrink-0" viewBox="0 0 20 20" fill="currentColor"><path fill-rule="evenodd" d="M18 10a8 8 0 11-16 0 8 8 0 0116 0zm-7-4a1 1 0 11-2 0 1 1 0 012 0zM9 9a1 1 0 000 2v3a1 1 0 001 1h1a1 1 0 100-2v-3a1 1 0 00-1-1H9z" clip-rule="evenodd"/></svg>
                            <div class="tooltip-box"><strong>Daily Return — Lợi nhuận ngày:</strong> % thay đổi giá trị danh mục so với ngày hôm trước. Dương = danh mục tăng; âm = danh mục giảm trong ngày đó.</div>
                          </span>
                        </th>
                        <th class="px-4 py-3 text-right text-xs font-medium text-gray-500 uppercase">
                          <span class="tooltip-trigger normal-case font-medium text-gray-500">
                            Lợi nhuận tích luỹ <svg xmlns="http://www.w3.org/2000/svg" class="w-3.5 h-3.5 text-blue-400 flex-shrink-0" viewBox="0 0 20 20" fill="currentColor"><path fill-rule="evenodd" d="M18 10a8 8 0 11-16 0 8 8 0 0116 0zm-7-4a1 1 0 11-2 0 1 1 0 012 0zM9 9a1 1 0 000 2v3a1 1 0 001 1h1a1 1 0 100-2v-3a1 1 0 00-1-1H9z" clip-rule="evenodd"/></svg>
                            <div class="tooltip-box"><strong>Cumulative Return — Lợi nhuận tích luỹ:</strong> Tổng % lợi nhuận kể từ ngày đầu tiên đến ngày đó. VD: +25% = danh mục đang lãi 25% so với vốn ban đầu.</div>
                          </span>
                        </th>
                      </tr>
                    </thead>
                    <tbody class="bg-white divide-y divide-gray-200">
                      <tr *ngFor="let point of equityCurve.points">
                        <td class="px-4 py-2 text-sm">{{ point.date | date:'dd/MM/yyyy' }}</td>
                        <td class="px-4 py-2 text-right text-sm font-medium">{{ point.portfolioValue | vndCurrency }}</td>
                        <td class="px-4 py-2 text-right text-sm">{{ point.cashBalance | vndCurrency }}</td>
                        <td class="px-4 py-2 text-right text-sm">{{ point.investedValue | vndCurrency }}</td>
                        <td class="px-4 py-2 text-right text-sm" [class.text-green-600]="point.unrealizedPnL > 0" [class.text-red-600]="point.unrealizedPnL < 0">{{ point.unrealizedPnL | vndCurrency }}</td>
                        <td class="px-4 py-2 text-right text-sm"
                          [class.text-green-600]="point.dailyReturn > 0"
                          [class.text-red-600]="point.dailyReturn < 0">
                          {{ point.dailyReturn > 0 ? '+' : '' }}{{ point.dailyReturn | number:'1.2-2' }}%
                        </td>
                        <td class="px-4 py-2 text-right text-sm font-medium"
                          [class.text-green-600]="point.cumulativeReturn > 0"
                          [class.text-red-600]="point.cumulativeReturn < 0">
                          {{ point.cumulativeReturn > 0 ? '+' : '' }}{{ point.cumulativeReturn | number:'1.2-2' }}%
                        </td>
                      </tr>
                    </tbody>
                  </table>
                </div>
              </div>
              <div *ngIf="!equityCurve || equityCurve.points.length === 0" class="text-center py-8 text-gray-500">
                <span *ngIf="selectedPortfolioId">Chưa có dữ liệu equity curve. Hãy chụp snapshot hàng ngày để tạo dữ liệu.</span>
                <span *ngIf="!selectedPortfolioId">Chọn danh mục để xem equity curve</span>
              </div>
            </div>

            <!-- Monthly Returns Tab -->
            <div *ngIf="activeTab === 'monthly'" data-testid="monthly-tab">
              <div class="flex flex-wrap items-center justify-between gap-2 mb-4">
                <h3 class="text-lg font-semibold">Lợi nhuận theo Tháng</h3>
                <button *ngIf="selectedMonth" type="button" data-testid="monthly-ai-summary" (click)="showMonthlyAi = true"
                  class="bg-purple-600 hover:bg-purple-700 text-white text-sm font-medium rounded-lg px-3 py-1.5 min-h-[44px] transition-colors">
                  🤖 AI Tổng kết {{ monthLabel(selectedMonth) }}
                </button>
              </div>
              <div *ngIf="selectedMonth && monthlyKpis" class="grid grid-cols-2 md:grid-cols-5 gap-3 mb-6" data-testid="monthly-kpis">
                <div class="bg-blue-50 border border-blue-200 rounded-lg p-3 text-center" data-testid="kpi-selected-month">
                  <div class="text-xs text-gray-500">{{ monthLabel(selectedMonth) }} (đang chọn)</div>
                  <div class="text-xl font-bold" [class.text-green-600]="selectedMonthReturn >= 0" [class.text-red-600]="selectedMonthReturn < 0">{{ pctVi(selectedMonthReturn) }}</div>
                </div>
                <div class="bg-white border border-gray-200 rounded-lg p-3 text-center">
                  <div class="text-xs text-gray-500">Tháng lãi</div>
                  <div class="text-xl font-bold text-green-600" data-testid="kpi-profit-months">{{ monthlyKpis.profit }}</div>
                </div>
                <div class="bg-white border border-gray-200 rounded-lg p-3 text-center">
                  <div class="text-xs text-gray-500">Tháng lỗ</div>
                  <div class="text-xl font-bold text-red-600" data-testid="kpi-losing-months">{{ monthlyKpis.losing }}</div>
                </div>
                <div class="bg-white border border-gray-200 rounded-lg p-3 text-center">
                  <div class="text-xs text-gray-500">Tháng tốt nhất</div>
                  <div class="text-lg font-bold" [class.text-green-600]="monthlyKpis.best >= 0" [class.text-red-600]="monthlyKpis.best < 0" data-testid="kpi-best-month">{{ pctVi(monthlyKpis.best) }}</div>
                </div>
                <div class="bg-white border border-gray-200 rounded-lg p-3 text-center">
                  <div class="text-xs text-gray-500">Tháng xấu nhất</div>
                  <div class="text-lg font-bold" [class.text-green-600]="monthlyKpis.worst >= 0" [class.text-red-600]="monthlyKpis.worst < 0" data-testid="kpi-worst-month">{{ pctVi(monthlyKpis.worst) }}</div>
                </div>
              </div>
              <p *ngIf="monthlyReturns && monthlyReturns.returns.length > 0" class="mb-2 text-xs text-gray-500">Bấm một ô trong bảng để chọn tháng cho nút AI Tổng kết.</p>
              <div *ngIf="monthlyReturns && monthlyReturns.returns.length > 0" class="mb-6">
                <div class="bg-gray-50 rounded-lg p-4 h-64">
                  <canvas #monthlyBarCanvas></canvas>
                </div>
              </div>
              <div *ngIf="monthlyReturns && monthlyReturns.returns.length > 0">
                <div class="overflow-x-auto">
                  <table class="min-w-full divide-y divide-gray-200">
                    <thead class="bg-gray-50">
                      <tr>
                        <th class="px-3 py-3 text-left text-xs font-medium text-gray-500 uppercase">Năm</th>
                        <th *ngFor="let m of months" class="px-3 py-3 text-center text-xs font-medium text-gray-500 uppercase">{{ m }}</th>
                      </tr>
                    </thead>
                    <tbody class="bg-white divide-y divide-gray-200">
                      <tr *ngFor="let year of monthlyReturns.years">
                        <td class="px-3 py-2 font-medium text-sm">{{ year }}</td>
                        <td *ngFor="let monthNum of monthNumbers" class="px-3 py-2 text-center text-sm">
                          <button type="button" *ngIf="getMonthlyReturn(year, monthNum) !== null"
                            [attr.data-testid]="'month-cell-' + year + '-' + monthNum"
                            [attr.aria-pressed]="isSelectedMonth(year, monthNum)"
                            [attr.aria-label]="'Chọn tháng ' + monthNum + '/' + year"
                            (click)="selectMonth(year, monthNum)"
                            class="px-2 py-1 rounded text-xs font-medium cursor-pointer min-h-[32px]"
                            [class.ring-2]="isSelectedMonth(year, monthNum)" [class.ring-blue-500]="isSelectedMonth(year, monthNum)"
                            [class.bg-green-100]="(getMonthlyReturn(year, monthNum) || 0) > 0"
                            [class.text-green-700]="(getMonthlyReturn(year, monthNum) || 0) > 0"
                            [class.bg-red-100]="(getMonthlyReturn(year, monthNum) || 0) < 0"
                            [class.text-red-700]="(getMonthlyReturn(year, monthNum) || 0) < 0"
                            [class.bg-gray-100]="(getMonthlyReturn(year, monthNum) || 0) === 0"
                            [class.text-gray-700]="(getMonthlyReturn(year, monthNum) || 0) === 0">
                            {{ getMonthlyReturn(year, monthNum) | number:'1.1-1' }}%
                          </button>
                          <span *ngIf="getMonthlyReturn(year, monthNum) === null" class="text-gray-300">-</span>
                        </td>
                      </tr>
                    </tbody>
                  </table>
                </div>
              </div>
              <div *ngIf="!monthlyReturns || monthlyReturns.returns.length === 0" class="text-center py-8 text-gray-500">
                <span *ngIf="selectedPortfolioId">Chưa đủ dữ liệu. Cần ít nhất 2 tháng snapshot để hiển thị.</span>
                <span *ngIf="!selectedPortfolioId">Chọn danh mục để xem lợi nhuận theo tháng</span>
              </div>
            </div>

            <!-- So sánh với tiết kiệm Tab -->
            <div *ngIf="activeTab === 'vs-savings'">
              <div class="flex items-center justify-between mb-4 flex-wrap gap-2">
                <h3 class="text-lg font-semibold">So sánh hiệu suất với tiết kiệm</h3>

                <div class="flex items-center gap-1 text-xs">
                  <button (click)="useRatePreset('my-savings')"
                          [class.bg-blue-600]="ratePreset === 'my-savings'"
                          [class.text-white]="ratePreset === 'my-savings'"
                          [class.bg-gray-200]="ratePreset !== 'my-savings'"
                          class="px-3 py-1 rounded">
                    Sổ của tôi
                  </button>
                  <button (click)="useRatePreset('market-top')"
                          [class.bg-blue-600]="ratePreset === 'market-top'"
                          [class.text-white]="ratePreset === 'market-top'"
                          [class.bg-gray-200]="ratePreset !== 'market-top'"
                          class="px-3 py-1 rounded">
                    Cao nhất thị trường
                  </button>
                  <button (click)="useRatePreset('manual')"
                          [class.bg-blue-600]="ratePreset === 'manual'"
                          [class.text-white]="ratePreset === 'manual'"
                          [class.bg-gray-200]="ratePreset !== 'manual'"
                          class="px-3 py-1 rounded">
                    Tự nhập
                  </button>
                </div>
              </div>

              <div *ngIf="comparison as c" class="space-y-3">
                <div class="flex items-center gap-3 text-xs text-gray-600 flex-wrap">
                  <span>Lãi suất đang dùng:
                    <span class="text-gray-900 font-semibold">{{ (displayRate * 100) | number:'1.2-2' }}%/năm</span>
                  </span>
                  <input *ngIf="ratePreset === 'manual'" type="number" min="0" max="30" step="0.1"
                         [(ngModel)]="manualRatePercent"
                         (ngModelChange)="onManualRateChange()"
                         class="w-20 bg-white border border-gray-300 rounded px-2 py-1" />
                  <span *ngIf="c.rateSource === 'user-savings-avg'" class="text-gray-500">
                    (dựa trên {{ c.savingsAccountsCounted }}/{{ c.savingsAccountsTotal }} sổ có nhập lãi suất)
                  </span>
                  <span *ngIf="ratePreset === 'market-top'" class="text-amber-600"
                        title="Chỉ tham khảo — bạn không thực sự được lãi suất này trừ khi chọn đúng ngân hàng đó">
                    ⚠ Chỉ tham khảo
                  </span>
                </div>

                <div class="grid grid-cols-1 sm:grid-cols-3 gap-3">
                  <div class="bg-gray-50 rounded p-3">
                    <div class="text-[10px] text-gray-500">Danh mục thực tế</div>
                    <div class="text-base font-semibold">{{ c.actualValue | vndCurrency }}</div>
                  </div>
                  <div class="bg-gray-50 rounded p-3">
                    <div class="text-[10px] text-gray-500">Nếu gửi tiết kiệm</div>
                    <div class="text-base font-semibold">{{ displayHypothetical | vndCurrency }}</div>
                  </div>
                  <div class="rounded p-3"
                       [class.bg-green-100]="displayOpportunityCostPercent > 2"
                       [class.bg-red-100]="displayOpportunityCostPercent < -2"
                       [class.bg-gray-100]="displayOpportunityCostPercent >= -2 && displayOpportunityCostPercent <= 2">
                    <div class="text-[10px] text-gray-600">Chênh lệch</div>
                    <div class="text-base font-semibold">
                      {{ displayOpportunityCost >= 0 ? '+' : '' }}{{ displayOpportunityCost | vndCurrency }}
                    </div>
                    <div class="text-[10px] text-gray-600">
                      ({{ displayOpportunityCostPercent > 0 ? '+' : '' }}{{ displayOpportunityCostPercent | number:'1.1-1' }}%)
                    </div>
                  </div>
                </div>

                <div *ngIf="c.alphaAnnualized !== null" class="text-sm">
                  <span class="text-gray-600" title="Chênh lệch hiệu suất hàng năm giữa danh mục và tiết kiệm">
                    Chênh lệch hiệu suất năm:
                  </span>
                  <span class="font-semibold ml-1"
                        [class.text-green-600]="(c.alphaAnnualized ?? 0) > 0.02"
                        [class.text-red-600]="(c.alphaAnnualized ?? 0) < -0.02"
                        [class.text-gray-600]="absValue(c.alphaAnnualized ?? 0) <= 0.02">
                    {{ (c.alphaAnnualized ?? 0) * 100 > 0 ? '+' : '' }}{{ (c.alphaAnnualized ?? 0) * 100 | number:'1.1-1' }}%/năm
                  </span>
                </div>
                <div *ngIf="c.alphaAnnualized === null && c.periodReturnDiff !== null" class="text-xs text-gray-500">
                  Dưới 1 năm — chưa chuẩn hoá/năm. Chênh lệch tổng kỳ:
                  <span class="font-semibold">
                    {{ (c.periodReturnDiff ?? 0) * 100 > 0 ? '+' : '' }}{{ (c.periodReturnDiff ?? 0) * 100 | number:'1.1-1' }}%
                  </span>
                </div>

                <div class="text-[10px] text-gray-500 italic mt-2">
                  * Đây không phải là lời khuyên đầu tư. Kết quả mang tính tham khảo.
                </div>
              </div>
              <div *ngIf="!comparison && selectedPortfolioId" class="text-center py-8 text-gray-500">
                Đang tải dữ liệu so sánh…
              </div>
              <div *ngIf="!selectedPortfolioId" class="text-center py-8 text-gray-500">
                Chọn danh mục để xem so sánh
              </div>
            </div>
          </div>
        </div>
      </div>
    </div>

    <app-ai-chat-panel [(isOpen)]="showMonthlyAi" title="AI Tổng kết Tháng" useCase="monthly-summary" [contextData]="aiMonthContext()"></app-ai-chat-panel>
  `,
  styles: []
})
export class AnalyticsComponent implements OnInit, OnDestroy {
  @ViewChild('pnlBarCanvas') pnlBarCanvas!: ElementRef<HTMLCanvasElement>;
  @ViewChild('pieCanvas') pieCanvas!: ElementRef<HTMLCanvasElement>;
  @ViewChild('equityCurveCanvas') equityCurveCanvas!: ElementRef<HTMLCanvasElement>;
  @ViewChild('monthlyBarCanvas') monthlyBarCanvas!: ElementRef<HTMLCanvasElement>;

  private pnlBarChart: Chart | null = null;
  private pieChart: Chart | null = null;
  private equityCurveChart: Chart | null = null;
  private monthlyBarChart: Chart | null = null;

  summary: OverallPnLSummary | null = null;
  topHoldings: PositionPnL[] = [];
  performanceData: PerformanceSummary | null = null;
  riskData: PortfolioRiskSummary | null = null;
  isLoading = true;
  portfolioIds: string[] = [];
  portfolioOptions: { id: string; name: string }[] = [];
  selectedPortfolioId = '';

  // Advanced analytics properties
  portfolios: PortfolioSummary[] = [];
  advPerformance: AdvPerformanceSummary | null = null;
  equityCurve: EquityCurveData | null = null;
  monthlyReturns: MonthlyReturnsData | null = null;
  adjustedReturn: AdjustedReturn | null = null;
  flowHistory: CapitalFlowItem[] = [];
  activeTab = 'overview';
  /** Tháng đang chọn ở tab Theo tháng (mặc định: tháng mới nhất có dữ liệu); điều khiển nút AI Tổng kết. */
  selectedMonth: { year: number; month: number } | null = null;
  showMonthlyAi = false;
  /** Danh mục đang được nạp dữ liệu nâng cao (chế độ "tất cả danh mục" nạp danh mục đầu tiên). */
  private loadedPortfolioId = '';
  private monthAi: { portfolioId: string; year?: number; month?: number } = { portfolioId: '' };
  private querySub: Subscription | null = null;

  // Savings comparison state
  comparison: SavingsComparisonDto | null = null;
  ratePreset: 'my-savings' | 'market-top' | 'manual' = 'my-savings';
  manualRatePercent: number | null = null;
  private bankRates: BankRateSnapshot | null = null;
  displayRate = 0.05;
  displayHypothetical = 0;
  displayOpportunityCost = 0;
  displayOpportunityCostPercent = 0;

  tabs = [
    { key: 'overview', label: 'Tổng quan' },
    { key: 'trades', label: 'Thống kê GD' },
    { key: 'equity', label: 'Equity Curve' },
    { key: 'monthly', label: 'Theo tháng' },
    { key: 'vs-savings', label: 'So sánh với tiết kiệm' }
  ];

  months = ['T1', 'T2', 'T3', 'T4', 'T5', 'T6', 'T7', 'T8', 'T9', 'T10', 'T11', 'T12'];
  monthNumbers = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12];

  constructor(
    private pnlService: PnlService,
    private analyticsService: AnalyticsService,
    private advancedAnalyticsService: AdvancedAnalyticsService,
    private portfolioService: PortfolioService,
    private capitalFlowService: CapitalFlowService,
    private route: ActivatedRoute,
    private router: Router
  ) {
    // Đổi chế độ sáng/tối: đặt lại màu mặc định của Chart.js rồi vẽ lại các biểu đồ đang có
    effect(() => {
      const theme = this.themeService.theme();
      untracked(() => {
        applyChartJsDefaults(Chart, theme);
        this.rerenderCharts();
      });
    });
  }

  private readonly themeService = inject(ThemeService);

  private get chartColors() {
    return chartJsColors(this.themeService.theme());
  }

  /** Vẽ lại các biểu đồ đã có (đổi chế độ giao diện); chart chưa từng vẽ thì để luồng bình thường vẽ khi có dữ liệu. */
  private rerenderCharts(): void {
    if (this.pnlBarChart) this.renderPnLBarChart();
    if (this.pieChart) this.renderPieChart();
    if (this.equityCurveChart) this.renderEquityCurveChart();
    if (this.monthlyBarChart) this.renderMonthlyBarChart();
  }

  ngOnInit(): void {
    // Liên kết sâu: ?portfolioId=..&tab=... Lần đầu đặt TRƯỚC loadAnalyticsData (nó đọc selectedPortfolioId); các lần điều hướng sau
    // (cùng trang, đổi ?tab) chỉ đổi tab. Tab lạ bị bỏ qua.
    let first = true;
    this.querySub = this.route.queryParamMap.subscribe(query => {
      const tab = query.get('tab');
      const validTab = tab && this.tabs.some(t => t.key === tab) ? tab : null;
      if (first) {
        first = false;
        const portfolioId = query.get('portfolioId');
        if (portfolioId) this.selectedPortfolioId = portfolioId;
        if (validTab) this.activeTab = validTab;
      } else if (validTab && validTab !== this.activeTab) {
        this.onTabChange(validTab);
      }
    });
    this.portfolioService.getAll().subscribe({
      next: (data) => {
        this.portfolios = data;
      }
    });
    this.loadAnalyticsData();
  }

  private loadAnalyticsData(): void {
    this.isLoading = true;
    this.pnlService.getSummary().subscribe({
      next: (data) => {
        this.summary = data;
        this.topHoldings = data.portfolios
          .flatMap(p => p.positions ?? [])
          .filter(pos => pos && pos.symbol)
          .sort((a, b) => (b.marketValue ?? 0) - (a.marketValue ?? 0));

        this.portfolioIds = data.portfolios.map(p => p.portfolioId);
        this.portfolioOptions = data.portfolios.map(p => ({ id: p.portfolioId, name: p.portfolioName }));
        // portfolioId từ liên kết sâu chỉ được giữ khi nằm trong danh sách đã tải; lạ thì về lựa chọn mặc định.
        if (this.selectedPortfolioId && !this.portfolioIds.includes(this.selectedPortfolioId)) this.selectedPortfolioId = '';

        // Load performance metrics for the first portfolio (or selected)
        if (this.portfolioIds.length > 0) {
          const targetId = this.selectedPortfolioId || this.portfolioIds[0];
          this.loadMetrics(targetId);
          this.loadAdvancedData(targetId);
        }
        this.isLoading = false;
        this.renderOverviewCharts();
      },
      error: () => {
        this.isLoading = false;
      }
    });
  }

  private loadMetrics(portfolioId: string): void {
    this.analyticsService.getPerformance(portfolioId).subscribe({
      next: (data) => this.performanceData = data,
      error: () => this.performanceData = null
    });

    this.analyticsService.getRiskSummary(portfolioId).subscribe({
      next: (data) => this.riskData = data,
      error: () => this.riskData = null
    });
  }

  private loadAdvancedData(portfolioId: string): void {
    this.loadedPortfolioId = portfolioId;
    this.selectedMonth = null;   // tháng chọn thuộc danh mục cũ: bỏ ngay, tránh ghép danh mục mới với tháng cũ
    this.refreshMonthAi();
    this.advancedAnalyticsService.getPerformance(portfolioId).subscribe({
      next: (data) => this.advPerformance = data,
      error: () => this.advPerformance = null
    });

    this.advancedAnalyticsService.getEquityCurve(portfolioId).subscribe({
      next: (data) => {
        this.equityCurve = data;
        if (this.activeTab === 'equity') setTimeout(() => this.renderEquityCurveChart());
      },
      error: () => this.equityCurve = null
    });

    this.advancedAnalyticsService.getMonthlyReturns(portfolioId).subscribe({
      next: (data) => {
        if (portfolioId !== this.loadedPortfolioId) return;   // phản hồi của danh mục đã bỏ, về muộn
        this.monthlyReturns = data;
        this.syncSelectedMonth();
        if (this.activeTab === 'monthly') setTimeout(() => this.renderMonthlyBarChart());
      },
      error: () => { if (portfolioId !== this.loadedPortfolioId) return; this.monthlyReturns = null; this.syncSelectedMonth(); }
    });

    // Load TWR/MWR
    this.capitalFlowService.getTimeWeightedReturn(portfolioId).pipe(catchError(() => of(null))).subscribe(data => {
      this.adjustedReturn = data;
    });

    // Load flow history for equity curve markers
    this.capitalFlowService.getFlowHistory(portfolioId).pipe(catchError(() => of(null))).subscribe(history => {
      this.flowHistory = history?.flows || [];
      if (this.activeTab === 'equity' && this.equityCurve) {
        setTimeout(() => this.renderEquityCurveChart());
      }
    });
  }

  onTabChange(tabKey: string): void {
    this.activeTab = tabKey;
    setTimeout(() => {
      if (tabKey === 'overview') this.renderOverviewCharts();
      if (tabKey === 'equity') this.renderEquityCurveChart();
      if (tabKey === 'monthly') this.renderMonthlyBarChart();
      if (tabKey === 'vs-savings' && this.selectedPortfolioId && !this.comparison) {
        this.loadSavingsComparison();
      }
    });
  }

  loadSavingsComparison(rate?: number): void {
    if (!this.selectedPortfolioId) return;
    this.advancedAnalyticsService.getSavingsComparison(this.selectedPortfolioId, rate).subscribe({
      next: (dto) => {
        this.comparison = dto;
        this.displayRate = dto.usedRate;
        this.displayHypothetical = dto.hypotheticalValue;
        this.displayOpportunityCost = dto.opportunityCost;
        this.displayOpportunityCostPercent = dto.opportunityCostPercent ?? 0;
      },
      error: (err) => {
        console.error('Load savings comparison failed', err);
        this.comparison = null;
      },
    });
  }

  useRatePreset(preset: 'my-savings' | 'market-top' | 'manual'): void {
    this.ratePreset = preset;
    if (preset === 'my-savings') {
      this.loadSavingsComparison();  // rate=null → backend resolves
    } else if (preset === 'market-top') {
      if (this.bankRates) {
        this.applyTopMarketRate();
      } else {
        this.advancedAnalyticsService.getBankRates().subscribe({
          next: (snap) => { this.bankRates = snap; this.applyTopMarketRate(); },
          error: (err) => console.error('Load bank rates failed', err),
        });
      }
    } else if (preset === 'manual') {
      // Seed with current rate; user will edit
      this.manualRatePercent = Math.round(this.displayRate * 1000) / 10;  // 0.05 → 5.0
    }
  }

  private applyTopMarketRate(): void {
    if (!this.bankRates) return;
    const top12 = this.bankRates.topByTerm[12];
    if (!top12) return;
    // ratePercent (VD: 7.6) → decimal rate (0.076). Client-side recompute derived metrics.
    this.recomputeWithRate(top12.ratePercent / 100);
  }

  onManualRateChange(): void {
    if (this.manualRatePercent == null) return;
    const clamped = Math.max(0, Math.min(30, this.manualRatePercent));
    if (clamped !== this.manualRatePercent) {
      this.manualRatePercent = clamped;  // write back so UI reflects the clamped value
    }
    this.recomputeWithRate(clamped / 100);
  }

  /**
   * Client-side recompute hypothetical balance + derived metrics when rate changes.
   * Uses flows from backend — no network round-trip. Mirrors server math (monthly compound, running balance).
   */
  private recomputeWithRate(annualRate: number): void {
    if (!this.comparison) return;
    this.displayRate = annualRate;
    const flows = this.comparison.flows;
    if (flows.length === 0) {
      this.displayHypothetical = 0;
      this.displayOpportunityCost = this.comparison.actualValue;
      this.displayOpportunityCostPercent = 0;
      return;
    }
    const asOf = new Date(this.comparison.asOf);
    const monthlyRate = annualRate / 12;
    const DAYS_PER_MONTH = 365.25 / 12;
    let balance = 0;
    let prev: Date | null = null;

    for (const f of flows) {
      const fDate = new Date(f.date);
      if (prev) {
        const months = (fDate.getTime() - prev.getTime()) / (1000 * 86400) / DAYS_PER_MONTH;
        balance *= Math.pow(1 + monthlyRate, months);
      }
      balance += f.signedAmount;
      prev = fDate;
    }
    if (prev && prev < asOf) {
      const months = (asOf.getTime() - prev.getTime()) / (1000 * 86400) / DAYS_PER_MONTH;
      balance *= Math.pow(1 + monthlyRate, months);
    }

    this.displayHypothetical = balance;
    this.displayOpportunityCost = this.comparison.actualValue - balance;
    this.displayOpportunityCostPercent = balance > 0
      ? (this.displayOpportunityCost / balance) * 100
      : 0;
  }

  absValue(n: number): number {
    return Math.abs(n);
  }

  onPortfolioChangeNew(): void {
    if (this.selectedPortfolioId) {
      this.loadMetrics(this.selectedPortfolioId);
      this.loadAdvancedData(this.selectedPortfolioId);
      // Filter holdings for selected portfolio
      const portfolio = this.summary?.portfolios.find(p => p.portfolioId === this.selectedPortfolioId);
      this.topHoldings = (portfolio?.positions ?? [])
        .filter(pos => pos && pos.symbol)
        .sort((a, b) => (b.marketValue ?? 0) - (a.marketValue ?? 0));
    } else {
      // Show all
      this.topHoldings = (this.summary?.portfolios ?? [])
        .flatMap(p => p.positions ?? [])
        .filter(pos => pos && pos.symbol)
        .sort((a, b) => (b.marketValue ?? 0) - (a.marketValue ?? 0));
      this.advPerformance = null;
      this.equityCurve = null;
      this.monthlyReturns = null;
      if (this.portfolioIds.length > 0) {
        this.loadMetrics(this.portfolioIds[0]);
        this.loadAdvancedData(this.portfolioIds[0]);
      }
    }
  }

  get totalPnLPercent(): number {
    return this.summary?.totalPnLPercent || 0;
  }

  get totalPnL(): number {
    return this.summary?.totalPnL || 0;
  }

  private positionColors = ['#3B82F6', '#10B981', '#F59E0B', '#EF4444', '#8B5CF6', '#EC4899', '#06B6D4', '#84CC16'];

  getPositionColor(index: number): string {
    return this.positionColors[index % this.positionColors.length];
  }

  getHoldingPercent(marketValue: number): string {
    const total = this.summary?.totalMarketValue || 0;
    if (total === 0) return '0.00';
    return ((marketValue / total) * 100).toFixed(2);
  }

  /** Giữ tháng đang chọn nếu còn trong dữ liệu, không thì chọn tháng mới nhất có dữ liệu; không có dữ liệu thì null. */
  private syncSelectedMonth(): void {
    const items = this.monthlyReturns?.returns ?? [];
    if (items.length === 0) {
      this.selectedMonth = null;
    } else if (!this.selectedMonth || !items.some(r => r.year === this.selectedMonth!.year && r.month === this.selectedMonth!.month)) {
      const latest = items.reduce((a, b) => (b.year > a.year || (b.year === a.year && b.month > a.month) ? b : a));
      this.selectedMonth = { year: latest.year, month: latest.month };
    }
    this.refreshMonthAi();
  }

  selectMonth(year: number, month: number): void {
    this.selectedMonth = { year, month };
    this.refreshMonthAi();
  }

  isSelectedMonth(year: number, month: number): boolean {
    return this.selectedMonth?.year === year && this.selectedMonth?.month === month;
  }

  monthLabel(m: { year: number; month: number }): string {
    return `Tháng ${m.month}/${m.year}`;
  }

  get selectedMonthReturn(): number {
    return this.selectedMonth ? this.getMonthlyReturn(this.selectedMonth.year, this.selectedMonth.month) ?? 0 : 0;
  }

  /** KPI thật từ lợi suất từng tháng (không có số liệu giao dịch theo tháng: backend không tính được). */
  get monthlyKpis(): { profit: number; losing: number; best: number; worst: number } | null {
    const values = (this.monthlyReturns?.returns ?? []).map(r => r.returnPercent);
    if (values.length === 0) return null;
    return {
      profit: values.filter(v => v > 0).length,
      losing: values.filter(v => v < 0).length,
      best: Math.max(...values),
      worst: Math.min(...values)
    };
  }

  /** Phần trăm kiểu Việt (dấu phẩy thập phân), có dấu + khi dương. */
  pctVi(n: number): string {
    const text = new Intl.NumberFormat('vi-VN', { minimumFractionDigits: 2, maximumFractionDigits: 2 }).format(n);
    const zero = /^[-−]?0,00$/.test(text);   // -0 và số âm làm tròn về 0 không được hiện "-0,00%"
    return `${n > 0 && !zero ? '+' : ''}${zero ? '0,00' : text}%`;
  }

  /** Ngữ cảnh cho khung AI Tổng kết; trả cùng một đối tượng cho tới khi đổi tháng/danh mục (tránh đổi liên tục ở kiểm tra thay đổi). */
  aiMonthContext(): { portfolioId: string; year?: number; month?: number } {
    return this.monthAi;
  }

  private refreshMonthAi(): void {
    this.monthAi = { portfolioId: this.loadedPortfolioId, year: this.selectedMonth?.year, month: this.selectedMonth?.month };
  }

  getMonthlyReturn(year: number, month: number): number | null {
    if (!this.monthlyReturns) return null;
    const item = this.monthlyReturns.returns.find(r => r.year === year && r.month === month);
    return item ? item.returnPercent : null;
  }

  ngOnDestroy(): void {
    this.querySub?.unsubscribe();
    this.destroyCharts();
  }

  private destroyCharts(): void {
    this.pnlBarChart?.destroy();
    this.pieChart?.destroy();
    this.equityCurveChart?.destroy();
    this.monthlyBarChart?.destroy();
  }

  private renderOverviewCharts(): void {
    setTimeout(() => {
      this.renderPnLBarChart();
      this.renderPieChart();
    });
  }

  private renderPnLBarChart(): void {
    if (!this.pnlBarCanvas?.nativeElement || this.topHoldings.length === 0) return;
    this.pnlBarChart?.destroy();

    const labels = this.topHoldings.slice(0, 10).map(h => h.symbol);
    const data = this.topHoldings.slice(0, 10).map(h => h.totalPnL ?? h.unrealizedPnL ?? 0);
    const colors = data.map(v => v >= 0 ? 'rgba(16, 185, 129, 0.8)' : 'rgba(239, 68, 68, 0.8)');

    this.pnlBarChart = new Chart(this.pnlBarCanvas.nativeElement, {
      type: 'bar',
      data: {
        labels,
        datasets: [{
          label: 'Lãi/Lỗ (VND)',
          data,
          backgroundColor: colors,
          borderRadius: 4
        }]
      },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        plugins: {
          legend: { display: false },
          tooltip: {
            callbacks: {
              label: (ctx) => this.formatVnd(ctx.parsed.y ?? 0)
            }
          }
        },
        scales: {
          y: {
            ticks: {
              callback: (v) => this.formatVndShort(Number(v))
            },
            grid: { color: this.chartColors.grid }
          },
          x: { grid: { display: false } }
        }
      }
    });
  }

  private renderPieChart(): void {
    if (!this.pieCanvas?.nativeElement || this.topHoldings.length === 0) return;
    this.pieChart?.destroy();

    const labels = this.topHoldings.slice(0, 8).map(h => h.symbol);
    const data = this.topHoldings.slice(0, 8).map(h => h.marketValue);

    this.pieChart = new Chart(this.pieCanvas.nativeElement, {
      type: 'doughnut',
      data: {
        labels,
        datasets: [{
          data,
          backgroundColor: this.positionColors,
          borderWidth: 2,
          borderColor: this.chartColors.slice
        }]
      },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        plugins: {
          legend: {
            position: 'right',
            labels: { padding: 12, usePointStyle: true, pointStyle: 'circle' }
          },
          tooltip: {
            callbacks: {
              label: (ctx) => {
                const total = (ctx.dataset.data as number[]).reduce((a, b) => a + b, 0);
                const pct = total > 0 ? ((ctx.parsed / total) * 100).toFixed(1) : '0';
                return `${ctx.label}: ${this.formatVnd(ctx.parsed)} (${pct}%)`;
              }
            }
          }
        }
      }
    });
  }

  renderEquityCurveChart(): void {
    if (!this.equityCurveCanvas?.nativeElement || !this.equityCurve?.points?.length) return;
    this.equityCurveChart?.destroy();

    const points = this.equityCurve.points;
    const labels = points.map(p => new Date(p.date).toLocaleDateString('vi-VN', { day: '2-digit', month: '2-digit' }));
    const values = points.map(p => p.portfolioValue);

    // Build datasets with flow markers
    const datasets: any[] = [{
      label: 'Giá trị danh mục',
      data: values,
      borderColor: '#3B82F6',
      backgroundColor: 'rgba(59, 130, 246, 0.1)',
      fill: true,
      tension: 0,
      pointRadius: points.length > 30 ? 0 : 3,
      pointHoverRadius: 5,
      borderWidth: 2
    }];

    if (this.flowHistory.length > 0) {
      const depositData: (number | null)[] = new Array(labels.length).fill(null);
      const withdrawData: (number | null)[] = new Array(labels.length).fill(null);
      for (const flow of this.flowHistory) {
        const flowLabel = new Date(flow.flowDate).toLocaleDateString('vi-VN', { day: '2-digit', month: '2-digit' });
        const idx = labels.indexOf(flowLabel);
        if (idx === -1) continue;
        const isInflow = ['Deposit', 'Dividend', 'Interest'].includes(flow.type);
        if (isInflow) depositData[idx] = values[idx];
        else withdrawData[idx] = values[idx];
      }
      if (depositData.some(d => d !== null)) {
        datasets.push({
          label: 'Nạp tiền / Cổ tức',
          data: depositData,
          pointRadius: 7, pointHoverRadius: 9,
          pointStyle: 'triangle',
          backgroundColor: '#10b981', borderColor: '#059669',
          showLine: false, borderWidth: 1
        });
      }
      if (withdrawData.some(d => d !== null)) {
        datasets.push({
          label: 'Rút tiền / Phí',
          data: withdrawData,
          pointRadius: 7, pointHoverRadius: 9,
          pointStyle: 'triangle', rotation: 180,
          backgroundColor: '#ef4444', borderColor: '#dc2626',
          showLine: false, borderWidth: 1
        });
      }
    }

    this.equityCurveChart = new Chart(this.equityCurveCanvas.nativeElement, {
      type: 'line',
      data: {
        labels,
        datasets
      },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        plugins: {
          legend: { display: false },
          tooltip: {
            callbacks: {
              // Dòng của đường giá trị: đủ các cột của bảng snapshot cũ; dòng của dấu nạp/rút giữ nhãn riêng.
              label: (ctx) => ctx.datasetIndex === 0 && points[ctx.dataIndex]
                ? this.tooltipLines(points[ctx.dataIndex])
                : `${ctx.dataset.label}: ${this.formatVnd(ctx.parsed.y ?? 0)}`
            }
          }
        },
        // Đường có thể trên 30 điểm (chấm ẩn): tìm điểm theo trục x, không đòi trúng đúng chấm.
        interaction: { mode: 'index', intersect: false },
        onClick: (_evt, elements) => {
          const hit = elements.find(e => e.datasetIndex === 0);
          if (hit) this.openSnapshotAt(hit.index);
        },
        scales: {
          y: {
            ticks: { callback: (v) => this.formatVndShort(Number(v)) },
            grid: { color: this.chartColors.grid }
          },
          x: {
            grid: { display: false },
            ticks: { maxTicksLimit: 10 }
          }
        }
      }
    });
  }

  renderMonthlyBarChart(): void {
    if (!this.monthlyBarCanvas?.nativeElement || !this.monthlyReturns?.returns?.length) return;
    this.monthlyBarChart?.destroy();

    const sorted = [...this.monthlyReturns.returns].sort((a, b) => {
      if (a.year !== b.year) return a.year - b.year;
      return a.month - b.month;
    });
    const labels = sorted.map(r => `T${r.month}/${r.year}`);
    const data = sorted.map(r => r.returnPercent);
    const colors = data.map(v => v >= 0 ? 'rgba(16, 185, 129, 0.8)' : 'rgba(239, 68, 68, 0.8)');

    this.monthlyBarChart = new Chart(this.monthlyBarCanvas.nativeElement, {
      type: 'bar',
      data: {
        labels,
        datasets: [{
          label: 'Lợi nhuận (%)',
          data,
          backgroundColor: colors,
          borderRadius: 4
        }]
      },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        plugins: {
          legend: { display: false },
          tooltip: {
            callbacks: {
              label: (ctx) => { const v = ctx.parsed.y ?? 0; return `${v >= 0 ? '+' : ''}${v.toFixed(2)}%`; }
            }
          }
        },
        scales: {
          y: {
            ticks: { callback: (v) => `${v}%` },
            grid: { color: this.chartColors.grid }
          },
          x: { grid: { display: false } }
        }
      }
    });
  }

  private formatVnd(value: number): string {
    if (Math.abs(value) >= 1e9) return (value / 1e9).toFixed(1) + ' tỷ';
    if (Math.abs(value) >= 1e6) return (value / 1e6).toFixed(1) + ' tr';
    if (Math.abs(value) >= 1e3) return (value / 1e3).toFixed(0) + 'k';
    return value.toLocaleString('vi-VN');
  }

  /** Nhãn trục giá: dưới 100 đơn vị (triệu/tỷ) giữ một chữ số thập phân để các mốc sát nhau không bị làm tròn thành cùng một nhãn. */
  formatVndShort(value: number): string {
    const scaled = (n: number) => (Math.abs(n) >= 100 ? n.toFixed(0) : n.toFixed(1).replace(/\.0$/, ''));
    if (Math.abs(value) >= 1e9) return scaled(value / 1e9) + 'B';
    if (Math.abs(value) >= 1e6) return scaled(value / 1e6) + 'M';
    if (Math.abs(value) >= 1e3) return scaled(value / 1e3) + 'K';
    return value.toString();
  }

  /** Các dòng chú giải của một điểm snapshot: mọi cột của bảng Lịch sử snapshot cũ. */
  tooltipLines(p: EquityCurvePoint): string[] {
    const vnd = (n: number) => new VndCurrencyPipe().transform(n);
    const pct = (n: number) => this.pctVi(n);
    return [
      `Giá trị: ${vnd(p.portfolioValue)}`,
      `Tiền mặt: ${vnd(p.cashBalance)}`,
      `Đầu tư: ${vnd(p.investedValue)}`,
      `Lãi/lỗ chưa thực hiện: ${vnd(p.unrealizedPnL)}`,
      `Lợi suất ngày (chưa loại trừ nạp/rút): ${pct(p.dailyReturn)}`,
      `Lợi suất tích luỹ: ${pct(p.cumulativeReturn)}`
    ];
  }

  /** Bấm một điểm: mở snapshot của NGÀY UTC đó ở trang Lịch sử snapshot (cắt 10 ký tự đầu chuỗi ISO, không qua Date nên không lệch múi giờ). */
  openSnapshotAt(index: number): void {
    const point = this.equityCurve?.points[index];
    if (!point || !this.selectedPortfolioId) return;
    this.router.navigate(['/snapshots'], { queryParams: { portfolioId: this.selectedPortfolioId, date: point.date.slice(0, 10) } });
  }
}
