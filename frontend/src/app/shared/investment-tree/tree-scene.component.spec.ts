import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TreeSceneComponent } from './tree-scene.component';
import { makeEmptyTreeDto, makeTreeDto } from './tree-test-data';

describe('TreeSceneComponent', () => {
  let fixture: ComponentFixture<TreeSceneComponent>;
  const q = (sel: string) => fixture.nativeElement.querySelectorAll(sel) as NodeListOf<HTMLElement>;

  beforeEach(() => {
    fixture = TestBed.configureTestingModule({ imports: [TreeSceneComponent] }).createComponent(TreeSceneComponent);
  });

  function show(dto: any, extra: Partial<{ calm: number; dim: boolean; period: any; compact: boolean }> = {}) {
    fixture.componentInstance.dto = dto;
    if (extra.calm !== undefined) fixture.componentInstance.calm = extra.calm;
    if (extra.dim !== undefined) fixture.componentInstance.dim = extra.dim;
    if (extra.period) fixture.componentInstance.period = extra.period;
    if (extra.compact !== undefined) fixture.componentInstance.compact = extra.compact;
    fixture.detectChanges();
  }

  it('không có dto thì không vẽ gì', () => {
    show(null);
    expect(q('svg').length).toBe(0);
  });

  it('vẽ thân, đúng số cành, và aria-label tóm tắt bằng lời', () => {
    show(makeTreeDto({ branches: 7, breachedSymbols: ['HPG'] }));
    expect(q('[data-test="tree-trunk"]').length).toBe(1);
    expect(q('.tree-branch').length).toBe(7);
    const label = q('svg')[0].getAttribute('aria-label')!;
    expect(label).toContain('Cây đầu tư');
    expect(label).toContain('Cắt lỗ bị bỏ qua: HPG');
  });

  it('trái vẽ theo kỳ đang chọn và có trần', () => {
    const f = (n: number) => ({ sweetCount: n, sweetSum: n, fallenCount: n, fallenSum: -n });
    show(makeTreeDto({ periods: { month: f(2), quarter: f(30), year: f(1) }, greenCount: 20 }), { period: 'quarter' });
    expect(q('.tree-sweet-fruit').length).toBe(12);
    expect(q('.tree-fallen-fruit').length).toBe(6);
    expect(q('.tree-green-fruit').length).toBe(8);
    fixture.componentInstance.period = 'month';
    fixture.detectChanges();
    expect(q('.tree-sweet-fruit').length).toBe(2);
  });

  it('rễ dày đúng bằng số review lỗ', () => {
    show(makeTreeDto({ roots: { lessons: 3, reviews: 4, lossReviews: 2 } }));
    expect(q('[data-thick="1"]').length).toBe(2);
  });

  it('DTO toàn null vẫn vẽ được, không ném lỗi', () => {
    expect(() => show(makeEmptyTreeDto())).not.toThrow();
    expect(q('.tree-branch').length).toBe(3);
  });

  it('giông bão có mưa; trời nắng thì không', () => {
    show(makeTreeDto({ weather: 'storm' }));
    expect(q('.rain line').length).toBeGreaterThan(0);
    show(makeTreeDto({ weather: 'sunny' }));
    expect(q('.rain line').length).toBe(0);
  });
});
