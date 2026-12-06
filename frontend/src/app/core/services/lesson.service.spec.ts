import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { LessonService, LessonDto, LessonsOverviewDto, topicProgress } from './lesson.service';
import { AuthService } from './auth.service';
import { environment } from '../../../environments/environment';

function lesson(over: Partial<LessonDto>): LessonDto {
  return {
    id: 'a', topicId: 't1', kind: 'concept', order: 1, title: 'A', minutes: 3, quizCount: 1, steps: [],
    completed: false, completedAt: null, firstTryCorrect: null, attempts: 0, ...over
  };
}

describe('LessonService', () => {
  let svc: LessonService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: AuthService, useValue: { getToken: () => 'tok' } }]
    });
    svc = TestBed.inject(LessonService);
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => http.verify());

  it('GET /lessons kèm Bearer token', () => {
    let got: LessonsOverviewDto | undefined;
    svc.getOverview().subscribe(r => (got = r));
    const req = http.expectOne(`${environment.apiUrl}/lessons`);
    expect(req.request.method).toBe('GET');
    expect(req.request.headers.get('Authorization')).toBe('Bearer tok');
    req.flush({ lessons: [], streak: 2, nextLessonId: null, completedCount: 0, totalCount: 0 });
    expect(got!.streak).toBe(2);
  });

  it('POST /lessons/{id}/complete gửi firstTryCorrect là SỐ (số câu đúng lần đầu), id được mã hoá', () => {
    svc.complete('a b', 2).subscribe();
    const req = http.expectOne(`${environment.apiUrl}/lessons/a%20b/complete`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ firstTryCorrect: 2 });
    expect(typeof req.request.body.firstTryCorrect).toBe('number');
    req.flush({ lessonId: 'a b', firstTryCorrect: 1, quizCount: 1, attempts: 1, streak: 1, nextLessonId: null });
  });
});

describe('topicProgress', () => {
  it('đếm bài đã xong theo chủ đề, chủ đề không có bài trả 0/0', () => {
    const ls = [lesson({ id: '1', topicId: 't1', completed: true }), lesson({ id: '2', topicId: 't1' }), lesson({ id: '3', topicId: 't2', completed: true })];
    expect(topicProgress(ls, 't1')).toEqual({ done: 1, total: 2 });
    expect(topicProgress(ls, 't2')).toEqual({ done: 1, total: 1 });
    expect(topicProgress(ls, 'zz')).toEqual({ done: 0, total: 0 });
  });
});
