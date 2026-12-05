import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, ActivatedRoute, convertToParamMap } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { BehaviorSubject } from 'rxjs';
import { HelpComponent } from './help.component';
import { LessonService, LessonDto, LessonsOverviewDto } from '../../core/services/lesson.service';
import { of, throwError } from 'rxjs';

function lesson(over: Partial<LessonDto>): LessonDto {
  return {
    id: 'a', topicId: 'quan-ly-rui-ro', kind: 'concept', order: 1, title: 'Bài A', minutes: 3, quizCount: 1, steps: [],
    completed: false, completedAt: null, firstTryCorrect: null, attempts: 0, ...over
  };
}
const EMPTY: LessonsOverviewDto = { lessons: [], streak: 0, nextLessonId: null, completedCount: 0, totalCount: 0 };

describe('HelpComponent: mở thẳng một chủ đề qua ?topic=', () => {
  let fixture: ComponentFixture<HelpComponent>;
  let http: HttpTestingController;
  let query: BehaviorSubject<ReturnType<typeof convertToParamMap>>;
  let lessonSvc: jasmine.SpyObj<LessonService>;

  const q = (sel: string): HTMLElement | null => fixture.nativeElement.querySelector(sel);

  function setup(topic: string | null, overview: LessonsOverviewDto | 'error' = EMPTY) {
    lessonSvc = jasmine.createSpyObj('LessonService', ['getOverview', 'complete']);
    lessonSvc.getOverview.and.returnValue(overview === 'error' ? throwError(() => new Error('x')) : of(overview));
    query = new BehaviorSubject(convertToParamMap(topic === null ? {} : { topic }));
    TestBed.configureTestingModule({
      imports: [HelpComponent],
      providers: [
        provideRouter([]), provideHttpClient(), provideHttpClientTesting(),
        { provide: LessonService, useValue: lessonSvc },
        { provide: ActivatedRoute, useValue: { queryParamMap: query.asObservable(), snapshot: {} } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(HelpComponent);
    fixture.detectChanges();
  }

  /** Trả lời các yêu cầu tải .md của mọi chủ đề, mỗi chủ đề một dòng tiêu đề riêng. */
  function flushTopics() {
    http.match(() => true).forEach(req => {
      const id = req.request.url.split('/').pop()!.replace('.md', '');
      req.flush(`# Nội dung ${id}\n\nMột đoạn văn.`);
    });
    fixture.detectChanges();
  }

  beforeEach(() => spyOn(window, 'scrollTo'));
  afterEach(() => fixture?.destroy());

  it('shows the topic list when there is no topic param', () => {
    setup(null);
    flushTopics();

    expect(q('.guide-content')).toBeNull();
    expect(fixture.nativeElement.textContent).toContain('Phân tích thị trường');
  });

  it('opens topic from query param', () => {
    setup('phan-tich-thi-truong');
    flushTopics();

    const content = q('.guide-content')!;
    expect(content).not.toBeNull();
    expect(content.textContent).toContain('Nội dung phan-tich-thi-truong');
    expect(fixture.nativeElement.textContent).toContain('Quay lại danh sách');
  });

  it('opens the screener topic from its query param', () => {
    setup('sang-loc-co-phieu');
    flushTopics();

    expect(q('.guide-content')!.textContent).toContain('Nội dung sang-loc-co-phieu');
  });

  it('unknown topic shows list', () => {
    setup('khong-co-chu-de-nay');
    flushTopics();

    expect(q('.guide-content')).toBeNull();
    expect(fixture.nativeElement.textContent).toContain('Hướng dẫn sử dụng');
    expect(fixture.nativeElement.textContent).not.toContain('Quay lại danh sách');
  });

  it('a topic param that arrives after the content has loaded still opens the topic', () => {
    setup(null);
    flushTopics();
    expect(q('.guide-content')).toBeNull();

    query.next(convertToParamMap({ topic: 'quan-ly-rui-ro' }));
    fixture.detectChanges();

    expect(q('.guide-content')!.textContent).toContain('Nội dung quan-ly-rui-ro');
  });

  it('a topic param that arrives before the content has loaded waits for it', () => {
    setup('chien-luoc-giao-dich');
    expect(q('.guide-content')).toBeNull();     // chưa tải xong

    flushTopics();

    expect(q('.guide-content')!.textContent).toContain('Nội dung chien-luoc-giao-dich');
  });

  describe('mục Bài học', () => {
    const OV: LessonsOverviewDto = {
      lessons: [
        lesson({ id: 'a', title: 'Bài A', completed: true }),
        lesson({ id: 'b', title: 'Bài B', order: 2 }),
        lesson({ id: 'c', title: 'Bài C', topicId: 'sang-loc-co-phieu', minutes: 5 })
      ],
      streak: 4, nextLessonId: 'b', completedCount: 1, totalCount: 3
    };

    it('hiện số bài đã xong, chuỗi ngày và nút Học tiếp trỏ tới bài tiếp theo', () => {
      setup(null, OV);
      flushTopics();
      const text = fixture.nativeElement.textContent.replace(/\s+/g, ' ');
      expect(text).toContain('Bài học');
      expect(text).toContain('1/3');
      expect(text).toContain('Chuỗi 4 ngày');
      expect(q('[data-testid="lessons-continue"]')!.getAttribute('href')).toBe('/help/lessons/b');
    });

    it('mỗi bài là một liên kết tới trình phát, bài đã xong có dấu hiệu riêng', () => {
      setup(null, OV);
      flushTopics();
      const links = Array.from(fixture.nativeElement.querySelectorAll('[data-testid="lesson-link"]')) as HTMLElement[];
      expect(links.map(l => l.getAttribute('href'))).toEqual(['/help/lessons/a', '/help/lessons/b', '/help/lessons/c']);
      expect(links[0].textContent).toContain('Đã xong');
      expect(links[1].textContent).not.toContain('Đã xong');
    });

    it('thẻ chủ đề ghi tiến độ bài học của chủ đề đó; chủ đề không có bài thì không ghi', () => {
      setup(null, OV);
      flushTopics();
      const cards = Array.from(fixture.nativeElement.querySelectorAll('[data-testid="topic-card"]')) as HTMLElement[];
      const risk = cards.find(c => c.textContent!.includes('Quản lý rủi ro'))!;
      const trade = cards.find(c => c.textContent!.includes('Giao dịch') && !c.textContent!.includes('Kế hoạch'))!;
      expect(risk.textContent).toContain('Bài học 1/2');
      expect(trade.textContent).not.toContain('Bài học');
    });

    it('học hết (nextLessonId rỗng): không có nút Học tiếp', () => {
      setup(null, { ...OV, nextLessonId: null, completedCount: 3 });
      flushTopics();
      expect(q('[data-testid="lessons-continue"]')).toBeNull();
    });

    it('chưa có bài nào (danh mục rỗng) hoặc lỗi tải: ẩn mục Bài học, danh sách chủ đề vẫn dùng được', () => {
      setup(null, EMPTY);
      flushTopics();
      expect(q('[data-testid="lessons-section"]')).toBeNull();
      expect(fixture.nativeElement.textContent).toContain('Phân tích thị trường');
      fixture.destroy();
      TestBed.resetTestingModule();
      setup(null, 'error');
      flushTopics();
      expect(q('[data-testid="lessons-section"]')).toBeNull();
      expect(fixture.nativeElement.textContent).toContain('Phân tích thị trường');
    });

    it('mục Bài học ẩn khi đang xem một chủ đề', () => {
      setup('quan-ly-rui-ro', OV);
      flushTopics();
      expect(q('[data-testid="lessons-section"]')).toBeNull();
    });
  });
});
