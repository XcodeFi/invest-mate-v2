import { Component, Input } from '@angular/core';
import { CommonModule } from '@angular/common';
import { TourService } from '../../core/services/tour.service';
import { TOURS } from './tour-config';

/**
 * Nút "Hướng dẫn" ở đầu trang: mở tour của trang đó khi người dùng bấm. Không bao giờ tự bật tour.
 * Đặt ở đầu trang, KHÔNG đặt trong phần tử cha có (click) là hành động chính của hàng/thẻ.
 */
@Component({
  selector: 'app-tour-button',
  standalone: true,
  imports: [CommonModule],
  template: `
    <button *ngIf="known" type="button" #btn (click)="open(btn)" data-testid="tour-button"
      class="inline-flex items-center justify-center gap-1 min-h-[44px] min-w-[44px] px-4 py-2 border border-gray-300 hover:bg-gray-50 text-gray-700 rounded-lg text-sm font-medium transition-colors">
      <span aria-hidden="true">?</span> Hướng dẫn
    </button>
  `
})
export class TourButtonComponent {
  @Input() tourId = '';

  constructor(private readonly tours: TourService) {}

  get known(): boolean {
    return !!TOURS[this.tourId];
  }

  open(button: HTMLElement): void {
    this.tours.start(this.tourId, button);
  }
}
