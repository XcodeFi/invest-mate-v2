import { Injectable, InjectionToken, NgZone, inject } from '@angular/core';
import { Config, Driver, driver } from 'driver.js';
import { TOURS, TourDef } from '../../shared/tour/tour-config';
import { NotificationService } from './notification.service';

/** Nơi DUY NHẤT trong app biết tới driver.js: đổi thư viện chỉ cần đổi token này và `start`. Spec thay bằng bản giả. */
export const TOUR_DRIVER = new InjectionToken<(config: Config) => Driver>('TOUR_DRIVER', {
  providedIn: 'root',
  factory: () => driver
});

/** Phần tử còn hiện trên màn hình (có khung vẽ, không ẩn bằng display/visibility). */
function isVisible(el: Element): boolean {
  if (!(el instanceof HTMLElement)) return false;
  if (el.getClientRects().length === 0) return false;
  return getComputedStyle(el).visibility !== 'hidden';
}

@Injectable({ providedIn: 'root' })
export class TourService {
  private readonly createDriver = inject(TOUR_DRIVER);
  private readonly notifications = inject(NotificationService);
  private readonly zone = inject(NgZone);
  private readonly warned = new Set<string>();
  private active: Driver | null = null;

  /** Có một tour đang chạy. Lớp phủ toàn màn hình không nhận Esc khi đang có tour (Esc đó là của tour). */
  get isActive(): boolean {
    return this.active !== null;
  }

  /** Kết thúc tour đang chạy (nếu có), không làm gì khi không có. Dùng khi giao diện sắp xoá mỏ neo của bước hiện tại. */
  stop(): void {
    const current = this.active;
    this.active = null;
    current?.destroy();
  }

  /**
   * Mở tour của một trang. Chỉ gọi từ nút "Hướng dẫn trang này" (không bao giờ tự bật).
   * Bước nào mất mỏ neo hoặc đang ẩn thì bỏ qua (cảnh báo một lần); không còn bước nào thì báo "Trang chưa sẵn sàng".
   * Trả true khi tour thật sự mở. Đóng bằng Esc hoặc nút đóng; xong thì trả tiêu điểm về `opener`.
   */
  start(tourId: string, opener?: HTMLElement | null): boolean {
    const def: TourDef | undefined = TOURS[tourId];
    if (!def) return false;

    const previous = this.active;
    this.active = null;
    previous?.destroy();

    const steps = def.steps.flatMap(step => {
      const el = document.querySelector(`[data-tour="${step.anchor}"]`);
      if (el && isVisible(el)) return [{ element: el, popover: { title: step.title, description: step.body } }];
      const key = `${tourId}:${step.anchor}`;
      if (!this.warned.has(key)) {
        this.warned.add(key);
        console.warn(`Tour "${tourId}": bỏ qua bước "${step.title}" vì không thấy mỏ neo ${step.anchor} trên trang.`);
      }
      return [];
    });

    if (steps.length === 0) {
      this.notifications.info('Hướng dẫn', 'Trang chưa sẵn sàng: hãy đợi dữ liệu tải xong rồi bấm Hướng dẫn trang này lại.');
      return false;
    }

    // driver.js quan sát DOM (MutationObserver) và vẽ lại bằng rAF. Nếu chạy trong zone của Angular thì mỗi lần vẽ lại kéo theo
    // một lượt kiểm tra thay đổi toàn app, và trang nào có DOM tự đổi sau mỗi lượt thì hai bên đuổi nhau mãi, tab treo (QA #260).
    // Tour không đổi trạng thái Angular nên chạy ngoài zone; chỗ cần Angular (toast ở trên) vẫn nằm trong zone.
    this.zone.runOutsideAngular(() => {
      const instance = this.createDriver({
        showProgress: true,
        progressText: '{{current}}/{{total}}',
        nextBtnText: 'Tiếp',
        prevBtnText: 'Quay lại',
        doneBtnText: 'Xong',
        allowClose: true,
        allowKeyboardControl: true,
        steps,
        onDestroyed: () => {
          if (this.active === instance) this.active = null;
          if (opener?.isConnected) opener.focus();
        }
      });
      this.active = instance;
      instance.drive();
    });
    return true;
  }
}
