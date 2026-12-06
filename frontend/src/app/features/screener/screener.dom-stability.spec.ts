import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { ScreenerComponent } from './screener.component';
import { MarketDataService, ScreenerPassedRow, ScreenerResult } from '../../core/services/market-data.service';
import { WatchlistService } from '../../core/services/watchlist.service';

/**
 * Hướng dẫn trang (driver.js) quan sát mọi thay đổi DOM của trang rồi vẽ lại; nó chạy trong zone của Angular nên mỗi lần vẽ lại
 * kéo theo một lượt kiểm tra thay đổi. Nếu lượt kiểm tra tự dựng lại DOM thì hai bên đuổi nhau mãi và tab treo
 * (QA #260: bấm "Hướng dẫn trang này" ở /screener với ~300 mã). Khóa lại: một lượt kiểm tra thay đổi không được đụng tới DOM.
 */
const row = (i: number): ScreenerPassedRow => ({
  symbol: 'S' + String(i).padStart(3, '0'), floor: 'HOSE', sector: '8000', adtvBn: 12.5, marketCapBn: 20000, priceVnd: 50000,
  roe: 18, pe: 12, rs3m: 70, reasons: ['Thanh khoản đạt'], flags: [], notes: [],
});

const RESULT: ScreenerResult = {
  status: 'ok', stale: false, asOf: '2026-12-05T12:00:00+00:00', hoseListsStale: false, universeCount: 1800,
  passed: Array.from({ length: 5 }, (_, i) => row(i)), unverifiedHose: [],
  excludedCounts: { 'ROE thấp': 64, 'Thanh khoản thấp': 549, 'Giá thấp': 12 },
  sectorCounts: { '8000': { name: 'Ngân hàng', passed: 3, excluded: 10 }, '2000': { name: 'Hóa chất', passed: 2, excluded: 4 } },
  tradeoffCount: 0, notes: [], disclaimer: 'x',
};

describe('ScreenerComponent: DOM ổn định giữa các lượt kiểm tra thay đổi', () => {
  let fixture: ComponentFixture<ScreenerComponent>;

  beforeEach(() => {
    const market = jasmine.createSpyObj<MarketDataService>('MarketDataService', ['getScreener']);
    market.getScreener.and.returnValue(of(RESULT));
    TestBed.configureTestingModule({
      imports: [ScreenerComponent],
      providers: [provideRouter([]), { provide: MarketDataService, useValue: market }, { provide: WatchlistService, useValue: { getAll: () => of([]) } }],
    });
    fixture = TestBed.createComponent(ScreenerComponent);
    document.body.appendChild(fixture.nativeElement);
    fixture.detectChanges();
    (fixture.nativeElement.querySelector('[data-testid="screener-run"]') as HTMLElement).click();
    fixture.detectChanges();
  });

  afterEach(() => fixture.nativeElement.remove());

  it('khối "Mã bị loại" giữ nguyên các dòng sau lượt kiểm tra thay đổi tiếp theo', () => {
    const q = () => Array.from(fixture.nativeElement.querySelectorAll('[data-testid="screener-excluded-count"], [data-testid="screener-sector-count"]')) as Element[];
    const before = q();
    expect(before.length).toBe(5);

    fixture.detectChanges();

    const after = q();
    expect(after.length).toBe(before.length);
    after.forEach((el, i) => expect(el).toBe(before[i]));
  });

  it('một lượt kiểm tra thay đổi không ghi một thay đổi DOM nào', () => {
    const observer = new MutationObserver(() => undefined);
    observer.observe(fixture.nativeElement, { childList: true, subtree: true, attributes: true, characterData: true });

    fixture.detectChanges();
    const records = observer.takeRecords();
    observer.disconnect();

    expect(records.length).toBe(0);
  });
});
