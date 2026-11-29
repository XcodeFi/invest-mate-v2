import { ComponentFixture, TestBed } from '@angular/core/testing';
import { IndicatorChartComponent } from './indicator-chart.component';
import { ThemeService } from '../../../core/services/theme.service';
import { GroupLayers, IndicatorChartCandles, LineLayer } from './indicator-chart.types';

const N = 40;
const dates = Array.from({ length: N }, (_, i) => new Date(Date.UTC(2026, 0, 1 + i)).toISOString());
const vals = (f: (i: number) => number | null): (number | null)[] => Array.from({ length: N }, (_, i) => f(i));
const candles: IndicatorChartCandles = {
  open: vals(i => 100 + i) as number[], high: vals(i => 102 + i) as number[], low: vals(i => 98 + i) as number[], close: vals(i => 101 + i) as number[],
};

/** Sáu tầng như nhóm Dòng tiền khi có dòng tiền khối ngoại (khối lượng, OBV, MFI, khối ngoại, tự doanh, thoả thuận). */
const sixPanes = (): GroupLayers => {
  const net = (title: string, f: (i: number) => number | null): { title: string; lines: LineLayer[] } => {
    const values = vals(f);
    return { title, lines: [{ label: title, values, kind: 'histogram', color: '#16a34a', colors: values.map(v => (v === null ? null : v >= 0 ? '#16a34a' : '#dc2626')) }] };
  };
  return {
    overlays: [], priceLines: [], notes: ['Khối ngoại và tự doanh: SỰ THẬT đã công bố.'],
    panes: [
      { title: 'Khối lượng', lines: [{ label: 'Khối lượng', values: vals(i => 1000 + i), kind: 'histogram', color: '#94a3b8' }] },
      { title: 'OBV (dòng tiền tích luỹ)', lines: [{ label: 'OBV', values: vals(i => i), color: '#2563eb' }] },
      { title: 'MFI 14 (dòng tiền)', lines: [{ label: 'MFI 14', values: vals(i => 50 + (i % 10)), color: '#7c3aed' }] },
      net('Khối ngoại ròng (tỷ đồng)', i => (i % 7 === 0 ? null : (i % 2 ? 1.5 : -2.34))),
      net('Tự doanh ròng (tỷ đồng)', i => (i % 5 === 0 ? null : (i % 3 ? 0.4 : -0.7))),
      { title: 'Thoả thuận (tỷ đồng)', lines: [{ label: 'Giá trị thoả thuận', values: vals(i => (i % 4 === 0 ? 12 : null)), kind: 'histogram', color: '#64748b' }] },
    ],
  };
};

describe('IndicatorChartComponent với sáu tầng dòng tiền (FIFO #18 F2a)', () => {
  let fixture: ComponentFixture<IndicatorChartComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [IndicatorChartComponent] }).compileComponents();
    TestBed.inject(ThemeService).set('light', false);
    fixture = TestBed.createComponent(IndicatorChartComponent);
  });
  afterEach(() => fixture.destroy());

  function render(width: number) {
    const host = fixture.nativeElement as HTMLElement;
    host.style.display = 'block';
    host.style.width = `${width}px`;
    document.body.appendChild(host);
    fixture.componentRef.setInput('dates', dates);
    fixture.componentRef.setInput('candles', candles);
    fixture.componentRef.setInput('layers', sixPanes());
    fixture.detectChanges();
    return host;
  }

  it('draws the price chart plus six panes and the legend of each flow pane names the colours', () => {
    const host = render(900);

    expect(host.querySelectorAll('.indicator-chart-container').length).toBe(7);
    expect(host.textContent).toContain('Khối ngoại ròng (tỷ đồng)');
    expect(host.textContent).toContain('Tự doanh ròng (tỷ đồng)');
    expect(host.textContent).toContain('Thoả thuận (tỷ đồng)');
    expect(host.textContent).toContain('SỰ THẬT đã công bố');
    host.remove();
  });

  it('the pending note wraps inside a 400px column and uses the theme-mapped muted text colour (no hard-coded light colour, no nowrap)', () => {
    const host = fixture.nativeElement as HTMLElement;
    host.style.display = 'block';
    host.style.width = '400px';
    document.body.appendChild(host);
    fixture.componentRef.setInput('dates', dates);
    fixture.componentRef.setInput('candles', candles);
    fixture.componentRef.setInput('layers', { overlays: [], priceLines: [], panes: [], notes: ['Đang lấy dữ liệu dòng tiền khối ngoại và tự doanh, có sau lượt làm mới kế tiếp (tối đa ~15 phút trong giờ làm việc).'] } as GroupLayers);
    fixture.detectChanges();

    const ul = host.querySelector('[data-testid="indicator-chart-notes"]') as HTMLElement;
    expect(ul).not.toBeNull();
    expect(ul.textContent).toContain('Đang lấy dữ liệu dòng tiền');
    expect(ul.className).toContain('text-gray-500');
    expect(ul.className).not.toContain('nowrap');
    expect(ul.scrollWidth).toBeLessThanOrEqual(ul.clientWidth + 1);
    expect(host.scrollWidth).toBeLessThanOrEqual(host.clientWidth + 1);
    host.remove();
  });

  it('the whole block stays within the sticky budget (about 560px) even with six panes', () => {
    const host = render(900);

    expect(host.offsetHeight).toBeLessThanOrEqual(600);
    host.remove();
  });

  it('does not overflow horizontally at 400px', () => {
    const host = render(400);

    expect(host.scrollWidth).toBeLessThanOrEqual(host.clientWidth);
    host.remove();
  });

  /** Tầng có chú giải dài (xuống dòng ở màn hình hẹp) để tổng cao vượt ngân sách và fitHeights phải co các tầng. */
  const wrapped = (n: number): GroupLayers => ({
    overlays: [], priceLines: [], notes: [],
    panes: Array.from({ length: n }, (_, i) => ({
      title: `Tầng ${i}`,
      lines: [
        { label: 'Một chú giải rất dài để chắc chắn xuống dòng nhiều lần ở màn hình hẹp 1', values: vals(k => 1 + k), color: '#2563eb' },
        { label: 'Một chú giải rất dài để chắc chắn xuống dòng nhiều lần ở màn hình hẹp 2', values: vals(k => 2 + k), color: '#7c3aed' },
        { label: 'Một chú giải rất dài để chắc chắn xuống dòng nhiều lần ở màn hình hẹp 3', values: vals(k => 3 + k), color: '#16a34a' },
      ]
    })),
  });

  const paneHeights = (host: HTMLElement): number[] =>
    Array.from(host.querySelectorAll('.indicator-chart-container')).slice(1).map(c => parseFloat((c as HTMLElement).style.height || (c.parentElement as HTMLElement).style.height));

  function renderWrapped(n: number, width: number): number[] {
    const host = fixture.nativeElement as HTMLElement;
    host.style.display = 'block';
    host.style.width = `${width}px`;
    document.body.appendChild(host);
    fixture.componentRef.setInput('dates', dates);
    fixture.componentRef.setInput('candles', candles);
    fixture.componentRef.setInput('layers', wrapped(n));
    fixture.detectChanges();
    const h = paneHeights(host);
    host.remove();
    return h;
  }

  it('with more than 4 panes a wrapped legend may shrink a pane from 41px down to 40px (the resize minimum follows the pane count)', () => {
    // 5 tầng: computeHeights cho 41px; chú giải xuống dòng làm tổng vượt ngân sách nên fitHeights co tới mức tối thiểu 40px (không dừng ở 60px)
    const heights = renderWrapped(5, 300);

    expect(heights).toEqual([40, 40, 40, 40, 40]);
  });

  it('with 4 or fewer panes no pane ever shrinks below the old 60px minimum', () => {
    const heights = renderWrapped(4, 300);

    expect(heights).toEqual([60, 60, 60, 60]);
  });
});
