import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TreeSceneComponent } from './tree-scene.component';
import { ThemeService } from '../../core/services/theme.service';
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

  describe('thẻ nhỏ ở trang chủ (compact): thấy cả cây ở mọi bề ngang', () => {
    it('co vừa cả khung 600x320 (meet), không cắt ngọn/gốc như slice', () => {
      show(makeTreeDto(), { compact: true });
      expect(q('svg')[0].getAttribute('preserveAspectRatio')).toBe('xMidYMid meet');
      expect(q('svg')[0].getAttribute('viewBox')).toBe('0 0 600 320');
    });

    it('trời và đất kéo dài ra hai bên để khung rộng không bị hở', () => {
      show(makeTreeDto(), { compact: true });
      const ground = q('[data-test="tree-ground"]')[0];
      expect(Number(ground.getAttribute('x'))).toBeLessThan(0);
      expect(Number(ground.getAttribute('x')) + Number(ground.getAttribute('width'))).toBeGreaterThan(600);
      const sky = q('[data-test="tree-sky"]')[0];
      expect(Number(sky.getAttribute('x'))).toBeLessThan(0);
      expect(Number(sky.getAttribute('x')) + Number(sky.getAttribute('width'))).toBeGreaterThan(600);
    });

    it('thẻ đầy đủ vẫn dùng slice', () => {
      show(makeTreeDto(), { compact: false });
      expect(q('svg')[0].getAttribute('preserveAspectRatio')).toBe('xMidYMid slice');
    });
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

  it('mỗi cảnh có id gradient riêng và nền trời trỏ đúng id của mình', () => {
    show(makeTreeDto({}));
    const second = TestBed.createComponent(TreeSceneComponent);
    second.componentInstance.dto = makeTreeDto({});
    second.detectChanges();

    const id = (f: ComponentFixture<TreeSceneComponent>) => f.nativeElement.querySelector('linearGradient').getAttribute('id');
    expect(id(fixture)).not.toEqual(id(second));
    const sky = fixture.nativeElement.querySelector('rect') as SVGElement;
    expect(sky.getAttribute('fill')).toBe(`url(#${id(fixture)})`);
  });

  it('chế độ tối dùng đất/trời tối hơn; đổi chế độ thì vẽ lại', () => {
    const theme = TestBed.inject(ThemeService);
    theme.set('light', false);
    show(makeTreeDto({}));
    const ground = () => (q('[data-test="tree-ground"]')[0] as unknown as SVGElement).getAttribute('fill');
    const skyStop = () => fixture.nativeElement.querySelector('stop').getAttribute('stop-color') as string;
    expect(ground()).toBe('#78350f');
    const lightSky = skyStop();

    theme.set('dark', false);
    fixture.detectChanges();
    expect(ground()).toBe('#3b1c08');
    expect(skyStop()).not.toBe(lightSky);
  });
});
