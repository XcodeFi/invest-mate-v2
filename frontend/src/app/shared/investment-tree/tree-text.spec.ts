import { makeEmptyTreeDto, makeTreeDto } from './tree-test-data';
import { ariaSummary, careLine, fmtMoney, fmtPct, staleBadge, statusLine, SUSPECT_NOTE, weatherLine } from './tree-text';

describe('tree-text', () => {
  describe('fmtPct', () => {
    it('dấu phẩy thập phân kiểu Việt, dấu rõ ràng, một chữ số sau dấu phẩy', () => {
      expect(fmtPct(8)).toBe('+8,0%');
      expect(fmtPct(-8)).toBe('−8,0%');
      expect(fmtPct(12.46)).toBe('+12,5%');
      expect(fmtPct(0)).toBe('0,0%');
    });
    it('null/undefined/NaN in "—", không bao giờ "NaN%"', () => {
      expect(fmtPct(null)).toBe('—');
      expect(fmtPct(undefined)).toBe('—');
      expect(fmtPct(NaN)).toBe('—');
    });
  });

  it('fmtMoney: phân cách hàng nghìn kiểu Việt kèm dấu', () => {
    expect(fmtMoney(1500000)).toBe('+1.500.000 ₫');
    expect(fmtMoney(-250000)).toBe('−250.000 ₫');
    expect(fmtMoney(0)).toBe('0 ₫');
  });

  describe('statusLine', () => {
    it('Growing: in cả TWR 12 tháng, tháng này và VN-Index trong ngoặc', () => {
      const t = statusLine(makeTreeDto({ twr12m: 12.5, mtdReturn: -8, vnIndexMtd: -10 }));
      expect(t).toBe('12 tháng +12,5% · Tháng này −8,0% (VN-Index −10,0%)');
    });

    it('số tháng này bất thường: vẫn in số thật kèm ghi chú, không giấu', () => {
      const t = statusLine(makeTreeDto({ twr12m: 5, mtdReturn: -324.7, mtdSuspect: true, vnIndexMtd: null }));
      expect(t).toBe('12 tháng +5,0% · Tháng này −324,7% (bất thường — kiểm tra dữ liệu nạp/rút)');
      expect(SUSPECT_NOTE).toBe('(bất thường — kiểm tra dữ liệu nạp/rút)');
    });

    it('số 12 tháng bất thường: vẫn in số thật kèm ghi chú', () => {
      const t = statusLine(makeTreeDto({ twr12m: -150, twr12mSuspect: true, mtdReturn: 1, vnIndexMtd: null }));
      expect(t).toBe('12 tháng −150,0% (bất thường — kiểm tra dữ liệu nạp/rút) · Tháng này +1,0%');
    });

    it('chỉ cờ 12 tháng bật: ghi chú chỉ đứng cạnh số 12 tháng, số tháng này không bị gắn', () => {
      const t = statusLine(makeTreeDto({ twr12m: -150, twr12mSuspect: true, mtdReturn: -2, mtdSuspect: false, vnIndexMtd: null }));
      expect(t).toBe('12 tháng −150,0% (bất thường — kiểm tra dữ liệu nạp/rút) · Tháng này −2,0%');
      expect(t.split(SUSPECT_NOTE).length - 1).toBe(1);
    });

    it('chỉ cờ tháng này bật: ghi chú chỉ đứng cạnh số tháng này, số 12 tháng không bị gắn', () => {
      const t = statusLine(makeTreeDto({ twr12m: 8, twr12mSuspect: false, mtdReturn: -324.7, mtdSuspect: true, vnIndexMtd: null }));
      expect(t).toBe('12 tháng +8,0% · Tháng này −324,7% (bất thường — kiểm tra dữ liệu nạp/rút)');
      expect(t.split(SUSPECT_NOTE).length - 1).toBe(1);
    });

    it('cây non + tháng này bất thường: cũng kèm ghi chú', () => {
      expect(statusLine(makeTreeDto({ growthState: 'Young', mtdReturn: -200, mtdSuspect: true, vnIndexMtd: null })))
        .toContain('−200,0% (bất thường — kiểm tra dữ liệu nạp/rút)');
    });

    it('thiếu VN-Index thì bỏ ngoặc', () => {
      expect(statusLine(makeTreeDto({ twr12m: 5, mtdReturn: 2, vnIndexMtd: null }))).toBe('12 tháng +5,0% · Tháng này +2,0%');
    });

    it('tháng này chưa tính được: nói thẳng, không in số giả', () => {
      expect(statusLine(makeTreeDto({ mtdReturn: null }))).toContain('Chưa đủ dữ liệu tháng này');
    });

    it('Young và Seedling có câu riêng', () => {
      expect(statusLine(makeTreeDto({ growthState: 'Young', twr12m: null, mtdReturn: 1 }))).toContain('Cây non — chưa đủ 12 tháng dữ liệu');
      expect(statusLine(makeTreeDto({ growthState: 'Seedling', mtdReturn: null }))).toBe('Chưa có kết quả');
    });

    it('cắt lỗ bị bỏ qua: nêu mã VÀ vẫn in số tháng này (không giấu lỗ)', () => {
      const t = statusLine(makeTreeDto({ breachedSymbols: ['FPT', 'HPG'], mtdReturn: -8, vnIndexMtd: null }));
      expect(t).toContain('Cắt lỗ bị bỏ qua: FPT, HPG');
      expect(t).toContain('−8,0%');
    });

    it('TWR 12 tháng null khi Growing: không NaN/undefined', () => {
      const t = statusLine(makeTreeDto({ twr12m: null }));
      expect(t).not.toMatch(/NaN|undefined|null/);
    });
  });

  describe('weatherLine', () => {
    it('theo trạng thái thị trường', () => {
      expect(weatherLine(makeTreeDto({ weather: 'sunny' }))).toContain('nắng');
      expect(weatherLine(makeTreeDto({ weather: 'cloudy' }))).toContain('mây');
      expect(weatherLine(makeTreeDto({ weather: 'storm' }))).toContain('giông');
    });
    it('không có dữ liệu thị trường hoặc bị ẩn (cắt lỗ bị bỏ qua): không có dòng', () => {
      expect(weatherLine(makeTreeDto({ weather: 'none' }))).toBeNull();
      expect(weatherLine(makeTreeDto({ weather: 'sunny', weatherTextSuppressed: true }))).toBeNull();
    });
  });

  describe('staleBadge', () => {
    it('chỉ hiện khi cũ, kèm ngày dd/MM theo giờ Việt Nam', () => {
      expect(staleBadge(makeTreeDto({ isStale: true, latestSnapshotDate: '2026-11-30T00:00:00Z' }))).toBe('Dữ liệu cũ (30/11)');
      expect(staleBadge(makeTreeDto({ isStale: false }))).toBeNull();
      expect(staleBadge(makeTreeDto({ isStale: true, latestSnapshotDate: null }))).toBe('Dữ liệu cũ');
    });
  });

  it('careLine: "Tưới n/14 ngày"', () => {
    expect(careLine(makeTreeDto({ careDays: 9 }))).toBe('Tưới 9/14 ngày');
  });

  describe('ariaSummary', () => {
    it('tóm tắt trạng thái bằng lời, gồm cắt lỗ bị bỏ qua và dữ liệu cũ', () => {
      const s = ariaSummary(makeTreeDto({ breachedSymbols: ['HPG'], isStale: true, latestSnapshotDate: '2026-11-30T00:00:00Z' }));
      expect(s).toContain('Cây đầu tư');
      expect(s).toContain('Cắt lỗ bị bỏ qua: HPG');
      expect(s).toContain('Dữ liệu cũ');
    });
    it('DTO rỗng vẫn là câu hợp lệ', () => {
      expect(ariaSummary(makeEmptyTreeDto())).not.toMatch(/NaN|undefined|null/);
    });
  });
});
