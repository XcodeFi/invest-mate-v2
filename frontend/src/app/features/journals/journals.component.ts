import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { JournalEntryService, JournalEntry, CreateJournalEntryRequest } from '../../core/services/journal-entry.service';
import { JournalService, TradeJournal } from '../../core/services/journal.service';
import { PortfolioService, PortfolioSummary } from '../../core/services/portfolio.service';
import { NotificationService } from '../../core/services/notification.service';
import { AiChatPanelComponent } from '../../shared/components/ai-chat-panel/ai-chat-panel.component';
import { SymbolLinkDirective } from '../../shared/directives/symbol-link.directive';
import { UppercaseDirective } from '../../shared/directives/uppercase.directive';
import { JOURNAL_EMOTIONS, journalEmotionLabel, normalizeJournalEmotion } from '../../shared/constants/journal-emotions';

const ENTRY_TYPES: { value: string; label: string }[] = [
  { value: 'Observation', label: 'Quan sát' },
  { value: 'PreTrade', label: 'Trước giao dịch' },
  { value: 'DuringTrade', label: 'Đang nắm giữ' },
  { value: 'PostTrade', label: 'Sau giao dịch' },
  { value: 'Review', label: 'Tổng kết' }
];

interface JournalForm {
  symbol: string;
  entryType: string;
  title: string;
  content: string;
  emotionalState: string;
  confidenceLevel: number | null;
  portfolioId: string;
  tagsInput: string;
}

const emptyForm = (): JournalForm => ({
  symbol: '', entryType: 'Observation', title: '', content: '',
  emotionalState: '', confidenceLevel: null, portfolioId: '', tagsInput: ''
});

/**
 * Trang Nhật ký: danh sách XUYÊN MÃ trên JournalEntry (nguồn nhật ký duy nhất, ADR-0031).
 * Nhật ký TradeJournal cũ chỉ hiện chỉ-đọc ở cuối trang cho tới khi được chuyển sang nguồn mới.
 */
@Component({
  selector: 'app-journals',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterModule, AiChatPanelComponent, SymbolLinkDirective, UppercaseDirective],
  template: `
    <div class="container mx-auto px-4 py-6">
      <div class="flex flex-wrap justify-between items-center gap-3 mb-6">
        <h1 class="text-2xl font-bold text-gray-800">Nhật ký</h1>
        <div class="flex items-center gap-2">
          <button (click)="showAiPanel = true"
            class="bg-purple-600 hover:bg-purple-700 text-white text-sm font-medium rounded-lg px-3 py-1.5 transition-colors flex items-center gap-1">
            🤖 AI Phân tích
          </button>
          <button (click)="showCreateForm = !showCreateForm"
            class="px-4 py-2 bg-blue-600 text-white rounded-lg hover:bg-blue-700 transition">
            {{ showCreateForm ? 'Đóng' : '+ Tạo nhật ký' }}
          </button>
        </div>
      </div>

      <!-- Bộ lọc -->
      <div class="bg-white rounded-lg shadow p-4 mb-6">
        <div class="flex flex-wrap items-center gap-4">
          <div>
            <label class="block text-xs font-medium text-gray-500 mb-1">Mã</label>
            <input [(ngModel)]="filterSymbol" appUppercase type="text" placeholder="Tất cả mã"
              class="px-3 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-blue-500 w-32" />
          </div>
          <div>
            <label class="block text-xs font-medium text-gray-500 mb-1">Loại</label>
            <select [(ngModel)]="filterType"
              class="px-3 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-blue-500">
              <option value="">Tất cả loại</option>
              <option *ngFor="let t of entryTypes" [value]="t.value">{{ t.label }}</option>
            </select>
          </div>
          <div>
            <label class="block text-xs font-medium text-gray-500 mb-1">Danh mục</label>
            <select [(ngModel)]="selectedPortfolioId" (ngModelChange)="loadLegacy()"
              class="px-3 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-blue-500 min-w-[180px]">
              <option value="">Tất cả danh mục</option>
              <option *ngFor="let p of portfolios" [value]="p.id">{{ p.name }}</option>
            </select>
          </div>
        </div>
      </div>

      <!-- Form tạo -->
      <div *ngIf="showCreateForm" class="bg-white rounded-lg shadow p-6 mb-6">
        <h2 class="text-lg font-semibold mb-4">Tạo nhật ký mới</h2>
        <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
          <div>
            <label class="block text-sm font-medium text-gray-700 mb-1">Mã chứng khoán *</label>
            <input [(ngModel)]="form.symbol" name="symbol" appUppercase type="text" placeholder="VD: FPT"
              class="w-full px-3 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-blue-500" />
          </div>
          <div>
            <label class="block text-sm font-medium text-gray-700 mb-1">Loại</label>
            <select [(ngModel)]="form.entryType" name="entryType"
              class="w-full px-3 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-blue-500">
              <option *ngFor="let t of entryTypes" [value]="t.value">{{ t.label }}</option>
            </select>
          </div>
          <div class="md:col-span-2">
            <label class="block text-sm font-medium text-gray-700 mb-1">Tiêu đề *</label>
            <input [(ngModel)]="form.title" name="title" type="text" placeholder="Ghi chú ngắn gọn"
              class="w-full px-3 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-blue-500" />
          </div>
          <div class="md:col-span-2">
            <label class="block text-sm font-medium text-gray-700 mb-1">Nội dung</label>
            <textarea [(ngModel)]="form.content" name="content" rows="4"
              class="w-full px-3 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-blue-500"
              placeholder="Lý do, thiết lập kỹ thuật, bài học..."></textarea>
          </div>
          <div>
            <label class="block text-sm font-medium text-gray-700 mb-1">Trạng thái cảm xúc</label>
            <select [(ngModel)]="form.emotionalState" name="emotion"
              class="w-full px-3 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-blue-500">
              <option value="">-- Không ghi --</option>
              <option *ngFor="let e of emotions" [value]="e.value">{{ e.label }}</option>
            </select>
          </div>
          <div>
            <label class="block text-sm font-medium text-gray-700 mb-1">Mức tự tin (1-10)</label>
            <input [(ngModel)]="form.confidenceLevel" name="confidence" type="number" min="1" max="10" placeholder="Để trống nếu không ghi"
              class="w-full px-3 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-blue-500" />
          </div>
          <div>
            <label class="block text-sm font-medium text-gray-700 mb-1">Danh mục (tuỳ chọn)</label>
            <select [(ngModel)]="form.portfolioId" name="portfolioId"
              class="w-full px-3 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-blue-500">
              <option value="">-- Không gắn danh mục --</option>
              <option *ngFor="let p of portfolios" [value]="p.id">{{ p.name }}</option>
            </select>
          </div>
          <div>
            <label class="block text-sm font-medium text-gray-700 mb-1">Tags</label>
            <input [(ngModel)]="form.tagsInput" name="tags" type="text" placeholder="Phân cách bằng dấu phẩy (VD: breakout, rủi ro cao)"
              class="w-full px-3 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-blue-500" />
          </div>
        </div>
        <p class="mt-3 text-xs text-gray-500">
          Gắn nhật ký với một lệnh hoặc kế hoạch cụ thể: tạo từ trang Giao dịch / Kế hoạch / Wizard. Ở đây là ghi chú theo mã.
        </p>
        <div class="mt-4 flex justify-end gap-2">
          <button (click)="showCreateForm = false"
            class="px-4 py-2 border border-gray-300 rounded-lg hover:bg-gray-50 transition">Hủy</button>
          <button (click)="createEntry()" [disabled]="!canCreate"
            class="px-4 py-2 bg-blue-600 text-white rounded-lg hover:bg-blue-700 transition disabled:opacity-50">
            Tạo nhật ký
          </button>
        </div>
      </div>

      <!-- Danh sách -->
      <div class="bg-white rounded-lg shadow">
        <div class="p-4">
          <div *ngIf="loading" class="text-center py-8 text-gray-500">Đang tải...</div>
          <div *ngIf="!loading && visibleEntries.length === 0" class="text-center py-8 text-gray-500">
            {{ entries.length === 0 ? 'Chưa có nhật ký nào.' : 'Không có nhật ký khớp bộ lọc.' }}
          </div>
          <div class="space-y-4">
            <div *ngFor="let j of visibleEntries" class="border rounded-lg p-4 hover:shadow-md transition" data-test="journal-entry">
              <div class="flex justify-between items-start gap-3">
                <div class="flex-1 min-w-0">
                  <div class="flex flex-wrap items-center gap-2 mb-2">
                    <span [appSymbolLink]="j.symbol" class="text-sm font-bold text-blue-600">{{ j.symbol }}</span>
                    <span class="px-2 py-0.5 text-xs rounded-full bg-gray-100 text-gray-700">{{ typeLabel(j.entryType) }}</span>
                    <span *ngIf="j.emotionalState" class="px-2 py-0.5 text-xs rounded-full bg-blue-100 text-blue-700">{{ emotionLabel(j.emotionalState) }}</span>
                    <span *ngIf="j.confidenceLevel" class="px-2 py-0.5 text-xs rounded-full bg-indigo-100 text-indigo-700">Tự tin: {{ j.confidenceLevel }}/10</span>
                    <a *ngIf="j.tradePlanId" [routerLink]="['/trade-plan']" [queryParams]="{ loadPlan: j.tradePlanId }"
                      class="px-2 py-0.5 text-xs rounded-full bg-violet-100 text-violet-700 hover:bg-violet-200 transition-colors">KH</a>
                  </div>
                  <div class="font-medium text-gray-800 break-words">{{ j.title }}</div>
                  <p *ngIf="j.content" class="text-sm text-gray-600 mt-1 whitespace-pre-line break-words">{{ j.content }}</p>
                  <p *ngIf="j.marketContext" class="text-sm text-gray-500 mt-1 break-words"><span class="font-medium">Bối cảnh:</span> {{ j.marketContext }}</p>
                  <div *ngIf="j.tags && j.tags.length > 0" class="mt-2 flex flex-wrap gap-1">
                    <span *ngFor="let tag of j.tags" class="px-2 py-0.5 text-xs bg-indigo-100 text-indigo-700 rounded-full">#{{ tag }}</span>
                  </div>
                  <div class="text-xs text-gray-400 mt-2">{{ j.timestamp | date:'dd/MM/yyyy HH:mm' }}</div>
                </div>
                <button *ngIf="j.entryType !== 'Decision'" (click)="deleteEntry(j)"
                  class="px-3 py-1 text-sm bg-red-100 text-red-700 rounded hover:bg-red-200 transition shrink-0">Xóa</button>
              </div>
            </div>
          </div>
        </div>
      </div>

      <!-- Nhật ký cũ (TradeJournal): chỉ đọc -->
      <div *ngIf="legacy.length > 0" class="bg-white rounded-lg shadow mt-6" data-test="legacy-journals">
        <div class="p-4">
          <h2 class="text-lg font-semibold text-gray-800">Nhật ký cũ ({{ legacy.length }})</h2>
          <p class="text-sm text-gray-500 mb-3">
            Ghi theo từng lệnh ở phiên bản trước. Chỉ xem, sẽ được chuyển sang nhật ký mới; từ nay nhật ký mới nằm ở danh sách phía trên.
          </p>
          <div class="space-y-3">
            <div *ngFor="let l of legacy" class="border rounded-lg p-3 text-sm bg-gray-50">
              <div class="flex flex-wrap items-center gap-2 mb-1">
                <span class="px-2 py-0.5 text-xs rounded-full bg-gray-200 text-gray-700">Nhật ký cũ</span>
                <span *ngIf="l.emotionalState" class="px-2 py-0.5 text-xs rounded-full bg-blue-100 text-blue-700">{{ emotionLabel(l.emotionalState) }}</span>
                <span *ngIf="l.confidenceLevel" class="text-xs text-gray-500">Tự tin: {{ l.confidenceLevel }}/10</span>
                <span *ngIf="l.rating" class="text-xs text-gray-500">Đánh giá: {{ l.rating }}/5</span>
                <span class="text-xs text-gray-400">{{ l.createdAt | date:'dd/MM/yyyy HH:mm' }}</span>
              </div>
              <p *ngIf="l.entryReason" class="text-gray-700 break-words"><span class="font-medium">Lý do vào lệnh:</span> {{ l.entryReason }}</p>
              <p *ngIf="l.technicalSetup" class="text-gray-700 break-words"><span class="font-medium">Thiết lập kỹ thuật:</span> {{ l.technicalSetup }}</p>
              <p *ngIf="l.postTradeReview" class="text-gray-700 break-words"><span class="font-medium">Nhìn lại sau lệnh:</span> {{ l.postTradeReview }}</p>
              <p *ngIf="l.lessonsLearned" class="text-gray-700 break-words"><span class="font-medium">Bài học:</span> {{ l.lessonsLearned }}</p>
            </div>
          </div>
        </div>
      </div>
    </div>
    <app-ai-chat-panel [(isOpen)]="showAiPanel" title="AI Phân tích Nhật ký" useCase="journal-review" [contextData]="{ portfolioId: selectedPortfolioId }"></app-ai-chat-panel>
  `
})
export class JournalsComponent implements OnInit {
  entries: JournalEntry[] = [];
  legacy: TradeJournal[] = [];
  portfolios: PortfolioSummary[] = [];

  filterSymbol = '';
  filterType = '';
  selectedPortfolioId = '';

  loading = false;
  showCreateForm = false;
  showAiPanel = false;
  form: JournalForm = emptyForm();

  readonly entryTypes = ENTRY_TYPES;
  readonly emotions = JOURNAL_EMOTIONS;

  constructor(
    private journalEntryService: JournalEntryService,
    private legacyJournalService: JournalService,
    private portfolioService: PortfolioService,
    private notification: NotificationService
  ) {}

  ngOnInit(): void {
    this.portfolioService.getAll().subscribe({
      next: (data) => this.portfolios = data,
      error: () => this.notification.error('Lỗi', 'Không thể tải danh mục')
    });
    this.loadEntries();
    this.loadLegacy();
  }

  /** Danh sách đang hiện: lọc phía client theo mã, loại, danh mục. */
  get visibleEntries(): JournalEntry[] {
    const sym = this.filterSymbol.trim().toUpperCase();
    return this.entries.filter(e =>
      (!sym || e.symbol.toUpperCase().includes(sym)) &&
      (!this.filterType || e.entryType === this.filterType) &&
      (!this.selectedPortfolioId || e.portfolioId === this.selectedPortfolioId));
  }

  get canCreate(): boolean {
    return !!this.form.symbol.trim() && !!this.form.title.trim();
  }

  loadEntries(): void {
    this.loading = true;
    this.journalEntryService.getAll().subscribe({
      next: (data) => { this.entries = data; this.loading = false; },
      error: () => {
        this.notification.error('Lỗi', 'Không thể tải nhật ký');
        this.loading = false;
      }
    });
  }

  loadLegacy(): void {
    this.legacyJournalService.getAll(this.selectedPortfolioId || undefined).subscribe({
      next: (data) => this.legacy = data,
      error: () => this.legacy = []   // khối chỉ-đọc phụ: lỗi thì ẩn, không chặn trang
    });
  }

  createEntry(): void {
    if (!this.canCreate) return;
    const f = this.form;
    const tags = f.tagsInput.split(',').map(t => t.trim()).filter(t => t);
    const request: CreateJournalEntryRequest = {
      symbol: f.symbol.trim().toUpperCase(),
      entryType: f.entryType,
      title: f.title.trim(),
      content: f.content,
      portfolioId: f.portfolioId || undefined,
      emotionalState: normalizeJournalEmotion(f.emotionalState) || undefined,
      confidenceLevel: f.confidenceLevel && f.confidenceLevel > 0 ? f.confidenceLevel : undefined,
      tags
    };
    this.journalEntryService.create(request).subscribe({
      next: () => {
        this.notification.success('Thành công', 'Đã tạo nhật ký');
        this.showCreateForm = false;
        this.form = emptyForm();
        this.loadEntries();
      },
      error: () => this.notification.error('Lỗi', 'Không thể tạo nhật ký')
    });
  }

  deleteEntry(j: JournalEntry): void {
    if (!confirm('Xóa nhật ký này?')) return;
    this.journalEntryService.delete(j.id).subscribe({
      next: () => {
        this.notification.success('Thành công', 'Đã xóa nhật ký');
        this.loadEntries();
      },
      error: () => this.notification.error('Lỗi', 'Không thể xóa nhật ký')
    });
  }

  typeLabel(type: string): string {
    if (type === 'Decision') return 'Quyết định';   // hệ thống tạo (giữ vị thế), người dùng không chọn được nên không nằm trong ENTRY_TYPES
    return ENTRY_TYPES.find(t => t.value === type)?.label ?? type;
  }

  emotionLabel(value: string): string {
    return journalEmotionLabel(value);
  }
}
