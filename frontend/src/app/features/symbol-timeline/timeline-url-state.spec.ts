import { convertToParamMap } from '@angular/router';
import { buildTimelineQuery, parseTimelineQuery, RANGE_BY_KEY, rangeKey } from './timeline-url-state';

describe('timeline URL state', () => {
  const parse = (q: Record<string, string>) => parseTimelineQuery(convertToParamMap(q));

  it('range: reads the six labels (3N = 36, 5N = 60 months) and nothing else', () => {
    expect(parse({ range: '3N' }).range).toBe(36);
    expect(parse({ range: '5N' }).range).toBe(60);
    expect(parse({ range: '4N' }).range).toBeUndefined();
    expect(parse({ range: '1T' }).range).toBe(1);
    expect(parse({ range: '3T' }).range).toBe(3);
    expect(parse({ range: '6T' }).range).toBe(6);
    expect(parse({ range: '1N' }).range).toBe(12);
    expect(parse({ range: '2T' }).range).toBeUndefined();
    expect(parse({ range: '12' }).range).toBeUndefined();
    expect(parse({ range: '' }).range).toBeUndefined();
    expect(parse({}).range).toBeUndefined();
  });

  it('range: inherited object keys are not labels (constructor, toString, __proto__)', () => {
    ['constructor', 'toString', '__proto__', 'hasOwnProperty'].forEach(k => expect(parse({ range: k }).range).toBeUndefined());
  });

  it('grp: reads the six indicator group keys and ignores unknown values', () => {
    ['tong-hop', 'xu-huong', 'dong-luong', 'bien-dong', 'dong-tien', 'moc-gia']
      .forEach(g => expect(parse({ grp: g }).group).toBe(g as any));
    expect(parse({ grp: 'khong-co' }).group).toBeUndefined();
    expect(parse({}).group).toBeUndefined();
  });

  it('focus: accepts a real YYYY-MM-DD date only', () => {
    expect(parse({ focus: '2026-11-20' }).focus).toBe('2026-11-20');
    expect(parse({ focus: '2026-02-30' }).focus).toBeUndefined();   // ngày không có thật
    expect(parse({ focus: '20/11/2026' }).focus).toBeUndefined();
    expect(parse({ focus: '2026-11-20T10:00:00' }).focus).toBeUndefined();
    expect(parse({}).focus).toBeUndefined();
  });

  it('does not read symbol or tradeId: those keys stay owned by their existing logic', () => {
    const state = parse({ symbol: 'FPT', tradeId: 't1' }) as Record<string, unknown>;

    expect(Object.keys(state).filter(k => state[k] !== undefined)).toEqual([]);
  });

  it('rangeKey is the inverse of the parse table', () => {
    [1, 3, 6, 12, 36, 60].forEach(m => expect(RANGE_BY_KEY[rangeKey(m)!]).toBe(m));
    expect(rangeKey(2)).toBeNull();
  });

  it('build: writes range always, grp and focus only when set (null removes the key under merge)', () => {
    expect(buildTimelineQuery({ range: 6, group: 'xu-huong', focus: '2026-11-20' }))
      .toEqual({ range: '6T', grp: 'xu-huong', focus: '2026-11-20' });
    expect(buildTimelineQuery({ range: 12, group: null, focus: null }))
      .toEqual({ range: '1N', grp: null, focus: null });
  });

  it('round trip: what build writes, parse reads back', () => {
    const query = buildTimelineQuery({ range: 1, group: 'moc-gia', focus: '2026-01-05' }) as Record<string, string>;

    expect(parse(query)).toEqual({ range: 1, group: 'moc-gia', focus: '2026-01-05' });
  });

  it('cmp: chỉ "1" là bật so sánh với VN-Index; vắng hoặc giá trị khác thì không có ý kiến', () => {
    expect(parse({ cmp: '1' }).compare).toBeTrue();
    ['0', 'true', 'on', '', '2'].forEach(v => expect(parse({ cmp: v }).compare).withContext(v).toBeUndefined());
    expect(parse({}).compare).toBeUndefined();
    expect('compare' in parse({})).toBeFalse();
  });

  it('cmp: ghi "1" khi bật, null (xoá khoá) khi tắt, không đụng khoá cmp khi không nói gì', () => {
    expect(buildTimelineQuery({ range: 3, group: null, focus: null, compare: true })['cmp']).toBe('1');
    expect(buildTimelineQuery({ range: 3, group: null, focus: null, compare: false })['cmp']).toBeNull();
    expect('cmp' in buildTimelineQuery({ range: 3, group: null, focus: null })).toBeFalse();
  });

  it('cmp: ghi rồi đọc lại ra đúng trạng thái', () => {
    const query = buildTimelineQuery({ range: 3, group: 'xu-huong', focus: null, compare: true }) as Record<string, string>;
    expect(parse({ range: query['range'], grp: query['grp'], cmp: query['cmp'] })).toEqual({ range: 3, group: 'xu-huong', compare: true });
  });
});
