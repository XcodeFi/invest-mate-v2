import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { ScreenerComponent } from './screener.component';
import { MarketContext, MarketDataService, ScreenerPassedRow, ScreenerQuery, ScreenerResult } from '../../core/services/market-data.service';
import { WatchlistService } from '../../core/services/watchlist.service';
import { peMedianText } from './screener-sector';
import { blendOver, contrastRatio, Rgb } from '../../shared/theme/contrast';

const NOTE = 'Rẻ có thể rẻ hơn nữa. Đây là danh sách theo dõi, không phải tín hiệu mua.';

const row = (symbol: string, over: Partial<ScreenerPassedRow> = {}): ScreenerPassedRow => ({
  symbol, floor: 'HOSE', sector: '1000', sectorName: 'Nguyên vật liệu', adtvBn: 12.5, marketCapBn: 20000, priceVnd: 50000, roe: 18, pe: 8, rs3m: 30,
  reasons: [], flags: [], notes: [], ...over,
});

const market = (state: 'thuan' | 'nghich' | 'sideways'): MarketContext => ({
  available: true, state, sessions: 744, asOf: '2026-11-27T00:00:00',
  stateLabel: state === 'thuan' ? 'Thị trường thuận' : state === 'nghich' ? 'Thị trường nghịch' : 'Đi ngang / chưa rõ',
  banner: 'VN-Index (số liệu tới phiên 27/11).', rule: 'quy tắc', close: 1653.9, sma20: 1670.5, sma50: 1700, sma20Prev5: 1680, vsSma50Pct: -2.71, return20Pct: -3.4, drawdownFrom50HighPct: -8.25,
});

const base = (over: Partial<ScreenerResult> = {}): ScreenerResult => ({
  status: 'ok', stale: false, asOf: '2026-11-28T12:00:00+00:00', hoseListsStale: false, universeCount: 1800, passed: [row('AAA')],
  unverifiedHose: [], excludedCounts: {}, sectorCounts: {}, tradeoffCount: 2, notes: [], disclaimer: 'x', marketContext: market('nghich'), ...over,
});

const presetResult = (over: Partial<ScreenerResult> = {}): ScreenerResult => base({
  preset: 'downturn-value', presetNote: NOTE, tradeoffCount: null,
  passed: [row('AAA', { sectorMedianPe: 12, sectorPeN: 40 }), row('BBB', { pe: 9, sectorMedianPe: 12, sectorPeN: 40 })],
  notes: ['Chế độ này bỏ tầng xu hướng nên không tính số mã "loại vì định giá/chất lượng nhưng xu hướng tốt".'],
  ...over,
});

describe('ScreenerComponent: chế độ "Thị trường giảm: săn hàng chất lượng giá rẻ"', () => {
  let fixture: ComponentFixture<ScreenerComponent>;
  let svc: jasmine.SpyObj<MarketDataService>;

  function render(res: ScreenerResult, next?: ScreenerResult) {
    svc = jasmine.createSpyObj<MarketDataService>('MarketDataService', ['getScreener']);
    svc.getScreener.and.callFake((q: ScreenerQuery) => of(q.preset === 'downturn-value' ? (next ?? presetResult()) : res));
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
  const click = (id: string) => { q(id)!.click(); fixture.detectChanges(); };
  const lastQuery = () => svc.getScreener.calls.mostRecent().args[0];

  // ---------------- có sẵn bất cứ lúc nào, mặc định không dùng

  it('offers the preset at any time but does not use it by default', () => {
    render(base({ marketContext: market('thuan') }));

    expect(q('screener-preset-downturn')).not.toBeNull();
    expect(flat(q('screener-preset-downturn'))).toContain('Thị trường giảm');
    expect(svc.getScreener.calls.first().args[0].preset).toBeUndefined();
    expect(q('screener-preset-note')).toBeNull();
  });

  it('clicking the preset asks the server for the preset and nothing else about trend is changed in the query', () => {
    render(base());

    click('screener-preset-downturn');

    expect(lastQuery().preset).toBe('downturn-value');
    expect(lastQuery().minRs3m).toBe(50, 'ngưỡng RS3T không bị sửa, máy chủ bỏ tầng bằng cờ riêng');
  });

  it('the pinned copy, the preset label and the way back to the default criteria are shown while the preset is on', () => {
    render(base());
    click('screener-preset-downturn');

    expect(flat(q('screener-preset-note'))).toBe(NOTE);
    expect(q('screener-preset-default')).not.toBeNull();
    expect(flat(q('screener-preset-active'))).toContain('P/E thấp hơn trung vị ngành');
  });

  it('going back to the default criteria stops sending the preset', () => {
    render(base());
    click('screener-preset-downturn');

    click('screener-preset-default');

    expect(lastQuery().preset).toBeUndefined();
    expect(q('screener-preset-note')).toBeNull();
  });

  // ---------------- biểu ngữ: gợi ý khi nghịch, đường về khi đang dùng

  it('the banner suggests the preset only when the market is adverse', () => {
    render(base({ marketContext: market('nghich') }));
    expect(flat(q('screener-market-preset-link'))).toBe('Xem chế độ: chất lượng, P/E thấp hơn trung vị ngành');

    render(base({ marketContext: market('thuan') }));
    expect(q('screener-market-preset-link')).toBeNull();

    render(base({ marketContext: market('sideways') }));
    expect(q('screener-market-preset-link')).toBeNull();
  });

  it('the banner link applies the preset', () => {
    render(base());

    click('screener-market-preset-link');

    expect(lastQuery().preset).toBe('downturn-value');
  });

  it('with the preset on the banner links back to the default criteria whatever the market state', () => {
    for (const state of ['thuan', 'nghich', 'sideways'] as const) {
      render(base({ marketContext: market(state) }), presetResult({ marketContext: market(state) }));
      click('screener-preset-downturn');

      expect(q('screener-market-default-link')).withContext(state).not.toBeNull();
      expect(q('screener-market-preset-link')).withContext(state).toBeNull();
    }
  });

  it('no banner link at all when VN-Index data is unavailable (the preset button is still there)', () => {
    render(base({ marketContext: { available: false, unavailableReason: 'Chưa có dữ liệu VN-Index', unavailableCode: 'no-data' } as MarketContext }));

    expect(q('screener-market-preset-link')).toBeNull();
    expect(q('screener-preset-downturn')).not.toBeNull();
  });

  // ---------------- từng dòng

  it('each row shows its P/E against the sector median with the sample size', () => {
    render(base());
    click('screener-preset-downturn');

    expect(qa('screener-pe-median').map(flat)).toEqual(['Trung vị P/E ngành 12 (40 mã)', 'Trung vị P/E ngành 12 (40 mã)']);
  });

  it('the default list shows no P/E-median line and no plan link', () => {
    render(base({ passed: [row('AAA')] }));

    expect(q('screener-pe-median')).toBeNull();
    expect(q('screener-plan-link')).toBeNull();
  });

  it('every preset row links to the plan flow for its own symbol', () => {
    render(base());
    click('screener-preset-downturn');

    const links = qa('screener-plan-link') as HTMLAnchorElement[];
    expect(links.map(a => a.getAttribute('href'))).toEqual(['/trade-plan?symbol=AAA', '/trade-plan?symbol=BBB']);
    expect(links.every(a => flat(a) === 'Lập kế hoạch')).toBeTrue();
  });

  it('the trend input is shown as ignored while the preset is on and live again after leaving it', async () => {
    render(base());
    const input = () => q('screener-min-rs3m') as HTMLInputElement;
    await fixture.whenStable();      // ngModel áp [disabled] bất đồng bộ (một microtask)
    expect(input().disabled).toBeFalse();

    click('screener-preset-downturn');
    await fixture.whenStable();
    expect(input().disabled).toBeTrue();
    expect(flat(q('screener-trend-skipped'))).toContain('bỏ qua');

    click('screener-preset-default');
    await fixture.whenStable();
    expect(input().disabled).toBeFalse();
    expect(q('screener-trend-skipped')).toBeNull();
  });

  // ---------------- tradeoff vắng mặt, không phải 0

  it('a missing tradeoff count shows no tradeoff sentence and does not break the page', () => {
    render(base(), presetResult({ tradeoffCount: undefined }));
    click('screener-preset-downturn');

    expect(q('screener-tradeoff')).toBeNull();
    expect(q('screener-asof')).not.toBeNull();
  });

  it('the default mode still shows the tradeoff sentence when the count is positive', () => {
    render(base({ tradeoffCount: 3 }));

    expect(flat(q('screener-tradeoff'))).toContain('3 mã bị loại vì định giá');
  });

  it('peMedianText: nothing without a median, the median and sample size otherwise', () => {
    expect(peMedianText(null, null)).toBeNull();
    expect(peMedianText(undefined, 40)).toBeNull();
    expect(peMedianText(12.5, 16)).toBe('Trung vị P/E ngành 12,5 (16 mã)');
  });

  // ---------------- khung hẹp 400px

  it('at 400px the preset block and the rows do not scroll the page sideways', () => {
    render(base());
    click('screener-preset-downturn');
    const host = fixture.nativeElement as HTMLElement;
    host.style.display = 'block';
    host.style.width = '400px';
    host.style.boxSizing = 'border-box';
    document.body.appendChild(host);
    fixture.detectChanges();

    const block = q('screener-preset-active')!;
    expect(block.getBoundingClientRect().width).toBeLessThanOrEqual(400);
    expect(block.scrollWidth).toBeLessThanOrEqual(block.clientWidth + 1);
    const note = q('screener-preset-note')!;
    expect(note.scrollWidth).toBeLessThanOrEqual(note.clientWidth + 1);
    host.remove();
  });
  // ---------------- độ tương phản AA ở cả hai chế độ, trong khung thật

  describe('contrast in a real frame', () => {
    let frame: HTMLIFrameElement;

    async function renderIn(width: number, dark: boolean): Promise<Document> {
      render(base());
      click('screener-preset-downturn');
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
      for (let i = 0; i < 100 && dark && !getComputedStyle(doc.documentElement).getPropertyValue('--dm-page').trim(); i++) await new Promise(r => setTimeout(r, 20));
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

    for (const dark of [false, true]) {
      it(`the preset block, the P/E-median line and the plan link read at 4.5:1 or more in the ${dark ? 'dark' : 'light'} theme`, async () => {
        const doc = await renderIn(1000, dark);
        const page = dark ? getComputedStyle(doc.documentElement).getPropertyValue('--dm-page').trim() : '#ffffff';
        expect(page).withContext('nền trang').toMatch(/^#[0-9a-f]{6}$/i);

        const targets = Array.from(doc.querySelectorAll(
          '[data-testid="screener-preset-block"] span, [data-testid="screener-preset-block"] p, [data-testid="screener-preset-block"] button, [data-testid="screener-pe-median"], [data-testid="screener-plan-link"], [data-testid="screener-market-default-link"]'));
        expect(targets.length).toBeGreaterThanOrEqual(7);
        const failures: string[] = [];
        for (const node of targets) {
          const bg = background(node, page);
          const [r, g, b, a] = channels(getComputedStyle(node).color);
          const fg = blendOver([r, g, b] as Rgb, a, bg);
          const ratio = contrastRatio(fg, bg);
          if (ratio < 4.5) failures.push(`${(node.textContent ?? '').trim().slice(0, 40)} ${fg} trên ${bg} = ${ratio.toFixed(2)}`);
        }
        expect(failures).withContext(failures.join(' | ')).toEqual([]);
      });
    }
  });
});
