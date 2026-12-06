import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { PortfoliosComponent } from './portfolios.component';
import { PortfolioService, PortfolioSummary } from '../../core/services/portfolio.service';
import { NotificationService } from '../../core/services/notification.service';

describe('PortfoliosComponent: thẻ danh mục', () => {
  let fixture: ComponentFixture<PortfoliosComponent>;
  const summary: PortfolioSummary = {
    id: 'p1', name: 'Ngắn hạn', initialCapital: 10000000, netCashFlow: 0, currentCapital: 10000000, createdAt: '2026-04-26T00:00:00Z',
    tradeCount: 3, uniqueSymbols: 1, totalInvested: 5000000, totalSold: 0, pendingSettlementCash: 0, pendingSettlementArrivalDate: null
  };

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [PortfoliosComponent],
      providers: [
        provideRouter([]),
        { provide: PortfolioService, useValue: { getAll: () => of([summary]) } },
        { provide: NotificationService, useValue: { error: () => {}, success: () => {} } }
      ]
    });
    fixture = TestBed.createComponent(PortfoliosComponent);
    fixture.detectChanges();
  });

  const buttons = () => Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('button')).map(b => b.textContent!.trim());

  it('nút phân tích cũ đổi thành "Chi tiết", vẫn còn "Xem giao dịch", không còn nhãn "Phân tích"', () => {
    expect(buttons()).toContain('Chi tiết');
    expect(buttons()).toContain('Xem giao dịch');
    expect(buttons()).not.toContain('Phân tích');
  });

  it('nút "Chi tiết" dẫn tới /portfolios/:id', () => {
    const router = TestBed.inject(Router);
    const nav = spyOn(router, 'navigateByUrl').and.resolveTo(true);
    const btn = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('button')).find(b => b.textContent!.trim() === 'Chi tiết') as HTMLElement;

    btn.click();

    expect(nav).toHaveBeenCalledTimes(1);
    expect(router.serializeUrl(nav.calls.mostRecent().args[0] as any)).toBe('/portfolios/p1');
  });
});
