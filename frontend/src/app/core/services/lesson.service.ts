import { Injectable } from '@angular/core';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AuthService } from './auth.service';

export type LessonStepType = 'read' | 'quiz' | 'try';

export interface LessonStepDto {
  type: LessonStepType;
  markdown?: string | null;
  question?: string | null;
  options?: string[] | null;
  answerIndex?: number | null;
  explain?: string | null;
  /** Bước "try": tour của trang đó (có trong TOURS thì mở tour, không thì chỉ hiện liên kết). */
  tourId?: string | null;
  route?: string | null;
}

export interface LessonDto {
  id: string;
  topicId: string;
  kind: 'app' | 'concept';
  order: number;
  title: string;
  minutes: number;
  quizCount: number;
  steps: LessonStepDto[];
  completed: boolean;
  completedAt: string | null;
  /** Số câu hỏi đúng ngay lần đầu (0..quizCount); null khi chưa học xong. */
  firstTryCorrect: number | null;
  attempts: number;
}

export interface LessonsOverviewDto {
  lessons: LessonDto[];
  streak: number;
  nextLessonId: string | null;
  completedCount: number;
  totalCount: number;
}

export interface LessonCompletionDto {
  lessonId: string;
  /** Số câu hỏi đúng ngay lần đầu (0..quizCount) của lần học đầu tiên. */
  firstTryCorrect: number;
  quizCount: number;
  attempts: number;
  streak: number;
  nextLessonId: string | null;
}

/** Số bài đã xong / tổng số bài của một chủ đề hướng dẫn (topicId trùng id của tài liệu trong /help). */
export function topicProgress(lessons: LessonDto[], topicId: string): { done: number; total: number } {
  const own = lessons.filter(l => l.topicId === topicId);
  return { done: own.filter(l => l.completed).length, total: own.length };
}

@Injectable({ providedIn: 'root' })
export class LessonService {
  private readonly apiUrl = `${environment.apiUrl}/lessons`;

  constructor(private http: HttpClient, private authService: AuthService) {}

  private getHeaders(): HttpHeaders {
    const token = this.authService.getToken();
    return new HttpHeaders({
      'Content-Type': 'application/json',
      Authorization: `Bearer ${token}`,
    });
  }

  getOverview(): Observable<LessonsOverviewDto> {
    return this.http.get<LessonsOverviewDto>(this.apiUrl, { headers: this.getHeaders() });
  }

  complete(lessonId: string, firstTryCorrect: number): Observable<LessonCompletionDto> {
    return this.http.post<LessonCompletionDto>(
      `${this.apiUrl}/${encodeURIComponent(lessonId)}/complete`,
      { firstTryCorrect },
      { headers: this.getHeaders() });
  }
}
