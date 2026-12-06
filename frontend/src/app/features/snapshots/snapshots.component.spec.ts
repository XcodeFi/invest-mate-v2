import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { SnapshotsComponent } from './snapshots.component';
import { Snapshot, SnapshotComparison, SnapshotService } from '../../core/services/snapshot.service';
import { PortfolioService } from '../../core/services/portfolio.service';
import { NotificationService } from '../../core/services/notification.service';

/**
 * Backend (SnapshotService, CompareSnapshotsQuery) đã lưu/trả các trường phần trăm theo ĐƠN VỊ PHẦN TRĂM (-0.24 nghĩa là -0.24%).
 * Trang không được nhân thêm 100 (lỗi gốc: ngày -0.24% hiện thành -24.24%).
 */
const snap = (over: Partial<Snapshot> = {}): Snapshot => ({
  id: 's1', portfolioId: 'p1', snapshotDate: '2026-08-14T00:00:00Z',
  totalValue: 49878795, cashBalance: 10000000, investedValue: 39878795, unrealizedPnL: -121205, realizedPnL: 0,
  dailyReturn: -0.2424, cumulativeReturn: 1.2345,
  positions: [{ symbol: 'FPT', quantity: 100, averageCost: 100000, marketPrice: 99000, marketValue: 39878795, unrealizedPnL: -121205, weight: 35.5 }],
  ...over
});

describe('SnapshotsComponent', () => {
  let fixture: ComponentFixture<SnapshotsComponent>;
  let cmp: SnapshotsComponent;
  let snapshots: jasmine.SpyObj<SnapshotService>;
  const text = () => (fixture.nativeElement as HTMLElement).textContent!.replace(/\s+/g, ' ');

  function setup(query: Record<string, string> = {}) {
    const portfolios = jasmine.createSpyObj<PortfolioService>('PortfolioService', ['getAll']);
    portfolios.getAll.and.returnValue(of([]));
    snapshots = jasmine.createSpyObj<SnapshotService>('SnapshotService', ['getSnapshotAtDate', 'compareSnapshots', 'takeSnapshot']);
    snapshots.getSnapshotAtDate.and.returnValue(of(snap()));
    TestBed.configureTestingModule({
      imports: [SnapshotsComponent],
      providers: [
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap: convertToParamMap(query) } } },
        { provide: PortfolioService, useValue: portfolios },
        { provide: SnapshotService, useValue: snapshots },
        { provide: NotificationService, useValue: jasmine.createSpyObj<NotificationService>('NotificationService', ['error', 'success']) },
      ]
    });
    fixture = TestBed.createComponent(SnapshotsComponent);
    cmp = fixture.componentInstance;
    cmp.selectedPortfolioId = 'p1';
    fixture.detectChanges();
  }

  describe('đơn vị phần trăm', () => {
    beforeEach(() => setup());

    it('tra cứu ngày: tỷ trọng vị thế hiện đúng (35.5 → 35.5%)', () => {
      cmp.activeTab = 'lookup';
      cmp.lookupSnapshot_result = snap();
      fixture.detectChanges();

      const t = text();
      expect(t).toContain('35.5%');
      expect(t).not.toContain('3550.0%');
    });

    it('so sánh: % thay đổi giá trị, chênh lệch lợi suất và lợi suất hai snapshot hiện đúng đơn vị', () => {
      const comparison: SnapshotComparison = {
        portfolioId: 'p1', snapshot1: snap({ cumulativeReturn: 1 }), snapshot2: snap({ cumulativeReturn: 1.5 }),
        valueChange: -121205, valueChangePercent: -0.24, returnDifference: 0.5
      };
      cmp.activeTab = 'compare';
      cmp.comparison = comparison;
      fixture.detectChanges();

      const t = text();
      expect(t).toContain('-0.24%');
      expect(t).toContain('+0.50%');
      expect(t).toContain('1.00%');
      expect(t).toContain('1.50%');
      expect(t).not.toContain('-24.00%');
      expect(t).not.toContain('+50.00%');
    });
  });

  describe('chỉ còn Time Travel (diễn biến theo thời gian nằm ở Phân tích → Equity Curve)', () => {
    beforeEach(() => setup());

    it('không còn tab Timeline, bảng timeline hay thẻ tóm tắt "Giá trị hiện tại"; mặc định mở Tra cứu ngày', () => {
      const t = text();
      expect(t).not.toContain('Timeline');
      expect(t).not.toContain('Giá trị hiện tại');
      expect(t).not.toContain('Lợi suất tích luỹ');
      expect(cmp.activeTab).toBe('lookup');
      expect(t).toContain('Tra cứu ngày');
      expect(t).toContain('So sánh');
    });

    it('có liên kết sang Equity Curve của đúng danh mục đang chọn', () => {
      const a = (fixture.nativeElement as HTMLElement).querySelector('[data-testid="equity-link"]') as HTMLAnchorElement;
      expect(a.textContent).toContain('Xem diễn biến theo thời gian ở Phân tích → Equity Curve');
      expect(a.getAttribute('href')).toContain('/analytics');
      expect(a.getAttribute('href')).toContain('portfolioId=p1');
      expect(a.getAttribute('href')).toContain('tab=equity');
    });
  });

  describe('liên kết sâu từ Equity Curve (?portfolioId&date)', () => {
    it('mở Tra cứu ngày và tra cứu NGAY đúng ngày UTC của điểm đã bấm (không lệch múi giờ)', () => {
      setup({ portfolioId: 'p2', date: '2026-08-14' });
      expect(cmp.selectedPortfolioId).toBe('p2');
      expect(cmp.activeTab).toBe('lookup');
      expect(cmp.lookupDate).toBe('2026-08-14');
      expect(snapshots.getSnapshotAtDate).toHaveBeenCalledOnceWith('p2', '2026-08-14');
      expect(cmp.lookupSnapshot_result).not.toBeNull();
    });

    it('ngày không đúng dạng YYYY-MM-DD thì bỏ qua, không tra cứu', () => {
      setup({ portfolioId: 'p2', date: '14/08/2026' });
      expect(snapshots.getSnapshotAtDate).not.toHaveBeenCalled();
    });

    it('chỉ có portfolioId thì chọn danh mục, chưa tra cứu', () => {
      setup({ portfolioId: 'p2' });
      expect(cmp.selectedPortfolioId).toBe('p2');
      expect(snapshots.getSnapshotAtDate).not.toHaveBeenCalled();
    });

    it('ngày có trong query nhưng không có snapshot: báo không tìm thấy', () => {
      const portfolios = jasmine.createSpyObj<PortfolioService>('PortfolioService', ['getAll']);
      portfolios.getAll.and.returnValue(of([]));
      const svc = jasmine.createSpyObj<SnapshotService>('SnapshotService', ['getSnapshotAtDate']);
      svc.getSnapshotAtDate.and.returnValue(throwError(() => new Error('404')));
      TestBed.configureTestingModule({
        imports: [SnapshotsComponent],
        providers: [
          provideRouter([]),
          { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap: convertToParamMap({ portfolioId: 'p2', date: '2026-08-14' }) } } },
          { provide: PortfolioService, useValue: portfolios }, { provide: SnapshotService, useValue: svc },
          { provide: NotificationService, useValue: jasmine.createSpyObj<NotificationService>('NotificationService', ['error', 'success']) },
        ]
      });
      fixture = TestBed.createComponent(SnapshotsComponent);
      fixture.detectChanges();
      expect(fixture.componentInstance.lookupNotFound).toBeTrue();
    });
  });
});
