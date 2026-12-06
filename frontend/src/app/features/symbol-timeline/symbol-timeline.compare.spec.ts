import { ComponentFixture, TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { of, throwError } from 'rxjs';
import { SymbolTimelineComponent } from './symbol-timeline.component';
import { IndicatorChartComponent } from '../../shared/components/indicator-chart/indicator-chart.component';
import { JournalEntryService } from '../../core/services/journal-entry.service';
import { MarketDataService, TechnicalAnalysis, TechnicalSeries } from '../../core/services/market-data.service';
import { VsMarketService, SymbolVsMarket } from '../../core/services/vs-market.service';
import { MarketEventService } from '../../core/services/market-event.service';
import { NotificationService } from '../../core/services/notification.service';

const N = 330;
const iso = (d: Date) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
const daysAgo = (n: number) => { const d = new Date(); d.setDate(d.getDate() - n); return d; };
const dates = () => Array.from({ length: N }, (_, i) => `${iso(daysAgo(N - 1 - i))}T00:00:00Z`);

const stock = (): TechnicalSeries => {
  const flat = (v: number) => Array.from({ length: N }, () => v);
  return {
    adjusted: true, symbol: 'VNM', dates: dates(),
    open: flat(100), high: flat(101), low: flat(99), close: flat(100), volume: flat(1000),
    ema20: flat(112), ema50: flat(100), ema200: flat(98), bollingerUpper: flat(110), bollingerMiddle: flat(100), bollingerLower: flat(90),
    rsi14: flat(72), stochK: flat(50), stochD: flat(50), macdLine: flat(2), macdSignal: flat(1), macdHistogram: flat(1),
    adx: flat(18), plusDi: flat(20), minusDi: flat(15), atr14: flat(2), obv: flat(1000), mfi14: flat(50), volumeSma20: flat(1000),
  } as unknown as TechnicalSeries;
};
/** VN-Index: cùng các ngày, điểm chỉ số tăng dần (đã quy về điểm ở backend, không chia ở giao diện). */
const index = (): TechnicalSeries => ({
  symbol: 'VNINDEX', dates: dates(), close: Array.from({ length: N }, (_, i) => 1200 + i), open: [], high: [], low: [], volume: []
} as unknown as TechnicalSeries);

const analysis = (): TechnicalAnalysis => ({
  symbol: 'VNM', currentPrice: 100, ema20: 112, supportLevels: [95], resistanceLevels: [105],
  suggestedEntry: 100, suggestedStopLoss: 95, suggestedTarget: 110, confluenceScore: 68.5, overallSignal: 'buy', overallSignalVi: 'MUA',
} as unknown as TechnicalAnalysis);

const vsMarket = (): SymbolVsMarket => ({
  symbol: 'VNM', available: true, unavailableReason: null, unavailableCode: null,
  market: { available: true, state: 'thuan', stateLabel: 'Thị trường thuận', banner: 'Thị trường thuận, số liệu tới phiên 05/12', asOf: '2026-12-05T00:00:00Z' },
  alignedSessions: 62, overlapReturns: 61,
  return20: { stockPct: 1, indexPct: 2, differencePoints: -1, note: null }, return60: { stockPct: null, indexPct: null, differencePoints: null, note: 'chưa đủ dữ liệu' },
  beta: { value: 1, source: 'nhà cung cấp dữ liệu', note: null }, correlation: { value: 0.5, sessions: 60, shown: true, note: null },
  relativeStrength20: { changePct: -1, trend: 'tuong-duong', trendLabel: 'Tương đương thị trường', note: null },
  downDays: { sessions: 2, shown: false, avgStockReturnPct: null, avgIndexReturnPct: null, note: 'chưa đủ phiên' },
  situation: 'Thị trường đang thuận. Đây là bối cảnh, không phải khuyến nghị.', disclaimer: 'Đây là bối cảnh, không phải khuyến nghị.', rules: ['Quy tắc.']
});

describe('SymbolTimelineComponent — so với VN-Index', () => {
  let fixture: ComponentFixture<SymbolTimelineComponent>;
  let marketSpy: jasmine.SpyObj<MarketDataService>;
  let vsSpy: jasmine.SpyObj<VsMarketService>;
  let router: Router;
  let navSpy: jasmine.Spy;

  function setup(opts: { symbol?: string; query?: Record<string, string>; indexError?: boolean; indexEmpty?: boolean; vsError?: boolean } = {}) {
    marketSpy = jasmine.createSpyObj<MarketDataService>('MarketDataService', ['getTechnicalSeries', 'getTechnicalAnalysis']);
    marketSpy.getTechnicalSeries.and.callFake((symbol: string) => {
      if (symbol === 'VNINDEX' && !opts.symbol) {   // opts.symbol đặt = đang xem chính VN-Index: trang tải chuỗi như mọi mã
        if (opts.indexError) return throwError(() => new Error('x'));
        if (opts.indexEmpty) return of({ symbol: 'VNINDEX', dates: [], close: [], open: [], high: [], low: [], volume: [] } as unknown as TechnicalSeries);
        return of(index());
      }
      return of(stock());
    });
    marketSpy.getTechnicalAnalysis.and.returnValue(of(analysis()));
    vsSpy = jasmine.createSpyObj<VsMarketService>('VsMarketService', ['getSymbolVsMarket']);
    vsSpy.getSymbolVsMarket.and.returnValue(opts.vsError ? throwError(() => new Error('y')) : of(vsMarket()));
    const journalSpy = jasmine.createSpyObj<JournalEntryService>('JournalEntryService', ['getTimeline', 'create']);
    journalSpy.getTimeline.and.callFake(() => of({ symbol: 'VNM', items: [], holdingPeriods: [], emotionSummary: null, behavioralPatterns: [] } as any));
    TestBed.configureTestingModule({
      imports: [SymbolTimelineComponent],
      providers: [
        provideRouter([]), provideHttpClient(), provideHttpClientTesting(),
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ symbol: opts.symbol ?? 'vnm' }), queryParams: {} }, queryParamMap: of(convertToParamMap(opts.query ?? {})) } },
        { provide: MarketDataService, useValue: marketSpy },
        { provide: VsMarketService, useValue: vsSpy },
        { provide: JournalEntryService, useValue: journalSpy },
        { provide: MarketEventService, useValue: jasmine.createSpyObj<MarketEventService>('MarketEventService', ['create']) },
        { provide: NotificationService, useValue: jasmine.createSpyObj<NotificationService>('NotificationService', ['error', 'success', 'warning']) },
      ],
    });
    router = TestBed.inject(Router);
    navSpy = spyOn(router, 'navigate').and.returnValue(Promise.resolve(true));
    fixture = TestBed.createComponent(SymbolTimelineComponent);
    fixture.detectChanges();
    fixture.detectChanges();
  }

  const el = () => fixture.nativeElement as HTMLElement;
  const q = (id: string) => el().querySelector(`[data-testid="${id}"]`) as HTMLElement | null;
  const chart = () => fixture.debugElement.query(By.directive(IndicatorChartComponent)).componentInstance as IndicatorChartComponent;
  const toggle = () => { (q('compare-toggle') as HTMLButtonElement).click(); fixture.detectChanges(); };
  const indexCalls = () => marketSpy.getTechnicalSeries.calls.allArgs().filter(a => a[0] === 'VNINDEX').length;
  const lastCmp = () => (navSpy.calls.mostRecent().args[1] as any).queryParams.cmp;

  afterEach(() => fixture?.destroy());

  it('mặc định tắt: nút có aria-pressed=false, biểu đồ không so sánh, không tải chuỗi VN-Index', () => {
    setup();
    const btn = q('compare-toggle')!;
    expect(btn.textContent).toContain('So với VN-Index');
    expect(btn.getAttribute('aria-pressed')).toBe('false');
    expect(chart().compareLine).toBeNull();
    expect(indexCalls()).toBe(0);
  });

  it('bật: tải chuỗi VN-Index đúng cửa sổ, biểu đồ nhận đường so sánh VN-Index (nhãn mã là mã đang xem), có tầng Sức mạnh tương đối, ghi cmp=1 lên URL', () => {
    setup();
    toggle();
    expect(marketSpy.getTechnicalSeries).toHaveBeenCalledWith('VNINDEX', 36);
    expect(q('compare-toggle')!.getAttribute('aria-pressed')).toBe('true');
    const line = chart().compareLine!;
    expect(line.label).toBe('VN-Index');
    expect(line.stockLabel).toBe('VNM');
    expect(line.points.length).toBe(chart().dates.length);
    expect(chart().layers.panes.some(p => p.title.includes('Sức mạnh tương đối'))).toBeTrue();
    expect(lastCmp()).toBe('1');
  });

  it('tắt lại: bỏ đường so sánh và tầng Sức mạnh tương đối, xoá cmp khỏi URL; chuỗi VN-Index chỉ tải một lần', () => {
    setup();
    toggle();
    toggle();
    expect(chart().compareLine).toBeNull();
    expect(chart().layers.panes.some(p => p.title.includes('Sức mạnh tương đối'))).toBeFalse();
    expect(lastCmp()).toBeNull();
    toggle();
    expect(chart().compareLine).not.toBeNull();
    expect(indexCalls()).toBe(1);
  });

  it('URL có cmp=1: mở sẵn ở chế độ so sánh, không cần bấm', () => {
    setup({ query: { cmp: '1' } });
    expect(q('compare-toggle')!.getAttribute('aria-pressed')).toBe('true');
    expect(chart().compareLine).not.toBeNull();
    expect(indexCalls()).toBe(1);
  });

  it('chuỗi VN-Index lỗi: báo ngắn dưới nút, biểu đồ vẫn là giá bình thường (không so sánh), không ném lỗi', () => {
    setup({ indexError: true });
    toggle();
    expect(q('compare-unavailable')!.textContent).toContain('Chưa có dữ liệu VN-Index');
    expect(chart().compareLine).toBeNull();
    expect(chart().layers.panes.some(p => p.title.includes('Sức mạnh tương đối'))).toBeFalse();
  });

  it('chuỗi VN-Index rỗng (không có điểm nào trong khung nhìn): cùng thông báo, không so sánh', () => {
    setup({ indexEmpty: true });
    toggle();
    expect(q('compare-unavailable')).not.toBeNull();
    expect(chart().compareLine).toBeNull();
  });

  it('bật so sánh không làm mất nhóm chỉ báo đang chọn khi tắt lại', () => {
    setup({ query: { grp: 'xu-huong' } });
    expect(chart().layers.overlays.length).toBeGreaterThan(0);
    toggle();
    toggle();
    expect(chart().layers.overlays.length).toBeGreaterThan(0);
  });

  it('vạch giá (mốc hỗ trợ/kháng cự, kế hoạch, giao dịch) bị ẩn khi đang so sánh và hiện lại khi tắt', () => {
    setup({ query: { grp: 'moc-gia' } });
    const priceLineItems = () => el().querySelectorAll('[data-testid="price-line-item"]').length;
    expect(chart().layers.priceLines.length).toBeGreaterThan(0);
    expect(priceLineItems()).toBeGreaterThan(0);
    toggle();
    expect(chart().compareLine).not.toBeNull();
    expect(priceLineItems()).toBe(0);
    toggle();
    expect(priceLineItems()).toBeGreaterThan(0);
  });

  it('thẻ "So với thị trường" lấy vs-market của mã một lần và hiện số liệu', () => {
    setup();
    expect(vsSpy.getSymbolVsMarket).toHaveBeenCalledOnceWith('VNM');
    expect(q('market-compare-card')).not.toBeNull();
    expect(q('mc-ret20')!.textContent).toContain('+1,00%');
    expect(q('mc-situation')!.textContent).toContain('không phải khuyến nghị');
  });

  it('vs-market lỗi: thẻ ở trạng thái lỗi, phần còn lại của trang không bị ảnh hưởng', () => {
    setup({ vsError: true });
    expect(q('mc-error')).not.toBeNull();
    expect(chart()).toBeTruthy();
  });

  it('chính VN-Index không phải mã để so sánh: không có nút, không có thẻ, không gọi vs-market', () => {
    setup({ symbol: 'vnindex' });
    expect(q('compare-toggle')).toBeNull();
    expect(q('market-compare-card')).toBeNull();
    expect(vsSpy.getSymbolVsMarket).not.toHaveBeenCalled();
  });
});
