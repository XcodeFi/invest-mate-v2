import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink } from '@angular/router';
import { catchError, of } from 'rxjs';
import { InvestmentTreeDto, InvestmentTreeService, PeriodFruit, TreePeriod } from '../../core/services/investment-tree.service';
import { TradeService } from '../../core/services/trade.service';
import { TreeSceneComponent } from '../../shared/investment-tree/tree-scene.component';
import { careLine, fmtMoney, fmtPct, staleBadge, statusLine, SUSPECT_NOTE, weatherLine } from '../../shared/investment-tree/tree-text';
import { TOUR_ANCHORS } from '../../shared/tour/tour-anchors';
import { TourButtonComponent } from '../../shared/tour/tour-button.component';

const CALM_CEILING_DAYS = 14;

/**
 * Trang Cây đầu tư: tranh lớn và các khối giải thích. Mỗi khối in con số chính xác điều khiển phần tương ứng của cây
 * và một câu nói điều gì quyết định nó. Không có lời khuyên mua bán; gợi ý chỉ trỏ tới màn hình có sẵn.
 */
@Component({
  selector: 'app-investment-tree',
  standalone: true,
  imports: [CommonModule, RouterLink, TreeSceneComponent, TourButtonComponent],
  template: `
    <div class="min-h-screen bg-gray-50">
      <div class="bg-white shadow-sm border-b border-gray-200">
        <div class="max-w-5xl mx-auto px-4 sm:px-6 lg:px-8 py-6">
          <h1 class="text-2xl sm:text-3xl font-bold text-gray-900">🌳 Cây đầu tư</h1>
          <p class="text-gray-500 text-sm mt-1">Của cải lớn lên như cây: chậm, đều, không thể giục. Mỗi phần của cây là một con số thật bên dưới.</p>
          <div class="mt-2"><app-tour-button tourId="investment-tree"></app-tour-button></div>
        </div>
      </div>

      <div class="max-w-5xl mx-auto px-4 sm:px-6 lg:px-8 py-6 space-y-6">
        <div *ngIf="failed" class="bg-white rounded-xl border border-gray-200 p-6 text-center" data-test="tree-error">
          <p class="text-gray-700">Chưa tải được cây đầu tư.</p>
          <button type="button" (click)="load()" data-test="tree-retry"
                  class="mt-3 px-4 py-2 rounded-lg border border-gray-300 text-sm font-medium text-gray-700 hover:bg-gray-100 min-h-[44px]">Thử lại</button>
        </div>

        <div *ngIf="!tree && !failed" class="text-center py-16 text-gray-400">Đang tải...</div>

        <ng-container *ngIf="tree">
          <div class="bg-white rounded-xl shadow-sm border border-gray-200 overflow-hidden">
            <div [attr.data-tour]="TOUR_ANCHORS.investmentTree.scene">
              <app-tree-scene [dto]="tree" [calm]="calm" [period]="period"></app-tree-scene>
            </div>
            <div class="px-4 sm:px-6 py-4 text-center">
              <p class="text-base font-semibold text-gray-900" data-test="tree-status">{{ status }}</p>
              <p *ngIf="stale" class="mt-1 text-xs text-amber-600" data-test="tree-stale">{{ stale }}</p>
            </div>
          </div>

          <div class="grid grid-cols-1 md:grid-cols-2 gap-4" [attr.data-tour]="TOUR_ANCHORS.investmentTree.panels">
            <section class="bg-white rounded-xl border border-gray-200 p-5" data-test="panel-stem">
              <h2 class="font-semibold text-gray-900 mb-2">🪵 Thân và tán — kết quả</h2>
              <ul class="text-sm text-gray-700 space-y-1">
                <li *ngIf="tree.growthState === 'Growing'">Lợi suất 12 tháng (đã loại nạp/rút): <b>{{ pct(tree.twr12m) }}</b><span *ngIf="tree.twr12mSuspect" class="text-amber-600" data-test="twr-suspect">&ngsp;{{ suspectNote }}</span></li>
                <li *ngIf="tree.growthState === 'Young'">Cây non — chưa đủ 12 tháng dữ liệu, nên chưa tính kích thước.</li>
                <li *ngIf="tree.growthState === 'Seedling'">Chưa có kết quả: chưa có lệnh nào.</li>
                <li>Tháng này: <b>{{ tree.mtdReturn === null ? 'chưa đủ dữ liệu tháng này' : pct(tree.mtdReturn) }}</b><span *ngIf="tree.mtdSuspect" class="text-amber-600" data-test="mtd-suspect">&ngsp;{{ suspectNote }}</span><span *ngIf="tree.vnIndexMtd !== null"> (VN-Index {{ pct(tree.vnIndexMtd) }})</span></li>
              </ul>
              <p class="mt-2 text-xs text-gray-500">Thân to theo lợi suất 12 tháng tròn đến cuối tháng trước. Nạp thêm tiền không làm cây lớn. Cành rủ xuống khi tháng này âm.</p>
            </section>

            <section class="bg-white rounded-xl border border-gray-200 p-5" data-test="panel-roots">
              <h2 class="font-semibold text-gray-900 mb-2">🌱 Rễ — hiểu biết</h2>
              <ul class="text-sm text-gray-700 space-y-1">
                <li>Bài học đã học: <b>{{ tree.roots.lessons }}</b></li>
                <li>Review kế hoạch: <b>{{ tree.roots.reviews }}</b></li>
                <li>Thất bại đã học (review lỗ): <b>{{ tree.roots.lossReviews }}</b></li>
              </ul>
              <p class="mt-2 text-xs text-gray-500">Rễ nhiều và sâu khi học và review đều. Review một lệnh lỗ làm một rễ dày hơn.</p>
            </section>

            <section class="bg-white rounded-xl border border-gray-200 p-5" data-test="panel-branches">
              <h2 class="font-semibold text-gray-900 mb-2">🌿 Cành — quyết định</h2>
              <p class="text-sm text-gray-700"><b>{{ tree.branches }} kế hoạch</b> đã thực hiện trong 12 tháng qua.</p>
              <p class="mt-2 text-xs text-gray-500">Mỗi kế hoạch đã thực hiện là một cành. Tranh vẽ tối đa 12 cành, con số thật luôn in ở đây.</p>
            </section>

            <section class="bg-white rounded-xl border border-gray-200 p-5" data-test="panel-leaves">
              <h2 class="font-semibold text-gray-900 mb-2">🍃 Lá — chăm sóc và kỷ luật</h2>
              <ul class="text-sm text-gray-700 space-y-1">
                <li *ngIf="tree.discipline !== null; else noDiscipline">Điểm kỷ luật: <b>{{ tree.discipline }}</b> (90 ngày)</li>
                <ng-template #noDiscipline><li>Điểm kỷ luật: chưa đủ dữ liệu kỷ luật</li></ng-template>
                <li><b>{{ care }}</b></li>
              </ul>
              <p class="mt-2 text-xs text-gray-500">Màu lá theo điểm kỷ luật, độ rậm theo số ngày hoàn thành thói quen trong 14 ngày gần nhất. Bỏ qua cắt lỗ thì lá héo nâu.</p>
            </section>

            <section class="bg-white rounded-xl border border-gray-200 p-5 md:col-span-2" data-test="panel-fruit" [attr.data-tour]="TOUR_ANCHORS.investmentTree.fruit">
              <div class="flex flex-wrap items-center justify-between gap-2 mb-2">
                <h2 class="font-semibold text-gray-900">🍎 Quả — kết quả đã chốt</h2>
                <div class="flex gap-1" role="group" aria-label="Chọn kỳ">
                  <button *ngFor="let p of periods" type="button" (click)="period = p.key" [attr.data-test]="'period-' + p.key"
                          [attr.aria-pressed]="period === p.key"
                          [class.bg-blue-600]="period === p.key" [class.text-white]="period === p.key"
                          [class.bg-white]="period !== p.key" [class.text-gray-700]="period !== p.key"
                          class="px-3 py-1.5 rounded-lg border border-gray-300 text-sm font-medium min-h-[44px]">{{ p.label }}</button>
                </div>
              </div>
              <ul class="text-sm text-gray-700 space-y-1">
                <li>Trái ngọt: <b>{{ fruit.sweetCount }} lệnh bán lãi ({{ money(fruit.sweetSum) }})</b></li>
                <li>Trái rụng: <b>{{ fruit.fallenCount }} lệnh bán lỗ ({{ money(fruit.fallenSum) }})</b></li>
                <li data-test="fruit-green">Trái xanh: <b>{{ tree.greenCount }} vị thế đang lãi</b></li>
                <li data-test="fruit-unrealized">Chưa chốt (tất cả vị thế): <b>{{ money(tree.unrealizedSum) }}</b></li>
              </ul>
              <p class="mt-2 text-xs text-gray-500">Trái ngọt và trái rụng là các lệnh bán đã chốt (đã trừ phí và thuế, không gồm cổ tức). Trái xanh chưa chốt nên có thể đổi. Tranh vẽ tối đa 12 trái ngọt, 6 trái rụng, 8 trái xanh.</p>
            </section>

            <section class="bg-white rounded-xl border border-gray-200 p-5" data-test="panel-weather">
              <h2 class="font-semibold text-gray-900 mb-2">⛅ Thời tiết — thị trường</h2>
              <p *ngIf="tree.breachedSymbols.length > 0" class="text-sm text-gray-700">Không có cớ thời tiết khi cắt lỗ bị bỏ qua: <b>{{ tree.breachedSymbols.join(', ') }}</b>.</p>
              <p *ngIf="tree.breachedSymbols.length === 0 && weather" class="text-sm text-gray-700">{{ weather }}</p>
              <p *ngIf="tree.breachedSymbols.length === 0 && !weather" class="text-sm text-gray-700">Chưa có dữ liệu VN-Index.</p>
              <p class="mt-2 text-xs text-gray-500">Bầu trời theo xu hướng VN-Index. Thời tiết chỉ là bối cảnh, không giải thích cho kết quả của bạn.</p>
            </section>

            <section class="bg-white rounded-xl border border-gray-200 p-5" data-test="panel-suggestion" [attr.data-tour]="TOUR_ANCHORS.investmentTree.suggestion">
              <h2 class="font-semibold text-gray-900 mb-2">🧭 Gợi ý việc tiếp theo</h2>
              <p class="text-sm">
                <a *ngIf="tree.suggestion.route; else plain" [routerLink]="tree.suggestion.route" data-test="tree-suggestion"
                   class="text-blue-600 hover:text-blue-700 underline underline-offset-2">→ {{ tree.suggestion.text }}</a>
                <ng-template #plain><span class="text-gray-700" data-test="tree-suggestion">{{ tree.suggestion.text }}</span></ng-template>
              </p>
              <p class="mt-2 text-xs text-gray-500">Chỉ một việc, theo thứ tự ưu tiên cố định. Đây không phải khuyến nghị mua bán.</p>
            </section>
          </div>
        </ng-container>
      </div>
    </div>
  `,
})
export class InvestmentTreeComponent implements OnInit {
  readonly TOUR_ANCHORS = TOUR_ANCHORS;
  readonly periods: { key: TreePeriod; label: string }[] = [
    { key: 'month', label: 'Tháng' }, { key: 'quarter', label: 'Quý' }, { key: 'year', label: 'Năm' },
  ];

  tree: InvestmentTreeDto | null = null;
  failed = false;
  period: TreePeriod = 'month';
  calm = 1;

  constructor(private treeService: InvestmentTreeService, private tradeService: TradeService) {}

  ngOnInit(): void {
    this.load();
    this.tradeService.getLastActivity()
      .pipe(catchError(() => of({ lastTradeDate: null, daysSince: null })))
      .subscribe(a => { this.calm = a.daysSince === null ? 1 : Math.min(a.daysSince, CALM_CEILING_DAYS) / CALM_CEILING_DAYS; });
  }

  load(): void {
    this.failed = false;
    this.treeService.getTree().subscribe({
      next: t => { this.tree = t; },
      error: () => { this.tree = null; this.failed = true; }
    });
  }

  get status(): string { return this.tree ? statusLine(this.tree) : ''; }
  get stale(): string | null { return this.tree ? staleBadge(this.tree) : null; }
  get weather(): string | null { return this.tree ? weatherLine(this.tree) : null; }
  get care(): string { return this.tree ? careLine(this.tree) : ''; }
  get fruit(): PeriodFruit { return this.tree!.periods[this.period]; }

  pct(n: number | null): string { return fmtPct(n); }
  readonly suspectNote = SUSPECT_NOTE;
  money(n: number | null): string { return fmtMoney(n); }
}
