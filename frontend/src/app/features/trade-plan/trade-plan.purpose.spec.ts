import { ComponentFixture, TestBed } from '@angular/core/testing';
import { RouterTestingModule } from '@angular/router/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { of, EMPTY, throwError } from 'rxjs';
import { TradePlanComponent } from './trade-plan.component';
import { StrategyService } from '../../core/services/strategy.service';
import { PortfolioService } from '../../core/services/portfolio.service';
import { RiskService } from '../../core/services/risk.service';
import { MarketDataService } from '../../core/services/market-data.service';
import { TradePlanTemplateService } from '../../core/services/trade-plan-template.service';
import { TradePlanService } from '../../core/services/trade-plan.service';
import { NotificationService } from '../../core/services/notification.service';
import { CompanyDossierService } from '../../core/services/company-dossier.service';

describe('TradePlanComponent: mục đích Core / Experiment (FIFO #23 P1a)', () => {
  let component: TradePlanComponent;
  let fixture: ComponentFixture<TradePlanComponent>;
  const el = () => fixture.nativeElement as HTMLElement;
  const q = (id: string) => el().querySelector(`[data-testid="${id}"]`) as HTMLElement | null;

  beforeEach(async () => {
    const strategySpy = jasmine.createSpyObj('StrategyService', ['getAll']);
    const portfolioSpy = jasmine.createSpyObj('PortfolioService', ['getAll']);
    const riskSpy = jasmine.createSpyObj('RiskService', ['getRiskProfile', 'getPortfolioRiskSummary', 'calculatePositionSize', 'getSizingModels', 'getSectorExposureForPlan', 'getVolatilitySizingForPlan']);
    const marketSpy = jasmine.createSpyObj('MarketDataService', ['getPrice', 'getTechnicalAnalysis', 'getCurrentPrice']);
    const templateSpy = jasmine.createSpyObj('TradePlanTemplateService', ['getAll', 'create', 'delete']);
    const planSpy = jasmine.createSpyObj('TradePlanService', [
      'getAll', 'create', 'update', 'updateStatus', 'delete', 'cancel', 'restore',
      'previewReview', 'review', 'getScenarioPresets', 'getScenarioHistory', 'fetchScenarioSuggestion', 'getAdvisory',
      'updateStopLoss', 'getExpectancy'
    ]);
    const notifSpy = jasmine.createSpyObj('NotificationService', ['success', 'error', 'warning', 'info']);
    const dossierSpy = jasmine.createSpyObj('CompanyDossierService', ['gateStatus', 'suggestedRules']);

    strategySpy.getAll.and.returnValue(of([]));
    portfolioSpy.getAll.and.returnValue(of([]));
    templateSpy.getAll.and.returnValue(of([]));
    planSpy.getAll.and.returnValue(of([]));
    planSpy.getExpectancy.and.returnValue(of({ total: { n: 0 }, strategies: [] }));
    planSpy.getScenarioPresets.and.returnValue(of([]));
    riskSpy.getPortfolioRiskSummary.and.returnValue(EMPTY);
    riskSpy.getSectorExposureForPlan.and.returnValue(EMPTY);
    riskSpy.getVolatilitySizingForPlan.and.returnValue(EMPTY);
    marketSpy.getCurrentPrice.and.returnValue(EMPTY);
    marketSpy.getTechnicalAnalysis.and.returnValue(EMPTY);
    dossierSpy.gateStatus.and.returnValue(EMPTY);
    dossierSpy.suggestedRules.and.returnValue(of([]));

    await TestBed.configureTestingModule({
      imports: [TradePlanComponent, RouterTestingModule],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: StrategyService, useValue: strategySpy },
        { provide: PortfolioService, useValue: portfolioSpy },
        { provide: RiskService, useValue: riskSpy },
        { provide: MarketDataService, useValue: marketSpy },
        { provide: TradePlanTemplateService, useValue: templateSpy },
        { provide: TradePlanService, useValue: planSpy },
        { provide: CompanyDossierService, useValue: dossierSpy },
        { provide: NotificationService, useValue: notifSpy }
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(TradePlanComponent);
    component = fixture.componentInstance;
  });

  function open(status: string, purpose?: 'Core' | 'Experiment', hypothesis = ''): void {
    component.selectedPlanId = status ? 'plan-1' : null;
    component.selectedPlanStatus = status;
    component.plan.purpose = purpose ?? 'Core';
    component.plan.hypothesis = hypothesis;
    fixture.detectChanges();
  }

  it('defaults to Core with no hypothesis box', () => {
    open('');

    expect(component.plan.purpose).toBe('Core');
    expect(q('plan-purpose')).not.toBeNull();
    expect(q('plan-hypothesis-block')).toBeNull();
  });

  it('Experiment shows the hypothesis box with the lock note', () => {
    open('', 'Experiment');

    expect(q('plan-hypothesis')).not.toBeNull();
    expect(q('plan-hypothesis-block')!.textContent).toContain('Khoá ở lần khớp đầu tiên');
    expect(q('plan-hypothesis-block')!.textContent).toContain('Half-Kelly');
  });

  it('an Experiment with a short hypothesis is invalid and shows an alert; a 10-character one is valid', () => {
    open('', 'Experiment', 'ngắn quá');
    expect(component.purposeInvalid).toBeTrue();
    expect(q('plan-hypothesis-error')!.getAttribute('role')).toBe('alert');

    component.plan.hypothesis = '1234567890';
    fixture.detectChanges();
    expect(component.purposeInvalid).toBeFalse();
    expect(q('plan-hypothesis-error')).toBeNull();
  });

  it('Core is never invalid whatever the hypothesis text is', () => {
    open('', 'Core', '');

    expect(component.purposeInvalid).toBeFalse();
  });

  it('whitespace does not count towards the 10 characters', () => {
    open('', 'Experiment', '   12345   ');

    expect(component.purposeInvalid).toBeTrue();
  });

  it('is editable while creating, Draft and Ready', () => {
    for (const status of ['', 'Draft', 'Ready']) {
      open(status, 'Experiment', 'giả thuyết đủ dài rồi');
      expect(component.canEditPurpose).withContext(status).toBeTrue();
      expect((q('plan-purpose') as HTMLSelectElement).disabled).withContext(status).toBeFalse();
    }
  });

  it('is locked once the first fill happened (InProgress, Executed, Reviewed)', async () => {
    for (const status of ['InProgress', 'Executed', 'Reviewed']) {
      open(status, 'Experiment', 'giả thuyết đủ dài rồi');
      await fixture.whenStable();
      fixture.detectChanges();
      expect(component.canEditPurpose).withContext(status).toBeFalse();
      expect((q('plan-purpose') as HTMLSelectElement).disabled).withContext(status).toBeTrue();
      expect((q('plan-hypothesis') as HTMLInputElement).disabled).withContext(status).toBeTrue();
    }
  });

  it('a locked plan never shows the "needs a hypothesis" alert even if an old record has none', () => {
    open('InProgress', 'Experiment', '');

    expect(q('plan-hypothesis-error')).toBeNull();
  });

  it('loading a saved plan restores purpose and hypothesis; an old plan without them loads as Core', () => {
    component.loadPlan({ id: 'p1', symbol: 'VNM', purpose: 'Experiment', hypothesis: 'Giả thuyết đã lưu đủ dài', status: 'Draft', checklist: [] } as any);
    expect(component.plan.purpose).toBe('Experiment');
    expect(component.plan.hypothesis).toBe('Giả thuyết đã lưu đủ dài');

    component.loadPlan({ id: 'p2', symbol: 'HPG', status: 'Draft', checklist: [] } as any);
    expect(component.plan.purpose).toBe('Core');
    expect(component.plan.hypothesis).toBe('');
  });

  it('a reset form goes back to Core', () => {
    open('', 'Experiment', 'giả thuyết đủ dài rồi');

    component.resetForm();

    expect(component.plan.purpose).toBe('Core');
    expect(component.plan.hypothesis).toBe('');
  });

  /** Màu thật người xem thấy ở cả hai giao diện: nhãn, chữ hướng dẫn và lời nhắc lỗi. */
  const contrast = (dark: boolean, node: HTMLElement): number => {
    const root = document.documentElement;
    const had = root.classList.contains('dark');
    root.classList.toggle('dark', dark);
    try {
      const parse = (c: string): number[] => (c.match(/[\d.]+/g) ?? []).map(Number).slice(0, 3);
      const lum = ([r, g, b]: number[]) => {
        const f = (v: number) => { const x = v / 255; return x <= 0.03928 ? x / 12.92 : Math.pow((x + 0.055) / 1.055, 2.4); };
        return 0.2126 * f(r) + 0.7152 * f(g) + 0.0722 * f(b);
      };
      let bgEl: HTMLElement | null = node;
      let bg = getComputedStyle(bgEl).backgroundColor;
      while ((bg === 'rgba(0, 0, 0, 0)' || bg === 'transparent') && bgEl.parentElement) { bgEl = bgEl.parentElement; bg = getComputedStyle(bgEl).backgroundColor; }
      const [hi, lo] = [lum(parse(getComputedStyle(node).color)), lum(parse(bg))].sort((a, b) => b - a);
      return (hi + 0.05) / (lo + 0.05);
    } finally { root.classList.toggle('dark', had); }
  };

  it('the hypothesis label, the note and the alert meet AA contrast (4.5:1) in the light and the dark theme', () => {
    open('', 'Experiment', 'ngắn');
    document.body.appendChild(el());

    const nodes = [q('plan-hypothesis-block')!.querySelector('label')!, q('plan-hypothesis-error')!, q('plan-hypothesis-block')!.querySelector('p:last-of-type')!] as HTMLElement[];
    nodes.forEach((n, i) => {
      expect(contrast(false, n)).withContext(`sáng, phần tử ${i}`).toBeGreaterThanOrEqual(4.5);
      expect(contrast(true, n)).withContext(`tối, phần tử ${i}`).toBeGreaterThanOrEqual(4.5);
    });
    el().remove();
  });
});
