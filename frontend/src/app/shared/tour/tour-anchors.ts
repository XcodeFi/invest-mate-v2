/**
 * Mỏ neo của tour hướng dẫn: giá trị gắn vào thuộc tính `data-tour` của phần tử trong mẫu trang
 * (`[attr.data-tour]="TOUR_ANCHORS.tradePlan.savedPlans"`). Không dùng class CSS hay id làm mỏ neo, vì đổi kiểu dáng
 * không được làm gãy tour. `tour-config.spec.ts` kiểm mọi mỏ neo của mỗi tour đều được gắn trong mã nguồn trang của nó.
 */
export const TOUR_ANCHORS = {
  tradePlan: {
    savedPlans: 'trade-plan-saved-plans',
    setup: 'trade-plan-setup',
    exitStrategy: 'trade-plan-exit-strategy',
    discipline: 'trade-plan-discipline',
    sizing: 'trade-plan-sizing',
    metrics: 'trade-plan-metrics',
    checklist: 'trade-plan-checklist'
  },
  riskDashboard: {
    portfolioSelect: 'risk-dashboard-portfolio-select',
    health: 'risk-dashboard-health',
    stopLoss: 'risk-dashboard-stop-loss',
    budget: 'risk-dashboard-budget',
    stress: 'risk-dashboard-stress',
    profileSetup: 'risk-dashboard-profile-setup'
  },
  screener: {
    criteria: 'screener-criteria',
    preset: 'screener-preset',
    market: 'screener-market',
    results: 'screener-results',
    excluded: 'screener-excluded',
    lookup: 'screener-lookup'
  },
  investmentTree: {
    scene: 'investment-tree-scene',
    panels: 'investment-tree-panels',
    fruit: 'investment-tree-fruit',
    suggestion: 'investment-tree-suggestion'
  },
  dailyRoutine: {
    templates: 'daily-routine-templates',
    streak: 'daily-routine-streak',
    checklist: 'daily-routine-checklist',
    progress: 'daily-routine-progress',
    history: 'daily-routine-history'
  },
  symbolTimeline: {
    range: 'symbol-timeline-range',
    groupBar: 'symbol-timeline-group-bar',
    chart: 'symbol-timeline-chart',
    fullscreen: 'symbol-timeline-fullscreen',
    compareToggle: 'symbol-timeline-compare-toggle',
    compareCard: 'symbol-timeline-compare-card'
  }
} as const;
