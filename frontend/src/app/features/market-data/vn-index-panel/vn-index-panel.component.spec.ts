import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { VnIndexPanelComponent } from './vn-index-panel.component';
import { MarketContext, MarketDataService, TechnicalSeries, VnIndexOverview } from '../../../core/services/market-data.service';

const ctx = (over: Partial<MarketContext> = {}): MarketContext => ({
  available: true, state: 'nghich', stateLabel: 'Thị trường nghịch', rule: 'VN-Index dưới MA50 và MA20 dốc xuống.', banner: 'VN-Index 1.659,55 (số liệu tới phiên 04/12)',
  asOf: '2026-12-04T00:00:00Z', close: 1659.55, sma20: 1700.2, sma50: 1711.8, vsSma50Pct: -3.05, return20Pct: -4.66, drawdownFrom50HighPct: -7.31, sessions: 70, ...over,
});
const overview = (c: MarketContext = ctx()): VnIndexOverview => ({ context: c, events: [], eventsNote: 'x' });
const series = (n = 80): TechnicalSeries => ({ symbol: 'VNINDEX', dates: Array.from({ length: n }, (_, i) => `2026-09-${String(i + 1).padStart(2, '0')}`), close: Array.from({ length: n }, (_, i) => 1500 + i) } as unknown as TechnicalSeries);

describe('VnIndexPanelComponent: ô VN-Index ở đầu trang Dữ liệu Thị trường', () => {
  let fixture: ComponentFixture<VnIndexPanelComponent>;
  let market: jasmine.SpyObj<MarketDataService>;

  function setup(o: VnIndexOverview | Error = overview(), s: TechnicalSeries | Error = series()) {
    market = jasmine.createSpyObj<MarketDataService>('MarketDataService', ['getVnIndexOverview', 'getTechnicalSeries']);
    market.getVnIndexOverview.and.returnValue(o instanceof Error ? throwError(() => o) : of(o));
    market.getTechnicalSeries.and.returnValue(s instanceof Error ? throwError(() => s) : of(s));
    TestBed.configureTestingModule({ imports: [VnIndexPanelComponent], providers: [provideRouter([]), { provide: MarketDataService, useValue: market }] });
    fixture = TestBed.createComponent(VnIndexPanelComponent);
    fixture.detectChanges();
  }
  const q = (id: string): HTMLElement | null => fixture.nativeElement.querySelector(`[data-testid="${id}"]`);
  const text = (id: string) => (q(id)?.textContent ?? '').replace(/\s+/g, ' ').trim();

  afterEach(() => fixture?.destroy());

  it('shows the market state with its label, the fixed rule and the "số liệu tới phiên" banner', () => {
    setup();

    expect(text('vnindex-state')).toBe('Thị trường nghịch');
    expect(text('vnindex-rule')).toBe('VN-Index dưới MA50 và MA20 dốc xuống.');
    expect(text('vnindex-banner')).toContain('số liệu tới phiên 04/12');
  });

  it('shows close, MA20, MA50, 20-session return and drawdown from the 50-session high in Vietnamese number format', () => {
    setup();

    expect(text('vnindex-close')).toContain('1.659,55');
    expect(text('vnindex-sma20')).toContain('1.700,2');
    expect(text('vnindex-sma50')).toContain('1.711,8');
    expect(text('vnindex-return20')).toContain('-4,66%');
    expect(text('vnindex-drawdown')).toContain('-7,31%');
  });

  it('prints a dash, never a zero, for a number the backend left out', () => {
    setup(overview(ctx({ sma20: null, sma50: undefined, return20Pct: null, drawdownFrom50HighPct: undefined })));

    for (const id of ['vnindex-sma20', 'vnindex-sma50', 'vnindex-return20', 'vnindex-drawdown']) expect(text(id)).withContext(id).toContain('—');
    expect(text('vnindex-close')).toContain('1.659,55');
  });

  it('links to the VN-Index detail page', () => {
    setup();

    const a = q('vnindex-detail-link') as HTMLAnchorElement;
    expect(a.textContent!.trim()).toBe('Xem chi tiết VN-Index');
    expect(a.getAttribute('href')).toBe('/symbol-timeline/VNINDEX');
  });

  it('draws the mini chart from the last 60 closes only', () => {
    setup();

    const line = fixture.nativeElement.querySelector('[data-testid="vnindex-mini-chart"] polyline') as SVGPolylineElement;
    expect(line.getAttribute('points')!.split(' ').length).toBe(60);
    expect(market.getTechnicalSeries).toHaveBeenCalledWith('VNINDEX', jasmine.any(Number));
  });

  it('fails closed when the index is unavailable: the reason, no numbers, no chart, no state colour', () => {
    setup(overview({ available: false, unavailableReason: 'Dữ liệu VN-Index đã cũ', unavailableCode: 'stale' }));

    expect(text('vnindex-unavailable')).toBe('Dữ liệu VN-Index đã cũ');
    expect(q('vnindex-close')).toBeNull();
    expect(q('vnindex-mini-chart')).toBeNull();
    expect(q('vnindex-state')).toBeNull();
  });

  it('keeps the numbers when only the chart series fails, and shows an error line when the overview fails', () => {
    setup(overview(), new Error('boom'));
    expect(text('vnindex-close')).toContain('1.659,55');
    expect(q('vnindex-mini-chart')).toBeNull();
    fixture.destroy();
    TestBed.resetTestingModule();

    setup(new Error('boom'));
    expect(text('vnindex-error')).toContain('Không tải được VN-Index');
    expect(q('vnindex-close')).toBeNull();
  });

  it('says it is context, not a recommendation, and never uses buy/sell/wait wording', () => {
    setup();

    expect(text('vnindex-disclaimer')).toContain('không phải khuyến nghị');
    expect((fixture.nativeElement.textContent as string)).not.toMatch(/\b(nên mua|nên bán|chờ mua)\b/i);
  });
});
