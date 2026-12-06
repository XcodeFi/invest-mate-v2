import { NgZone } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Config, Driver } from 'driver.js';
import { NotificationService } from './notification.service';
import { TOUR_DRIVER, TourService } from './tour.service';
import { TOURS } from '../../shared/tour/tour-config';
import { blendOver, contrastRatio } from '../../shared/theme/contrast';

describe('TourService', () => {
  let configs: Config[];
  let drives: number;
  let destroys: number;
  let host: HTMLElement;
  let notifications: jasmine.SpyObj<NotificationService>;
  let service: TourService;

  let zoneAtCreate: boolean[];
  let zoneAtDrive: boolean[];
  const fakeFactory = (config: Config): Driver => {
    configs.push(config);
    zoneAtCreate.push(NgZone.isInAngularZone());
    return { drive: () => { drives++; zoneAtDrive.push(NgZone.isInAngularZone()); }, destroy: () => { destroys++; config.onDestroyed?.(undefined, undefined as never, undefined as never); } } as unknown as Driver;
  };
  const anchors = () => TOURS['trade-plan'].steps.map(s => s.anchor);
  const addAnchor = (anchor: string, style = ''): HTMLElement => {
    const el = document.createElement('div');
    el.setAttribute('data-tour', anchor);
    el.style.cssText = style;
    el.textContent = anchor;
    host.appendChild(el);
    return el;
  };

  beforeEach(() => {
    configs = []; drives = 0; destroys = 0; zoneAtCreate = []; zoneAtDrive = [];
    host = document.createElement('div');
    document.body.appendChild(host);
    notifications = jasmine.createSpyObj('NotificationService', ['info']);
    TestBed.configureTestingModule({
      providers: [{ provide: TOUR_DRIVER, useValue: fakeFactory }, { provide: NotificationService, useValue: notifications }]
    });
    service = TestBed.inject(TourService);
  });
  afterEach(() => host.remove());

  it('creates and drives the driver outside the Angular zone, so its DOM observers never trigger app-wide change detection', () => {
    anchors().forEach(a => addAnchor(a));

    TestBed.inject(NgZone).run(() => service.start('trade-plan'));

    expect(zoneAtCreate).toEqual([false]);
    expect(zoneAtDrive).toEqual([false]);
  });

  it('keeps the "chưa sẵn sàng" toast inside the Angular zone, because it changes Angular state', () => {
    let toastInZone: boolean | undefined;
    notifications.info.and.callFake(() => { toastInZone = NgZone.isInAngularZone(); });

    TestBed.inject(NgZone).run(() => service.start('trade-plan'));

    expect(toastInZone).toBeTrue();
  });

  it('returns false and opens nothing for an unknown tour id', () => {
    expect(service.start('khong-co')).toBeFalse();
    expect(drives).toBe(0);
    expect(notifications.info).not.toHaveBeenCalled();
  });

  it('opens the tour with every visible anchor, in order, with Vietnamese button labels and Esc/close allowed', () => {
    anchors().forEach(a => addAnchor(a));

    expect(service.start('trade-plan')).toBeTrue();

    expect(drives).toBe(1);
    const c = configs[0];
    expect(c.steps!.map(s => (s.element as HTMLElement).getAttribute('data-tour'))).toEqual(anchors());
    expect(c.steps![0].popover!.title).toBe(TOURS['trade-plan'].steps[0].title);
    expect(c.steps![0].popover!.description).toBe(TOURS['trade-plan'].steps[0].body);
    expect([c.nextBtnText, c.prevBtnText, c.doneBtnText]).toEqual(['Tiếp', 'Quay lại', 'Xong']);
    expect(c.allowClose).toBeTrue();
    expect(c.allowKeyboardControl).toBeTrue();
    expect(c.showProgress).toBeTrue();
  });

  it('skips a step whose anchor is missing or hidden, warning once per anchor even across starts', () => {
    const warn = spyOn(console, 'warn');
    anchors().forEach((a, i) => { if (i !== 2) addAnchor(a, i === 3 ? 'display:none' : ''); });

    service.start('trade-plan');
    service.start('trade-plan');

    expect(configs[0].steps!.length).toBe(anchors().length - 2);
    expect(configs[0].steps!.map(s => (s.element as HTMLElement).getAttribute('data-tour'))).not.toContain(anchors()[2]);
    expect(configs[0].steps!.map(s => (s.element as HTMLElement).getAttribute('data-tour'))).not.toContain(anchors()[3]);
    expect(warn).toHaveBeenCalledTimes(2);
  });

  it('skips an anchor that has a box but visibility:hidden', () => {
    spyOn(console, 'warn');
    anchors().forEach((a, i) => addAnchor(a, i === 1 ? 'visibility:hidden' : ''));

    service.start('trade-plan');

    const shown = configs[0].steps!.map(s => (s.element as HTMLElement).getAttribute('data-tour'));
    expect(shown).not.toContain(anchors()[1]);
    expect(shown.length).toBe(anchors().length - 1);
  });

  it('shows "Trang chưa sẵn sàng" instead of an empty tour when no step is visible', () => {
    expect(service.start('trade-plan')).toBeFalse();

    expect(drives).toBe(0);
    expect(notifications.info).toHaveBeenCalledTimes(1);
    expect(notifications.info.calls.mostRecent().args[1]).toContain('Trang chưa sẵn sàng');
    expect(notifications.info.calls.mostRecent().args[1]).toContain('bấm Hướng dẫn trang này lại');
  });

  it('returns focus to the opener when the tour is destroyed (Esc or close)', () => {
    anchors().forEach(a => addAnchor(a));
    const opener = document.createElement('button');
    host.appendChild(opener);
    spyOn(opener, 'focus');

    service.start('trade-plan', opener);
    configs[0].onDestroyed!(undefined, undefined as never, undefined as never);

    expect(opener.focus).toHaveBeenCalledTimes(1);
  });

  it('destroys a tour that is still open exactly once before starting another, and does not refocus on the stale one', () => {
    anchors().forEach(a => addAnchor(a));
    const opener = document.createElement('button');
    host.appendChild(opener);
    const focus = spyOn(opener, 'focus');

    service.start('trade-plan', opener);
    service.start('trade-plan', opener);

    expect(destroys).toBe(1);
    expect(drives).toBe(2);
    expect(focus).toHaveBeenCalledTimes(1);   // chỉ từ lần huỷ cái cũ, không thêm lần nào nữa
  });

  it('clears the active tour when it closes, so a later start never destroys a stale instance', () => {
    anchors().forEach(a => addAnchor(a));

    service.start('trade-plan');
    configs[0].onDestroyed!(undefined, undefined as never, undefined as never);   // người dùng bấm Esc
    service.start('trade-plan');

    expect(destroys).toBe(0);
    expect(drives).toBe(2);
  });

  it('stop: huỷ tour đang chạy (isActive về false) và không làm gì khi không có tour', () => {
    expect(() => service.stop()).not.toThrow();
    anchors().forEach(a => addAnchor(a));
    service.start('trade-plan');
    expect(service.isActive).toBeTrue();
    service.stop();
    expect(service.isActive).toBeFalse();
    expect(destroys).toBe(1);
  });

  it('isActive: false trước khi mở, true khi một tour đang chạy, false lại sau khi đóng (để lớp phủ toàn màn hình biết có nên nhận Esc)', () => {
    anchors().forEach(a => addAnchor(a));

    expect(service.isActive).toBeFalse();
    service.start('trade-plan');
    expect(service.isActive).toBeTrue();
    configs[0].onDestroyed!(undefined, undefined as never, undefined as never);
    expect(service.isActive).toBeFalse();
  });
});

/** Khung thật: driver.js thật, CSS thật (driver.css + tour.css + dark-theme.css từ angular.json), đo chữ/nền của khung nổi ở cả hai chế độ. */
describe('TourService popover in a real frame', () => {
  let host: HTMLElement;
  const channels = (css: string): number[] => (css.match(/[\d.]+/g) ?? []).map(Number);
  const hex = (css: string, over: string): string => {
    const [r, g, b, a = 1] = channels(css);
    return blendOver([r, g, b], a, over);
  };

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [{ provide: NotificationService, useValue: jasmine.createSpyObj('N', ['info']) }] });
    host = document.createElement('div');
    document.body.appendChild(host);
  });
  afterEach(() => { host.remove(); document.documentElement.classList.remove('dark'); document.querySelectorAll('.driver-popover, .driver-overlay').forEach(e => e.remove()); });

  for (const dark of [false, true]) {
    it(`keeps every popover text and button at WCAG AA contrast in ${dark ? 'dark' : 'light'} mode and fits 400px`, async () => {
      document.documentElement.classList.toggle('dark', dark);
      for (let i = 0; i < 100 && dark && !getComputedStyle(document.documentElement).getPropertyValue('--dm-page').trim(); i++) await new Promise(r => setTimeout(r, 20));
      TOURS['trade-plan'].steps.forEach(s => { const el = document.createElement('div'); el.setAttribute('data-tour', s.anchor); el.textContent = 'x'; host.appendChild(el); });
      const service = TestBed.inject(TourService);

      expect(service.start('trade-plan')).toBeTrue();
      await new Promise(r => setTimeout(r, 50));

      const pop = document.querySelector('.driver-popover') as HTMLElement;
      expect(pop).withContext('khung nổi phải có').toBeTruthy();
      const popBg = hex(getComputedStyle(pop).backgroundColor, dark ? '#0b1220' : '#ffffff');
      const pairs: [string, string, string][] = [];
      for (const sel of ['.driver-popover-title', '.driver-popover-description', '.driver-popover-progress-text', '.driver-popover-close-btn']) {
        const e = pop.querySelector(sel) as HTMLElement;
        pairs.push([sel, hex(getComputedStyle(e).color, popBg), popBg]);
      }
      const close = pop.querySelector('.driver-popover-close-btn') as HTMLElement;
      const closeCss = getComputedStyle(close);
      expect([closeCss.width, closeCss.height]).withContext('nút đóng').toEqual(['44px', '44px']);
      for (const b of Array.from(pop.querySelectorAll('.driver-popover-footer-btn')) as HTMLElement[]) {
        const cs = getComputedStyle(b);
        pairs.push([`nút ${b.textContent}`, hex(cs.color, popBg), hex(cs.backgroundColor, popBg)]);
        expect(b.getBoundingClientRect().height).withContext('nút ' + b.textContent).toBeGreaterThanOrEqual(43.5);
      }
      for (const [name, fg, bg] of pairs) expect(contrastRatio(fg, bg)).withContext(`${name} ${fg} trên ${bg}`).toBeGreaterThanOrEqual(4.5);

      expect(pop.getBoundingClientRect().width).toBeLessThanOrEqual(320);
      (service as unknown as { active: Driver }).active.destroy();
    });
  }
});
