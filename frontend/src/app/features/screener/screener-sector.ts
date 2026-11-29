/** Nhãn ngành "Tên ngành (mã)"; chưa có tên thì chỉ "(mã)"; không có mã thì dấu gạch. */
export function sectorLabel(code: string | null | undefined, name: string | null | undefined): string {
  const c = (code ?? '').trim();
  if (!c) return '—';
  const n = (name ?? '').trim();
  return n ? `${n} (${c})` : `(${c})`;
}

/** Chú thích khi mã ngành chưa có tên (chỉ hiện khi có mã mà thiếu tên). */
export function sectorTooltip(code: string | null | undefined, name: string | null | undefined): string | null {
  return (code ?? '').trim() && !(name ?? '').trim() ? 'chưa có tên ngành' : null;
}

/** Số theo kiểu Việt Nam (1.653,9) qua Intl: không phụ thuộc locale đăng ký của Angular. */
export function vnNumber(v: number, maxDigits = 1): string {
  return new Intl.NumberFormat('vi-VN', { maximumFractionDigits: maxDigits }).format(v);
}

export function signedPercent(v: number): string {
  return (v > 0 ? '+' : '') + vnNumber(v, 2) + '%';
}

/**
 * Dòng bổ sung ở ô ngành của một mã: trung vị RS3T của ngành so với mặt bằng toàn thị trường. Vắng bối cảnh (backend cũ) thì null;
 * ngành ít mã thì nói thẳng "ít mã, không kết luận" thay vì in một con số.
 */
export function sectorStrengthText(medianRs3m: number | null | undefined, n: number | null | undefined): string | null {
  if (n == null) return null;
  return medianRs3m != null ? `Trung vị ngành P${vnNumber(medianRs3m, 1)}` : `ít mã, không kết luận (${n} mã)`;
}

