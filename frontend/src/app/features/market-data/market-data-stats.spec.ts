import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { By } from '@angular/platform-browser';
import { of, NEVER } from 'rxjs';
import { MarketDataComponent } from './market-data.component';
import { HistoricalStats, MarketDataService, TechnicalAnalysis, TechnicalSeries } from '../../core/services/market-data.service';
import { NotificationService } from '../../core/services/notification.service';
import { CompanyDossierService } from '../../core/services/company-dossier.service';
import { AuthService } from '../../core/services/auth.service';

const N = 40;
const flat = (v: number): number[] => Array.from({ length: N }, () => v);
const dates = Array.from({ length: N }, (_, i) => new Date(Date.UTC(2026, 0, 1 + i)).toISOString().slice(0, 10));

const series = (): TechnicalSeries => ({
  adjusted: true, symbol: 'HPG', dates,
  open: flat(100), high: flat(101), low: flat(99), close: flat(100), volume: flat(1000),
  ema20: flat(105), ema50: flat(100), bollingerUpper: flat(110), bollingerMiddle: flat(100), bollingerLower: flat(90),
  rsi14: flat(72), stochK: flat(50), stochD: flat(50), macdLine: flat(2), macdSignal: flat(1), macdHistogram: flat(1),
  adx: flat(18), plusDi: flat(20), minusDi: flat(15), atr14: flat(2), obv: flat(1000), mfi14: flat(50), volumeSma20: flat(1000),
});

const stats = (): HistoricalStats => ({
  label: 'Nhãn thử nghiệm của thẻ', runDate: '2026-11-28T00:00:00', windowStart: '2023-11-29T00:00:00', windowEnd: '2026-11-27T00:00:00',
  universe: 'Rổ thử', method: 'Quy ước thử.', caveats: [], isStale: false, staleWarning: null, kinds: [],
});

const analysis = (withStats: boolean): TechnicalAnalysis => ({
  symbol: 'HPG', currentPrice: 100, supportLevels: [95], resistanceLevels: [105],
  suggestedEntry: 100, suggestedStopLoss: 95, suggestedTarget: 110, confluenceScore: 68.5, overallSignal: 'buy', overallSignalVi: 'MUA',
  ...(withStats ? { historicalStats: stats() } : {}),
} as unknown as TechnicalAnalysis);

describe('MarketDataComponent: thẻ tần suất lịch sử', () => {
  let fixture: ComponentFixture<MarketDataComponent>;

  function setup(withStats: boolean) {
    const market = jasmine.createSpyObj<MarketDataService>('MarketDataService', [
      'getMarketOverview', 'getBatchPrices', 'getTopFluctuation', 'getTechnicalSeries', 'getTechnicalAnalysis', 'getSignalSetups', 'getVnIndexOverview']);
    market.getVnIndexOverview.and.returnValue(NEVER);
    market.getMarketOverview.and.returnValue(of([]));
    market.getBatchPrices.and.returnValue(of([]));
    market.getTopFluctuation.and.returnValue(of([]));
    market.getTechnicalSeries.and.returnValue(of(series()));
    market.getTechnicalAnalysis.and.returnValue(of(analysis(withStats)));
    market.getSignalSetups.and.returnValue(of({ symbol: 'HPG', adjusted: true, setups: [], disclaimer: 'x', notes: [] }));
    TestBed.configureTestingModule({
      imports: [MarketDataComponent],
      providers: [
        provideRouter([]), provideHttpClient(), provideHttpClientTesting(),
        { provide: MarketDataService, useValue: market },
        { provide: NotificationService, useValue: jasmine.createSpyObj<NotificationService>('NotificationService', ['error', 'success']) },
        { provide: CompanyDossierService, useValue: jasmine.createSpyObj<CompanyDossierService>('CompanyDossierService', ['get']) },
        { provide: AuthService, useValue: { getToken: () => null } },
      ],
    });
    fixture = TestBed.createComponent(MarketDataComponent);
    fixture.componentInstance.analysis = analysis(withStats);
    fixture.detectChanges();
  }

  const click = (group: string) => {
    (fixture.debugElement.query(By.css(`[data-group="${group}"]`)).nativeElement as HTMLElement).click();
    fixture.detectChanges();
  };
  const q = (id: string): HTMLElement | null => fixture.nativeElement.querySelector(`[data-testid="${id}"]`);

  afterEach(() => fixture?.destroy());

  it('shows the card in the Xu hướng group and binds the analysis stats into it', () => {
    setup(true);
    click('xu-huong');

    expect(q('stats-card')).not.toBeNull();
    q('stats-toggle')!.click();
    fixture.detectChanges();
    expect((q('stats-label')!.textContent ?? '').trim()).toBe('Nhãn thử nghiệm của thẻ');
  });

  it('shows no card before a group is chosen or in any other group', () => {
    setup(true);
    expect(q('stats-card')).toBeNull();
    for (const g of ['tong-hop', 'dong-luong', 'bien-dong', 'dong-tien', 'moc-gia']) {
      click(g);
      expect(q('stats-card')).withContext(g).toBeNull();
    }
  });

  it('shows no card in the Xu hướng group when the analysis carries no stats (old backend)', () => {
    setup(false);
    click('xu-huong');
    expect(q('stats-card')).toBeNull();
  });
});
