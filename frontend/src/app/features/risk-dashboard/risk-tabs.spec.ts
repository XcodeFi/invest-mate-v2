import { parseRiskTab, RISK_TABS } from './risk-tabs';

describe('risk-tabs', () => {
  it('có đúng bốn tab theo thứ tự Tổng quan, Vị thế & SL/TP, Danh mục, Hồ sơ & mô phỏng', () => {
    expect(RISK_TABS.map(t => t.key)).toEqual(['overview', 'positions', 'portfolio', 'profile']);
    expect(RISK_TABS.map(t => t.label)).toEqual(['Tổng quan', 'Vị thế & SL/TP', 'Danh mục', 'Hồ sơ & mô phỏng']);
  });

  it('?tab= hợp lệ thì giữ, thiếu hoặc sai thì Tổng quan', () => {
    expect(parseRiskTab('profile')).toBe('profile');
    expect(parseRiskTab('positions')).toBe('positions');
    expect(parseRiskTab(null)).toBe('overview');
    expect(parseRiskTab(undefined)).toBe('overview');
    expect(parseRiskTab('')).toBe('overview');
    expect(parseRiskTab('drawdown')).toBe('overview');
    expect(parseRiskTab('PROFILE')).toBe('overview');
  });
});
