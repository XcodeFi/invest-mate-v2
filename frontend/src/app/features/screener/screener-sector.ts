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
