import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { InvestmentTreeService } from '../../core/services/investment-tree.service';
import { TradeService } from '../../core/services/trade.service';
import { makeEmptyTreeDto, makeTreeDto } from '../../shared/investment-tree/tree-test-data';
import { InvestmentTreeComponent } from './investment-tree.component';

describe('InvestmentTreeComponent', () => {
  let tree: jasmine.SpyObj<InvestmentTreeService>;
  const f = (n: number, s: number, fa: number, fs: number) => ({ sweetCount: n, sweetSum: s, fallenCount: fa, fallenSum: fs });

  function build(dto = makeTreeDto()): ComponentFixture<InvestmentTreeComponent> {
    tree.getTree.and.returnValue(of(dto));
    const fixture = TestBed.createComponent(InvestmentTreeComponent);
    fixture.detectChanges();
    return fixture;
  }
  const text = (fx: ComponentFixture<InvestmentTreeComponent>, test: string) =>
    (fx.nativeElement.querySelector(`[data-test="${test}"]`) as HTMLElement | null)?.textContent?.replace(/\s+/g, ' ').trim() ?? null;

  beforeEach(async () => {
    tree = jasmine.createSpyObj('InvestmentTreeService', ['getTree']);
    const trades = jasmine.createSpyObj('TradeService', ['getLastActivity']);
    trades.getLastActivity.and.returnValue(of({ lastTradeDate: null, daysSince: 5 }));
    await TestBed.configureTestingModule({
      imports: [InvestmentTreeComponent],
      providers: [provideRouter([]), { provide: InvestmentTreeService, useValue: tree }, { provide: TradeService, useValue: trades }],
    }).compileComponents();
  });

  it('vẽ cây lớn và in dòng trạng thái thật', () => {
    const fx = build(makeTreeDto({ twr12m: 12.5, mtdReturn: -8, vnIndexMtd: -10 }));
    expect(fx.nativeElement.querySelector('app-tree-scene')).not.toBeNull();
    expect(text(fx, 'tree-status')).toBe('12 tháng +12,5% · Tháng này −8,0% (VN-Index −10,0%)');
  });

  it('Rễ in đủ ba số và nêu thất bại đã học', () => {
    const fx = build(makeTreeDto({ roots: { lessons: 3, reviews: 5, lossReviews: 2 } }));
    const t = text(fx, 'panel-roots')!;
    expect(t).toContain('Bài học đã học: 3');
    expect(t).toContain('Review kế hoạch: 5');
    expect(t).toContain('Thất bại đã học (review lỗ): 2');
  });

  it('Cành in số kế hoạch đã thực hiện trong 12 tháng (số thật, không bị cắt ở 12)', () => {
    expect(text(build(makeTreeDto({ branches: 40 })), 'panel-branches')).toContain('40 kế hoạch');
  });

  it('Lá in điểm kỷ luật và số ngày tưới; thiếu điểm thì nói chưa đủ dữ liệu kỷ luật', () => {
    const a = build(makeTreeDto({ discipline: 72, careDays: 9 }));
    expect(text(a, 'panel-leaves')).toContain('Điểm kỷ luật: 72');
    expect(text(a, 'panel-leaves')).toContain('Tưới 9/14 ngày');
    expect(text(build(makeTreeDto({ discipline: null })), 'panel-leaves')).toContain('chưa đủ dữ liệu kỷ luật');
  });

  describe('Quả', () => {
    const dto = () => makeTreeDto({
      periods: { month: f(1, 1_000_000, 0, 0), quarter: f(3, 3_500_000, 2, -400_000), year: f(7, 9_000_000, 4, -1_250_000) },
      greenCount: 2, unrealizedSum: 750_000,
    });

    it('mặc định theo tháng; đổi chip thì đổi số in và số quả vẽ', () => {
      const fx = build(dto());
      expect(text(fx, 'panel-fruit')).toContain('Trái ngọt: 1 lệnh bán lãi (+1.000.000 ₫)');
      (fx.nativeElement.querySelector('[data-test="period-quarter"]') as HTMLElement).click();
      fx.detectChanges();
      expect(text(fx, 'panel-fruit')).toContain('Trái ngọt: 3 lệnh bán lãi (+3.500.000 ₫)');
      expect(text(fx, 'panel-fruit')).toContain('Trái rụng: 2 lệnh bán lỗ (−400.000 ₫)');
      expect(fx.nativeElement.querySelectorAll('.tree-sweet-fruit').length).toBe(3);
      (fx.nativeElement.querySelector('[data-test="period-year"]') as HTMLElement).click();
      fx.detectChanges();
      expect(text(fx, 'panel-fruit')).toContain('Trái ngọt: 7 lệnh bán lãi (+9.000.000 ₫)');
      expect(fx.nativeElement.querySelectorAll('.tree-sweet-fruit').length).toBe(7);
    });

    it('chip đang chọn có aria-pressed; trái xanh là vị thế đang lãi kèm tổng chưa chốt', () => {
      const fx = build(dto());
      expect(fx.nativeElement.querySelector('[data-test="period-month"]').getAttribute('aria-pressed')).toBe('true');
      expect(fx.nativeElement.querySelector('[data-test="period-year"]').getAttribute('aria-pressed')).toBe('false');
      expect(text(fx, 'panel-fruit')).toContain('Trái xanh: 2 vị thế đang lãi');
    });

    it('tổng chưa chốt là dòng riêng, ghi rõ là của tất cả vị thế, không dính vào trái xanh', () => {
      const fx = build(makeTreeDto({ greenCount: 2, unrealizedSum: -1_109_410 }));
      const green = fx.nativeElement.querySelector('[data-test="fruit-green"]') as HTMLElement;
      const open = fx.nativeElement.querySelector('[data-test="fruit-unrealized"]') as HTMLElement;
      expect(green.textContent!.trim()).toBe('Trái xanh: 2 vị thế đang lãi');
      expect(open.textContent!.trim()).toBe('Chưa chốt (tất cả vị thế): −1.109.410 ₫');
    });

    it('số tháng này bất thường: in số thật kèm ghi chú ở bảng thân và tán', () => {
      const fx = build(makeTreeDto({ mtdReturn: -324.7, mtdSuspect: true, twr12m: -120, twr12mSuspect: true }));
      const t = text(fx, 'panel-stem')!;
      expect(t).toContain('−324,7% (bất thường — kiểm tra dữ liệu nạp/rút)');
      expect(t).toContain('−120,0% (bất thường — kiểm tra dữ liệu nạp/rút)');
    });

    it('số bình thường: không có ghi chú bất thường', () => {
      expect(text(build(makeTreeDto({ mtdReturn: -8 })), 'panel-stem')).not.toContain('bất thường');
    });
  });

  describe('Thời tiết', () => {
    it('in dòng thời tiết theo thị trường', () => {
      expect(text(build(makeTreeDto({ weather: 'storm' })), 'panel-weather')).toContain('Trời giông');
    });
    it('có cắt lỗ bị bỏ qua: không có cớ thời tiết, nêu mã', () => {
      const t = text(build(makeTreeDto({ weather: 'sunny', weatherTextSuppressed: true, breachedSymbols: ['HPG', 'FPT'] })), 'panel-weather')!;
      expect(t).not.toContain('Trời nắng');
      expect(t).toContain('HPG, FPT');
    });
    it('không có dữ liệu thị trường: nói rõ', () => {
      expect(text(build(makeTreeDto({ weather: 'none' })), 'panel-weather')).toContain('Chưa có dữ liệu VN-Index');
    });
  });

  it('Gợi ý có liên kết khi có đường dẫn', () => {
    const fx = build(makeTreeDto({ suggestion: { code: 'lesson', text: 'Học bài tiếp theo', route: '/help/lessons/r-multiple' } }));
    expect(fx.nativeElement.querySelector('a[data-test="tree-suggestion"]').getAttribute('href')).toBe('/help/lessons/r-multiple');
  });

  it('Seedling và Young hiện câu riêng, không số kích thước giả', () => {
    expect(text(build(makeTreeDto({ growthState: 'Seedling', twr12m: null, mtdReturn: null })), 'tree-status')).toBe('Chưa có kết quả');
    const young = build(makeTreeDto({ growthState: 'Young', twr12m: null }));
    expect(text(young, 'panel-stem')).toContain('Cây non — chưa đủ 12 tháng dữ liệu');
    expect(text(young, 'panel-stem')).not.toMatch(/NaN|undefined|null/);
  });

  it('dữ liệu cũ hiện huy hiệu', () => {
    expect(text(build(makeTreeDto({ isStale: true, latestSnapshotDate: '2026-11-30T00:00:00Z' })), 'tree-stale')).toBe('Dữ liệu cũ (30/11)');
  });

  it('mọi kênh null: trang vẫn dựng, không có NaN/undefined/null trong chữ', () => {
    const fx = build(makeEmptyTreeDto());
    expect((fx.nativeElement as HTMLElement).textContent).not.toMatch(/NaN|undefined|null/);
  });

  it('lỗi tải: báo một dòng và có nút thử lại gọi lại dịch vụ', () => {
    tree.getTree.and.returnValue(throwError(() => new Error('boom')));
    const fx = TestBed.createComponent(InvestmentTreeComponent);
    fx.detectChanges();
    expect(text(fx, 'tree-error')).toContain('Chưa tải được cây đầu tư');
    tree.getTree.and.returnValue(of(makeTreeDto()));
    (fx.nativeElement.querySelector('[data-test="tree-retry"]') as HTMLElement).click();
    fx.detectChanges();
    expect(tree.getTree).toHaveBeenCalledTimes(2);
    expect(fx.nativeElement.querySelector('app-tree-scene')).not.toBeNull();
  });
});
