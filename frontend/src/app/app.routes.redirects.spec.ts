import { routes } from './app.routes';

describe('app.routes: các địa chỉ cũ chỉ còn chuyển hướng (dấu trang cũ không hỏng)', () => {
  const find = (path: string) => routes.find(r => r.path === path);

  it('/advanced-analytics chuyển sang /analytics, không còn tải component', () => {
    const r = find('advanced-analytics')!;

    expect(r.redirectTo).toBe('/analytics');
    expect(r.pathMatch).toBe('full');
    expect(r.loadComponent).toBeUndefined();
  });

  it('/monthly-review chuyển sang tab Theo tháng của Phân tích, không còn tải component', () => {
    const r = find('monthly-review')!;

    expect(r.redirectTo).toBe('/analytics?tab=monthly');
    expect(r.pathMatch).toBe('full');
    expect(r.loadComponent).toBeUndefined();
  });

  it('/position-sizing chuyển sang /trade-plan, không còn tải component', () => {
    const r = find('position-sizing')!;

    expect(r.redirectTo).toBe('/trade-plan');
    expect(r.pathMatch).toBe('full');
    expect(r.loadComponent).toBeUndefined();
  });

  it('/risk chuyển sang /risk-dashboard, không còn tải component riêng', () => {
    const r = find('risk')!;

    expect(r.redirectTo).toBe('/risk-dashboard');
    expect(r.pathMatch).toBe('full');
    expect(r.loadComponent).toBeUndefined();
  });
});
