import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { By } from '@angular/platform-browser';
import { of, NEVER } from 'rxjs';
import { MarketDataComponent } from './market-data.component';
import { MarketDataService, TechnicalAnalysis, TechnicalSeries } from '../../core/services/market-data.service';
import { NotificationService } from '../../core/services/notification.service';
import { CompanyDossierService } from '../../core/services/company-dossier.service';
import { AuthService } from '../../core/services/auth.service';
import { IndicatorChartComponent } from '../../shared/components/indicator-chart/indicator-chart.component';

const N = 40;
const flat = (v: number): number[] => Array.from({ length: N }, () => v);
const series = (): TechnicalSeries => ({
  symbol: 'HPG', adjusted: true, dates: Array.from({ length: N }, (_, i) => `2026-01-${String((i % 28) + 1).padStart(2, '0')}`),
  open: flat(100), high: flat(101), low: flat(99), close: flat(100), volume: flat(1000),
  ema20: flat(105), ema50: flat(100), bollingerUpper: flat(110), bollingerMiddle: flat(100), bollingerLower: flat(90),
  rsi14: flat(72), stochK: flat(50), stochD: flat(50), macdLine: flat(2), macdSignal: flat(1), macdHistogram: flat(1),
  adx: flat(18), plusDi: flat(20), minusDi: flat(15), atr14: flat(2), obv: flat(1000), mfi14: flat(50), volumeSma20: flat(1000),
} as unknown as TechnicalSeries);
const analysis = (): TechnicalAnalysis => ({
  symbol: 'HPG', currentPrice: 100, supportLevels: [95], resistanceLevels: [105], suggestedEntry: 100, suggestedStopLoss: 95, suggestedTarget: 110,
  confluenceScore: 68.5, overallSignal: 'buy', overallSignalVi: 'MUA',
} as unknown as TechnicalAnalysis);

describe('MarketDataComponent — biểu đồ toàn màn hình', () => {
  let fixture: ComponentFixture<MarketDataComponent>;
  const q = (id: string) => fixture.nativeElement.querySelector(`[data-testid="${id}"]`) as HTMLElement | null;

  beforeEach(() => {
    const realMatchMedia = window.matchMedia.bind(window);   // lightweight-charts cũng gọi matchMedia (độ phân giải): chỉ giả truy vấn bề rộng của vỏ
    spyOn(window, 'matchMedia').and.callFake((query: string) => query.includes('min-width: 1025px')
      ? ({ matches: true, media: query, addEventListener: () => {}, removeEventListener: () => {} }) as unknown as MediaQueryList
      : realMatchMedia(query));
    const marketSpy = jasmine.createSpyObj<MarketDataService>('MarketDataService', [
      'getMarketOverview', 'getBatchPrices', 'getTopFluctuation', 'getTechnicalSeries', 'getTechnicalAnalysis', 'getSignalSetups', 'getVnIndexOverview']);
    marketSpy.getVnIndexOverview.and.returnValue(NEVER);
    marketSpy.getMarketOverview.and.returnValue(of([]));
    marketSpy.getBatchPrices.and.returnValue(of([]));
    marketSpy.getTopFluctuation.and.returnValue(of([]));
    marketSpy.getTechnicalSeries.and.returnValue(of(series()));
    marketSpy.getTechnicalAnalysis.and.returnValue(of(analysis()));
    marketSpy.getSignalSetups.and.returnValue(of({ symbol: 'HPG', adjusted: true, setups: [], disclaimer: 'x', notes: [] }));
    TestBed.configureTestingModule({
      imports: [MarketDataComponent],
      providers: [
        provideRouter([]), provideHttpClient(), provideHttpClientTesting(),
        { provide: MarketDataService, useValue: marketSpy },
        { provide: NotificationService, useValue: jasmine.createSpyObj<NotificationService>('NotificationService', ['error', 'success']) },
        { provide: CompanyDossierService, useValue: jasmine.createSpyObj<CompanyDossierService>('CompanyDossierService', ['get']) },
        { provide: AuthService, useValue: { getToken: () => null } },
      ],
    });
    fixture = TestBed.createComponent(MarketDataComponent);
    document.body.appendChild(fixture.nativeElement);
    fixture.componentInstance.analysis = analysis();
    fixture.detectChanges();
    (fixture.debugElement.query(By.css('[data-group="xu-huong"]')).nativeElement as HTMLElement).click();
    fixture.detectChanges();
  });

  afterEach(() => { fixture.destroy(); fixture.nativeElement.remove(); document.body.removeAttribute('style'); });

  const chartNode = () => fixture.nativeElement.querySelector('app-indicator-chart') as HTMLElement;
  const chartCmp = () => fixture.debugElement.query(By.directive(IndicatorChartComponent)).componentInstance as IndicatorChartComponent;
  const open = () => { q('fs-open')!.click(); fixture.detectChanges(); fixture.detectChanges(); };

  it('có nút Toàn màn hình trong khối biểu đồ; biểu đồ chưa nhận chiều cao riêng khi đóng', () => {
    expect(q('ta-chart-area')!.contains(q('fs-open'))).toBeTrue();
    expect(chartCmp().totalHeight).toBeNull();
  });

  it('mở: CÙNG node biểu đồ nằm trong hộp thoại, biểu đồ nhận chiều cao, khối dính bỏ dính/z-index để lớp phủ z-[60] không bị kẹt dưới header z-50', () => {
    const node = chartNode();
    expect(q('ta-chart-area')!.className).toContain('ta-chart-sticky');

    open();

    expect(chartNode()).toBe(node);
    expect(q('fs-root')!.contains(node)).toBeTrue();
    expect(chartCmp().totalHeight).not.toBeNull();
    expect(chartCmp().totalHeight!).toBeGreaterThan(100);
    expect(q('ta-chart-area')!.className).not.toContain('ta-chart-sticky');
    expect(q('fs-title')!.textContent!.trim()).toBe('HPG');
    expect(q('fs-guide-panel')!.textContent).toContain('Cách đọc nhóm Xu hướng');
  });

  it('đóng: khối dính trở lại và biểu đồ về chiều cao thường', () => {
    open();

    q('fs-close')!.click();
    fixture.detectChanges();
    fixture.detectChanges();

    expect(q('ta-chart-area')!.className).toContain('ta-chart-sticky');
    expect(chartCmp().totalHeight).toBeNull();
  });

  it('đổi nhóm ngay trong lớp phủ: khung Cách đọc đổi theo, biểu đồ vẫn là node cũ', () => {
    const node = chartNode();
    open();

    (q('fs-root')!.querySelector('[data-group="dong-luong"]') as HTMLElement).click();
    fixture.detectChanges();

    expect(q('fs-guide-panel')!.textContent).toContain('Cách đọc nhóm Động lượng');
    expect(chartNode()).toBe(node);
  });
});
