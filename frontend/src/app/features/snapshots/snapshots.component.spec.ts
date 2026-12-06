import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { SnapshotsComponent } from './snapshots.component';
import { Snapshot, SnapshotComparison, SnapshotService } from '../../core/services/snapshot.service';
import { PortfolioService } from '../../core/services/portfolio.service';
import { NotificationService } from '../../core/services/notification.service';

/**
 * Backend (SnapshotService, CompareSnapshotsQuery) đã lưu/trả các trường này theo ĐƠN VỊ PHẦN TRĂM (-0.24 nghĩa là -0.24%).
 * Trang không được nhân thêm 100 (lỗi gốc: ngày -0.24% hiện thành -24.24%).
 */
const snap = (over: Partial<Snapshot> = {}): Snapshot => ({
  id: 's1', portfolioId: 'p1', snapshotDate: '2026-08-14T00:00:00Z',
  totalValue: 49878795, cashBalance: 10000000, investedValue: 39878795, unrealizedPnL: -121205, realizedPnL: 0,
  dailyReturn: -0.2424, cumulativeReturn: 1.2345,
  positions: [{ symbol: 'FPT', quantity: 100, averageCost: 100000, marketPrice: 99000, marketValue: 39878795, unrealizedPnL: -121205, weight: 35.5 }],
  ...over
});

describe('SnapshotsComponent — đơn vị phần trăm', () => {
  let fixture: ComponentFixture<SnapshotsComponent>;
  let cmp: SnapshotsComponent;
  const text = () => (fixture.nativeElement as HTMLElement).textContent!.replace(/\s+/g, ' ');

  beforeEach(async () => {
    const portfolios = jasmine.createSpyObj<PortfolioService>('PortfolioService', ['getAll']);
    portfolios.getAll.and.returnValue(of([]));
    await TestBed.configureTestingModule({
      imports: [SnapshotsComponent],
      providers: [
        provideRouter([]),
        { provide: PortfolioService, useValue: portfolios },
        { provide: SnapshotService, useValue: jasmine.createSpyObj<SnapshotService>('SnapshotService', ['getTimeline', 'getSnapshotAtDate', 'compareSnapshots', 'takeSnapshot']) },
        { provide: NotificationService, useValue: jasmine.createSpyObj<NotificationService>('NotificationService', ['error', 'success']) },
      ]
    }).compileComponents();
    fixture = TestBed.createComponent(SnapshotsComponent);
    cmp = fixture.componentInstance;
    cmp.selectedPortfolioId = 'p1';
    fixture.detectChanges();
  });

  it('timeline: lợi suất ngày -0.2424 hiện -0.24% và tích luỹ 1.2345 hiện 1.23% (thẻ tóm tắt, bảng, thẻ di động)', () => {
    cmp.timeline = [snap()];
    cmp.latestSnapshot = cmp.timeline[0];
    fixture.detectChanges();

    const t = text();
    expect(t).toContain('-0.24%');
    expect(t).toContain('1.23%');
    expect(t).not.toContain('-24.24%');
    expect(t).not.toContain('123.45%');
    expect((t.match(/1\.23%/g) ?? []).length).toBeGreaterThanOrEqual(3);   // thẻ tóm tắt + bảng + thẻ di động
  });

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

  it('hộp chi tiết snapshot: tích luỹ và tỷ trọng hiện đúng đơn vị', () => {
    cmp.selectedSnapshot = snap();
    fixture.detectChanges();

    const t = text();
    expect(t).toContain('1.23%');
    expect(t).toContain('35.5%');
    expect(t).not.toContain('3550.0%');
  });
});
