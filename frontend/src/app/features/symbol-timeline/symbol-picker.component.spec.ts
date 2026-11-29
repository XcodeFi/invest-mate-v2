import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { Observable, config, of, throwError } from 'rxjs';
import { SymbolPickerComponent } from './symbol-picker.component';
import { RECENT_SYMBOLS_KEY } from './recent-symbols';
import { ActivePosition, PositionsService } from '../../core/services/positions.service';
import { WatchlistDetail, WatchlistService, WatchlistSummary } from '../../core/services/watchlist.service';

const pos = (symbol: string, quantity = 100) => ({ symbol, quantity } as ActivePosition);
const list = (id: string, itemCount: number, isDefault = false) =>
  ({ id, name: id, emoji: '⭐', isDefault, sortOrder: 0, itemCount, createdAt: '', updatedAt: '' } as WatchlistSummary);
const detail = (symbols: string[]) => ({ id: 'w', items: symbols.map(symbol => ({ symbol, addedAt: '' })) } as unknown as WatchlistDetail);

describe('SymbolPickerComponent', () => {
  let fixture: ComponentFixture<SymbolPickerComponent>;
  let positions: jasmine.SpyObj<PositionsService>;
  let watchlists: jasmine.SpyObj<WatchlistService>;
  let navigate: jasmine.Spy;
  const el = () => fixture.nativeElement as HTMLElement;
  const q = (id: string) => el().querySelector(`[data-testid="${id}"]`) as HTMLElement | null;
  const chips = (group: string) => Array.from(el().querySelectorAll(`[data-testid="picker-chip"][data-group="${group}"]`)).map(c => (c.textContent ?? '').trim());

  function setup(opts: { positions?: Observable<ActivePosition[]>; lists?: Observable<WatchlistSummary[]>; detail?: Observable<WatchlistDetail>; recent?: string[] } = {}) {
    if (opts.recent) localStorage.setItem(RECENT_SYMBOLS_KEY, JSON.stringify(opts.recent));
    positions = jasmine.createSpyObj<PositionsService>('PositionsService', ['getAll']);
    positions.getAll.and.returnValue(opts.positions ?? of([]));
    watchlists = jasmine.createSpyObj<WatchlistService>('WatchlistService', ['getAll', 'getDetail']);
    watchlists.getAll.and.returnValue(opts.lists ?? of([]));
    watchlists.getDetail.and.returnValue(opts.detail ?? of(detail([])));
    TestBed.configureTestingModule({
      imports: [SymbolPickerComponent],
      providers: [provideRouter([]), { provide: PositionsService, useValue: positions }, { provide: WatchlistService, useValue: watchlists }]
    });
    navigate = spyOn(TestBed.inject(Router), 'navigate').and.resolveTo(true);
    fixture = TestBed.createComponent(SymbolPickerComponent);
    fixture.detectChanges();
  }

  beforeEach(() => { try { localStorage.removeItem(RECENT_SYMBOLS_KEY); } catch { /* bỏ qua */ } });
  afterEach(() => { fixture?.destroy(); try { localStorage.removeItem(RECENT_SYMBOLS_KEY); } catch { /* bỏ qua */ } });

  it('shows the title and the one hint line', () => {
    setup();

    expect(el().querySelector('h1')!.textContent).toContain('Dòng thời gian mã');
    expect(q('picker-hint')!.textContent).toContain('Chọn một mã để xem giao dịch, nhật ký, sự kiện trên cùng một trục thời gian.');
  });

  it('typing a lowercase symbol and pressing the Xem button navigates to /symbol-timeline/:SYMBOL', () => {
    setup();
    const input = q('picker-input') as HTMLInputElement;
    input.value = 'fpt';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    (q('picker-go') as HTMLButtonElement).click();

    expect(input.value).toBe('FPT');
    expect(navigate).toHaveBeenCalledOnceWith(['/symbol-timeline', 'FPT']);
  });

  it('pressing Enter in the input navigates too', () => {
    setup();
    const input = q('picker-input') as HTMLInputElement;
    input.value = 'VNM';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));

    expect(navigate).toHaveBeenCalledOnceWith(['/symbol-timeline', 'VNM']);
  });

  it('an empty or invalid symbol shows an alert and does not navigate', () => {
    setup();
    const input = q('picker-input') as HTMLInputElement;

    (q('picker-go') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(q('picker-error')!.getAttribute('role')).toBe('alert');
    expect(navigate).not.toHaveBeenCalled();

    input.value = 'F&T';
    input.dispatchEvent(new Event('input'));
    (q('picker-go') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(navigate).not.toHaveBeenCalled();
  });

  it('the input uses the uppercase directive and is labelled', () => {
    setup();
    const input = q('picker-input') as HTMLInputElement;

    input.value = 'abc';
    input.dispatchEvent(new Event('input'));
    expect(input.value).toBe('ABC');
    expect(input.getAttribute('aria-label')).toBe('Mã chứng khoán');
  });

  it('with no source of suggestions no group heading is shown at all', () => {
    setup();

    expect(q('picker-group-recent')).toBeNull();
    expect(q('picker-group-holding')).toBeNull();
    expect(q('picker-group-watchlist')).toBeNull();
    expect(el().textContent).not.toContain('Gần đây');
  });

  it('recent chips come from localStorage, newest first, and clicking one navigates', () => {
    setup({ recent: ['VNM', 'FPT'] });

    expect(chips('recent')).toEqual(['VNM', 'FPT']);
    (el().querySelector('[data-group="recent"]') as HTMLButtonElement).click();
    expect(navigate).toHaveBeenCalledOnceWith(['/symbol-timeline', 'VNM']);
  });

  it('holding chips list open positions only, deduplicated across portfolios', () => {
    setup({ positions: of([pos('hpg'), pos('HPG'), pos('MWG', 0), pos('ACB')]) });

    expect(chips('holding')).toEqual(['HPG', 'ACB']);
    expect(q('picker-group-holding')!.textContent).toContain('Đang nắm giữ');
  });

  it('watchlist chips are the first 10 symbols of the default watchlist', () => {
    const many = Array.from({ length: 14 }, (_, i) => `W${String(i).padStart(2, '0')}`);
    setup({ lists: of([list('other', 3), list('def', 14, true)]), detail: of(detail(many)) });

    expect(watchlists.getDetail).toHaveBeenCalledOnceWith('def');
    expect(chips('watchlist')).toEqual(many.slice(0, 10));
  });

  it('empty watchlists do not trigger a detail call and hide the group', () => {
    setup({ lists: of([list('def', 0, true)]) });

    expect(watchlists.getDetail).not.toHaveBeenCalled();
    expect(q('picker-group-watchlist')).toBeNull();
  });

  it('a failing source hides only its own group', () => {
    setup({ positions: throwError(() => new Error('x')), lists: of([list('def', 2, true)]), detail: of(detail(['VNM', 'FPT'])), recent: ['ACB'] });

    expect(q('picker-group-holding')).toBeNull();
    expect(chips('watchlist')).toEqual(['VNM', 'FPT']);
    expect(chips('recent')).toEqual(['ACB']);
  });

  it('a failing positions call hides only the holding group, keeps the other chips and raises no unhandled error', async () => {
    const unhandled: unknown[] = [];
    const previous = config.onUnhandledError;
    config.onUnhandledError = err => { unhandled.push(err); };
    try {
      setup({ positions: throwError(() => new Error('positions 500')), recent: ['VNM'], lists: of([list('def', 1, true)]), detail: of(detail(['ACB'])) });
      await new Promise(resolve => setTimeout(resolve));   // RxJS báo lỗi không ai bắt qua setTimeout
      fixture.detectChanges();

      expect(q('picker-group-holding')).toBeNull();
      expect(chips('recent')).toEqual(['VNM']);
      expect(chips('watchlist')).toEqual(['ACB']);
      expect(q('picker-form')).not.toBeNull();
      expect(unhandled).withContext('lỗi của lệnh gọi vị thế phải được bắt, không để rơi ra ngoài').toEqual([]);
    } finally { config.onUnhandledError = previous; }
  });

  it('a failing watchlist call hides the group and nothing throws', () => {
    setup({ lists: throwError(() => new Error('x')) });

    expect(q('picker-group-watchlist')).toBeNull();
    expect(q('picker-form')).not.toBeNull();
  });

  it('a blocked localStorage still renders the picker', () => {
    spyOn(Storage.prototype, 'getItem').and.throwError('blocked');
    setup();

    expect(q('picker-form')).not.toBeNull();
    expect(q('picker-group-recent')).toBeNull();
  });

  it('chip text from the sources is rendered as plain text', () => {
    setup({ positions: of([pos('<img src=x onerror=alert(1)>')]) });

    expect(el().querySelector('img')).toBeNull();
    expect(q('picker-group-holding')).toBeNull();   // mã không hợp lệ bị loại, không hiển thị
  });

  /** Màu thật người xem thấy: tiêu đề, dòng gợi ý, nhãn nhóm, chữ trên chip, ở cả hai giao diện. */
  const contrast = (dark: boolean, node: HTMLElement, bgNode: HTMLElement): number => {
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
      const bgc = parse(getComputedStyle(bgNode).backgroundColor);
      const [hi, lo] = [lum(fg), lum(bgc)].sort((x, y) => y - x);
      return (hi + 0.05) / (lo + 0.05);
    } finally { root.classList.toggle('dark', had); }
  };

  it('title, hint, group labels, chips and the input meet AA contrast (4.5:1) in the light and the dark theme', () => {
    setup({ recent: ['VNM'], positions: of([pos('HPG')]), lists: of([list('def', 1, true)]), detail: of(detail(['ACB'])) });
    document.body.appendChild(el());

    const nodes: HTMLElement[] = [el().querySelector('h1')!, q('picker-hint')!, el().querySelector('h2')!, q('picker-input')!, el().querySelector('[data-testid="picker-chip"]')!];
    nodes.forEach((n, i) => {
      expect(contrast(false, n, q('picker')!)).withContext(`sáng, phần tử ${i}`).toBeGreaterThanOrEqual(4.5);
      expect(contrast(true, n, q('picker')!)).withContext(`tối, phần tử ${i}`).toBeGreaterThanOrEqual(4.5);
    });
    el().remove();
  });

  it('keeps a 16px gutter on both sides of the card at 400px, like the full page (no edge-to-edge card)', () => {
    setup({ recent: ['VNM'] });
    const host = el();
    host.style.width = '400px';
    host.style.display = 'block';
    document.body.appendChild(host);

    const hostRect = host.getBoundingClientRect();
    const card = q('picker')!.getBoundingClientRect();
    expect(card.left - hostRect.left).toBeGreaterThanOrEqual(16);
    expect(hostRect.right - card.right).toBeGreaterThanOrEqual(16);
    host.remove();
  });

  it('does not overflow horizontally at 400px even with 10 long chips', () => {
    const many = Array.from({ length: 10 }, (_, i) => `ABCDEFGH${i}1`);
    setup({ recent: many.slice(0, 8), lists: of([list('def', 10, true)]), detail: of(detail(many)) });
    const host = el();
    host.style.width = '400px';
    host.style.display = 'block';
    document.body.appendChild(host);

    expect(host.scrollWidth).toBeLessThanOrEqual(host.clientWidth);
    host.remove();
  });
});
