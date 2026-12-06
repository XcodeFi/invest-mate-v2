/**
 * Toạ độ cho `<polyline points>` của một đường mini: giá trị đầu ở mép trái, cuối ở mép phải, nhỏ nhất ở đáy, lớn nhất ở đỉnh
 * (y của SVG tăng xuống dưới). Giá trị không hữu hạn bị bỏ; dưới hai giá trị dùng được thì trả chuỗi rỗng (không vẽ). Chuỗi phẳng vẽ ở giữa.
 */
export function sparklinePoints(values: readonly number[], width: number, height: number, pad = 2): string {
  const v = values.filter(x => Number.isFinite(x));
  if (v.length < 2) return '';
  const min = Math.min(...v);
  const max = Math.max(...v);
  const innerW = width - pad * 2;
  const innerH = height - pad * 2;
  return v.map((x, i) => {
    const px = pad + (innerW * i) / (v.length - 1);
    const py = max === min ? height / 2 : pad + innerH * (1 - (x - min) / (max - min));
    return `${+px.toFixed(2)},${+py.toFixed(2)}`;
  }).join(' ');
}
