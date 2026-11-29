import { sectorLabel, sectorTooltip } from './screener-sector';

describe('screener-sector', () => {
  it('shows "Tên ngành (mã)" when the name is known', () => {
    expect(sectorLabel('2770', 'Vận tải')).toBe('Vận tải (2770)');
  });

  it('shows only "(mã)" when the name is unknown, never an invented name', () => {
    expect(sectorLabel('8301', null)).toBe('(8301)');
    expect(sectorLabel('8301', undefined)).toBe('(8301)');
    expect(sectorLabel('8301', '   ')).toBe('(8301)');
  });

  it('shows a dash when there is no code at all, even if a name came along', () => {
    expect(sectorLabel(null, null)).toBe('—');
    expect(sectorLabel(undefined, 'Vận tải')).toBe('—');
    expect(sectorLabel('  ', 'Vận tải')).toBe('—');
  });

  it('trims the code and the name', () => {
    expect(sectorLabel(' 2770 ', ' Vận tải ')).toBe('Vận tải (2770)');
  });

  it('gives the tooltip "chưa có tên ngành" only for a code without a name', () => {
    expect(sectorTooltip('8301', null)).toBe('chưa có tên ngành');
    expect(sectorTooltip('8301', '')).toBe('chưa có tên ngành');
    expect(sectorTooltip('2770', 'Vận tải')).toBeNull();
    expect(sectorTooltip(null, null)).toBeNull();
    expect(sectorTooltip('', 'x')).toBeNull();
  });
});
