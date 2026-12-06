/** Pha màu `#rrggbb` với đen: 0 giữ nguyên, 1 ra đen. */
export function darken(hex: string, amount: number): string {
  const n = parseInt(hex.slice(1), 16);
  const f = 1 - Math.min(1, Math.max(0, amount));
  const ch = (shift: number) => Math.round(((n >> shift) & 255) * f).toString(16).padStart(2, '0');
  return `#${ch(16)}${ch(8)}${ch(0)}`;
}

/**
 * Màu nền của cảnh cây (trời, đất, cỏ, mặt trời, mây). Chế độ sáng giữ màu gốc; chế độ tối dùng bảng tối hơn
 * vì các màu này nằm trong SVG nên không đi qua bảng ánh xạ `dark-theme.css`. Màu lá/trái/thân giữ nguyên:
 * chúng mang nghĩa (xanh = lãi, nâu rụng = lỗ) và đủ tương phản trên nền tối.
 */
export function treePalette(dark: boolean) {
  return {
    ground: dark ? '#3b1c08' : '#78350f',
    grass: dark ? '#2f4d0a' : '#4d7c0f',
    sun: dark ? '#b59a3c' : '#fde68a',
    cloud: dark ? '#94a3b8' : '#ffffff',
    stormCloud: dark ? '#1e293b' : '#334155',
    sky: (hex: string) => (dark ? darken(hex, 0.55) : hex),
  };
}
