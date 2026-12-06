import { ComponentFixture, TestBed } from '@angular/core/testing';
import { RouterTestingModule } from '@angular/router/testing';
import { of } from 'rxjs';
import { PortfolioRiskSummary, RiskService } from '../../../core/services/risk.service';
import { PortfolioService, TradeResponseItem } from '../../../core/services/portfolio.service';
import { NotificationService } from '../../../core/services/notification.service';
import { RiskSltpPanelComponent } from './risk-sltp-panel.component';

describe('RiskSltpPanelComponent: chọn lệnh mua thay vì gõ Trade ID', () => {
  let fixture: ComponentFixture<RiskSltpPanelComponent>;
  let riskSpy: jasmine.SpyObj<RiskService>;
  let portfolioSpy: jasmine.SpyObj<PortfolioService>;
  const trade = (id: string, symbol: string, over: Partial<TradeResponseItem> = {}): TradeResponseItem => ({
    id, portfolioId: 'p1', symbol, tradeType: 'BUY', quantity: 100, price: 12000, fee: 0, tax: 0, tradeDate: '2026-11-05T00:00:00Z', totalValue: 1200000, ...over
  } as TradeResponseItem);
  const summary = { positions: [{ symbol: 'HHV', quantity: 400 }, { symbol: 'FPT', quantity: 0 }] } as unknown as PortfolioRiskSummary;
  const el = () => fixture.nativeElement as HTMLElement;
  const q = (id: string) => el().querySelector(`[data-testid="${id}"]`) as HTMLElement | null;

  beforeEach(() => {
    riskSpy = jasmine.createSpyObj('RiskService', ['setStopLossTarget']);
    riskSpy.setStopLossTarget.and.returnValue(of({ id: 'sl1' }));
    portfolioSpy = jasmine.createSpyObj('PortfolioService', ['getTrades']);
    portfolioSpy.getTrades.and.returnValue(of({
      items: [trade('t1', 'HHV'), trade('t2', 'FPT'), trade('t3', 'HHV', { tradeType: 'SELL' })], totalCount: 3, page: 1, pageSize: 200, totalPages: 1
    }));
    TestBed.configureTestingModule({
      imports: [RiskSltpPanelComponent, RouterTestingModule],
      providers: [
        { provide: RiskService, useValue: riskSpy },
        { provide: PortfolioService, useValue: portfolioSpy },
        { provide: NotificationService, useValue: jasmine.createSpyObj('NotificationService', ['success', 'error']) }
      ]
    });
    fixture = TestBed.createComponent(RiskSltpPanelComponent);
    fixture.componentRef.setInput('portfolioId', 'p1');
    fixture.componentRef.setInput('riskSummary', summary);
    fixture.componentRef.setInput('slTargets', { items: [] });
    fixture.detectChanges();
  });

  const openForm = () => {
    ((el().querySelector('button') as HTMLElement)).click();
    fixture.detectChanges();
  };

  it('mở form thì chỉ tải lệnh MUA, danh sách chỉ gồm lệnh mua của mã còn nắm giữ (HHV), không có FPT đã đóng hay lệnh bán', () => {
    openForm();

    expect(portfolioSpy.getTrades).toHaveBeenCalledOnceWith('p1', { tradeType: 'BUY', pageSize: 200 });
    const options = Array.from(el().querySelectorAll('[data-testid="sltp-trade-picker"] option')).map(o => o.textContent!.trim());
    expect(options.length).toBe(2);
    expect(options[1]).toContain('HHV');
    expect(options[1]).toContain('05/11/2026');
    expect(options.join(' ')).not.toContain('FPT');
  });

  it('không còn ô gõ tay Trade ID', () => {
    openForm();

    expect(el().textContent).not.toContain('Trade ID');
  });

  it('chọn lệnh thì điền TradeId, mã và giá vào từ lệnh đó; lưu gửi đúng ba giá trị cùng SL/TP', () => {
    openForm();
    fixture.componentInstance.pickTrade('t1');
    fixture.componentInstance.newSl.stopLossPrice = 10000;
    fixture.componentInstance.newSl.targetPrice = 15000;
    fixture.detectChanges();

    expect(q('sltp-entry')!.textContent).toContain('HHV');
    fixture.componentInstance.saveStopLoss();

    expect(riskSpy.setStopLossTarget).toHaveBeenCalledOnceWith(jasmine.objectContaining({
      tradeId: 't1', portfolioId: 'p1', symbol: 'HHV', entryPrice: 12000, stopLossPrice: 10000, targetPrice: 15000
    }));
  });

  it('chưa chọn lệnh thì nút Lưu bị khóa và không gửi', () => {
    openForm();

    const save = Array.from(el().querySelectorAll('button')).find(b => b.textContent!.trim() === 'Lưu') as HTMLButtonElement;
    expect(save.disabled).toBeTrue();
    fixture.componentInstance.saveStopLoss();
    expect(riskSpy.setStopLossTarget).not.toHaveBeenCalled();
  });

  it('không có lệnh mua nào của vị thế đang giữ thì báo rõ thay vì để danh sách trống lặng lẽ', () => {
    portfolioSpy.getTrades.and.returnValue(of({ items: [trade('t2', 'FPT')], totalCount: 1, page: 1, pageSize: 200, totalPages: 1 }));
    openForm();

    expect(q('sltp-no-trades')).not.toBeNull();
  });

  it('lưu xong thì đóng form và phát changed', () => {
    let n = 0;
    fixture.componentInstance.changed.subscribe(() => n++);
    openForm();
    fixture.componentInstance.pickTrade('t1');

    fixture.componentInstance.saveStopLoss();

    expect(n).toBe(1);
    expect(fixture.componentInstance.showSlForm).toBeFalse();
    expect(fixture.componentInstance.newSl.tradeId).toBe('');
  });
});
