/** Các phần của trang Quản lý rủi ro. Khoá nằm trên URL (?tab=); nhãn ngắn để vừa thanh tab ở 400px. */
export const RISK_TABS = [
  { key: 'overview', label: 'Tổng quan' },
  { key: 'positions', label: 'Vị thế & SL/TP' },
  { key: 'portfolio', label: 'Danh mục' },
  { key: 'profile', label: 'Hồ sơ & mô phỏng' }
] as const;

export type RiskTab = typeof RISK_TABS[number]['key'];

/** Giá trị ?tab= hợp lệ thì giữ, thiếu hoặc sai thì Tổng quan. */
export function parseRiskTab(value: string | null | undefined): RiskTab {
  return RISK_TABS.some(t => t.key === value) ? (value as RiskTab) : 'overview';
}
