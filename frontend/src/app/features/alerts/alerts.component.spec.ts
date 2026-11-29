import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { AlertsComponent } from './alerts.component';
import { AlertRule, AlertService } from '../../core/services/alert.service';
import { PortfolioService } from '../../core/services/portfolio.service';
import { NotificationService } from '../../core/services/notification.service';

const rule = (over: Partial<AlertRule> = {}): AlertRule => ({
  id: 'r1', name: 'HHV vượt 12.5', alertType: 'PriceAlert', condition: 'Above', threshold: 12500, symbol: 'HHV', portfolioId: null,
  channel: 'InApp', isActive: true, lastTriggeredAt: null, createdAt: '2026-11-01T00:00:00Z', ...over,
});

describe('AlertsComponent: cảnh báo trung thực (FIFO #25 PR-A)', () => {
  let fixture: ComponentFixture<AlertsComponent>;
  let alerts: jasmine.SpyObj<AlertService>;
  let notif: jasmine.SpyObj<NotificationService>;
  const el = () => fixture.nativeElement as HTMLElement;
  const q = (id: string) => el().querySelector(`[data-testid="${id}"]`) as HTMLElement | null;
  const all = (id: string) => Array.from(el().querySelectorAll(`[data-testid="${id}"]`)) as HTMLElement[];

  function setup(rules: AlertRule[]) {
    alerts = jasmine.createSpyObj<AlertService>('AlertService', ['getRules', 'getHistory', 'createRule', 'updateRule', 'deleteRule', 'markAsRead']);
    alerts.getRules.and.returnValue(of(rules));
    alerts.getHistory.and.returnValue(of({ alerts: [], unreadCount: 0 }));
    alerts.updateRule.and.returnValue(of(void 0) as any);
    notif = jasmine.createSpyObj<NotificationService>('NotificationService', ['success', 'error', 'warning', 'info']);
    const portfolios = jasmine.createSpyObj<PortfolioService>('PortfolioService', ['getAll']);
    portfolios.getAll.and.returnValue(of([]) as any);
    TestBed.configureTestingModule({
      imports: [AlertsComponent],
      providers: [provideRouter([]), { provide: AlertService, useValue: alerts }, { provide: PortfolioService, useValue: portfolios }, { provide: NotificationService, useValue: notif }],
    });
    fixture = TestBed.createComponent(AlertsComponent);
    fixture.detectChanges();
  }
  afterEach(() => fixture?.destroy());

  it('a watching rule says exactly "Đang theo dõi — kiểm tra mỗi lần job giá chạy", never the bare word Active', () => {
    setup([rule({ isArmed: true })]);

    expect(q('alert-rule-status')!.textContent!.trim()).toBe('Đang theo dõi — kiểm tra mỗi lần job giá chạy');
    expect(el().textContent).not.toMatch(/\bActive\b|\bInactive\b/);
    expect(all('alert-rule-card')[0].getAttribute('data-state')).toBe('watching');
  });

  it('a rule from an older backend without isArmed counts as watching', () => {
    setup([rule()]);

    expect(all('alert-rule-card')[0].getAttribute('data-state')).toBe('watching');
  });

  it('a switched-off rule says Tạm tắt', () => {
    setup([rule({ isActive: false })]);

    expect(q('alert-rule-status')!.textContent!.trim()).toBe('Tạm tắt');
    expect(q('alert-rearm')).toBeNull();
  });

  it('a fired rule says it needs to be followed again and offers the rearm button', () => {
    setup([rule({ isArmed: false, lastTriggeredAt: '2026-11-30T09:05:00Z' })]);

    expect(q('alert-rule-status')!.textContent).toContain('Đã bắn: cần theo dõi lại');
    expect(all('alert-rule-card')[0].getAttribute('data-state')).toBe('fired');
    expect(q('alert-rearm')!.textContent!.trim()).toBe('Theo dõi lại');
    expect(q('alert-rule-meta')!.textContent).toContain('Kích hoạt lần cuối');
  });

  it('the rearm button sends rearm: true for that rule only and reloads', () => {
    setup([rule({ id: 'r9', isArmed: false })]);

    q('alert-rearm')!.click();

    expect(alerts.updateRule).toHaveBeenCalledOnceWith('r9', { rearm: true });
    expect(notif.success).toHaveBeenCalledOnceWith('Thành công', 'Đã theo dõi lại cảnh báo');
    expect(alerts.getRules).toHaveBeenCalledTimes(2);
  });

  it('a failed rearm shows an error and does not pretend', () => {
    setup([rule({ isArmed: false })]);
    alerts.updateRule.and.returnValue(throwError(() => new Error('x')) as any);

    q('alert-rearm')!.click();

    expect(notif.error).toHaveBeenCalled();
    expect(notif.success).not.toHaveBeenCalled();
  });

  it('shows when the job last checked, and says "chưa có giá mới" for a stale price', () => {
    setup([rule({ lastCheckedAt: '2026-11-30T09:05:00Z', lastCheckNote: 'stale' })]);

    expect(q('alert-rule-check')!.textContent).toMatch(/Kiểm tra lúc \d{2}\/\d{2} \d{2}:\d{2}: chưa có giá mới/);
  });

  it('says there is no price for the symbol, and a plain check time when everything is fine', () => {
    setup([rule({ id: 'a', lastCheckedAt: '2026-11-30T09:05:00Z', lastCheckNote: 'no_price' }), rule({ id: 'b', lastCheckedAt: '2026-11-30T09:05:00Z', lastCheckNote: 'ok' })]);

    const texts = all('alert-rule-check').map(n => n.textContent!);
    expect(texts[0]).toContain('chưa có giá của mã này');
    expect(texts[1]).toMatch(/^\s*Kiểm tra lúc \d{2}\/\d{2} \d{2}:\d{2}\s*$/);
  });

  it('the check text is exact for a fixed local timestamp, for every note', () => {
    const at = new Date(2026, 10, 30, 9, 5).toISOString();   // 30/11 09:05 giờ máy, không phụ thuộc múi giờ
    setup([
      rule({ id: 'a', lastCheckedAt: at, lastCheckNote: 'stale' }),
      rule({ id: 'b', lastCheckedAt: at, lastCheckNote: 'no_price' }),
      rule({ id: 'c', lastCheckedAt: at, lastCheckNote: 'ok' }),
      rule({ id: 'd', lastCheckedAt: at, lastCheckNote: 'not_applicable' }),
    ]);

    expect(all('alert-rule-check').map(n => n.textContent!.trim())).toEqual([
      'Kiểm tra lúc 30/11 09:05: chưa có giá mới',
      'Kiểm tra lúc 30/11 09:05: chưa có giá của mã này',
      'Kiểm tra lúc 30/11 09:05',
      'Kiểm tra lúc 30/11 09:05',
    ]);
  });

  it('a never-checked rule says so instead of inventing a time', () => {
    setup([rule()]);

    expect(q('alert-rule-check')!.textContent!.trim()).toBe('Chưa kiểm tra lần nào');
  });

  it('explains honestly that checks happen at price-job times, fire once, and real-time alerts belong to 24hmoney', () => {
    setup([rule()]);

    const t = q('alert-honest-note')!.textContent!;
    expect(t).toContain('mỗi lần job giá chạy');
    expect(t).toContain('không theo thời gian thực');
    expect(t).toContain('giá cũ thì không bắn');
    expect(t).toContain('một lần');
    expect(t).toContain('24hmoney');
  });

  it('the Email channel is gone from the create form and from the rule list', () => {
    setup([rule({ channel: 'Email' })]);
    (el().querySelector('button.bg-blue-600') as HTMLButtonElement).click();   // mở form tạo
    fixture.detectChanges();

    expect(el().textContent).not.toContain('Email');
    expect(el().querySelector('option[value="Email"]')).toBeNull();
    expect(q('alert-channel-fixed')!.textContent).toContain('Trong ứng dụng');
    expect(q('alert-rule-meta')!.textContent).toContain('Kênh: Trong app');
  });

  it('a new rule is created with the InApp channel', () => {
    setup([]);

    expect(fixture.componentInstance.newRule.channel).toBe('InApp');
  });

  /** Màu thật người xem thấy: nền bán trong suốt (chế độ tối) được hợp lại lên các lớp bên dưới, cuối cùng lên nền trang. */
  const contrast = (dark: boolean, node: HTMLElement, bgNode: HTMLElement): number => {
    const root = document.documentElement;
    const had = root.classList.contains('dark');
    root.classList.toggle('dark', dark);
    try {
      const parse = (c: string): number[] => (c.match(/[\d.]+/g) ?? []).map(Number);
      const lum = ([r, g, b]: number[]) => {
        const f = (v: number) => { const x = v / 255; return x <= 0.03928 ? x / 12.92 : Math.pow((x + 0.055) / 1.055, 2.4); };
        return 0.2126 * f(r) + 0.7152 * f(g) + 0.0722 * f(b);
      };
      const layers: number[][] = [];
      for (let e: HTMLElement | null = bgNode; e; e = e.parentElement) {
        const c = parse(getComputedStyle(e).backgroundColor);
        const alpha = c.length > 3 ? c[3] : 1;
        if (alpha > 0) layers.push([c[0], c[1], c[2], alpha]);
        if (alpha >= 1) break;
      }
      let base = dark ? [17, 24, 39] : [255, 255, 255];
      if (layers.length && layers[layers.length - 1][3] >= 1) base = layers.pop()!.slice(0, 3);
      for (const [r, g, b, a] of layers.reverse()) base = [r * a + base[0] * (1 - a), g * a + base[1] * (1 - a), b * a + base[2] * (1 - a)];
      const [hi, lo] = [lum(parse(getComputedStyle(node).color).slice(0, 3)), lum(base)].sort((x, y) => y - x);
      return (hi + 0.05) / (lo + 0.05);
    } finally { root.classList.toggle('dark', had); }
  };

  it('the status chips, the check line and the honest note meet AA contrast (4.5:1) in the light and the dark theme', () => {
    setup([rule({ id: 'w', isArmed: true, lastCheckedAt: '2026-11-30T09:05:00Z', lastCheckNote: 'stale' }), rule({ id: 'f', isArmed: false }), rule({ id: 'o', isActive: false })]);
    document.body.appendChild(el());

    const chips = all('alert-rule-status');
    const cards = all('alert-rule-card');
    chips.forEach((chip, i) => {
      expect(contrast(false, chip, chip)).withContext(`sáng, chip ${i}`).toBeGreaterThanOrEqual(4.5);
      expect(contrast(true, chip, chip)).withContext(`tối, chip ${i}`).toBeGreaterThanOrEqual(4.5);
    });
    cards.forEach((card, i) => {
      const check = card.querySelector('[data-testid="alert-rule-check"]') as HTMLElement;
      expect(contrast(false, check, card)).withContext(`sáng, dòng kiểm tra ${i}`).toBeGreaterThanOrEqual(4.5);
      expect(contrast(true, check, card)).withContext(`tối, dòng kiểm tra ${i}`).toBeGreaterThanOrEqual(4.5);
    });
    const note = q('alert-honest-note')!;
    expect(contrast(false, note, note)).toBeGreaterThanOrEqual(4.5);
    expect(contrast(true, note, note)).toBeGreaterThanOrEqual(4.5);
    el().remove();
  });

  it('does not overflow horizontally at 400px with the long status text', () => {
    setup([rule({ name: 'Một quy tắc có tên khá dài để thử tràn ngang', isArmed: true, lastCheckedAt: '2026-11-30T09:05:00Z', lastCheckNote: 'stale' })]);
    const host = el();
    host.style.width = '400px';
    host.style.display = 'block';
    document.body.appendChild(host);

    expect(host.scrollWidth).toBeLessThanOrEqual(host.clientWidth);
    host.remove();
  });
});
