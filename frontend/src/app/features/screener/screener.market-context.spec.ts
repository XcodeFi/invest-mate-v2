import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { ScreenerComponent } from './screener.component';
import { MarketContext, MarketDataService, ScreenerPassedRow, ScreenerResult } from '../../core/services/market-data.service';
import { WatchlistService } from '../../core/services/watchlist.service';
import { sectorStrengthText, signedPercent, vnNumber } from './screener-sector';
import { blendOver, contrastRatio, Rgb } from '../../shared/theme/contrast';

const row = (symbol: string, over: Partial<ScreenerPassedRow> = {}): ScreenerPassedRow => ({
  symbol, floor: 'HOSE', sector: '8301', sectorName: 'Ngân hàng', adtvBn: 12.5, marketCapBn: 20000, priceVnd: 50000, roe: 18, pe: 12, rs3m: 75,
  reasons: [], flags: [], notes: [], ...over,
});

const market = (state: 'thuan' | 'nghich' | 'sideways', over: Partial<MarketContext> = {}): MarketContext => ({
  available: true, state, sessions: 744, asOf: '2026-11-27T00:00:00',
  stateLabel: state === 'thuan' ? 'Thị trường thuận' : state === 'nghich' ? 'Thị trường nghịch' : 'Đi ngang / chưa rõ',
  banner: state === 'nghich' ? 'VN-Index dưới MA50 hơn 1% và MA20 đang dốc xuống (số liệu tới phiên 27/11).'
    : state === 'thuan' ? 'VN-Index trên MA50 hơn 1% và MA20 đang dốc lên (số liệu tới phiên 27/11).'
    : 'VN-Index đi ngang / chưa rõ: đóng cửa 1.653,9 (số liệu tới phiên 27/11).',
  rule: 'Nghịch = đóng cửa dưới MA50 hơn 1% và MA20 đang dốc xuống. đóng cửa 1.653,9, MA50 1.700.',
  close: 1653.9, sma20: 1670.5, sma50: 1700, sma20Prev5: 1680, vsSma50Pct: -2.71, return20Pct: -3.4, drawdownFrom50HighPct: -8.25, ...over,
});

const result = (over: Partial<ScreenerResult> = {}): ScreenerResult => ({
  status: 'ok', stale: false, asOf: '2026-11-28T12:00:00+00:00', hoseListsStale: false, universeCount: 1800,
  passed: [row('VCB', { flags: ['Mạnh khi thị trường nghịch: RS3T 75/99', 'Ngược ngành: RS3T 75/99, trung vị ngành 30, trung vị toàn thị trường 50'], sectorMedianRs3m: 30, sectorN: 20 }),
    row('BSR', { sector: '0001', sectorName: null, sectorMedianRs3m: null, sectorN: 4 }), row('OLD', { sectorMedianRs3m: undefined, sectorN: undefined })],
  unverifiedHose: [], excludedCounts: {}, sectorCounts: { '8301': { name: 'Ngân hàng', passed: 1, excluded: 0 } }, tradeoffCount: 0, notes: [], disclaimer: 'x',
  marketContext: market('nghich'),
  sectors: {
    populationN: 900, populationMissingTrend: 12, populationMedianRs3m: 50.5, minSectorN: 15, note: 'n',
    sectors: [
      { code: '0001', name: null, n: 4, missingTrend: 0, medianRs3m: null, conclusive: false },
      { code: '8301', name: 'Ngân hàng', n: 20, missingTrend: 2, medianRs3m: 30, conclusive: true },
    ],
  },
  ...over,
});

describe('ScreenerComponent: bối cảnh VN-Index và sức mạnh nhóm ngành', () => {
  let fixture: ComponentFixture<ScreenerComponent>;

  function render(res: ScreenerResult) {
    const svc = jasmine.createSpyObj<MarketDataService>('MarketDataService', ['getScreener']);
    svc.getScreener.and.returnValue(of(res));
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      imports: [ScreenerComponent],
      providers: [provideRouter([]), { provide: MarketDataService, useValue: svc }, { provide: WatchlistService, useValue: { getAll: () => of([]) } }],
    });
    fixture = TestBed.createComponent(ScreenerComponent);
    fixture.detectChanges();
  }

  const q = (id: string) => fixture.nativeElement.querySelector(`[data-testid="${id}"]`) as HTMLElement | null;
  const qa = (id: string) => Array.from(fixture.nativeElement.querySelectorAll(`[data-testid="${id}"]`)) as HTMLElement[];
  const flat = (e: Element | null) => (e?.textContent ?? '').replace(/\s+/g, ' ').trim();

  // ---------------- biểu ngữ

  it('shows the adverse banner with its label, the rule text and the metrics in Vietnamese number style', () => {
    render(result());

    expect(flat(q('screener-market-label'))).toBe('Thị trường nghịch');
    expect(flat(q('screener-market-banner'))).toBe('VN-Index dưới MA50 hơn 1% và MA20 đang dốc xuống (số liệu tới phiên 27/11).');
    expect(flat(q('screener-market-metrics'))).toBe('VN-Index 1.653,9 điểm · so MA50 -2,71% · 20 phiên -3,4% · cách đỉnh 50 phiên -8,25%');
    expect(flat(q('screener-market-rule'))).toContain('Nghịch = đóng cửa dưới MA50 hơn 1%');
    expect(q('screener-market')!.className).toContain('bg-red-50');
  });

  it('colours the favourable banner green and the sideways banner neutral', () => {
    render(result({ marketContext: market('thuan') }));
    expect(q('screener-market')!.className).toContain('bg-green-50');
    expect(flat(q('screener-market-label'))).toBe('Thị trường thuận');

    render(result({ marketContext: market('sideways') }));
    expect(q('screener-market')!.className).toContain('bg-gray-50');
    expect(flat(q('screener-market-label'))).toBe('Đi ngang / chưa rõ');
  });

  it('says "Chưa có dữ liệu VN-Index" and never a favourable state when the context is unavailable', () => {
    render(result({ marketContext: { available: false, unavailableReason: 'Chưa có dữ liệu VN-Index', unavailableCode: 'scale-out-of-range' } }));

    expect(flat(q('screener-market-unavailable'))).toBe('Chưa có dữ liệu VN-Index');
    expect(q('screener-market-label')).toBeNull();
    expect(q('screener-market-metrics')).toBeNull();
    expect(flat(q('screener-market'))).not.toContain('thuận');
    expect(q('screener-market')!.className).toContain('bg-gray-50');
    expect(qa('screener-symbol').length).withContext('danh sách không bị ảnh hưởng').toBe(3);
  });

  it('falls back to the fixed wording when an unavailable context carries no reason text', () => {
    render(result({ marketContext: { available: false } }));

    expect(flat(q('screener-market-unavailable'))).toBe('Chưa có dữ liệu VN-Index');
  });

  it('shows no banner at all for an old backend that sends no context, and does not break the list', () => {
    render(result({ marketContext: undefined, sectors: undefined }));

    expect(q('screener-market')).toBeNull();
    expect(q('screener-sector-strength-table')).toBeNull();
    expect(qa('screener-symbol').length).toBe(3);
  });

  it('omits a metric that is missing instead of printing zero', () => {
    render(result({ marketContext: market('nghich', { return20Pct: null, drawdownFrom50HighPct: undefined }) }));

    expect(flat(q('screener-market-metrics'))).toBe('VN-Index 1.653,9 điểm · so MA50 -2,71%');
  });

  it('the banner gives no instruction and no forecast', () => {
    render(result());

    const text = flat(q('screener-market')).toLowerCase();
    for (const bad of ['nên mua', 'nên bán', 'sẽ tăng', 'sẽ giảm', 'khuyến nghị']) expect(text).not.toContain(bad);
  });

  // ---------------- bảng ngành

  it('lists each sector with its sample size and median, an inconclusive one as "ít mã, không kết luận", ordered as the server sent', () => {
    render(result());

    const rows = qa('screener-sector-strength-row').map(tr => Array.from(tr.querySelectorAll('td')).map(flat).join(' '));
    expect(rows).toEqual([
      '(0001) 4 ít mã, không kết luận',
      'Ngân hàng (8301) 20 (+2 thiếu) P30',
    ]);
    expect(flat(q('screener-sector-population'))).toContain('Trung vị toàn thị trường: P50,5 (900 mã');
    expect(flat(q('screener-sector-population'))).toContain('không xếp hạng các ngành');
  });

  it('the population header states how many symbols lack a trend rank, from the payload and never a fixed zero', () => {
    render(result({ sectors: { populationN: 900, populationMissingTrend: 37, populationMedianRs3m: 50.5, minSectorN: 15, note: 'n', sectors: [] } }));

    expect(flat(q('screener-sector-population'))).toContain('thiếu xu hướng: 37)');
  });

  it('shows each row the sector median beside its sector, "ít mã" for a small sector, and nothing for an old payload', () => {
    render(result());

    const cells = qa('screener-sector').map(flat);
    expect(cells[0]).toBe('Ngân hàng (8301) Trung vị ngành P30');
    expect(cells[1]).toBe('(0001) ít mã, không kết luận (4 mã)');
    expect(cells[2]).toBe('Ngân hàng (8301)');
  });

  it('prints the two context flags with their numbers', () => {
    render(result());

    const flags = qa('screener-flag').map(flat);
    expect(flags).toContain('Mạnh khi thị trường nghịch: RS3T 75/99');
    expect(flags).toContain('Ngược ngành: RS3T 75/99, trung vị ngành 30, trung vị toàn thị trường 50');
  });

  it('keeps the disclaimer sentence about context and rules', () => {
    render(result());

    expect(flat(q('screener-disclaimer'))).toContain('Bối cảnh và cờ bối cảnh dựa trên quy tắc cố định và xếp hạng tương đối, không phải dự báo.');
  });

  // ---------------- hàm thuần

  it('formats numbers Vietnamese style and signs percentages', () => {
    expect(vnNumber(1653.9, 1)).toBe('1.653,9');
    expect(vnNumber(50.5, 1)).toBe('50,5');
    expect(signedPercent(2.37)).toBe('+2,37%');
    expect(signedPercent(-8.25)).toBe('-8,25%');
    expect(signedPercent(0)).toBe('0%');
  });

  it('sectorStrengthText: nothing without context, the median when known, "ít mã" otherwise', () => {
    expect(sectorStrengthText(undefined, undefined)).toBeNull();
    expect(sectorStrengthText(55, 20)).toBe('Trung vị ngành P55');
    expect(sectorStrengthText(null, 4)).toBe('ít mã, không kết luận (4 mã)');
  });

  // ---------------- khung hẹp và độ tương phản AA ở cả hai chế độ

  describe('layout and contrast in a real frame', () => {
    let frame: HTMLIFrameElement;

    async function renderIn(width: number, dark: boolean, res: ScreenerResult): Promise<Document> {
      render(res);
      frame = document.createElement('iframe');
      frame.style.cssText = `position:absolute;left:-10000px;top:0;width:${width}px;height:1400px;border:0`;
      document.body.appendChild(frame);
      const doc = frame.contentDocument!;
      doc.open();
      doc.write('<!doctype html><html><head></head><body></body></html>');
      doc.close();
      const loads: Promise<void>[] = [];
      document.head.querySelectorAll('style, link[rel="stylesheet"]').forEach(node => {
        const copy = node.cloneNode(true) as HTMLElement;
        if (copy.tagName === 'LINK') loads.push(new Promise(r => { copy.addEventListener('load', () => r()); copy.addEventListener('error', () => r()); }));
        doc.head.appendChild(copy);
      });
      await Promise.all(loads);
      if (dark) doc.documentElement.classList.add('dark');
      // Bảng màu tối nằm trong tệp CSS tải bất đồng bộ: đợi biến --dm-page có giá trị rồi mới đo (nếu không, đo chạy trước khi stylesheet áp xong).
      for (let i = 0; i < 100 && !getComputedStyle(doc.documentElement).getPropertyValue('--dm-page').trim() && dark; i++) await new Promise(r => setTimeout(r, 20));
      doc.body.appendChild(fixture.nativeElement);
      fixture.detectChanges();
      return doc;
    }

    afterEach(() => { fixture?.destroy(); frame?.remove(); });

    const channels = (css: string): [number, number, number, number] => {
      const m = css.match(/^rgba?\(\s*([\d.]+)[,\s]+([\d.]+)[,\s]+([\d.]+)(?:\s*[,/]\s*([\d.]+%?))?\s*\)$/);
      if (!m) throw new Error(`Không đọc được màu: ${css}`);
      const a = m[4] === undefined ? 1 : m[4].endsWith('%') ? parseFloat(m[4]) / 100 : parseFloat(m[4]);
      return [Math.round(+m[1]), Math.round(+m[2]), Math.round(+m[3]), a];
    };

    const background = (node: Element, base: string): string => {
      const layers: [number, number, number, number][] = [];
      for (let e: Element | null = node; e; e = e.parentElement) {
        const bg = channels(getComputedStyle(e).backgroundColor);
        if (bg[3] > 0) layers.push(bg);
      }
      let out = base;
      for (const [r, g, b, a] of layers.reverse()) out = blendOver([r, g, b] as Rgb, a, out);
      return out;
    };

    it('at 400px the banner and the 11-row sector table fit without sideways scrolling of the page', async () => {
      const many = Array.from({ length: 11 }, (_, i) => ({ code: String(1000 + i * 1000), name: 'Hàng & Dịch vụ Công nghiệp', n: 30, missingTrend: 3, medianRs3m: 52.5, conclusive: true }));
      const doc = await renderIn(400, false, result({ sectors: { populationN: 900, populationMissingTrend: 12, populationMedianRs3m: 50, minSectorN: 15, note: 'n', sectors: many } }));

      expect(doc.documentElement.scrollWidth).withContext('trang không cuộn ngang').toBeLessThanOrEqual(doc.documentElement.clientWidth);
      const box = doc.querySelector('[data-testid="screener-market"]') as HTMLElement;
      expect(box.getBoundingClientRect().width).toBeLessThanOrEqual(400);
      expect(doc.querySelectorAll('[data-testid="screener-sector-strength-row"]').length).toBe(11);
      expect(doc.querySelector('[data-testid="screener-sector-strength-rows"]')!.closest('.overflow-x-auto')).withContext('bảng nằm trong khung cuộn ngang của riêng nó').not.toBeNull();
    });

    for (const dark of [false, true]) {
      for (const state of ['thuan', 'nghich', 'sideways'] as const) {
        it(`the ${state} banner, the sector table and the row strength text read at 4.5:1 or more in the ${dark ? 'dark' : 'light'} theme`, async () => {
          const doc = await renderIn(1000, dark, result({ marketContext: market(state) }));
          const page = dark ? getComputedStyle(doc.documentElement).getPropertyValue('--dm-page').trim() : '#ffffff';
          expect(page).withContext('nền trang').toMatch(/^#[0-9a-f]{6}$/i);
          (doc.querySelector('[data-testid="screener-market"] details') as HTMLDetailsElement).open = true;

          const targets: Element[] = [
            ...Array.from(doc.querySelectorAll('[data-testid="screener-market"] span, [data-testid="screener-market"] p')),
            ...Array.from(doc.querySelectorAll('[data-testid="screener-sector-strength-table"] h3, [data-testid="screener-sector-population"], [data-testid="screener-sector-strength-row"] td')),
            ...Array.from(doc.querySelectorAll('[data-testid="screener-sector-strength"]')),
          ];
          expect(targets.length).toBeGreaterThanOrEqual(8);
          const failures: string[] = [];
          for (const node of targets) {
            const bg = background(node, page);
            const [r, g, b, a] = channels(getComputedStyle(node).color);
            const fg = blendOver([r, g, b] as Rgb, a, bg);
            const ratio = contrastRatio(fg, bg);
            if (ratio < 4.5) failures.push(`${(node.textContent ?? '').trim().slice(0, 40)} ${fg} trên ${bg} = ${ratio.toFixed(2)}`);
          }
          expect(failures).withContext(failures.join('\n')).toEqual([]);
        });
      }
    }
  });
});
