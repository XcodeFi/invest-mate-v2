import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { ScreenerComponent } from './screener.component';
import { MarketDataService, ScreenerPassedRow, ScreenerResult } from '../../core/services/market-data.service';
import { WatchlistService } from '../../core/services/watchlist.service';
import { blendOver, contrastRatio, Rgb } from '../../shared/theme/contrast';

const row = (symbol: string, sector: string | null, sectorName: string | null): ScreenerPassedRow => ({
  symbol, floor: 'HOSE', sector, sectorName, adtvBn: 12.5, marketCapBn: 20000, priceVnd: 50000, roe: 18, pe: 12, rs3m: 70, reasons: [], flags: [], notes: [],
} as ScreenerPassedRow);

const RESULT: ScreenerResult = {
  status: 'ok', stale: false, asOf: '2026-11-28T12:00:00+00:00', hoseListsStale: false, universeCount: 10,
  passed: [row('VCB', '8301', 'Ngân hàng'), row('ACV', '2700', 'Hàng & Dịch vụ Công nghiệp'), row('BSR', '0001', null)],
  unverifiedHose: [], excludedCounts: {}, tradeoffCount: 0, notes: [], disclaimer: 'x',
  sectorCounts: { '8301': { name: 'Ngân hàng', passed: 1, excluded: 0 }, '2700': { name: 'Hàng & Dịch vụ Công nghiệp', passed: 1, excluded: 2 }, '0001': { name: null, passed: 1, excluded: 0 } },
} as unknown as ScreenerResult;

/** Bảng ngành trên khung hẹp và độ tương phản AA của nhãn ngành, đo trong iframe có đủ style thật của trang (cả sáng và tối). */
describe('ScreenerComponent: cột Ngành (mã ICB)', () => {
  let fixture: ComponentFixture<ScreenerComponent>;
  let frame: HTMLIFrameElement;

  async function renderAt(width: number, dark = false): Promise<Document> {
    const market = jasmine.createSpyObj<MarketDataService>('MarketDataService', ['getScreener']);
    market.getScreener.and.returnValue(of(RESULT));
    TestBed.configureTestingModule({
      imports: [ScreenerComponent],
      providers: [provideRouter([]), { provide: MarketDataService, useValue: market }, { provide: WatchlistService, useValue: { getAll: () => of([]) } }],
    });
    fixture = TestBed.createComponent(ScreenerComponent);
    fixture.detectChanges();

    frame = document.createElement('iframe');
    frame.style.cssText = `position:absolute;left:-10000px;top:0;width:${width}px;height:1200px;border:0`;
    document.body.appendChild(frame);
    const doc = frame.contentDocument!;
    doc.open();
    doc.write('<!doctype html><html><head></head><body></body></html>');
    doc.close();
    const loads: Promise<void>[] = [];
    document.head.querySelectorAll('style, link[rel="stylesheet"]').forEach(node => {
      const copy = node.cloneNode(true) as HTMLElement;
      if (copy.tagName === 'LINK') loads.push(new Promise(res => { copy.addEventListener('load', () => res()); copy.addEventListener('error', () => res()); }));
      doc.head.appendChild(copy);
    });
    await Promise.all(loads);
    if (dark) doc.documentElement.classList.add('dark');
    doc.body.appendChild(fixture.nativeElement);
    fixture.detectChanges();
    return doc;
  }

  afterEach(() => { fixture?.destroy(); frame?.remove(); });

  const cells = (doc: Document) => Array.from(doc.querySelectorAll('[data-testid="screener-sector"]')) as HTMLElement[];

  it('at 400px a long industry label wraps inside its cell and the page does not scroll sideways', async () => {
    const doc = await renderAt(400);

    const longCell = cells(doc).find(c => (c.textContent ?? '').includes('Hàng & Dịch vụ Công nghiệp (2700)'))!;
    const shortCell = cells(doc).find(c => (c.textContent ?? '').includes('(0001)'))!;
    expect(longCell.getBoundingClientRect().width).withContext('ô không nở theo nhãn').toBeLessThanOrEqual(11 * 16 + 12);
    expect(longCell.getBoundingClientRect().height).withContext('nhãn dài xuống ít nhất hai dòng').toBeGreaterThan(shortCell.getBoundingClientRect().height + 8);
    expect(doc.documentElement.scrollWidth).withContext('trang không cuộn ngang').toBeLessThanOrEqual(doc.documentElement.clientWidth);
  });

  it('at 400px the header "Ngành (mã ICB)" may wrap onto two lines without breaking the row of headers', async () => {
    const doc = await renderAt(400);

    const th = Array.from(doc.querySelectorAll('[data-testid="screener-th"]')).find(h => (h.textContent ?? '').includes('Ngành (mã ICB)')) as HTMLElement;
    const lineHeight = parseFloat(getComputedStyle(th).lineHeight);
    const range = doc.createRange();
    range.selectNodeContents(th);   // chiều cao của CHỮ (hàng tiêu đề cao theo cột dài nhất nên không đo ô)
    expect(range.getBoundingClientRect().height).withContext('chữ của tiêu đề không quá hai dòng').toBeLessThanOrEqual(lineHeight * 2 + 2);
    expect(doc.documentElement.scrollWidth).toBeLessThanOrEqual(doc.documentElement.clientWidth);
  });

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

  for (const dark of [false, true]) {
    it(`the sector header, cells and breakdown read at 4.5:1 or more in the ${dark ? 'dark' : 'light'} theme`, async () => {
      const doc = await renderAt(1000, dark);
      const page = dark ? getComputedStyle(doc.documentElement).getPropertyValue('--dm-page').trim() : '#ffffff';
      expect(page).withContext('nền trang').toMatch(/^#[0-9a-f]{6}$/i);
      (doc.querySelector('[data-testid="screener-sectors"]') as HTMLDetailsElement).open = true;

      const targets: Element[] = [
        ...cells(doc),
        ...Array.from(doc.querySelectorAll('[data-testid="screener-sector-count"]')),
        ...Array.from(doc.querySelectorAll('[data-testid="screener-th"]')).filter(h => (h.textContent ?? '').includes('Ngành')),
      ];
      expect(targets.length).toBeGreaterThanOrEqual(7);
      const failures: string[] = [];
      for (const node of targets) {
        const bg = background(node, page);
        const [r, g, b, a] = channels(getComputedStyle(node).color);
        const fg = blendOver([r, g, b] as Rgb, a, bg);
        const ratio = contrastRatio(fg, bg);
        if (ratio < 4.5) failures.push(`${(node.textContent ?? '').trim()} ${fg} trên ${bg} = ${ratio.toFixed(2)}`);
      }
      expect(failures).withContext(failures.join('\n')).toEqual([]);
    });
  }
});
