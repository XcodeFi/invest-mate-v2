import { INDEX_EVENTS_NOTE, INDEX_SYMBOL, isIndexSymbol } from './index-symbol';

describe('index-symbol: mã chỉ số (VN-Index) không phải cổ phiếu để giao dịch', () => {
  it('only VNINDEX (any case, with or without the hyphen, trimmed) is the index', () => {
    for (const s of ['VNINDEX', 'vnindex', ' VN-Index ', 'Vn-Index']) expect(isIndexSymbol(s)).withContext(s).toBeTrue();
    for (const s of ['FPT', 'VN30', 'VNM', 'HNXINDEX', '', '  ', null, undefined]) expect(isIndexSymbol(s)).withContext(String(s)).toBeFalse();
  });

  it('exposes the canonical symbol used in routes and API calls', () => {
    expect(INDEX_SYMBOL).toBe('VNINDEX');
  });

  it('the events note says plainly that the news source has no feed for the index', () => {
    expect(INDEX_EVENTS_NOTE).toContain('Vietstock');
    expect(INDEX_EVENTS_NOTE).toContain('chưa có cho chỉ số');
    expect(INDEX_EVENTS_NOTE).not.toMatch(/mua|bán|chờ/i);
  });
});
