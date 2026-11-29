import { MAX_RECENT_SYMBOLS, RECENT_SYMBOLS_KEY, normalizeSymbol, pushRecentSymbol, readRecentSymbols } from './recent-symbols';

describe('recent symbols storage', () => {
  beforeEach(() => { try { localStorage.removeItem(RECENT_SYMBOLS_KEY); } catch { /* bỏ qua */ } });
  afterEach(() => { try { localStorage.removeItem(RECENT_SYMBOLS_KEY); } catch { /* bỏ qua */ } });

  it('normalises: trims, uppercases, accepts letters and digits up to 10 characters only', () => {
    expect(normalizeSymbol(' fpt ')).toBe('FPT');
    expect(normalizeSymbol('E1VFVN30')).toBe('E1VFVN30');
    expect(normalizeSymbol('ABCDEFGHIJ')).toBe('ABCDEFGHIJ');
    expect(normalizeSymbol('ABCDEFGHIJK')).toBeNull();
    expect(normalizeSymbol('')).toBeNull();
    expect(normalizeSymbol('F T')).toBeNull();
    expect(normalizeSymbol('F&T')).toBeNull();
    expect(normalizeSymbol('<b>')).toBeNull();
    expect(normalizeSymbol(null)).toBeNull();
    expect(normalizeSymbol(undefined)).toBeNull();
  });

  it('puts the newest first, drops duplicates and keeps at most 8', () => {
    for (const s of ['A1', 'B1', 'C1', 'D1', 'E1', 'F1', 'G1', 'H1', 'I1', 'J1']) pushRecentSymbol(s);
    pushRecentSymbol('c1');

    const list = readRecentSymbols();
    expect(list.length).toBe(MAX_RECENT_SYMBOLS);
    expect(list[0]).toBe('C1');
    expect(list).toEqual(['C1', 'J1', 'I1', 'H1', 'G1', 'F1', 'E1', 'D1']);
  });

  it('ignores an invalid symbol and writes nothing', () => {
    pushRecentSymbol('bad symbol');

    expect(localStorage.getItem(RECENT_SYMBOLS_KEY)).toBeNull();
  });

  it('corrupt or hostile stored data reads as empty or is cleaned, never throws', () => {
    localStorage.setItem(RECENT_SYMBOLS_KEY, '{not json');
    expect(readRecentSymbols()).toEqual([]);

    localStorage.setItem(RECENT_SYMBOLS_KEY, '"fpt"');
    expect(readRecentSymbols()).toEqual([]);

    localStorage.setItem(RECENT_SYMBOLS_KEY, JSON.stringify(['fpt', 42, null, '<script>', 'FPT', 'vnm']));
    expect(readRecentSymbols()).toEqual(['FPT', 'VNM']);
  });

  it('a blocked localStorage never throws on read or write', () => {
    const get = spyOn(Storage.prototype, 'getItem').and.throwError('blocked');
    spyOn(Storage.prototype, 'setItem').and.throwError('blocked');

    expect(() => readRecentSymbols()).not.toThrow();
    expect(readRecentSymbols()).toEqual([]);
    expect(() => pushRecentSymbol('FPT')).not.toThrow();
    expect(get).toHaveBeenCalled();
  });

  it('a throwing write alone is swallowed', () => {
    spyOn(Storage.prototype, 'setItem').and.throwError('quota');

    expect(() => pushRecentSymbol('FPT')).not.toThrow();
  });
});
