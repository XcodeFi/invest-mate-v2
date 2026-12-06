import {
  AfterViewInit, Component, effect, ElementRef, inject, Input, OnChanges, OnDestroy, SimpleChanges, untracked, ViewChild
} from '@angular/core';
import { CommonModule } from '@angular/common';
import {
  createChart, IChartApi, ISeriesApi, LineStyle, MouseEventParams, PriceScaleMode, Time
} from 'lightweight-charts';
import { GroupLayers, IndicatorChartCandles, IndicatorChartCompareLine, IndicatorChartMarker, LineLayer } from './indicator-chart.types';
import { alignCompare, formatPercent } from './compare-line';
import { snapMarkers, toSeriesData } from './chart-markers';
import { Theme, ThemeService } from '../../../core/services/theme.service';
import { ensureContrastOnDark } from '../../theme/contrast';
import { chartColors } from './indicator-chart.theme';

const UP_COLOR = '#22c55e';
const DOWN_COLOR = '#ef4444';

const EMPTY_LAYERS: GroupLayers = { overlays: [], panes: [], priceLines: [], notes: [] };
const EMPTY_CANDLES: IndicatorChartCandles = { open: [], high: [], low: [], close: [] };

/**
 * Tổng chiều cao component (mọi canvas + dòng tiêu đề/chú giải của từng tầng + chú giải đường ngang) tối đa. Khối dính trên trang gồm thêm thanh chip
 * và đệm (~60px) nên toàn khối ≤ 560px, vừa một màn hình máy tính 800px cao.
 */
const TOTAL_HEIGHT = 500;
const TITLE_HEIGHT = 20;
const MAX_PRICE_ONLY_HEIGHT = 300;
const MIN_PANE_HEIGHT = 60;
/** Từ tầng thứ 5 trở đi (nhóm Dòng tiền có dòng tiền khối ngoại có tới 6 tầng) mỗi tầng được co xuống 40px để khối dính vẫn vừa màn hình. */
const MIN_PANE_HEIGHT_MANY = 40;
const MANY_PANES = 4;
const MIN_PRICE_HEIGHT = 120;
const MAX_PANE_HEIGHT = 120;
const PRICE_SHARE = 0.45;

/** Chiều cao tối thiểu mỗi tầng dưới: 60px, hoặc 40px khi có hơn 4 tầng. */
function minPaneHeight(paneCount: number): number {
  return paneCount > MANY_PANES ? MIN_PANE_HEIGHT_MANY : MIN_PANE_HEIGHT;
}

/** Chia chiều cao canvas: các tầng dưới tối đa 120px mỗi tầng, tầng giá lấy phần còn lại nhưng không dưới 45% vùng vẽ. */
export function computeHeights(paneCount: number, total: number = TOTAL_HEIGHT, grow = false): { price: number; pane: number } {
  const canvas = total - TITLE_HEIGHT * (paneCount + 1);
  if (grow) return computeGrownHeights(paneCount, canvas);
  if (paneCount === 0) return { price: Math.min(canvas, MAX_PRICE_ONLY_HEIGHT), pane: 0 };
  const price = Math.max(Math.round(canvas * PRICE_SHARE), canvas - paneCount * MAX_PANE_HEIGHT);
  const pane = Math.max(minPaneHeight(paneCount), Math.min(MAX_PANE_HEIGHT, Math.floor((canvas - price) / paneCount)));
  return { price, pane };
}

/**
 * Chế độ lớn (toàn màn hình): tầng giá lấy ít nhất 55% vùng vẽ, các tầng dưới chia đều phần còn lại (không còn trần 120px, vì khung lớn hơn nhiều).
 * Khung quá thấp thì mỗi tầng dưới giữ mức tối thiểu và tầng giá không dưới 120px (khối có thể cao hơn khung, vùng chứa tự cuộn).
 */
function computeGrownHeights(paneCount: number, canvas: number): { price: number; pane: number } {
  if (paneCount === 0) return { price: Math.max(MIN_PRICE_HEIGHT, canvas), pane: 0 };
  const priceShare = Math.round(canvas * 0.55);
  const pane = Math.max(minPaneHeight(paneCount), Math.floor((canvas - priceShare) / paneCount));
  return { price: Math.max(MIN_PRICE_HEIGHT, canvas - paneCount * pane), pane };
}

/** Nhãn trục/crosshair: triệu trở lên (OBV, khối lượng) viết gọn kiểu 2,8M; nghìn trở lên không lẻ thập phân; số nhỏ (RSI, ADX...) 1 chữ số lẻ. */
const formatAxisValue = (v: number): string =>
  Math.abs(v) >= 1_000_000
    ? `${(v / 1_000_000).toLocaleString('vi-VN', { maximumFractionDigits: 1 })}M`
    : v.toLocaleString('vi-VN', { maximumFractionDigits: Math.abs(v) >= 1000 ? 0 : 1 });
/** Giá nến (Mở/Cao/Thấp/Đóng): nghìn trở lên không lẻ, nhỏ hơn giữ tối đa 2 chữ số lẻ (46,85). */
const formatPrice = (v: number): string =>
  v.toLocaleString('vi-VN', { maximumFractionDigits: Math.abs(v) >= 1000 ? 0 : 2 });
const PRICE_FORMAT = { type: 'custom' as const, formatter: formatAxisValue, minMove: 0.01 };

/** Một mục chú giải: values để đọc giá trị theo phiên, valueEl là chỗ ghi giá trị (textContent). */
interface ReadoutItem { values: (number | null)[]; valueEl: HTMLElement; /** Có thì dùng thay cho cách ghi giá trị mặc định (chú giải % của đường so sánh). */ fmt?: (src: number) => string; }
/** Hàng Mở/Cao/Thấp/Đóng của tầng giá: phần tử chứa bốn số và phần tử thay đổi (màu theo tăng/giảm). */
interface OhlcRow { numbersEl: HTMLElement; changeEl: HTMLElement; }
interface Readout { items: ReadoutItem[]; }
/** Canvas của một tầng, để co lại khi chú giải xuống dòng làm tổng cao quá ngân sách. */
interface PaneCanvas { chart: IChartApi; container: HTMLElement; min: number; height: number; isPrice: boolean; }
/** Chuỗi "neo" của một chart: dùng giá trị của nó để đặt crosshair khi trỏ chuột ở chart khác. */
interface Anchor { chart: IChartApi; series: ISeriesApi<any>; values: (number | null)[]; }

/**
 * Biểu đồ nến + các tầng chỉ báo xếp dọc. lightweight-charts v4 chưa có pane gốc nên mỗi tầng là một
 * instance chart riêng; trục thời gian được đồng bộ (kéo/zoom một tầng thì các tầng khác theo) và
 * mọi chuỗi đều có đủ điểm thời gian (điểm null là điểm trống, không phải 0) nên chỉ số bar khớp nhau.
 * Crosshair liên kết: trỏ chuột ở tầng nào thì các tầng còn lại đặt crosshair tại cùng phiên (theo giá trị
 * chuỗi chính của tầng đó). Ngoài ra tiêu đề mỗi tầng có dòng đọc giá trị của phiên đang trỏ.
 */
/** Nửa bề rộng (số phiên) của khoảng nhìn khi đưa biểu đồ tới một ngày. */
const FOCUS_HALF_WIDTH = 30;

/** Một lần yêu cầu tiêu điểm: ngày (YYYY-MM-DD hoặc ISO) và số thứ tự tăng dần theo từng lần bấm. */
export interface ChartFocusRequest { date: string; seq: number; }

@Component({
  selector: 'app-indicator-chart',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="space-y-1">
      <div #root data-testid="indicator-chart-root" class="w-full relative"></div>
      <ul *ngIf="layers.notes.length > 0" data-testid="indicator-chart-notes"
          class="text-xs text-gray-500 space-y-0.5">
        <li *ngFor="let note of layers.notes">{{ note }}</li>
      </ul>
    </div>
  `
})
export class IndicatorChartComponent implements AfterViewInit, OnChanges, OnDestroy {
  /** Ngày từng phiên (ISO, lấy 10 ký tự đầu YYYY-MM-DD), tăng dần. */
  @Input() dates: string[] = [];
  @Input() candles: IndicatorChartCandles = EMPTY_CANDLES;
  @Input() layers: GroupLayers = EMPTY_LAYERS;
  /** Các mốc đặt lên chuỗi giá (giao dịch, nhật ký, sự kiện...); ngày không có phiên thì gắn vào phiên trước đó. */
  @Input() markers: IndicatorChartMarker[] = [];
  /** Đổi sang một ngày thì đưa khoảng nhìn tới quanh ngày đó (không dựng lại biểu đồ); ngày ngoài chuỗi thì dùng phiên đầu hoặc cuối; null thì giữ nguyên. */
  /**
   * Yêu cầu đưa khoảng nhìn tới một ngày. <c>seq</c> tăng ở MỖI lần bấm: bấm lại đúng ngày cũ (sau khi người dùng đã kéo đi chỗ khác)
   * vẫn là một giá trị mới nên chart đặt lại khoảng nhìn; nếu chỉ truyền chuỗi ngày thì Angular thấy giá trị không đổi và bỏ qua.
   */
  @Input() focusDate: ChartFocusRequest | null = null;
  /** Đường so sánh (VN-Index...): có điểm khớp ngày thì tầng giá chuyển sang thang % một trục, ẩn MA/EMA và vạch giá; xem IndicatorChartCompareLine. */
  @Input() compareLine: IndicatorChartCompareLine | null = null;
  /**
   * Tổng chiều cao (px) được cấp cho khối biểu đồ: dùng ở chế độ toàn màn hình. null = chiều cao thường (TOTAL_HEIGHT). Đổi giá trị này KHÔNG dựng lại
   * biểu đồ (giữ zoom, so sánh, mốc): chỉ đặt lại chiều cao các tầng qua applyHeights, giống focusDate.
   */
  @Input() totalHeight: number | null = null;

  @ViewChild('root', { static: true }) root!: ElementRef<HTMLDivElement>;

  private readonly themeService = inject(ThemeService);
  /** Chế độ giao diện của lần dựng hiện tại; đổi chế độ thì dựng lại (giữ nguyên khoảng nhìn). */
  private currentTheme: Theme = this.themeService.theme();

  constructor() {
    effect(() => {
      const theme = this.themeService.theme();
      untracked(() => this.onThemeChange(theme));
    });
  }

  private charts: IChartApi[] = [];
  private readouts: Readout[] = [];
  private canvases: PaneCanvas[] = [];
  private ohlc: OhlcRow | null = null;
  private observer: ResizeObserver | null = null;
  private viewReady = false;
  private syncing = false;
  private crosshairSyncing = false;
  private anchors: Anchor[] = [];
  /** Chỉ số nguồn (trong dates/values) của từng điểm trên trục thời gian của biểu đồ. */
  private sourceIndex: number[] = [];
  /** Khoá nội dung trục thời gian của lần dựng trước + khoảng nhìn, để giữ zoom khi chỉ đổi lớp chỉ báo. */
  private timesKey = '';
  private timesList: string[] = [];
  private savedRange: { from: number; to: number } | null = null;
  private restoreFrame: number | null = null;
  /** Dòng tooltip theo phiên (ngày YYYY-MM-DD) của các marker đang vẽ, và số marker đã đặt lên chuỗi giá. */
  private markerTooltips = new Map<string, string[]>();
  private appliedMarkers = 0;
  /** Giá trị đường so sánh theo vị trí trong dates (null = đang không so sánh) và lần trỏ chuột gần nhất (để cập nhật chú giải % khi kéo/zoom). */
  private compareValues: (number | null)[] | null = null;
  private lastParam: MouseEventParams<Time> | null = null;

  /** Đang vẽ chế độ so sánh % (có đường so sánh dùng được). */
  get comparing(): boolean {
    return this.compareValues !== null;
  }

  /** Chế độ thang giá của tầng giá (0 = thường, 2 = phần trăm); null khi chưa có biểu đồ. Dùng cho test. */
  get priceScaleMode(): number | null {
    return this.charts[0]?.priceScale('right').options().mode ?? null;
  }

  /** Số marker đang đặt trên chuỗi giá (sau khi gắn vào phiên và bỏ marker nằm trước phiên đầu). */
  get markerCount(): number {
    return this.appliedMarkers;
  }

  /** Các dòng tooltip của marker nằm trên phiên `day` (YYYY-MM-DD); rỗng khi phiên không có marker kèm tooltip. */
  markerLinesAt(day: string): string[] {
    return this.markerTooltips.get(day) ?? [];
  }

  /** Số instance chart đang sống (dùng cho test dọn dẹp). */
  get chartCount(): number {
    return this.charts.length;
  }

  private onThemeChange(theme: Theme): void {
    if (theme === this.currentTheme) return;
    this.currentTheme = theme;
    if (this.viewReady) this.rebuild();
  }

  /** Màu đường để vẽ: ở nền tối, đường quá tối so với nền được làm sáng; chỉ ở chế độ tối, màu đủ tương phản giữ nguyên. */
  private tone(color: string): string {
    return this.currentTheme === 'dark' ? ensureContrastOnDark(color, chartColors('dark').background) : color;
  }

  ngAfterViewInit(): void {
    this.viewReady = true;
    this.rebuild();
  }

  ngOnChanges(changes?: SimpleChanges): void {
    if (!this.viewReady) return;
    const keys = changes ? Object.keys(changes) : [];
    const onlyFocus = !!changes && keys.every(k => k === 'focusDate' || k === 'totalHeight');
    if (!onlyFocus) this.rebuild();
    else if (keys.includes('totalHeight')) this.applyHeights();
    if (changes?.['focusDate'] && this.focusDate) {
      // dựng lại xong thì chart mới bỏ qua setVisibleLogicalRange tới khung đầu tiên: đặt ở khung kế tiếp
      if (onlyFocus) this.focusOn(this.focusDate.date);
      else requestAnimationFrame(() => { if (this.focusDate) this.focusOn(this.focusDate.date); });
    }
  }

  /** Đặt khoảng nhìn rộng 60 phiên quanh ngày <paramref name="date"/> (YYYY-MM-DD); các chart khác theo qua đồng bộ trục thời gian. */
  private focusOn(date: string): void {
    const axisChart = this.charts[this.charts.length - 1];
    if (!axisChart || this.timesList.length === 0) return;
    const day = date.substring(0, 10);
    let idx = this.timesList.findIndex(t => t >= day);
    if (idx < 0) idx = this.timesList.length - 1;
    axisChart.timeScale().setVisibleLogicalRange({ from: idx - FOCUS_HALF_WIDTH, to: idx + FOCUS_HALF_WIDTH });
  }

  ngOnDestroy(): void {
    this.teardown();
  }

  private rebuild(): void {
    // Lưu khoảng nhìn của chart cuối (chỉ chart này hiện trục thời gian nên có bề rộng trục > 0) trước khi dựng lại
    this.savedRange = this.charts.length > 0 ? this.charts[this.charts.length - 1].timeScale().getVisibleLogicalRange() : null;
    const previousKey = this.timesKey;
    this.teardown();
    const closes = this.candles?.close ?? [];
    if (!this.dates?.length || closes.length === 0) return;

    // Trục thời gian: chỉ nhận ngày tăng dần thật sự (lightweight-charts từ chối trùng/lùi).
    const times: string[] = [];
    this.sourceIndex = [];
    let last = '';
    this.dates.forEach((d, i) => {
      const t = (d ?? '').substring(0, 10);
      if (t > last) {
        times.push(t);
        this.sourceIndex.push(i);
        last = t;
      }
    });
    if (times.length === 0) return;
    this.timesKey = times.join('|');
    this.timesList = times;
    const keepRange = this.savedRange !== null && this.timesKey === previousKey;

    const host = this.root.nativeElement;
    const compare = alignCompare(this.dates, this.compareLine);
    this.compareValues = compare;
    // Đang so sánh theo %: MA/EMA và vạch giá kế hoạch/giao dịch có đơn vị giá, sẽ bị đọc nhầm thành % nên không vẽ.
    const layers = compare ? { ...(this.layers ?? EMPTY_LAYERS), overlays: [], priceLines: [] } : (this.layers ?? EMPTY_LAYERS);
    const paneCount = layers.panes.length;
    const { price: priceHeight, pane: paneHeight } = computeHeights(paneCount, this.totalHeight ?? TOTAL_HEIGHT, this.totalHeight !== null);

    // ----- Tầng giá -----
    const priceBlock = this.createBlock(host, 'Giá', priceHeight);
    const priceChart = this.createChart(priceBlock.host, priceHeight, paneCount === 0);
    this.canvases.push({ chart: priceChart, container: priceBlock.host, min: MIN_PRICE_HEIGHT, height: priceHeight, isPrice: true });
    const candleSeries = priceChart.addCandlestickSeries({
      upColor: UP_COLOR, downColor: DOWN_COLOR,
      borderUpColor: '#16a34a', borderDownColor: '#dc2626',
      wickUpColor: '#16a34a', wickDownColor: '#dc2626',
      priceFormat: PRICE_FORMAT
    });
    candleSeries.setData(this.sourceIndex.map((src, k) => ({
      time: times[k] as Time,
      open: this.candles.open[src], high: this.candles.high[src],
      low: this.candles.low[src], close: this.candles.close[src]
    })));

    const snapped = snapMarkers(this.markers ?? [], times);
    const palette = chartColors(this.currentTheme);
    candleSeries.setMarkers(snapped.markers.map(({ tone, ...mk }) => ({ ...mk, color: tone ? palette[tone] : mk.color })) as any);
    this.appliedMarkers = snapped.markers.length;
    this.markerTooltips = snapped.tooltips;
    this.attachMarkerTooltip(priceChart, host, priceBlock.host);

    this.ohlc = this.addOhlcRow(priceBlock.legend);
    this.addCandleLegend(priceBlock.legend);
    const priceReadout: ReadoutItem[] = [];
    if (compare) {
      priceChart.priceScale('right').applyOptions({ mode: PriceScaleMode.Percentage });
      const cmp = this.compareLine!;
      const color = this.tone(palette.compare);
      const series = priceChart.addLineSeries({
        color, lineWidth: 2, priceLineVisible: false, lastValueVisible: true, crosshairMarkerVisible: false, priceFormat: PRICE_FORMAT
      });
      series.setData(this.lineData(times, compare));
      const item = this.addLegendItem(priceBlock.legend, cmp.label, color, 'bar', compare);
      item.fmt = src => this.comparePercentAt(src, compare);
      priceReadout.push(item);
      this.addCompareNote(priceBlock.legend);
    }
    layers.overlays.forEach(line => {
      const series = priceChart.addLineSeries({
        color: this.tone(line.color ?? '#2563eb'), lineWidth: 2,
        priceLineVisible: false, lastValueVisible: true, crosshairMarkerVisible: false,
        priceFormat: PRICE_FORMAT
      });
      series.setData(this.lineData(times, line.values));
      priceReadout.push(this.addLegendItem(priceBlock.legend, line.label, this.tone(line.color ?? '#2563eb'), 'bar', line.values));
    });
    layers.priceLines.forEach(pl => {
      candleSeries.createPriceLine({
        price: pl.price, color: this.priceLineColor(pl.label), lineWidth: 1,
        lineStyle: LineStyle.Dashed, axisLabelVisible: true, title: pl.shortLabel ?? pl.label
      });
    });
    this.anchors.push({ chart: priceChart, series: candleSeries, values: this.candles.close });
    this.readouts.push({ items: priceReadout });

    // ----- Các tầng dưới -----
    layers.panes.forEach((pane, i) => {
      const block = this.createBlock(host, pane.title, paneHeight);
      const chart = this.createChart(block.host, paneHeight, i === paneCount - 1);
      this.canvases.push({ chart, container: block.host, min: minPaneHeight(paneCount), height: paneHeight, isPrice: false });
      const items: ReadoutItem[] = [];
      let firstSeries: ISeriesApi<'Line' | 'Histogram'> | null = null;

      pane.lines.forEach(line => {
        const data = toSeriesData(times, this.sourceIndex, line.values, line.kind === 'histogram' ? line.colors : undefined);
        const series = line.kind === 'histogram'
          ? chart.addHistogramSeries({ color: this.tone(line.color ?? '#94a3b8'), priceLineVisible: false, lastValueVisible: true, priceFormat: PRICE_FORMAT })
          : chart.addLineSeries({
              color: this.tone(line.color ?? '#2563eb'), lineWidth: 2,
              priceLineVisible: false, lastValueVisible: true, crosshairMarkerVisible: false,
              priceFormat: PRICE_FORMAT
            });
        series.setData(data as any);
        firstSeries ??= series;
        items.push(this.addLegendItem(block.legend, line.label, this.tone(line.color ?? (line.kind === 'histogram' ? '#94a3b8' : '#2563eb')),
          line.kind === 'histogram' ? 'square' : 'bar', line.values));
      });

      (pane.guides ?? []).forEach(g => {
        firstSeries?.createPriceLine({
          price: g.value, color: '#94a3b8', lineWidth: 1, lineStyle: LineStyle.Dashed, axisLabelVisible: false, title: g.label
        });
        this.addGuideLegend(block.legend, g.value, g.label);
      });
      if (firstSeries) this.anchors.push({ chart, series: firstSeries, values: pane.lines[0].values });
      this.readouts.push({ items });
    });

    this.addPriceLineLegend(host, layers);

    // ----- Đồng bộ trục thời gian + dòng đọc giá trị -----
    this.charts.forEach(chart => {
      chart.timeScale().fitContent();
      chart.timeScale().subscribeVisibleLogicalRangeChange(range => this.onVisibleRange(chart, range));
      chart.subscribeCrosshairMove(param => {
        this.lastParam = param;
        this.updateReadouts(param);
        this.syncCrosshair(chart, param);
      });
    });
    // Cùng bộ ngày (cùng mã): giữ khoảng nhìn người dùng đã chọn; đổi ngày thì vẫn vừa khít như cũ.
    // Chart mới tạo bỏ qua setVisibleLogicalRange cho tới khung hình đầu tiên (và còn tự fit lại), nên đặt ở khung kế tiếp.
    if (keepRange) {
      const range = this.savedRange!;
      const axisChart = this.charts[this.charts.length - 1];
      this.restoreFrame = requestAnimationFrame(() => {
        this.restoreFrame = null;
        if (this.charts[this.charts.length - 1] === axisChart) axisChart.timeScale().setVisibleLogicalRange(range);
      });
    }
    this.updateReadouts(null);

    // ----- Co giãn theo khung chứa -----
    this.observer = new ResizeObserver(() => {
      const width = host.clientWidth;
      if (width > 0) this.charts.forEach(c => c.applyOptions({ width }));
      this.fitHeights();   // khung hẹp hơn thì chú giải xuống dòng nhiều hơn
    });
    this.observer.observe(host);
    this.fitHeights();
  }

  /** Khung nhìn của một tầng đổi (kéo/zoom): cập nhật mốc % của chú giải và đồng bộ sang các tầng còn lại. */
  private onVisibleRange(chart: IChartApi, range: { from: number; to: number } | null): void {
    // mốc % của chú giải là phiên đầu của khung nhìn: kéo/zoom thì cập nhật lại số
    if (range && this.compareValues && chart === this.charts[0]) this.updateReadouts(this.lastParam);
    if (!range || this.syncing) return;
    this.syncing = true;
    try {
      this.charts.forEach(other => { if (other !== chart) other.timeScale().setVisibleLogicalRange(range); });
    } finally {
      this.syncing = false;
    }
  }

  /** Đặt lại chiều cao các tầng theo `totalHeight` hiện tại (null = thường) mà không dựng lại chart: giữ zoom, so sánh, mốc. */
  private applyHeights(): void {
    if (this.canvases.length === 0) return;
    const paneCount = this.canvases.length - 1;
    const { price, pane } = computeHeights(paneCount, this.totalHeight ?? TOTAL_HEIGHT, this.totalHeight !== null);
    for (const c of this.canvases) {
      c.height = c.isPrice ? price : pane;
      c.container.style.height = `${c.height}px`;
      c.chart.applyOptions({ height: c.height });
    }
    this.fitHeights();
  }

  /**
   * Chú giải xuống dòng làm cao hơn dự tính: co canvas để tổng (canvas + chú giải) không vượt TOTAL_HEIGHT.
   * Co các tầng dưới trước (tới mức tối thiểu), rồi mới tới tầng giá.
   */
  private fitHeights(): void {
    const host = this.root?.nativeElement;
    if (!host || this.canvases.length === 0) return;
    let over = host.offsetHeight - (this.totalHeight ?? TOTAL_HEIGHT);
    if (over <= 0) return;
    const order = [...this.canvases.filter(c => !c.isPrice).reverse(), ...this.canvases.filter(c => c.isPrice)];
    for (const c of order) {
      if (over <= 0) break;
      const cut = Math.min(over, c.height - c.min);
      if (cut <= 0) continue;
      c.height -= cut;
      c.container.style.height = `${c.height}px`;
      c.chart.applyOptions({ height: c.height });
      over -= cut;
    }
  }

  /** Đặt/xoá crosshair trên các chart còn lại; cờ chống lặp vì setCrosshairPosition cũng phát sự kiện crosshairMove. */
  private syncCrosshair(source: IChartApi, param: MouseEventParams<Time>): void {
    if (this.crosshairSyncing) return;
    this.crosshairSyncing = true;
    try {
      const others = this.anchors.filter(a => a.chart !== source);
      if (param.time === undefined || !param.point || param.logical === undefined) {
        others.forEach(a => a.chart.clearCrosshairPosition());
        return;
      }
      const k = Math.round(param.logical as number);
      const src = this.sourceIndex[k];
      others.forEach(a => {
        const v = src === undefined ? null : a.values[src];
        if (v === null || v === undefined) a.chart.clearCrosshairPosition();
        else a.chart.setCrosshairPosition(v, param.time as Time, a.series);
      });
    } finally {
      this.crosshairSyncing = false;
    }
  }

  private createBlock(host: HTMLElement, title: string, height: number): { host: HTMLElement; legend: HTMLElement } {
    const block = document.createElement('div');
    block.className = 'indicator-chart-pane';
    const header = document.createElement('div');
    header.className = 'flex flex-wrap items-baseline gap-x-3 gap-y-0.5 px-1 text-xs leading-4 text-gray-600';
    header.style.minHeight = `${TITLE_HEIGHT}px`;
    const titleEl = document.createElement('span');
    titleEl.className = 'font-semibold';
    titleEl.textContent = title;
    const legend = document.createElement('div');
    legend.className = 'indicator-chart-legend flex flex-wrap items-center gap-x-3 gap-y-0.5';
    legend.setAttribute('data-testid', 'legend');
    header.append(titleEl, legend);
    const container = document.createElement('div');
    container.className = 'indicator-chart-container w-full';
    container.style.height = `${height}px`;
    block.append(header, container);
    host.appendChild(block);
    return { host: container, legend };
  }

  /** Mục chú giải của một đường: ô màu đúng màu đường (cột thì ô vuông), tên, và giá trị (cập nhật theo phiên đang trỏ). Chỉ textContent. */
  private addLegendItem(legend: HTMLElement, label: string, color: string, shape: 'bar' | 'square', values: (number | null)[]): ReadoutItem {
    const item = document.createElement('span');
    item.className = 'inline-flex items-center gap-1 whitespace-nowrap';
    item.setAttribute('data-testid', 'legend-item');
    const swatch = document.createElement('span');
    swatch.setAttribute('data-testid', 'legend-swatch');
    swatch.dataset['shape'] = shape;
    swatch.className = 'inline-block shrink-0';
    swatch.style.backgroundColor = color;
    swatch.style.width = shape === 'square' ? '8px' : '14px';
    swatch.style.height = shape === 'square' ? '8px' : '3px';
    swatch.style.borderRadius = shape === 'square' ? '1px' : '2px';
    const name = document.createElement('span');
    name.textContent = label;
    const valueEl = document.createElement('span');
    valueEl.className = 'font-semibold';
    valueEl.style.color = color;
    valueEl.setAttribute('data-testid', 'legend-value');
    item.append(swatch, name, valueEl);
    legend.appendChild(item);
    return { values, valueEl };
  }

  /** Hàng Mở/Cao/Thấp/Đóng + thay đổi so với phiên trước của phiên đang trỏ (hoặc phiên cuối). Chỉ textContent. */
  private addOhlcRow(legend: HTMLElement): OhlcRow {
    const row = document.createElement('span');
    row.className = 'inline-flex flex-wrap items-center gap-x-2 whitespace-nowrap';
    row.setAttribute('data-testid', 'ohlc-row');
    const numbersEl = document.createElement('span');
    numbersEl.className = 'font-semibold text-gray-800';
    const changeEl = document.createElement('span');
    changeEl.className = 'font-semibold';
    changeEl.setAttribute('data-testid', 'ohlc-change');
    row.append(numbersEl, changeEl);
    legend.appendChild(row);
    return { numbersEl, changeEl };
  }

  /** Chỉ số (trong dates) của phiên đầu khung nhìn: mốc 0% của thang phần trăm. */
  private firstVisibleSource(): number {
    const range = this.charts[0]?.timeScale().getVisibleLogicalRange();
    const k = range ? Math.min(this.sourceIndex.length - 1, Math.max(0, Math.ceil(range.from))) : 0;
    return this.sourceIndex[k] ?? 0;
  }

  /** % thay đổi của mã (đóng cửa) từ phiên đầu khung nhìn tới `src`; null nếu thiếu mốc. */
  private stockPercentAt(src: number): number | null {
    const close = this.candles.close;
    const base = close[this.firstVisibleSource()];
    const v = close[src];
    return base > 0 && Number.isFinite(v) ? (v / base - 1) * 100 : null;
  }

  /** Ghi chú % của đường so sánh tại `src`: mốc là giá trị đầu tiên có điểm từ phiên đầu khung nhìn (đúng cách thang % của biểu đồ chọn mốc). */
  private comparePercentAt(src: number, values: (number | null)[]): string {
    const v = values[src];
    if (v === null || v === undefined) return '—';
    let base: number | null = null;
    for (let i = this.firstVisibleSource(); i < values.length; i++) {
      if (values[i] !== null && values[i] !== undefined) { base = values[i]; break; }
    }
    return base !== null && base > 0 ? formatPercent((v / base - 1) * 100) : '—';
  }

  /** Dòng nhỏ nói rõ thang đang là %, vì MA/EMA và vạch giá đã được ẩn. */
  private addCompareNote(legend: HTMLElement): void {
    const note = document.createElement('span');
    note.setAttribute('data-testid', 'compare-note');
    note.className = 'min-w-0 max-w-full break-words text-gray-500';
    note.textContent = 'Thang %: thay đổi từ phiên đầu khung nhìn; đã ẩn MA/EMA và vạch giá';
    legend.appendChild(note);
  }

  private updateOhlc(src: number): void {
    if (!this.ohlc) return;
    if (this.compareValues) {
      const pct = this.stockPercentAt(src);
      this.ohlc.numbersEl.textContent = `${this.compareLine?.stockLabel ?? 'Mã'} ${pct === null ? '—' : formatPercent(pct)}`;
      this.ohlc.changeEl.textContent = '';
      return;
    }
    const { open, high, low, close } = this.candles;
    this.ohlc.numbersEl.textContent =
      `Mở ${formatPrice(open[src])}  Cao ${formatPrice(high[src])}  Thấp ${formatPrice(low[src])}  Đóng ${formatPrice(close[src])}`;
    const prev = src > 0 ? close[src - 1] : undefined;
    if (prev === undefined || prev === null || prev === 0) {
      this.ohlc.changeEl.textContent = '';
      return;
    }
    const diff = close[src] - prev;
    const pct = (diff / prev) * 100;
    const sign = diff >= 0 ? '+' : '−';
    this.ohlc.changeEl.textContent =
      `${sign}${formatPrice(Math.abs(diff))} (${sign}${Math.abs(pct).toLocaleString('vi-VN', { minimumFractionDigits: 2, maximumFractionDigits: 2 })}%)`;
    const colors = chartColors(this.currentTheme);
    this.ohlc.changeEl.style.color = diff >= 0 ? colors.upText : colors.downText;
  }

  /** Chú giải nến: ô xanh/đỏ kèm lời giải thích, không có giá trị. */
  private addCandleLegend(legend: HTMLElement): void {
    const item = document.createElement('span');
    item.className = 'inline-flex items-center gap-1 whitespace-nowrap';
    item.setAttribute('data-testid', 'candle-legend');
    [UP_COLOR, DOWN_COLOR].forEach(color => {
      const box = document.createElement('span');
      box.className = 'inline-block shrink-0';
      box.style.cssText = `width:8px;height:8px;border-radius:1px;background-color:${color}`;
      item.appendChild(box);
    });
    const text = document.createElement('span');
    text.textContent = 'Nến: xanh = phiên tăng, đỏ = phiên giảm';
    item.appendChild(text);
    legend.appendChild(item);
  }

  /** Vạch tham chiếu của tầng (ví dụ "70 Quá mua") nằm cùng dòng chú giải để người xem biết vạch mờ đó là gì. */
  private addGuideLegend(legend: HTMLElement, value: number, label: string): void {
    const item = document.createElement('span');
    item.className = 'inline-flex items-center gap-1 whitespace-nowrap text-gray-500';
    const dash = document.createElement('span');
    dash.className = 'inline-block shrink-0';
    dash.style.cssText = 'width:14px;height:0;border-top:2px dashed #94a3b8';
    const text = document.createElement('span');
    text.setAttribute('data-testid', 'legend-guide');
    text.textContent = `${this.formatValue(value)} ${label}`;
    item.append(dash, text);
    legend.appendChild(item);
  }

  /** Chú giải các đường ngang trên tầng giá (hỗ trợ, kháng cự, cắt lỗ, Fibonacci...): vạch đứt nét đúng màu + nhãn + giá. */
  private addPriceLineLegend(host: HTMLElement, layers: GroupLayers): void {
    if (layers.priceLines.length === 0) return;
    const list = document.createElement('div');
    list.className = 'flex flex-wrap items-center gap-x-3 gap-y-0.5 px-1 pt-1 text-xs text-gray-600';
    list.setAttribute('data-testid', 'price-line-legend');
    layers.priceLines.forEach(pl => {
      const item = document.createElement('span');
      item.className = 'inline-flex items-center gap-1 whitespace-nowrap';
      item.setAttribute('data-testid', 'price-line-item');
      const swatch = document.createElement('span');
      swatch.setAttribute('data-testid', 'price-line-swatch');
      swatch.className = 'inline-block shrink-0';
      swatch.style.cssText = `width:14px;height:0;border-top:2px dashed ${this.priceLineColor(pl.label)}`;
      const text = document.createElement('span');
      text.textContent = `${pl.label} · ${this.formatValue(pl.price)}`;
      item.append(swatch, text);
      list.appendChild(item);
    });
    host.appendChild(list);
  }

  private createChart(container: HTMLElement, height: number, showTime: boolean): IChartApi {
    const c = chartColors(this.currentTheme);
    const chart = createChart(container, {
      layout: { background: { color: c.background }, textColor: c.text, fontFamily: 'system-ui, sans-serif' },
      grid: { vertLines: { color: c.grid }, horzLines: { color: c.grid } },
      crosshair: {
        mode: 0,
        vertLine: { color: c.crosshair, labelBackgroundColor: c.crosshairLabel },
        horzLine: { color: c.crosshair, labelBackgroundColor: c.crosshairLabel }
      },
      // Cùng bề rộng trục giá ở mọi tầng, để vùng vẽ (và các bar) thẳng cột với nhau
      rightPriceScale: { borderColor: c.border, minimumWidth: 72 },
      timeScale: { borderColor: c.border, timeVisible: false, visible: showTime },
      width: container.clientWidth || this.root.nativeElement.clientWidth || 600,
      height
    });
    this.charts.push(chart);
    return chart;
  }

  /** Điểm null thành điểm trống (có time, không có value) để mọi chuỗi cùng số bar với tầng giá. */
  private lineData(times: string[], values: (number | null)[]): any[] {
    return toSeriesData(times, this.sourceIndex, values);
  }

  /** Tooltip của các marker: hiện khi trỏ chuột vào phiên có marker kèm tooltip. Chỉ textContent, vì nội dung đến từ người dùng và dữ liệu. */
  private attachMarkerTooltip(chart: IChartApi, host: HTMLElement, canvasHost: HTMLElement): void {
    if (this.markerTooltips.size === 0) return;
    const tip = document.createElement('div');
    tip.setAttribute('data-testid', 'marker-tooltip');
    tip.className = 'absolute pointer-events-none bg-gray-900 text-white text-xs rounded-lg px-3 py-2 shadow-lg z-50 max-w-xs';
    tip.style.display = 'none';
    host.appendChild(tip);
    chart.subscribeCrosshairMove(param => {
      const lines = typeof param.time === 'string' && param.point ? this.markerTooltips.get(param.time) : undefined;
      if (!lines || lines.length === 0) {
        tip.style.display = 'none';
        return;
      }
      tip.replaceChildren(...[param.time as string, ...lines].map((text, i) => {
        const row = document.createElement('div');
        row.className = i === 0 ? 'font-medium text-gray-300 mb-1' : '';
        row.textContent = text;
        return row;
      }));
      tip.style.display = 'block';
      const x = param.point!.x;
      const top = canvasHost.offsetTop + Math.max(0, param.point!.y - 10);
      const left = x + tip.offsetWidth + 20 > host.clientWidth ? Math.max(0, x - tip.offsetWidth - 10) : x + 10;
      tip.style.left = `${left}px`;
      tip.style.top = `${top}px`;
    });
  }

  private updateReadouts(param: MouseEventParams<Time> | null): void {
    let position = this.sourceIndex.length - 1;
    if (param?.logical !== undefined && param.point) {
      const k = Math.round(param.logical as number);
      if (k >= 0 && k < this.sourceIndex.length) position = k;
    }
    const src = this.sourceIndex[position];
    this.updateOhlc(src);
    this.readouts.forEach(r => r.items.forEach(item => {
      const v = item.values[src];
      item.valueEl.textContent = item.fmt ? item.fmt(src) : (v === null || v === undefined ? '—' : this.formatValue(v));
    }));
  }

  private formatValue(v: number): string {
    return formatAxisValue(v);
  }

  /** Màu đường ngang theo giao diện: nhãn của đường là chữ cùng màu nên mỗi chế độ có sắc riêng đạt >= 4,5:1 trên nền biểu đồ. */
  private priceLineColor(label: string): string {
    const c = chartColors(this.currentTheme);
    if (label.startsWith('Cắt lỗ') || label.startsWith('Kháng cự')) return c.lineLoss;
    if (label.startsWith('Chốt lời') || label.startsWith('Hỗ trợ') || label.startsWith('Mục tiêu')) return c.lineProfit;
    if (label.startsWith('Fib')) return c.lineFib;
    if (label.endsWith('swing')) return c.lineSwing;
    return c.lineEntry;
  }

  private teardown(): void {
    if (this.restoreFrame !== null) cancelAnimationFrame(this.restoreFrame);
    this.restoreFrame = null;
    this.observer?.disconnect();
    this.observer = null;
    this.charts.forEach(c => c.remove());
    this.charts = [];
    this.readouts = [];
    this.canvases = [];
    this.ohlc = null;
    this.anchors = [];
    this.sourceIndex = [];
    this.markerTooltips = new Map();
    this.appliedMarkers = 0;
    this.compareValues = null;
    this.lastParam = null;
    this.syncing = false;
    this.crosshairSyncing = false;
    const host = this.root?.nativeElement;
    if (host) host.replaceChildren();
  }
}
