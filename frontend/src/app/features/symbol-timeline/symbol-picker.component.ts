import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { catchError, map, of, switchMap } from 'rxjs';
import { PositionsService } from '../../core/services/positions.service';
import { WatchlistService } from '../../core/services/watchlist.service';
import { UppercaseDirective } from '../../shared/directives/uppercase.directive';
import { normalizeSymbol, readRecentSymbols } from './recent-symbols';

const MAX_WATCHLIST_CHIPS = 10;

/**
 * Trang Dòng thời gian mã khi CHƯA có mã (mở từ menu): chọn một mã rồi sang /symbol-timeline/:symbol.
 * Không gọi dữ liệu theo mã nào; chỉ đọc nguồn gợi ý (mã gần đây từ trình duyệt, vị thế đang mở, watchlist), nhóm rỗng hoặc lỗi thì ẩn.
 */
@Component({
  selector: 'app-symbol-picker',
  standalone: true,
  imports: [CommonModule, FormsModule, UppercaseDirective],
  template: `
    <div class="px-4 py-6" data-testid="picker-wrap">
    <div class="max-w-3xl mx-auto px-4 sm:px-6 py-6 bg-white rounded-xl border border-gray-200 shadow-sm" data-testid="picker">
      <h1 class="text-2xl font-bold text-gray-900">Dòng thời gian mã</h1>
      <p class="text-sm text-gray-600 mt-1" data-testid="picker-hint">Chọn một mã để xem giao dịch, nhật ký, sự kiện trên cùng một trục thời gian.</p>

      <div class="mt-4 flex gap-2" role="search" data-testid="picker-form">
        <input type="text" [(ngModel)]="input" (keydown.enter)="go(input)" appUppercase maxlength="10" autocomplete="off" aria-label="Mã chứng khoán" placeholder="Nhập mã, ví dụ FPT"
          data-testid="picker-input" class="flex-1 min-w-0 px-3 py-2 border border-gray-300 rounded-lg bg-white text-gray-900">
        <button type="button" (click)="go(input)" data-testid="picker-go" class="px-4 py-2 bg-indigo-600 text-white rounded-lg text-sm font-medium hover:bg-indigo-700">Xem</button>
      </div>
      <p *ngIf="error" class="text-sm text-red-700 mt-2" data-testid="picker-error" role="alert">{{ error }}</p>

      <section *ngIf="recent.length" class="mt-6" data-testid="picker-group-recent">
        <h2 class="text-sm font-semibold text-gray-700 mb-2">Gần đây</h2>
        <div class="flex flex-wrap gap-2">
          <button *ngFor="let s of recent" type="button" data-testid="picker-chip" [attr.data-group]="'recent'" (click)="go(s)"
            class="px-3 py-1 rounded-full border border-gray-300 bg-white text-gray-800 text-sm hover:bg-gray-50">{{ s }}</button>
        </div>
      </section>

      <section *ngIf="holding.length" class="mt-6" data-testid="picker-group-holding">
        <h2 class="text-sm font-semibold text-gray-700 mb-2">Đang nắm giữ</h2>
        <div class="flex flex-wrap gap-2">
          <button *ngFor="let s of holding" type="button" data-testid="picker-chip" [attr.data-group]="'holding'" (click)="go(s)"
            class="px-3 py-1 rounded-full border border-gray-300 bg-white text-gray-800 text-sm hover:bg-gray-50">{{ s }}</button>
        </div>
      </section>

      <section *ngIf="watch.length" class="mt-6" data-testid="picker-group-watchlist">
        <h2 class="text-sm font-semibold text-gray-700 mb-2">Watchlist</h2>
        <div class="flex flex-wrap gap-2">
          <button *ngFor="let s of watch" type="button" data-testid="picker-chip" [attr.data-group]="'watchlist'" (click)="go(s)"
            class="px-3 py-1 rounded-full border border-gray-300 bg-white text-gray-800 text-sm hover:bg-gray-50">{{ s }}</button>
        </div>
      </section>
    </div>
    </div>
  `
})
export class SymbolPickerComponent implements OnInit {
  input = '';
  error = '';
  recent: string[] = [];
  holding: string[] = [];
  watch: string[] = [];

  constructor(private router: Router, private positions: PositionsService, private watchlists: WatchlistService) {}

  ngOnInit(): void {
    this.recent = readRecentSymbols();

    this.positions.getAll().pipe(catchError(() => of([]))).subscribe(list => {
      const symbols = new Set<string>();
      for (const p of list) {
        const s = normalizeSymbol(p.symbol);
        if (s && p.quantity > 0) symbols.add(s);
      }
      this.holding = [...symbols];
    });

    this.watchlists.getAll().pipe(
      switchMap(all => {
        const first = all.find(w => w.isDefault && w.itemCount > 0) ?? all.find(w => w.itemCount > 0);
        return first ? this.watchlists.getDetail(first.id) : of(null);
      }),
      map(detail => (detail?.items ?? []).map(i => normalizeSymbol(i.symbol)).filter((s): s is string => !!s).slice(0, MAX_WATCHLIST_CHIPS)),
      catchError(() => of([] as string[]))
    ).subscribe(list => { this.watch = list; });
  }

  go(raw: string): void {
    const symbol = normalizeSymbol(raw);
    if (!symbol) {
      this.error = 'Nhập một mã hợp lệ: chỉ chữ và số, tối đa 10 ký tự, ví dụ FPT.';
      return;
    }
    this.error = '';
    this.router.navigate(['/symbol-timeline', symbol]);
  }
}
