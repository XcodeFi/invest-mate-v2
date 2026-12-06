import { Component, EventEmitter, Input, Output } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { PortfolioDetailComponent } from './portfolio-detail.component';
import { PortfolioDetail, PortfolioService } from '../../../core/services/portfolio.service';
import { PnlService, PortfolioPnL, PositionPnL } from '../../../core/services/pnl.service';
import { NotificationService } from '../../../core/services/notification.service';
import { AiChatPanelComponent } from '../../../shared/components/ai-chat-panel/ai-chat-panel.component';

@Component({ selector: 'app-ai-chat-panel', standalone: true, template: '' })
class AiChatPanelStub {
  @Input() isOpen = false;
  @Output() isOpenChange = new EventEmitter<boolean>();
  @Input() title = '';
  @Input() useCase = '';
  @Input() contextData: unknown;
}

const pos = (symbol: string, marketValue: number, over: Partial<PositionPnL> = {}): PositionPnL => ({
  symbol, quantity: 100, averageCost: 10000, currentPrice: 11000, marketValue, totalCost: 1000000,
  unrealizedPnL: 100000, unrealizedPnLPercent: 10, realizedPnL: 50000, totalPnL: 150000, totalPnLPercent: 15, ...over
});

const pnlOf = (positions: PositionPnL[], over: Partial<PortfolioPnL> = {}): PortfolioPnL => ({
  portfolioId: 'p1', portfolioName: 'Ngắn hạn', initialCapital: 10000000, netCashFlow: 0, currentCapital: 10000000,
  totalInvested: 2000000, totalMarketValue: positions.reduce((s, p) => s + p.marketValue, 0),
  totalRealizedPnL: 70000, totalUnrealizedPnL: 130000, totalPnL: 200000, totalPnLPercent: 10, positions, ...over
});

describe('PortfolioDetailComponent: số liệu của trang Phân tích đã gộp vào đây', () => {
  let fixture: ComponentFixture<PortfolioDetailComponent>;
  const portfolio: PortfolioDetail = {
    id: 'p1', name: 'Ngắn hạn', initialCapital: 10000000, netCashFlow: 0, currentCapital: 10000000, createdAt: '2026-04-26T00:00:00Z', trades: []
  };

  const render = (pnl: PortfolioPnL, detail: PortfolioDetail = portfolio) => {
    TestBed.configureTestingModule({
      imports: [PortfolioDetailComponent],
      providers: [
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: { get: () => 'p1' } } } },
        { provide: PortfolioService, useValue: { getById: () => of(detail), delete: () => of(void 0) } },
        { provide: PnlService, useValue: { getPortfolioPnL: () => of(pnl) } },
        { provide: NotificationService, useValue: { error: () => {}, success: () => {} } }
      ]
    });
    TestBed.overrideComponent(PortfolioDetailComponent, { remove: { imports: [AiChatPanelComponent] }, add: { imports: [AiChatPanelStub] } });
    fixture = TestBed.createComponent(PortfolioDetailComponent);
    fixture.detectChanges();
  };
  const el = () => fixture.nativeElement as HTMLElement;
  const q = (id: string) => el().querySelector(`[data-testid="${id}"]`) as HTMLElement | null;
  const text = (id: string) => q(id)?.textContent?.replace(/\s+/g, ' ').trim();

  it('thẻ giá vốn vị thế đang giữ lấy từ pnl.totalInvested, nhãn không trùng "Tổng đầu tư" của danh sách danh mục', () => {
    render(pnlOf([pos('FPT', 1100000)]));

    expect(text('card-cost-basis')).toContain('Giá vốn vị thế đang giữ');
    expect(text('card-cost-basis')).toContain('2.000.000');
    expect(el().textContent).not.toContain('Tổng đầu tư');
  });

  it('thẻ tổng lãi/lỗ và % tổng lãi/lỗ lấy từ pnl', () => {
    render(pnlOf([pos('FPT', 1100000)]));

    expect(text('card-total-pnl')).toContain('200.000');
    expect(text('card-total-pnl-percent')).toContain('10.00%');
  });

  it('lỗ thì tô đỏ, lãi thì tô xanh ở thẻ tổng lãi/lỗ', () => {
    render(pnlOf([pos('FPT', 1100000)], { totalPnL: -5000, totalPnLPercent: -0.5 }));

    expect(q('card-total-pnl')!.querySelector('.text-red-600')).not.toBeNull();
    expect(text('card-total-pnl-percent')).toContain('-0.50%');
  });

  it('phân bổ theo cổ phiếu: % = giá trị thị trường / tổng, hai chữ số thập phân, kèm giá trị', () => {
    render(pnlOf([pos('FPT', 3000000), pos('HAH', 1000000)]));

    const rows = Array.from(el().querySelectorAll('[data-testid="allocation-row"]')) as HTMLElement[];
    expect(rows.length).toBe(2);
    expect(rows[0].textContent).toContain('FPT');
    expect(rows[0].textContent).toContain('75.00%');
    expect(rows[0].textContent).toContain('3.000.000');
    expect(rows[1].textContent).toContain('25.00%');
  });

  it('phân bổ: tổng giá trị thị trường bằng 0 thì hiện 0.00%, không NaN', () => {
    render(pnlOf([pos('FPT', 0)], { totalMarketValue: 0 }));

    const row = el().querySelector('[data-testid="allocation-row"]') as HTMLElement;
    expect(row.textContent).toContain('0.00%');
    expect(row.textContent).not.toContain('NaN');
  });

  it('phân bổ chỉ liệt kê vị thế đang nắm (số lượng > 0); vị thế đã đóng không hiện 0.00% nhưng vẫn nằm trong bảng vị thế', () => {
    render(pnlOf([pos('FPT', 0, { quantity: 0, realizedPnL: -677575 }), pos('HAH', 3000000), pos('HHV', 1000000)]));

    const rows = Array.from(el().querySelectorAll('[data-testid="allocation-row"]')) as HTMLElement[];
    expect(rows.map(r => r.textContent!.includes('FPT'))).toEqual([false, false]);
    expect(rows[0].textContent).toContain('75.00%');
    const tableSymbols = Array.from(el().querySelectorAll('table tbody tr td:first-child')).map(c => c.textContent!.replace('Đã đóng', '').trim());
    expect(tableSymbols).toContain('FPT');
  });

  it('chỉ còn vị thế đã đóng thì không có khối phân bổ', () => {
    render(pnlOf([pos('FPT', 0, { quantity: 0 })], { totalMarketValue: 0 }));

    expect(q('allocation')).toBeNull();
  });

  it('không có vị thế thì không có khối phân bổ', () => {
    render(pnlOf([]));

    expect(q('allocation')).toBeNull();
  });

  it('bảng vị thế (md+) có thêm cột Tổng chi phí và Lãi đã thực hiện với đúng giá trị từng mã', () => {
    render(pnlOf([pos('FPT', 1100000, { totalCost: 1234000, realizedPnL: 56000 })]));

    const heads = Array.from(el().querySelectorAll('table thead th')).map(h => h.textContent!.trim());
    expect(heads).toContain('Tổng chi phí');
    expect(heads).toContain('Lãi đã thực hiện');
    const cells = Array.from(el().querySelectorAll('table tbody tr:first-child td')).map(c => c.textContent!.replace(/\s+/g, ' ').trim());
    expect(cells.some(c => c.includes('1.234.000'))).toBeTrue();
    expect(cells.some(c => c.includes('56.000'))).toBeTrue();
  });

  it('thẻ vị thế trên điện thoại có thêm ô Tổng chi phí và Lãi đã thực hiện', () => {
    render(pnlOf([pos('FPT', 1100000, { totalCost: 1234000, realizedPnL: 56000 })]));

    const card = (el().querySelector('[data-testid="position-card"]') as HTMLElement).textContent!.replace(/\s+/g, ' ');
    expect(card).toMatch(/Tổng chi phí:\s*1\.234\.000/);
    expect(card).toMatch(/Lãi đã thực hiện:\s*56\.000/);
  });

  it('mã trong khối phân bổ bấm được sang dòng thời gian, hàng không có click riêng', () => {
    render(pnlOf([pos('FPT', 1100000)]));

    const row = el().querySelector('[data-testid="allocation-row"]') as HTMLElement;
    expect(row.querySelector('[role="link"]')).not.toBeNull();
    expect(row.getAttribute('(click)')).toBeNull();
  });

  describe('nhãn bảng vị thế (PR-D)', () => {
    it('cột tổng lãi/lỗ có nhãn "Tổng lãi/lỗ" (không phải "Lãi/Lỗ" lửng lơ cạnh cột "Lãi đã thực hiện")', () => {
      render(pnlOf([pos('FPT', 1100000)]));
      const heads = Array.from(el().querySelectorAll('table thead th')).map(h => h.textContent!.trim());
      expect(heads).toContain('Tổng lãi/lỗ');
      expect(heads).not.toContain('Lãi/Lỗ');
      expect((el().querySelector('[data-testid="position-card"]') as HTMLElement).textContent).toContain('Tổng lãi/lỗ:');
    });

    it('tiêu đề không nói "đang nắm giữ" khi bảng có cả vị thế đã đóng; hàng đã đóng có nhãn "Đã đóng", hàng đang giữ thì không', () => {
      render(pnlOf([pos('FPT', 0, { quantity: 0 }), pos('HAH', 3000000)]));
      expect(q('positions-title')?.textContent?.trim()).toBe('Vị thế');
      const rows = Array.from(el().querySelectorAll('table tbody tr')) as HTMLElement[];
      expect(rows[0].querySelector('[data-testid="closed-badge"]')?.textContent?.trim()).toBe('Đã đóng');
      expect(rows[1].querySelector('[data-testid="closed-badge"]')).toBeNull();
      const cards = Array.from(el().querySelectorAll('[data-testid="position-card"]')) as HTMLElement[];
      expect(cards[0].querySelector('[data-testid="closed-badge"]')).not.toBeNull();
      expect(cards[1].querySelector('[data-testid="closed-badge"]')).toBeNull();
    });

    it('thẻ điện thoại có dấu cách thật giữa nhãn và giá trị ("Số lượng: 100", không dính "Số lượng:100")', () => {
      render(pnlOf([pos('FPT', 1100000, { quantity: 100 })]));
      const card = (el().querySelector('[data-testid="position-card"]') as HTMLElement).textContent!;
      expect(card).toContain('Số lượng: 100');
      expect(card).toContain('Giá TB: ');
      expect(card).not.toMatch(/:\S/);   // sau dấu hai chấm luôn có khoảng trắng
    });

    it('thẻ giao dịch gần đây cũng có dấu cách thật sau dấu hai chấm (Số lượng/Giá/Ngày)', () => {
      const trade = { id: 't1', symbol: 'FPT', tradeType: 'BUY', quantity: 100, price: 11000, fee: 0, tax: 0, tradeDate: '2026-12-01T00:00:00Z' };
      render(pnlOf([pos('FPT', 1100000)]), { ...portfolio, trades: [trade] });
      const card = (el().querySelector('[data-testid="trade-card"]') as HTMLElement).textContent!;
      expect(card).toContain('Số lượng: 100');
      expect(card).toContain('Giá: ');
      expect(card).toContain('Ngày: ');
      expect(card).not.toMatch(/:\S/);
    });
  });
});
