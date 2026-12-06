import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TourService } from '../../core/services/tour.service';
import { TourButtonComponent } from './tour-button.component';

describe('TourButtonComponent', () => {
  let tours: jasmine.SpyObj<TourService>;
  let fixture: ComponentFixture<TourButtonComponent>;
  const button = (): HTMLButtonElement | null => fixture.nativeElement.querySelector('[data-testid="tour-button"]');

  beforeEach(() => {
    tours = jasmine.createSpyObj('TourService', ['start']);
    TestBed.configureTestingModule({ imports: [TourButtonComponent], providers: [{ provide: TourService, useValue: tours }] });
    fixture = TestBed.createComponent(TourButtonComponent);
  });

  it('renders nothing for an unknown tour id', () => {
    fixture.componentRef.setInput('tourId', 'khong-co');
    fixture.detectChanges();

    expect(button()).toBeNull();
  });

  it('shows "Hướng dẫn trang này" with a tap target of at least 44px and starts the tour only on click', () => {
    fixture.componentRef.setInput('tourId', 'trade-plan');
    fixture.detectChanges();

    expect(tours.start).not.toHaveBeenCalled();
    expect(button()!.textContent).toContain('Hướng dẫn trang này');
    expect(button()!.getAttribute('aria-label')).toBe('Hướng dẫn trang này');
    const r = button()!.getBoundingClientRect();
    expect(r.height).toBeGreaterThanOrEqual(43.5);
    expect(r.width).toBeGreaterThanOrEqual(43.5);

    button()!.click();

    expect(tours.start).toHaveBeenCalledOnceWith('trade-plan', button()!);
  });

  it('keeps the label on one line even in a narrow 160px slot, never wrapping at 400px screens', () => {
    fixture.componentRef.setInput('tourId', 'trade-plan');
    const host: HTMLElement = fixture.nativeElement;
    host.style.cssText = 'display:block;width:160px';
    document.body.appendChild(host);
    fixture.detectChanges();

    expect(getComputedStyle(button()!).whiteSpace).toBe('nowrap');
    expect(button()!.getBoundingClientRect().height).toBeLessThan(60);
    host.remove();
  });
});
