import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter, Routes } from '@angular/router';
import { PORTFOLIOS_ROUTES } from './portfolios.routes';

@Component({ standalone: true, template: '' })
class Dummy {}

describe('portfolios.routes: trang Phân tích đã gộp vào trang chi tiết', () => {
  it('/portfolios/abc/analytics chuyển sang /portfolios/abc (dấu trang cũ không hỏng)', async () => {
    const children: Routes = PORTFOLIOS_ROUTES.map(r => (r.loadComponent ? { ...r, loadComponent: undefined, component: Dummy } : r));
    TestBed.configureTestingModule({ providers: [provideRouter([{ path: 'portfolios', children }])] });
    const router = TestBed.inject(Router);

    await router.navigateByUrl('/portfolios/abc/analytics');

    expect(router.url).toBe('/portfolios/abc');
  });

  it('không còn route tải component phân tích riêng', () => {
    const r = PORTFOLIOS_ROUTES.find(x => x.path === ':id/analytics')!;

    expect(r.redirectTo).toBe(':id');
    expect(r.loadComponent).toBeUndefined();
  });
});
