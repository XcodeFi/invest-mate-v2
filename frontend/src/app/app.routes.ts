import { Routes } from '@angular/router';
import { AuthGuard } from './core/guards/auth.guard';
import { AdminGuard } from './core/guards/admin.guard';

export const routes: Routes = [
  {
    path: '',
    redirectTo: '/dashboard',
    pathMatch: 'full'
  },
  {
    path: 'auth',
    loadChildren: () => import('./features/auth/auth.routes').then(m => m.AUTH_ROUTES)
  },
  {
    path: 'dashboard',
    loadComponent: () => import('./features/dashboard/dashboard.component').then(m => m.DashboardComponent),
    canActivate: [AuthGuard]
  },
  {
    path: 'portfolios',
    loadChildren: () => import('./features/portfolios/portfolios.routes').then(m => m.PORTFOLIOS_ROUTES),
    canActivate: [AuthGuard]
  },
  {
    path: 'trades',
    loadChildren: () => import('./features/trades/trades.routes').then(m => m.TRADES_ROUTES),
    canActivate: [AuthGuard]
  },
  {
    path: 'analytics',
    loadComponent: () => import('./features/analytics/analytics.component').then(m => m.AnalyticsComponent),
    canActivate: [AuthGuard]
  },
  {
    path: 'market-data',
    loadComponent: () => import('./features/market-data/market-data.component').then(m => m.MarketDataComponent),
    canActivate: [AuthGuard]
  },
  {
    path: 'screener',
    loadComponent: () => import('./features/screener/screener.component').then(m => m.ScreenerComponent),
    canActivate: [AuthGuard]
  },
  {
    path: 'mood-journal',
    loadComponent: () => import('./features/mood-journal/mood-journal.component').then(m => m.MoodJournalComponent),
    canActivate: [AuthGuard]
  },
  {
    path: 'capital-flows',
    loadComponent: () => import('./features/capital-flows/capital-flows.component').then(m => m.CapitalFlowsComponent),
    canActivate: [AuthGuard]
  },
  {
    path: 'corporate-actions',
    loadComponent: () => import('./features/corporate-actions/corporate-actions.component').then(m => m.CorporateActionsComponent),
    canActivate: [AuthGuard]
  },
  {
    path: 'snapshots',
    loadComponent: () => import('./features/snapshots/snapshots.component').then(m => m.SnapshotsComponent),
    canActivate: [AuthGuard]
  },
  {
    // Trang Rủi ro chi tiết đã gộp vào Quản lý rủi ro; giữ địa chỉ cũ để dấu trang không hỏng
    path: 'risk',
    redirectTo: '/risk-dashboard',
    pathMatch: 'full'
  },
  {
    path: 'advanced-analytics',
    redirectTo: '/analytics',
    pathMatch: 'full'
  },
  {
    path: 'strategies',
    loadComponent: () => import('./features/strategies/strategies.component').then(m => m.StrategiesComponent),
    canActivate: [AuthGuard]
  },
  {
    path: 'journals',
    loadComponent: () => import('./features/journals/journals.component').then(m => m.JournalsComponent),
    canActivate: [AuthGuard]
  },
  {
    path: 'alerts',
    loadComponent: () => import('./features/alerts/alerts.component').then(m => m.AlertsComponent),
    canActivate: [AuthGuard]
  },
  {
    path: 'backtesting',
    loadComponent: () => import('./features/backtesting/backtesting.component').then(m => m.BacktestingComponent),
    canActivate: [AuthGuard]
  },
  {
    path: 'position-sizing',
    redirectTo: '/trade-plan',
    pathMatch: 'full'
  },
  {
    path: 'trade-plan',
    loadComponent: () => import('./features/trade-plan/trade-plan.component').then(m => m.TradePlanComponent),
    canActivate: [AuthGuard]
  },
  {
    path: 'company-dossier',
    loadComponent: () => import('./features/company-dossier/company-dossier-list.component').then(m => m.CompanyDossierListComponent),
    canActivate: [AuthGuard]
  },
  {
    path: 'company-dossier/:symbol',
    loadComponent: () => import('./features/company-dossier/company-dossier-detail.component').then(m => m.CompanyDossierDetailComponent),
    canActivate: [AuthGuard]
  },
  {
    path: 'campaign-analytics',
    loadComponent: () => import('./features/campaign-analytics/campaign-analytics.component').then(m => m.CampaignAnalyticsComponent),
    canActivate: [AuthGuard]
  },
  {
    path: 'pending-reviews',
    loadComponent: () => import('./features/pending-reviews/pending-reviews.component').then(m => m.PendingReviewsComponent),
    canActivate: [AuthGuard]
  },
  {
    path: 'positions',
    loadComponent: () => import('./features/positions/positions.component').then(m => m.PositionsComponent),
    canActivate: [AuthGuard]
  },
  {
    path: 'risk-dashboard',
    loadComponent: () => import('./features/risk-dashboard/risk-dashboard.component').then(m => m.RiskDashboardComponent),
    canActivate: [AuthGuard]
  },
  {
    path: 'monthly-review',
    redirectTo: '/analytics?tab=monthly',
    pathMatch: 'full'
  },
  {
    path: 'trade-wizard',
    loadComponent: () => import('./features/trade-wizard/trade-wizard.component').then(m => m.TradeWizardComponent),
    canActivate: [AuthGuard]
  },
  {
    path: 'trade-replay/:id',
    loadComponent: () => import('./features/trade-replay/trade-replay.component').then(m => m.TradeReplayComponent),
    canActivate: [AuthGuard]
  },
  {
    path: 'investment-tree',
    loadComponent: () => import('./features/investment-tree/investment-tree.component').then(m => m.InvestmentTreeComponent),
    canActivate: [AuthGuard]
  },
  {
    path: 'daily-routine',
    loadComponent: () => import('./features/daily-routine/daily-routine.component').then(m => m.DailyRoutineComponent),
    canActivate: [AuthGuard]
  },
  {
    path: 'watchlist',
    loadComponent: () => import('./features/watchlist/watchlist.component').then(m => m.WatchlistComponent),
    canActivate: [AuthGuard]
  },
  {
    path: 'symbol-timeline/:symbol',
    loadComponent: () => import('./features/symbol-timeline/symbol-timeline.component').then(m => m.SymbolTimelineComponent),
    canActivate: [AuthGuard]
  },
  {
    path: 'symbol-timeline',
    loadComponent: () => import('./features/symbol-timeline/symbol-timeline.component').then(m => m.SymbolTimelineComponent),
    canActivate: [AuthGuard]
  },
  {
    path: 'ai-settings',
    loadComponent: () => import('./features/ai-settings/ai-settings.component').then(m => m.AiSettingsComponent),
    canActivate: [AuthGuard]
  },
  {
    path: 'api-keys',
    loadComponent: () => import('./features/api-keys/api-keys.component').then(m => m.ApiKeysComponent),
    canActivate: [AuthGuard]
  },
  {
    path: 'personal-finance',
    loadComponent: () => import('./features/personal-finance/personal-finance.component').then(m => m.PersonalFinanceComponent),
    canActivate: [AuthGuard]
  },
  {
    path: 'admin',
    loadComponent: () => import('./features/admin/admin-layout.component').then(m => m.AdminLayoutComponent),
    canActivate: [AdminGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'users/overview' },
      { path: 'users', pathMatch: 'full', redirectTo: 'users/overview' },
      {
        path: 'users/overview',
        loadComponent: () => import('./features/admin/users-overview.component').then(m => m.UsersOverviewComponent)
      },
      {
        path: 'users/search',
        loadComponent: () => import('./features/admin/admin-users.component').then(m => m.AdminUsersComponent)
      },
    ]
  },
  {
    path: 'help',
    loadComponent: () => import('./features/help/help.component').then(m => m.HelpComponent)
  },
  {
    path: 'help/lessons/:lessonId',
    loadComponent: () => import('./features/help/lesson-player.component').then(m => m.LessonPlayerComponent)
  },
  {
    path: 'changelog',
    loadComponent: () => import('./features/changelog/changelog.component').then(m => m.ChangelogComponent),
    canActivate: [AdminGuard]
  },
  {
    path: '**',
    loadComponent: () => import('./shared/components/not-found/not-found.component').then(m => m.NotFoundComponent)
  }
];