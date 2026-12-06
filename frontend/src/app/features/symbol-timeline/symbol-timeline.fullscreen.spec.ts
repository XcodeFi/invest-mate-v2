import { ComponentFixture, TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { of } from 'rxjs';
import { SymbolTimelineComponent } from './symbol-timeline.component';
import { JournalEntryService } from '../../core/services/journal-entry.service';
import { MarketDataService, TechnicalAnalysis, TechnicalSeries } from '../../core/services/market-data.service';
import { VsMarketService } from '../../core/services/vs-market.service';
import { MarketEventService } from '../../core/services/market-event.service';
import { NotificationService } from '../../core/services/notification.service';
import { IndicatorChartComponent } from '../../shared/components/indicator-chart/indicator-chart.component';

const N = 120;
const iso = (d: Date) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
const dates = () => Array.from({ length: N }, (_, i) => { const d = new Date(); d.setDate(d.getDate() - (N - 1 - i)); return `${iso(d)}T00:00:00Z`; });
const series = (): TechnicalSeries => {
  const flat = (v: number) => Array.from({ length: N }, () => v);
  return {
    adjusted: true, symbol: 'VNM', dates: dates(), open: flat(100), high: flat(101), low: flat(99), close: flat(100), volume: flat(1000),
    ema20: flat(100), ema50: flat(100), ema200: flat(100), bollingerUpper: flat(110), bollingerMiddle: flat(100), bollingerLower: flat(90),
    rsi14: flat(50), stochK: flat(50), stochD: flat(50), macdLine: flat(1), macdSignal: flat(1), macdHistogram: flat(0),
    adx: flat(18), plusDi: flat(20), minusDi: flat(15), atr14: flat(2), obv: flat(1000), mfi14: flat(50), volumeSma20: flat(1000),
  } as unknown as TechnicalSeries;
};

describe('SymbolTimelineComponent — biểu đồ toàn màn hình', () => {
  let fixture: ComponentFixture<SymbolTimelineComponent>;
  const q = (id: string) => fixture.nativeElement.querySelector(`[data-testid="${id}"]`) as HTMLElement | null;

  function setup(symbol: string, query: Record<string, string> = {}) {
    const realMatchMedia = window.matchMedia.bind(window);   // lightweight-charts cũng gọi matchMedia (độ phân giải): chỉ giả truy vấn bề rộng của vỏ
    spyOn(window, 'matchMedia').and.callFake((query: string) => query.includes('min-width: 1025px')
      ? ({ matches: true, media: query, addEventListener: () => {}, removeEventListener: () => {} }) as unknown as MediaQueryList
      : realMatchMedia(query));
    const market = jasmine.createSpyObj<MarketDataService>('MarketDataService', ['getTechnicalSeries', 'getTechnicalAnalysis']);
    market.getTechnicalSeries.and.callFake(() => of(series()));
    market.getTechnicalAnalysis.and.returnValue(of({ symbol, currentPrice: 100 } as unknown as TechnicalAnalysis));
    const vs = jasmine.createSpyObj<VsMarketService>('VsMarketService', ['getSymbolVsMarket']);
    vs.getSymbolVsMarket.and.returnValue(of({ symbol, available: false, unavailableReason: 'x' } as any));
    const journal = jasmine.createSpyObj<JournalEntryService>('JournalEntryService', ['getTimeline', 'create']);
    journal.getTimeline.and.returnValue(of({ symbol, items: [], holdingPeriods: [], emotionSummary: null, behavioralPatterns: [] } as any));
    TestBed.configureTestingModule({
      imports: [SymbolTimelineComponent],
      providers: [
        provideRouter([]), provideHttpClient(), provideHttpClientTesting(),
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ symbol }), queryParams: {} }, queryParamMap: of(convertToParamMap(query)) } },
        { provide: MarketDataService, useValue: market },
        { provide: VsMarketService, useValue: vs },
        { provide: JournalEntryService, useValue: journal },
        { provide: MarketEventService, useValue: jasmine.createSpyObj<MarketEventService>('MarketEventService', ['create']) },
        { provide: NotificationService, useValue: jasmine.createSpyObj<NotificationService>('NotificationService', ['error', 'success', 'warning']) },
      ],
    });
    fixture = TestBed.createComponent(SymbolTimelineComponent);
    document.body.appendChild(fixture.nativeElement);
    fixture.detectChanges();
    fixture.detectChanges();
  }

  afterEach(() => { fixture?.destroy(); fixture?.nativeElement.remove(); document.body.removeAttribute('style'); });

  const chartNode = () => fixture.nativeElement.querySelector('app-indicator-chart') as HTMLElement;
  const chartCmp = () => fixture.debugElement.query(By.directive(IndicatorChartComponent)).componentInstance as IndicatorChartComponent;
  const open = () => { q('fs-open')!.click(); fixture.detectChanges(); fixture.detectChanges(); };

  it('toàn màn hình: cột biểu đồ không phải cuộn dọc, kể cả khi có ghi chú nến đầu (ngân sách trừ hàng So với VN-Index và ghi chú)', async () => {
    setup('VNM');
    const note = spyOnProperty(fixture.componentInstance as any, 'firstBarNote', 'get').and.returnValue('');
    const settle = () => new Promise(r => setTimeout(r, 200));
    open();
    await settle();
    const col = q('fs-root')!.querySelector(':scope > div:last-child > div:first-child') as HTMLElement;
    expect(col.scrollHeight).toBeLessThanOrEqual(col.clientHeight + 1);

    // Lấy mẫu nhiều khung hình: cột không được lúc 0 lúc dư vài px (vòng lặp thanh cuộn ↔ bề rộng ↔ chú giải).
    for (let i = 0; i < 8; i++) {
      await new Promise<void>(r => requestAnimationFrame(() => r()));
      expect(col.scrollHeight - col.clientHeight).toBeLessThanOrEqual(1);
    }

    note.and.returnValue('Nến đầu tiên của nguồn là ngày 01/01/2022, sớm hơn khoảng đã xin ít hơn một chút so với kỳ vọng của người dùng nên ghi chú này dài đủ để xuống hai dòng.');
    fixture.detectChanges();
    await settle();
    fixture.detectChanges();   // ResizeObserver/MutationObserver chạy trong zone ở app thật; fixture không tự kiểm tra thay đổi
    await settle();
    expect(col.scrollHeight).toBeLessThanOrEqual(col.clientHeight + 1);
  });

  it('mã cổ phiếu: nút mở có trong thẻ biểu đồ; mở thì CÙNG node biểu đồ vào hộp thoại, nhận chiều cao, tiêu đề là mã, thanh chọn nhóm và nút So với VN-Index vẫn dùng được', () => {
    setup('VNM');
    const node = chartNode();
    expect(chartCmp().totalHeight).toBeNull();

    open();

    expect(chartNode()).toBe(node);
    expect(q('fs-root')!.contains(node)).toBeTrue();
    expect(chartCmp().totalHeight).not.toBeNull();
    expect(q('fs-title')!.textContent!.trim()).toBe('VNM');
    expect(q('fs-root')!.querySelector('app-indicator-group-bar')).not.toBeNull();
    expect(q('fs-root')!.querySelector('[data-testid="compare-toggle"]')).not.toBeNull();
  });

  it('VN-Index: tiêu đề là "VN-Index"', () => {
    setup('VNINDEX');

    open();

    expect(q('fs-title')!.textContent!.trim()).toBe('VN-Index');
  });

  it('khung Cách đọc trong lớp phủ theo nhóm đang chọn của trang', () => {
    setup('VNM', { grp: 'xu-huong' });

    open();

    expect(q('fs-guide-panel')!.textContent).toContain('Cách đọc nhóm Xu hướng');
  });

  it('đóng: biểu đồ về chiều cao thường, vẫn cùng node', () => {
    setup('VNM');
    const node = chartNode();
    open();

    q('fs-close')!.click();
    fixture.detectChanges();
    fixture.detectChanges();

    expect(chartCmp().totalHeight).toBeNull();
    expect(chartNode()).toBe(node);
  });
});
