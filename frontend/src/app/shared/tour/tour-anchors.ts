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
  }
} as const;
