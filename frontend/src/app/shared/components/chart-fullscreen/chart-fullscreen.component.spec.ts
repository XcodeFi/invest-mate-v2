import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ChartFullscreenComponent } from './chart-fullscreen.component';
import { TourService } from '../../../core/services/tour.service';
import { TaGroup } from '../../indicators/ta-group-layers';

@Component({
  standalone: true,
  imports: [ChartFullscreenComponent],
  template: `
    <div data-testid="before">trước</div>
    <app-chart-fullscreen #fs title="FPT" [group]="group" [readNowLines]="['RSI 55']">
      <div chartToolbar data-testid="bar"><button type="button" data-testid="bar-btn">Nhóm</button>
        <div role="group" class="flex flex-wrap gap-2" data-testid="chips"><span>A</span><span>B</span></div></div>
      <div data-testid="extra-row" style="height:60px;margin-bottom:8px;flex-shrink:0">hàng phụ</div>
      <div data-fs-chart data-testid="chart-slot">
        <div data-testid="indicator-chart-root" [style.height.px]="fs.chartHeight() ?? 200">biểu đồ</div>
        <ul data-testid="chart-notes" style="height:50px;margin-top:4px">ghi chú</ul>
      </div>
    </app-chart-fullscreen>
    <div data-testid="after" style="height:1500px">sau</div>
  `
})
class HostComponent {
  group: TaGroup | null = 'xu-huong';
}

describe('ChartFullscreenComponent', () => {
  let fixture: ComponentFixture<HostComponent>;
  let tour: { isActive: boolean; stop: jasmine.Spy };
  let wide: boolean;

  const el = () => fixture.nativeElement as HTMLElement;
  const q = (id: string) => el().querySelector(`[data-testid="${id}"]`) as HTMLElement | null;
  const dialog = () => el().querySelector('[role="dialog"]') as HTMLElement | null;
  const openBtn = () => q('fs-open') as HTMLButtonElement;
  const closeBtn = () => q('fs-close') as HTMLButtonElement;
  const shell = () => fixture.debugElement.children.find(c => c.name === 'app-chart-fullscreen')!.componentInstance as ChartFullscreenComponent;
  const key = (k: string, extra: KeyboardEventInit = {}) => {
    (dialog() ?? el()).dispatchEvent(new KeyboardEvent('keydown', { key: k, bubbles: true, cancelable: true, ...extra }));
    fixture.detectChanges();
  };
  const open = () => { openBtn().click(); fixture.detectChanges(); fixture.detectChanges(); };

  beforeEach(async () => {
    tour = { isActive: false, stop: jasmine.createSpy('stop') };
    wide = true;
    spyOn(window, 'matchMedia').and.callFake((query: string) => ({
      matches: wide, media: query, addEventListener: () => {}, removeEventListener: () => {}
    }) as unknown as MediaQueryList);
    await TestBed.configureTestingModule({
      imports: [HostComponent],
      providers: [provideRouter([]), { provide: TourService, useValue: tour }]
    }).compileComponents();
    fixture = TestBed.createComponent(HostComponent);
    document.body.appendChild(fixture.nativeElement);
    fixture.detectChanges();
  });

  afterEach(() => {
    fixture.destroy();
    fixture.nativeElement.remove();
    document.body.removeAttribute('style');
  });

  it('đóng: có nút "Toàn màn hình" (≥44px, có nhãn), chưa có hộp thoại hay khung Cách đọc, nội dung chiếu vẫn ở đúng chỗ', () => {
    expect(openBtn().textContent).toContain('Toàn màn hình');
    expect(openBtn().getAttribute('aria-label')).toBe('Xem biểu đồ toàn màn hình');
    expect(openBtn().getBoundingClientRect().height).toBeGreaterThanOrEqual(44);
    expect(dialog()).toBeNull();
    expect(q('fs-guide-panel')).toBeNull();
    expect(q('chart-slot')).not.toBeNull();
    expect(q('bar')).not.toBeNull();
    expect(shell().chartHeight()).toBeNull();
  });

  it('mở: là hộp thoại modal cố định z-[60], tiêu đề là chữ thường (không liên kết), và NÚT/BIỂU ĐỒ CHIẾU LÀ CÙNG MỘT NODE (không dựng lại)', () => {
    const chart = q('chart-slot');
    const bar = q('bar');

    open();

    expect(dialog()).not.toBeNull();
    expect(dialog()!.getAttribute('aria-modal')).toBe('true');
    expect(dialog()!.getAttribute('aria-labelledby')).toBe('fs-title');
    expect(getComputedStyle(dialog()!).position).toBe('fixed');
    expect(dialog()!.className).toContain('z-[60]');
    expect(q('fs-title')!.textContent!.trim()).toBe('FPT');
    expect(q('fs-title')!.querySelector('a, [role="link"], [tabindex]')).toBeNull();
    expect(q('chart-slot')).toBe(chart);
    expect(q('bar')).toBe(bar);
    expect(dialog()!.contains(chart)).toBeTrue();
    expect(openBtn()).toBeNull();
  });

  it('mở: chiều cao cấp cho biểu đồ là số dương nhỏ hơn khung nhìn; đóng lại về null', () => {
    open();
    const h = shell().chartHeight();

    expect(h).not.toBeNull();
    expect(h!).toBeGreaterThan(100);
    expect(h!).toBeLessThan(window.innerHeight);

    closeBtn().click();
    fixture.detectChanges();
    expect(shell().chartHeight()).toBeNull();
  });

  it('huỷ khi đang mở (đổi route): gỡ khoá body nhưng KHÔNG cuộn trang mới về vị trí cũ', () => {
    const scrollTo = spyOn(window, 'scrollTo');
    Object.defineProperty(window, 'scrollY', { value: 321, configurable: true });
    try {
      open();
      expect(document.body.style.position).toBe('fixed');
      fixture.destroy();
      expect(document.body.style.position).toBe('');
      expect(document.body.style.top).toBe('');
      expect(scrollTo).not.toHaveBeenCalled();
    } finally {
      delete (window as any).scrollY;
    }
  });

  it('mở: khoá cuộn trang kiểu iOS (body cố định), đóng: khôi phục đúng vị trí cuộn', () => {
    const scrollTo = spyOn(window, 'scrollTo');
    Object.defineProperty(window, 'scrollY', { value: 321, configurable: true });
    try {
      open();
      expect(document.body.style.position).toBe('fixed');
      expect(document.body.style.top).toBe('-321px');

      closeBtn().click();
      fixture.detectChanges();
      expect(document.body.style.position).toBe('');
      expect(document.body.style.top).toBe('');
      expect(scrollTo).toHaveBeenCalledWith(0, 321);
    } finally {
      delete (window as any).scrollY;
    }
  });

  it('mở: giữ chỗ cho trang (không giật nội dung bên dưới), đóng: bỏ chỗ giữ', () => {
    const host = el().querySelector('app-chart-fullscreen') as HTMLElement;
    const before = host.getBoundingClientRect().height;

    open();
    expect(host.getBoundingClientRect().height).toBeCloseTo(before, 0);

    closeBtn().click();
    fixture.detectChanges();
    expect(host.style.height).toBe('');
  });

  it('mở: tiêu điểm vào trong hộp thoại; Esc đóng và trả tiêu điểm về nút mở', async () => {
    const btn = openBtn();
    btn.focus();
    open();
    await fixture.whenStable();

    expect(dialog()!.contains(document.activeElement)).toBeTrue();

    key('Escape');
    expect(dialog()).toBeNull();
    expect(document.activeElement).toBe(openBtn());
    expect(document.activeElement).toBe(el().querySelector('[data-testid="fs-open"]'));
  });

  it('Esc bị bỏ qua khi đang có tour hướng dẫn (Esc đó của tour)', () => {
    open();
    tour.isActive = true;

    key('Escape');

    expect(dialog()).not.toBeNull();
    tour.isActive = false;
    key('Escape');
    expect(dialog()).toBeNull();
  });

  it('Tab không bị bẫy khi đang có tour (tiêu điểm được phép sang popover của tour)', () => {
    open();
    const focusables = Array.from(dialog()!.querySelectorAll<HTMLElement>('button:not([disabled]), a[href], input, [tabindex]:not([tabindex="-1"])'))
      .filter(e => e.getClientRects().length > 0);
    focusables[focusables.length - 1].focus();
    tour.isActive = true;

    const ev = new KeyboardEvent('keydown', { key: 'Tab', bubbles: true, cancelable: true });
    document.dispatchEvent(ev);

    expect(ev.defaultPrevented).toBeFalse();
    expect(document.activeElement).toBe(focusables[focusables.length - 1]);
  });

  it('mở lớp phủ khi đang có tour thì kết thúc tour trước (không để popover trỏ vào neo đã mất)', () => {
    tour.isActive = true;
    open();
    expect(tour.stop).toHaveBeenCalledTimes(1);
    expect(document.activeElement).toBe(q('fs-close'));
  });

  it('mở lớp phủ khi không có tour thì không đụng tới tour', () => {
    open();
    expect(tour.stop).not.toHaveBeenCalled();
  });

  it('mọi lần focus() trong vỏ (mở, đóng, bẫy Tab) dùng preventScroll để trang không nhảy vị trí cuộn', () => {
    const focus = spyOn(HTMLElement.prototype, 'focus').and.callThrough();
    open();
    const focusables = Array.from(dialog()!.querySelectorAll<HTMLElement>('button:not([disabled]), a[href], input, [tabindex]:not([tabindex="-1"])'))
      .filter(e => e.getClientRects().length > 0);
    focusables[focusables.length - 1].focus({ preventScroll: true });
    key('Tab');
    closeBtn().click();
    fixture.detectChanges();

    expect(focus.calls.count()).toBeGreaterThanOrEqual(4);
    // mọi lần gọi đều truyền { preventScroll: true } (Karma không dựng được cuộn thật, nên khẳng định ở tham số)
    expect(focus.calls.allArgs().every(a => (a[0] as FocusOptions | undefined)?.preventScroll === true)).toBeTrue();
  });

  it('chỉ trong lớp phủ, hàng chip nhóm là một hàng cuộn ngang (không xuống dòng); ngoài lớp phủ giữ nguyên xuống dòng', () => {
    const chips = () => q('chips') as HTMLElement;
    expect(getComputedStyle(chips()).flexWrap).toBe('wrap');

    open();
    expect(getComputedStyle(chips()).flexWrap).toBe('nowrap');
    expect(getComputedStyle(chips()).overflowX).toBe('auto');
    expect(getComputedStyle(chips().firstElementChild as HTMLElement).flexShrink).toBe('0');

    closeBtn().click();
    fixture.detectChanges();
    expect(getComputedStyle(chips()).flexWrap).toBe('wrap');
    expect(getComputedStyle(chips()).overflowX).toBe('visible');
  });

  it('ngân sách chiều cao trừ cả các hàng chiếu khác (kể cả lề) và tính lại khi có hàng mới xuất hiện hoặc đổi cỡ', async () => {
    open();
    const col = (dialog()!.querySelector(':scope > div:last-child > div:first-child')) as HTMLElement;
    const settle = () => new Promise(r => setTimeout(r, 120));
    // Tính lại từ DOM tại thời điểm đo (thanh cuộn ngang của hàng chip có thể làm hàng công cụ cao thêm một chút).
    const expectedNow = () => {
      let others = 0;
      for (const c of Array.from(col.children) as HTMLElement[]) {
        const st = getComputedStyle(c);
        const margins = parseFloat(st.marginTop) + parseFloat(st.marginBottom);
        if (c.hasAttribute('data-fs-chart')) {   // khối biểu đồ: chỉ phần root nhận chiều cao cấp, phần còn lại (ghi chú) là cố định
          others += c.offsetHeight - (c.querySelector('[data-testid="indicator-chart-root"]') as HTMLElement).offsetHeight + margins;
          continue;
        }
        others += c.offsetHeight + margins;
      }
      return col.clientHeight - others - 24;
    };
    await settle();
    expect(Math.abs(shell().chartHeight()! - expectedNow())).toBeLessThanOrEqual(1);
    const before = shell().chartHeight()!;

    const extra = document.createElement('div');
    extra.style.height = '40px';
    extra.style.flexShrink = '0';   // dòng giả có chiều cao cố định: không để flex co lại làm sai phép đo
    extra.setAttribute('data-testid', 'late-row');
    col.insertBefore(extra, q('chart-slot'));
    await settle();
    expect(shell().chartHeight()!).toBeLessThan(before);
    expect(Math.abs(shell().chartHeight()! - expectedNow())).toBeLessThanOrEqual(1);

    const afterInsert = shell().chartHeight()!;
    extra.style.height = '10px';
    await settle();
    expect(shell().chartHeight()!).toBeGreaterThan(afterInsert);
    expect(Math.abs(shell().chartHeight()! - expectedNow())).toBeLessThanOrEqual(1);
  });

  it('cột biểu đồ trong lớp phủ có scrollbar-gutter: stable (thanh cuộn xuất hiện/biến mất không đổi bề rộng, tránh vòng lặp đo lại)', () => {
    open();
    const col = dialog()!.querySelector(':scope > div:last-child > div:first-child') as HTMLElement;
    expect(getComputedStyle(col).scrollbarGutter).toContain('stable');
  });

  it('ngân sách trừ cả phần không-phải-canvas của khối biểu đồ (ghi chú dưới biểu đồ), chỉ phần "root" nhận chiều cao cấp', async () => {
    open();
    const col = dialog()!.querySelector(':scope > div:last-child > div:first-child') as HTMLElement;
    await new Promise(r => setTimeout(r, 120));
    fixture.detectChanges();
    await new Promise(r => setTimeout(r, 120));
    const chartRoot = q('indicator-chart-root')!;
    // Khối biểu đồ = root + ghi chú (50px + lề 4px); tổng các con khác của cột + khối biểu đồ + đệm phải vừa cột.
    const block = q('chart-slot')!;
    let others = 0;
    for (const c of Array.from(col.children) as HTMLElement[]) {
      if (c === block) continue;
      const st = getComputedStyle(c);
      others += c.offsetHeight + parseFloat(st.marginTop) + parseFloat(st.marginBottom);
    }
    expect(col.scrollHeight).toBeLessThanOrEqual(col.clientHeight);
    expect(chartRoot.offsetHeight + (block.offsetHeight - chartRoot.offsetHeight) + others).toBeLessThanOrEqual(col.clientHeight - 16);
  });

  it('bẫy tiêu điểm: Tab ở phần tử cuối quay về đầu, Shift+Tab ở đầu quay về cuối', () => {
    open();
    const focusables = Array.from(dialog()!.querySelectorAll<HTMLElement>('button:not([disabled]), a[href], input, [tabindex]:not([tabindex="-1"])'))
      .filter(e => e.getClientRects().length > 0);
    const first = focusables[0];
    const last = focusables[focusables.length - 1];

    last.focus();
    key('Tab');
    expect(document.activeElement).toBe(first);

    first.focus();
    key('Tab', { shiftKey: true });
    expect(document.activeElement).toBe(last);
  });

  it('khung Cách đọc bên phải (màn rộng) theo nhóm đang chọn, kèm dòng đọc nhanh; đổi nhóm thì đổi nội dung', () => {
    open();
    expect(q('fs-guide-panel')).not.toBeNull();
    expect(q('fs-guide-panel')!.tagName.toLowerCase()).toBe('aside');
    const first = q('fs-guide-panel')!.textContent!;
    expect(first).toContain('Cách đọc nhóm');
    expect(first).toContain('RSI 55');

    fixture.componentInstance.group = 'dong-luong';
    fixture.detectChanges();

    expect(q('fs-guide-panel')!.textContent).not.toBe(first);
    expect(q('fs-guide-panel')!.textContent).toContain('Cách đọc nhóm');
  });

  it('chưa chọn nhóm: khung Cách đọc chỉ có một dòng gợi ý', () => {
    fixture.componentInstance.group = null;
    fixture.detectChanges();
    open();

    expect(q('fs-guide-hint')!.textContent).toContain('Chọn một nhóm chỉ báo');
    expect(q('ta-guide')).toBeNull();
  });

  it('màn rộng: nút ẩn/hiện khung Cách đọc, ẩn thì biểu đồ được cả chiều ngang', () => {
    open();
    const toggle = q('fs-guide-toggle') as HTMLButtonElement;
    expect(toggle.getAttribute('aria-expanded')).toBe('true');

    toggle.click();
    fixture.detectChanges();

    expect(q('fs-guide-panel')).toBeNull();
    expect((q('fs-guide-toggle') as HTMLButtonElement).getAttribute('aria-expanded')).toBe('false');
  });

  it('khi đang mở mà trang bị huỷ (đổi trang), khoá cuộn được gỡ', () => {
    open();
    expect(document.body.style.position).toBe('fixed');

    fixture.destroy();

    expect(document.body.style.position).toBe('');
  });

  it('không có tổ tiên nào của hộp thoại có transform/filter/contain/will-change khi đang mở (nếu có, fixed sẽ bị nhốt)', () => {
    open();
    let node: HTMLElement | null = dialog()!.parentElement;
    while (node && node !== document.documentElement) {
      const cs = getComputedStyle(node);
      expect(cs.transform).withContext(node.tagName).toBe('none');
      expect(cs.filter).withContext(node.tagName).toBe('none');
      expect(cs.willChange).withContext(node.tagName).toBe('auto');
      expect(cs.contain).withContext(node.tagName).toBe('none');
      node = node.parentElement;
    }
  });
});

describe('ChartFullscreenComponent — màn hẹp', () => {
  @Component({
    standalone: true,
    imports: [ChartFullscreenComponent],
    template: `<app-chart-fullscreen #fs title="VN-Index" [group]="'xu-huong'" [readNowLines]="[]"><div chartToolbar>bar</div><div data-testid="chart-slot">c</div></app-chart-fullscreen>`
  })
  class NarrowHost {}

  let fixture: ComponentFixture<NarrowHost>;
  const el = () => fixture.nativeElement as HTMLElement;
  const q = (id: string) => el().querySelector(`[data-testid="${id}"]`) as HTMLElement | null;

  beforeEach(async () => {
    spyOn(window, 'matchMedia').and.callFake((query: string) => ({
      matches: false, media: query, addEventListener: () => {}, removeEventListener: () => {}
    }) as unknown as MediaQueryList);
    await TestBed.configureTestingModule({
      imports: [NarrowHost],
      providers: [provideRouter([]), { provide: TourService, useValue: { isActive: false } }]
    }).compileComponents();
    fixture = TestBed.createComponent(NarrowHost);
    document.body.appendChild(fixture.nativeElement);
    fixture.detectChanges();
    (q('fs-open') as HTMLButtonElement).click();
    fixture.detectChanges();
    fixture.detectChanges();
  });

  afterEach(() => {
    fixture.destroy();
    fixture.nativeElement.remove();
    document.body.removeAttribute('style');
  });

  it('ngăn kéo dưới: mặc định thu gọn (chỉ nút tiêu đề), bấm mở thì hiện nội dung, tối đa 50vh, cuộn riêng, không che nút Thu nhỏ', () => {
    const drawer = q('fs-guide-panel')!;
    expect(drawer.tagName.toLowerCase()).toBe('section');
    expect(q('ta-guide')).toBeNull();
    const toggle = q('fs-guide-toggle') as HTMLButtonElement;
    expect(toggle.getAttribute('aria-expanded')).toBe('false');
    expect(toggle.textContent).toContain('Cách đọc');

    toggle.click();
    fixture.detectChanges();

    expect(toggle.getAttribute('aria-expanded')).toBe('true');
    expect(q('ta-guide')).not.toBeNull();
    const body = q('fs-guide-body')!;
    expect(getComputedStyle(body).overflowY).toBe('auto');
    expect(getComputedStyle(body).overscrollBehaviorY).toBe('contain');
    expect(body.getBoundingClientRect().height).toBeLessThanOrEqual(window.innerHeight * 0.5 + 1);
    const close = (q('fs-close') as HTMLElement).getBoundingClientRect();
    expect(close.bottom).toBeLessThan(drawer.getBoundingClientRect().top);
  });

  it('biểu đồ được cấp chiều cao ít hơn khi ngăn kéo mở so với khi thu gọn', () => {
    const shell = fixture.debugElement.children[0].componentInstance as ChartFullscreenComponent;
    const collapsed = shell.chartHeight()!;

    (q('fs-guide-toggle') as HTMLButtonElement).click();
    fixture.detectChanges();
    return new Promise<void>(resolve => setTimeout(() => {
      expect(shell.chartHeight()!).toBeLessThan(collapsed);
      resolve();
    }, 100));
  });
});
