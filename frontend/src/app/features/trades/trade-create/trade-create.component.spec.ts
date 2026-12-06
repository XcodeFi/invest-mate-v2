import { ComponentFixture, TestBed, fakeAsync, tick } from '@angular/core/testing';
import { TradeCreateComponent } from './trade-create.component';
import { TradeService } from '../../../core/services/trade.service';
import { PortfolioService } from '../../../core/services/portfolio.service';
import { FeeService } from '../../../core/services/fee.service';
import { TradePlanService } from '../../../core/services/trade-plan.service';
import { PnlService, PositionPnL, OverallPnLSummary, PortfolioPnL } from '../../../core/services/pnl.service';
import { NotificationService } from '../../../core/services/notification.service';
import { MarketDataService } from '../../../core/services/market-data.service';
import { RouterTestingModule } from '@angular/router/testing';
import { of, EMPTY, throwError, Subject } from 'rxjs';
import { ActivatedRoute } from '@angular/router';
import { TradeType } from '../../../shared/constants/trade-types';

describe('TradeCreateComponent — Bidirectional Auto-suggest', () => {
  let component: TradeCreateComponent;
  let fixture: ComponentFixture<TradeCreateComponent>;
  let pnlService: jasmine.SpyObj<PnlService>;
  let portfolioService: jasmine.SpyObj<PortfolioService>;
  let notificationService: jasmine.SpyObj<NotificationService>;

  const mockPositionVNM: PositionPnL = {
    symbol: 'VNM',
    quantity: 500,
    averageCost: 75000,
    currentPrice: 80000,
    marketValue: 40000000,
    totalCost: 37500000,
    unrealizedPnL: 2500000,
    unrealizedPnLPercent: 6.67,
    realizedPnL: 0,
    totalPnL: 2500000,
    totalPnLPercent: 6.67
  };

  const mockPositionFPT: PositionPnL = {
    symbol: 'FPT',
    quantity: 200,
    averageCost: 120000,
    currentPrice: 130000,
    marketValue: 26000000,
    totalCost: 24000000,
    unrealizedPnL: 2000000,
    unrealizedPnLPercent: 8.33,
    realizedPnL: 0,
    totalPnL: 2000000,
    totalPnLPercent: 8.33
  };

  const mockPositionSold: PositionPnL = {
    symbol: 'VIC',
    quantity: 0,
    averageCost: 50000,
    currentPrice: 48000,
    marketValue: 0,
    totalCost: 0,
    unrealizedPnL: 0,
    unrealizedPnLPercent: 0,
    realizedPnL: 500000,
    totalPnL: 500000,
    totalPnLPercent: 5
  };

  const mockSummary: OverallPnLSummary = {
    totalPortfolios: 2,
    totalInitialCapital: 700000000,
    totalNetCashFlow: 0,
    totalCurrentCapital: 700000000,
    totalInvested: 100000000,
    totalMarketValue: 110000000,
    totalRealizedPnL: 500000,
    totalUnrealizedPnL: 4500000,
    totalPnL: 5000000,
    totalPnLPercent: 5,
    portfolios: [
      {
        portfolioId: 'port-1',
        portfolioName: 'Portfolio A',
        initialCapital: 500000000,
        netCashFlow: 0,
        currentCapital: 500000000,
        totalInvested: 61500000,
        totalMarketValue: 66000000,
        totalRealizedPnL: 500000,
        totalUnrealizedPnL: 4500000,
        totalPnL: 5000000,
        totalPnLPercent: 5,
        positions: [mockPositionVNM, mockPositionFPT, mockPositionSold]
      },
      {
        portfolioId: 'port-2',
        portfolioName: 'Portfolio B',
        initialCapital: 200000000,
        netCashFlow: 0,
        currentCapital: 200000000,
        totalInvested: 40000000,
        totalMarketValue: 40000000,
        totalRealizedPnL: 0,
        totalUnrealizedPnL: 0,
        totalPnL: 0,
        totalPnLPercent: 0,
        positions: [
          { ...mockPositionVNM, quantity: 300, marketValue: 24000000, totalCost: 22500000 }
        ]
      }
    ]
  };

  const mockPortfolios = [
    { id: 'port-1', name: 'Portfolio A', initialCapital: 500000000, netCashFlow: 0, currentCapital: 500000000, createdAt: '2026-01-01', tradeCount: 5, uniqueSymbols: 3, totalInvested: 61500000, totalSold: 0 },
    { id: 'port-2', name: 'Portfolio B', initialCapital: 200000000, netCashFlow: 0, currentCapital: 200000000, createdAt: '2026-02-01', tradeCount: 2, uniqueSymbols: 1, totalInvested: 40000000, totalSold: 0 }
  ];

  beforeEach(async () => {
    const tradeSpy = jasmine.createSpyObj('TradeService', ['create']);
    const portfolioSpy = jasmine.createSpyObj('PortfolioService', ['getAll']);
    const feeSpy = jasmine.createSpyObj('FeeService', ['calculateFees']);
    const planSpy = jasmine.createSpyObj('TradePlanService', ['executeLot', 'triggerExitTarget', 'updateStatus', 'getOpenForExit']);
    planSpy.getOpenForExit.and.returnValue(of([]));
    const pnlSpy = jasmine.createSpyObj('PnlService', ['getPortfolioPnL', 'getPositionPnL', 'getSummary']);
    const notifSpy = jasmine.createSpyObj('NotificationService', ['success', 'error', 'info', 'warning']);
    const marketSpy = jasmine.createSpyObj('MarketDataService', ['searchStocks']);

    portfolioSpy.getAll.and.returnValue(of(mockPortfolios));
    pnlSpy.getSummary.and.returnValue(of(mockSummary));
    pnlSpy.getPositionPnL.and.returnValue(EMPTY);
    marketSpy.searchStocks.and.returnValue(of([]));

    await TestBed.configureTestingModule({
      imports: [TradeCreateComponent, RouterTestingModule],
      providers: [
        { provide: TradeService, useValue: tradeSpy },
        { provide: PortfolioService, useValue: portfolioSpy },
        { provide: FeeService, useValue: feeSpy },
        { provide: TradePlanService, useValue: planSpy },
        { provide: PnlService, useValue: pnlSpy },
        { provide: NotificationService, useValue: notifSpy },
        { provide: MarketDataService, useValue: marketSpy }
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(TradeCreateComponent);
    component = fixture.componentInstance;
    pnlService = TestBed.inject(PnlService) as jasmine.SpyObj<PnlService>;
    portfolioService = TestBed.inject(PortfolioService) as jasmine.SpyObj<PortfolioService>;
    notificationService = TestBed.inject(NotificationService) as jasmine.SpyObj<NotificationService>;
  });

  // --- buildPortfolioSymbolMaps ---

  describe('buildPortfolioSymbolMaps', () => {
    it('should build portfolioSymbolsMap from summary data', () => {
      fixture.detectChanges(); // triggers ngOnInit

      expect(component.portfolioSymbolsMap.size).toBe(2);
      expect(component.portfolioSymbolsMap.get('port-1')!.length).toBe(3);
      expect(component.portfolioSymbolsMap.get('port-2')!.length).toBe(1);
    });

    it('should build symbolPortfoliosMap (reverse lookup)', () => {
      fixture.detectChanges();

      expect(component.symbolPortfoliosMap.get('VNM')).toEqual(['port-1', 'port-2']);
      expect(component.symbolPortfoliosMap.get('FPT')).toEqual(['port-1']);
      expect(component.symbolPortfoliosMap.get('VIC')).toEqual(['port-1']);
    });

    it('should handle empty summary gracefully', () => {
      const emptySummary: OverallPnLSummary = {
        ...mockSummary,
        portfolios: []
      };
      pnlService.getSummary.and.returnValue(of(emptySummary));
      fixture.detectChanges();

      expect(component.portfolioSymbolsMap.size).toBe(0);
      expect(component.symbolPortfoliosMap.size).toBe(0);
    });
  });

  // --- Direction 1: Portfolio → Symbol chips ---

  describe('Portfolio → Symbol suggestions', () => {
    beforeEach(() => {
      fixture.detectChanges(); // load summary
    });

    it('should show all positions as chips when BUY and portfolio selected', () => {
      component.form.tradeType = TradeType.BUY;
      component.form.portfolioId = 'port-1';
      component.updatePortfolioPositions();

      expect(component.currentPortfolioPositions.length).toBe(3);
      expect(component.currentPortfolioPositions.map(p => p.symbol)).toEqual(['VNM', 'FPT', 'VIC']);
    });

    it('should show only positions with quantity > 0 when SELL', () => {
      component.form.tradeType = TradeType.SELL;
      component.form.portfolioId = 'port-1';
      component.updatePortfolioPositions();

      expect(component.currentPortfolioPositions.length).toBe(2);
      expect(component.currentPortfolioPositions.map(p => p.symbol)).toEqual(['VNM', 'FPT']);
    });

    it('should return empty when portfolio has no positions', () => {
      component.form.portfolioId = 'nonexistent';
      component.updatePortfolioPositions();

      expect(component.currentPortfolioPositions.length).toBe(0);
    });

    it('should clear positions when no portfolio selected', () => {
      component.form.portfolioId = '';
      component.updatePortfolioPositions();

      expect(component.currentPortfolioPositions.length).toBe(0);
    });
  });

  // --- Direction 2: Symbol → Portfolio auto-suggest ---

  describe('Symbol → Portfolio suggestions', () => {
    beforeEach(() => {
      fixture.detectChanges();
    });

    it('should auto-select portfolio when symbol exists in exactly one portfolio', () => {
      component.form.portfolioId = '';
      component.form.symbol = 'FPT';
      component.autoSuggestPortfolio();

      expect(component.form.portfolioId).toBe('port-1');
    });

    it('should NOT auto-select when symbol exists in multiple portfolios', () => {
      component.form.portfolioId = '';
      component.form.symbol = 'VNM';
      component.autoSuggestPortfolio();

      expect(component.form.portfolioId).toBe('');
    });

    it('should NOT auto-select for BUY with new symbol (not in any portfolio)', () => {
      component.form.tradeType = TradeType.BUY;
      component.form.portfolioId = '';
      component.form.symbol = 'HPG';
      component.autoSuggestPortfolio();

      expect(component.form.portfolioId).toBe('');
    });

    it('should NOT override already-selected portfolio', () => {
      component.form.portfolioId = 'port-2';
      component.form.symbol = 'FPT';
      component.autoSuggestPortfolio();

      expect(component.form.portfolioId).toBe('port-2');
    });

    it('should return matching portfolio IDs for highlighting', () => {
      component.form.symbol = 'VNM';
      const matching = component.getMatchingPortfolioIds();

      expect(matching).toEqual(['port-1', 'port-2']);
    });

    it('should return empty matching for unknown symbol', () => {
      component.form.symbol = 'HPG';
      const matching = component.getMatchingPortfolioIds();

      expect(matching).toEqual([]);
    });
  });

  // --- SELL mismatch detection ---

  describe('SELL mismatch alert', () => {
    beforeEach(() => {
      fixture.detectChanges();
    });

    it('should set alert when SELL symbol has no position in selected portfolio', () => {
      component.form.tradeType = TradeType.SELL;
      component.form.portfolioId = 'port-2';
      component.form.symbol = 'FPT'; // FPT only in port-1
      component.checkSellMismatch();

      expect(component.sellMismatchAlert).toContain('FPT');
      expect(component.sellMismatchAlert).toContain('Portfolio B');
    });

    it('should set alert when SELL symbol has zero quantity in portfolio', () => {
      component.form.tradeType = TradeType.SELL;
      component.form.portfolioId = 'port-1';
      component.form.symbol = 'VIC'; // VIC has quantity 0 in port-1
      component.checkSellMismatch();

      expect(component.sellMismatchAlert).toContain('VIC');
    });

    it('should clear alert when SELL symbol matches portfolio with quantity > 0', () => {
      component.form.tradeType = TradeType.SELL;
      component.form.portfolioId = 'port-1';
      component.form.symbol = 'VNM';
      component.checkSellMismatch();

      expect(component.sellMismatchAlert).toBe('');
    });

    it('should clear alert for BUY trades (no mismatch concept)', () => {
      component.form.tradeType = TradeType.BUY;
      component.form.portfolioId = 'port-2';
      component.form.symbol = 'FPT';
      component.checkSellMismatch();

      expect(component.sellMismatchAlert).toBe('');
    });

    it('should clear alert when portfolio or symbol is empty', () => {
      component.form.tradeType = TradeType.SELL;
      component.form.portfolioId = '';
      component.form.symbol = 'VNM';
      component.checkSellMismatch();

      expect(component.sellMismatchAlert).toBe('');
    });

    it('should disable submit button on sell mismatch', () => {
      component.form.tradeType = TradeType.SELL;
      component.form.portfolioId = 'port-2';
      component.form.symbol = 'FPT';
      component.checkSellMismatch();

      expect(component.isSellMismatch).toBeTrue();
    });

    it('should not disable submit on valid sell', () => {
      component.form.tradeType = TradeType.SELL;
      component.form.portfolioId = 'port-1';
      component.form.symbol = 'VNM';
      component.checkSellMismatch();

      expect(component.isSellMismatch).toBeFalse();
    });
  });

  // --- onSubmit fee/tax mapping (double-count regression) ---

  describe('onSubmit fee/tax payload', () => {
    beforeEach(() => {
      fixture.detectChanges();
    });

    it('should store fee = transactionFee + VAT (EXCLUDING tax) so consumers do not double-count TNCN', () => {
      const tradeService = TestBed.inject(TradeService) as jasmine.SpyObj<TradeService>;
      tradeService.create.and.returnValue(of({ id: 't1' } as any));

      component.form.portfolioId = 'port-1';
      component.form.symbol = 'HHV';
      component.form.tradeType = TradeType.SELL;
      component.form.quantity = 100;
      component.form.price = 1000000;
      // 150,000 broker + 15,000 VAT + 100,000 TNCN = 265,000 all-in
      component.feeCalculation = {
        transactionFee: 150000,
        tax: 100000,
        vat: 15000,
        totalFees: 265000,
        breakdown: { transactionFee: 150000, tax: 100000, vat: 15000 }
      };

      component.onSubmit();

      const payload = tradeService.create.calls.mostRecent().args[0];
      expect(payload.fee).toBe(165000);   // broker + VAT, NOT totalFees (265,000)
      expect(payload.tax).toBe(100000);   // TNCN stored separately
    });
  });

  // --- Chip selection ---

  describe('selectPositionChip', () => {
    beforeEach(() => {
      fixture.detectChanges();
    });

    it('should fill symbol and trigger position info load', () => {
      component.form.portfolioId = 'port-1';
      pnlService.getPositionPnL.and.returnValue(of(mockPositionVNM));

      component.selectPositionChip('VNM');

      expect(component.form.symbol).toBe('VNM');
      expect(component.showSymbolDropdown).toBeFalse();
      expect(pnlService.getPositionPnL).toHaveBeenCalledWith('port-1', 'VNM');
    });

    it('should update sell mismatch check after chip selection', () => {
      component.form.tradeType = TradeType.SELL;
      component.form.portfolioId = 'port-1';
      pnlService.getPositionPnL.and.returnValue(of(mockPositionVNM));

      component.selectPositionChip('VNM');

      expect(component.isSellMismatch).toBeFalse();
    });
  });

  describe('cảnh báo tiền bán chưa về (T+2)', () => {
    // Tổng tiền 100tr, trong đó 40tr chờ về → đã về 60tr.
    const withPending = (pending: number, arrival: string | null = '2026-06-17') => {
      component.portfolios = [{
        id: 'p1', name: 'P1', initialCapital: 100_000_000, netCashFlow: 0,
        currentCapital: 100_000_000, createdAt: '2026-01-01', tradeCount: 0,
        uniqueSymbols: 0, totalInvested: 0, totalSold: 0,
        pendingSettlementCash: pending, pendingSettlementArrivalDate: arrival
      }];
      component.form.portfolioId = 'p1';
    };

    it('vượt tiền đã về thì cảnh báo nhưng KHÔNG chặn lưu', () => {
      withPending(40_000_000);
      component.form.tradeType = TradeType.BUY;
      component.form.quantity = 7_000;   // 70tr > 60tr đã về
      component.form.price = 10_000;

      component.validateQuantity();

      expect(component.settlementWarning).toContain('ứng trước tiền bán');
      expect(component.settlementWarning).toContain('10.000.000');
      // quantityError là chuỗi CHẶN lưu — cảnh báo mềm không được rơi vào đó.
      expect(component.quantityError).toBe('');
    });

    it('nằm trong tiền đã về thì không cảnh báo', () => {
      withPending(40_000_000);
      component.form.tradeType = TradeType.BUY;
      component.form.quantity = 5_000;   // 50tr < 60tr đã về
      component.form.price = 10_000;

      component.validateQuantity();

      expect(component.settlementWarning).toBe('');
    });

    it('lệnh BÁN không bị cảnh báo tiền chờ về', () => {
      withPending(40_000_000);
      component.form.tradeType = TradeType.SELL;
      component.form.quantity = 1_000;
      component.form.price = 10_000;

      component.validateQuantity();

      expect(component.settlementWarning).toBe('');
    });

    it('vượt cả tổng tiền thì vẫn là lỗi chặn, không phải cảnh báo mềm', () => {
      withPending(40_000_000);
      component.form.tradeType = TradeType.BUY;
      component.form.quantity = 20_000;  // 200tr > 100tr tổng
      component.form.price = 10_000;

      component.validateQuantity();

      expect(component.quantityError).toContain('vượt quá tiền còn lại');
      expect(component.settlementWarning).toBe('');
    });

    it('cảnh báo được xoá khi sửa lại khối lượng cho hợp lệ', () => {
      withPending(40_000_000);
      component.form.tradeType = TradeType.BUY;
      component.form.price = 10_000;
      component.form.quantity = 7_000;
      component.validateQuantity();
      expect(component.settlementWarning).not.toBe('');

      component.form.quantity = 5_000;
      component.validateQuantity();

      expect(component.settlementWarning).toBe('');
    });
  });
});

describe('TradeCreateComponent — ghi lệnh kèm kế hoạch (E1)', () => {
  let fixture: ComponentFixture<TradeCreateComponent>;
  let component: TradeCreateComponent;
  let tradeService: jasmine.SpyObj<TradeService>;
  let planService: jasmine.SpyObj<TradePlanService>;
  let notifications: jasmine.SpyObj<NotificationService>;

  function setup(query: Record<string, string>) {
    tradeService = jasmine.createSpyObj('TradeService', ['create']);
    planService = jasmine.createSpyObj('TradePlanService', ['executeLot', 'triggerExitTarget', 'updateStatus', 'getOpenForExit']);
    planService.getOpenForExit.and.returnValue(of([]));
    notifications = jasmine.createSpyObj('NotificationService', ['success', 'error', 'info', 'warning']);
    const portfolios = jasmine.createSpyObj('PortfolioService', ['getAll']);
    portfolios.getAll.and.returnValue(of([]));
    const pnl = jasmine.createSpyObj('PnlService', ['getPortfolioPnL', 'getPositionPnL', 'getSummary']);
    pnl.getSummary.and.returnValue(of({ totalValue: 0, totalCost: 0, totalPnL: 0, totalPnLPercent: 0, totalInvested: 0, totalMarketValue: 0, totalRealizedPnL: 0, totalUnrealizedPnL: 0, totalPnL2: 0, portfolios: [] } as any));
    pnl.getPositionPnL.and.returnValue(EMPTY);
    const market = jasmine.createSpyObj('MarketDataService', ['searchStocks']);
    market.searchStocks.and.returnValue(of([]));
    TestBed.configureTestingModule({
      imports: [TradeCreateComponent, RouterTestingModule],
      providers: [
        { provide: TradeService, useValue: tradeService }, { provide: PortfolioService, useValue: portfolios },
        { provide: FeeService, useValue: jasmine.createSpyObj('FeeService', ['calculateFees']) },
        { provide: TradePlanService, useValue: planService }, { provide: PnlService, useValue: pnl },
        { provide: NotificationService, useValue: notifications }, { provide: MarketDataService, useValue: market },
        { provide: ActivatedRoute, useValue: { snapshot: { queryParams: query } } },
      ]
    });
    fixture = TestBed.createComponent(TradeCreateComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
    component.form.portfolioId = 'p1';
    component.form.symbol = 'VNM';
    component.form.quantity = 100;
    component.form.price = 80000;
    component.feeCalculation = { breakdown: { transactionFee: 100, vat: 10, tax: 0 } } as any;
  }

  it('gửi planId và lotNumber TRONG lệnh tạo; không còn lời gọi nối tiếp nào vào kế hoạch', () => {
    setup({ planId: 'plan-1', lotNumber: '2' });
    tradeService.create.and.returnValue(of({ id: 't1' } as any));

    component.onSubmit();

    expect(tradeService.create).toHaveBeenCalledTimes(1);
    const payload = tradeService.create.calls.mostRecent().args[0];
    expect(payload.planId).toBe('plan-1');
    expect(payload.lotNumber).toBe(2);
    expect(planService.executeLot).not.toHaveBeenCalled();
    expect(planService.updateStatus).not.toHaveBeenCalled();
    expect(planService.triggerExitTarget).not.toHaveBeenCalled();
  });

  it('lệnh bán kèm kế hoạch BÁN: một lời gọi duy nhất, không rơi vào updateStatus("executed") nữa', () => {
    setup({ planId: 'plan-1', direction: 'Sell', planDirection: 'Sell' });
    tradeService.create.and.returnValue(of({ id: 't1' } as any));

    component.onSubmit();

    expect(tradeService.create.calls.mostRecent().args[0].planId).toBe('plan-1');
    expect(planService.updateStatus).not.toHaveBeenCalled();
  });

  it('lệnh bán từ kế hoạch MUA (hoặc không rõ hướng kế hoạch): tạo lệnh KHÔNG kèm planId, như trước E1', () => {
    for (const query of <Record<string, string>[]>[
      { planId: 'plan-1', direction: 'Sell', planDirection: 'Buy' },
      { planId: 'plan-1', direction: 'Sell' },
    ]) {
      TestBed.resetTestingModule();
      setup(query);
      tradeService.create.and.returnValue(of({ id: 't1' } as any));
      component.form.tradeType = TradeType.SELL;

      component.onSubmit();

      const payload = tradeService.create.calls.mostRecent().args[0];
      expect(payload.tradeType).toBe(TradeType.SELL);
      expect(payload.planId).toBeUndefined();
      expect(payload.lotNumber).toBeUndefined();
    }
  });

  it('lệnh mua vẫn gửi planId dù không có planDirection', () => {
    setup({ planId: 'plan-1', direction: 'Buy' });
    tradeService.create.and.returnValue(of({ id: 't1' } as any));
    component.form.tradeType = TradeType.BUY;
    component.onSubmit();
    expect(tradeService.create.calls.mostRecent().args[0].planId).toBe('plan-1');
  });

  it('server từ chối (400): hiện lý do của server, không báo thành công, không điều hướng', () => {
    setup({ planId: 'plan-1', direction: 'Sell', planDirection: 'Sell' });
    component.form.tradeType = TradeType.SELL;
    // ProblemDetails của server đặt chữ ở `detail`, không phải `message`.
    tradeService.create.and.returnValue(throwError(() => ({ error: { title: 'Conflict', detail: 'Kế hoạch chưa có vị thế để ghi nhận lệnh bán' } })));

    component.onSubmit();

    expect(notifications.error).toHaveBeenCalledWith('Lỗi', 'Kế hoạch chưa có vị thế để ghi nhận lệnh bán');
    expect(notifications.success).not.toHaveBeenCalled();
    expect(component.isSubmitting).toBeFalse();
  });

  it('lỗi không có detail: dùng message, rồi mới tới câu mặc định', () => {
    setup({});
    tradeService.create.and.returnValue(throwError(() => ({ error: { message: 'Chữ từ message' } })));
    component.onSubmit();
    expect(notifications.error).toHaveBeenCalledWith('Lỗi', 'Chữ từ message');

    tradeService.create.and.returnValue(throwError(() => ({ error: {} })));
    component.onSubmit();
    expect(notifications.error).toHaveBeenCalledWith('Lỗi', 'Không thể tạo giao dịch');
  });

  it('không có exitAction (nhánh chết đã bỏ)', () => {
    setup({});
    expect((component as any).exitAction).toBeUndefined();
  });

  describe('chọn kế hoạch cho lệnh BÁN (E1b)', () => {
    const plan = (id: string, targets: any[] = []) => ({ planId: id, status: 'InProgress', entryPrice: 80000, openQuantity: 100, createdAt: '2026-12-01T00:00:00Z', exitTargets: targets });
    const sell = (query: Record<string, string> = {}) => {
      setup(query);
      component.form.tradeType = TradeType.SELL;
      tradeService.create.and.returnValue(of({ id: 't1' } as any));
    };
    const sent = () => tradeService.create.calls.mostRecent().args[0];

    it('đúng một kế hoạch đang giữ: chọn sẵn và gửi planId', () => {
      sell();
      planService.getOpenForExit.and.returnValue(of([plan('a')]));
      component.loadExitPlans();
      expect(planService.getOpenForExit).toHaveBeenCalledWith('p1', 'VNM');
      expect(component.exitPlanId).toBe('a');
      component.onSubmit();
      expect(sent().planId).toBe('a');
      expect(sent().exitLevel).toBeUndefined();
    });

    it('nhiều kế hoạch: không chọn sẵn, không gửi planId cho tới khi người dùng chọn', () => {
      sell();
      planService.getOpenForExit.and.returnValue(of([plan('a'), plan('b')]));
      component.loadExitPlans();
      expect(component.exitPlanId).toBeNull();
      component.onSubmit();
      expect(sent().planId).toBeUndefined();

      component.isSubmitting = false;   // lần gửi đầu đã thành công và đang điều hướng
      component.selectExitPlan('b');
      component.onSubmit();
      expect(sent().planId).toBe('b');
    });

    it('gợi ý planId trên URL KHÔNG thay cho lựa chọn khi có nhiều kế hoạch', () => {
      sell({ planId: 'a', direction: 'Sell', planDirection: 'Buy' });
      planService.getOpenForExit.and.returnValue(of([plan('a'), plan('b')]));
      component.loadExitPlans();
      component.onSubmit();
      expect(sent().planId).toBeUndefined();
    });

    it('chọn mốc chốt lời thì gửi exitLevel; đổi kế hoạch thì bỏ mốc đã chọn', () => {
      sell();
      const t = (level: number, isTriggered = false) => ({ level, price: 90000, label: null, isTriggered });
      planService.getOpenForExit.and.returnValue(of([plan('a', [t(1), t(2, true)]), plan('b', [t(1)])]));
      component.loadExitPlans();
      component.selectExitPlan('a');
      expect(component.availableExitTargets.map(x => x.level)).toEqual([1]);   // mốc đã kích hoạt không chọn lại được
      component.exitLevel = 1;
      component.onSubmit();
      expect(sent().exitLevel).toBe(1);

      component.selectExitPlan('b');
      expect(component.exitLevel).toBeNull();
    });

    it('không có kế hoạch nào đang giữ: lệnh bán không gắn kế hoạch', () => {
      sell();
      component.loadExitPlans();
      expect(component.exitPlans).toEqual([]);
      component.onSubmit();
      expect(sent().planId).toBeUndefined();
    });

    it('tải danh sách lỗi: báo lý do, lệnh bán vẫn không gắn kế hoạch', () => {
      sell();
      planService.getOpenForExit.and.returnValue(throwError(() => new Error('x')));
      component.loadExitPlans();
      expect(component.exitPlansError).toContain('Không tải được');
      component.onSubmit();
      expect(sent().planId).toBeUndefined();
    });

    it('kế hoạch BÁN từ URL: không gọi danh sách, vẫn gửi planId của kế hoạch đó', () => {
      sell({ planId: 'sp', direction: 'Sell', planDirection: 'Sell' });
      component.loadExitPlans();
      expect(planService.getOpenForExit).not.toHaveBeenCalled();
      component.onSubmit();
      expect(sent().planId).toBe('sp');
    });

    it('lệnh MUA: không gọi danh sách kế hoạch thoát', () => {
      setup({});
      component.form.tradeType = TradeType.BUY;
      component.loadExitPlans();
      expect(planService.getOpenForExit).not.toHaveBeenCalled();
    });

    it('mã hoặc danh mục đổi trong lúc đang tải: kết quả cũ bị bỏ', () => {
      sell();
      const first = new Subject<any[]>();
      planService.getOpenForExit.and.returnValue(first);
      component.loadExitPlans();
      planService.getOpenForExit.and.returnValue(of([plan('new')]));
      component.loadExitPlans();
      first.next([plan('stale')]);
      expect(component.exitPlans.map(p => p.planId)).toEqual(['new']);
    });

    it('nhãn lựa chọn kế hoạch: phần phân biệt các kế hoạch (còn N CP) đứng đầu, đủ chuỗi nằm trong title', () => {
      sell();
      planService.getOpenForExit.and.returnValue(of([{ ...plan('a'), openQuantity: 300, entryPrice: 70000 }, plan('b')]));
      component.loadExitPlans();
      fixture.detectChanges();
      const options = Array.from(fixture.nativeElement.querySelectorAll('[data-testid="exit-plan-picker"] select#exitPlan option')) as HTMLOptionElement[];
      const label = options[1].textContent!.replace(/\s+/g, ' ').trim();
      expect(label).toMatch(/^còn 300 CP · mua .+đ · \d{2}\/\d{2}\/\d{2}$/);
      expect(options[1].getAttribute('title')).toBe(label);
      expect(label).not.toContain('Kế hoạch');
    });

    it('đổi mã (gõ tay rồi rời ô) tải lại danh sách kế hoạch của mã mới, bỏ danh sách và lựa chọn của mã cũ', (done) => {
      sell();
      planService.getOpenForExit.and.returnValue(of([plan('vnm-plan')]));
      component.loadExitPlans();
      expect(component.exitPlanId).toBe('vnm-plan');
      planService.getOpenForExit.calls.reset();
      planService.getOpenForExit.and.returnValue(of([plan('fpt-plan')]));

      component.form.symbol = 'FPT';
      component.onSymbolBlur();
      setTimeout(() => {
        expect(planService.getOpenForExit).toHaveBeenCalledWith('p1', 'FPT');
        expect(component.exitPlans.map(p => p.planId)).toEqual(['fpt-plan']);
        expect(component.exitPlanId).toBe('fpt-plan');
        done();
      }, 400);
    });

    it('đổi danh mục tải lại danh sách theo danh mục mới', () => {
      sell();
      planService.getOpenForExit.and.returnValue(of([plan('a')]));
      component.loadExitPlans();
      planService.getOpenForExit.calls.reset();
      component.form.portfolioId = 'p2';
      component.loadPositionInfo();
      expect(planService.getOpenForExit).toHaveBeenCalledWith('p2', 'VNM');
    });

    it('tải lại: xoá ngay danh sách, lựa chọn và mốc cũ trước khi có phản hồi mới', () => {
      sell();
      const t = (level: number) => ({ level, price: 90000, label: null, isTriggered: false });
      planService.getOpenForExit.and.returnValue(of([plan('a', [t(1)])]));
      component.loadExitPlans();
      component.exitLevel = 1;
      expect(component.exitPlanId).toBe('a');

      const pending = new Subject<any[]>();
      planService.getOpenForExit.and.returnValue(pending);
      component.loadExitPlans();

      expect(component.exitPlans).toEqual([]);
      expect(component.exitPlanId).toBeNull();
      expect(component.exitLevel).toBeNull();
      expect(component.exitPlansLoading).toBeTrue();
    });

    it('lệnh bán đi qua bộ chọn kế hoạch thì KHÔNG gửi lotNumber, kể cả khi URL mang lô', () => {
      sell({ lotNumber: '2' });
      planService.getOpenForExit.and.returnValue(of([plan('a')]));
      component.loadExitPlans();
      component.onSubmit();
      expect(sent().planId).toBe('a');
      expect(sent().lotNumber).toBeUndefined();
    });

    it('lỗi muộn của mã cũ (token cũ) không hiện thông báo lỗi cho mã mới', () => {
      sell();
      const first = new Subject<any[]>();
      planService.getOpenForExit.and.returnValue(first);
      component.loadExitPlans();
      planService.getOpenForExit.and.returnValue(of([plan('new')]));
      component.loadExitPlans();
      first.error(new Error('x'));
      expect(component.exitPlansError).toBe('');
      expect(component.exitPlans.map(p => p.planId)).toEqual(['new']);
    });
  });
});
