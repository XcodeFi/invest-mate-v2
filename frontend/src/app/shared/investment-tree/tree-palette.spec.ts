import { darken, treePalette } from './tree-palette';

const lum = (hex: string) => {
  const n = parseInt(hex.slice(1), 16);
  return 0.2126 * ((n >> 16) & 255) + 0.7152 * ((n >> 8) & 255) + 0.0722 * (n & 255);
};

describe('tree-palette', () => {
  it('darken pha với đen theo tỉ lệ và giữ định dạng #rrggbb', () => {
    expect(darken('#ffffff', 0)).toBe('#ffffff');
    expect(darken('#ffffff', 1)).toBe('#000000');
    expect(darken('#c8640a', 0.5)).toBe('#643205');
  });

  it('chế độ sáng giữ màu cũ', () => {
    const p = treePalette(false);
    expect(p.ground).toBe('#78350f');
    expect(p.grass).toBe('#4d7c0f');
    expect(p.sun).toBe('#fde68a');
    expect(p.cloud).toBe('#ffffff');
    expect(p.stormCloud).toBe('#334155');
  });

  it('chế độ tối: trời, đất, cỏ, mặt trời, mây đều tối hơn bản sáng', () => {
    const light = treePalette(false), dark = treePalette(true);
    for (const k of ['ground', 'grass', 'sun', 'cloud', 'stormCloud'] as const) {
      expect(lum(dark[k])).toBeLessThan(lum(light[k]), k);
    }
    expect(lum(dark.sky('#bfdbfe'))).toBeLessThan(lum('#bfdbfe'));
    expect(light.sky('#bfdbfe')).toBe('#bfdbfe');
  });
});
