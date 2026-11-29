import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HistoricalKindStats, HistoricalStats, OutcomeStat } from '../../core/services/market-data.service';
import { blendOver, contrastRatio, parseHex, Rgb, toHex } from '../theme/contrast';
import { PatternStatsCardComponent } from './pattern-stats-card.component';

const outcome = (key: string, labelVi: string, count: number, pct: number, low95: number, high95: number): OutcomeStat => ({ key, labelVi, count, pct, low95, high95 });

const donchian = (over: Partial<HistoricalKindStats> = {}): HistoricalKindStats => ({
  key: 'donchian-20', titleVi: 'Khi giá vượt đỉnh 20 phiên', episodes: 415, clusters: 65, skipped: 1, censored: 5, ratesShown: true,
  outcomes: [
    outcome('reached-2r', 'đạt +2R trước khi chạm cắt lỗ', 73, 17.6, 10.2, 28.6),
    outcome('stopped-first', 'chạm cắt lỗ trước', 87, 21.0, 12.8, 32.3),
    outcome('timeout', 'hết hạn, không chạm cả hai', 255, 61.4, 49.3, 72.3),
  ],
  noClearEdge: true, noClearEdgeText: 'Đạt +2R không nhiều hơn chạm cắt lỗ — không có lợi thế rõ ràng.',
  failedBreakout: outcome('failed-breakout-within-5', 'đóng cửa quay lại dưới đỉnh cũ trong 5 phiên (thành bẫy phá vỡ)', 218, 52.5, 40.6, 64.2),
  adverseExcursion: { labelVi: 'ngoài lãi, thường giảm bao nhiêu', twoSessions: { p50: 1.8, p90: 4.6 }, wholeTrade: { p50: 4.8, p90: 11.3 } },
  ...over,
});

const cup = (): HistoricalKindStats => ({
  key: 'cup-with-handle', titleVi: 'Cốc tay cầm', episodes: 9, clusters: 8, skipped: 0, censored: 0, ratesShown: false,
  countsText: '9 lần trong 3 năm — chưa đủ mẫu để tính tỉ lệ', outcomes: [], noClearEdge: false,
});

const bearTrap = (): HistoricalKindStats => donchian({
  key: 'bear-trap', titleVi: 'Sau bẫy giảm giá (giá lấy lại hỗ trợ)', episodes: 271, clusters: 57, failedBreakout: null, noClearEdge: false, noClearEdgeText: null,
  outcomes: [
    outcome('reached-2r', 'đạt +2R trước khi chạm cắt lỗ', 102, 37.6, 26.2, 50.6),
    outcome('stopped-first', 'chạm cắt lỗ trước', 112, 41.3, 29.5, 54.3),
    outcome('timeout', 'hết hạn, không chạm cả hai', 57, 21.0, 12.5, 33.3),
  ],
});

const stats = (over: Partial<HistoricalStats> = {}): HistoricalStats => ({
  label: 'Tần suất lịch sử của mẫu này (không phải xác suất)', runDate: '2026-11-28T00:00:00', windowStart: '2023-11-29T00:00:00', windowEnd: '2026-11-27T00:00:00',
  universe: '30 mã VN30 hiện tại', method: 'Quy ước: vào ở giá mở cửa phiên sau; mục tiêu = +2R.',
  caveats: ['Chỉ một chu kỳ thị trường.', 'Rổ VN30 hiện tại, thiên lệch sống sót.', 'Sự kiện dồn cụm theo ngày.', 'Biên độ ±7%.'],
  isStale: false, staleWarning: null, kinds: [cup(), donchian(), donchian({ key: 'donchian-55', titleVi: 'Khi giá vượt đỉnh 55 phiên' }), bearTrap()],
  ...over,
});

describe('PatternStatsCardComponent: tần suất lịch sử của mẫu giá', () => {
  let fixture: ComponentFixture<PatternStatsCardComponent>;
  const el = () => fixture.nativeElement as HTMLElement;
  const q = (id: string, root: ParentNode = el()) => root.querySelector(`[data-testid="${id}"]`) as HTMLElement | null;
  const qa = (id: string, root: ParentNode = el()) => Array.from(root.querySelectorAll(`[data-testid="${id}"]`)) as HTMLElement[];
  const flat = (e: Element | null) => (e?.textContent ?? '').replace(/\s+/g, ' ').trim();
  const kind = (key: string) => el().querySelector(`[data-testid="stats-kind"][data-key="${key}"]`) as HTMLElement;
  const show = (s: HistoricalStats | null | undefined, expand = true) => {
    fixture = TestBed.createComponent(PatternStatsCardComponent);
    fixture.componentInstance.stats = s;
    fixture.detectChanges();
    if (expand && s) { q('stats-toggle')!.click(); fixture.detectChanges(); }
  };

  beforeEach(() => TestBed.configureTestingModule({ imports: [PatternStatsCardComponent] }));
  afterEach(() => document.documentElement.classList.remove('dark'));

  it('renders nothing without stats (old backend)', () => {
    show(null);
    expect(q('stats-card')).toBeNull();
    show(undefined);
    expect(q('stats-card')).toBeNull();
  });

  it('is collapsed by default with a toggle titled "Khi giá vượt đỉnh 20 / 55 phiên"', () => {
    show(stats(), false);
    const toggle = q('stats-toggle')!;
    expect(flat(toggle)).toContain('Khi giá vượt đỉnh 20 / 55 phiên');
    expect(toggle.getAttribute('aria-expanded')).toBe('false');
    expect(q('stats-body')).toBeNull();
  });

  it('expands and collapses from the toggle and keeps aria-expanded in step', () => {
    show(stats(), false);
    q('stats-toggle')!.click(); fixture.detectChanges();
    expect(q('stats-toggle')!.getAttribute('aria-expanded')).toBe('true');
    expect(q('stats-body')).not.toBeNull();
    q('stats-toggle')!.click(); fixture.detectChanges();
    expect(q('stats-body')).toBeNull();
  });

  it('labels the numbers "tần suất lịch sử", never a bare probability', () => {
    show(stats());
    expect(flat(q('stats-label'))).toBe('Tần suất lịch sử của mẫu này (không phải xác suất)');
    expect(flat(el()).replace('không phải xác suất', '')).not.toMatch(/xác suất/i);
  });

  it('shows the three outcomes with percentage, 95% interval and count, in a fixed order', () => {
    show(stats());
    const lines = qa('stats-outcome', kind('donchian-20')).map(flat);
    expect(lines).toEqual([
      '17,6% (khoảng 95%: 10,2–28,6%) · đạt +2R trước khi chạm cắt lỗ · 73 lần',
      '21,0% (khoảng 95%: 12,8–32,3%) · chạm cắt lỗ trước · 87 lần',
      '61,4% (khoảng 95%: 49,3–72,3%) · hết hạn, không chạm cả hai · 255 lần',
    ]);
  });

  it('prints the sample size as episodes and clusters so the reader sees the effective n', () => {
    show(stats());
    expect(flat(q('stats-n', kind('donchian-20')))).toBe('415 lần độc lập, dồn thành 65 cụm ngày; bỏ qua 1, chưa đủ phiên quan sát 5');
  });

  it('prints the no-clear-edge line only where the server flagged it', () => {
    show(stats({ kinds: [donchian(), donchian({ key: 'donchian-55', noClearEdge: false, noClearEdgeText: null })] }));
    expect(flat(q('stats-no-edge', kind('donchian-20')))).toBe('Đạt +2R không nhiều hơn chạm cắt lỗ — không có lợi thế rõ ràng.');
    expect(q('stats-no-edge', kind('donchian-55'))).toBeNull();
  });

  it('trusts the server flag: text without noClearEdge is not shown, and a warning without isStale is not shown', () => {
    show(stats({ isStale: false, staleWarning: 'Cảnh báo lạc', kinds: [donchian({ noClearEdge: false, noClearEdgeText: 'Dòng lạc' })] }));
    expect(q('stats-no-edge')).toBeNull();
    expect(q('stats-stale')).toBeNull();
  });

  it('words the failed-breakout rate distinctly from hitting the stop, and hides it for the bear trap', () => {
    show(stats());
    expect(flat(q('stats-failed-breakout', kind('donchian-20')))).toBe('52,5% (khoảng 95%: 40,6–64,2%) · đóng cửa quay lại dưới đỉnh cũ trong 5 phiên (thành bẫy phá vỡ) · 218 lần');
    expect(q('stats-failed-breakout', kind('bear-trap'))).toBeNull();
  });

  it('shows p50 and p90 side by side for the first two sessions and the whole trade', () => {
    show(stats());
    const t = flat(q('stats-excursion', kind('donchian-20')));
    expect(t).toContain('ngoài lãi, thường giảm bao nhiêu');
    expect(t).toContain('2 phiên đầu: p50 1,8% · p90 4,6%');
    expect(t).toContain('cả lệnh: p50 4,8% · p90 11,3%');
  });

  it('explains p50 and p90 in plain words', () => {
    show(stats());
    expect(flat(q('stats-excursion-legend'))).toContain('p50');
    expect(flat(q('stats-excursion-legend'))).toContain('p90');
  });

  it('shows a kind below the sample threshold as a count in words: no percentage, no outcome lines, no success ratio', () => {
    show(stats());
    const c = kind('cup-with-handle');
    expect(flat(q('stats-counts', c))).toBe('9 lần trong 3 năm — chưa đủ mẫu để tính tỉ lệ');
    expect(qa('stats-outcome', c).length).toBe(0);
    expect(q('stats-excursion', c)).toBeNull();
    expect(flat(c)).not.toContain('%');
    expect(flat(c)).not.toMatch(/\d\s*\/\s*\d/);
  });

  it('shows the window, the universe and the run date', () => {
    show(stats());
    const t = flat(q('stats-meta'));
    expect(t).toContain('30 mã VN30 hiện tại');
    expect(t).toContain('29/11/2023');
    expect(t).toContain('27/11/2026');
    expect(t).toContain('28/11/2026');
  });

  it('lists every caveat and the method', () => {
    show(stats());
    expect(qa('stats-caveat').map(flat)).toEqual(['Chỉ một chu kỳ thị trường.', 'Rổ VN30 hiện tại, thiên lệch sống sót.', 'Sự kiện dồn cụm theo ngày.', 'Biên độ ±7%.']);
    expect(flat(q('stats-method'))).toContain('mục tiêu = +2R');
  });

  it('shows the stale warning as an alert, and only when stale', () => {
    show(stats({ isStale: true, staleWarning: 'Số liệu chạy ngày 28/11/2026, đã quá 180 ngày: cần chạy lại back-test.' }));
    const w = q('stats-stale')!;
    expect(w.getAttribute('role')).toBe('alert');
    expect(flat(w)).toContain('đã quá 180 ngày');
    show(stats());
    expect(q('stats-stale')).toBeNull();
  });

  it('renders server strings as text, never as markup', () => {
    show(stats({ label: '<img src=x onerror=alert(1)>', kinds: [donchian({ titleVi: '<b id="pwn">x</b>' })] }));
    expect(el().querySelector('img')).toBeNull();
    expect(el().querySelector('#pwn')).toBeNull();
    expect(flat(q('stats-label'))).toBe('<img src=x onerror=alert(1)>');
  });

  // ---------------- tương phản AA trên nền thật, cả hai giao diện

  const channels = (css: string): [number, number, number, number] => {
    const m = css.match(/^rgba?\(\s*([\d.]+)[,\s]+([\d.]+)[,\s]+([\d.]+)(?:\s*[,/]\s*([\d.]+%?))?\s*\)$/);
    if (!m) throw new Error(`Không đọc được màu: ${css}`);
    const a = m[4] === undefined ? 1 : m[4].endsWith('%') ? parseFloat(m[4]) / 100 : parseFloat(m[4]);
    return [Math.round(+m[1]), Math.round(+m[2]), Math.round(+m[3]), a];
  };

  const effectiveBackground = (node: Element, base: string): string => {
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
    it(`every text in the expanded card, including the stale alert, reads at 4.5:1 or more in the ${dark ? 'dark' : 'light'} theme`, () => {
      document.documentElement.classList.toggle('dark', dark);
      const page = dark ? getComputedStyle(document.documentElement).getPropertyValue('--dm-page').trim() : '#ffffff';
      expect(page).withContext('nền trang').toMatch(/^#[0-9a-f]{6}$/i);
      show(stats({ isStale: true, staleWarning: 'Số liệu đã quá 180 ngày.' }));
      const host = document.createElement('div');
      host.style.background = page;
      document.body.appendChild(host);
      host.appendChild(el());

      const failures: string[] = [];
      let measured = 0;
      for (const node of Array.from(el().querySelectorAll('*'))) {
        const hasOwnText = Array.from(node.childNodes).some(n => n.nodeType === Node.TEXT_NODE && (n.textContent ?? '').trim());
        if (!hasOwnText) continue;
        const bg = effectiveBackground(node, page);
        const [r, g, b, a] = channels(getComputedStyle(node).color);
        const fg = blendOver([r, g, b] as Rgb, a, bg);
        measured++;
        const ratio = contrastRatio(fg, bg);
        if (ratio < 4.5) failures.push(`${node.tagName}.${(node as HTMLElement).className} ${fg} trên ${bg} = ${ratio.toFixed(2)}`);
      }
      host.remove();
      expect(measured).withContext('phải đo được nhiều phần tử chữ').toBeGreaterThan(20);
      expect(failures).withContext(failures.join('\n')).toEqual([]);
      expect(toHex(parseHex(page))).toBe(page.toLowerCase());
    });
  }
});
