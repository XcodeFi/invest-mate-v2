import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { VnIndexPanelComponent } from './vn-index-panel.component';
import { MarketContext, MarketDataService, TechnicalSeries } from '../../../core/services/market-data.service';
import { blendOver, contrastRatio } from '../../../shared/theme/contrast';

/**
 * Bố cục và màu của ô VN-Index: điểm ngắt Tailwind tính theo khung nhìn nên ô được dựng trong iframe có độ rộng cố định
 * (kèm bản sao các thẻ style của trang). 400px: không tràn ngang, đường dẫn bấm được ≥ 44px; chế độ tối: chữ nhãn trạng thái đạt AA.
 */
describe('VnIndexPanelComponent: bố cục 400px và chế độ tối', () => {
  let fixture: ComponentFixture<VnIndexPanelComponent>;
  let frame: HTMLIFrameElement;

  const ctx = (state: 'thuan' | 'nghich' | 'sideways'): MarketContext => ({
    available: true, state, stateLabel: state === 'nghich' ? 'Thị trường nghịch' : state === 'thuan' ? 'Thị trường thuận' : 'Đi ngang / chưa rõ',
    rule: 'VN-Index dưới MA50 và MA20 dốc xuống, một quy tắc đủ dài để phải xuống dòng ở màn hình hẹp.',
    banner: 'VN-Index 1.659,55 điểm (số liệu tới phiên 04/12)', close: 1659.55, sma20: 1700.2, sma50: 1711.8, return20Pct: -4.66, drawdownFrom50HighPct: -7.31,
  });

  async function renderAt(width: number, state: 'thuan' | 'nghich' | 'sideways' = 'nghich', dark = false): Promise<Document> {
    const market = jasmine.createSpyObj<MarketDataService>('MarketDataService', ['getVnIndexOverview', 'getTechnicalSeries']);
    market.getVnIndexOverview.and.returnValue(of({ context: ctx(state), events: [] }));
    market.getTechnicalSeries.and.returnValue(of({ close: Array.from({ length: 70 }, (_, i) => 1600 + (i % 9) * 7) } as unknown as TechnicalSeries));
    TestBed.configureTestingModule({ imports: [VnIndexPanelComponent], providers: [provideRouter([]), { provide: MarketDataService, useValue: market }] });
    fixture = TestBed.createComponent(VnIndexPanelComponent);
    fixture.detectChanges();

    frame = document.createElement('iframe');
    frame.style.cssText = `position:absolute;left:-10000px;top:0;width:${width}px;height:900px;border:0`;
    document.body.appendChild(frame);
    const doc = frame.contentDocument!;
    doc.open();
    doc.write('<!doctype html><html><head></head><body></body></html>');
    doc.close();
    const loads: Promise<void>[] = [];
    document.head.querySelectorAll('style, link[rel="stylesheet"]').forEach(node => {
      const copy = node.cloneNode(true) as HTMLElement;
      if (copy.tagName === 'LINK') loads.push(new Promise(res => { copy.addEventListener('load', () => res()); copy.addEventListener('error', () => res()); }));
      doc.head.appendChild(copy);
    });
    await Promise.all(loads);
    if (dark) doc.documentElement.classList.add('dark');
    const wrap = doc.createElement('div');
    wrap.className = 'container mx-auto px-4 py-6';
    wrap.appendChild(fixture.nativeElement);
    doc.body.appendChild(wrap);
    fixture.detectChanges();
    return doc;
  }

  /** Màu thật người xem thấy: màu (có thể mờ) đặt lên nền đặc `over`. */
  const channels = (css: string): number[] => (css.match(/[\d.]+/g) ?? []).map(Number);
  const hexOver = (css: string, over: string): string => {
    const [r, g, b, a = 1] = channels(css);
    return blendOver([r, g, b], a, over);
  };

  afterEach(() => { fixture?.destroy(); frame?.remove(); });

  it('at 400px nothing overflows horizontally and the detail link is at least 44px tall', async () => {
    const doc = await renderAt(400);
    const panel = doc.querySelector('[data-testid="vnindex-panel"]') as HTMLElement;

    expect(panel.scrollWidth).withContext('scrollWidth của ô').toBeLessThanOrEqual(panel.clientWidth);
    expect(doc.documentElement.scrollWidth).withContext('trang không có thanh cuộn ngang').toBeLessThanOrEqual(400);
    expect((doc.querySelector('[data-testid="vnindex-detail-link"]') as HTMLElement).getBoundingClientRect().height).toBeGreaterThanOrEqual(44);
    expect((doc.querySelector('[data-testid="vnindex-mini-chart"]') as SVGElement).getBoundingClientRect().width).toBeLessThanOrEqual(panel.clientWidth);
  });

  it('at 1400px the mini chart sits beside the numbers instead of above them', async () => {
    const doc = await renderAt(1400);
    const chart = (doc.querySelector('[data-testid="vnindex-mini-chart"]') as SVGElement).getBoundingClientRect();
    const close = (doc.querySelector('[data-testid="vnindex-close"]') as HTMLElement).getBoundingClientRect();

    expect(close.left).toBeGreaterThan(chart.right - 1);
  });

  for (const state of ['nghich', 'thuan', 'sideways'] as const) {
    it(`in dark mode the "${state}" state label reaches AA (4.5:1) on its own background over the card`, async () => {
      const doc = await renderAt(400, state, true);
      const view = doc.defaultView!;
      const card = view.getComputedStyle(doc.querySelector('[data-testid="vnindex-panel"]') as HTMLElement).backgroundColor;
      const cardHex = hexOver(card, '#000000');
      const cs = view.getComputedStyle(doc.querySelector('[data-testid="vnindex-state"]') as HTMLElement);

      expect(contrastRatio(hexOver(cs.color, hexOver(cs.backgroundColor, cardHex)), hexOver(cs.backgroundColor, cardHex)))
        .withContext(`${state}: chữ ${cs.color} trên ${cs.backgroundColor} trên thẻ ${card}`).toBeGreaterThanOrEqual(4.5);
    });
  }
});
