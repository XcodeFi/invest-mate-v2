import { ComponentFixture, TestBed } from '@angular/core/testing';
import { CurrentScenario, CurrentScenarioState, OutcomeStat, ScenarioHistoricalMatch } from '../../core/services/market-data.service';
import { blendOver, contrastRatio, Rgb } from '../theme/contrast';
import { CurrentScenarioCardComponent } from './current-scenario-card.component';

const outcome = (key: string, labelVi: string, count: number, pct: number, low95: number, high95: number): OutcomeStat => ({ key, labelVi, count, pct, low95, high95 });

const bullishMatch = (over: Partial<ScenarioHistoricalMatch> = {}): ScenarioHistoricalMatch => ({
  label: 'Tần suất lịch sử của những lần cùng trạng thái và cùng nhóm tuổi (không phải xác suất)', bucket: '0', universe: '30 mã VN30 hiện tại',
  runDate: '2026-11-28T00:00:00', windowStart: '2023-11-29T00:00:00', windowEnd: '2026-11-27T00:00:00', isStale: false, staleWarning: null,
  episodes: 415, clusters: 65, ratesShown: true, countsText: null,
  outcomes: [
    outcome('reached-2r', 'đạt +2R (tính từ giá vào) trước khi chạm mức làm kịch bản sai', 73, 17.6, 10.2, 28.6),
    outcome('stopped-first', 'chạm mức làm kịch bản sai trước', 87, 21.0, 12.8, 32.3),
    outcome('timeout', 'hết hạn 20 phiên, không chạm cả hai', 255, 61.4, 49.3, 72.3),
  ],
  noClearEdge: true, noClearEdgeText: 'Đạt +2R không nhiều hơn chạm mức sai — không có lợi thế rõ ràng.',
  adverseExcursion: { labelVi: 'ngoài lãi, thường giảm bao nhiêu', twoSessions: { p50: 1.8, p90: 4.6 }, wholeTrade: { p50: 4.8, p90: 11.3 } },
  forwardChanges: [], closedBelowEntryAt10: null, maxFurtherDrop: null, becameBearTrap: null,
  ...over,
});

const bearishMatch = (over: Partial<ScenarioHistoricalMatch> = {}): ScenarioHistoricalMatch => bullishMatch({
  outcomes: [], noClearEdge: false, noClearEdgeText: null, adverseExcursion: null,
  forwardChanges: [
    { sessions: 5, labelVi: 'Sau 5 phiên', p10: -4.1, p50: -0.6, p90: 3.2 },
    { sessions: 10, labelVi: 'Sau 10 phiên', p10: -6.5, p50: -1.2, p90: 5.0 },
    { sessions: 20, labelVi: 'Sau 20 phiên', p10: -9.8, p50: -2.4, p90: 7.7 },
  ],
  closedBelowEntryAt10: outcome('closed-below-entry-at-10', 'đóng cửa dưới giá vào sau 10 phiên', 55, 55.0, 40.0, 69.1),
  maxFurtherDrop: { p50: 3.3, p90: 9.9 },
  becameBearTrap: outcome('became-bear-trap', 'đóng cửa lại trên đáy trong 5 phiên (thành bẫy giảm giá)', 30, 30.0, 17.0, 47.0),
  ...over,
});

const state = (over: Partial<CurrentScenarioState> = {}): CurrentScenarioState => ({
  key: 'breakout-55', titleVi: 'Vừa vượt đỉnh 55 phiên', definition: 'Giá đóng cửa vượt đỉnh cao nhất của 55 phiên trước (nến phá vỡ đầu tiên).',
  signalDate: '2026-11-25T00:00:00', ageSessions: 2, bucket: '1-5', level: 100.4, invalidationLevel: 100.4,
  invalidationRule: 'Kịch bản sai (thành bẫy tăng giá) nếu đóng cửa dưới 100,4; còn 3 phiên theo dõi.', sessionsLeftInWindow: 3,
  historicalMatch: bullishMatch({ bucket: '1-5' }), historicalMatchNote: null,
  ownEpisodes: { count: 2, dates: ['2026-05-04T00:00:00', '2025-12-10T00:00:00'], note: 'Số lần trong chuỗi giá đã lưu (khoảng 3 năm): quá ít để tính tỉ lệ nên chỉ đếm.' },
  ...over,
});

const scenario = (over: Partial<CurrentScenario> = {}): CurrentScenario => ({
  label: 'Kịch bản hiện tại so với lịch sử', asOfDate: '2026-11-27T00:00:00', isVn30: true, vn30Note: null, reason: null, reasonText: null,
  states: [state()], caveats: ['Chỉ một chu kỳ thị trường.', 'Rổ VN30 hiện tại, thiên lệch sống sót.'],
  disclaimer: 'Đây là tần suất lịch sử của những lần trước, không phải xác suất hay dự đoán, và không phải tín hiệu mua hay bán.',
  ...over,
});

describe('CurrentScenarioCardComponent: Kịch bản hiện tại so với lịch sử', () => {
  let fixture: ComponentFixture<CurrentScenarioCardComponent>;
  const el = () => fixture.nativeElement as HTMLElement;
  const q = (id: string, root: ParentNode = el()) => root.querySelector(`[data-testid="${id}"]`) as HTMLElement | null;
  const qa = (id: string, root: ParentNode = el()) => Array.from(root.querySelectorAll(`[data-testid="${id}"]`)) as HTMLElement[];
  const flat = (e: Element | null) => (e?.textContent ?? '').replace(/\s+/g, ' ').trim();
  const show = (s: CurrentScenario | null | undefined) => {
    fixture = TestBed.createComponent(CurrentScenarioCardComponent);
    fixture.componentInstance.scenario = s;
    fixture.detectChanges();
  };

  beforeEach(() => TestBed.configureTestingModule({ imports: [CurrentScenarioCardComponent] }));
  afterEach(() => document.documentElement.classList.remove('dark'));

  it('renders nothing without a scenario (old backend)', () => {
    show(null);
    expect(q('scenario-card')).toBeNull();
    show(undefined);
    expect(q('scenario-card')).toBeNull();
  });

  it('titles the card "Kịch bản hiện tại so với lịch sử" and shows the as-of session', () => {
    show(scenario());
    expect(flat(q('scenario-title'))).toBe('Kịch bản hiện tại so với lịch sử');
    expect(flat(q('scenario-asof'))).toBe('Tính đến phiên 27/11/2026');
  });

  it('with no scenario shows the reason text and no state block', () => {
    show(scenario({ states: [], reason: 'no-scenario', reasonText: 'Hiện không ở kịch bản nào có thống kê.' }));
    expect(flat(q('scenario-reason'))).toBe('Hiện không ở kịch bản nào có thống kê.');
    expect(qa('scenario-state').length).toBe(0);
  });

  it('shows each state with its title, signal date, age and exact definition', () => {
    show(scenario());
    const s = qa('scenario-state')[0];
    expect(s.getAttribute('data-key')).toBe('breakout-55');
    expect(flat(q('scenario-state-title', s))).toBe('Vừa vượt đỉnh 55 phiên');
    expect(flat(q('scenario-state-age', s))).toBe('Tín hiệu ngày 25/11/2026, cách đây 2 phiên');
    expect(flat(q('scenario-definition', s))).toBe('Giá đóng cửa vượt đỉnh cao nhất của 55 phiên trước (nến phá vỡ đầu tiên).');
  });

  it('words age zero as "đúng phiên tín hiệu"', () => {
    show(scenario({ states: [state({ ageSessions: 0, bucket: '0' })] }));
    expect(flat(q('scenario-state-age'))).toBe('Tín hiệu ngày 25/11/2026, đúng phiên tín hiệu');
  });

  it('always prints the level and the invalidation level with the exact rule', () => {
    show(scenario());
    expect(flat(q('scenario-levels'))).toBe('Mức 100,4 · mức làm kịch bản sai 100,4');
    expect(flat(q('scenario-invalidation'))).toBe('Kịch bản sai (thành bẫy tăng giá) nếu đóng cửa dưới 100,4; còn 3 phiên theo dõi.');
  });

  it('shows up to two states each in its own block', () => {
    show(scenario({ states: [state(), state({ key: 'failed-breakout', titleVi: 'Bẫy tăng giá (phá vỡ thất bại)', historicalMatch: bearishMatch() })] }));
    expect(qa('scenario-state').map(s => s.getAttribute('data-key'))).toEqual(['breakout-55', 'failed-breakout']);
  });

  // ---------------- số liệu lịch sử

  it('shows the bullish match: label, three outcomes with 95% interval and count, no-edge line and adverse excursion', () => {
    show(scenario());
    const s = qa('scenario-state')[0];
    expect(flat(q('scenario-match-label', s))).toBe('Tần suất lịch sử của những lần cùng trạng thái và cùng nhóm tuổi (không phải xác suất)');
    expect(qa('scenario-outcome', s).map(flat)).toEqual([
      '17,6% (khoảng 95%: 10,2–28,6%) · đạt +2R (tính từ giá vào) trước khi chạm mức làm kịch bản sai · 73 lần',
      '21,0% (khoảng 95%: 12,8–32,3%) · chạm mức làm kịch bản sai trước · 87 lần',
      '61,4% (khoảng 95%: 49,3–72,3%) · hết hạn 20 phiên, không chạm cả hai · 255 lần',
    ]);
    expect(flat(q('scenario-no-edge', s))).toBe('Đạt +2R không nhiều hơn chạm mức sai — không có lợi thế rõ ràng.');
    expect(flat(q('scenario-excursion', s))).toBe('ngoài lãi, thường giảm bao nhiêu: 2 phiên đầu: p50 1,8% · p90 4,6%; cả lệnh: p50 4,8% · p90 11,3%');
  });

  it('prints the sample size as episodes and clusters, and the run window and universe', () => {
    show(scenario());
    const s = qa('scenario-state')[0];
    expect(flat(q('scenario-match-n', s))).toBe('415 lần độc lập, dồn thành 65 cụm ngày · nhóm tuổi 1-5');
    expect(flat(q('scenario-match-meta', s))).toBe('30 mã VN30 hiện tại · dữ liệu 29/11/2023–27/11/2026 · chạy ngày 28/11/2026');
  });

  it('shows the bearish match as forward changes, the share below the entry, the max further drop and the bear-trap share', () => {
    show(scenario({ states: [state({ key: 'breakdown-20', historicalMatch: bearishMatch() })] }));
    const s = qa('scenario-state')[0];
    expect(qa('scenario-forward', s).map(flat)).toEqual([
      'Sau 5 phiên: p10 −4,1% · p50 −0,6% · p90 +3,2%',
      'Sau 10 phiên: p10 −6,5% · p50 −1,2% · p90 +5,0%',
      'Sau 20 phiên: p10 −9,8% · p50 −2,4% · p90 +7,7%',
    ]);
    expect(flat(q('scenario-below-entry', s))).toBe('55,0% (khoảng 95%: 40,0–69,1%) · đóng cửa dưới giá vào sau 10 phiên · 55 lần');
    expect(flat(q('scenario-max-drop', s))).toBe('Giảm thêm tối đa trong 20 phiên: p50 3,3% · p90 9,9%');
    expect(flat(q('scenario-became-trap', s))).toBe('30,0% (khoảng 95%: 17,0–47,0%) · đóng cửa lại trên đáy trong 5 phiên (thành bẫy giảm giá) · 30 lần');
    expect(qa('scenario-outcome', s).length).toBe(0);
  });

  it('under the threshold shows the count in words only: no percentage, no outcome lines', () => {
    show(scenario({ states: [state({ historicalMatch: bullishMatch({ ratesShown: false, episodes: 9, clusters: 8, countsText: '9 lần trong 3 năm — chưa đủ mẫu để tính tỉ lệ', outcomes: [], adverseExcursion: null, noClearEdge: false, noClearEdgeText: null }) })] }));
    const s = qa('scenario-state')[0];
    expect(flat(q('scenario-counts', s))).toBe('9 lần trong 3 năm — chưa đủ mẫu để tính tỉ lệ');
    expect(qa('scenario-outcome', s).length).toBe(0);
    expect(flat(s)).not.toContain('%');
  });

  it('without a match shows the note and no numbers', () => {
    show(scenario({ states: [state({ historicalMatch: null, historicalMatchNote: 'Chưa có số liệu lịch sử cho kịch bản này.' })] }));
    const s = qa('scenario-state')[0];
    expect(flat(q('scenario-match-note', s))).toBe('Chưa có số liệu lịch sử cho kịch bản này.');
    expect(q('scenario-match-label', s)).toBeNull();
  });

  it('shows the stale warning as an alert only when stale', () => {
    show(scenario({ states: [state({ historicalMatch: bullishMatch({ isStale: true, staleWarning: 'Số liệu chạy ngày 28/11/2026, đã quá 180 ngày: cần chạy lại back-test.' }) })] }));
    const w = q('scenario-stale')!;
    expect(w.getAttribute('role')).toBe('alert');
    expect(flat(w)).toContain('đã quá 180 ngày');
    show(scenario());
    expect(q('scenario-stale')).toBeNull();
  });

  it('trusts the server flags: a no-edge text without the flag is not shown', () => {
    show(scenario({ states: [state({ historicalMatch: bullishMatch({ noClearEdge: false, noClearEdgeText: 'Dòng lạc' }) })] }));
    expect(q('scenario-no-edge')).toBeNull();
  });

  it('a warning text without the stale flag is not shown', () => {
    show(scenario({ states: [state({ historicalMatch: bullishMatch({ isStale: false, staleWarning: 'Cảnh báo lạc.' }) })] }));
    expect(q('scenario-stale')).toBeNull();
  });

  // ---------------- các lần trước của chính mã, và bấm ngày để tới biểu đồ

  it('lists the symbol\'s own earlier episodes as a count and clickable dates, with no outcome split', () => {
    show(scenario());
    const s = qa('scenario-state')[0];
    expect(flat(q('scenario-own-count', s))).toBe('Chính mã này: 2 lần trước ở kịch bản này');
    expect(qa('scenario-own-date', s).map(flat)).toEqual(['04/05/2026', '10/12/2025']);
    expect(flat(q('scenario-own-note', s))).toContain('quá ít để tính tỉ lệ');
    expect(flat(q('scenario-own', s))).not.toContain('%');
  });

  it('clicking an own-episode date emits that date so the chart can focus on it', () => {
    show(scenario());
    const emitted: string[] = [];
    fixture.componentInstance.dateSelected.subscribe(d => emitted.push(d));

    qa('scenario-own-date')[1].click();

    expect(emitted).toEqual(['2025-12-10T00:00:00']);
  });

  it('own-episode dates are buttons with an accessible name that says where they lead', () => {
    show(scenario());
    const b = qa('scenario-own-date')[0];
    expect(b.tagName).toBe('BUTTON');
    expect(b.getAttribute('aria-label')).toBe('Xem biểu đồ quanh ngày 04/05/2026');
  });

  it('words a single earlier episode as one, not as none', () => {
    show(scenario({ states: [state({ ownEpisodes: { count: 1, dates: ['2026-05-04T00:00:00'], note: 'x' } })] }));
    expect(flat(q('scenario-own-count'))).toBe('Chính mã này: 1 lần trước ở kịch bản này');
  });

  it('says there is no earlier episode when the count is zero', () => {
    show(scenario({ states: [state({ ownEpisodes: { count: 0, dates: [], note: 'x' } })] }));
    expect(flat(q('scenario-own-count'))).toBe('Chính mã này: chưa có lần nào trước đó trong chuỗi giá đã lưu');
    expect(qa('scenario-own-date').length).toBe(0);
  });

  // ---------------- giới hạn, lời nhắc, an toàn

  it('shows the VN30 note when the symbol is not in VN30', () => {
    show(scenario({ isVn30: false, vn30Note: 'Số liệu từ rổ VN30; mã này không thuộc VN30.' }));
    expect(flat(q('scenario-vn30-note'))).toBe('Số liệu từ rổ VN30; mã này không thuộc VN30.');
    show(scenario());
    expect(q('scenario-vn30-note')).toBeNull();
  });

  it('lists every caveat and the disclaimer', () => {
    show(scenario());
    expect(qa('scenario-caveat').map(flat)).toEqual(['Chỉ một chu kỳ thị trường.', 'Rổ VN30 hiện tại, thiên lệch sống sót.']);
    expect(flat(q('scenario-disclaimer'))).toBe('Đây là tần suất lịch sử của những lần trước, không phải xác suất hay dự đoán, và không phải tín hiệu mua hay bán.');
  });

  it('never states a probability, prediction or verdict outside the negating disclaimer and label', () => {
    show(scenario());
    const text = flat(el()).replace('không phải xác suất hay dự đoán', '').replace('(không phải xác suất)', '');
    expect(text).not.toMatch(/xác suất|dự đoán|khuyến nghị mua/i);
  });

  it('renders server strings as text, never as markup', () => {
    show(scenario({ label: '<img src=x onerror=alert(1)>', states: [state({ titleVi: '<b id="pwn">x</b>' })] }));
    expect(el().querySelector('img')).toBeNull();
    expect(el().querySelector('#pwn')).toBeNull();
    expect(flat(q('scenario-title'))).toBe('<img src=x onerror=alert(1)>');
  });

  // ---------------- tương phản AA trên nền thật, cả hai giao diện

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
    it(`every text in the card, bullish and bearish blocks and the stale alert, reads at 4.5:1 or more in the ${dark ? 'dark' : 'light'} theme`, () => {
      document.documentElement.classList.toggle('dark', dark);
      const page = dark ? getComputedStyle(document.documentElement).getPropertyValue('--dm-page').trim() : '#ffffff';
      expect(page).withContext('nền trang').toMatch(/^#[0-9a-f]{6}$/i);
      show(scenario({ states: [
        state({ historicalMatch: bullishMatch({ isStale: true, staleWarning: 'Số liệu đã quá 180 ngày.' }) }),
        state({ key: 'breakdown-20', historicalMatch: bearishMatch() }),
        state({ key: 'bear-trap', historicalMatch: null, historicalMatchNote: 'Chưa có số liệu lịch sử cho kịch bản này.' }),
      ], isVn30: false, vn30Note: 'Số liệu từ rổ VN30; mã này không thuộc VN30.' }));
      const host = document.createElement('div');
      host.style.background = page;
      document.body.appendChild(host);
      host.appendChild(el());
      el().querySelectorAll('details').forEach(d => (d.open = true));

      const failures: string[] = [];
      let measured = 0;
      for (const node of Array.from(el().querySelectorAll('*'))) {
        const hasText = Array.from(node.childNodes).some(n => n.nodeType === Node.TEXT_NODE && (n.textContent ?? '').trim());
        if (!hasText) continue;
        const bg = background(node, page);
        const [r, g, b, a] = channels(getComputedStyle(node).color);
        const fg = blendOver([r, g, b] as Rgb, a, bg);
        measured++;
        const ratio = contrastRatio(fg, bg);
        if (ratio < 4.5) failures.push(`${node.tagName}.${(node as HTMLElement).className} ${fg} trên ${bg} = ${ratio.toFixed(2)}`);
      }
      host.remove();
      expect(measured).withContext('phải đo được nhiều phần tử chữ').toBeGreaterThan(40);
      expect(failures).withContext(failures.join('\n')).toEqual([]);
    });
  }
});
