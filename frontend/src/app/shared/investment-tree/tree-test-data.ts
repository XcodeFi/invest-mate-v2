import { InvestmentTreeDto } from '../../core/services/investment-tree.service';

const noFruit = { sweetCount: 0, sweetSum: 0, fallenCount: 0, fallenSum: 0 };

/** DTO mẫu cho spec: cây trưởng thành, không có gì bất thường. Ghi đè từng trường theo ca. */
export function makeTreeDto(over: Partial<InvestmentTreeDto> = {}): InvestmentTreeDto {
  return {
    growthState: 'Growing', isStale: false, latestSnapshotDate: '2026-12-05T00:00:00Z', firstSnapshotDate: '2025-01-10T00:00:00Z',
    twr12m: 10, twr12mSuspect: false, mtdReturn: 1, mtdSuspect: false, vnIndexMtd: 0.5, weather: 'sunny', weatherTextSuppressed: false,
    discipline: 80, careDays: 14, breachedSymbols: [], branches: 6,
    roots: { lessons: 3, reviews: 3, lossReviews: 1 },
    periods: { month: { ...noFruit }, quarter: { ...noFruit }, year: { ...noFruit } },
    greenCount: 0, unrealizedSum: 0,
    suggestion: { code: 'steady', text: 'Cây đang ổn — cứ chăm đều', route: null },
    generatedAt: '2026-12-06T10:00:00Z',
    ...over,
  };
}

/** Mọi kênh nguồn lỗi: số null, đếm 0. */
export function makeEmptyTreeDto(): InvestmentTreeDto {
  return makeTreeDto({
    twr12m: null, mtdReturn: null, vnIndexMtd: null, weather: 'none', discipline: null, careDays: 0,
    latestSnapshotDate: null, firstSnapshotDate: null, branches: 0,
    roots: { lessons: 0, reviews: 0, lossReviews: 0 },
  });
}
