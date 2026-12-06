import { TestBed } from '@angular/core/testing';
import { Config, Driver } from 'driver.js';
import { NotificationService } from './notification.service';
import { TOUR_DRIVER, TourService } from './tour.service';
import { TOURS } from '../../shared/tour/tour-config';
import { RISK_TABS } from '../../features/risk-dashboard/risk-tabs';

describe('TourService: bước nằm ở tab đang ẩn', () => {
  let configs: Config[];
  let host: HTMLElement;
  let service: TourService;
  const steps = () => TOURS['risk-dashboard'].steps;
  const addAnchor = (anchor: string, hidden: boolean) => {
    const el = document.createElement('div');
    el.setAttribute('data-tour', anchor);
    el.textContent = anchor;
    if (hidden) el.style.display = 'none';
    host.appendChild(el);
    return el;
  };

  beforeEach(() => {
    configs = [];
    host = document.createElement('div');
    document.body.appendChild(host);
    const fake = (config: Config): Driver => { configs.push(config); return { drive: () => {}, destroy: () => {} } as unknown as Driver; };
    TestBed.configureTestingModule({
      providers: [{ provide: TOUR_DRIVER, useValue: fake }, { provide: NotificationService, useValue: jasmine.createSpyObj('NotificationService', ['info']) }]
    });
    service = TestBed.inject(TourService);
  });
  afterEach(() => host.remove());

  it('mỗi bước gắn tab của tour rủi ro là một tab có thật của trang', () => {
    const tabs = steps().map(s => s.tab).filter((t): t is string => !!t);

    expect(tabs.length).toBeGreaterThan(0);
    for (const t of tabs) expect(RISK_TABS.map(x => x.key as string)).toContain(t);
    expect(steps().find(s => s.anchor.endsWith('profile-setup'))!.tab).toBe('profile');
    expect(steps().find(s => s.anchor.endsWith('stress'))!.tab).toBe('profile');
    expect(steps().find(s => s.anchor.endsWith('health'))!.tab).toBe('overview');
  });

  it('có hàm hiện tab: bước ở tab ẩn vẫn vào tour, và hiện đúng tab ngay trước khi tour chỉ vào', () => {
    const shown: string[] = [];
    service.registerTabActivator(t => shown.push(t));
    for (const s of steps()) addAnchor(s.anchor, !!s.tab && s.tab !== 'overview');

    expect(service.start('risk-dashboard')).toBeTrue();

    const cfgSteps = configs[0].steps!;
    expect(cfgSteps.length).toBe(steps().length);
    const stress = cfgSteps[steps().findIndex(s => s.tab === 'profile')];
    (stress.onHighlightStarted as () => void)();
    expect(shown).toEqual(['profile']);
  });

  it('không có hàm hiện tab thì bước ở tab ẩn bị bỏ qua như trước', () => {
    for (const s of steps()) addAnchor(s.anchor, !!s.tab && s.tab !== 'overview');

    service.start('risk-dashboard');

    expect(configs[0].steps!.length).toBe(steps().filter(s => !s.tab || s.tab === 'overview').length);
  });

  it('huỷ đăng ký thì hàm hiện tab không còn được gọi', () => {
    const shown: string[] = [];
    const off = service.registerTabActivator(t => shown.push(t));
    off();
    for (const s of steps()) addAnchor(s.anchor, !!s.tab && s.tab !== 'overview');

    service.start('risk-dashboard');

    expect(configs[0].steps!.some(s => s.onHighlightStarted)).toBeFalse();
  });
});
