import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { DailyRoutineComponent } from './daily-routine.component';
import { DailyRoutine, DailyRoutineService, RoutineItem } from '../../core/services/daily-routine.service';
import { NotificationService } from '../../core/services/notification.service';

describe('DailyRoutineComponent — gợi ý, tự xác nhận, ghi chú, tiến độ theo mục bắt buộc', () => {
  let fixture: ComponentFixture<DailyRoutineComponent>;
  let svc: jasmine.SpyObj<DailyRoutineService>;
  let notify: jasmine.SpyObj<NotificationService>;

  const el = () => fixture.nativeElement as HTMLElement;
  const q = (id: string): HTMLElement | null => el().querySelector(`[data-testid="${id}"]`);
  const qa = (id: string): HTMLElement[] => Array.from(el().querySelectorAll(`[data-testid="${id}"]`)) as HTMLElement[];
  const flat = (e: Element | null) => (e?.textContent ?? '').replace(/\s+/g, ' ').trim();

  const item = (over: Partial<RoutineItem>): RoutineItem => ({
    index: 0, label: 'Ghi tâm trạng hôm nay', group: 'Sáng', isRequired: true, isCompleted: false, ...over
  });

  const routine = (over: Partial<DailyRoutine> = {}): DailyRoutine => ({
    id: 'r-1', date: '2026-11-30T00:00:00', templateId: 'swing-trading', templateName: 'Giao dịch viên — ngày',
    items: [
      item({ index: 0, hint: 'Chấm trước khi nhìn bảng giá.', autoCheck: 'MoodLoggedToday', autoChecked: true, autoCheckedAt: '2026-11-30T01:30:00Z' }),
      item({ index: 1, label: 'Xem vị thế', isRequired: true }),
      item({ index: 2, label: 'Lập kế hoạch', group: 'Trong phiên', isRequired: false })
    ],
    completedCount: 0, totalCount: 3, requiredCount: 2, requiredCompletedCount: 0, progressPercent: 0, isFullyCompleted: false,
    currentStreak: 0, longestStreak: 0, ...over
  });

  function render(r: DailyRoutine | null) {
    svc = jasmine.createSpyObj<DailyRoutineService>('DailyRoutineService', ['getToday', 'getTemplates', 'getSuggestedTemplate', 'getHistory', 'completeItem', 'setItemNote', 'getOrCreateToday', 'switchTemplate']);
    svc.getToday.and.returnValue(of(r));
    svc.getTemplates.and.returnValue(of([]));
    svc.getSuggestedTemplate.and.returnValue(of(null));
    svc.getHistory.and.returnValue(of({ currentStreak: 0, longestStreak: 0, days: [] }));
    notify = jasmine.createSpyObj<NotificationService>('NotificationService', ['error', 'success']);
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      imports: [DailyRoutineComponent],
      providers: [provideRouter([]), { provide: DailyRoutineService, useValue: svc }, { provide: NotificationService, useValue: notify }]
    });
    fixture = TestBed.createComponent(DailyRoutineComponent);
    fixture.detectChanges();
  }

  it('shows the one-line hint under the label only on items that have one', () => {
    render(routine());

    expect(qa('routine-hint').length).toBe(1);
    expect(flat(q('routine-hint'))).toBe('Chấm trước khi nhìn bảng giá.');
  });

  it('shows "đã tự xác nhận" with the time, without ticking the item', () => {
    render(routine());

    expect(flat(q('routine-autocheck'))).toContain('Đã tự xác nhận lúc');
    expect(flat(q('routine-autocheck'))).toContain('Vẫn bấm');
    expect(routine().items[0].isCompleted).toBeFalse();
    expect(fixture.componentInstance.routine!.items[0].isCompleted).toBeFalse();
  });

  it('hides the auto-check line once the user has ticked the item, and when not auto-checked', () => {
    const r = routine();
    r.items[0] = { ...r.items[0], isCompleted: true, completedAt: '2026-11-30T02:00:00Z' };
    render(r);
    expect(q('routine-autocheck')).toBeNull();

    const r2 = routine();
    r2.items[0] = { ...r2.items[0], autoChecked: false, autoCheckedAt: null };
    render(r2);
    expect(q('routine-autocheck')).toBeNull();
  });

  it('counts progress on the required steps', () => {
    render(routine({ requiredCompletedCount: 1, requiredCount: 2, completedCount: 2, progressPercent: 50 }));

    expect(flat(q('routine-progress'))).toBe('1/2 bước bắt buộc');
  });

  it('falls back to all steps for a payload from an old backend', () => {
    render(routine({ requiredCount: undefined, requiredCompletedCount: undefined, completedCount: 1 }));

    expect(flat(q('routine-progress'))).toBe('1/3 bước hoàn thành');
  });

  it('time left follows the required steps: nothing left once the required ones are done', () => {
    render(routine({ requiredCount: 2, requiredCompletedCount: 2, completedCount: 2, isFullyCompleted: true, progressPercent: 100 }));

    expect(fixture.componentInstance.cachedEstimatedTimeLeft).toBe(0);
  });

  it('time left is proportional to the remaining required steps', () => {
    render(routine({ requiredCount: 2, requiredCompletedCount: 1, completedCount: 1 }));
    fixture.componentInstance.templates = [{ id: 'swing-trading', name: 'x', emoji: '', category: '', estimatedMinutes: 20, isOneTime: false, isUrgent: false, items: [], isBuiltIn: true, isSuggested: false }];

    expect(fixture.componentInstance.getEstimatedTimeLeft()).toBe(10);
  });

  it('opens a note box with the saved note, saves it, and shows the new note', async () => {
    const r = routine();
    r.items[1] = { ...r.items[1], note: 'cũ' };
    render(r);
    const saved = routine();
    saved.items[1] = { ...saved.items[1], note: 'hạ cỡ vị thế' };
    svc.setItemNote.and.returnValue(of(saved));

    qa('routine-note-open')[1].click();
    fixture.detectChanges();
    await fixture.whenStable();
    const input = q('routine-note-input') as HTMLTextAreaElement;
    expect(input.value).toBe('cũ');
    expect(input.getAttribute('maxlength')).toBe('500');

    fixture.componentInstance.noteDraft = 'hạ cỡ vị thế';
    (q('routine-note-save') as HTMLButtonElement).click();
    fixture.detectChanges();

    expect(svc.setItemNote).toHaveBeenCalledOnceWith('r-1', 1, 'hạ cỡ vị thế');
    expect(q('routine-note-input')).toBeNull();
    expect(flat(q('routine-note'))).toContain('hạ cỡ vị thế');
  });

  it('keeps the note box open and tells the user when saving fails', () => {
    render(routine());
    svc.setItemNote.and.returnValue(throwError(() => new Error('x')));

    qa('routine-note-open')[0].click();
    fixture.detectChanges();
    (q('routine-note-save') as HTMLButtonElement).click();
    fixture.detectChanges();

    expect(notify.error).toHaveBeenCalledWith('Lỗi', 'Không thể lưu ghi chú');
    expect(q('routine-note-input')).not.toBeNull();
  });

  it('every note button has an accessible name that says which step it is for', () => {
    render(routine());

    expect(qa('routine-note-open').map(b => b.getAttribute('aria-label'))).toEqual([
      'Ghi chú cho bước: Ghi tâm trạng hôm nay', 'Ghi chú cho bước: Xem vị thế', 'Ghi chú cho bước: Lập kế hoạch'
    ]);
  });

  it('ticking an item still goes through completeItem and keeps the server flags', () => {
    render(routine());
    const after = routine({ completedCount: 1, requiredCompletedCount: 1, progressPercent: 50 });
    svc.completeItem.and.returnValue(of(after));

    fixture.componentInstance.toggleItem(fixture.componentInstance.routine!.items[1]);

    expect(svc.completeItem).toHaveBeenCalledWith('r-1', 1, true);
    expect(fixture.componentInstance.routine!.requiredCompletedCount).toBe(1);
  });

  it('hides the auto-check line when autoChecked is false even if a time is still set', () => {
    const r = routine();
    r.items[0] = { ...r.items[0], autoChecked: false, autoCheckedAt: '2026-11-30T01:30:00Z' };
    render(r);

    expect(q('routine-autocheck')).toBeNull();
  });

  it('replaces the saved note with the editor while it is open (no duplicate note text)', () => {
    const r = routine();
    r.items[1] = { ...r.items[1], note: 'giữ nguyên' };
    render(r);
    expect(flat(q('routine-note'))).toContain('giữ nguyên');

    fixture.componentInstance.openNote(fixture.componentInstance.routine!.items[1]);
    fixture.detectChanges();

    expect(q('routine-note')).toBeNull();
    expect(q('routine-note-input')).not.toBeNull();
  });

  it('time left uses the REQUIRED completed count, not the all-items count', () => {
    // 2 bắt buộc, 1 xong; nhưng tổng đã xong là 2 (có một mục tuỳ chọn): kết quả phải theo 1/2, không theo 2/2.
    render(routine({ requiredCount: 2, requiredCompletedCount: 1, completedCount: 2 }));

    expect(fixture.componentInstance.getEstimatedTimeLeft()).toBe(15);   // mặc định 30 phút x (2-1)/2
  });

  it('an empty day (no items at all) shows no NaN and no time left', () => {
    render(routine({ items: [], totalCount: 0, completedCount: 0, requiredCount: 0, requiredCompletedCount: 0, progressPercent: 0 }));

    expect(fixture.componentInstance.getEstimatedTimeLeft()).toBe(0);
    expect(el().textContent).not.toContain('NaN');
  });
});
