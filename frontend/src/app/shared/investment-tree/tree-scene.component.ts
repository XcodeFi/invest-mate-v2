import { Component, Input, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { InvestmentTreeDto, TreePeriod } from '../../core/services/investment-tree.service';
import { LeafTone, TreeModel, VIEW, treeGeometry } from './tree-geometry';
import { ariaSummary } from './tree-text';
import { treePalette } from './tree-palette';
import { ThemeService } from '../../core/services/theme.service';

/** Mỗi cảnh một id gradient: hai cảnh trên cùng trang (thẻ trang chủ + trang Cây) không giẫm lên nhau. */
let nextSceneId = 0;

const LEAF: Record<LeafTone, string> = {
  green: '#22c55e', yellowGreen: '#a3b82a', yellow: '#facc15', neutral: '#4ade80', wilted: '#92400e',
};

/**
 * Cây đầu tư. Thuần trình bày: nhận DTO của máy chủ, hình do hàm thuần `treeGeometry` quyết định.
 * Chuyển động chỉ bằng CSS (gió lắc tán, mây trôi, mưa rơi) và tắt khi người dùng chọn giảm chuyển động.
 * Mọi kênh thị giác đều có con số in cạnh nó ở nơi dùng component (thẻ trang chủ, trang Cây đầu tư).
 */
@Component({
  selector: 'app-tree-scene',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="tree-scene" *ngIf="model as m" [style.--sway]="m.swayDeg + 'deg'" data-test="tree-scene">
      <svg [attr.viewBox]="'0 0 ' + view.w + ' ' + view.h" [attr.preserveAspectRatio]="compact ? 'xMidYMid meet' : 'xMidYMid slice'"
           class="w-full" [ngClass]="compact ? 'h-40 sm:h-48' : 'h-64 sm:h-80'"
           role="img" [attr.aria-label]="aria">
        <defs>
          <linearGradient [attr.id]="skyId" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" [attr.stop-color]="pal.sky(m.skyTop)"/>
            <stop offset="100%" [attr.stop-color]="pal.sky(m.skyBottom)"/>
          </linearGradient>
        </defs>

        <rect [attr.x]="-edge" y="0" [attr.width]="view.w + 2 * edge" [attr.height]="view.ground" [attr.fill]="'url(#' + skyId + ')'" data-test="tree-sky"/>
        <circle *ngIf="m.weather === 'sunny' || m.weather === 'none'" cx="500" cy="48" r="20" [attr.fill]="pal.sun" [attr.opacity]="m.weather === 'sunny' ? 1 : 0.55"/>
        <g *ngIf="m.weather === 'cloudy' || m.weather === 'storm'" class="clouds" [attr.fill]="m.weather === 'storm' ? pal.stormCloud : pal.cloud" opacity="0.9">
          <ellipse cx="130" cy="52" rx="46" ry="15"/><ellipse cx="160" cy="44" rx="30" ry="14"/>
          <ellipse cx="440" cy="64" rx="52" ry="16"/><ellipse cx="472" cy="55" rx="32" ry="14"/>
        </g>
        <g *ngIf="m.weather === 'storm'" class="rain" stroke="#93c5fd" stroke-width="1.6" stroke-linecap="round" opacity="0.7">
          <line *ngFor="let x of rainX" [attr.x1]="x" y1="76" [attr.x2]="x - 4" y2="92"/>
        </g>

        <!-- Đất: lát cắt có thấy rễ -->
        <rect [attr.x]="-edge" [attr.y]="view.ground" [attr.width]="view.w + 2 * edge" [attr.height]="view.h - view.ground" [attr.fill]="pal.ground" data-test="tree-ground"/>
        <rect [attr.x]="-edge" [attr.y]="view.ground" [attr.width]="view.w + 2 * edge" height="5" [attr.fill]="pal.grass"/>
        <g stroke="#d6a45c" stroke-linecap="round" fill="none">
          <line *ngFor="let r of m.roots" [attr.x1]="r.x1" [attr.y1]="r.y1" [attr.x2]="r.x2" [attr.y2]="r.y2"
                [attr.stroke-width]="r.thick ? 5 : 2.2" [attr.opacity]="r.thick ? 1 : 0.8" [attr.data-thick]="r.thick ? '1' : null"/>
        </g>

        <g class="canopy">
          <line [attr.x1]="m.trunk.x" [attr.y1]="m.trunk.yBase" [attr.x2]="m.trunk.x" [attr.y2]="m.trunk.yTop"
                stroke="#6b4423" [attr.stroke-width]="(m.trunk.wBase + m.trunk.wTop) / 2" stroke-linecap="round" data-test="tree-trunk"/>
          <g stroke="#6b4423" stroke-linecap="round" [attr.stroke-width]="3 * m.scale">
            <line *ngFor="let b of m.branches" class="tree-branch" [attr.x1]="b.x1" [attr.y1]="b.y1" [attr.x2]="b.x2" [attr.y2]="b.y2"/>
          </g>
          <g [attr.fill]="leafFill(m)" [attr.opacity]="0.55 + 0.45 * m.leafDensity">
            <circle *ngFor="let l of m.leaves" class="tree-leaf" [attr.cx]="l.cx" [attr.cy]="l.cy" [attr.r]="l.r"/>
          </g>
          <circle *ngFor="let f of m.green" class="tree-green-fruit" [attr.cx]="f.cx" [attr.cy]="f.cy" r="4" fill="#16a34a" stroke="#ffffff" stroke-width="1"/>
          <circle *ngFor="let f of m.sweet" class="tree-sweet-fruit" [attr.cx]="f.cx" [attr.cy]="f.cy" r="5.5" fill="#f97316" stroke="#ffffff" stroke-width="1"/>
        </g>

        <circle *ngFor="let f of m.fallen" class="tree-fallen-fruit" [attr.cx]="f.cx" [attr.cy]="f.cy" r="5" fill="#9a3412" stroke="#ffffff" stroke-width="1"/>
      </svg>
    </div>
  `,
  styles: [`
    .tree-scene { display: block; overflow: hidden; border-radius: 0.75rem 0.75rem 0 0; }
    .canopy { transform-origin: 300px 240px; animation: tree-sway 6s ease-in-out infinite; }
    .clouds { animation: cloud-drift 40s ease-in-out infinite alternate; }
    .rain line { animation: rain-fall 0.9s linear infinite; }
    @keyframes tree-sway {
      0%, 100% { transform: rotate(calc(var(--sway) * -1)); }
      50%      { transform: rotate(var(--sway)); }
    }
    @keyframes cloud-drift { from { transform: translateX(-12px); } to { transform: translateX(12px); } }
    @keyframes rain-fall { from { transform: translateY(0); opacity: 0.8; } to { transform: translateY(26px); opacity: 0; } }
    @media (prefers-reduced-motion: reduce) {
      .canopy, .clouds, .rain line { animation: none; }
    }
  `]
})
export class TreeSceneComponent {
  private readonly themeService = inject(ThemeService);
  readonly skyId = `tree-sky-${nextSceneId++}`;
  /** Bảng màu theo chế độ giao diện hiện tại (đọc signal nên đổi chế độ là vẽ lại). */
  get pal() { return treePalette(this.themeService.theme() === 'dark'); }
  readonly view = VIEW;
  /** Trời và đất kéo dài ra hai bên: khi khung rộng hơn tỉ lệ 600x320 (meet), phần thừa vẫn có màu cảnh, không hở. */
  readonly edge = 2000;
  readonly rainX = [90, 140, 200, 250, 360, 420, 480, 540];

  model: TreeModel | null = null;
  aria = '';

  private _dto: InvestmentTreeDto | null = null;
  private _calm = 1;
  private _dim = false;
  private _period: TreePeriod = 'month';

  @Input() compact = false;

  @Input() set dto(v: InvestmentTreeDto | null) { this._dto = v; this.rebuild(); }
  @Input() set calm(v: number) { this._calm = v; this.rebuild(); }
  @Input() set dim(v: boolean) { this._dim = v; this.rebuild(); }
  @Input() set period(v: TreePeriod) { this._period = v; this.rebuild(); }

  leafFill(m: TreeModel): string { return LEAF[m.leafTone]; }

  private rebuild(): void {
    if (!this._dto) { this.model = null; this.aria = ''; return; }
    this.model = treeGeometry(this._dto, { calm: this._calm, period: this._period, dim: this._dim });
    this.aria = ariaSummary(this._dto);
  }
}
