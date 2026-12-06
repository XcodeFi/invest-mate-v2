import { Component, EventEmitter, Input, OnChanges, OnInit, Output, SimpleChanges } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RiskProfile, RiskService, SetRiskProfileRequest } from '../../../core/services/risk.service';
import { RiskProfileTemplate, TemplateService } from '../../../core/services/template.service';
import { NotificationService } from '../../../core/services/notification.service';

export interface RiskProfileFormModel {
  maxPositionSizePercent: number;
  maxSectorExposurePercent: number;
  maxPortfolioRiskPercent: number;
  maxDrawdownAlertPercent: number;
  defaultRiskRewardRatio: number;
  maxDailyTrades: number | null;
  dailyLossLimitPercent: number | null;
}

/** Hồ sơ rủi ro: MỘT form đủ 7 trường mà SetRiskProfileCommand hỗ trợ, kèm mẫu cấu hình. Ô giới hạn tuỳ chọn để trống = giữ nguyên (xoá giới hạn là việc của đợt sau). */
@Component({
  selector: 'app-risk-profile-form',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <div data-testid="risk-profile-form">
      <h2 class="text-lg font-semibold mb-1">Hồ sơ rủi ro</h2>
      <p class="text-sm text-gray-500 mb-4">Đặt quy tắc quản lý rủi ro cứng — Kế hoạch giao dịch sẽ cảnh báo khi vi phạm. Ô giới hạn để trống nghĩa là giữ nguyên giá trị đang có.</p>

      <!-- Risk Profile Template Picker -->
      <div class="mb-6">
        <p class="text-sm text-gray-600 mb-3">Chọn mẫu cấu hình phù hợp với phong cách đầu tư:</p>
        <div class="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
          <div *ngFor="let tpl of riskTemplates"
            (click)="applyRiskTemplate(tpl)"
            class="cursor-pointer border-2 rounded-lg p-4 transition-all hover:shadow-md"
            [class.border-blue-500]="selectedRiskTemplateId === tpl.id"
            [class.bg-blue-50]="selectedRiskTemplateId === tpl.id"
            [class.border-gray-200]="selectedRiskTemplateId !== tpl.id">
            <div class="flex items-center gap-2 mb-2">
              <span class="text-lg">{{ getRiskIcon(tpl.sortOrder) }}</span>
              <h4 class="font-semibold text-gray-800">{{ tpl.name }}</h4>
            </div>
            <p class="text-xs text-gray-500 mb-3 line-clamp-2">{{ tpl.description }}</p>
            <div class="space-y-1 text-xs">
              <div class="flex justify-between">
                <span class="text-gray-500">Vị thế tối đa:</span>
                <span class="font-medium">{{ tpl.maxPositionSizePercent }}%</span>
              </div>
              <div class="flex justify-between">
                <span class="text-gray-500">Ngành tối đa:</span>
                <span class="font-medium">{{ tpl.maxSectorExposurePercent }}%</span>
              </div>
              <div class="flex justify-between">
                <span class="text-gray-500">R:R:</span>
                <span class="font-medium">{{ tpl.defaultRiskRewardRatio }}:1</span>
              </div>
              <div class="flex justify-between">
                <span class="text-gray-500">Rủi ro DM:</span>
                <span class="font-medium">{{ tpl.maxPortfolioRiskPercent }}%</span>
              </div>
            </div>
            <div class="mt-3 flex flex-wrap gap-1">
              <span *ngFor="let tag of tpl.suitableFor"
                class="px-2 py-0.5 bg-gray-100 text-gray-600 rounded text-[10px]">{{ tag }}</span>
            </div>
          </div>
        </div>

        <!-- Suggestion box -->
        <div *ngIf="selectedRiskTemplate" class="mt-4 bg-amber-50 border border-amber-200 rounded-lg p-4">
          <div class="flex items-start gap-2">
            <span class="text-amber-500 mt-0.5">&#9432;</span>
            <div>
              <h4 class="text-sm font-semibold text-amber-800">{{ selectedRiskTemplate.name }} - Gợi ý</h4>
              <p class="text-sm text-amber-700 mt-1">{{ selectedRiskTemplate.suggestion }}</p>
            </div>
          </div>
        </div>
      </div>

      <div class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-4 gap-4">
        <div>
          <label class="block text-sm font-medium text-gray-700 mb-1" for="rp-pos">Max vị thế (%)</label>
          <input id="rp-pos" [(ngModel)]="form.maxPositionSizePercent" type="number" step="1" min="1" max="100"
            class="w-full px-3 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-blue-500">
          <div class="text-xs text-gray-400 mt-1">Tỷ trọng tối đa 1 CP</div>
        </div>
        <div>
          <label class="block text-sm font-medium text-gray-700 mb-1" for="rp-sector">Max ngành (%)</label>
          <input id="rp-sector" [(ngModel)]="form.maxSectorExposurePercent" type="number" step="1" min="1" max="100"
            class="w-full px-3 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-blue-500">
          <div class="text-xs text-gray-400 mt-1">Phơi nhiễm tối đa 1 ngành</div>
        </div>
        <div>
          <label class="block text-sm font-medium text-gray-700 mb-1" for="rp-risk">Max rủi ro/lệnh (%)</label>
          <input id="rp-risk" [(ngModel)]="form.maxPortfolioRiskPercent" type="number" step="0.5" min="0.5" max="10"
            class="w-full px-3 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-blue-500">
          <div class="text-xs text-gray-400 mt-1">% vốn rủi ro mỗi lệnh</div>
        </div>
        <div>
          <label class="block text-sm font-medium text-gray-700 mb-1" for="rp-dd">Cảnh báo sụt giảm tối đa (%)</label>
          <input id="rp-dd" [(ngModel)]="form.maxDrawdownAlertPercent" type="number" step="1" min="5" max="50"
            class="w-full px-3 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-blue-500">
          <div class="text-xs text-gray-400 mt-1">Ngưỡng cảnh báo sụt giảm</div>
        </div>
        <div>
          <label class="block text-sm font-medium text-gray-700 mb-1" for="rp-rr">R:R tối thiểu</label>
          <input id="rp-rr" [(ngModel)]="form.defaultRiskRewardRatio" type="number" step="0.5" min="1" max="10"
            class="w-full px-3 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-blue-500">
          <div class="text-xs text-gray-400 mt-1">Tỷ lệ Risk/Reward tối thiểu</div>
        </div>
        <div>
          <label class="block text-sm font-medium text-gray-700 mb-1" for="rp-trades">Số lệnh tối đa/ngày</label>
          <input id="rp-trades" type="number" [(ngModel)]="form.maxDailyTrades" placeholder="Không giới hạn"
            class="w-full px-3 py-2 border border-gray-300 rounded-lg text-sm focus:ring-2 focus:ring-blue-500">
        </div>
        <div>
          <label class="block text-sm font-medium text-gray-700 mb-1" for="rp-loss">Giới hạn lỗ/ngày (%)</label>
          <input id="rp-loss" type="number" [(ngModel)]="form.dailyLossLimitPercent" placeholder="Không giới hạn" step="0.5"
            class="w-full px-3 py-2 border border-gray-300 rounded-lg text-sm focus:ring-2 focus:ring-blue-500">
        </div>
      </div>

      <div class="mt-4 flex items-center gap-3">
        <button data-testid="risk-profile-save" (click)="save()" [disabled]="saving"
          class="px-6 py-2 bg-blue-600 hover:bg-blue-700 text-white rounded-lg text-sm font-medium transition-colors disabled:opacity-50">
          {{ saving ? 'Đang lưu...' : 'Lưu hồ sơ rủi ro' }}
        </button>
        <span *ngIf="saved" class="text-sm text-green-600 font-medium">Đã lưu thành công!</span>
      </div>
    </div>
  `
})
export class RiskProfileFormComponent implements OnInit, OnChanges {
  @Input() portfolioId = '';
  @Input() riskProfile: RiskProfile | null = null;
  /** Đã lưu: trang cha tải lại dữ liệu. */
  @Output() profileSaved = new EventEmitter<void>();

  form: RiskProfileFormModel = this.defaults();
  saving = false;
  saved = false;
  riskTemplates: RiskProfileTemplate[] = [];
  selectedRiskTemplateId = '';
  selectedRiskTemplate: RiskProfileTemplate | null = null;

  constructor(
    private riskService: RiskService,
    private templateService: TemplateService,
    private notification: NotificationService
  ) {}

  ngOnInit(): void {
    this.templateService.getRiskProfileTemplates().subscribe({
      next: templates => this.riskTemplates = templates,
      error: () => {}
    });
  }

  ngOnChanges(changes: SimpleChanges): void {
    const change = changes['riskProfile'];
    const portfolioChanged = !!changes['portfolioId'] && !changes['portfolioId'].firstChange;
    if (!change) return;
    // Hồ sơ mới cùng danh mục (vd. sau khi sửa SL, trang cha làm mới im lặng): nếu người dùng đang gõ dở thì giữ ô của họ,
    // chỉ nhận bản mới khi form chưa bị sửa so với bản cũ. Đổi danh mục thì luôn reset (không mang ô của danh mục cũ sang).
    const untouched = JSON.stringify(this.form) === JSON.stringify(this.fromProfile(change.previousValue ?? null));
    if (change.firstChange || portfolioChanged || untouched) this.form = this.fromProfile(this.riskProfile);
  }

  applyRiskTemplate(tpl: RiskProfileTemplate): void {
    this.selectedRiskTemplateId = tpl.id;
    this.selectedRiskTemplate = tpl;
    this.form = {
      ...this.form,
      maxPositionSizePercent: tpl.maxPositionSizePercent,
      maxSectorExposurePercent: tpl.maxSectorExposurePercent,
      maxDrawdownAlertPercent: tpl.maxDrawdownAlertPercent,
      defaultRiskRewardRatio: tpl.defaultRiskRewardRatio,
      maxPortfolioRiskPercent: tpl.maxPortfolioRiskPercent
    };
  }

  getRiskIcon(sortOrder: number): string {
    const icons: Record<number, string> = { 1: '\u{1F6E1}', 2: '\u{2696}', 3: '\u{1F680}', 4: '\u{1F525}' };
    return icons[sortOrder] || '\u{1F4CA}';
  }

  /** Gửi đủ 7 trường; hai giới hạn tuỳ chọn để trống thì không gửi (backend giữ nguyên). */
  buildRequest(): SetRiskProfileRequest {
    return {
      maxPositionSizePercent: this.form.maxPositionSizePercent,
      maxSectorExposurePercent: this.form.maxSectorExposurePercent,
      maxPortfolioRiskPercent: this.form.maxPortfolioRiskPercent,
      maxDrawdownAlertPercent: this.form.maxDrawdownAlertPercent,
      defaultRiskRewardRatio: this.form.defaultRiskRewardRatio,
      maxDailyTrades: this.form.maxDailyTrades ?? undefined,
      dailyLossLimitPercent: this.form.dailyLossLimitPercent ?? undefined,
      // Form luôn nạp giá trị hiện có, nên ô trống = người dùng muốn "không giới hạn".
      // Chỉ có khoá khi xoá: body người dùng có giá trị giữ nguyên hình bảy trường.
      ...(this.form.maxDailyTrades == null ? { clearMaxDailyTrades: true } : {}),
      ...(this.form.dailyLossLimitPercent == null ? { clearDailyLossLimit: true } : {})
    };
  }

  save(): void {
    if (!this.portfolioId) return;
    this.saving = true;
    this.saved = false;
    this.riskService.setRiskProfile(this.portfolioId, this.buildRequest()).subscribe({
      next: () => {
        this.saving = false;
        this.saved = true;
        this.notification.success('Thành công', 'Đã lưu hồ sơ rủi ro');
        this.profileSaved.emit();
        setTimeout(() => this.saved = false, 3000);
      },
      error: () => {
        this.saving = false;
        this.notification.error('Lỗi', 'Không thể lưu hồ sơ rủi ro');
      }
    });
  }

  private fromProfile(p: RiskProfile | null): RiskProfileFormModel {
    if (!p) return this.defaults();
    return {
      maxPositionSizePercent: p.maxPositionSizePercent,
      maxSectorExposurePercent: p.maxSectorExposurePercent,
      maxPortfolioRiskPercent: p.maxPortfolioRiskPercent,
      maxDrawdownAlertPercent: p.maxDrawdownAlertPercent,
      defaultRiskRewardRatio: p.defaultRiskRewardRatio,
      maxDailyTrades: p.maxDailyTrades ?? null,
      dailyLossLimitPercent: p.dailyLossLimitPercent ?? null
    };
  }

  private defaults(): RiskProfileFormModel {
    return {
      maxPositionSizePercent: 20, maxSectorExposurePercent: 40, maxPortfolioRiskPercent: 2,
      maxDrawdownAlertPercent: 15, defaultRiskRewardRatio: 2, maxDailyTrades: null, dailyLossLimitPercent: null
    };
  }
}
