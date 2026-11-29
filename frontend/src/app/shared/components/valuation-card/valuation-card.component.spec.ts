import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, Subject, throwError } from 'rxjs';
import { HttpErrorResponse } from '@angular/common/http';
import { MarketDataService, ValuationPicture } from '../../../core/services/market-data.service';
import { ValuationCardComponent } from './valuation-card.component';
import { INDUSTRY_NOTE } from '../../valuation/valuation-text';

const ok = { status: 'ok', huge: false };
const PICTURE: ValuationPicture = {
  symbol: 'FPT',
  industry: {
    group: '9000', groupSize: 30, isFinance: false, hasGroup: true, capRank: 1,
    metrics: [
      { key: 'pe4q', value: 8.14, peerCount: 18, comparable: true, median: 12.3, p25: 8, p75: 20, percentile: 20, vsMedianPct: -33.8 },
      { key: 'pb4q', value: 1.96, peerCount: 23, comparable: true, median: 1.5, p25: 1, p75: 2.5, percentile: 61, vsMedianPct: 30.7 },
      { key: 'roe', value: 26.47, peerCount: 27, comparable: true, median: 14, p25: 8, p75: 20, percentile: 90, vsMedianPct: 89 },
      { key: 'marketCap', value: 150000, peerCount: 30, comparable: true, median: 3000, p25: 800, p75: 9000, percentile: 98, vsMedianPct: 4900 }
    ]
  },
  growth: {
    latestQuarter: 'Q2/2026',
    netProfitQuarterYoY: { ...ok, current: 2570, base: 2200, changePct: 16.8, absChange: 370 },
    netProfitFourQuarters: { ...ok, current: 10000, base: 8000, changePct: 25, absChange: 2000 },
    revenueQuarterYoY: { status: 'unavailable', huge: false },
    revenueFourQuarters: { status: 'base_not_positive', huge: false, current: 10, base: -5, absChange: 15 }
  },
  facts: [], summary: 'P/E 4 quý ở P20 nhóm ngành cấp 1 (n=18) · P/B ở P61 nhóm ngành cấp 1 (n=23) · LNST 4 quý +25% so với 4 quý trước',
  incomeDataThrough: 'Q2/2026', notes: ['So sánh thô theo nhóm ngành cấp 1; chưa có ngành chi tiết.']
};

describe('ValuationCardComponent', () => {
  let fixture: ComponentFixture<ValuationCardComponent>;
  let svc: jasmine.SpyObj<MarketDataService>;
  const el = () => fixture.nativeElement as HTMLElement;
  const q = (id: string) => el().querySelector(`[data-testid="${id}"]`) as HTMLElement | null;
  const all = (id: string) => Array.from(el().querySelectorAll(`[data-testid="${id}"]`)) as HTMLElement[];

  function setup(autoLoad = false, ret = of(PICTURE)) {
    svc = jasmine.createSpyObj('MarketDataService', ['getValuationPicture']);
    svc.getValuationPicture.and.returnValue(ret);
    TestBed.configureTestingModule({ imports: [ValuationCardComponent], providers: [{ provide: MarketDataService, useValue: svc }] });
    fixture = TestBed.createComponent(ValuationCardComponent);
    fixture.componentRef.setInput('autoLoad', autoLoad);
    fixture.componentRef.setInput('symbol', 'FPT');
    fixture.detectChanges();
  }
  afterEach(() => fixture?.destroy());

  it('does not call the backend until the user asks (collapsed by default)', () => {
    setup(false);

    expect(svc.getValuationPicture).not.toHaveBeenCalled();
    expect(q('val-load')).not.toBeNull();
    expect(q('val-note')!.textContent).toContain('So sánh thô theo nhóm ngành cấp 1; chưa có ngành chi tiết.');
  });

  it('loads exactly one symbol when the button is pressed', () => {
    setup(false);

    q('val-load')!.click();
    fixture.detectChanges();

    expect(svc.getValuationPicture).toHaveBeenCalledOnceWith('FPT');
    expect(q('val-summary')!.textContent).toContain('P/E 4 quý ở P20');
  });

  it('autoLoad fetches once on open', () => {
    setup(true);

    expect(svc.getValuationPicture).toHaveBeenCalledOnceWith('FPT');
  });

  it('shows the four metrics with median, P25–P75 and the position tag with n', () => {
    setup(true);

    const rows = all('val-metric-row');
    expect(rows.map(r => r.getAttribute('data-key'))).toEqual(['pe4q', 'pb4q', 'roe', 'marketCap']);
    expect(rows[0].textContent).toContain('P/E 4 quý');
    expect(rows[0].textContent).toContain('8,14');
    expect(rows[0].textContent).toContain('12,3');
    expect(rows[0].textContent).toContain('8 – 20');
    expect(all('val-metric-tag')[0].textContent).toContain('P20 (n=18)');
    expect(all('val-metric-tag')[0].textContent).toContain('thấp hơn');
    expect(all('val-metric-tag')[3].textContent).toContain('lớn thứ 1/30 trong nhóm ngành');
  });

  it('names the group by its code (and by name when given) and says how many stocks it has', () => {
    setup(true);
    expect(q('val-group')!.textContent).toContain('mã 9000');
    expect(q('val-group')!.textContent).toContain('30 mã');

    fixture.componentRef.setInput('groupName', 'Công nghệ');
    fixture.detectChanges();
    expect(q('val-group')!.textContent).toContain('(Công nghệ)');
  });

  it('shows growth with the data quarter, a no-data line and a non-comparable base without a percentage', () => {
    setup(true);

    const rows = all('val-growth-row');
    expect(rows[0].textContent).toContain('Q2/2026');
    expect(rows[0].textContent).toContain('+16,8%');
    expect(rows[2].textContent).toContain('chưa có dữ liệu để so');
    expect(rows[3].textContent).toContain('không so được');
    expect(rows[3].textContent).not.toContain('%');
    expect(el().textContent).toContain('đến Q2/2026');
  });

  it('labels the revenue line with the name the source gave (bank: Tổng doanh thu), never plain "Doanh thu"', () => {
    setup(true, of({ ...PICTURE, revenueLabel: 'Tổng doanh thu' }));

    const rows = all('val-growth-row');
    expect(rows[2].textContent).toContain('Tổng doanh thu Q2/2026');
    expect(rows[3].textContent).toContain('Tổng doanh thu 4 quý');
    expect(rows.map(r => r.textContent).join(' ')).not.toMatch(/(^|\s)Doanh thu\s/);
  });

  it('without a label from the server the revenue line falls back to the neutral word', () => {
    setup(true);

    expect(all('val-growth-row')[2].textContent).toContain('Doanh thu Q2/2026');
  });

  it('a missing value is a dash, never zero', () => {
    const noPe = { ...PICTURE, industry: { ...PICTURE.industry, metrics: [{ key: 'pe4q', value: null, peerCount: 18, comparable: false, reason: 'no_value' }] } };
    setup(true, of(noPe as ValuationPicture));

    const row = all('val-metric-row')[0];
    expect(row.textContent).toContain('—');
    expect(row.textContent).toContain('chưa có dữ liệu');
    expect(row.textContent).not.toMatch(/\b0\b/);
  });

  it('a symbol without a group says so', () => {
    setup(true, of({ ...PICTURE, industry: { groupSize: 0, isFinance: false, hasGroup: false, metrics: [] } }));

    expect(q('val-nogroup')).not.toBeNull();
    expect(q('val-metrics')).toBeNull();
  });

  it('finance groups get the P/B-first note', () => {
    setup(true, of({ ...PICTURE, industry: { ...PICTURE.industry, group: '8301', isFinance: true } }));

    expect(q('val-finance')!.textContent).toContain('P/B đứng đầu');
  });

  it('changing the symbol clears the loaded card, the error and the button state, and autoLoad fetches the NEW symbol only', () => {
    setup(true);
    expect(q('val-summary')).not.toBeNull();

    svc.getValuationPicture.and.returnValue(of({ ...PICTURE, symbol: 'VNM', summary: 'tóm tắt của VNM' }));
    fixture.componentRef.setInput('symbol', 'VNM');
    fixture.detectChanges();

    expect(svc.getValuationPicture.calls.allArgs()).toEqual([['FPT'], ['VNM']]);
    expect(q('val-summary')!.textContent).toContain('tóm tắt của VNM');
  });

  it('changing the symbol without autoLoad drops the old picture and offers the button again (no stale numbers under a new code)', () => {
    setup(false);
    q('val-load')!.click();
    fixture.detectChanges();
    expect(q('val-summary')).not.toBeNull();

    fixture.componentRef.setInput('symbol', 'VNM');
    fixture.detectChanges();

    expect(q('val-summary')).toBeNull();
    expect(q('val-error')).toBeNull();
    expect(q('val-load')).not.toBeNull();
    expect(svc.getValuationPicture).toHaveBeenCalledTimes(1);
  });

  it('after an error a symbol change clears the error message', () => {
    setup(false, throwError(() => new Error('x')) as any);
    q('val-load')!.click();
    fixture.detectChanges();
    expect(q('val-error')).not.toBeNull();

    fixture.componentRef.setInput('symbol', 'VNM');
    fixture.detectChanges();

    expect(q('val-error')).toBeNull();
    expect(q('val-load')).not.toBeNull();
  });

  it('a second press while a request is in flight does not send a second request', () => {
    const pending = new Subject<ValuationPicture>();
    setup(false, pending as any);

    fixture.componentInstance.load();
    fixture.componentInstance.load();
    fixture.detectChanges();

    expect(svc.getValuationPicture).toHaveBeenCalledTimes(1);
    expect(q('val-loading')).not.toBeNull();
    expect(q('val-load')).toBeNull();

    pending.next(PICTURE);
    pending.complete();
    fixture.detectChanges();
    expect(q('val-loading')).toBeNull();
    expect(q('val-summary')).not.toBeNull();
  });

  it('load does nothing without a symbol', () => {
    setup(false);
    fixture.componentRef.setInput('symbol', '');
    fixture.detectChanges();

    fixture.componentInstance.load();

    expect(svc.getValuationPicture).not.toHaveBeenCalled();
  });

  it('server notes other than the fixed industry note are listed one by one; the fixed one is not repeated', () => {
    setup(true, of({ ...PICTURE, notes: [INDUSTRY_NOTE, 'Chưa lấy được số liệu LNST và doanh thu theo quý.', 'Kho dữ liệu sàng lọc chưa có: x.'] }));

    const notes = all('val-extra-note').map(n => n.textContent!.trim());
    expect(notes).toEqual(['Chưa lấy được số liệu LNST và doanh thu theo quý.', 'Kho dữ liệu sàng lọc chưa có: x.']);
  });

  it('only the fixed note, or no notes at all, adds nothing and does not break', () => {
    setup(true, of({ ...PICTURE, notes: [INDUSTRY_NOTE] }));
    expect(all('val-extra-note').length).toBe(0);

    fixture.destroy();
    TestBed.resetTestingModule();
    setup(true, of({ ...PICTURE, notes: undefined as any }));
    expect(all('val-extra-note').length).toBe(0);
    expect(q('val-summary')).not.toBeNull();
  });

  const httpError = (status: number, body: unknown) => throwError(() => new HttpErrorResponse({ status, error: body })) as any;

  it('a 404 shows the API detail text (symbol outside the screener data), not the generic line', () => {
    setup(true, httpError(404, { status: 404, title: 'Not Found', detail: 'Mã ZZZ không có trong dữ liệu sàng lọc.' }));

    expect(q('val-error')!.textContent!.trim()).toBe('Mã ZZZ không có trong dữ liệu sàng lọc.');
    expect(q('val-error')!.getAttribute('role')).toBe('alert');
  });

  it('a 503 shows the API detail text (screener temporarily unavailable, retry later)', () => {
    setup(true, httpError(503, { status: 503, detail: 'Dữ liệu sàng lọc tạm thời chưa có, thử lại sau.' }));

    expect(q('val-error')!.textContent!.trim()).toBe('Dữ liệu sàng lọc tạm thời chưa có, thử lại sau.');
  });

  it('a 500 keeps the generic text and never leaks the server detail', () => {
    setup(true, httpError(500, { status: 500, detail: 'Chi tiết nội bộ không được hiện' }));

    expect(q('val-error')!.textContent!.trim()).toBe('Không tải được số đo, thử lại sau.');
    expect(el().textContent).not.toContain('Chi tiết nội bộ');
  });

  it('a network failure (status 0) and a 404/503 without a detail keep the generic text', () => {
    setup(true, httpError(0, null));
    expect(q('val-error')!.textContent!.trim()).toBe('Không tải được số đo, thử lại sau.');

    fixture.destroy();
    TestBed.resetTestingModule();
    setup(true, httpError(404, {}));
    expect(q('val-error')!.textContent!.trim()).toBe('Không tải được số đo, thử lại sau.');

    fixture.destroy();
    TestBed.resetTestingModule();
    setup(true, throwError(() => new Error('x')) as any);
    expect(q('val-error')!.textContent!.trim()).toBe('Không tải được số đo, thử lại sau.');
  });

  for (const status of [404, 503]) {
    for (const blank of ['', '   ', '\t\n ']) {
      it(`a ${status} whose detail is blank (${JSON.stringify(blank)}) falls back to the generic text`, () => {
        setup(true, httpError(status, { detail: blank }));

        expect(q('val-error')!.textContent!.trim()).toBe('Không tải được số đo, thử lại sau.');
      });
    }

    it(`a ${status} detail with leading and trailing spaces is shown trimmed`, () => {
      setup(true, httpError(status, { detail: '   Dữ liệu sàng lọc tạm thời chưa có, thử lại sau.  \n' }));

      expect(q('val-error')!.textContent).toBe('Dữ liệu sàng lọc tạm thời chưa có, thử lại sau.');
    });
  }

  it('a non-string detail (number, object) falls back to the generic text', () => {
    setup(true, httpError(404, { detail: 123 }));
    expect(q('val-error')!.textContent!.trim()).toBe('Không tải được số đo, thử lại sau.');
  });

  it('the API detail is shown as plain text, never as HTML', () => {
    setup(true, httpError(404, { detail: '<img src=x onerror=alert(1)>' }));

    expect(el().querySelector('img')).toBeNull();
    expect(q('val-error')!.textContent).toContain('<img src=x');
  });

  it('for a finance group (8xxx) the metric table lists P/B first, like the summary; other groups keep the server order', () => {
    const fin = { ...PICTURE, industry: { ...PICTURE.industry, isFinance: true, group: '8301' } };
    setup(true, of(fin));
    expect(all('val-metric-row').map(r => r.getAttribute('data-key'))).toEqual(['pb4q', 'pe4q', 'roe', 'marketCap']);

    fixture.destroy();
    TestBed.resetTestingModule();
    setup(true, of(PICTURE));
    expect(all('val-metric-row').map(r => r.getAttribute('data-key'))).toEqual(['pe4q', 'pb4q', 'roe', 'marketCap']);
  });

  it('at 400px (the 285px box root measured inside the screener panel) the detail table needs no horizontal pan: nothing is clipped', () => {
    setup(true);
    const host = el();
    host.style.display = 'block';
    host.style.width = '285px';
    document.body.appendChild(host);
    fixture.detectChanges();

    const box = q('val-metrics')!.parentElement as HTMLElement;
    expect(q('val-metrics')!.scrollWidth).toBeLessThanOrEqual(box.clientWidth);
    expect(box.scrollWidth).toBeLessThanOrEqual(box.clientWidth);
    host.remove();
  });

  it('below sm the table gutters and the card side padding are tight (pr-1 / px-2) and sm and up keep the old ones (pr-3 / px-4): 1366px unchanged', () => {
    setup(true);

    const cells = Array.from(el().querySelectorAll('[data-testid="val-metrics"] th, [data-testid="val-metrics"] td:not(:last-child)')) as HTMLElement[];
    cells.filter(c => c.className.includes('pr-')).forEach(c => {
      expect(c.className).withContext(c.textContent!.trim()).toContain('pr-1');
      expect(c.className).withContext(c.textContent!.trim()).toContain('sm:pr-3');
    });
    expect(q('val-card')!.className).toContain('px-2');
    expect(q('val-card')!.className).toContain('sm:px-4');
  });

  it('the table cannot exceed its box whatever the font: wide monospace and large text at 285px still fit (fixed layout, wrapping cells)', () => {
    setup(true);
    const host = el();
    host.style.display = 'block';
    host.style.width = '285px';
    host.style.fontFamily = 'monospace';
    host.style.fontSize = '18px';
    document.body.appendChild(host);
    fixture.detectChanges();

    const table = q('val-metrics')!;
    const box = table.parentElement as HTMLElement;
    expect(getComputedStyle(table).tableLayout).toBe('fixed');
    expect(table.scrollWidth).toBeLessThanOrEqual(box.clientWidth);
    expect(box.scrollWidth).toBeLessThanOrEqual(box.clientWidth);
    host.remove();
  });

  it('long unbroken numbers and tags in every column still fit the 285px box (break-words on every cell, no nowrap anywhere)', () => {
    const huge = 1e30;   // 1.000.000.000.000.000.000.000.000.000.000: một chuỗi dài 40 ký tự không có chỗ ngắt
    const long = {
      ...PICTURE,
      industry: {
        ...PICTURE.industry,
        metrics: ['pe4q', 'pb4q', 'roe', 'marketCap'].map(key => ({
          key, value: huge, peerCount: 18, comparable: true, median: huge, p25: huge, p75: huge * 2, percentile: 20, vsMedianPct: -33.8
        }))
      }
    };
    setup(true, of(long));
    const host = el();
    host.style.display = 'block';
    host.style.width = '285px';
    document.body.appendChild(host);
    fixture.detectChanges();

    const table = q('val-metrics')!;
    const box = table.parentElement as HTMLElement;
    expect(table.textContent).toContain('1.000.000.000.000.000.000.000.000.000.000');
    expect(table.scrollWidth).toBeLessThanOrEqual(box.clientWidth);
    expect(box.scrollWidth).toBeLessThanOrEqual(box.clientWidth);
    Array.from(table.querySelectorAll('th, td')).forEach(c => {
      expect(getComputedStyle(c).whiteSpace).withContext(c.textContent!.trim().slice(0, 20)).not.toBe('nowrap');
      expect(getComputedStyle(c).overflowWrap).withContext(c.textContent!.trim().slice(0, 20)).toBe('break-word');
    });
    host.remove();
  });

  it('the last column header breaks onto two lines and its cells may wrap (no nowrap)', () => {
    setup(true);

    const th = Array.from(el().querySelectorAll('th')).find(t => (t.textContent ?? '').includes('Vị trí'))!;
    expect(th.textContent!.replace(/\s+/g, ' ').trim()).toBe('Vị trí trong nhóm');
    expect(th.querySelector('br')).not.toBeNull();
    all('val-metric-tag').forEach(c => expect(getComputedStyle(c).whiteSpace).not.toBe('nowrap'));
  });

  it('a failed request shows an alert and keeps the button usable', () => {
    setup(true, throwError(() => new Error('x')) as any);

    expect(q('val-error')!.getAttribute('role')).toBe('alert');
    expect(q('val-load')).not.toBeNull();
  });

  it('has no verdict, score or recommendation wording anywhere on the card', () => {
    setup(true);

    const text = el().textContent ?? '';
    expect(text).not.toMatch(/\b(mua|bán|nên|khuyến nghị|rẻ hơn|đắt hơn|hấp dẫn|điểm số|kết luận: )\b/i);
    expect(text).toContain('không phải điểm hay kết luận về giá');
    expect(el().querySelector('[data-testid="val-verdict"]')).toBeNull();
  });

  it('renders server text as plain text, never HTML', () => {
    const evil = { ...PICTURE, summary: '<img src=x onerror=alert(1)>', notes: ['<b>x</b>'] };
    setup(true, of(evil));

    expect(q('val-summary')!.querySelector('img')).toBeNull();
    expect(q('val-summary')!.textContent).toContain('<img');
  });

  /** Màu thật người xem thấy, đo bằng style tính toán ở từng giao diện: chữ chính, chữ phụ và chữ trong bảng trên nền thẻ. */
  const contrast = (dark: boolean, node: HTMLElement): number => {
    const root = document.documentElement;
    const had = root.classList.contains('dark');
    root.classList.toggle('dark', dark);
    try {
      const parse = (c: string): number[] => (c.match(/[\d.]+/g) ?? []).map(Number).slice(0, 3);
      const lum = ([r, g, b]: number[]) => {
        const f = (v: number) => { const x = v / 255; return x <= 0.03928 ? x / 12.92 : Math.pow((x + 0.055) / 1.055, 2.4); };
        return 0.2126 * f(r) + 0.7152 * f(g) + 0.0722 * f(b);
      };
      const fg = parse(getComputedStyle(node).color);
      const bg = parse(getComputedStyle(q('val-card')!).backgroundColor);
      const [hi, lo] = [lum(fg), lum(bg)].sort((x, y) => y - x);
      return (hi + 0.05) / (lo + 0.05);
    } finally { root.classList.toggle('dark', had); }
  };

  it('summary, note, table text and tags meet AA contrast (4.5:1) in the light and the dark theme', () => {
    setup(true);
    document.body.appendChild(el());

    const nodes = [q('val-summary')!, q('val-note')!, q('val-group')!, all('val-metric-tag')[0], all('val-metric-row')[0].querySelector('td')!, all('val-growth-row')[0].querySelector('span')!];
    nodes.forEach((n, i) => {
      expect(contrast(false, n)).withContext(`sáng, phần tử ${i}`).toBeGreaterThanOrEqual(4.5);
      expect(contrast(true, n)).withContext(`tối, phần tử ${i}`).toBeGreaterThanOrEqual(4.5);
    });
  });
});
