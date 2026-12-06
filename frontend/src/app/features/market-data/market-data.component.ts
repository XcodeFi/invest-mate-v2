import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { forkJoin, of, Subscription } from 'rxjs';
import { catchError } from 'rxjs/operators';
import {
  MarketDataService, PatternCandidate, StockPrice, StockDetail, MarketOverview,
  TopFluctuation, TradingHistorySummary, StockSearchResult, TechnicalAnalysis, TechnicalSeries, SignalSetups
} from '../../core/services/market-data.service';
import { NotificationService } from '../../core/services/notification.service';
import { CompanyDossierService } from '../../core/services/company-dossier.service';
import { PositionsService } from '../../core/services/positions.service';
import { TradePlanService } from '../../core/services/trade-plan.service';
import { WatchlistService } from '../../core/services/watchlist.service';
import { VndCurrencyPipe } from '../../shared/pipes/vnd-currency.pipe';
import { UppercaseDirective } from '../../shared/directives/uppercase.directive';
import { AiChatPanelComponent } from '../../shared/components/ai-chat-panel/ai-chat-panel.component';
import { ChartFocusRequest, IndicatorChartComponent } from '../../shared/components/indicator-chart/indicator-chart.component';
import { ChartFullscreenComponent } from '../../shared/components/chart-fullscreen/chart-fullscreen.component';
import { GroupLayers, IndicatorChartCandles, IndicatorChartMarker } from '../../shared/components/indicator-chart/indicator-chart.types';
import { buildGroupLayers, TaGroup } from '../../shared/indicators/ta-group-layers';
import { firstStarredGroup } from '../../shared/indicators/ta-group-stars';
import { readNow } from '../../shared/indicators/indicator-guides';
import { IndicatorGroupBarComponent } from '../../shared/components/indicator-group-bar/indicator-group-bar.component';
import { IndicatorGuideComponent } from '../../shared/components/indicator-guide/indicator-guide.component';
import { TrendTemplateCardComponent } from '../../shared/components/trend-template-card/trend-template-card.component';
import { PatternCardComponent } from '../../shared/patterns/pattern-card.component';
import { PatternStatsCardComponent } from '../../shared/patterns/pattern-stats-card.component';
import { CurrentScenarioCardComponent } from '../../shared/patterns/current-scenario-card.component';
import { withPattern } from '../../shared/patterns/pattern-layers';
import { buildTrapMarkers } from '../../shared/patterns/trap-markers';
import { SeriesAdjustedNotesComponent } from '../../shared/components/series-adjusted-notes/series-adjusted-notes.component';
import { isLowRiskReward, LOW_RR_NOTE, stopLossMethodLabel } from './stop-loss-method';
import { SignalSetupsPanelComponent } from './signal-setups-panel/signal-setups-panel.component';
import { QUICK_BOARD_KEY, saveQuickBoardSymbols } from './quick-board-storage';
import { VnIndexPanelComponent } from './vn-index-panel/vn-index-panel.component';

/** Danh sách mặc định của Bảng giá nhanh khi chưa nhớ gì hoặc trình duyệt chặn lưu trữ (khoá lưu: quick-board-storage). */
const DEFAULT_QUICK_BOARD = 'VNM,FPT,VCB,HPG,MWG,VIC';

/** Một gợi ý xem nhanh: danh sách mã có sẵn, hoặc (watchlist) chỉ có id và tải chi tiết khi bấm. */
interface QuickChip { key: string; label: string; symbols?: string[]; watchlistId?: string; }

/** Chuẩn hoá danh sách mã: tách theo dấu phẩy, bỏ khoảng trắng, viết hoa, bỏ ô trống và trùng (giữ thứ tự xuất hiện đầu). */
function normalizeSymbols(input: string | readonly string[]): string[] {
  const parts = typeof input === 'string' ? input.split(',') : input;
  return [...new Set(parts.map(x => (x ?? '').trim().toUpperCase()).filter(x => x))];
}

@Component({
  selector: 'app-market-data',
  standalone: true,
  imports: [ChartFullscreenComponent, CommonModule, FormsModule, RouterLink, VndCurrencyPipe, UppercaseDirective, AiChatPanelComponent, IndicatorChartComponent,
    SignalSetupsPanelComponent, IndicatorGroupBarComponent, IndicatorGuideComponent, SeriesAdjustedNotesComponent, PatternCardComponent, PatternStatsCardComponent, CurrentScenarioCardComponent, TrendTemplateCardComponent, VnIndexPanelComponent],
  template: `
    <div class="container mx-auto px-4 py-6">
      <div class="flex flex-wrap items-baseline justify-between gap-2 mb-6">
        <h1 class="text-2xl font-bold text-gray-800">Dữ liệu Thị trường</h1>
        <a routerLink="/screener" data-testid="screener-header-link" class="text-sm text-blue-600 underline">Sàng lọc cổ phiếu →</a>
      </div>

      <app-vn-index-panel></app-vn-index-panel>

      <!-- Market Indexes (Overview) -->
      <div class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-4 gap-4 mb-8">
        <div *ngFor="let idx of marketOverview"
          class="bg-white rounded-lg shadow p-4 border-l-4 cursor-pointer hover:shadow-md transition-shadow"
          [class.border-green-500]="idx.change >= 0"
          [class.border-red-500]="idx.change < 0"
          (click)="selectIndex(idx.symbol)">
          <div class="flex justify-between items-start mb-1">
            <span class="text-sm font-semibold text-gray-700">{{ idx.symbol }}</span>
            <span class="text-xs px-2 py-0.5 rounded-full"
              [class.bg-green-100]="idx.change >= 0" [class.text-green-700]="idx.change >= 0"
              [class.bg-red-100]="idx.change < 0" [class.text-red-700]="idx.change < 0">
              {{ idx.changePercent >= 0 ? '+' : '' }}{{ idx.changePercent.toFixed(2) }}%
            </span>
          </div>
          <div class="text-2xl font-bold" [class.text-green-600]="idx.change >= 0" [class.text-red-600]="idx.change < 0">
            {{ formatNumber(idx.price) }}
          </div>
          <div class="flex items-center gap-1 mt-1">
            <span class="text-sm font-medium" [class.text-green-600]="idx.change >= 0" [class.text-red-600]="idx.change < 0">
              {{ idx.change >= 0 ? '+' : '' }}{{ formatNumber(idx.change) }}
            </span>
          </div>
          <div class="grid grid-cols-2 gap-x-3 mt-2 text-xs text-gray-500">
            <div>KL: {{ formatVolume(idx.totalVolume) }}</div>
            <div>GT: {{ formatBillion(idx.totalValue) }}</div>
            <div class="text-green-600">NN Mua: {{ formatBillion(idx.foreignBuyValue) }}</div>
            <div class="text-red-600">NN Bán: {{ formatBillion(idx.foreignSellValue) }}</div>
          </div>
        </div>
      </div>
      <div *ngIf="loadingOverview" class="text-center text-gray-400 mb-8">Đang tải chỉ số...</div>

      <!-- Stock Lookup (Detail) -->
      <div class="bg-white rounded-lg shadow p-6 mb-6">
        <h2 class="text-lg font-semibold text-gray-700 mb-4">Tra cứu cổ phiếu</h2>
        <div class="flex gap-3 mb-4">
          <div class="relative flex-1">
            <input type="text" [(ngModel)]="searchSymbol" appUppercase
              (keyup.enter)="lookupStock()"
              (input)="onSearchInput()"
              placeholder="Nhập mã CP (VD: VNM, FPT, VCB...)"
              class="w-full px-4 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-blue-500 focus:border-transparent">
            <!-- Search suggestions -->
            <div *ngIf="searchResults.length > 0" class="absolute z-10 w-full mt-1 bg-white border rounded-lg shadow-lg max-h-60 overflow-y-auto">
              <div *ngFor="let r of searchResults"
                (click)="selectSearchResult(r)"
                class="px-4 py-2 hover:bg-blue-50 cursor-pointer flex items-center gap-3 border-b last:border-b-0">
                <span class="font-bold text-blue-600 w-16">{{ r.symbol }}</span>
                <span class="text-sm text-gray-600 truncate">{{ r.companyName }}</span>
                <span class="text-xs text-gray-400 ml-auto">{{ r.exchange }}</span>
              </div>
            </div>
          </div>
          <button (click)="lookupStock()" [disabled]="loadingDetail"
            class="bg-blue-600 hover:bg-blue-700 text-white px-6 py-2 rounded-lg font-medium transition-colors disabled:opacity-50">
            {{ loadingDetail ? 'Đang tải...' : 'Tra cứu' }}
          </button>
        </div>

        <!-- Stock Detail Result -->
        <div *ngIf="stockDetail" class="border rounded-lg p-5">
          <div class="flex justify-between items-start mb-4">
            <div>
              <div class="flex items-center gap-3">
                <span class="text-2xl font-bold text-gray-800">{{ stockDetail.symbol }}</span>
                <span class="text-sm px-2 py-0.5 rounded bg-gray-100 text-gray-600">{{ stockDetail.exchange }}</span>
              </div>
              <div class="text-sm text-gray-500 mt-1">{{ stockDetail.companyName }}</div>
            </div>
            <div class="text-right">
              <div class="text-3xl font-bold" [class.text-green-600]="stockDetail.change >= 0" [class.text-red-600]="stockDetail.change < 0">
                {{ stockDetail.price | vndCurrency }}
              </div>
              <div class="text-sm font-medium mt-1" [class.text-green-600]="stockDetail.change >= 0" [class.text-red-600]="stockDetail.change < 0">
                {{ stockDetail.change >= 0 ? '+' : '' }}{{ stockDetail.change | vndCurrency }}
                ({{ stockDetail.changePercent >= 0 ? '+' : '' }}{{ stockDetail.changePercent.toFixed(2) }}%)
              </div>
            </div>
          </div>

          <!-- Price Grid -->
          <div class="grid grid-cols-1 sm:grid-cols-2 md:grid-cols-4 gap-3 mb-4">
            <div class="bg-gray-50 rounded p-2">
              <div class="text-xs text-gray-500">Tham chiếu</div>
              <div class="font-semibold text-yellow-600">{{ stockDetail.referencePrice | vndCurrency }}</div>
            </div>
            <div class="bg-gray-50 rounded p-2">
              <div class="text-xs text-gray-500">Mở cửa</div>
              <div class="font-semibold">{{ stockDetail.openPrice | vndCurrency }}</div>
            </div>
            <div class="bg-gray-50 rounded p-2">
              <div class="text-xs text-gray-500">Cao nhất</div>
              <div class="font-semibold text-green-600">{{ stockDetail.highPrice | vndCurrency }}</div>
            </div>
            <div class="bg-gray-50 rounded p-2">
              <div class="text-xs text-gray-500">Thấp nhất</div>
              <div class="font-semibold text-red-600">{{ stockDetail.lowPrice | vndCurrency }}</div>
            </div>
            <div class="bg-gray-50 rounded p-2">
              <div class="text-xs text-gray-500">Trần</div>
              <div class="font-semibold text-purple-600">{{ stockDetail.ceilingPrice | vndCurrency }}</div>
            </div>
            <div class="bg-gray-50 rounded p-2">
              <div class="text-xs text-gray-500">Sàn</div>
              <div class="font-semibold text-cyan-600">{{ stockDetail.floorPrice | vndCurrency }}</div>
            </div>
            <div class="bg-gray-50 rounded p-2">
              <div class="text-xs text-gray-500">TB</div>
              <div class="font-semibold">{{ stockDetail.averagePrice | vndCurrency }}</div>
            </div>
            <div class="bg-gray-50 rounded p-2">
              <div class="text-xs text-gray-500">Khối lượng</div>
              <div class="font-semibold">{{ formatVolume(stockDetail.volume) }}</div>
            </div>
          </div>

          <!-- Order Book -->
          <div class="grid grid-cols-2 gap-4 mb-4">
            <div>
              <div class="text-xs font-medium text-green-700 mb-1">Dư mua (Bid)</div>
              <div *ngFor="let bid of stockDetail.bids; let i = index" class="flex justify-between text-sm py-0.5">
                <span class="text-green-600 font-medium">{{ bid.price | vndCurrency }}</span>
                <span class="text-gray-600">{{ formatVolume(bid.volume) }}</span>
              </div>
            </div>
            <div>
              <div class="text-xs font-medium text-red-700 mb-1">Dư bán (Ask)</div>
              <div *ngFor="let ask of stockDetail.asks; let i = index" class="flex justify-between text-sm py-0.5">
                <span class="text-red-600 font-medium">{{ ask.price | vndCurrency }}</span>
                <span class="text-gray-600">{{ formatVolume(ask.volume) }}</span>
              </div>
            </div>
          </div>

          <!-- Foreign Trading -->
          <div class="flex gap-4 text-sm border-t pt-3">
            <div><span class="text-gray-500">NN Mua:</span> <span class="text-green-600 font-medium">{{ formatVolume(stockDetail.foreignBuyVolume) }}</span></div>
            <div><span class="text-gray-500">NN Bán:</span> <span class="text-red-600 font-medium">{{ formatVolume(stockDetail.foreignSellVolume) }}</span></div>
            <div><span class="text-gray-500">Room NN:</span> <span class="font-medium">{{ formatVolume(stockDetail.foreignRoom) }}</span></div>
          </div>

          <!-- Trading Summary -->
          <div *ngIf="tradingSummary" class="border-t pt-3 mt-3">
            <div class="text-xs font-medium text-gray-500 mb-2">Biến động giá</div>
            <div class="flex flex-wrap gap-3">
              <span *ngFor="let item of summaryItems" class="text-sm">
                <span class="text-gray-500">{{ item.label }}:</span>
                <span *ngIf="item.value !== null; else khongCoSoLieu" class="font-medium ml-1"
                  [class.text-green-600]="item.value >= 0" [class.text-red-600]="item.value < 0">
                  {{ item.value >= 0 ? '+' : '' }}{{ item.value.toFixed(2) }}%
                </span>
                <ng-template #khongCoSoLieu>
                  <span class="font-medium ml-1 text-gray-400" title="Nguồn dữ liệu không cung cấp khung thời gian này">—</span>
                </ng-template>
              </span>
            </div>
          </div>

          <!-- AI Đánh giá button — always visible when stock detail is loaded -->
          <div class="border-t pt-3 mt-3">
            <button (click)="openComprehensiveAnalysis()"
              class="inline-flex items-center gap-1.5 px-4 py-2 bg-purple-600 text-white text-sm font-medium rounded-lg hover:bg-purple-700 transition-colors">
              ✨ AI Đánh giá
            </button>
          </div>
        </div>
      </div>

      <!-- Technical Analysis Section -->
      <div *ngIf="analysis" class="border rounded-lg p-5 mb-6">
        <div class="flex items-center justify-between mb-4">
          <div class="flex items-center gap-2">
            <span class="text-lg">🤖</span>
            <h3 class="font-bold text-gray-900">Phân tích kỹ thuật: {{ analysis.symbol }}</h3>
          </div>
          <span class="text-xs px-3 py-1.5 rounded-full font-bold"
            [class.bg-green-100]="analysis.overallSignal === 'strong_buy' || analysis.overallSignal === 'buy'"
            [class.text-green-700]="analysis.overallSignal === 'strong_buy' || analysis.overallSignal === 'buy'"
            [class.bg-red-100]="analysis.overallSignal === 'strong_sell' || analysis.overallSignal === 'sell'"
            [class.text-red-700]="analysis.overallSignal === 'strong_sell' || analysis.overallSignal === 'sell'"
            [class.bg-amber-100]="analysis.overallSignal === 'hold'"
            [class.text-amber-700]="analysis.overallSignal === 'hold'">
            {{ getSignalEmoji(analysis.overallSignal) }} {{ analysis.overallSignalVi }}
          </span>
        </div>

        <!-- Thanh chọn nhóm + biểu đồ chỉ báo của nhóm đang chọn (chuỗi tải khi bấm nhóm lần đầu).
             chỉ dính khi màn hình rộng ≥1024 VÀ cao ≥800 (laptop thấp thì khối dính chiếm hết màn hình); header là z-50 nên z-40. -->
        <div class="mb-4 bg-white pb-2" [class.ta-chart-sticky]="!fs.open()" data-testid="ta-chart-area">
          <app-chart-fullscreen #fs [title]="analysis.symbol" [group]="currentSeries ? selectedGroup : null" [readNowLines]="readNowLines">
          <app-indicator-group-bar chartToolbar [selected]="selectedGroup" (groupToggle)="toggleGroup($event)"></app-indicator-group-bar>
          @if (chartLoading) {
            <div class="text-sm text-gray-500 py-8 text-center" data-testid="ta-chart-loading">Đang tải biểu đồ...</div>
          } @else if (chartError) {
            <div role="alert" class="text-sm text-red-600 bg-red-50 rounded-lg px-3 py-2" data-testid="ta-chart-error">{{ chartError }}</div>
          } @else if (currentSeries) {
            <app-indicator-chart [dates]="currentSeries.dates" [candles]="chartCandles" [layers]="groupLayers" [markers]="trapMarkers" [focusDate]="chartFocusDate" [totalHeight]="fs.chartHeight()"></app-indicator-chart>
          } @else {
            <p class="text-xs text-gray-500" data-testid="ta-chart-hint">Chọn nhóm để xem biểu đồ</p>
          }
          </app-chart-fullscreen>
        </div>

        <!-- Ghi chú chất lượng giá và khối Cách đọc: nằm NGOÀI khối dính để không làm khối dính cao thêm -->
        <app-series-adjusted-notes [series]="selectedGroup ? currentSeries : null"></app-series-adjusted-notes>
        <app-current-scenario-card *ngIf="selectedGroup === 'tong-hop'" [scenario]="analysis?.currentScenario" (dateSelected)="focusChart($event)"></app-current-scenario-card>
        @if (currentSeries && trapMarkers.length > 0) {
          <p class="mb-4 text-xs text-gray-600" data-testid="trap-legend">
            Mốc bẫy trên biểu đồ (xác nhận sau 5 phiên, không phải dự báo): <strong>▼ Bẫy tăng</strong> = giá vượt đỉnh 20 phiên rồi đóng cửa trở lại dưới pivot trong 5 phiên;
            <strong>▲ Bẫy giảm</strong> = giá thủng đáy 20 phiên rồi đóng cửa trở lại trên hỗ trợ trong 5 phiên. Trỏ chuột vào mốc để xem "Nếu sai". Không có thống kê tần suất.
          </p>
        }
        <app-indicator-guide [group]="currentSeries ? selectedGroup : null" [readNowLines]="readNowLines"></app-indicator-guide>
        <app-trend-template-card *ngIf="selectedGroup === 'xu-huong'" [template]="analysis?.trendTemplate"></app-trend-template-card>
        <app-pattern-card [candidate]="patternCandidate" [showOnChart]="showPattern" [chartReady]="!!currentSeries" (showOnChartChange)="setShowPattern($event)"></app-pattern-card>
        <app-pattern-stats-card *ngIf="selectedGroup === 'xu-huong'" [stats]="analysis?.historicalStats"></app-pattern-stats-card>

        <!-- Khối 1: Tổng hợp (Confluence + Gợi ý giao dịch) -->
        @if (analysis.confluenceScore != null || analysis.suggestedEntry) {
          <h4 class="text-sm font-bold text-gray-700 mb-2" data-heading="tong-hop">🎯 Tổng hợp</h4>
          <div class="grid grid-cols-1 sm:grid-cols-2 gap-3 mb-4">
            <!-- Confluence Score -->
            @if (analysis.confluenceScore != null) {
              <div class="bg-gradient-to-br from-blue-50 to-indigo-50 rounded-lg p-4 border border-blue-200">
                <div class="text-xs text-blue-600 font-medium mb-2">🎯 Điểm Confluence</div>
                <div class="flex items-end gap-2">
                  <span class="text-3xl font-bold"
                    [class.text-green-600]="analysis.confluenceScore! > 60"
                    [class.text-red-600]="analysis.confluenceScore! < 40"
                    [class.text-amber-600]="analysis.confluenceScore! >= 40 && analysis.confluenceScore! <= 60">
                    {{ analysis.confluenceScore | number:'1.1-1' }}
                  </span>
                  <span class="text-sm text-gray-500 mb-1">/ 100</span>
                </div>
                <div class="w-full bg-gray-200 rounded-full h-2 mt-2">
                  <div class="h-2 rounded-full transition-all"
                    [style.width.%]="analysis.confluenceScore"
                    [class.bg-green-500]="analysis.confluenceScore! > 60"
                    [class.bg-red-500]="analysis.confluenceScore! < 40"
                    [class.bg-amber-400]="analysis.confluenceScore! >= 40 && analysis.confluenceScore! <= 60">
                  </div>
                </div>
                <div class="text-xs mt-1"
                  [class.text-green-600]="analysis.confluenceScore! > 60"
                  [class.text-red-600]="analysis.confluenceScore! < 40"
                  [class.text-amber-600]="analysis.confluenceScore! >= 40 && analysis.confluenceScore! <= 60">
                  {{ analysis.confluenceScore! > 60 ? 'Tín hiệu tích cực' : analysis.confluenceScore! < 40 ? 'Tín hiệu tiêu cực' : 'Trung tính' }}
                </div>
              </div>
            }

            <!-- Trade Suggestion -->
            <div *ngIf="analysis.suggestedEntry" class="bg-blue-50 rounded-lg p-4">
              <div class="text-xs text-blue-600 font-medium mb-2">💡 Gợi ý giao dịch</div>
              <div class="grid grid-cols-2 gap-3 text-sm mb-3">
                <div>
                  <span class="text-gray-500">Entry:</span>
                  <span class="font-mono font-medium ml-1">{{ analysis.suggestedEntry | vndCurrency }}</span>
                </div>
                <div>
                  <span class="text-gray-500">Stop-loss:</span>
                  <span class="font-mono font-medium text-red-600 ml-1">{{ analysis.suggestedStopLoss | vndCurrency }}</span>
                  <span *ngIf="stopLossMethodLabel(analysis.suggestedStopLossMethod)" class="block text-xs text-gray-500"
                    data-testid="stop-loss-method">{{ stopLossMethodLabel(analysis.suggestedStopLossMethod) }}</span>
                </div>
                <div>
                  <span class="text-gray-500">Mục tiêu:</span>
                  <span class="font-mono font-medium text-green-600 ml-1">{{ analysis.suggestedTarget | vndCurrency }}</span>
                </div>
                <div>
                  <span class="text-gray-500">R:R:</span>
                  <span class="font-bold ml-1" [class.text-green-600]="(analysis.riskRewardRatio || 0) >= 2"
                    [class.text-amber-600]="(analysis.riskRewardRatio || 0) < 2">
                    1:{{ analysis.riskRewardRatio | number:'1.1-1' }}
                  </span>
                  <span *ngIf="isLowRiskReward(analysis.riskRewardRatio)" class="block text-xs text-amber-700"
                    data-testid="low-rr-note">{{ lowRrNote }}</span>
                </div>
              </div>
              <div class="flex gap-2">
                <button (click)="onCreatePlanFromSignal()"
                  class="inline-flex items-center gap-1.5 px-4 py-2 bg-blue-600 text-white text-sm font-medium rounded-lg hover:bg-blue-700 transition-colors">
                  📋 Tạo Trade Plan từ gợi ý
                </button>
              </div>
            </div>
          </div>
        }

        <!-- Khối 2: Xu hướng -->
        <h4 class="text-sm font-bold text-gray-700 mb-2" data-heading="xu-huong">📈 Xu hướng</h4>
        <div class="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-3 mb-4">
          <!-- EMA -->
          <div class="bg-gray-50 rounded-lg p-3">
            <div class="text-xs text-gray-500 font-medium mb-1">📊 Xu hướng (EMA20/50)</div>
            <div *ngIf="analysis.ema20 && analysis.ema50" class="text-sm">
              <div>EMA20: <span class="font-mono font-medium">{{ analysis.ema20 | vndCurrency }}</span></div>
              <div>EMA50: <span class="font-mono font-medium">{{ analysis.ema50 | vndCurrency }}</span></div>
              <div class="mt-1 text-xs font-medium"
                [class.text-green-600]="analysis.emaTrend === 'bullish'"
                [class.text-red-600]="analysis.emaTrend === 'bearish'">
                {{ analysis.emaTrend === 'bullish' ? '✅ Xu hướng TĂNG' : '❌ Xu hướng GIẢM' }}
              </div>
            </div>
            <div *ngIf="!analysis.ema20" class="text-xs text-gray-400">Không đủ dữ liệu</div>
          </div>

          <!-- ADX -->
          <div class="bg-gray-50 rounded-lg p-3">
            <div class="text-xs text-gray-500 font-medium mb-1">💪 ADX (14)</div>
            @if (analysis.adx14 != null) {
              <div class="text-2xl font-bold"
                [class.text-emerald-600]="analysis.adxSignal === 'strong_trend'"
                [class.text-blue-600]="analysis.adxSignal === 'trending'"
                [class.text-amber-600]="analysis.adxSignal === 'sideway'"
                [class.text-gray-700]="analysis.adxSignal === 'neutral'">
                {{ analysis.adx14 | number:'1.1-1' }}
              </div>
              <div class="text-xs text-gray-500 mt-1">
                +DI: <span class="text-green-600 font-mono">{{ analysis.plusDi | number:'1.1-1' }}</span>
                · -DI: <span class="text-red-600 font-mono">{{ analysis.minusDi | number:'1.1-1' }}</span>
              </div>
              <div class="text-xs font-medium mt-1"
                [class.text-emerald-600]="analysis.adxSignal === 'strong_trend'"
                [class.text-blue-600]="analysis.adxSignal === 'trending'"
                [class.text-amber-600]="analysis.adxSignal === 'sideway'">
                {{ analysis.adxSignal === 'strong_trend' ? '🔥 Xu hướng rất mạnh' :
                   analysis.adxSignal === 'trending' ? '📈 Có xu hướng' :
                   analysis.adxSignal === 'sideway' ? '↔️ Đi ngang' : '🟡 Trung tính' }}
              </div>
            } @else {
              <div class="text-sm text-gray-400">Không đủ dữ liệu</div>
            }
          </div>

          <!-- Market Condition -->
          @if (analysis.marketCondition !== 'unknown') {
            <div class="bg-gradient-to-br from-purple-50 to-pink-50 rounded-lg p-4 border border-purple-200">
              <div class="text-xs text-purple-600 font-medium mb-2">🏷️ Trạng thái thị trường</div>
              <div class="text-lg font-bold"
                [class.text-emerald-600]="analysis.marketCondition === 'strong_trend'"
                [class.text-blue-600]="analysis.marketCondition === 'trending'"
                [class.text-amber-600]="analysis.marketCondition === 'sideway'"
                [class.text-gray-600]="analysis.marketCondition === 'neutral'">
                {{ analysis.marketConditionVi }}
              </div>
              @if (analysis.suggestedStrategy) {
                <div class="text-xs text-gray-500 mt-1">Chiến lược:
                  <span class="font-medium text-purple-700">{{ analysis.suggestedStrategy }}</span>
                </div>
              }
            </div>
          }
        </div>

        <!-- Khối 3: Động lượng -->
        <h4 class="text-sm font-bold text-gray-700 mb-2" data-heading="dong-luong">⚡ Động lượng</h4>
        <div class="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-3 mb-4">
          <!-- RSI -->
          <div class="bg-gray-50 rounded-lg p-3">
            <div class="text-xs text-gray-500 font-medium mb-1">📈 RSI (14)</div>
            <div *ngIf="analysis.rsi14 !== null && analysis.rsi14 !== undefined" class="text-sm">
              <div class="text-2xl font-bold"
                [class.text-green-600]="analysis.rsiSignal === 'oversold'"
                [class.text-red-600]="analysis.rsiSignal === 'overbought'"
                [class.text-gray-700]="analysis.rsiSignal === 'neutral'">
                {{ analysis.rsi14 | number:'1.1-1' }}
              </div>
              <div class="text-xs font-medium mt-1"
                [class.text-green-600]="analysis.rsiSignal === 'oversold'"
                [class.text-red-600]="analysis.rsiSignal === 'overbought'">
                {{ analysis.rsiSignal === 'oversold' ? '🟢 Quá bán' : analysis.rsiSignal === 'overbought' ? '🔴 Quá mua' : '🟡 Trung tính' }}
              </div>
            </div>
            <div *ngIf="analysis.rsi14 === null || analysis.rsi14 === undefined" class="text-xs text-gray-400">Không đủ dữ liệu</div>
          </div>

          <!-- Stochastic Oscillator -->
          <div class="bg-gray-50 rounded-lg p-3">
            <div class="text-xs text-gray-500 font-medium mb-1">🔀 Stochastic (14,3,3)</div>
            @if (analysis.stochasticK != null) {
              <div class="text-sm">
                <span class="text-2xl font-bold"
                  [class.text-green-600]="analysis.stochasticSignal === 'oversold'"
                  [class.text-red-600]="analysis.stochasticSignal === 'overbought'"
                  [class.text-gray-700]="analysis.stochasticSignal === 'neutral'">
                  {{ analysis.stochasticK | number:'1.1-1' }}
                </span>
                <span class="text-xs text-gray-500 ml-1">%K</span>
              </div>
              <div class="text-xs text-gray-500 mt-1">%D: {{ analysis.stochasticD | number:'1.1-1' }}</div>
              <div class="text-xs font-medium mt-1"
                [class.text-green-600]="analysis.stochasticSignal === 'oversold'"
                [class.text-red-600]="analysis.stochasticSignal === 'overbought'">
                {{ analysis.stochasticSignal === 'oversold' ? '🟢 Quá bán' : analysis.stochasticSignal === 'overbought' ? '🔴 Quá mua' : '🟡 Trung tính' }}
              </div>
            } @else {
              <div class="text-sm text-gray-400">Không đủ dữ liệu</div>
            }
          </div>

          <!-- MACD -->
          <div class="bg-gray-50 rounded-lg p-3">
            <div class="text-xs text-gray-500 font-medium mb-1">📉 MACD (12,26,9)</div>
            <div *ngIf="analysis.macdLine !== null && analysis.macdLine !== undefined" class="text-sm">
              <div>MACD: <span class="font-mono font-medium">{{ analysis.macdLine | number:'1.0-0' }}</span></div>
              <div>Signal: <span class="font-mono font-medium">{{ analysis.signalLine | number:'1.0-0' }}</span></div>
              <div class="mt-1 text-xs font-medium"
                [class.text-green-600]="analysis.macdSignal === 'buy'"
                [class.text-red-600]="analysis.macdSignal === 'sell'">
                {{ analysis.macdSignal === 'buy' ? '✅ Tín hiệu MUA' : analysis.macdSignal === 'sell' ? '❌ Tín hiệu BÁN' : '🟡 Trung tính' }}
              </div>
            </div>
            <div *ngIf="analysis.macdLine === null || analysis.macdLine === undefined" class="text-xs text-gray-400">Không đủ dữ liệu</div>
          </div>

          <!-- Divergence Alert -->
          @if (analysis.divergenceSignal) {
            <div class="rounded-lg p-4 border bg-gradient-to-br"
              [class.from-green-50]="analysis.divergenceSignal === 'bullish_divergence'"
              [class.to-emerald-50]="analysis.divergenceSignal === 'bullish_divergence'"
              [class.border-green-200]="analysis.divergenceSignal === 'bullish_divergence'"
              [class.from-red-50]="analysis.divergenceSignal === 'bearish_divergence'"
              [class.to-orange-50]="analysis.divergenceSignal === 'bearish_divergence'"
              [class.border-red-200]="analysis.divergenceSignal === 'bearish_divergence'">
              <div class="text-xs font-medium mb-2"
                [class.text-green-600]="analysis.divergenceSignal === 'bullish_divergence'"
                [class.text-red-600]="analysis.divergenceSignal === 'bearish_divergence'">
                ⚡ Phát hiện phân kỳ
              </div>
              <div class="text-lg font-bold"
                [class.text-green-700]="analysis.divergenceSignal === 'bullish_divergence'"
                [class.text-red-700]="analysis.divergenceSignal === 'bearish_divergence'">
                {{ analysis.divergenceSignalVi }}
              </div>
              <div class="text-xs text-gray-500 mt-1">
                @if (analysis.rsiDivergence) { <span>RSI: {{ analysis.rsiDivergence === 'bullish' ? 'Phân kỳ tăng' : 'Phân kỳ giảm' }}</span> }
                @if (analysis.rsiDivergence && analysis.macdDivergence) { <span> · </span> }
                @if (analysis.macdDivergence) { <span>MACD: {{ analysis.macdDivergence === 'bullish' ? 'Phân kỳ tăng' : 'Phân kỳ giảm' }}</span> }
              </div>
            </div>
          } @else {
            <div class="bg-gray-50 rounded-lg p-4 border border-gray-200">
              <div class="text-xs text-gray-500 font-medium mb-2">⚡ Phân kỳ (Divergence)</div>
              <div class="text-sm text-gray-400">Không phát hiện phân kỳ</div>
            </div>
          }
        </div>

        <!-- Khối 4: Biến động -->
        <h4 class="text-sm font-bold text-gray-700 mb-2" data-heading="bien-dong">📏 Biến động</h4>
        <div class="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-3 mb-4">
          <!-- Bollinger Bands -->
          <div class="bg-gray-50 rounded-lg p-3">
            <div class="text-xs text-gray-500 font-medium mb-1">📊 Bollinger Bands (20,2)</div>
            @if (analysis.bollingerMiddle) {
              <div class="text-sm font-semibold">
                <span class="text-red-500">{{ analysis.bollingerUpper | number:'1.0-0' }}</span> /
                <span class="text-gray-700">{{ analysis.bollingerMiddle | number:'1.0-0' }}</span> /
                <span class="text-emerald-500">{{ analysis.bollingerLower | number:'1.0-0' }}</span>
              </div>
              <div class="text-xs text-gray-500 mt-1">Bandwidth: {{ analysis.bollingerBandwidth | number:'1.2-2' }}% · %B: {{ analysis.bollingerPercentB | number:'1.3-3' }}</div>
              <div class="text-xs font-medium mt-1"
                [class.text-amber-600]="analysis.bollingerSignal === 'squeeze'"
                [class.text-emerald-600]="analysis.bollingerSignal === 'breakout_up'"
                [class.text-red-600]="analysis.bollingerSignal === 'breakout_down'"
                [class.text-gray-500]="analysis.bollingerSignal === 'neutral'">
                {{ analysis.bollingerSignal === 'squeeze' ? 'Nén (Squeeze)' :
                   analysis.bollingerSignal === 'breakout_up' ? 'Phá lên' :
                   analysis.bollingerSignal === 'breakout_down' ? 'Phá xuống' : 'Trung tính' }}
              </div>
            } @else {
              <div class="text-sm text-gray-400">Không đủ dữ liệu</div>
            }
          </div>

          <!-- ATR -->
          <div class="bg-gray-50 rounded-lg p-3">
            <div class="text-xs text-gray-500 font-medium mb-1">📏 ATR (14)</div>
            @if (analysis.atr14) {
              <div class="text-2xl font-bold text-gray-900">{{ analysis.atr14 | number:'1.0-0' }}</div>
              <div class="text-xs text-gray-500 mt-1">{{ analysis.atrPercent | number:'1.2-2' }}% giá hiện tại</div>
              <div class="text-xs font-medium mt-1"
                [class.text-red-600]="analysis.atrPercent! > 3"
                [class.text-amber-600]="analysis.atrPercent! > 2 && analysis.atrPercent! <= 3"
                [class.text-emerald-600]="analysis.atrPercent! <= 2">
                {{ analysis.atrPercent! > 3 ? 'Biến động cao' : analysis.atrPercent! > 2 ? 'Biến động TB' : 'Biến động thấp' }}
              </div>
            } @else {
              <div class="text-sm text-gray-400">Không đủ dữ liệu</div>
            }
          </div>
        </div>

        <!-- Khối 5: Dòng tiền -->
        <h4 class="text-sm font-bold text-gray-700 mb-2" data-heading="dong-tien">💰 Dòng tiền</h4>
        <div class="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-3 mb-4">
          <!-- Volume -->
          <div class="bg-gray-50 rounded-lg p-3">
            <div class="text-xs text-gray-500 font-medium mb-1">📊 Khối lượng</div>
            <div *ngIf="analysis.volumeRatio !== null && analysis.volumeRatio !== undefined" class="text-sm">
              <div>KL/TB20: <span class="font-bold">{{ analysis.volumeRatio | number:'1.1-1' }}x</span></div>
              <div class="mt-1 text-xs font-medium"
                [class.text-green-600]="analysis.volumeSignal === 'spike' || analysis.volumeSignal === 'high'"
                [class.text-amber-600]="analysis.volumeSignal === 'normal'"
                [class.text-gray-500]="analysis.volumeSignal === 'low'">
                {{ analysis.volumeSignal === 'spike' ? '🔥 Đột biến' : analysis.volumeSignal === 'high' ? '📈 Cao' : analysis.volumeSignal === 'low' ? '📉 Thấp' : '🟡 Bình thường' }}
              </div>
            </div>
            <div *ngIf="analysis.volumeRatio === null || analysis.volumeRatio === undefined" class="text-xs text-gray-400">Không đủ dữ liệu</div>
          </div>

          <!-- OBV -->
          <div class="bg-gray-50 rounded-lg p-3">
            <div class="text-xs text-gray-500 font-medium mb-1">💰 OBV (Dòng tiền)</div>
            @if (analysis.obv != null) {
              <div class="text-sm font-mono font-medium text-gray-900">
                {{ formatObv(analysis.obv!) }}
              </div>
              <div class="text-xs font-medium mt-1"
                [class.text-green-600]="analysis.obvSignal === 'rising'"
                [class.text-red-600]="analysis.obvSignal === 'falling'">
                {{ analysis.obvSignal === 'rising' ? '📈 Dòng tiền vào' :
                   analysis.obvSignal === 'falling' ? '📉 Dòng tiền ra' : '🟡 Trung tính' }}
              </div>
            } @else {
              <div class="text-sm text-gray-400">Không đủ dữ liệu</div>
            }
          </div>

          <!-- MFI -->
          <div class="bg-gray-50 rounded-lg p-3">
            <div class="text-xs text-gray-500 font-medium mb-1">🌊 MFI (14)</div>
            @if (analysis.mfi14 != null) {
              <div class="text-2xl font-bold"
                [class.text-green-600]="analysis.mfiSignal === 'oversold'"
                [class.text-red-600]="analysis.mfiSignal === 'overbought'"
                [class.text-gray-700]="analysis.mfiSignal === 'neutral'">
                {{ analysis.mfi14 | number:'1.1-1' }}
              </div>
              <div class="text-xs font-medium mt-1"
                [class.text-green-600]="analysis.mfiSignal === 'oversold'"
                [class.text-red-600]="analysis.mfiSignal === 'overbought'">
                {{ analysis.mfiSignal === 'oversold' ? '🟢 Quá bán' : analysis.mfiSignal === 'overbought' ? '🔴 Quá mua' : '🟡 Trung tính' }}
              </div>
            } @else {
              <div class="text-sm text-gray-400">Không đủ dữ liệu</div>
            }
          </div>
        </div>

        <!-- Khối 6: Mốc giá -->
        <h4 class="text-sm font-bold text-gray-700 mb-2" data-heading="moc-gia">🧱 Mốc giá</h4>
        <div class="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-3 mb-4">
          <div class="bg-green-50 rounded-lg p-3">
            <div class="text-xs text-green-600 font-medium mb-1">Hỗ trợ</div>
            <div class="flex flex-wrap gap-2">
              <span *ngFor="let s of analysis.supportLevels"
                class="text-sm font-mono font-medium text-green-700 bg-green-100 px-2 py-0.5 rounded">
                {{ s | vndCurrency }}
              </span>
              <span *ngIf="analysis.supportLevels.length === 0" class="text-xs text-gray-400">Chưa xác định</span>
            </div>
          </div>
          <div class="bg-red-50 rounded-lg p-3">
            <div class="text-xs text-red-600 font-medium mb-1">Kháng cự</div>
            <div class="flex flex-wrap gap-2">
              <span *ngFor="let r of analysis.resistanceLevels"
                class="text-sm font-mono font-medium text-red-700 bg-red-100 px-2 py-0.5 rounded">
                {{ r | vndCurrency }}
              </span>
              <span *ngIf="analysis.resistanceLevels.length === 0" class="text-xs text-gray-400">Chưa xác định</span>
            </div>
          </div>

          <!-- Fibonacci Retracement -->
          <div class="bg-gray-50 rounded-lg p-3" data-card="fibonacci">
            <div class="text-xs text-gray-500 font-medium mb-1">📐 Fibonacci Retracement</div>
            @if (analysis.fibonacci; as fib) {
              <div class="text-sm space-y-0.5">
                <div class="flex justify-between" data-fib-level="236">
                  <span class="text-gray-500">23.6%</span>
                  <span class="font-mono font-medium">{{ fib.retracement236 | vndCurrency }}</span>
                </div>
                <div class="flex justify-between" data-fib-level="382">
                  <span class="text-gray-500">38.2%</span>
                  <span class="font-mono font-medium">{{ fib.retracement382 | vndCurrency }}</span>
                </div>
                <div class="flex justify-between" data-fib-level="500">
                  <span class="text-gray-500">50%</span>
                  <span class="font-mono font-medium">{{ fib.retracement500 | vndCurrency }}</span>
                </div>
                <div class="flex justify-between" data-fib-level="618">
                  <span class="text-gray-500">61.8%</span>
                  <span class="font-mono font-medium">{{ fib.retracement618 | vndCurrency }}</span>
                </div>
                <div class="flex justify-between" data-fib-level="786">
                  <span class="text-gray-500">78.6%</span>
                  <span class="font-mono font-medium">{{ fib.retracement786 | vndCurrency }}</span>
                </div>
              </div>
              <div class="text-xs text-gray-400 mt-1">
                Swing: {{ fib.swingLow | vndCurrency }} – {{ fib.swingHigh | vndCurrency }}
              </div>
            } @else {
              <div class="text-sm text-gray-400">Không đủ dữ liệu</div>
            }
          </div>
        </div>
      </div>

      <!-- Lịch sử setup Pullback trên mã: nằm DƯỚI biểu đồ và khối phân tích, không bao giờ là phần tử đầu trang -->
      <app-signal-setups-panel *ngIf="analysis" [symbol]="analysis.symbol" [data]="signalSetups"
        [loading]="signalSetupsLoading" [error]="signalSetupsError"></app-signal-setups-panel>

      <!-- Analyzing spinner -->
      <div *ngIf="analyzingSignal" class="border rounded-lg p-5 mb-6 text-center">
        <div class="animate-spin w-6 h-6 border-3 border-blue-600 border-t-transparent rounded-full mx-auto"></div>
        <p class="text-sm text-gray-500 mt-2">Đang phân tích kỹ thuật...</p>
      </div>

      <!-- Top Fluctuation -->
      <div class="bg-white rounded-lg shadow p-6 mb-6">
        <div class="flex justify-between items-center mb-4">
          <h2 class="text-lg font-semibold text-gray-700">Top biến động</h2>
          <div class="flex gap-1">
            <button *ngFor="let f of floors" (click)="loadTopFluctuation(f.code)"
              class="px-3 py-1 rounded text-xs font-medium transition-colors"
              [class.bg-blue-600]="selectedFloor === f.code" [class.text-white]="selectedFloor === f.code"
              [class.bg-gray-100]="selectedFloor !== f.code" [class.text-gray-600]="selectedFloor !== f.code">
              {{ f.label }}
            </button>
          </div>
        </div>
        <div *ngIf="topFluctuations.length > 0" class="overflow-x-auto hidden md:block">
          <table class="min-w-full table-auto">
            <thead>
              <tr class="bg-gray-50 border-b">
                <th class="px-3 py-2 text-left text-xs font-medium text-gray-500">Mã</th>
                <th class="px-3 py-2 text-right text-xs font-medium text-gray-500">Giá</th>
                <th class="px-3 py-2 text-right text-xs font-medium text-gray-500">+/-</th>
                <th class="px-3 py-2 text-right text-xs font-medium text-gray-500">%</th>
                <th class="px-3 py-2 text-right text-xs font-medium text-gray-500">KL</th>
                <th class="px-3 py-2 text-right text-xs font-medium text-gray-500">Trần</th>
                <th class="px-3 py-2 text-right text-xs font-medium text-gray-500">Sàn</th>
              </tr>
            </thead>
            <tbody>
              <tr *ngFor="let s of topFluctuations" class="border-b hover:bg-gray-50 cursor-pointer" (click)="searchSymbol = s.symbol; lookupStock()">
                <td class="px-3 py-2 text-sm">
                  <span class="font-bold text-gray-800">{{ s.symbol }}</span>
                  <span *ngIf="s.shortName" class="text-xs text-gray-400 ml-1">{{ s.shortName }}</span>
                </td>
                <td class="px-3 py-2 text-sm text-right font-semibold" [class.text-green-600]="s.change >= 0" [class.text-red-600]="s.change < 0">
                  {{ s.price | vndCurrency }}
                </td>
                <td class="px-3 py-2 text-sm text-right" [class.text-green-600]="s.change >= 0" [class.text-red-600]="s.change < 0">
                  {{ s.change >= 0 ? '+' : '' }}{{ s.change | vndCurrency }}
                </td>
                <td class="px-3 py-2 text-sm text-right font-medium" [class.text-green-600]="s.changePercent >= 0" [class.text-red-600]="s.changePercent < 0">
                  {{ s.changePercent >= 0 ? '+' : '' }}{{ s.changePercent.toFixed(2) }}%
                </td>
                <td class="px-3 py-2 text-sm text-right text-gray-600">{{ formatVolume(s.volume) }}</td>
                <td class="px-3 py-2 text-sm text-right text-purple-600">{{ s.ceilingPrice | vndCurrency }}</td>
                <td class="px-3 py-2 text-sm text-right text-cyan-600">{{ s.floorPrice | vndCurrency }}</td>
              </tr>
            </tbody>
          </table>
        </div>
        <!-- Mobile cards for Top Fluctuation -->
        <div *ngIf="topFluctuations.length > 0" class="md:hidden divide-y divide-gray-200">
          <div *ngFor="let s of topFluctuations" class="p-4 space-y-2 cursor-pointer active:bg-gray-50" (click)="searchSymbol = s.symbol; lookupStock()">
            <div class="flex items-center justify-between">
              <div>
                <span class="font-bold text-gray-800">{{ s.symbol }}</span>
                <span *ngIf="s.shortName" class="text-xs text-gray-400 ml-1">{{ s.shortName }}</span>
              </div>
              <span class="font-semibold" [class.text-green-600]="s.change >= 0" [class.text-red-600]="s.change < 0">
                {{ s.price | vndCurrency }}
              </span>
            </div>
            <div class="grid grid-cols-2 gap-x-4 gap-y-1 text-sm">
              <div><span class="text-gray-500">+/-:</span> <span class="font-medium" [class.text-green-600]="s.change >= 0" [class.text-red-600]="s.change < 0">{{ s.change >= 0 ? '+' : '' }}{{ s.change | vndCurrency }}</span></div>
              <div><span class="text-gray-500">%:</span> <span class="font-medium" [class.text-green-600]="s.changePercent >= 0" [class.text-red-600]="s.changePercent < 0">{{ s.changePercent >= 0 ? '+' : '' }}{{ s.changePercent.toFixed(2) }}%</span></div>
              <div><span class="text-gray-500">KL:</span> <span class="font-medium text-gray-600">{{ formatVolume(s.volume) }}</span></div>
            </div>
          </div>
        </div>
        <div *ngIf="loadingTop" class="text-center text-gray-400 py-4">Đang tải...</div>
      </div>

      <!-- Batch Prices (Watchlist) -->
      <div class="bg-white rounded-lg shadow p-6 mb-6">
        <h2 class="text-lg font-semibold text-gray-700 mb-4">Bảng giá nhanh</h2>
        <div class="mb-3" data-testid="quick-chips">
          @if (quickChips.length > 0) {
            <div class="text-xs text-gray-500 mb-1">Gợi ý xem nhanh hôm nay</div>
          }
          <div class="flex flex-wrap gap-2">
            @for (chip of quickChips; track chip.key) {
              <button type="button" data-testid="quick-chip"
                class="px-3 py-1 rounded-full text-sm font-medium border border-blue-200 bg-blue-50 text-blue-700 hover:bg-blue-100"
                (click)="applyChip(chip)">{{ chip.label }}</button>
            }
            <!-- Mở trang sàng lọc: không tự điền mã nào, người dùng tự chọn rồi gửi sang -->
            <a routerLink="/screener" data-testid="screener-link"
              class="px-3 py-1 rounded-full text-sm font-medium border border-gray-300 bg-gray-50 text-gray-700 hover:bg-gray-100">Danh sách lọc (không xếp hạng)</a>
          </div>
        </div>
        <div class="flex gap-3 mb-4">
          <input type="text" [(ngModel)]="batchSymbols" appUppercase data-testid="quick-board-input"
            placeholder="Nhập các mã, cách nhau dấu phẩy (VD: VNM,FPT,VCB)"
            class="flex-1 px-4 py-2 border border-gray-300 rounded-lg">
          <button (click)="loadBatchPrices()" [disabled]="loadingBatch"
            class="bg-blue-600 hover:bg-blue-700 text-white px-6 py-2 rounded-lg font-medium transition-colors disabled:opacity-50">
            {{ loadingBatch ? 'Đang tải...' : 'Xem giá' }}
          </button>
        </div>
        <div *ngIf="batchPrices.length > 0" class="grid grid-cols-1 sm:grid-cols-2 md:grid-cols-4 lg:grid-cols-6 gap-3">
          <div *ngFor="let bp of batchPrices"
            class="border rounded-lg p-3 text-center hover:shadow-md transition-shadow cursor-pointer"
            (click)="searchSymbol = bp.symbol; lookupStock()">
            <div class="font-bold text-gray-800">{{ bp.symbol }}</div>
            <div class="text-lg font-semibold text-blue-600">{{ bp.close | vndCurrency }}</div>
            <div class="text-xs text-gray-500">KL: {{ formatVolume(bp.volume) }}</div>
          </div>
        </div>
      </div>

      <!-- Price History -->
      <div class="bg-white rounded-lg shadow p-6">
        <h2 class="text-lg font-semibold text-gray-700 mb-4">Lịch sử giá</h2>
        <div class="flex flex-wrap gap-3 mb-4">
          <input type="text" [(ngModel)]="historySymbol" appUppercase placeholder="Mã CP"
            class="px-4 py-2 border border-gray-300 rounded-lg w-32">
          <input type="date" [(ngModel)]="historyFrom" class="px-4 py-2 border border-gray-300 rounded-lg">
          <input type="date" [(ngModel)]="historyTo" class="px-4 py-2 border border-gray-300 rounded-lg">
          <button (click)="loadHistory()" [disabled]="loadingHistory"
            class="bg-blue-600 hover:bg-blue-700 text-white px-6 py-2 rounded-lg font-medium transition-colors disabled:opacity-50">
            {{ loadingHistory ? 'Đang tải...' : 'Xem lịch sử' }}
          </button>
        </div>
        <div *ngIf="priceHistory.length > 0" class="overflow-x-auto">
          <table class="min-w-full table-auto">
            <thead>
              <tr class="bg-gray-50 border-b">
                <th class="px-4 py-3 text-left text-xs font-medium text-gray-500 uppercase">Ngày</th>
                <th class="px-4 py-3 text-right text-xs font-medium text-gray-500 uppercase">Mở cửa</th>
                <th class="px-4 py-3 text-right text-xs font-medium text-gray-500 uppercase">Cao nhất</th>
                <th class="px-4 py-3 text-right text-xs font-medium text-gray-500 uppercase">Thấp nhất</th>
                <th class="px-4 py-3 text-right text-xs font-medium text-gray-500 uppercase">Đóng cửa</th>
                <th class="px-4 py-3 text-right text-xs font-medium text-gray-500 uppercase">KL</th>
                <th class="px-4 py-3 text-right text-xs font-medium text-gray-500 uppercase">Thay đổi</th>
              </tr>
            </thead>
            <tbody>
              <tr *ngFor="let p of priceHistory; let i = index" class="border-b hover:bg-gray-50">
                <td class="px-4 py-3 text-sm">{{ p.date | date:'dd/MM/yyyy' }}</td>
                <td class="px-4 py-3 text-sm text-right">{{ p.open | vndCurrency }}</td>
                <td class="px-4 py-3 text-sm text-right text-green-600">{{ p.high | vndCurrency }}</td>
                <td class="px-4 py-3 text-sm text-right text-red-600">{{ p.low | vndCurrency }}</td>
                <td class="px-4 py-3 text-sm text-right font-semibold">{{ p.close | vndCurrency }}</td>
                <td class="px-4 py-3 text-sm text-right">{{ formatVolume(p.volume) }}</td>
                <td class="px-4 py-3 text-sm text-right font-medium" [ngClass]="getDailyChange(i) >= 0 ? 'text-green-600' : 'text-red-600'">
                  {{ getDailyChange(i) >= 0 ? '+' : '' }}{{ getDailyChange(i).toFixed(2) }}%
                </td>
              </tr>
            </tbody>
          </table>
        </div>
        <div *ngIf="priceHistory.length === 0 && historyLoaded" class="text-center text-gray-500 py-8">
          Không có dữ liệu lịch sử giá
        </div>
      </div>
    </div>

    <!-- AI Evaluation Panel -->
    <app-ai-chat-panel
      [(isOpen)]="isAiOpen"
      [title]="aiPanelTitle"
      [useCase]="aiPanelUseCase"
      [contextData]="{ symbol: searchSymbol }">
    </app-ai-chat-panel>
  `,
  styles: [`
    /* Dính dưới header (3.5rem) chỉ khi đủ rộng và đủ cao; header là z-50 nên khối này z-40 */
    @media (min-width: 1024px) and (min-height: 800px) {
      .ta-chart-sticky { position: sticky; top: 3.5rem; z-index: 40; }
    }
  `]
})
export class MarketDataComponent implements OnInit {
  readonly stopLossMethodLabel = stopLossMethodLabel;
  readonly isLowRiskReward = isLowRiskReward;
  readonly lowRrNote = LOW_RR_NOTE;
  // Overview
  marketOverview: MarketOverview[] = [];
  loadingOverview = false;

  // Stock Detail
  searchSymbol = '';
  stockDetail: StockDetail | null = null;
  loadingDetail = false;
  tradingSummary: TradingHistorySummary | null = null;
  summaryItems: { label: string; value: number | null }[] = [];

  // Technical Analysis
  analysis: TechnicalAnalysis | null = null;
  analyzingSignal = false;

  // Lịch sử setup Pullback trên mã (tải sau khi có phân tích; lỗi không ảnh hưởng phần còn lại của trang)
  signalSetups: SignalSetups | null = null;
  signalSetupsLoading = false;
  signalSetupsError: string | null = null;
  private signalSetupsSub: Subscription | null = null;

  // Biểu đồ chỉ báo theo nhóm (tải lazy khi bấm nhóm lần đầu, cache theo mã đang xem)
  selectedGroup: TaGroup | null = null;
  seriesCache = new Map<string, TechnicalSeries>();
  chartError: string | null = null;
  chartLoading = false;
  currentSeries: TechnicalSeries | null = null;
  chartCandles: IndicatorChartCandles = { open: [], high: [], low: [], close: [] };
  groupLayers: GroupLayers = { overlays: [], panes: [], priceLines: [], notes: [] };

  /** Vẽ cốc, pivot, cắt lỗ, mục tiêu của ứng viên mô hình lên biểu đồ (bật sẵn; thẻ ứng viên có ô tắt). */
  showPattern = true;
  /** Mốc bẫy đã xác nhận (t+5) của mã đang xem, vẽ trên biểu đồ. Tính một lần mỗi lần dựng lớp để biểu đồ không bị vẽ lại vô ích. */
  trapMarkers: IndicatorChartMarker[] = [];
  /** Ngày (ISO) đưa biểu đồ tới khi bấm một lần trước của chính mã ở thẻ kịch bản. */
  chartFocusDate: ChartFocusRequest | null = null;

  /** Mỗi lần bấm là một yêu cầu mới (seq tăng) để bấm lại đúng ngày cũ vẫn đưa chart về ngày đó. */
  focusChart(date: string): void {
    this.chartFocusDate = { date, seq: (this.chartFocusDate?.seq ?? 0) + 1 };
  }
  get patternCandidate(): PatternCandidate | null { return this.analysis?.patternCandidates?.[0] ?? null; }
  setShowPattern(on: boolean): void {
    this.showPattern = on;
    this.refreshLayers();
  }
  /** Các câu "Đọc nhanh hiện tại" của khối Cách đọc. */
  readNowLines: string[] = [];
  private chartSub: Subscription | null = null;

  // AI Evaluation
  isAiOpen = false;
  aiPanelUseCase = 'stock-evaluation';
  aiPanelTitle = '';

  // Search suggestions
  searchResults: StockSearchResult[] = [];
  private searchTimeout: any;

  // Top Fluctuation
  topFluctuations: TopFluctuation[] = [];
  loadingTop = false;
  selectedFloor = '10';
  floors = [
    { code: '10', label: 'HOSE' },
    { code: '02', label: 'HNX' },
    { code: '03', label: 'UPCOM' }
  ];

  // History
  historySymbol = '';
  historyFrom = '';
  historyTo = '';
  priceHistory: StockPrice[] = [];
  loadingHistory = false;
  historyLoaded = false;

  // Batch
  batchSymbols = MarketDataComponent.readSavedBoard() ?? DEFAULT_QUICK_BOARD;
  quickChips: QuickChip[] = [];
  batchPrices: { symbol: string; close: number; volume: number }[] = [];
  loadingBatch = false;
  /** Số thứ tự lần xin giá gần nhất: chỉ câu trả lời của lần gần nhất mới được áp dụng (bảng, ô nhập, bộ nhớ). */
  private batchSeq = 0;

  private readonly PENDING_PLAN_KEY = 'pendingTradePlanDraft';

  constructor(
    private marketDataService: MarketDataService,
    private notificationService: NotificationService,
    private dossierService: CompanyDossierService,
    private positionsService: PositionsService,
    private tradePlanService: TradePlanService,
    private watchlistService: WatchlistService,
    private router: Router,
    private route: ActivatedRoute
  ) {}

  ngOnInit(): void {
    this.loadMarketOverview();
    this.loadBatchPrices();
    this.loadQuickChips();
    this.loadTopFluctuation(this.selectedFloor);

    const today = new Date();
    const thirtyDaysAgo = new Date(today);
    thirtyDaysAgo.setDate(today.getDate() - 30);
    this.historyTo = today.toISOString().split('T')[0];
    this.historyFrom = thirtyDaysAgo.toISOString().split('T')[0];

    // Auto-fill symbol from query param (e.g. /market-data?symbol=BVH)
    this.route.queryParams.subscribe(params => {
      const symbol = params['symbol']?.trim();
      if (symbol) {
        this.searchSymbol = symbol.toUpperCase();
        this.lookupStock();
      }
    });
  }

  // --- Market Overview ---

  loadMarketOverview(): void {
    this.loadingOverview = true;
    this.marketDataService.getMarketOverview().subscribe({
      next: data => { this.marketOverview = data; this.loadingOverview = false; },
      error: () => { this.loadingOverview = false; }
    });
  }

  selectIndex(symbol: string): void {
    this.searchSymbol = symbol;
    // Index symbols can't be looked up via stock detail — just show as selected
  }

  // --- AI Evaluation ---

  openComprehensiveAnalysis(): void {
    this.aiPanelUseCase = 'comprehensive-analysis';
    this.aiPanelTitle = 'AI Đánh giá: ' + this.searchSymbol;
    this.isAiOpen = true;
  }

  // --- Trade Plan từ gợi ý (Step 7 — luồng quay lại nếu chưa có hồ sơ) ---
  // Ở đây chưa biết quantity/accountBalance (chỉ có entry/SL/TP gợi ý) nên KHÔNG gọi gateStatus
  // (3 tham số bắt buộc, không được đoán bằng 0). Thay vào đó kiểm tra sự tồn tại + độ tươi của hồ
  // sơ qua get(symbol); Fresh/NeedsReview cho qua, còn lại (404/Unconfirmed/Expired) thì bắt viết
  // hồ sơ trước — cổng thật (theo size) vẫn được backend chấm lại khi lưu plan (banner ở Step 6).
  onCreatePlanFromSignal(): void {
    if (!this.analysis || this.analysis.suggestedEntry == null) return;
    const suggestion = {
      symbol: this.analysis.symbol,
      entryPrice: this.analysis.suggestedEntry,
      stopLoss: this.analysis.suggestedStopLoss,
      target: this.analysis.suggestedTarget,
    };
    this.dossierService.get(suggestion.symbol).subscribe({
      next: (dossier) => {
        if (dossier.freshness === 'Fresh' || dossier.freshness === 'NeedsReview') {
          this.goToTradePlan(suggestion);
        } else {
          this.stashAndGoToDossier(suggestion);
        }
      },
      error: () => this.stashAndGoToDossier(suggestion),
    });
  }

  private goToTradePlan(suggestion: { symbol: string; entryPrice: number; stopLoss?: number; target?: number }): void {
    this.router.navigate(['/trade-plan'], {
      queryParams: { symbol: suggestion.symbol, entry: suggestion.entryPrice, sl: suggestion.stopLoss, tp: suggestion.target },
    });
  }

  private stashAndGoToDossier(suggestion: { symbol: string; entryPrice: number; stopLoss?: number; target?: number }): void {
    sessionStorage.setItem(this.PENDING_PLAN_KEY, JSON.stringify(suggestion));
    this.router.navigate(['/company-dossier', suggestion.symbol], { queryParams: { returnTo: 'trade-plan' } });
  }

  // --- Stock Lookup ---

  onSearchInput(): void {
    clearTimeout(this.searchTimeout);
    const kw = this.searchSymbol?.trim();
    if (!kw || kw.length < 2) {
      this.searchResults = [];
      return;
    }
    this.searchTimeout = setTimeout(() => {
      this.marketDataService.searchStocks(kw).subscribe({
        next: data => this.searchResults = data,
        error: () => this.searchResults = []
      });
    }, 300);
  }

  selectSearchResult(r: StockSearchResult): void {
    this.searchSymbol = r.symbol;
    this.searchResults = [];
    this.lookupStock();
  }

  lookupStock(): void {
    const sym = this.searchSymbol?.trim();
    if (!sym) return;
    this.searchResults = [];
    this.loadingDetail = true;
    this.stockDetail = null;
    this.tradingSummary = null;
    this.analysis = null;
    this.resetChart();

    this.marketDataService.getStockDetail(sym).subscribe({
      next: data => {
        this.stockDetail = data;
        this.loadingDetail = false;
        this.historySymbol = data.symbol;
        this.loadTradingSummary(data.symbol);
        this.loadTechnicalAnalysis(data.symbol);
      },
      error: () => {
        this.notificationService.error('Lỗi', 'Không tìm thấy dữ liệu cho mã ' + sym);
        this.loadingDetail = false;
      }
    });
  }

  loadTradingSummary(symbol: string): void {
    this.marketDataService.getTradingSummary(symbol).subscribe({
      next: data => {
        this.tradingSummary = data;
        this.summaryItems = [
          { label: '1 ngày', value: data.changeDay },
          { label: '1 tuần', value: data.changeWeek },
          { label: '1 tháng', value: data.changeMonth },
          { label: '3 tháng', value: data.change3Month },
          { label: '6 tháng', value: data.change6Month }
        ];
      },
      error: () => {}
    });
  }

  // --- Technical Analysis ---

  loadTechnicalAnalysis(symbol: string): void {
    this.analyzingSignal = true;
    this.analysis = null;
    this.resetChart();
    this.resetSignalSetups();
    this.marketDataService.getTechnicalAnalysis(symbol).subscribe({
      next: data => { this.analysis = data; this.analyzingSignal = false; this.loadSignalSetups(symbol); this.openStarredGroupOnce(); },
      error: () => { this.analyzingSignal = false; }
    });
  }

  /** Chỉ ở lần tra cứu đầu của trang: nếu có nhóm gắn sao thì mở sẵn nó. Đổi mã sau đó vẫn trở về chưa chọn nhóm như cũ. */
  private starredGroupApplied = false;
  private openStarredGroupOnce(): void {
    if (this.starredGroupApplied) return;
    this.starredGroupApplied = true;
    const group = firstStarredGroup();
    if (group) this.toggleGroup(group);
  }

  private loadSignalSetups(symbol: string): void {
    this.signalSetupsSub?.unsubscribe();
    this.signalSetupsLoading = true;
    this.signalSetupsError = null;
    this.signalSetupsSub = this.marketDataService.getSignalSetups(symbol).subscribe({
      next: data => {
        if (this.analysis?.symbol !== symbol) return;   // đã đổi mã
        this.signalSetups = data;
        this.signalSetupsLoading = false;
      },
      error: () => {
        if (this.analysis?.symbol !== symbol) return;
        this.signalSetupsLoading = false;
        this.signalSetupsError = 'Không tải được lịch sử setup';
      }
    });
  }

  private resetSignalSetups(): void {
    this.signalSetupsSub?.unsubscribe();
    this.signalSetupsSub = null;
    this.signalSetups = null;
    this.signalSetupsLoading = false;
    this.signalSetupsError = null;
  }

  // --- Biểu đồ chỉ báo theo nhóm ---

  /** Bấm nhóm đang chọn → bỏ chọn (chỉ còn nến). Bấm nhóm khác → vẽ nhóm đó; lần đầu thì tải chuỗi + phân tích cùng lúc. */
  toggleGroup(group: TaGroup): void {
    if (!this.analysis) return;
    this.selectedGroup = this.selectedGroup === group ? null : group;
    this.chartError = null;

    if (this.selectedGroup === null) {
      this.refreshLayers();
      return;
    }
    const symbol = this.analysis.symbol;
    const cached = this.seriesCache.get(symbol);
    if (cached) {
      this.currentSeries = cached;
      this.refreshLayers();
      return;
    }
    if (this.chartLoading) return;
    this.loadChartData(symbol);
  }

  private loadChartData(symbol: string): void {
    this.chartLoading = true;
    this.chartSub?.unsubscribe();
    this.chartSub = forkJoin([
      this.marketDataService.getTechnicalSeries(symbol),
      this.marketDataService.getTechnicalAnalysis(symbol)
    ]).subscribe({
      next: ([series, analysis]) => {
        // Đổi mã khi đang tải: resetChart đã huỷ subscription; kiểm thêm cho chắc.
        if (this.analysis?.symbol !== symbol) return;
        this.seriesCache.set(symbol, series);
        this.analysis = analysis;
        this.currentSeries = series;
        this.chartCandles = { open: series.open, high: series.high, low: series.low, close: series.close };
        this.chartLoading = false;
        this.refreshLayers();
      },
      error: () => {
        if (this.analysis?.symbol !== symbol) return;
        this.chartLoading = false;
        this.selectedGroup = null;
        this.chartError = 'Không tải được dữ liệu biểu đồ';
      }
    });
  }

  private refreshLayers(): void {
    const base = this.currentSeries && this.analysis
      ? buildGroupLayers(this.selectedGroup, this.currentSeries, this.analysis)
      : { overlays: [], panes: [], priceLines: [], notes: [] };
    this.groupLayers = withPattern(base, this.patternCandidate, this.currentSeries, this.showPattern);
    this.trapMarkers = buildTrapMarkers(this.analysis?.trapEvents);
    this.readNowLines = this.selectedGroup && this.currentSeries && this.analysis
      ? readNow(this.selectedGroup, this.currentSeries, this.analysis)
      : [];
  }

  /** Đổi mã: bỏ chọn nhóm, huỷ request đang bay, xoá cache — response muộn của mã cũ không vẽ lên mã mới. */
  private resetChart(): void {
    this.chartSub?.unsubscribe();
    this.chartSub = null;
    this.selectedGroup = null;
    this.chartError = null;
    this.chartLoading = false;
    this.currentSeries = null;
    this.seriesCache.clear();
    this.chartCandles = { open: [], high: [], low: [], close: [] };
    this.groupLayers = { overlays: [], panes: [], priceLines: [], notes: [] };
    this.trapMarkers = [];
    this.readNowLines = [];
  }

  getSignalEmoji(signal: string): string {
    switch (signal) {
      case 'strong_buy': return '🟢🟢';
      case 'buy': return '🟢';
      case 'strong_sell': return '🔴🔴';
      case 'sell': return '🔴';
      default: return '🟡';
    }
  }

  formatObv(obv: number): string {
    const abs = Math.abs(obv);
    const sign = obv < 0 ? '-' : '';
    if (abs >= 1_000_000) return `${sign}${(abs / 1_000_000).toFixed(1)}M`;
    if (abs >= 1_000) return `${sign}${Math.round(abs / 1_000)}K`;
    return obv.toFixed(0);
  }

  // --- Top Fluctuation ---

  loadTopFluctuation(floor: string): void {
    this.selectedFloor = floor;
    this.loadingTop = true;
    this.marketDataService.getTopFluctuation(floor).subscribe({
      next: data => { this.topFluctuations = data; this.loadingTop = false; },
      error: () => { this.loadingTop = false; }
    });
  }

  // --- History ---

  loadHistory(): void {
    if (!this.historySymbol.trim()) return;
    this.loadingHistory = true;
    this.historyLoaded = false;
    this.marketDataService.getPriceHistory(this.historySymbol.trim(), this.historyFrom, this.historyTo).subscribe({
      next: data => { this.priceHistory = data; this.loadingHistory = false; this.historyLoaded = true; },
      error: () => {
        this.notificationService.error('Lỗi', 'Lỗi khi tải lịch sử giá');
        this.loadingHistory = false;
        this.historyLoaded = true;
      }
    });
  }

  // --- Batch ---

  loadBatchPrices(): void {
    const symbols = normalizeSymbols(this.batchSymbols);
    if (symbols.length === 0) return;
    this.loadingBatch = true;
    const seq = ++this.batchSeq;
    this.marketDataService.getBatchPrices(symbols).subscribe({
      next: data => {
        if (seq !== this.batchSeq) return;   // đã có lần xin mới hơn (vd. bấm chip): bỏ câu trả lời muộn
        this.batchPrices = data;
        this.loadingBatch = false;
        if (data.length > 0) {   // danh sách gõ nhầm (không có giá) thì không nhớ
          // ô nhập hiện đúng danh sách đã chuẩn hoá, trừ khi người dùng đã gõ danh sách khác trong lúc chờ
          if (normalizeSymbols(this.batchSymbols).join(',') === symbols.join(',')) this.batchSymbols = symbols.join(',');
          MarketDataComponent.saveBoard(symbols);
        }
      },
      error: () => {
        if (seq !== this.batchSeq) return;
        this.notificationService.error('Lỗi', 'Lỗi khi tải bảng giá');
        this.loadingBatch = false;
      }
    });
  }

  /** Danh sách đã lưu lần trước; null khi chưa có, rỗng hoặc trình duyệt chặn lưu trữ. */
  private static readSavedBoard(): string | null {
    try {
      const saved = normalizeSymbols(localStorage.getItem(QUICK_BOARD_KEY) ?? '');
      return saved.length > 0 ? saved.join(',') : null;
    } catch { return null; }
  }

  private static saveBoard(symbols: string[]): void {
    saveQuickBoardSymbols(symbols);
  }

  // --- Gợi ý xem nhanh hôm nay ---

  /**
   * Ba nguồn độc lập: vị thế đang nắm, kế hoạch đang mở, các danh sách theo dõi. Nguồn nào lỗi hoặc rỗng thì chỉ chip đó biến mất,
   * lặng lẽ và không ảnh hưởng bảng giá. Danh sách theo dõi chỉ tải chi tiết khi bấm.
   */
  private loadQuickChips(): void {
    const fromSymbols = (key: string, title: string, list: readonly string[]): QuickChip[] => {
      const symbols = normalizeSymbols(list);
      return symbols.length > 0 ? [{ key, label: `${title} (${symbols.length})`, symbols }] : [];
    };
    forkJoin([
      this.positionsService.getAll().pipe(catchError(() => of(null))),
      this.tradePlanService.getAll(true).pipe(catchError(() => of(null))),
      this.watchlistService.getAll().pipe(catchError(() => of(null)))
    ]).subscribe(([positions, plans, lists]) => {
      this.quickChips = [
        ...fromSymbols('positions', 'Đang nắm giữ', (positions ?? []).map(p => p.symbol)),
        ...fromSymbols('plans', 'Mã có kế hoạch mở', (plans ?? []).map(p => p.symbol)),
        ...(lists ?? []).filter(w => w.itemCount > 0)
          .map(w => ({ key: `wl:${w.id}`, label: `${w.emoji ? w.emoji + ' ' : ''}${w.name} (${w.itemCount})`, watchlistId: w.id }))
      ];
    });
  }

  applyChip(chip: QuickChip): void {
    if (chip.symbols) {
      this.useSymbols(chip.symbols);
      return;
    }
    this.watchlistService.getDetail(chip.watchlistId!).pipe(catchError(() => of(null))).subscribe(detail => {
      if (!detail) {
        this.quickChips = this.quickChips.filter(c => c.key !== chip.key);   // nguồn lỗi thì ẩn chip, không báo lỗi
        return;
      }
      this.useSymbols(detail.items.map(i => i.symbol));
    });
  }

  /** Điền ô nhập bằng danh sách đã chuẩn hoá rồi xem giá luôn (loadBatchPrices sẽ nhớ danh sách khi thành công). */
  private useSymbols(list: readonly string[]): void {
    const symbols = normalizeSymbols(list);
    if (symbols.length === 0) return;
    this.batchSymbols = symbols.join(',');
    this.loadBatchPrices();
  }

  // --- Helpers ---

  getDailyChange(index: number): number {
    if (index >= this.priceHistory.length - 1) return 0;
    const current = this.priceHistory[index];
    const previous = this.priceHistory[index + 1];
    if (!previous || previous.close === 0) return 0;
    return ((current.close - previous.close) / previous.close) * 100;
  }

  formatNumber(value: number): string {
    return new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 2 }).format(value);
  }

  formatVolume(volume: number): string {
    if (volume >= 1000000) return (volume / 1000000).toFixed(1) + 'M';
    if (volume >= 1000) return (volume / 1000).toFixed(0) + 'K';
    return volume.toString();
  }

  formatBillion(value: number): string {
    if (value >= 1000) return (value / 1000).toFixed(1) + ' nghìn tỷ';
    return value.toFixed(1) + ' tỷ';
  }
}
