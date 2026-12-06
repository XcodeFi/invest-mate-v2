import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { RiskProfile, RiskService } from '../../../core/services/risk.service';
import { TemplateService } from '../../../core/services/template.service';
import { NotificationService } from '../../../core/services/notification.service';
import { RiskProfileFormComponent } from './risk-profile-form.component';

describe('RiskProfileFormComponent: một form đủ 7 trường', () => {
  let fixture: ComponentFixture<RiskProfileFormComponent>;
  let riskSpy: jasmine.SpyObj<RiskService>;
  const profile: RiskProfile = {
    id: 'r1', portfolioId: 'p1', maxPositionSizePercent: 25, maxSectorExposurePercent: 35, maxDrawdownAlertPercent: 12,
    defaultRiskRewardRatio: 2.5, maxPortfolioRiskPercent: 3, maxDailyTrades: 4, dailyLossLimitPercent: 1.5, createdAt: '', updatedAt: ''
  };
  const el = () => fixture.nativeElement as HTMLElement;
  const input = (id: string) => el().querySelector('#' + id) as HTMLInputElement;

  beforeEach(() => {
    riskSpy = jasmine.createSpyObj('RiskService', ['setRiskProfile']);
    riskSpy.setRiskProfile.and.returnValue(of({ id: 'r1' } as any));
    const tpl = jasmine.createSpyObj('TemplateService', ['getRiskProfileTemplates']);
    tpl.getRiskProfileTemplates.and.returnValue(of([]));
    TestBed.configureTestingModule({
      imports: [RiskProfileFormComponent],
      providers: [
        { provide: RiskService, useValue: riskSpy },
        { provide: TemplateService, useValue: tpl },
        { provide: NotificationService, useValue: jasmine.createSpyObj('NotificationService', ['success', 'error']) }
      ]
    });
    fixture = TestBed.createComponent(RiskProfileFormComponent);
    fixture.componentRef.setInput('portfolioId', 'p1');
    fixture.componentRef.setInput('riskProfile', profile);
    fixture.detectChanges();
  });

  it('có đủ bảy ô, gồm cả giới hạn ngành (nơi sửa duy nhất) và hai giới hạn theo ngày', async () => {
    await fixture.whenStable();

    for (const id of ['rp-pos', 'rp-sector', 'rp-risk', 'rp-dd', 'rp-rr', 'rp-trades', 'rp-loss']) expect(input(id)).withContext(id).not.toBeNull();
    expect(input('rp-sector').value).toBe('35');
    expect(input('rp-trades').value).toBe('4');
    expect(input('rp-loss').value).toBe('1.5');
  });

  it('lưu gửi đủ bảy trường lên đúng danh mục', () => {
    (el().querySelector('[data-testid="risk-profile-save"]') as HTMLElement).click();

    expect(riskSpy.setRiskProfile).toHaveBeenCalledOnceWith('p1', {
      maxPositionSizePercent: 25, maxSectorExposurePercent: 35, maxPortfolioRiskPercent: 3, maxDrawdownAlertPercent: 12,
      defaultRiskRewardRatio: 2.5, maxDailyTrades: 4, dailyLossLimitPercent: 1.5
    });
  });

  it('hồ sơ nhận bản mới cùng danh mục (sau khi sửa SL) khi đang có ô chưa lưu: giữ ô đang nhập, không reset', () => {
    fixture.componentInstance.form.maxSectorExposurePercent = 50;   // đang gõ dở, chưa lưu

    fixture.componentRef.setInput('riskProfile', { ...profile, maxDailyTrades: 9 });
    fixture.detectChanges();

    expect(fixture.componentInstance.form.maxSectorExposurePercent).toBe(50);
  });

  it('chưa sửa gì thì nhận bản hồ sơ mới từ server', () => {
    fixture.componentRef.setInput('riskProfile', { ...profile, maxDailyTrades: 9 });
    fixture.detectChanges();

    expect(fixture.componentInstance.form.maxDailyTrades).toBe(9);
  });

  it('đổi sang danh mục khác thì reset form dù có ô chưa lưu (không mang ô của danh mục cũ sang)', () => {
    fixture.componentInstance.form.maxSectorExposurePercent = 50;

    fixture.componentRef.setInput('portfolioId', 'p2');
    fixture.componentRef.setInput('riskProfile', { ...profile, portfolioId: 'p2', maxSectorExposurePercent: 33 });
    fixture.detectChanges();

    expect(fixture.componentInstance.form.maxSectorExposurePercent).toBe(33);
  });

  it('ô giới hạn tuỳ chọn để trống = muốn bỏ giới hạn: gửi cờ xoá, không gửi số; nhãn ghi "Không giới hạn"', () => {
    fixture.componentInstance.form.maxDailyTrades = null;
    fixture.componentInstance.form.dailyLossLimitPercent = null;

    const req = fixture.componentInstance.buildRequest();

    expect(req.maxDailyTrades).toBeUndefined();
    expect(req.dailyLossLimitPercent).toBeUndefined();
    expect(req.clearMaxDailyTrades).toBeTrue();
    expect(req.clearDailyLossLimit).toBeTrue();
    expect(input('rp-trades').placeholder).toBe('Không giới hạn');
    expect(input('rp-loss').placeholder).toBe('Không giới hạn');
  });

  it('ô giới hạn có số thì gửi số và không gửi cờ xoá; mỗi ô độc lập', () => {
    fixture.componentInstance.form.maxDailyTrades = 5;
    fixture.componentInstance.form.dailyLossLimitPercent = null;

    const req = fixture.componentInstance.buildRequest();

    expect(req.maxDailyTrades).toBe(5);
    expect(req.clearMaxDailyTrades).toBeUndefined();
    expect(req.clearDailyLossLimit).toBeTrue();
  });

  it('lưu xong thì phát profileSaved để trang cha tải lại', () => {
    let n = 0;
    fixture.componentInstance.profileSaved.subscribe(() => n++);

    fixture.componentInstance.save();

    expect(n).toBe(1);
  });

  it('chọn mẫu rủi ro áp cả giới hạn ngành của mẫu, giữ các ô còn lại', () => {
    const c = fixture.componentInstance;
    c.applyRiskTemplate({
      id: 't1', name: 'Cân bằng', description: '', sortOrder: 2, maxPositionSizePercent: 15, maxSectorExposurePercent: 28,
      maxDrawdownAlertPercent: 10, defaultRiskRewardRatio: 3, maxPortfolioRiskPercent: 2
    } as any);

    expect(c.form.maxSectorExposurePercent).toBe(28);
    expect(c.form.maxPositionSizePercent).toBe(15);
    expect(c.form.maxDailyTrades).toBe(4);
    expect(c.form.dailyLossLimitPercent).toBe(1.5);
  });
});
