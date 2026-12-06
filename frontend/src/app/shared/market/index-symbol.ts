/** Mã chuẩn của VN-Index trong đường dẫn và lời gọi API (cùng chuỗi backend dùng: IndexBarScaling, GetVnIndexOverview). */
export const INDEX_SYMBOL = 'VNINDEX';

/** VN-Index là chỉ số, không phải thứ để giao dịch: trang xem mã dùng hàm này để ẩn nhật ký, hồ sơ, luận điểm, định giá, kịch bản. */
export function isIndexSymbol(symbol: string | null | undefined): boolean {
  const s = (symbol ?? '').trim().toUpperCase();
  return s === INDEX_SYMBOL || s === 'VN-INDEX';
}

/** Hiện ngay trên trang VN-Index: nguồn tin sự kiện (Vietstock) chỉ có theo mã cổ phiếu, nên mục sự kiện chỉ là những gì được ghi tay cho chỉ số. */
export const INDEX_EVENTS_NOTE =
  'Nguồn tin sự kiện (Vietstock) chỉ có theo mã cổ phiếu, chưa có cho chỉ số, nên không có nút cập nhật tin tức; ' +
  'các sự kiện hiện ở đây là những gì được ghi tay cho VN-Index (nút "+ Sự kiện").';
