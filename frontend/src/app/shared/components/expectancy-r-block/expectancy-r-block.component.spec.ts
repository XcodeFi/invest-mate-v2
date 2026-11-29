import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { ExpectancyRBlockComponent } from './expectancy-r-block.component';
import {
  EvStatusBreakdownDto, EvStatusBucketDto, ExpectancyStatsDto, StrategyExpectancyDto, TradePlanService
} from '../../../core/services/trade-plan.service';

const stats = (over: Partial<ExpectancyStatsDto> = {}): ExpectancyStatsDto => ({
  strategyId: 's1', strategyName: 'Breakout', n: 12, wins: 6, losses: 4, draws: 2,
  winRate: 0.6, winRateLow95: 0.3, winRateHigh95: 0.83,
  avgWinR: 2, avgLossR: -1, expectancyR: 0.67, profitFactorR: 3, ...over,
});

describe('ExpectancyRBlockComponent', () => {
  let fixture: ComponentFixture<ExpectancyRBlockComponent>;
  let component: ExpectancyRBlockComponent;
  let planSpy: jasmine.SpyObj<TradePlanService>;

  const text = (): string => fixture.nativeElement.textContent;
  const rows = () => fixture.nativeElement.querySelectorAll('[data-testid="expectancy-row"]');

  function setup(result: StrategyExpectancyDto | 'error') {
    planSpy = jasmine.createSpyObj<TradePlanService>('TradePlanService', ['getExpectancy']);
    planSpy.getExpectancy.and.returnValue(result === 'error' ? throwError(() => new Error('500')) : of(result));
    TestBed.configureTestingModule({
      imports: [ExpectancyRBlockComponent],
      providers: [{ provide: TradePlanService, useValue: planSpy }],
    });
    fixture = TestBed.createComponent(ExpectancyRBlockComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  }

  it('shows n and the 95% interval next to the win rate', () => {
    setup({ total: stats({ strategyId: null, strategyName: 'Tất cả' }), strategies: [stats()] });

    expect(text()).toContain('Breakout');
    expect(text()).toContain('n = 12');
    expect(text()).toMatch(/60%/);
    expect(text()).toMatch(/30%\s*[–-]\s*83%/);
  });

  it("n<10 shows 'chưa đủ mẫu để tin'", () => {
    setup({ total: stats({ n: 4, strategyId: null, strategyName: 'Tất cả' }), strategies: [stats({ n: 4 })] });

    expect(text()).toContain('chưa đủ mẫu để tin');
  });

  it('n>=10 does not show the small-sample warning', () => {
    setup({ total: stats({ n: 25, strategyId: null, strategyName: 'Tất cả' }), strategies: [stats({ n: 25 })] });

    expect(text()).not.toContain('chưa đủ mẫu để tin');
  });

  it('missing values show n/a, never 0', () => {
    setup({
      total: stats({ n: 2, strategyId: null, strategyName: 'Tất cả' }),
      strategies: [stats({ n: 2, winRate: null, winRateLow95: null, winRateHigh95: null,
        avgWinR: null, avgLossR: null, expectancyR: null, profitFactorR: null })],
    });

    const row = rows()[0].textContent as string;
    expect((row.match(/n\/a/g) ?? []).length).toBeGreaterThanOrEqual(5);
    expect(row).not.toContain('0.00R');
  });

  it('profit factor without losses shows n/a (not infinity or 999)', () => {
    setup({ total: stats({ n: 12, strategyId: null, strategyName: 'Tất cả' }),
      strategies: [stats({ losses: 0, avgLossR: null, profitFactorR: null })] });

    expect(rows()[0].textContent).toContain('n/a');
    expect(text()).not.toContain('999');
  });

  it('shows draws separately', () => {
    setup({ total: stats({ strategyId: null, strategyName: 'Tất cả' }), strategies: [stats()] });

    expect(rows()[0].textContent).toContain('6 thắng');
    expect(rows()[0].textContent).toContain('4 thua');
    expect(rows()[0].textContent).toContain('2 hoà');
  });

  it('empty result shows a clear empty state', () => {
    setup({ total: stats({ n: 0, strategyId: null, strategyName: 'Tất cả', winRate: null, expectancyR: null }), strategies: [] });

    expect(text()).toContain('Chưa có chiến dịch đã đóng nào tính được R');
    expect(rows().length).toBe(0);
  });

  it('error shows a message and keeps the page usable', () => {
    setup('error');

    expect(text()).toContain('Không tải được thống kê kỳ vọng');
  });

  it('labels the block as closed campaigns only and Buy plans only', () => {
    setup({ total: stats({ strategyId: null, strategyName: 'Tất cả' }), strategies: [stats()] });

    expect(text()).toContain('đã đóng');
    expect(text()).toContain('lệnh Mua');
  });

  it('formatR and formatPct keep sign and n/a conventions', () => {
    setup({ total: stats({ strategyId: null, strategyName: 'Tất cả' }), strategies: [] });

    expect(component.formatR(0.67)).toBe('+0.67R');
    expect(component.formatR(-1)).toBe('-1.00R');
    expect(component.formatR(null)).toBe('n/a');
    expect(component.formatPct(0.6)).toBe('60%');
    expect(component.formatPct(null)).toBe('n/a');
  });

  // ---------- P1b: theo cổng kỳ vọng

  const bucket = (over: Partial<EvStatusBucketDto> = {}): EvStatusBucketDto => ({ n: 0, wins: 0, losses: 0, draws: 0, winRate: null, avgR: null, totalR: null, ...over });

  const withEv = (ev: Partial<EvStatusBreakdownDto> = {}): StrategyExpectancyDto => ({
    total: stats({ strategyId: null, strategyName: 'Tất cả', n: 12 }),
    strategies: [stats()],
    evStatus: {
      passed: bucket({ n: 7, wins: 5, losses: 2, winRate: 5 / 7, avgR: 1.2, totalR: 8.4 }),
      overridden: bucket({ n: 3, wins: 0, losses: 3, winRate: 0, avgR: -1, totalR: -3 }),
      skipped: bucket(),
      noGateData: bucket(),
      overrideReasons: [{ planId: 'p1', symbol: 'VNM', reason: 'Lệnh thử quy mô nhỏ để kiểm chứng', realizedR: -1 }],
      ...ev,
    },
  });

  const evRows = () => Array.from(fixture.nativeElement.querySelectorAll('[data-testid="ev-status-row"]')) as HTMLElement[];

  it('shows the three gate buckets with n, win rate, wins/losses/draws, average R and total R', () => {
    setup(withEv());

    const rowsText = evRows().map(r => r.textContent as string);
    expect(evRows().map(r => r.getAttribute('data-status'))).toEqual(['passed', 'overridden', 'skipped']);
    expect(rowsText[0]).toContain('Qua cổng');
    expect(rowsText[0]).toContain('n = 7');
    expect(rowsText[0]).toContain('71%');
    expect(rowsText[0]).toContain('5 thắng · 2 thua · 0 hoà');
    expect(rowsText[0]).toContain('+1.20R');
    expect(rowsText[0]).toContain('+8.40R');
    expect(rowsText[1]).toContain('Vượt cổng có lý do');
    expect(rowsText[1]).toContain('0%');
    expect(rowsText[1]).toContain('-3.00R');
    expect(rowsText[2]).toContain('Bỏ qua cổng');
  });

  it('an empty bucket shows n = 0 and n/a, never a zero rate or zero R', () => {
    setup(withEv());

    const skipped = evRows()[2].textContent as string;
    expect(skipped).toContain('n = 0');
    expect((skipped.match(/n\/a/g) ?? []).length).toBe(3);
    expect(skipped).not.toContain('0.00R');
    expect(skipped).not.toContain('chưa đủ mẫu');
  });

  it('a small bucket warns that the sample is too small to trust, a large one does not', () => {
    setup(withEv({ passed: bucket({ n: 25, wins: 15, losses: 10, winRate: 0.6, avgR: 0.5, totalR: 12.5 }) }));

    expect(evRows()[0].textContent).not.toContain('chưa đủ mẫu để tin');
    expect(evRows()[1].textContent).toContain('chưa đủ mẫu để tin');
  });

  it('the no-gate-data row is hidden when no old plan falls into it', () => {
    setup(withEv());

    expect(evRows().length).toBe(3);
  });

  it('the no-gate-data row appears when old plans fall into it', () => {
    setup(withEv({ noGateData: bucket({ n: 2, wins: 1, losses: 1, winRate: 0.5, avgR: 0.2, totalR: 0.4 }) }));

    expect(evRows().length).toBe(4);
    expect(evRows()[3].textContent).toContain('Không có dữ liệu cổng');
  });

  it('lists the override reasons with symbol, text and realised R', () => {
    setup(withEv());

    const items = Array.from(fixture.nativeElement.querySelectorAll('[data-testid="override-reason"]')) as HTMLElement[];
    expect(items.length).toBe(1);
    expect(items[0].textContent).toContain('VNM');
    expect(items[0].textContent).toContain('Lệnh thử quy mô nhỏ để kiểm chứng');
    expect(items[0].textContent).toContain('-1.00R');
  });

  it('the reasons summary shows the exact count in the form "Lý do đã ghi khi vượt cổng (N)"', () => {
    setup(withEv({ overrideReasons: Array.from({ length: 3 }, (_, i) => ({ planId: `p${i}`, symbol: 'VNM', reason: `Lý do ${i}`, realizedR: 1 })) }));

    const summary = fixture.nativeElement.querySelector('[data-testid="override-reasons"] summary') as HTMLElement;
    expect(summary.textContent!.trim()).toBe('Lý do đã ghi khi vượt cổng (3)');

    fixture.destroy();
    TestBed.resetTestingModule();
    setup(withEv());
    expect((fixture.nativeElement.querySelector('[data-testid="override-reasons"] summary') as HTMLElement).textContent!.trim()).toBe('Lý do đã ghi khi vượt cổng (1)');
  });

  it('the Overridden hint says EV not above zero or not estimated AT LOCK and that a reason was given', () => {
    setup(withEv());

    const row = evRows().find(r => (r.textContent ?? '').includes('Vượt cổng có lý do'))!;
    expect(row.textContent).toContain('EV ≤ 0 hoặc chưa ước lượng lúc khoá');
    expect(row.textContent).toContain('bạn đã ghi lý do');
  });

  it('keeps the same DOM rows across change detection (no destroy/recreate that can loop with observers)', () => {
    setup(withEv());

    const before = evRows();
    fixture.detectChanges();
    fixture.detectChanges();
    const after = evRows();

    expect(after.length).toBe(before.length);
    after.forEach((row, i) => expect(row).toBe(before[i]));
  });

  it('computes the ev rows once per load, not per change detection', () => {
    setup(withEv());

    const first = component.evRows;
    fixture.detectChanges();

    expect(component.evRows).toBe(first);
    expect(first.map(r => r.key)).toEqual(['passed', 'overridden', 'skipped']);
  });

  it('the ev table pads tightly below sm and keeps the last column inside a 302px box', () => {
    setup(withEv());
    const table = fixture.nativeElement.querySelector('[data-testid="ev-status-table"]') as HTMLElement;
    const lastTh = table.querySelector('thead th:last-child') as HTMLElement;
    const lastTd = evRows()[0].querySelector('td:last-child') as HTMLElement;

    expect(table.className).toContain('table-fixed');
    expect(lastTh.className).not.toContain('pr-3 ');
    expect(table.querySelector('th.pr-1.sm\\:pr-3')).not.toBeNull();
    expect(evRows()[0].querySelector('td.pr-1.sm\\:pr-3')).not.toBeNull();
    expect(lastTd.textContent).toContain('R');

    const box = document.createElement('div');
    box.style.cssText = 'width:302px;overflow:hidden';
    box.appendChild(table.parentElement!);
    document.body.appendChild(box);
    try {
      expect(box.scrollWidth).withContext('bảng không rộng hơn khung 302px').toBeLessThanOrEqual(302);
      expect((table.parentElement as HTMLElement).scrollWidth).toBeLessThanOrEqual((table.parentElement as HTMLElement).clientWidth);
    } finally {
      box.remove();
    }
  });

  it('the ev table layout is pinned: six percentage columns summing to 100, tight pr-1 below sm, break-words on the cells', () => {
    setup(withEv());
    const table = fixture.nativeElement.querySelector('[data-testid="ev-status-table"]') as HTMLElement;

    const cols = Array.from(table.querySelectorAll('colgroup > col')) as HTMLElement[];
    expect(cols.length).toBe(6);
    const widths = cols.map(c => c.style.width);
    widths.forEach(w => expect(w).toMatch(/^\d+(\.\d+)?%$/));
    expect(widths.reduce((sum, w) => sum + parseFloat(w), 0)).toBeCloseTo(100, 5);

    const rowsEls = [table.querySelector('thead tr') as HTMLElement, ...evRows()];
    expect(rowsEls.length).toBeGreaterThan(1);
    for (const tr of rowsEls) {
      const cells = Array.from(tr.querySelectorAll('th, td')) as HTMLElement[];
      expect(cells.length).toBe(6);
      cells.forEach((cell, i) => {
        const last = i === cells.length - 1;
        const label = `${tr.getAttribute('data-testid') ?? 'thead'} cột ${i + 1}`;
        const tokens = cell.className.split(/\s+/);
        if (!last) {
          expect(tokens).withContext(label + ' có pr-1').toContain('pr-1');
          expect(tokens).withContext(label + ' chỉ sm:pr-3, không pr-3 trần').toContain('sm:pr-3');
          expect(tokens).withContext(label + ' không có pr-3 trần').not.toContain('pr-3');
        }
        // tiêu đề cột cuối chỉ là chữ ngắn "Tổng R", không cần ngắt chữ; mọi ô còn lại phải ngắt được
        if (!(last && cell.tagName === 'TH')) {
          expect(tokens).withContext(label + ' có break-words').toContain('break-words');
        }
      });
    }
  });

  it('the Passed hint says EV above zero AT LOCK, exactly', () => {
    setup(withEv());

    const row = evRows().find(r => (r.textContent ?? '').includes('Qua cổng'))!;
    expect(row.textContent).toContain('EV > 0 lúc khoá');
  });

  it('renders the reasons as plain text, never as HTML', () => {
    setup(withEv({ overrideReasons: [{ planId: 'p', symbol: 'VNM', reason: '<img src=x onerror=alert(1)>', realizedR: 1 }] }));

    expect(fixture.nativeElement.querySelector('[data-testid="override-reason"] img')).toBeNull();
    expect(fixture.nativeElement.querySelector('[data-testid="override-reason"]').textContent).toContain('<img');
  });

  it('without reasons there is no reasons list', () => {
    setup(withEv({ overrideReasons: [] }));

    expect(fixture.nativeElement.querySelector('[data-testid="override-reasons"]')).toBeNull();
  });

  it('an older backend without evStatus shows no gate section and nothing breaks', () => {
    setup({ total: stats({ strategyId: null, strategyName: 'Tất cả' }), strategies: [stats()] });

    expect(fixture.nativeElement.querySelector('[data-testid="ev-status-section"]')).toBeNull();
    expect(rows().length).toBe(1);
  });

  it('no closed plans means no gate section', () => {
    setup({ ...withEv(), total: stats({ n: 0, strategyId: null, strategyName: 'Tất cả' }), strategies: [] });

    expect(fixture.nativeElement.querySelector('[data-testid="ev-status-section"]')).toBeNull();
  });

  it('says it is a description of the past and not a verdict, and contains no verdict words', () => {
    setup(withEv());

    const t = (fixture.nativeElement.querySelector('[data-testid="ev-status-section"]') as HTMLElement).textContent as string;
    expect(t).toContain('không phải kết luận về chất lượng quyết định');
    expect(t).not.toMatch(/\b(nên|khuyến nghị|tốt hơn|kém hơn|sai lầm)\b/i);
  });

  /** Màu thật người xem thấy ở cả hai giao diện: tiêu đề, giải thích, nhãn trạng thái và chữ gợi ý. */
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
      const card = fixture.nativeElement.querySelector('[data-testid="expectancy-r-block"]') as HTMLElement;
      const [hi, lo] = [lum(parse(getComputedStyle(node).color)), lum(parse(getComputedStyle(card).backgroundColor))].sort((a, b) => b - a);
      return (hi + 0.05) / (lo + 0.05);
    } finally { root.classList.toggle('dark', had); }
  };

  it('the gate section text meets AA contrast (4.5:1) in the light and the dark theme, including the small-sample warning', () => {
    setup(withEv());
    document.body.appendChild(fixture.nativeElement);
    const section = fixture.nativeElement.querySelector('[data-testid="ev-status-section"]') as HTMLElement;

    const nodes = [section.querySelector('h4')!, section.querySelector('p')!, evRows()[0].querySelector('td')!, evRows()[0].querySelector('td div')!, evRows()[1].querySelector('td:nth-child(2) div.text-amber-700')!] as HTMLElement[];
    nodes.forEach((n, i) => {
      expect(contrast(false, n)).withContext(`sáng, phần tử ${i}`).toBeGreaterThanOrEqual(4.5);
      expect(contrast(true, n)).withContext(`tối, phần tử ${i}`).toBeGreaterThanOrEqual(4.5);
    });
    fixture.nativeElement.remove();
  });

  it('does not overflow horizontally at 400px (the table scrolls inside its own container)', () => {
    setup(withEv({ overrideReasons: Array.from({ length: 5 }, (_, i) => ({ planId: `p${i}`, symbol: 'ABCDEFGHIJ', reason: 'Lý do rất dài '.repeat(12), realizedR: 1 })) }));
    const host = fixture.nativeElement as HTMLElement;
    host.style.width = '400px';
    host.style.display = 'block';
    document.body.appendChild(host);

    expect(host.scrollWidth).toBeLessThanOrEqual(host.clientWidth);
    host.remove();
  });
});
