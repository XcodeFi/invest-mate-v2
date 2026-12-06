import { sparklinePoints } from './sparkline';

describe('sparklinePoints: đường mini cho giá đóng cửa', () => {
  const parse = (s: string) => s.split(' ').map(p => p.split(',').map(Number));

  it('maps first value to the left edge and last to the right, min to the bottom and max to the top (SVG y grows downward)', () => {
    const pts = parse(sparklinePoints([10, 20, 15], 100, 40, 2));

    expect(pts.length).toBe(3);
    expect(pts[0][0]).toBe(2);
    expect(pts[2][0]).toBe(98);
    expect(pts[0][1]).toBe(38);   // min -> đáy (height - pad)
    expect(pts[1][1]).toBe(2);    // max -> đỉnh (pad)
    expect(pts[2][1]).toBeCloseTo(20, 5);
  });

  it('draws a flat series as a centred horizontal line instead of dividing by zero', () => {
    const pts = parse(sparklinePoints([5, 5, 5], 100, 40, 2));

    expect(pts.map(p => p[1])).toEqual([20, 20, 20]);
  });

  it('returns an empty string when there are fewer than two usable values; non-finite values are dropped', () => {
    expect(sparklinePoints([], 100, 40)).toBe('');
    expect(sparklinePoints([7], 100, 40)).toBe('');
    expect(sparklinePoints([NaN, 3, Infinity], 100, 40)).toBe('');
    expect(parse(sparklinePoints([1, NaN, 2], 100, 40)).length).toBe(2);
  });
});
