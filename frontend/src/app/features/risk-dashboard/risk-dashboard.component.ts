import { Component, OnDestroy, OnInit, ChangeDetectorRef, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterModule } from '@angular/router';
import { Subscription, forkJoin } from 'rxjs';
import { PortfolioService, PortfolioSummary } from '../../core/services/portfolio.service';
import { RiskService, RiskProfile, PortfolioRiskSummary, DrawdownResult, CorrelationMatrix, StopLossTargetsResponse, CorrelationPair, StopLossTargetItem, PortfolioOptimizationResult, ConcentrationAlert, SectorExposure, CorrelationWarning, TrailingStopAlertsResult, TrailingStopAlert, StressTestResult, RiskBudgetStatus } from '../../core/services/risk.service';
import { StrategyService, Strategy, StrategyPerformance } from '../../core/services/strategy.service';
import { VndCurrencyPipe } from '../../shared/pipes/vnd-currency.pipe';
import { AiChatPanelComponent } from '../../shared/components/ai-chat-panel/ai-chat-panel.component';
import { SymbolLinkDirective } from '../../shared/directives/symbol-link.directive';
import { TourService } from '../../core/services/tour.service';
import { RiskPositionsPanelComponent } from './panels/risk-positions-panel.component';
import { RiskSltpPanelComponent } from './panels/risk-sltp-panel.component';
import { RiskDrawdownPanelComponent } from './panels/risk-drawdown-panel.component';
import { RiskCorrelationPanelComponent } from './panels/risk-correlation-panel.component';
import { RiskProfileFormComponent } from './panels/risk-profile-form.component';
import { parseRiskTab, RISK_TABS, RiskTab } from './risk-tabs';

interface RiskOverview {
  totalValue: number;
  totalPositions: number;
  maxDrawdown: number;
  currentDrawdown: number;
  valueAtRisk: number;
  largestPosition: number;
  activeSLCount: number;
  triggeredSLCount: number;
  highCorrelationPairs: number;
}

interface StrategyScore {
  id: string;
  name: string;
  grade: string;
  score: number;
  winRate: number;
  profitFactor: number;
  totalTrades: number;
}

import { TOUR_ANCHORS } from '../../shared/tour/tour-anchors';
import { TourButtonComponent } from '../../shared/tour/tour-button.component';

@Component({
  selector: 'app-risk-dashboard',
  standalone: true,
  imports: [TourButtonComponent, SymbolLinkDirective, CommonModule, FormsModule, RouterModule, VndCurrencyPipe, AiChatPanelComponent,
    RiskPositionsPanelComponent, RiskSltpPanelComponent, RiskDrawdownPanelComponent, RiskCorrelationPanelComponent, RiskProfileFormComponent],
  template: `
    <div class="container mx-auto px-4 py-6">
      <div class="flex flex-wrap justify-between items-center gap-3 mb-6">
        <h1 class="text-2xl font-bold text-gray-800">Quản lý Rủi ro</h1>
        <div class="flex flex-wrap items-center gap-3">
          <app-tour-button tourId="risk-dashboard"></app-tour-button>
          <button *ngIf="selectedPortfolioId" (click)="showAiPanel = true"
            class="bg-purple-600 hover:bg-purple-700 text-white text-sm font-medium rounded-lg px-3 py-2 transition-colors flex items-center gap-1">
            🤖 AI Phân tích Rủi ro
          </button>
          <select [attr.data-tour]="TOUR_ANCHORS.riskDashboard.portfolioSelect" [(ngModel)]="selectedPortfolioId" (ngModelChange)="loadDashboard()"
            class="px-3 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-blue-500">
            <option value="">-- Chọn danh mục --</option>
            <option *ngFor="let p of portfolios" [value]="p.id">{{ p.name }}</option>
          </select>
        </div>
      </div>

      <div *ngIf="!selectedPortfolioId" class="text-center py-16 text-gray-400">
        Chọn danh mục để xem tổng quan rủi ro
      </div>

      <div *ngIf="selectedPortfolioId && loading" class="text-center py-16 text-gray-400">Đang tải...</div>

      <div *ngIf="selectedPortfolioId && !loading">
        <!-- Tabs -->
        <div class="bg-white rounded-lg shadow mb-6">
          <div class="border-b border-gray-200 overflow-x-auto scrollbar-hide">
            <nav class="flex space-x-4 px-4 min-w-max" role="tablist" aria-label="Các phần của trang rủi ro">
              <button *ngFor="let t of tabs" type="button" role="tab" [attr.data-testid]="'risk-tab-' + t.key"
                [attr.aria-selected]="tab === t.key" (click)="setTab(t.key)"
                [class.border-blue-500]="tab === t.key" [class.text-blue-600]="tab === t.key"
                [class.border-transparent]="tab !== t.key" [class.text-gray-500]="tab !== t.key"
                class="py-3 px-1 border-b-2 font-medium text-sm whitespace-nowrap min-h-[44px]">
                {{ t.label }}
              </button>
            </nav>
          </div>
        </div>

        <div role="tabpanel" data-testid="risk-panel-overview" [class.hidden]="tab !== 'overview'">
        <!-- Top Row: Risk Overview Cards -->
        <div class="grid grid-cols-1 sm:grid-cols-2 md:grid-cols-4 gap-4 mb-6">
          <div class="bg-white rounded-lg shadow p-4">
            <div class="text-xs text-gray-500 mb-1">Tổng giá trị</div>
            <div class="text-xl font-bold text-gray-800">{{ overview.totalValue | vndCurrency }}</div>
            <div class="text-xs text-gray-400">{{ overview.totalPositions }} vị thế</div>
          </div>
          <div class="bg-white rounded-lg shadow p-4">
            <div class="text-xs text-gray-500 mb-1">VaR (95%) <sup class="text-red-400 font-bold">1</sup></div>
            <div class="text-xl font-bold text-red-600">{{ overview.valueAtRisk | number:'1.2-2' }}%</div>
            <div class="text-xs text-gray-400">Mức lỗ tối đa 1 ngày, % giá trị danh mục</div>
          </div>
          <div class="bg-white rounded-lg shadow p-4">
            <div class="text-xs text-gray-500 mb-1">Sụt giảm tối đa <sup class="text-orange-400 font-bold">2</sup></div>
            <div class="text-xl font-bold text-red-600">{{ overview.maxDrawdown | number:'1.2-2' }}%</div>
            <div class="text-xs text-gray-400">Hiện tại: {{ overview.currentDrawdown | number:'1.2-2' }}%</div>
          </div>
          <div class="bg-white rounded-lg shadow p-4">
            <div class="text-xs text-gray-500 mb-1">Vị thế lớn nhất</div>
            <div class="text-xl font-bold" [class.text-red-600]="overview.largestPosition > 25"
              [class.text-yellow-600]="overview.largestPosition > 15 && overview.largestPosition <= 25"
              [class.text-green-600]="overview.largestPosition <= 15">
              {{ overview.largestPosition | number:'1.1-1' }}%
            </div>
            <div class="text-xs text-gray-400">của danh mục</div>
          </div>
        </div>

        <!-- Risk Health Bar -->
        <div [attr.data-tour]="TOUR_ANCHORS.riskDashboard.health" class="bg-white rounded-lg shadow p-6 mb-6">
          <div class="flex justify-between items-center mb-3">
            <h2 class="text-lg font-semibold">Sức khỏe rủi ro</h2>
            <span class="px-3 py-1 rounded-full text-sm font-bold"
              [class.bg-green-100]="riskHealthScore >= 70" [class.text-green-700]="riskHealthScore >= 70"
              [class.bg-yellow-100]="riskHealthScore >= 40 && riskHealthScore < 70"
              [class.text-yellow-700]="riskHealthScore >= 40 && riskHealthScore < 70"
              [class.bg-red-100]="riskHealthScore < 40" [class.text-red-700]="riskHealthScore < 40">
              {{ riskHealthScore }}/100
            </span>
          </div>
          <div class="w-full bg-gray-200 rounded-full h-4">
            <div class="h-4 rounded-full transition-all duration-500"
              [style.width.%]="riskHealthScore"
              [class.bg-green-500]="riskHealthScore >= 70"
              [class.bg-yellow-500]="riskHealthScore >= 40 && riskHealthScore < 70"
              [class.bg-red-500]="riskHealthScore < 40"></div>
          </div>
          <div class="grid grid-cols-1 sm:grid-cols-2 md:grid-cols-4 gap-3 mt-4">
            <div *ngFor="let item of healthItems" class="flex items-center gap-2 text-sm">
              <div class="w-3 h-3 rounded-full"
                [class.bg-green-500]="item.status === 'good'"
                [class.bg-yellow-500]="item.status === 'warning'"
                [class.bg-red-500]="item.status === 'danger'"></div>
              <span class="text-gray-600">{{ item.label }}</span>
            </div>
          </div>
        </div>

        <div class="grid grid-cols-1 lg:grid-cols-2 gap-6 mb-6">
          <!-- Risk Profile Compliance -->
          <div class="bg-white rounded-lg shadow p-6">
            <h2 class="text-lg font-semibold mb-4">Tuân thủ hồ sơ rủi ro</h2>
            <div *ngIf="!riskProfile" class="text-center py-4 text-gray-400">Chưa thiết lập hồ sơ rủi ro</div>
            <div *ngIf="riskProfile" class="space-y-3">
              <div *ngFor="let item of complianceItems" class="flex items-center justify-between">
                <div class="flex-1">
                  <div class="flex justify-between text-sm mb-1">
                    <span class="text-gray-600">{{ item.label }}</span>
                    <span class="font-medium" [class.text-green-600]="item.ok" [class.text-red-600]="!item.ok">
                      {{ item.current | number:'1.1-1' }}% / {{ item.limit | number:'1.1-1' }}%
                    </span>
                  </div>
                  <div class="w-full bg-gray-200 rounded-full h-2">
                    <div class="h-2 rounded-full"
                      [style.width.%]="Math.min((item.current / item.limit) * 100, 100)"
                      [class.bg-green-500]="item.ok" [class.bg-red-500]="!item.ok"></div>
                  </div>
                </div>
              </div>
            </div>
          </div>

          <!-- Stop-Loss Status -->
          <div [attr.data-tour]="TOUR_ANCHORS.riskDashboard.stopLoss" class="bg-white rounded-lg shadow p-6">
            <h2 class="text-lg font-semibold mb-4">Trạng thái cắt lỗ</h2>
            <div class="grid grid-cols-3 gap-4 mb-4">
              <div class="text-center bg-blue-50 rounded-lg p-3">
                <div class="text-2xl font-bold text-blue-700">{{ overview.activeSLCount }}</div>
                <div class="text-xs text-blue-500">Đang hoạt động</div>
              </div>
              <div class="text-center bg-red-50 rounded-lg p-3">
                <div class="text-2xl font-bold text-red-700">{{ overview.triggeredSLCount }}</div>
                <div class="text-xs text-red-500">Đã kích hoạt</div>
              </div>
              <div class="text-center bg-yellow-50 rounded-lg p-3">
                <div class="text-2xl font-bold text-yellow-700">{{ closestSLPercent | number:'1.1-1' }}%</div>
                <div class="text-xs text-yellow-500">Cắt lỗ gần nhất</div>
              </div>
            </div>
            <div *ngIf="nearestSLItems.length > 0" class="space-y-2">
              <div class="text-xs font-medium text-gray-500 uppercase">Vị thế gần mức cắt lỗ nhất</div>
              <div *ngFor="let item of nearestSLItems" class="flex justify-between items-center text-sm bg-gray-50 rounded p-2">
                <span class="font-medium" [appSymbolLink]="item.symbol">{{ item.symbol }}</span>
                <span class="text-red-600">{{ item.distancePercent | number:'1.1-1' }}% tới mức cắt lỗ</span>
              </div>
            </div>
          </div>
        </div>

        <!-- Risk Budget -->
        @if (riskBudget) {
        <div [attr.data-tour]="TOUR_ANCHORS.riskDashboard.budget" class="bg-white rounded-xl shadow-sm border p-6 mb-6" [class.border-red-300]="riskBudget.isLocked" [class.border-gray-200]="!riskBudget.isLocked">
          <h3 class="text-lg font-semibold text-gray-900 mb-4">Ngân sách rủi ro hôm nay</h3>
          <div class="grid grid-cols-1 sm:grid-cols-3 gap-4">
            <div class="text-center">
              <div class="text-2xl font-bold" [class.text-red-600]="riskBudget.isLocked" [class.text-gray-900]="!riskBudget.isLocked">
                {{ riskBudget.tradesToday }}{{ riskBudget.maxDailyTrades ? '/' + riskBudget.maxDailyTrades : '' }}
              </div>
              <div class="text-sm text-gray-500">Số lệnh hôm nay</div>
            </div>
            <div class="text-center">
              <div class="text-2xl font-bold" [class.text-red-600]="riskBudget.dailyPnl < 0" [class.text-emerald-600]="riskBudget.dailyPnl >= 0">
                {{ riskBudget.dailyPnl | number:'1.0-0' }}
              </div>
              <div class="text-sm text-gray-500">P&L hôm nay{{ riskBudget.dailyLossLimitPercent ? ' (giới hạn ' + riskBudget.dailyLossLimitPercent + '%)' : '' }}</div>
            </div>
            <div class="text-center">
              @if (riskBudget.isLocked) {
                <div class="text-lg font-bold text-red-600">Tạm khóa</div>
                <div class="text-xs text-red-500">{{ riskBudget.lockReason }}</div>
              } @else {
                <div class="text-lg font-bold text-emerald-600">Bình thường</div>
                <div class="text-xs text-gray-500">Tiếp tục giao dịch</div>
              }
            </div>
          </div>
        </div>
        }

        </div>

        <div role="tabpanel" data-testid="risk-panel-positions" [class.hidden]="tab !== 'positions'">
        <div class="bg-white rounded-lg shadow p-6 mb-6">
          <app-risk-positions-panel [riskSummary]="riskSummary" [riskProfile]="riskProfile" (changed)="loadDashboard(true)"></app-risk-positions-panel>
        </div>

        <div class="bg-white rounded-lg shadow p-6 mb-6">
          <app-risk-sltp-panel [portfolioId]="selectedPortfolioId" [slTargets]="slTargets" [riskSummary]="riskSummary" (changed)="loadDashboard(true)"></app-risk-sltp-panel>
        </div>

        <!-- Trailing Stop Monitoring -->
        <div *ngIf="trailingStopAlerts && trailingStopAlerts.alerts.length > 0" class="bg-white rounded-lg shadow p-6 mb-6">
          <div class="flex justify-between items-center mb-4">
            <h2 class="text-lg font-semibold">Giám sát Trailing Stop</h2>
            <div class="flex items-center gap-2">
              <span class="px-2 py-1 bg-blue-100 text-blue-700 rounded text-xs font-bold">
                {{ trailingStopAlerts.totalActiveTrailingStops }} hoạt động
              </span>
              <span *ngIf="trailingStopAlerts.alertCount > 0"
                class="px-2 py-1 bg-red-100 text-red-700 rounded text-xs font-bold">
                {{ trailingStopAlerts.alertCount }} cảnh báo
              </span>
            </div>
          </div>
          <div class="space-y-2">
            <div *ngFor="let alert of trailingStopAlerts.alerts"
              class="flex flex-col sm:flex-row sm:items-center justify-between p-3 rounded-lg gap-2"
              [class.bg-red-50]="alert.severity === 'danger'"
              [class.bg-yellow-50]="alert.severity === 'warning'"
              [class.bg-green-50]="alert.severity === 'safe'">
              <div class="flex items-center gap-3">
                <span class="font-bold" [appSymbolLink]="alert.symbol">{{ alert.symbol }}</span>
                <span class="text-sm text-gray-600">Giá: {{ alert.currentPrice | number:'1.0-0' }}</span>
                <span class="text-sm text-gray-600">TS: {{ alert.trailingStopPrice | number:'1.0-0' }}</span>
              </div>
              <div class="flex items-center gap-2">
                <span class="text-sm font-medium"
                  [class.text-red-700]="alert.severity === 'danger'"
                  [class.text-yellow-700]="alert.severity === 'warning'"
                  [class.text-green-700]="alert.severity === 'safe'">
                  {{ alert.distancePercent | number:'1.1-1' }}% tới trigger
                </span>
                <span *ngIf="alert.shouldUpdatePrice"
                  class="px-2 py-0.5 bg-blue-100 text-blue-700 rounded text-xs font-medium">
                  Nâng TS → {{ alert.newTrailingStopPrice | number:'1.0-0' }}
                </span>
              </div>
            </div>
          </div>
        </div>

        </div>

        <div role="tabpanel" data-testid="risk-panel-portfolio" [class.hidden]="tab !== 'portfolio'">
        <!-- Portfolio Optimizer -->
        <div class="bg-white rounded-lg shadow p-6 mb-6" *ngIf="optimization">
          <div class="flex justify-between items-center mb-4">
            <h2 class="text-lg font-semibold">Tối ưu hóa danh mục</h2>
            <div class="flex items-center gap-2">
              <span class="text-sm text-gray-500">Điểm đa dạng hóa:</span>
              <span class="px-3 py-1 rounded-full text-sm font-bold"
                [class.bg-green-100]="optimization.diversificationScore >= 70"
                [class.text-green-700]="optimization.diversificationScore >= 70"
                [class.bg-yellow-100]="optimization.diversificationScore >= 40 && optimization.diversificationScore < 70"
                [class.text-yellow-700]="optimization.diversificationScore >= 40 && optimization.diversificationScore < 70"
                [class.bg-red-100]="optimization.diversificationScore < 40"
                [class.text-red-700]="optimization.diversificationScore < 40">
                {{ optimization.diversificationScore | number:'1.0-0' }}/100
              </span>
            </div>
          </div>

          <!-- Concentration Alerts -->
          <div *ngIf="optimization.concentrationAlerts.length > 0" class="mb-4">
            <h3 class="text-sm font-medium text-gray-600 mb-2">Cảnh báo tập trung</h3>
            <div class="space-y-2">
              <div *ngFor="let alert of optimization.concentrationAlerts"
                class="flex items-center justify-between p-3 rounded-lg"
                [class.bg-red-50]="alert.severity === 'danger'"
                [class.bg-yellow-50]="alert.severity === 'warning'">
                <div class="flex items-center gap-2">
                  <span class="font-bold text-sm" [appSymbolLink]="alert.symbol">{{ alert.symbol }}</span>
                  <span class="text-sm text-gray-600">chiếm {{ alert.positionPercent | number:'1.1-1' }}%</span>
                </div>
                <div class="flex items-center gap-2">
                  <span class="text-xs text-gray-500">Giới hạn {{ alert.limit | number:'1.0-0' }}%</span>
                  <span class="px-2 py-0.5 rounded text-xs font-bold"
                    [class.bg-red-200]="alert.severity === 'danger'" [class.text-red-800]="alert.severity === 'danger'"
                    [class.bg-yellow-200]="alert.severity === 'warning'" [class.text-yellow-800]="alert.severity === 'warning'">
                    {{ alert.severity === 'danger' ? 'Nguy hiểm' : 'Cảnh báo' }}
                  </span>
                </div>
              </div>
            </div>
          </div>

          <!-- Sector Diversification -->
          <div class="mb-4">
            <h3 class="text-sm font-medium text-gray-600 mb-2">Phân bổ theo ngành</h3>
            <div class="space-y-2">
              <div *ngFor="let sector of optimization.sectorExposures" class="space-y-1">
                <div class="flex justify-between text-sm">
                  <div class="flex items-center gap-2">
                    <span class="font-medium" [class.text-red-600]="sector.isOverweight">{{ sector.sector }}</span>
                    <span class="text-xs text-gray-400">({{ sector.symbols.join(', ') }})</span>
                  </div>
                  <span class="font-medium" [class.text-red-600]="sector.isOverweight" [class.text-green-600]="!sector.isOverweight">
                    {{ sector.exposurePercent | number:'1.1-1' }}%
                  </span>
                </div>
                <div class="w-full bg-gray-200 rounded-full h-2">
                  <div class="h-2 rounded-full transition-all"
                    [style.width.%]="Math.min(sector.exposurePercent, 100)"
                    [class.bg-red-500]="sector.isOverweight" [class.bg-blue-500]="!sector.isOverweight">
                  </div>
                </div>
              </div>
            </div>
          </div>

          <!-- Recommendations -->
          <div *ngIf="optimization.recommendations.length > 0">
            <h3 class="text-sm font-medium text-gray-600 mb-2">Gợi ý tối ưu</h3>
            <div class="space-y-1">
              <div *ngFor="let rec of optimization.recommendations" class="flex items-start gap-2 text-sm text-gray-700">
                <span class="text-blue-500 mt-0.5">•</span>
                <span>{{ rec }}</span>
              </div>
            </div>
          </div>
        </div>

        <div *ngIf="optimizationLoading" class="bg-white rounded-lg shadow p-6 mb-6 text-center text-gray-400">
          Đang phân tích tối ưu hóa danh mục...
        </div>

        <div class="bg-white rounded-lg shadow p-6 mb-6">
          <app-risk-correlation-panel [correlationMatrix]="correlationMatrix"></app-risk-correlation-panel>
        </div>

        <div class="bg-white rounded-lg shadow p-6 mb-6">
          <app-risk-drawdown-panel [drawdownResult]="drawdownResult"></app-risk-drawdown-panel>
        </div>

        <div class="grid grid-cols-1 gap-6 mb-6">
          <!-- Strategy Scorecard -->
          <div class="bg-white rounded-lg shadow p-6">
            <h2 class="text-lg font-semibold mb-4">Điểm chiến lược</h2>
            <div *ngIf="strategyScores.length === 0" class="text-center py-4 text-gray-400">
              Chưa có dữ liệu chiến lược
            </div>
            <div class="space-y-3">
              <div *ngFor="let s of strategyScores" class="flex items-center gap-3 bg-gray-50 rounded-lg p-3">
                <div class="w-10 h-10 rounded-full flex items-center justify-center font-bold text-lg"
                  [class.bg-green-100]="s.grade === 'A' || s.grade === 'B'"
                  [class.text-green-700]="s.grade === 'A' || s.grade === 'B'"
                  [class.bg-yellow-100]="s.grade === 'C'"
                  [class.text-yellow-700]="s.grade === 'C'"
                  [class.bg-red-100]="s.grade === 'D' || s.grade === 'F'"
                  [class.text-red-700]="s.grade === 'D' || s.grade === 'F'">
                  {{ s.grade }}
                </div>
                <div class="flex-1">
                  <div class="font-medium text-sm">{{ s.name }}</div>
                  <div class="text-xs text-gray-500">
                    Win<sup class="text-emerald-500 font-bold">3</sup>: {{ s.winRate | number:'1.0-0' }}% | PF<sup class="text-blue-400 font-bold">4</sup>: {{ s.profitFactor | number:'1.1-1' }} | {{ s.totalTrades }} GD
                  </div>
                </div>
                <div class="text-sm font-bold">{{ s.score }}/100</div>
              </div>
            </div>
          </div>
        </div>

        </div>

        <div role="tabpanel" data-testid="risk-panel-profile" [class.hidden]="tab !== 'profile'">
        <div [attr.data-tour]="TOUR_ANCHORS.riskDashboard.profileSetup" class="bg-white rounded-lg shadow p-6 mt-6">
          <app-risk-profile-form [portfolioId]="selectedPortfolioId" [riskProfile]="riskProfile" (profileSaved)="loadDashboard(true)"></app-risk-profile-form>
        </div>

        <!-- Stress Test / What-If -->
        <div [attr.data-tour]="TOUR_ANCHORS.riskDashboard.stress" class="bg-white rounded-lg shadow p-6 mt-6">
          <h2 class="text-lg font-semibold mb-4">Stress Test — Mô phỏng kịch bản</h2>
          <p class="text-sm text-gray-500 mb-4">Ước tính ảnh hưởng lên danh mục nếu VNINDEX biến động mạnh (dựa trên beta ước tính)</p>

          <div class="grid grid-cols-1 sm:grid-cols-2 md:grid-cols-5 gap-3 mb-6">
            <button *ngFor="let scenario of stressScenarios"
              (click)="runStressTest(scenario.marketChange)"
              class="px-3 py-3 rounded-lg border-2 text-center transition-all text-sm font-medium"
              [class.border-blue-500]="stressScenario === scenario.marketChange"
              [class.bg-blue-50]="stressScenario === scenario.marketChange"
              [class.border-gray-200]="stressScenario !== scenario.marketChange"
              [class.hover:border-gray-400]="stressScenario !== scenario.marketChange">
              <div class="font-bold" [class.text-red-600]="scenario.marketChange < 0" [class.text-green-600]="scenario.marketChange > 0">
                {{ scenario.marketChange > 0 ? '+' : '' }}{{ scenario.marketChange }}%
              </div>
              <div class="text-xs text-gray-500">{{ scenario.label }}</div>
            </button>
          </div>

          <!-- Custom scenario -->
          <div class="flex items-center gap-3 mb-6">
            <label class="text-sm text-gray-600 whitespace-nowrap">Hoặc nhập tùy chỉnh:</label>
            <input [(ngModel)]="customScenarioChange" type="number" step="1" placeholder="-10"
              class="w-24 px-3 py-2 border border-gray-300 rounded-lg text-sm focus:ring-2 focus:ring-blue-500">
            <span class="text-sm text-gray-500">%</span>
            <button (click)="runStressTest(customScenarioChange)"
              class="px-4 py-2 bg-blue-600 hover:bg-blue-700 text-white rounded-lg text-sm font-medium transition-colors">
              Mô phỏng
            </button>
          </div>

          <!-- Stress test results -->
          <div *ngIf="stressResults.length > 0">
            <div class="mb-4 p-4 rounded-lg"
              [class.bg-red-50]="stressTotalImpact < 0" [class.bg-green-50]="stressTotalImpact >= 0">
              <div class="flex justify-between items-center">
                <span class="text-sm font-medium text-gray-700">Ảnh hưởng tổng danh mục</span>
                <span class="text-xl font-bold" [class.text-red-700]="stressTotalImpact < 0" [class.text-green-700]="stressTotalImpact >= 0">
                  {{ stressTotalImpact >= 0 ? '+' : '' }}{{ stressTotalImpact | number:'1.0-0' }} đ
                  ({{ stressTotalImpactPercent >= 0 ? '+' : '' }}{{ stressTotalImpactPercent | number:'1.2-2' }}%)
                </span>
              </div>
            </div>

            <table class="w-full text-sm">
              <thead class="bg-gray-50">
                <tr>
                  <th class="px-4 py-2 text-left text-xs text-gray-500">Mã CP</th>
                  <th class="px-4 py-2 text-right text-xs text-gray-500">Giá trị hiện tại</th>
                  <th class="px-4 py-2 text-right text-xs text-gray-500">Hệ số Beta <sup class="text-violet-400 font-bold">5</sup></th>
                  <th class="px-4 py-2 text-right text-xs text-gray-500">Ảnh hưởng</th>
                  <th class="px-4 py-2 text-right text-xs text-gray-500">Giá trị sau</th>
                </tr>
              </thead>
              <tbody class="divide-y">
                <tr *ngFor="let r of stressResults" class="hover:bg-gray-50">
                  <td class="px-4 py-2 font-medium" [appSymbolLink]="r.symbol">{{ r.symbol }}</td>
                  <td class="px-4 py-2 text-right">{{ r.currentValue | number:'1.0-0' }}</td>
                  <td class="px-4 py-2 text-right">{{ r.beta | number:'1.2-2' }}</td>
                  <td class="px-4 py-2 text-right font-medium" [class.text-red-600]="r.impact < 0" [class.text-green-600]="r.impact >= 0">
                    {{ r.impact >= 0 ? '+' : '' }}{{ r.impact | number:'1.0-0' }}
                  </td>
                  <td class="px-4 py-2 text-right">{{ r.afterValue | number:'1.0-0' }}</td>
                </tr>
              </tbody>
            </table>
          </div>

          <div *ngIf="stressResults.length === 0 && stressScenario !== null" class="text-center py-4 text-gray-400">
            Không có vị thế nào để mô phỏng
          </div>
        </div>

        <!-- Glossary -->
        <div class="mt-6 rounded-lg bg-gray-50 border border-gray-200 px-4 py-3 text-xs text-gray-500 space-y-1">
          <div class="font-medium text-gray-600 mb-1">Giải thích thuật ngữ</div>
          <div><sup class="text-red-400 font-bold">1</sup> <strong>VaR 95% (Value at Risk):</strong> Mức lỗ tối đa dự kiến trong 1 ngày, tính bằng % giá trị danh mục, với xác suất 95% — chỉ có 5% khả năng thua lỗ vượt mức này trong điều kiện thị trường thông thường.</div>
          <div><sup class="text-orange-400 font-bold">2</sup> <strong>Max Drawdown — Sụt giảm tối đa:</strong> Khoảng cách từ đỉnh cao nhất xuống đáy thấp nhất trong lịch sử danh mục (VD: -25% = có lúc danh mục giảm 25% từ đỉnh).</div>
          <div><sup class="text-emerald-500 font-bold">3</sup> <strong>Win Rate (Tỷ lệ thắng):</strong> % số lệnh có lãi trên tổng số lệnh. VD: 60% = 6/10 lệnh thắng. Cần kết hợp với Profit Factor để đánh giá toàn diện.</div>
          <div><sup class="text-blue-400 font-bold">4</sup> <strong>Profit Factor (PF):</strong> Tổng lãi gộp ÷ Tổng lỗ gộp. PF > 1.5 là tốt; PF = 1 = hòa vốn; PF &lt; 1 = chiến lược thua lỗ tổng thể.</div>
          <div><sup class="text-violet-400 font-bold">5</sup> <strong>Beta:</strong> Hệ số đo độ nhạy cảm của cổ phiếu so với VN-Index. Beta = 1.5 → CP tăng/giảm ~1.5% khi VNIndex thay đổi 1%.</div>
          <div><sup class="text-amber-400 font-bold">6</sup> <strong>Tương quan (Correlation):</strong> Mức độ hai CP biến động cùng chiều. Từ -1 (hoàn toàn ngược chiều) đến +1 (hoàn toàn cùng chiều). Correlation &gt; 0.7 = rủi ro tập trung, nếu một cổ giảm thì cổ kia cũng giảm theo.</div>
        </div>
        </div>

      </div>
    </div>

    <app-ai-chat-panel
      [(isOpen)]="showAiPanel"
      title="AI Phân tích Rủi ro"
      useCase="risk-assessment"
      [contextData]="{ portfolioId: selectedPortfolioId }">
    </app-ai-chat-panel>
  `
})
export class RiskDashboardComponent implements OnInit, OnDestroy {
  /** Mỏ neo tour hướng dẫn: mẫu gắn qua [attr.data-tour], tour-config.spec kiểm đủ. */
  readonly TOUR_ANCHORS = TOUR_ANCHORS;
  portfolios: PortfolioSummary[] = [];
  selectedPortfolioId = '';
  showAiPanel = false;
  loading = false;
  riskProfile: RiskProfile | null = null;
  Math = Math;

  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly tour = inject(TourService);
  private readonly cdr = inject(ChangeDetectorRef);
  private unregisterTourTabs: (() => void) | null = null;
  private querySub: { unsubscribe(): void } | null = null;
  /** Các yêu cầu của lần tải mới nhất; lần tải sau huỷ lần trước (xem loadDashboard). */
  private loadSubs = new Subscription();

  readonly tabs = RISK_TABS;
  /** Phần đang mở của trang, lấy từ ?tab= (thiếu hoặc sai thì Tổng quan). */
  tab: RiskTab = 'overview';

  // Dữ liệu thô của lần tải gần nhất, truyền cho các khối con (Vị thế, SL/TP, Tương quan, Drawdown)
  riskSummary: PortfolioRiskSummary | null = null;
  drawdownResult: DrawdownResult | null = null;
  correlationMatrix: CorrelationMatrix | null = null;
  slTargets: StopLossTargetsResponse | null = null;

  overview: RiskOverview = {
    totalValue: 0, totalPositions: 0, maxDrawdown: 0, currentDrawdown: 0,
    valueAtRisk: 0, largestPosition: 0, activeSLCount: 0, triggeredSLCount: 0,
    highCorrelationPairs: 0
  };

  riskHealthScore = 0;
  healthItems: { label: string; status: string }[] = [];
  complianceItems: { label: string; current: number; limit: number; ok: boolean }[] = [];
  highCorrelationPairs: CorrelationPair[] = [];
  nearestSLItems: { symbol: string; distancePercent: number }[] = [];
  closestSLPercent = 0;
  strategyScores: StrategyScore[] = [];

  // Portfolio Optimization
  optimization: PortfolioOptimizationResult | null = null;
  optimizationLoading = false;

  // Trailing Stop Alerts
  trailingStopAlerts: TrailingStopAlertsResult | null = null;

  // Risk Budget
  riskBudget: { tradesToday: number; maxDailyTrades?: number; dailyPnl: number; dailyLossLimitPercent?: number; isLocked: boolean; lockReason?: string } | null = null;

  // Stress Test
  stressScenarios = [
    { label: 'Sập mạnh', marketChange: -20 },
    { label: 'Giảm sâu', marketChange: -10 },
    { label: 'Điều chỉnh', marketChange: -5 },
    { label: 'Hồi phục', marketChange: 5 },
    { label: 'Tăng mạnh', marketChange: 15 },
  ];
  stressScenario: number | null = null;
  customScenarioChange = -10;
  stressResults: { symbol: string; currentValue: number; beta: number; impact: number; afterValue: number }[] = [];
  stressTotalImpact = 0;
  stressTotalImpactPercent = 0;
  private lastRiskSummary: PortfolioRiskSummary | null = null;

  constructor(
    private portfolioService: PortfolioService,
    private riskService: RiskService,
    private strategyService: StrategyService
  ) {}

  ngOnInit(): void {
    this.querySub = this.route.queryParamMap.subscribe(q => { this.tab = parseRiskTab(q.get('tab')); });
    this.unregisterTourTabs = this.tour.registerTabActivator(tab => this.activateTab(tab));
    this.portfolioService.getAll().subscribe({
      next: (data) => {
        this.portfolios = data;
        if (data.length > 0) {
          this.selectedPortfolioId = data[0].id;
          this.loadDashboard();
        }
      }
    });
  }

  ngOnDestroy(): void {
    this.loadSubs.unsubscribe();
    this.querySub?.unsubscribe();
    this.unregisterTourTabs?.();
  }

  /** Bấm một tab: đổi phần đang mở và ghi ?tab= (mặc định Tổng quan thì bỏ khoá), thay lịch sử để Back không bị kẹt. */
  setTab(next: string): void {
    const tab = parseRiskTab(next);
    this.tab = tab;
    this.router.navigate([], { relativeTo: this.route, queryParams: { tab: tab === 'overview' ? null : tab }, queryParamsHandling: 'merge', replaceUrl: true });
  }

  /** Tour gọi trước mỗi bước cần một tab: hiện tab ngay (đồng bộ) để mỏ neo có khung vẽ trước khi tour đo. */
  private activateTab(next: string): void {
    this.tab = parseRiskTab(next);
    this.cdr.detectChanges();
  }

  /** `silent`: làm mới sau khi lưu / dời SL — không bật "Đang tải..." để các panel đang mở (biểu mẫu, thông báo đã lưu) không bị dựng lại. */
  private clearLoadedData(): void {
    this.riskSummary = null;
    this.drawdownResult = null;
    this.correlationMatrix = null;
    this.slTargets = null;
    this.riskProfile = null;
  }

  loadDashboard(silent = false): void {
    if (!this.selectedPortfolioId) return;
    if (!silent) this.loading = true;

    // Chỉ lần tải mới nhất được ghi vào màn hình: huỷ mọi yêu cầu còn treo của lần trước (đổi danh mục giữa chừng, làm mới chồng nhau),
    // nếu không phản hồi chậm của danh mục cũ ghi đè danh mục mới.
    this.loadSubs.unsubscribe();
    const subs = this.loadSubs = new Subscription();

    // Tải đầy đủ (đổi danh mục, vào trang): bỏ dữ liệu của lần trước để không hiện số của danh mục cũ dưới tên danh mục mới,
    // và để ô hồ sơ không điền sẵn theo danh mục cũ. Làm mới im lặng giữ nguyên dữ liệu cũ trong lúc tải.
    if (!silent) this.clearLoadedData();

    subs.add(forkJoin({
      risk: this.riskService.getPortfolioRiskSummary(this.selectedPortfolioId),
      drawdown: this.riskService.getDrawdown(this.selectedPortfolioId),
      correlation: this.riskService.getCorrelation(this.selectedPortfolioId),
      stopLoss: this.riskService.getStopLossTargets(this.selectedPortfolioId),
    }).subscribe({
      next: ({ risk, drawdown, correlation, stopLoss }) => {
        this.lastRiskSummary = risk;
        this.riskSummary = risk;
        this.drawdownResult = drawdown;
        this.correlationMatrix = correlation;
        this.slTargets = stopLoss;
        // Overview
        this.overview.totalValue = risk.totalValue;
        this.overview.totalPositions = risk.positionCount;
        this.overview.valueAtRisk = risk.valueAtRisk95;
        this.overview.largestPosition = risk.largestPositionPercent;
        this.overview.maxDrawdown = drawdown.maxDrawdownPercent;
        this.overview.currentDrawdown = drawdown.currentDrawdownPercent;

        // Correlation
        this.highCorrelationPairs = correlation.pairs.filter(p => Math.abs(p.correlation) > 0.7);
        this.overview.highCorrelationPairs = this.highCorrelationPairs.length;

        // Stop-loss
        const slItems = stopLoss.items || [];
        this.overview.activeSLCount = slItems.filter(s => !s.isStopLossTriggered && !s.isTargetTriggered).length;
        this.overview.triggeredSLCount = slItems.filter(s => s.isStopLossTriggered).length;

        // Nearest SL items from position risk
        this.nearestSLItems = risk.positions
          .filter(p => p.distanceToStopLossPercent > 0)
          .sort((a, b) => a.distanceToStopLossPercent - b.distanceToStopLossPercent)
          .slice(0, 5)
          .map(p => ({ symbol: p.symbol, distancePercent: p.distanceToStopLossPercent }));
        this.closestSLPercent = this.nearestSLItems.length > 0 ? this.nearestSLItems[0].distancePercent : 0;

        // Load risk profile
        subs.add(this.riskService.getRiskProfile(this.selectedPortfolioId).subscribe({
          next: (profile) => {
            this.riskProfile = profile;
            this.buildCompliance(risk, profile);
            this.calculateHealthScore(risk, drawdown, profile);
          },
          error: () => {
            this.riskProfile = null;
            this.calculateHealthScore(risk, drawdown, null);
          }
        }));

        this.loading = false;
      },
      error: () => {
        this.clearLoadedData();
        this.loading = false;
      }
    }));

    // Load strategy scores
    this.loadStrategyScores();

    // Load portfolio optimization
    this.optimizationLoading = true;
    subs.add(this.riskService.getPortfolioOptimization(this.selectedPortfolioId).subscribe({
      next: (data) => {
        this.optimization = data;
        this.optimizationLoading = false;
      },
      error: () => {
        this.optimization = null;
        this.optimizationLoading = false;
      }
    }));

    // Load trailing stop alerts
    subs.add(this.riskService.getTrailingStopAlerts(this.selectedPortfolioId).subscribe({
      next: (data) => this.trailingStopAlerts = data,
      error: () => this.trailingStopAlerts = null
    }));

    // Load risk budget
    subs.add(this.riskService.getRiskBudget(this.selectedPortfolioId).subscribe({
      next: (budget) => this.riskBudget = budget,
      error: () => this.riskBudget = null
    }));
  }

  buildCompliance(risk: PortfolioRiskSummary, profile: RiskProfile): void {
    this.complianceItems = [
      {
        label: 'Vị thế lớn nhất',
        current: risk.largestPositionPercent,
        limit: profile.maxPositionSizePercent,
        ok: risk.largestPositionPercent <= profile.maxPositionSizePercent
      },
      {
        label: 'Drawdown hiện tại',
        current: Math.abs(this.overview.currentDrawdown),
        limit: profile.maxDrawdownAlertPercent,
        ok: Math.abs(this.overview.currentDrawdown) <= profile.maxDrawdownAlertPercent
      }
    ];
  }

  calculateHealthScore(risk: PortfolioRiskSummary, drawdown: DrawdownResult, profile: RiskProfile | null): void {
    let score = 100;
    this.healthItems = [];

    // Drawdown check
    if (Math.abs(drawdown.currentDrawdownPercent) > 15) {
      score -= 30;
      this.healthItems.push({ label: 'Drawdown cao', status: 'danger' });
    } else if (Math.abs(drawdown.currentDrawdownPercent) > 8) {
      score -= 15;
      this.healthItems.push({ label: 'Drawdown trung bình', status: 'warning' });
    } else {
      this.healthItems.push({ label: 'Drawdown thấp', status: 'good' });
    }

    // Concentration check
    if (risk.largestPositionPercent > 30) {
      score -= 20;
      this.healthItems.push({ label: 'Tập trung cao', status: 'danger' });
    } else if (risk.largestPositionPercent > 20) {
      score -= 10;
      this.healthItems.push({ label: 'Tập trung vừa', status: 'warning' });
    } else {
      this.healthItems.push({ label: 'Đa dạng hóa tốt', status: 'good' });
    }

    // Correlation check
    if (this.highCorrelationPairs.length > 3) {
      score -= 15;
      this.healthItems.push({ label: 'Tương quan cao', status: 'danger' });
    } else if (this.highCorrelationPairs.length > 0) {
      score -= 5;
      this.healthItems.push({ label: 'Tương quan vừa', status: 'warning' });
    } else {
      this.healthItems.push({ label: 'Tương quan thấp', status: 'good' });
    }

    // Stop-loss coverage — chấm theo ngưỡng THẬT của vị thế, không theo activeSLCount.
    // activeSLCount chỉ đếm bản ghi stop_loss_targets, nên vị thế có SL trong kế hoạch
    // vẫn bị dán nhãn "Thiếu cắt lỗ" và trừ 20 điểm. Xem ADR-0017.
    const hasSL = risk.positions.some(p => p.stopLossPrice != null);
    if (!hasSL && risk.positionCount > 0) {
      score -= 20;
      this.healthItems.push({ label: 'Thiếu cắt lỗ', status: 'danger' });
    } else {
      this.healthItems.push({ label: 'Có cắt lỗ', status: 'good' });
    }

    this.riskHealthScore = Math.max(0, Math.min(100, score));
  }

  loadStrategyScores(): void {
    this.strategyService.getAll().subscribe({
      next: (strategies) => {
        const active = strategies.filter(s => s.isActive);
        if (active.length === 0) { this.strategyScores = []; return; }

        const scores: StrategyScore[] = [];
        let loaded = 0;
        active.forEach(s => {
          this.strategyService.getPerformance(s.id).subscribe({
            next: (perf) => {
              scores.push(this.scoreStrategy(s, perf));
              loaded++;
              if (loaded === active.length) {
                this.strategyScores = scores.sort((a, b) => b.score - a.score);
              }
            },
            error: () => {
              loaded++;
              if (loaded === active.length) {
                this.strategyScores = scores.sort((a, b) => b.score - a.score);
              }
            }
          });
        });
      }
    });
  }

  scoreStrategy(s: Strategy, perf: StrategyPerformance): StrategyScore {
    let score = 0;
    // Win rate: 0-30 points
    score += Math.min(30, perf.winRate * 0.6);
    // Profit factor: 0-30 points
    score += Math.min(30, perf.profitFactor * 15);
    // Enough trades: 0-20 points
    score += Math.min(20, perf.totalTrades * 2);
    // Consistency (avg win vs avg loss): 0-20 points
    if (perf.averageLoss !== 0) {
      const ratio = Math.abs(perf.averageWin / perf.averageLoss);
      score += Math.min(20, ratio * 10);
    }
    score = Math.round(Math.min(100, score));

    let grade = 'F';
    if (score >= 85) grade = 'A';
    else if (score >= 70) grade = 'B';
    else if (score >= 55) grade = 'C';
    else if (score >= 40) grade = 'D';

    return {
      id: s.id, name: s.name, grade, score,
      winRate: perf.winRate, profitFactor: perf.profitFactor, totalTrades: perf.totalTrades
    };
  }

  // --- Stress Test ---
  runStressTest(marketChangePercent: number): void {
    if (!this.selectedPortfolioId) return;
    this.stressScenario = marketChangePercent;
    this.riskService.stressTest(this.selectedPortfolioId, marketChangePercent).subscribe({
      next: (result) => {
        this.stressResults = result.positions.map(p => ({
          symbol: p.symbol,
          currentValue: p.marketValue,
          beta: p.beta,
          impact: p.impact,
          afterValue: p.valueAfter
        }));
        this.stressTotalImpact = result.totalImpact;
        this.stressTotalImpactPercent = result.totalImpactPercent;
      },
      error: () => {
        this.stressResults = [];
        this.stressTotalImpact = 0;
        this.stressTotalImpactPercent = 0;
      }
    });
  }
}
