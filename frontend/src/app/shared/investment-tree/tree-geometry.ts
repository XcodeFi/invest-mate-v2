import { InvestmentTreeDto, TreePeriod, TreeWeather } from '../../core/services/investment-tree.service';

export type LeafTone = 'green' | 'yellowGreen' | 'yellow' | 'neutral' | 'wilted';

export interface Seg { x1: number; y1: number; x2: number; y2: number; thick?: boolean }
export interface Dot { cx: number; cy: number; r: number }
export interface Pt { cx: number; cy: number }

export interface TreeOptions {
  /** 0 = gió giật, 1 = lặng (từ số ngày chưa đặt lệnh). */
  calm: number;
  period: TreePeriod;
  /** Người dùng đang có cảm xúc: tối trời một bậc, KHÔNG đụng kênh sự thật. */
  dim: boolean;
}

export interface TreeModel {
  scale: number;
  droopDeg: number;
  trunk: { x: number; yBase: number; yTop: number; wBase: number; wTop: number };
  branches: Seg[];
  leaves: Dot[];
  leafTone: LeafTone;
  leafDensity: number;
  wilted: boolean;
  rootStrands: number;
  thickRoots: number;
  roots: Seg[];
  sweet: Pt[];
  green: Pt[];
  fallen: Pt[];
  weather: TreeWeather;
  skyTop: string;
  skyBottom: string;
  swayDeg: number;
}

export const VIEW = { w: 600, h: 320, ground: 240, trunkX: 300 };

const SCALE_MIN = 0.55;
const SCALE_MAX = 1.6;
const DROOP_CAP = 25;
const CARE_DAYS = 14;
const MAX_SWEET = 12;
const MAX_FALLEN = 6;
const MAX_GREEN = 8;

const clamp = (n: number, lo: number, hi: number) => Math.min(hi, Math.max(lo, n));
const finite = (n: number | null | undefined): n is number => typeof n === 'number' && Number.isFinite(n);

function mix(a: string, b: string, t: number): string {
  const p = (h: string) => [1, 3, 5].map(i => parseInt(h.slice(i, i + 2), 16));
  const [ar, ag, ab] = p(a); const [br, bg, bb] = p(b);
  const c = (x: number, y: number) => Math.round(x + (y - x) * t).toString(16).padStart(2, '0');
  return '#' + c(ar, br) + c(ag, bg) + c(ab, bb);
}

const SKY: Record<TreeWeather, [string, string]> = {
  sunny: ['#7dd3fc', '#e0f2fe'],
  cloudy: ['#cbd5e1', '#f1f5f9'],
  storm: ['#475569', '#94a3b8'],
  none: ['#bfdbfe', '#eff6ff'],
};

function leafTone(dto: InvestmentTreeDto, wilted: boolean): LeafTone {
  if (wilted) return 'wilted';
  if (!finite(dto.discipline)) return 'neutral';
  if (dto.discipline >= 70) return 'green';
  if (dto.discipline >= 40) return 'yellowGreen';
  return 'yellow';
}

function sizeScale(dto: InvestmentTreeDto): number {
  if (dto.growthState === 'Seedling') return SCALE_MIN;
  if (dto.growthState === 'Young' || !finite(dto.twr12m) || dto.twr12mSuspect) return 1;
  return clamp(1 + dto.twr12m / 100, SCALE_MIN, SCALE_MAX);
}

/**
 * Số → hình. Hàm thuần: cùng DTO ra cùng hình, mỗi kênh thị giác chỉ đọc đúng một nhóm số
 * (kích thước ← TWR 12 tháng, cành rủ ← tháng này; số bất thường < −100% không vẽ gì, màu lá ← kỷ luật, mật độ ← ngày chăm...) và con số đó luôn được trang in ra.
 */
export function treeGeometry(dto: InvestmentTreeDto, opts: TreeOptions): TreeModel {
  const scale = sizeScale(dto);
  const droopDeg = finite(dto.mtdReturn) && !dto.mtdSuspect && dto.mtdReturn < 0 ? Math.min(DROOP_CAP, -dto.mtdReturn * 2.5) : 0;
  const wilted = dto.breachedSymbols.length > 0;
  const density = 0.35 + 0.65 * clamp(finite(dto.careDays) ? dto.careDays : 0, 0, CARE_DAYS) / CARE_DAYS;

  const { ground, trunkX } = VIEW;
  const h = 95 * scale;
  const yTop = ground - h;
  const trunk = { x: trunkX, yBase: ground, yTop, wBase: 16 * Math.sqrt(scale), wTop: 7 * Math.sqrt(scale) };

  // Cành
  const n = clamp(Math.round(finite(dto.branches) ? dto.branches : 0), 3, 12);
  const angleRad = ((40 - droopDeg * 2.6) * Math.PI) / 180;
  const branches: Seg[] = [];
  for (let i = 0; i < n; i++) {
    const side = i % 2 === 0 ? -1 : 1;
    const t = (i + 1) / (n + 1);
    const y1 = ground - h * (0.3 + 0.68 * t);
    const len = (48 + 42 * (1 - t)) * scale;
    branches.push({ x1: trunkX, y1, x2: trunkX + side * len * Math.cos(angleRad), y2: y1 - len * Math.sin(angleRad) });
  }

  // Lá: dày theo số ngày chăm
  const perBranch = 1 + Math.round(3 * density);
  const r = 11 * Math.sqrt(scale);
  const leaves: Dot[] = [];
  branches.forEach((b, i) => {
    for (let j = 0; j < perBranch; j++) {
      const f = perBranch === 1 ? 1 : 0.55 + 0.45 * (j / (perBranch - 1));
      const off = (j % 2 === 0 ? -1 : 1) * 5 * Math.sqrt(scale);
      leaves.push({ cx: b.x1 + (b.x2 - b.x1) * f, cy: b.y1 + (b.y2 - b.y1) * f + off, r });
    }
  });
  for (let k = 0; k < 3; k++) leaves.push({ cx: trunkX + (k - 1) * 14 * scale, cy: yTop - 6 * scale - (k === 1 ? 8 : 0), r: r * 1.25 });

  // Rễ
  const total = Math.max(0, dto.roots.lessons) + Math.max(0, dto.roots.reviews);
  const rootStrands = clamp(Math.round(Math.log2(1 + total)) * 2, 2, 12);
  const thickRoots = clamp(dto.roots.lossReviews, 0, rootStrands);
  const roots: Seg[] = [];
  for (let i = 0; i < rootStrands; i++) {
    const theta = (Math.PI * (0.12 + 0.76 * (rootStrands === 1 ? 0.5 : i / (rootStrands - 1))));
    const len = 38 + (i % 3) * 14;
    roots.push({ x1: trunkX, y1: ground, x2: trunkX + Math.cos(theta) * len * 1.6, y2: ground + Math.sin(theta) * len, thick: i < thickRoots });
  }

  // Trái
  const period = dto.periods[opts.period] ?? dto.periods.month;
  const onBranch = (idx: number, lift: number): Pt => {
    const b = branches[idx % branches.length];
    return { cx: b.x2 + (idx % 2 === 0 ? 3 : -3), cy: b.y2 + lift };
  };
  const sweet = Array.from({ length: Math.min(MAX_SWEET, Math.max(0, period.sweetCount)) }, (_, i) => onBranch(i, 7 + Math.floor(i / branches.length) * 9));
  const green = Array.from({ length: Math.min(MAX_GREEN, Math.max(0, dto.greenCount)) }, (_, i) => onBranch(i + 1, 16 + Math.floor(i / branches.length) * 9));
  const fallen = Array.from({ length: Math.min(MAX_FALLEN, Math.max(0, period.fallenCount)) }, (_, i) => ({
    cx: trunkX + (i % 2 === 0 ? -1 : 1) * (34 + Math.floor(i / 2) * 22), cy: ground - 4,
  }));

  // Trời
  const [top, bottom] = SKY[dto.weather] ?? SKY.none;
  const dimT = opts.dim ? 0.25 : 0;

  return {
    scale, droopDeg, trunk, branches, leaves, leafTone: leafTone(dto, wilted), leafDensity: density, wilted,
    rootStrands, thickRoots, roots, sweet, green, fallen,
    weather: dto.weather in SKY ? dto.weather : 'none',
    skyTop: mix(top, '#000000', dimT), skyBottom: mix(bottom, '#000000', dimT),
    swayDeg: (1 - clamp(opts.calm, 0, 1)) * 3,
  };
}
