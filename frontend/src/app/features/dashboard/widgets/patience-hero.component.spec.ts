import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { InvestmentTreeService } from '../../../core/services/investment-tree.service';
import { makeTreeDto } from '../../../shared/investment-tree/tree-test-data';
import { MoodService, TodayMoodDto } from '../../../core/services/mood.service';
import { TradeService } from '../../../core/services/trade.service';
import { PatienceHeroComponent } from './patience-hero.component';
import { QUOTES } from './patience-quotes';

describe('PatienceHeroComponent', () => {
  let moodService: jasmine.SpyObj<MoodService>;
  let tradeService: jasmine.SpyObj<TradeService>;
  let treeService: jasmine.SpyObj<InvestmentTreeService>;

  function build(
    activity: { lastTradeDate: string | null; daysSince: number | null },
    today: TodayMoodDto
  ): ComponentFixture<PatienceHeroComponent> {
    tradeService.getLastActivity.and.returnValue(of(activity));
    moodService.getToday.and.returnValue(of(today));
    const fixture = TestBed.createComponent(PatienceHeroComponent);
    fixture.detectChanges();
    return fixture;
  }

  beforeEach(async () => {
    moodService = jasmine.createSpyObj('MoodService', ['getToday', 'setMood', 'markOverride']);
    tradeService = jasmine.createSpyObj('TradeService', ['getLastActivity']);
    treeService = jasmine.createSpyObj('InvestmentTreeService', ['getTree']);
    treeService.getTree.and.returnValue(of(makeTreeDto()));
    moodService.setMood.and.returnValue(of(void 0));
    moodService.markOverride.and.returnValue(of(void 0));

    await TestBed.configureTestingModule({
      imports: [PatienceHeroComponent],
      providers: [
        provideRouter([]),
        { provide: MoodService, useValue: moodService },
        { provide: TradeService, useValue: tradeService },
        { provide: InvestmentTreeService, useValue: treeService },
      ],
    }).compileComponents();
  });

  describe('lịch sử và nguồn từ agent', () => {
    const q = (f: ComponentFixture<PatienceHeroComponent>, id: string) => f.nativeElement.querySelector(`[data-test="${id}"]`) as HTMLElement | null;

    it('có link "xem lịch sử" tới /mood-journal cạnh nút đổi', () => {
      const fixture = build({ lastTradeDate: null, daysSince: null }, { mood: 'Calm', overrode: false });

      const link = q(fixture, 'mood-history-link')!;
      expect(link.textContent).toContain('xem lịch sử');
      expect(link.getAttribute('href')).toBe('/mood-journal');
      expect(q(fixture, 'mood-change')).not.toBeNull();
    });

    it('tâm trạng cảm xúc do agent ghi: hiện nhãn kèm "(từ agent)"', () => {
      const fixture = build({ lastTradeDate: null, daysSince: null }, { mood: 'Fomo', overrode: false, fromAgent: true });

      expect(q(fixture, 'mood-current')!.textContent).toContain('FOMO');
      expect(q(fixture, 'mood-agent')!.textContent).toContain('(từ agent)');
    });

    it('Bình tĩnh do agent ghi: server trả mood null nên vẫn hỏi lại, kèm ghi chú "(từ agent)"', () => {
      const fixture = build({ lastTradeDate: null, daysSince: null }, { mood: null, overrode: false, fromAgent: true });

      expect(q(fixture, 'mood-Calm')).not.toBeNull();   // bảng chọn hiện
      expect(q(fixture, 'mood-agent-note')!.textContent).toContain('từ agent');
      expect(q(fixture, 'mood-current')).toBeNull();
    });

    it('agent ghi trạng thái cảm xúc rồi người dùng bấm "đổi": KHÔNG có câu "Trợ lý đã ghi Bình tĩnh" (đó là câu của trường hợp Bình tĩnh)', () => {
      const fixture = build({ lastTradeDate: null, daysSince: null }, { mood: 'Fomo', overrode: false, fromAgent: true });

      (q(fixture, 'mood-change') as HTMLButtonElement).click();
      fixture.detectChanges();

      expect(q(fixture, 'mood-Calm')).not.toBeNull();   // bảng chọn đã mở
      expect(q(fixture, 'mood-agent-note')).toBeNull();
    });

    it('tâm trạng do chính người dùng chấm thì không có nhãn từ agent', () => {
      const fixture = build({ lastTradeDate: null, daysSince: null }, { mood: 'Calm', overrode: false });

      expect(q(fixture, 'mood-agent')).toBeNull();
      expect(q(fixture, 'mood-agent-note')).toBeNull();
    });

    it('người dùng tự chấm lại thì nhãn "(từ agent)" biến mất', () => {
      const fixture = build({ lastTradeDate: null, daysSince: null }, { mood: null, overrode: false, fromAgent: true });

      (q(fixture, 'mood-Calm') as HTMLButtonElement).click();
      fixture.detectChanges();

      expect(q(fixture, 'mood-agent-note')).toBeNull();
      expect(q(fixture, 'mood-agent')).toBeNull();
      expect(q(fixture, 'mood-current')!.textContent).toContain('Bình tĩnh');
    });
  });

  describe('đồng hồ kiên nhẫn', () => {
    it('hiện số ngày thật, không bị cắt ở trần 14 ngày của hình ảnh', () => {
      const fixture = build({ lastTradeDate: '2026-01-05', daysSince: 200 }, { mood: null, overrode: false });

      const text = fixture.nativeElement.querySelector('[data-test="patience-counter"]').textContent;
      expect(text).toContain('200');
      expect(fixture.componentInstance.calm).toBe(1);
    });

    it('chưa có lệnh nào thì nói thẳng, không bịa số ngày', () => {
      const fixture = build({ lastTradeDate: null, daysSince: null }, { mood: null, overrode: false });

      const text = fixture.nativeElement.querySelector('[data-test="patience-counter"]').textContent;
      expect(text).toContain('Chưa có lệnh nào');
      expect(text).not.toContain('0 ngày');
    });

    it('vừa đặt lệnh hôm nay thì mặt nước động nhất', () => {
      const fixture = build({ lastTradeDate: '2026-08-11', daysSince: 0 }, { mood: null, overrode: false });

      expect(fixture.componentInstance.calm).toBe(0);
      expect(fixture.nativeElement.querySelector('[data-test="patience-counter"]').textContent)
        .toContain('Hôm nay vừa đặt lệnh');
    });

    it('API lỗi thì không vỡ trang, chỉ không có số ngày', () => {
      tradeService.getLastActivity.and.returnValue(throwError(() => new Error('500')));
      moodService.getToday.and.returnValue(of({ mood: null, overrode: false }));

      const fixture = TestBed.createComponent(PatienceHeroComponent);
      fixture.detectChanges();

      expect(fixture.componentInstance.daysSince).toBeNull();
      expect(fixture.nativeElement.querySelector('[data-test="patience-counter"]')).toBeTruthy();
    });
  });

  describe('chấm tâm trạng', () => {
    it('chưa chấm thì hiện bảng chọn và dùng nhóm châm ngôn Bình tĩnh', () => {
      const fixture = build({ lastTradeDate: null, daysSince: null }, { mood: null, overrode: false });

      expect(fixture.nativeElement.querySelector('[data-test="mood-Fomo"]')).toBeTruthy();
      expect(QUOTES.Calm).toContain(fixture.componentInstance.quote);
    });

    it('bấm một trạng thái thì gọi API, thu bảng chọn lại và phát sự kiện', () => {
      const fixture = build({ lastTradeDate: null, daysSince: null }, { mood: null, overrode: false });
      const emitted: TodayMoodDto[] = [];
      fixture.componentInstance.moodChange.subscribe(e => emitted.push(e));

      fixture.nativeElement.querySelector('[data-test="mood-Fomo"]').click();
      fixture.detectChanges();

      expect(moodService.setMood).toHaveBeenCalledWith('Fomo');
      expect(emitted).toEqual([{ mood: 'Fomo', overrode: false }]);
      expect(fixture.nativeElement.querySelector('[data-test="mood-current"]').textContent).toContain('FOMO');
    });

    it('đã chấm từ trước thì hiện trạng thái kèm nút đổi, không hỏi lại', () => {
      const fixture = build({ lastTradeDate: null, daysSince: null }, { mood: 'Revenge', overrode: false });

      expect(fixture.nativeElement.querySelector('[data-test="mood-current"]').textContent).toContain('Cay cú');
      expect(fixture.nativeElement.querySelector('[data-test="mood-Fomo"]')).toBeNull();
    });

    it('châm ngôn đổi theo trạng thái đã chấm', () => {
      const fixture = build({ lastTradeDate: null, daysSince: null }, { mood: 'Revenge', overrode: false });

      expect(QUOTES.Revenge).toContain(fixture.componentInstance.quote);
    });

    it('trạng thái khác Bình tĩnh thì làm tối cảnh câu', () => {
      const fixture = build({ lastTradeDate: null, daysSince: null }, { mood: 'Fear', overrode: false });

      expect(fixture.componentInstance.isEmotional).toBeTrue();
    });

    it('Bình tĩnh KHÔNG làm tối cảnh câu', () => {
      const fixture = build({ lastTradeDate: null, daysSince: null }, { mood: 'Calm', overrode: false });

      expect(fixture.componentInstance.isEmotional).toBeFalse();
    });
  });

  describe('nút "đổi" không được thành đường thoát', () => {
    it('mở lại bảng chọn nhưng vẫn giữ trạng thái đang có cảm xúc', () => {
      const fixture = build({ lastTradeDate: null, daysSince: null }, { mood: 'Fomo', overrode: false });

      fixture.nativeElement.querySelector('[data-test="mood-change"]').click();
      fixture.detectChanges();

      expect(fixture.nativeElement.querySelector('[data-test="mood-Calm"]')).toBeTruthy();
      expect(fixture.componentInstance.mood).toBe('Fomo');
      expect(fixture.componentInstance.isEmotional).toBeTrue();
    });

    it('mở lại bảng chọn KHÔNG phát sự kiện gỡ lớp phủ', () => {
      const fixture = build({ lastTradeDate: null, daysSince: null }, { mood: 'Fomo', overrode: false });
      const emitted: TodayMoodDto[] = [];
      fixture.componentInstance.moodChange.subscribe(e => emitted.push(e));

      fixture.nativeElement.querySelector('[data-test="mood-change"]').click();
      fixture.detectChanges();

      expect(emitted).toEqual([]);
    });

    it('đổi qua Bình tĩnh rồi quay lại FOMO thì mất quyền bỏ qua lớp phủ', () => {
      const fixture = build({ lastTradeDate: null, daysSince: null }, { mood: 'Fomo', overrode: true });
      const emitted: TodayMoodDto[] = [];
      fixture.componentInstance.moodChange.subscribe(e => emitted.push(e));

      fixture.componentInstance.choose('Calm');
      fixture.componentInstance.choose('Fomo');

      expect(emitted[emitted.length - 1]).toEqual({ mood: 'Fomo', overrode: false });
    });
  });

  describe('cây đầu tư', () => {
    const idle = { lastTradeDate: null, daysSince: 3 };
    const calmToday: TodayMoodDto = { mood: 'Calm', overrode: false };
    const text = (f: ComponentFixture<PatienceHeroComponent>, test: string) =>
      (f.nativeElement.querySelector(`[data-test="${test}"]`) as HTMLElement | null)?.textContent?.trim() ?? null;

    it('thay cảnh câu cá bằng cây, bấm vào tranh sang trang Cây đầu tư', () => {
      const f = build(idle, calmToday);
      const link = f.nativeElement.querySelector('[data-test="tree-link"]') as HTMLAnchorElement;
      expect(link.getAttribute('href')).toBe('/investment-tree');
      expect(link.querySelector('app-tree-scene')).not.toBeNull();
      expect(f.nativeElement.querySelector('app-fishing-scene')).toBeNull();
    });

    it('in dòng trạng thái thật và một gợi ý có đường dẫn', () => {
      treeService.getTree.and.returnValue(of(makeTreeDto({
        twr12m: 12.5, mtdReturn: -8, vnIndexMtd: -10,
        suggestion: { code: 'routine', text: 'Hoàn thành thói quen hôm nay', route: '/daily-routine' }
      })));
      const f = build(idle, calmToday);
      expect(text(f, 'tree-status')).toBe('12 tháng +12,5% · Tháng này −8,0% (VN-Index −10,0%)');
      const a = f.nativeElement.querySelector('a[data-test="tree-suggestion"]') as HTMLAnchorElement;
      expect(a.getAttribute('href')).toBe('/daily-routine');
      expect(a.textContent).toContain('Hoàn thành thói quen hôm nay');
    });

    it('gợi ý không có đường dẫn thì là chữ, không phải liên kết', () => {
      const f = build(idle, calmToday);
      expect(f.nativeElement.querySelector('a[data-test="tree-suggestion"]')).toBeNull();
      expect(text(f, 'tree-suggestion')).toContain('Cây đang ổn');
    });

    it('cắt lỗ bị bỏ qua: nêu mã, không có dòng thời tiết', () => {
      treeService.getTree.and.returnValue(of(makeTreeDto({ breachedSymbols: ['HPG'], weather: 'sunny', weatherTextSuppressed: true })));
      const f = build(idle, calmToday);
      expect(text(f, 'tree-status')).toContain('Cắt lỗ bị bỏ qua: HPG');
      expect(text(f, 'tree-weather')).toBeNull();
    });

    it('dữ liệu cũ hiện huy hiệu có ngày', () => {
      treeService.getTree.and.returnValue(of(makeTreeDto({ isStale: true, latestSnapshotDate: '2026-11-30T00:00:00Z' })));
      expect(text(build(idle, calmToday), 'tree-stale')).toBe('Dữ liệu cũ (30/11)');
    });

    it('lấy cây lỗi: câu châm ngôn, tâm trạng, số ngày vẫn hiện; khu cây chỉ có một dòng báo', () => {
      treeService.getTree.and.returnValue(throwError(() => new Error('boom')));
      const f = build(idle, calmToday);
      expect(text(f, 'patience-counter')).toContain('Đã 3 ngày chưa đặt lệnh');
      expect(f.nativeElement.querySelector('[data-test="mood-current"]')).not.toBeNull();
      expect(f.nativeElement.querySelector('[data-test="tree-scene"]')).toBeNull();
      expect(text(f, 'tree-error')).toContain('Chưa tải được cây đầu tư');
    });

    it('tâm trạng có cảm xúc làm tối trời, không đổi dòng trạng thái', () => {
      const calm = build(idle, calmToday);
      const calmStatus = text(calm, 'tree-status');
      const fomo = build(idle, { mood: 'Fomo', overrode: false });
      expect(text(fomo, 'tree-status')).toBe(calmStatus);
    });
  });
});
