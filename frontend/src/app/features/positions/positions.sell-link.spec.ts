import { sellLinkParams } from './positions.component';

describe('sellLinkParams — đường dẫn "Ghi nhận bán"', () => {
  const pos = (linkedPlan: any) => ({ symbol: 'VNM', portfolioId: 'p1', linkedPlan }) as any;

  it('kế hoạch Mua: KHÔNG truyền planId (trang tạo lệnh tự liệt kê các kế hoạch Mua đang giữ, kể cả kế hoạch Đã khớp)', () => {
    expect(sellLinkParams(pos({ id: 'a', direction: 'Buy' }))).toEqual({ symbol: 'VNM', portfolioId: 'p1', direction: 'Sell' });
  });

  it('không có kế hoạch gắn: chỉ mã + danh mục', () => {
    expect(sellLinkParams(pos(null))).toEqual({ symbol: 'VNM', portfolioId: 'p1', direction: 'Sell' });
  });

  it('kế hoạch BÁN: truyền planId + planDirection để gắn thẳng', () => {
    expect(sellLinkParams(pos({ id: 's', direction: 'Sell' }))).toEqual({ symbol: 'VNM', portfolioId: 'p1', direction: 'Sell', planId: 's', planDirection: 'Sell' });
  });
});
