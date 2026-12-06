import { Component, OnDestroy, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ActivatedRoute, Router, RouterModule } from '@angular/router';
import { Subscription } from 'rxjs';
import { marked } from 'marked';
import { LessonService, LessonDto, LessonStepDto, LessonCompletionDto } from '../../core/services/lesson.service';
import { TourService } from '../../core/services/tour.service';
import { TOURS } from '../../shared/tour/tour-config';

/**
 * Mở tour của trang vừa chuyển tới. Trang mới thường còn đang tải dữ liệu nên mỏ neo đầu tiên chưa hiện:
 * đợi tới khi nó hiện (hoặc hết hạn) rồi mới gọi `start`, nếu không tour báo "Trang chưa sẵn sàng".
 * Chạy ngoài vòng đời component vì trình phát bị huỷ ngay khi chuyển trang. tourId lạ thì không làm gì.
 * Mở khi mọi mỏ neo của tour đã hiện, hoặc khi số mỏ neo đang hiện không tăng thêm `settleMs` (mặc định 500 ms), hoặc chạm
 * trần `maxMs` (3 s): mỏ neo đầu hiện sớm hơn phần còn lại khi trang tải dữ liệu muộn, mở ngay thì tour bị cụt.
 * Tour có `readyAnchor` (mỏ neo chỉ hiện sau khi dữ liệu trang tải xong): đợi mỏ neo đó hiện (trần `readyMaxMs`, 8 s), rồi lắng
 * `readySettleMs` (300 ms) cho phần còn lại kịp vẽ; cả hai đều bỏ qua nếu mọi mỏ neo đã hiện đủ. Không có `readyAnchor` thì giữ cách trên.
 * `stillOnPage` hỏi lại ở mỗi nhịp và ngay trước khi mở: người dùng đã đi chỗ khác thì bỏ hẳn, vì tour chỉ được mở
 * khi người dùng chủ động, không bao giờ tự bật lên trang họ đang xem.
 */
export function startTourWhenReady(
  tours: TourService,
  tourId: string,
  opts: { intervalMs?: number; maxMs?: number; settleMs?: number; readySettleMs?: number; readyMaxMs?: number; stillOnPage?: () => boolean } = {}
): void {
  const def = TOURS[tourId];
  if (!def || def.steps.length === 0) return;
  const intervalMs = opts.intervalMs ?? 200;
  const maxMs = def.readyAnchor ? (opts.readyMaxMs ?? 8000) : (opts.maxMs ?? 3000);
  const settleMs = def.readyAnchor ? (opts.readySettleMs ?? 300) : (opts.settleMs ?? 500);
  const anchors = Array.from(new Set(def.steps.map(s => s.anchor)));
  const isVisible = (a: string) => {
    const el = document.querySelector(`[data-tour="${a}"]`);
    return el instanceof HTMLElement && el.getClientRects().length > 0;
  };
  const visibleCount = () => anchors.filter(isVisible).length;
  const startedAt = Date.now();
  let seen = 0;
  let grewAt = startedAt;
  const stillOnPage = opts.stillOnPage ?? (() => true);
  const tick = () => {
    if (!stillOnPage()) return;
    const now = Date.now();
    const count = visibleCount();
    if (count > seen) { seen = count; grewAt = now; }
    // Có readyAnchor thì lắng tính từ lúc nó hiện (và mỗi lần có thêm mỏ neo); chưa hiện thì cứ đợi tới trần.
    const gate = !def.readyAnchor || isVisible(def.readyAnchor);
    const ready = count > 0 && gate && (count === anchors.length || now - grewAt >= settleMs);
    if (ready || now - startedAt >= maxMs) {
      tours.start(tourId);
      return;
    }
    setTimeout(tick, intervalMs);
  };
  setTimeout(tick, intervalMs);
}

@Component({
  selector: 'app-lesson-player',
  standalone: true,
  imports: [CommonModule, RouterModule],
  template: `
    <div class="min-h-screen bg-gray-50">
      <div class="max-w-2xl mx-auto px-4 sm:px-6 py-6">
        <a routerLink="/help" class="inline-flex items-center min-h-[44px] text-sm text-blue-600 hover:text-blue-800">← Hướng dẫn và bài học</a>

        <div *ngIf="loading" class="py-24 text-center text-sm text-gray-500">Đang tải bài học...</div>
        <div *ngIf="error" class="py-24 text-center text-sm text-red-600">{{ error }}</div>

        <div *ngIf="!loading && !error && !lesson" class="py-24 text-center">
          <p class="text-gray-700 mb-4">Không tìm thấy bài học này.</p>
          <a routerLink="/help" class="inline-flex items-center justify-center min-h-[44px] px-4 py-2 border border-gray-300 rounded-lg text-sm text-gray-700 hover:bg-gray-50">Về danh sách bài học</a>
        </div>

        <ng-container *ngIf="lesson as l">
          <h1 class="text-xl font-bold text-gray-900 mt-2 break-words" data-testid="lesson-title">{{ l.title }}</h1>

          <!-- Màn kết thúc -->
          <div *ngIf="finished" class="mt-6 bg-white rounded-lg border border-gray-200 p-6 text-center" data-testid="lesson-finish">
            <ng-container *ngIf="completion">
              <div class="text-3xl mb-2" aria-hidden="true">🎉</div>
              <h2 class="text-lg font-semibold text-gray-900">Đã xong</h2>
              <p class="text-sm text-gray-600 mt-2" *ngIf="completion.quizCount > 0">
                {{ completion.firstTryCorrect === completion.quizCount ? 'Trả lời đúng ngay lần đầu mọi câu hỏi.' : 'Đúng ngay lần đầu ' + completion.firstTryCorrect + '/' + completion.quizCount + ' câu. Học lại lúc nào cũng được.' }}
              </p>
              <p class="text-sm text-gray-700 mt-2">Chuỗi ngày học: <strong>{{ completion.streak }}</strong> ngày</p>
              <div class="mt-6 flex flex-col sm:flex-row gap-3 justify-center">
                <a *ngIf="completion.nextLessonId" [routerLink]="['/help/lessons', completion.nextLessonId]" data-testid="lesson-next-lesson"
                  class="inline-flex items-center justify-center min-h-[44px] px-4 py-2 bg-blue-600 hover:bg-blue-700 text-white rounded-lg text-sm font-medium">Bài tiếp theo</a>
                <a routerLink="/help" class="inline-flex items-center justify-center min-h-[44px] px-4 py-2 border border-gray-300 hover:bg-gray-50 text-gray-700 rounded-lg text-sm font-medium">Về danh sách bài học</a>
              </div>
            </ng-container>
            <ng-container *ngIf="!completion">
              <p class="text-sm text-red-600" *ngIf="saveError">Chưa lưu được tiến độ. Kiểm tra mạng rồi thử lại.</p>
              <p class="text-sm text-gray-500" *ngIf="saving">Đang lưu...</p>
              <button *ngIf="saveError && !saving" type="button" (click)="save()" data-testid="lesson-retry-save"
                class="mt-4 inline-flex items-center justify-center min-h-[44px] px-4 py-2 bg-blue-600 hover:bg-blue-700 text-white rounded-lg text-sm font-medium">Lưu lại</button>
            </ng-container>
          </div>

          <!-- Từng bước -->
          <ng-container *ngIf="!finished && step as s">
            <div class="mt-3 flex items-center gap-3">
              <div class="flex-1 h-2 rounded-full bg-gray-200 overflow-hidden" role="progressbar" aria-label="Tiến độ bài học"
                [attr.aria-valuenow]="index + 1" aria-valuemin="1" [attr.aria-valuemax]="l.steps.length">
                <div class="h-full bg-blue-600" [style.width.%]="((index + 1) / l.steps.length) * 100"></div>
              </div>
              <span class="text-xs text-gray-500 whitespace-nowrap">{{ index + 1 }}/{{ l.steps.length }}</span>
            </div>

            <div class="mt-4 bg-white rounded-lg border border-gray-200 p-5 sm:p-6">
              <!-- read -->
              <div *ngIf="s.type === 'read'" data-testid="lesson-body" [innerHTML]="html(s.markdown)"
                class="text-sm text-gray-700 break-words [&_p]:mb-3 [&_p]:leading-relaxed [&_strong]:font-semibold [&_strong]:text-gray-900 [&_code]:font-mono [&_code]:font-semibold [&_ul]:list-disc [&_ul]:pl-5 [&_ol]:list-decimal [&_ol]:pl-5 [&_li]:mb-1"></div>

              <!-- quiz -->
              <div *ngIf="s.type === 'quiz'">
                <p class="text-sm font-semibold text-gray-900 mb-3 break-words">{{ s.question }}</p>
                <div class="space-y-2" role="group" aria-label="Các đáp án">
                  <button *ngFor="let o of s.options; let i = index" type="button" (click)="pick(i)" [attr.data-testid]="'quiz-option-' + i"
                    [disabled]="isSolved"
                    class="w-full min-h-[44px] text-left px-4 py-2 rounded-lg border text-sm break-words transition-colors"
                    [ngClass]="optionClass(i)">{{ o }}</button>
                </div>
                <div *ngIf="isSolved || wrongPick !== null" class="mt-4 text-sm rounded-lg border p-3" role="status"
                  [ngClass]="isSolved ? 'bg-green-50 border-green-200 text-green-800' : 'bg-red-50 border-red-200 text-red-800'">
                  <strong>{{ isSolved ? 'Chính xác.' : 'Chưa đúng, chọn lại nhé.' }}</strong>
                  <span *ngIf="s.explain"> {{ s.explain }}</span>
                </div>
              </div>

              <!-- try -->
              <div *ngIf="s.type === 'try'" class="text-sm text-gray-700">
                <p class="font-semibold text-gray-900 mb-2">Thử trên trang thật</p>
                <p class="mb-4 leading-relaxed" *ngIf="isTourKnown(s)">Bấm nút bên dưới để mở trang <strong>{{ tourTitle(s) }}</strong>; hướng dẫn từng khu vực sẽ tự mở ở đó. Không bắt buộc, bấm Tiếp để bỏ qua.</p>
                <p class="mb-4 leading-relaxed" *ngIf="!isTourKnown(s)">Mở trang tương ứng để xem cách áp dụng. Không bắt buộc, bấm Tiếp để bỏ qua.</p>
                <button *ngIf="isTourKnown(s)" type="button" (click)="openTry(s)" data-testid="try-open"
                  class="inline-flex items-center justify-center min-h-[44px] px-4 py-2 bg-blue-600 hover:bg-blue-700 text-white rounded-lg text-sm font-medium">Mở trang và xem hướng dẫn</button>
                <a *ngIf="!isTourKnown(s) && s.route" [routerLink]="s.route" data-testid="try-link"
                  class="inline-flex items-center justify-center min-h-[44px] px-4 py-2 border border-gray-300 hover:bg-gray-50 text-gray-700 rounded-lg text-sm font-medium">Mở trang</a>
              </div>
            </div>

            <div class="mt-4 flex items-center justify-between gap-3">
              <button type="button" (click)="back()" [disabled]="index === 0" data-testid="lesson-back"
                class="min-h-[44px] px-4 py-2 border border-gray-300 hover:bg-gray-50 text-gray-700 rounded-lg text-sm font-medium disabled:opacity-50 disabled:cursor-not-allowed">Quay lại</button>
              <button type="button" (click)="next()" [disabled]="!canAdvance" data-testid="lesson-next"
                class="min-h-[44px] px-4 py-2 bg-blue-600 hover:bg-blue-700 text-white rounded-lg text-sm font-medium disabled:opacity-50 disabled:cursor-not-allowed">{{ isLast ? 'Hoàn thành' : 'Tiếp' }}</button>
            </div>
          </ng-container>
        </ng-container>
      </div>
    </div>
  `
})
export class LessonPlayerComponent implements OnInit, OnDestroy {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly lessons = inject(LessonService);
  private readonly tours = inject(TourService);
  private sub?: Subscription;
  /** Yêu cầu đang bay của bài hiện tại (tải danh mục, ghi hoàn thành): huỷ khi đổi bài hoặc rời trang để phản hồi muộn không ghi đè. */
  private inflight = new Subscription();

  loading = true;
  error = '';
  lesson: LessonDto | null = null;
  index = 0;
  finished = false;
  saving = false;
  saveError = false;
  completion: LessonCompletionDto | null = null;

  /** Các bước câu hỏi từng bị chọn sai (kể cả khi sau đó đã chọn đúng): không tính vào firstTryCorrect. */
  private readonly wrongSteps = new Set<number>();
  private readonly solved = new Set<number>();
  /** Đáp án sai đang hiện ở bước hiện tại (null = chưa chọn sai). */
  wrongPick: number | null = null;

  ngOnInit(): void {
    this.sub = this.route.paramMap.subscribe(p => this.load(p.get('lessonId') ?? ''));
  }

  ngOnDestroy(): void {
    this.sub?.unsubscribe();
    this.inflight.unsubscribe();
  }

  private load(id: string): void {
    this.inflight.unsubscribe();
    this.inflight = new Subscription();
    this.loading = true;
    this.error = '';
    this.lesson = null;
    this.index = 0;
    this.finished = false;
    this.saving = false;
    this.saveError = false;
    this.completion = null;
    this.wrongSteps.clear();
    this.solved.clear();
    this.wrongPick = null;
    this.inflight.add(this.lessons.getOverview().subscribe({
      next: o => {
        this.lesson = o.lessons.find(l => l.id === id) ?? null;
        this.loading = false;
      },
      error: () => {
        this.error = 'Không tải được bài học. Kiểm tra mạng rồi mở lại trang.';
        this.loading = false;
      }
    }));
  }

  get step(): LessonStepDto | null {
    return this.lesson?.steps[this.index] ?? null;
  }

  get isLast(): boolean {
    return !!this.lesson && this.index === this.lesson.steps.length - 1;
  }

  get isSolved(): boolean {
    return this.solved.has(this.index);
  }

  get canAdvance(): boolean {
    return this.step?.type !== 'quiz' || this.isSolved;
  }

  html(md: string | null | undefined): string {
    return marked.parse(md ?? '') as string;
  }

  optionClass(i: number): string {
    const s = this.step;
    if (this.isSolved && i === s?.answerIndex) return 'border-green-300 bg-green-50 text-green-800';
    if (this.wrongPick === i) return 'border-red-300 bg-red-50 text-red-800';
    return 'border-gray-300 bg-white text-gray-800 hover:bg-gray-50';
  }

  pick(i: number): void {
    const s = this.step;
    if (!s || s.type !== 'quiz' || this.isSolved) return;
    if (i === s.answerIndex) {
      this.solved.add(this.index);
      this.wrongPick = null;
    } else {
      this.wrongSteps.add(this.index);
      this.wrongPick = i;
    }
  }

  next(): void {
    if (!this.canAdvance || !this.lesson) return;
    this.wrongPick = null;
    if (this.isLast) {
      this.finished = true;
      this.save();
    } else {
      this.index++;
    }
  }

  back(): void {
    if (this.index === 0) return;
    this.wrongPick = null;
    this.index--;
  }

  save(): void {
    if (!this.lesson || this.saving) return;
    this.saving = true;
    this.saveError = false;
    this.inflight.add(this.lessons.complete(this.lesson.id, this.firstTryCorrectCount()).subscribe({
      next: c => {
        this.completion = c;
        this.saving = false;
      },
      error: () => {
        this.saveError = true;
        this.saving = false;
      }
    }));
  }

  /** Số câu hỏi đã đúng ngay lần chọn đầu tiên của chính câu đó (0..số câu); backend nhận số này, không phải cờ đúng/sai. */
  private firstTryCorrectCount(): number {
    return (this.lesson?.steps ?? []).filter((s, i) => s.type === 'quiz' && this.solved.has(i) && !this.wrongSteps.has(i)).length;
  }

  /** Chỉ mở tour khi tourId có trong TOURS; không thì bước chỉ hiện liên kết tới trang. */
  isTourKnown(s: LessonStepDto): boolean {
    return !!s.tourId && !!s.route && !!TOURS[s.tourId];
  }

  tourTitle(s: LessonStepDto): string {
    return (s.tourId && TOURS[s.tourId]?.title) || (s.route ?? '');
  }

  openTry(s: LessonStepDto): void {
    if (!this.isTourKnown(s)) return;
    const tourId = s.tourId!;
    const route = s.route!;
    this.router.navigateByUrl(s.route!).then(ok => {
      if (ok) startTourWhenReady(this.tours, tourId, { stillOnPage: () => this.router.url.split(/[?#]/)[0] === route });
    });
  }
}
