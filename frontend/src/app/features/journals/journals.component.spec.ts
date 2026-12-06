import { TestBed, ComponentFixture } from '@angular/core/testing';
import { RouterTestingModule } from '@angular/router/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { of } from 'rxjs';
import { JournalsComponent } from './journals.component';
import { JournalEntryService, JournalEntry } from '../../core/services/journal-entry.service';
import { JournalService, TradeJournal } from '../../core/services/journal.service';
import { PortfolioService } from '../../core/services/portfolio.service';
import { NotificationService } from '../../core/services/notification.service';

/**
 * Trang Nhật ký = danh sách XUYÊN MÃ trên JournalEntry (nguồn nhật ký duy nhất). Nhật ký TradeJournal cũ
 * chỉ còn hiện ở khối "Nhật ký cũ" chỉ đọc, chờ chuyển sang nguồn mới.
 */
describe('JournalsComponent', () => {
  let fixture: ComponentFixture<JournalsComponent>;
  let entrySvc: jasmine.SpyObj<JournalEntryService>;
  let legacySvc: jasmine.SpyObj<JournalService>;

  const entry = (over: Partial<JournalEntry> = {}): JournalEntry => ({
    id: 'e1', userId: 'u', symbol: 'FPT', entryType: 'Observation', title: 'Theo dõi FPT', content: 'RSI giảm',
    timestamp: '2026-12-01T00:00:00Z', tags: [], createdAt: '2026-12-01T00:00:00Z', updatedAt: '2026-12-01T00:00:00Z',
    ...over
  });

  const legacy = (over: Partial<TradeJournal> = {}): TradeJournal => ({
    id: 'l1', tradeId: 't1', portfolioId: 'pf1', entryReason: 'Lý do cũ', marketContext: '', technicalSetup: '',
    emotionalState: 'Fearful', confidenceLevel: 4, postTradeReview: '', lessonsLearned: 'Bài học cũ', rating: 2, tags: [],
    createdAt: '2026-08-15T00:00:00Z', updatedAt: '2026-08-15T00:00:00Z', ...over
  });

  async function setup(entries: JournalEntry[], legacyRows: TradeJournal[] = []) {
    entrySvc = jasmine.createSpyObj('JournalEntryService', ['getAll', 'create', 'delete']);
    entrySvc.getAll.and.returnValue(of(entries));
    entrySvc.create.and.returnValue(of({ id: 'new' }));
    entrySvc.delete.and.returnValue(of(undefined));
    legacySvc = jasmine.createSpyObj('JournalService', ['getAll']);
    legacySvc.getAll.and.returnValue(of(legacyRows));
    const portfolios = jasmine.createSpyObj('PortfolioService', ['getAll']);
    portfolios.getAll.and.returnValue(of([{ id: 'pf1', name: 'Ngắn hạn' }]));
    await TestBed.configureTestingModule({
      imports: [JournalsComponent, RouterTestingModule],
      providers: [
        provideHttpClient(), provideHttpClientTesting(),
        { provide: JournalEntryService, useValue: entrySvc },
        { provide: JournalService, useValue: legacySvc },
        { provide: PortfolioService, useValue: portfolios },
        { provide: NotificationService, useValue: jasmine.createSpyObj('NotificationService', ['success', 'error', 'warning', 'info']) }
      ]
    }).compileComponents();
    fixture = TestBed.createComponent(JournalsComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  const host = () => fixture.nativeElement as HTMLElement;
  const text = () => host().textContent!.replace(/\s+/g, ' ');

  it('đọc nhật ký xuyên mã từ JournalEntry và hiện đủ mọi mã', async () => {
    await setup([entry({ id: 'a', symbol: 'FPT' }), entry({ id: 'b', symbol: 'HAH', title: 'HAH breakout' })]);

    expect(entrySvc.getAll).toHaveBeenCalled();
    expect(text()).toContain('FPT');
    expect(text()).toContain('HAH breakout');
  });

  it('lọc theo mã không phân biệt hoa/thường', async () => {
    await setup([entry({ id: 'a', symbol: 'FPT' }), entry({ id: 'b', symbol: 'HAH', title: 'HAH breakout' })]);

    fixture.componentInstance.filterSymbol = 'hah';
    fixture.detectChanges();

    expect(text()).toContain('HAH breakout');
    expect(text()).not.toContain('Theo dõi FPT');
  });

  it('lọc theo loại mục', async () => {
    await setup([entry({ id: 'a', entryType: 'PreTrade', title: 'MUC-PRE' }), entry({ id: 'b', entryType: 'PostTrade', title: 'MUC-POST' })]);

    fixture.componentInstance.filterType = 'PostTrade';
    fixture.detectChanges();

    expect(text()).toContain('MUC-POST');
    expect(text()).not.toContain('MUC-PRE');
  });

  it('ô chọn cảm xúc chỉ có 7 giá trị chuẩn', async () => {
    await setup([]);
    fixture.componentInstance.showCreateForm = true;
    fixture.detectChanges();

    const values = Array.from(host().querySelectorAll<HTMLSelectElement>('select[name="emotion"] option')).map(o => o.value).filter(v => v);
    expect(values).toEqual(['Tự tin', 'Bình tĩnh', 'Hào hứng', 'Lo lắng', 'Sợ hãi', 'Tham lam', 'FOMO']);
  });

  it('không tạo được khi thiếu mã hoặc tiêu đề', async () => {
    await setup([]);
    const c = fixture.componentInstance;

    c.form.symbol = 'FPT'; c.form.title = '';
    expect(c.canCreate).toBeFalse();
    c.form.symbol = ''; c.form.title = 'Ghi chú';
    expect(c.canCreate).toBeFalse();
    c.form.symbol = 'fpt'; c.form.title = 'Ghi chú';
    expect(c.canCreate).toBeTrue();
  });

  it('tạo mục: mã viết hoa, cảm xúc chuẩn, tự tin để trống thì không gửi, rồi tải lại danh sách', async () => {
    await setup([]);
    const c = fixture.componentInstance;
    c.form = { symbol: ' fpt ', entryType: 'PreTrade', title: 'Vào FPT', content: 'Breakout', emotionalState: 'Fearful', confidenceLevel: null, portfolioId: '', tagsInput: 'a, b ,' };
    entrySvc.getAll.calls.reset();

    c.createEntry();

    const sent = entrySvc.create.calls.mostRecent().args[0];
    expect(sent.symbol).toBe('FPT');
    expect(sent.entryType).toBe('PreTrade');
    expect(sent.emotionalState).toBe('Sợ hãi');
    expect(sent.confidenceLevel).toBeUndefined();
    expect(sent.portfolioId).toBeUndefined();
    expect(sent.tags).toEqual(['a', 'b']);
    expect(entrySvc.getAll).toHaveBeenCalledTimes(1);
  });

  it('xoá một mục gọi delete theo id rồi tải lại', async () => {
    await setup([entry({ id: 'to-delete' })]);
    spyOn(window, 'confirm').and.returnValue(true);
    entrySvc.getAll.calls.reset();

    fixture.componentInstance.deleteEntry(entry({ id: 'to-delete' }));

    expect(entrySvc.delete).toHaveBeenCalledWith('to-delete');
    expect(entrySvc.getAll).toHaveBeenCalledTimes(1);
  });

  it('nhật ký cũ hiện trong khối "Nhật ký cũ", chỉ đọc (không có nút Xoá), cảm xúc đổi về tiếng Việt chuẩn', async () => {
    await setup([entry()], [legacy()]);

    const block = host().querySelector('[data-test="legacy-journals"]') as HTMLElement;
    expect(block).not.toBeNull();
    expect(block.textContent).toContain('Nhật ký cũ');
    expect(block.textContent).toContain('Lý do cũ');
    expect(block.textContent).toContain('Sợ hãi');
    expect(block.textContent).not.toContain('Fearful');
    expect(Array.from(block.querySelectorAll('button')).some(b => /Xóa|Xoá/.test(b.textContent!))).toBeFalse();
  });

  it('không có nhật ký cũ thì không hiện khối đó', async () => {
    await setup([entry()], []);
    expect(host().querySelector('[data-test="legacy-journals"]')).toBeNull();
  });

  it('chưa có mục nào thì báo trống, không gọi là "giao dịch"', async () => {
    await setup([]);
    expect(text()).toContain('Chưa có nhật ký nào');
  });

  it('mục loại Decision (hệ thống tạo khi giữ vị thế) hiện nhãn tiếng Việt, không lộ tên enum', async () => {
    await setup([entry({ entryType: 'Decision', title: 'Quyết định giữ' })]);
    expect(text()).toContain('Quyết định');
    expect(fixture.componentInstance.typeLabel('Decision')).toBe('Quyết định');
  });

  it('mục Decision (dấu hệ thống) không có nút Xóa, mục thường vẫn có', async () => {
    await setup([entry({ id: 'd', entryType: 'Decision', title: 'Quyết định giữ' }), entry({ id: 'o', title: 'Mục thường' })]);
    const deletes = Array.from(host().querySelectorAll('button')).filter(b => b.textContent!.trim() === 'Xóa');
    expect(deletes.length).toBe(1);
  });
});
