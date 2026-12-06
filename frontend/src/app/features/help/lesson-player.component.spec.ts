import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, provideRouter } from '@angular/router';
import { BehaviorSubject, Subject, of, throwError } from 'rxjs';
import { LessonPlayerComponent, startTourWhenReady } from './lesson-player.component';
import { LessonService, LessonDto, LessonsOverviewDto } from '../../core/services/lesson.service';
import { TourService } from '../../core/services/tour.service';
import { TOURS } from '../../shared/tour/tour-config';

function mk(over: Partial<LessonDto>): LessonDto {
  return {
    id: 'l1', topicId: 't', kind: 'concept', order: 1, title: 'Bài một', minutes: 3, quizCount: 1,
    steps: [
      { type: 'read', markdown: 'Đoạn **đầu**' },
      { type: 'quiz', question: 'Chọn đúng?', options: ['Sai', 'Đúng'], answerIndex: 1, explain: 'Vì đúng.' },
      { type: 'read', markdown: 'Đoạn cuối' }
    ],
    completed: false, completedAt: null, firstTryCorrect: null, attempts: 0, ...over
  };
}

/** Thêm mỏ neo thứ i của tour vào DOM (có kích thước nên tính là đang hiện); trả hàm gỡ. */
function showAnchor(tourId: string, i: number): () => void {
  const el = document.createElement('div');
  el.setAttribute('data-tour', TOURS[tourId].steps[i].anchor);
  el.style.width = '10px'; el.style.height = '10px';
  document.body.appendChild(el);
  return () => el.remove();
}


describe('LessonPlayerComponent', () => {
  let fixture: ComponentFixture<LessonPlayerComponent>;
  let el: HTMLElement;
  let svc: jasmine.SpyObj<LessonService>;
  let tours: jasmine.SpyObj<TourService>;
  let router: Router;
  let navSpy: jasmine.Spy;
  const params$ = new BehaviorSubject<any>({ get: (_: string) => 'l1' });

  function setup(lessons: LessonDto[], id = 'l1') {
    params$.next({ get: () => id });
    const overview: LessonsOverviewDto = { lessons, streak: 0, nextLessonId: null, completedCount: 0, totalCount: lessons.length };
    svc.getOverview.and.returnValue(of(overview));
    fixture = TestBed.createComponent(LessonPlayerComponent);
    el = fixture.nativeElement;
    fixture.detectChanges();
  }
  const q = (sel: string) => el.querySelector(sel) as HTMLElement | null;
  const click = (sel: string) => { (q(sel) as HTMLElement).click(); fixture.detectChanges(); };
  const text = () => el.textContent!.replace(/\s+/g, ' ');

  beforeEach(() => {
    svc = jasmine.createSpyObj('LessonService', ['getOverview', 'complete']);
    svc.complete.and.returnValue(of({ lessonId: 'l1', firstTryCorrect: 1, quizCount: 1, attempts: 1, streak: 3, nextLessonId: 'l2' }));
    tours = jasmine.createSpyObj('TourService', ['start']);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: LessonService, useValue: svc },
        { provide: TourService, useValue: tours },
        { provide: ActivatedRoute, useValue: { paramMap: params$ } }
      ]
    });
    router = TestBed.inject(Router);
    navSpy = spyOn(router, 'navigateByUrl').and.returnValue(Promise.resolve(true));
  });

  it('hiện bước đầu, Quay lại bị tắt, markdown được dựng', () => {
    setup([mk({})]);
    expect(text()).toContain('Bài một');
    expect(text()).toContain('1/3');
    expect(q('[data-testid="lesson-back"]')!.hasAttribute('disabled')).toBeTrue();
    expect(q('[data-testid="lesson-body"] strong')!.textContent).toBe('đầu');
  });

  it('bài không có trong danh mục: báo không tìm thấy, có đường về /help', () => {
    setup([mk({})], 'zzz');
    expect(text()).toContain('Không tìm thấy bài học');
    expect(q('a[href="/help"]')).not.toBeNull();
  });

  it('lỗi tải: hiện thông báo lỗi, không treo ở trạng thái đang tải', () => {
    svc.getOverview.and.returnValue(throwError(() => new Error('x')));
    fixture = TestBed.createComponent(LessonPlayerComponent);
    el = fixture.nativeElement;
    fixture.detectChanges();
    expect(text()).toContain('Không tải được bài học');
    expect(text()).not.toContain('Đang tải');
  });

  it('câu hỏi: Tiếp bị tắt tới khi chọn đúng; chọn sai hiện giải thích và cho thử lại', () => {
    setup([mk({})]);
    click('[data-testid="lesson-next"]');
    expect(text()).toContain('Chọn đúng?');
    expect(q('[data-testid="lesson-next"]')!.hasAttribute('disabled')).toBeTrue();
    click('[data-testid="quiz-option-0"]');
    expect(text()).toContain('Chưa đúng');
    expect(text()).toContain('Vì đúng.');
    expect(q('[data-testid="lesson-next"]')!.hasAttribute('disabled')).toBeTrue();
    click('[data-testid="quiz-option-1"]');
    expect(text()).toContain('Chính xác');
    expect(q('[data-testid="lesson-next"]')!.hasAttribute('disabled')).toBeFalse();
  });

  it('Quay lại về bước trước và giữ nguyên kết quả câu hỏi đã trả lời đúng', () => {
    setup([mk({})]);
    click('[data-testid="lesson-next"]');
    click('[data-testid="quiz-option-1"]');
    click('[data-testid="lesson-back"]');
    expect(text()).toContain('Đoạn');
    click('[data-testid="lesson-next"]');
    expect(q('[data-testid="lesson-next"]')!.hasAttribute('disabled')).toBeFalse();
  });

  function finish(wrongFirst: boolean) {
    click('[data-testid="lesson-next"]');
    if (wrongFirst) click('[data-testid="quiz-option-0"]');
    click('[data-testid="quiz-option-1"]');
    click('[data-testid="lesson-next"]');
    click('[data-testid="lesson-next"]');
  }

  it('xong: gọi complete đúng một lần với firstTryCorrect=1 (số câu đúng ngay lần đầu) khi không sai lần nào, hiện chuỗi và bài tiếp theo', () => {
    setup([mk({}), mk({ id: 'l2', title: 'Bài hai' })]);
    finish(false);
    expect(svc.complete.calls.count()).toBe(1);
    expect(svc.complete).toHaveBeenCalledWith('l1', 1);
    expect(text()).toContain('Đã xong');
    expect(text()).toContain('3');
    expect(q('[data-testid="lesson-next-lesson"]')!.getAttribute('href')).toBe('/help/lessons/l2');
  });

  it('câu từng bị chọn sai không được tính, dù sau đó đã chọn đúng: 1 câu sai -> 0', () => {
    setup([mk({})]);
    finish(true);
    expect(svc.complete).toHaveBeenCalledWith('l1', 0);
  });

  it('bài không có câu hỏi: firstTryCorrect=0', () => {
    setup([mk({ quizCount: 0, steps: [{ type: 'read', markdown: 'chỉ đọc' }] })]);
    click('[data-testid="lesson-next"]');
    expect(svc.complete).toHaveBeenCalledWith('l1', 0);
  });

  const twoQuiz = () => mk({
    quizCount: 2,
    steps: [
      { type: 'quiz', question: 'Câu 1?', options: ['Sai', 'Đúng'], answerIndex: 1, explain: 'a' },
      { type: 'quiz', question: 'Câu 2?', options: ['Sai', 'Đúng'], answerIndex: 1, explain: 'b' }
    ]
  });

  it('bài 2 câu: cả hai đúng ngay lần đầu -> 2', () => {
    setup([twoQuiz()]);
    click('[data-testid="quiz-option-1"]'); click('[data-testid="lesson-next"]');
    click('[data-testid="quiz-option-1"]'); click('[data-testid="lesson-next"]');
    expect(svc.complete).toHaveBeenCalledWith('l1', 2);
  });

  it('bài 2 câu: sai một câu (rồi chọn đúng) -> 1, chỉ câu sai bị trừ', () => {
    setup([twoQuiz()]);
    click('[data-testid="quiz-option-0"]'); click('[data-testid="quiz-option-1"]'); click('[data-testid="lesson-next"]');
    click('[data-testid="quiz-option-1"]'); click('[data-testid="lesson-next"]');
    expect(svc.complete).toHaveBeenCalledWith('l1', 1);
  });

  it('bài 2 câu: sai cả hai -> 0; sai nhiều lần ở cùng một câu vẫn chỉ trừ một', () => {
    setup([twoQuiz()]);
    click('[data-testid="quiz-option-0"]'); click('[data-testid="quiz-option-0"]'); click('[data-testid="quiz-option-1"]'); click('[data-testid="lesson-next"]');
    click('[data-testid="quiz-option-0"]'); click('[data-testid="quiz-option-1"]'); click('[data-testid="lesson-next"]');
    expect(svc.complete).toHaveBeenCalledWith('l1', 0);
  });

  it('màn kết thúc: 2/3 câu đúng lần đầu KHÔNG nói "mọi câu"; đủ 3/3 thì nói', () => {
    setup([mk({})]);
    finish(false);
    const comp = fixture.componentInstance;
    comp.completion = { lessonId: 'l1', firstTryCorrect: 2, quizCount: 3, attempts: 1, streak: 1, nextLessonId: null };
    fixture.detectChanges();
    expect(text()).not.toContain('mọi câu hỏi');
    expect(text()).toContain('2/3');
    comp.completion = { lessonId: 'l1', firstTryCorrect: 3, quizCount: 3, attempts: 1, streak: 1, nextLessonId: null };
    fixture.detectChanges();
    expect(text()).toContain('mọi câu hỏi');
  });

  it('hết bài tiếp theo (nextLessonId rỗng): không hiện nút bài tiếp, có đường về /help', () => {
    svc.complete.and.returnValue(of({ lessonId: 'l1', firstTryCorrect: 1, quizCount: 1, attempts: 1, streak: 1, nextLessonId: null }));
    setup([mk({})]);
    finish(false);
    expect(q('[data-testid="lesson-next-lesson"]')).toBeNull();
    expect(q('a[href="/help"]')).not.toBeNull();
  });

  it('lỗi khi ghi hoàn thành: báo lỗi và cho thử ghi lại, không báo "Đã xong" giả', () => {
    svc.complete.and.returnValue(throwError(() => new Error('500')));
    setup([mk({})]);
    finish(false);
    expect(text()).toContain('Chưa lưu được');
    expect(text()).not.toContain('Đã xong');
    svc.complete.and.returnValue(of({ lessonId: 'l1', firstTryCorrect: 1, quizCount: 1, attempts: 1, streak: 1, nextLessonId: null }));
    click('[data-testid="lesson-retry-save"]');
    expect(text()).toContain('Đã xong');
  });

  describe('đổi bài khi component vẫn sống (Bài tiếp theo)', () => {
    const overviewOf = (...ls: LessonDto[]): LessonsOverviewDto => ({ lessons: ls, streak: 0, nextLessonId: null, completedCount: 0, totalCount: ls.length });

    it('đổi lessonId: về bước đầu, xoá kết quả câu hỏi và màn kết thúc', () => {
      setup([mk({}), mk({ id: 'l2', title: 'Bài hai' })]);
      finish(true);
      expect(text()).toContain('Đã xong');
      params$.next({ get: () => 'l2' });
      fixture.detectChanges();
      expect(text()).toContain('Bài hai');
      expect(text()).toContain('1/3');
      expect(q('[data-testid="lesson-finish"]')).toBeNull();
      // sai ở bài trước không được tính sang bài sau
      click('[data-testid="lesson-next"]');
      click('[data-testid="quiz-option-1"]');
      click('[data-testid="lesson-next"]');
      click('[data-testid="lesson-next"]');
      expect(svc.complete.calls.mostRecent().args).toEqual(['l2', 1]);
    });

    it('phản hồi tải bài cũ đến muộn không ghi đè bài mới', () => {
      const first = new Subject<LessonsOverviewDto>();
      svc.getOverview.and.returnValues(first, of(overviewOf(mk({ id: 'l2', title: 'Bài hai' }))));
      params$.next({ get: () => 'l1' });
      fixture = TestBed.createComponent(LessonPlayerComponent);
      el = fixture.nativeElement;
      fixture.detectChanges();
      params$.next({ get: () => 'l2' });
      fixture.detectChanges();
      first.next(overviewOf(mk({ id: 'l1', title: 'Bài một' })));
      fixture.detectChanges();
      expect(text()).toContain('Bài hai');
      expect(text()).not.toContain('Bài một');
    });

    it('kết quả ghi hoàn thành của bài cũ đến muộn không hiện ở bài mới', () => {
      const pending = new Subject<any>();
      svc.complete.and.returnValue(pending);
      setup([mk({}), mk({ id: 'l2', title: 'Bài hai' })]);
      finish(false);
      params$.next({ get: () => 'l2' });
      fixture.detectChanges();
      pending.next({ lessonId: 'l1', firstTryCorrect: 1, quizCount: 1, attempts: 1, streak: 9, nextLessonId: 'l2' });
      fixture.detectChanges();
      expect(fixture.componentInstance.completion).toBeNull();
      expect(text()).toContain('1/3');
    });

    it('bấm lưu hai lần liên tiếp chỉ gọi complete một lần', () => {
      svc.complete.and.returnValue(new Subject<any>());
      setup([mk({})]);
      finish(false);
      fixture.componentInstance.save();
      fixture.componentInstance.save();
      expect(svc.complete.calls.count()).toBe(1);
    });
  });

  describe('bước try', () => {
    const tryLesson = (tourId: string | null) => mk({
      quizCount: 0,
      steps: [{ type: 'try', tourId, route: '/trade-plan' }]
    });

    it('tourId có trong TOURS: chuyển trang rồi mở tour', async () => {
      setup([tryLesson('trade-plan')]);
      click('[data-testid="try-open"]');
      await Promise.resolve();
      expect(navSpy).toHaveBeenCalledWith('/trade-plan');
    });

    it('đã chuyển sang trang khác trước khi tour kịp mở: không mở tour', (done) => {
      setup([tryLesson('trade-plan')]);
      spyOnProperty(router, 'url', 'get').and.returnValue('/dashboard');
      click('[data-testid="try-open"]');
      const anchor = document.createElement('div');
      anchor.setAttribute('data-tour', TOURS['trade-plan'].steps[0].anchor);
      anchor.style.width = '10px'; anchor.style.height = '10px';
      document.body.appendChild(anchor);
      setTimeout(() => { expect(tours.start).not.toHaveBeenCalled(); anchor.remove(); done(); }, 600);
    });

    it('vẫn ở trang đích: tour được mở', (done) => {
      setup([tryLesson('trade-plan')]);
      spyOnProperty(router, 'url', 'get').and.returnValue('/trade-plan?x=1');
      click('[data-testid="try-open"]');
      const offs = TOURS['trade-plan'].steps.map((_, i) => showAnchor('trade-plan', i));
      setTimeout(() => { expect(tours.start).toHaveBeenCalledOnceWith('trade-plan'); offs.forEach(o => o()); done(); }, 600);
    });

    it('tourId KHÔNG có trong TOURS: chỉ có liên kết tới trang, không có nút mở tour, không gọi start', () => {
      setup([tryLesson('khong-ton-tai')]);
      expect(q('[data-testid="try-open"]')).toBeNull();
      expect(q('a[data-testid="try-link"]')!.getAttribute('href')).toBe('/trade-plan');
      expect(tours.start).not.toHaveBeenCalled();
    });

    it('bước try không có tourId: chỉ liên kết', () => {
      setup([tryLesson(null)]);
      expect(q('[data-testid="try-open"]')).toBeNull();
      expect(q('a[data-testid="try-link"]')).not.toBeNull();
    });
  });
});

describe('startTourWhenReady', () => {
  function fakeTours() { return jasmine.createSpyObj<TourService>('TourService', ['start']); }

  it('đợi tới khi mỏ neo đầu tiên của tour hiện rồi mới gọi start', (done) => {
    const tours = fakeTours();
    startTourWhenReady(tours, 'trade-plan', { intervalMs: 10, maxMs: 1000, settleMs: 30 });
    expect(tours.start).not.toHaveBeenCalled();
    setTimeout(() => {
      const anchor = document.createElement('div');
      anchor.setAttribute('data-tour', TOURS['trade-plan'].steps[0].anchor);
      anchor.style.width = '10px'; anchor.style.height = '10px';
      document.body.appendChild(anchor);
      setTimeout(() => { expect(tours.start).toHaveBeenCalledOnceWith('trade-plan'); anchor.remove(); done(); }, 120);
    }, 30);
  });


  describe('readyAnchor: trang tải dữ liệu chậm, mỏ neo đầu hiện trước phần còn lại vài giây', () => {
    const fast = { intervalMs: 10, readySettleMs: 60 };
    const anchorsOf = (id: string) => Array.from(new Set(TOURS[id].steps.map(s => s.anchor)));
    const visible = (id: string) => anchorsOf(id).filter(a => {
      const el = document.querySelector(`[data-tour="${a}"]`);
      return el instanceof HTMLElement && el.getClientRects().length > 0;
    }).length;

    it('risk-dashboard: mỏ neo đầu hiện sớm, năm mỏ neo còn lại hiện muộn -> một lần start, sau khi cả 6 đã hiện', (done) => {
      const tours = fakeTours();
      const offs: Array<() => void> = [];
      let seenAtStart = -1;
      let startedAt = 0;
      const t0 = Date.now();
      tours.start.and.callFake(() => { seenAtStart = visible('risk-dashboard'); startedAt = Date.now() - t0; return true; });
      setTimeout(() => offs.push(showAnchor('risk-dashboard', 0)), 20);
      setTimeout(() => { for (let i = 1; i < TOURS['risk-dashboard'].steps.length; i++) offs.push(showAnchor('risk-dashboard', i)); }, 350);
      startTourWhenReady(tours, 'risk-dashboard', { ...fast, readyMaxMs: 2000 });
      setTimeout(() => expect(tours.start).not.toHaveBeenCalled(), 300);
      setTimeout(() => {
        expect(tours.start).toHaveBeenCalledTimes(1);
        expect(seenAtStart).toBe(6);
        expect(startedAt).toBeGreaterThanOrEqual(350);
        offs.forEach(o => o());
        done();
      }, 800);
    });

    it('mỏ neo sẵn sàng không bao giờ hiện: start đúng ở trần readyMaxMs, không sớm hơn', (done) => {
      const tours = fakeTours();
      const off = showAnchor('risk-dashboard', 0);
      const t0 = Date.now();
      let startedAt = 0;
      tours.start.and.callFake(() => { startedAt = Date.now() - t0; return true; });
      startTourWhenReady(tours, 'risk-dashboard', { ...fast, readyMaxMs: 400 });
      setTimeout(() => expect(tours.start).not.toHaveBeenCalled(), 330);
      setTimeout(() => {
        expect(tours.start).toHaveBeenCalledTimes(1);
        expect(startedAt).toBeGreaterThanOrEqual(390);
        off();
        done();
      }, 700);
    });

    it('daily-routine: có mỏ neo lịch sử nhưng thiếu vài bước khác -> start sau điểm lắng với phần đang có, không đợi trần', (done) => {
      const tours = fakeTours();
      const offs = [0, 1, 4].map(i => showAnchor('daily-routine', i));
      expect(TOURS['daily-routine'].readyAnchor).toBe(TOURS['daily-routine'].steps[4].anchor);
      const t0 = Date.now();
      let startedAt = 0;
      tours.start.and.callFake(() => { startedAt = Date.now() - t0; return true; });
      startTourWhenReady(tours, 'daily-routine', { ...fast, readyMaxMs: 1500 });
      setTimeout(() => {
        expect(tours.start).toHaveBeenCalledTimes(1);
        expect(startedAt).toBeGreaterThanOrEqual(50);
        expect(startedAt).toBeLessThan(500);
        offs.forEach(o => o());
        done();
      }, 700);
    });

    it('rời trang trong lúc đợi mỏ neo sẵn sàng: không start', (done) => {
      const tours = fakeTours();
      let onPage = true;
      const off = showAnchor('risk-dashboard', 0);
      startTourWhenReady(tours, 'risk-dashboard', { ...fast, readyMaxMs: 300, stillOnPage: () => onPage });
      setTimeout(() => { onPage = false; }, 100);
      setTimeout(() => { expect(tours.start).not.toHaveBeenCalled(); off(); done(); }, 600);
    });

    it('rời trang đúng giữa lúc lắng sau khi mỏ neo sẵn sàng đã hiện: không start', (done) => {
      const tours = fakeTours();
      let onPage = true;
      const off = showAnchor('risk-dashboard', 0);
      const off2 = showAnchor('risk-dashboard', 1);
      startTourWhenReady(tours, 'risk-dashboard', { intervalMs: 10, readySettleMs: 200, readyMaxMs: 2000, stillOnPage: () => onPage });
      setTimeout(() => { onPage = false; }, 100);
      setTimeout(() => { expect(tours.start).not.toHaveBeenCalled(); off(); off2(); done(); }, 500);
    });

    it('tour không có readyAnchor (trade-plan): giữ nguyên cách cũ, mỏ neo đầu + điểm lắng settleMs, không đợi readyMaxMs', (done) => {
      const tours = fakeTours();
      expect(TOURS['trade-plan'].readyAnchor).toBeUndefined();
      const off = showAnchor('trade-plan', 0);
      startTourWhenReady(tours, 'trade-plan', { intervalMs: 10, settleMs: 60, readyMaxMs: 5000, maxMs: 1000 });
      setTimeout(() => { expect(tours.start).toHaveBeenCalledOnceWith('trade-plan'); off(); done(); }, 400);
    });
  });

  describe('chờ đủ mỏ neo của tour (trang tải dữ liệu sau khi vào route)', () => {
    it('mỏ neo hiện lần lượt ở 0 / 100 / 250 ms: chỉ start sau khi thấy đủ, không start sớm ở mỏ neo đầu', (done) => {
      const tours = fakeTours();
      const total = TOURS['daily-routine'].steps.length;
      expect(total).toBeGreaterThanOrEqual(2);
      const cleanups: Array<() => void> = [];
      const at = (ms: number, i: number) => setTimeout(() => cleanups.push(showAnchor('daily-routine', i)), ms);
      at(0, 0);
      for (let i = 1; i < total; i++) at(100 + (i - 1) * 150, i);
      startTourWhenReady(tours, 'daily-routine', { intervalMs: 10, maxMs: 2000, settleMs: 400 });
      setTimeout(() => expect(tours.start).not.toHaveBeenCalled(), 60);
      const lastAt = 100 + (total - 2) * 150;
      setTimeout(() => {
        expect(tours.start).toHaveBeenCalledOnceWith('daily-routine');
        cleanups.forEach(c => c());
        done();
      }, lastAt + 150);
    });

    it('chỉ một phần mỏ neo từng hiện: start ở điểm lắng (số mỏ neo hiện không tăng thêm settleMs), không đợi hết maxMs', (done) => {
      const tours = fakeTours();
      const t0 = Date.now();
      const off = showAnchor('trade-plan', 0);
      let startedAt = 0;
      tours.start.and.callFake(() => { startedAt = Date.now() - t0; return true; });
      startTourWhenReady(tours, 'trade-plan', { intervalMs: 10, maxMs: 1500, settleMs: 100 });
      setTimeout(() => {
        expect(tours.start).toHaveBeenCalledOnceWith('trade-plan');
        expect(startedAt).toBeGreaterThanOrEqual(90);
        expect(startedAt).toBeLessThan(600);
        off();
        done();
      }, 700);
    });

    it('mỏ neo cứ lẻ tẻ hiện thêm mãi: vẫn start khi chạm maxMs (trần), với số đang hiện', (done) => {
      const tours = fakeTours();
      const offs: Array<() => void> = [];
      const total = TOURS['trade-plan'].steps.length;
      let i = 0;
      const timer = setInterval(() => { if (i < total) offs.push(showAnchor('trade-plan', i++)); }, 80);
      const t0 = Date.now();
      let startedAt = 0;
      tours.start.and.callFake(() => { startedAt = Date.now() - t0; return true; });
      startTourWhenReady(tours, 'trade-plan', { intervalMs: 10, maxMs: 120, settleMs: 1000 });
      setTimeout(() => {
        clearInterval(timer);
        expect(tours.start).toHaveBeenCalledOnceWith('trade-plan');
        expect(startedAt).toBeLessThan(400);
        offs.forEach(o => o());
        done();
      }, 700);
    });

    it('điểm lắng tính từ lần số mỏ neo hiện tăng cuối, không phải từ lúc bắt đầu chờ', (done) => {
      const tours = fakeTours();
      const offs = [showAnchor('trade-plan', 0)];
      setTimeout(() => offs.push(showAnchor('trade-plan', 1)), 150);
      startTourWhenReady(tours, 'trade-plan', { intervalMs: 10, maxMs: 2000, settleMs: 200 });
      setTimeout(() => expect(tours.start).not.toHaveBeenCalled(), 300);
      setTimeout(() => { expect(tours.start).toHaveBeenCalledOnceWith('trade-plan'); offs.forEach(o => o()); done(); }, 650);
    });

    it('rời trang trong lúc đang chờ mỏ neo còn lại: không start', (done) => {
      const tours = fakeTours();
      let onPage = true;
      const off = showAnchor('trade-plan', 0);
      startTourWhenReady(tours, 'trade-plan', { intervalMs: 10, maxMs: 1000, settleMs: 100, stillOnPage: () => onPage });
      setTimeout(() => { onPage = false; }, 40);
      setTimeout(() => { expect(tours.start).not.toHaveBeenCalled(); off(); done(); }, 400);
    });
  });

  it('hết hạn mà mỏ neo chưa hiện thì vẫn gọi start đúng một lần (để tour tự báo "trang chưa sẵn sàng")', (done) => {
    const tours = fakeTours();
    startTourWhenReady(tours, 'trade-plan', { intervalMs: 10, maxMs: 50 });
    setTimeout(() => { expect(tours.start).toHaveBeenCalledOnceWith('trade-plan'); done(); }, 200);
  });

  it('người dùng đã rời trang đích thì không mở tour (tour chỉ mở khi người dùng chủ động)', (done) => {
    const tours = fakeTours();
    let onPage = true;
    startTourWhenReady(tours, 'trade-plan', { intervalMs: 10, maxMs: 1000, stillOnPage: () => onPage });
    onPage = false;
    const anchor = document.createElement('div');
    anchor.setAttribute('data-tour', TOURS['trade-plan'].steps[0].anchor);
    anchor.style.width = '10px'; anchor.style.height = '10px';
    document.body.appendChild(anchor);
    setTimeout(() => { expect(tours.start).not.toHaveBeenCalled(); anchor.remove(); done(); }, 100);
  });

  it('rời trang đích đúng lúc hết hạn chờ cũng không mở tour', (done) => {
    const tours = fakeTours();
    startTourWhenReady(tours, 'trade-plan', { intervalMs: 10, maxMs: 30, stillOnPage: () => false });
    setTimeout(() => { expect(tours.start).not.toHaveBeenCalled(); done(); }, 150);
  });

  it('còn ở trang đích thì vẫn mở tour', (done) => {
    const tours = fakeTours();
    startTourWhenReady(tours, 'trade-plan', { intervalMs: 10, maxMs: 30, stillOnPage: () => true });
    setTimeout(() => { expect(tours.start).toHaveBeenCalledOnceWith('trade-plan'); done(); }, 150);
  });

  it('tourId lạ: không gọi start', (done) => {
    const tours = fakeTours();
    startTourWhenReady(tours, 'khong-ton-tai', { intervalMs: 10, maxMs: 50 });
    setTimeout(() => { expect(tours.start).not.toHaveBeenCalled(); done(); }, 120);
  });
});
