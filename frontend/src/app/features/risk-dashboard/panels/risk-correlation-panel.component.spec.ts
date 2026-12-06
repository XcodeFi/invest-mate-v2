import { ComponentFixture, TestBed } from '@angular/core/testing';
import { CorrelationMatrix } from '../../../core/services/risk.service';
import { correlationLevel, RiskCorrelationPanelComponent } from './risk-correlation-panel.component';

describe('correlationLevel: một ngưỡng duy nhất, trùng ngưỡng của máy chủ', () => {
  it('cao khi |r| > 0,7; trung bình khi |r| > 0,5; còn lại thấp (cả âm)', () => {
    expect(correlationLevel(0.71)).toBe('high');
    expect(correlationLevel(-0.9)).toBe('high');
    expect(correlationLevel(0.7)).toBe('medium');
    expect(correlationLevel(0.51)).toBe('medium');
    expect(correlationLevel(0.5)).toBe('low');
    expect(correlationLevel(0.3)).toBe('low');
  });
});

describe('RiskCorrelationPanelComponent', () => {
  let fixture: ComponentFixture<RiskCorrelationPanelComponent>;
  const matrix = (pairs: { symbol1: string; symbol2: string; correlation: number }[]): CorrelationMatrix => ({ pairs } as CorrelationMatrix);
  const render = (m: CorrelationMatrix | null) => {
    TestBed.configureTestingModule({ imports: [RiskCorrelationPanelComponent] });
    fixture = TestBed.createComponent(RiskCorrelationPanelComponent);
    fixture.componentRef.setInput('correlationMatrix', m);
    fixture.detectChanges();
  };
  const root = () => fixture.nativeElement as HTMLElement;

  it('liệt kê mọi cặp với nhãn mức theo ngưỡng chung (0,6 là Trung bình, 0,8 là Cao, 0,4 là Thấp)', () => {
    render(matrix([{ symbol1: 'FPT', symbol2: 'HAH', correlation: 0.8 }, { symbol1: 'FPT', symbol2: 'HHV', correlation: 0.6 }, { symbol1: 'HAH', symbol2: 'HHV', correlation: 0.4 }]));

    const rows = Array.from(root().querySelectorAll('tbody tr')).map(r => r.textContent!.replace(/\s+/g, ' ').trim());
    expect(rows[0]).toContain('FPT / HAH');
    expect(rows[0]).toContain('Cao');
    expect(rows[1]).toContain('Trung bình');
    expect(rows[2]).toContain('Thấp');
  });

  it('màu của số theo cùng mức với nhãn (0,4 xanh, 0,6 vàng, 0,8 và -0,9 đỏ)', () => {
    render(matrix([{ symbol1: 'A', symbol2: 'B', correlation: 0.4 }, { symbol1: 'A', symbol2: 'C', correlation: 0.6 }, { symbol1: 'A', symbol2: 'D', correlation: 0.8 }, { symbol1: 'A', symbol2: 'E', correlation: -0.9 }]));

    const num = (i: number) => root().querySelectorAll('tbody tr')[i].querySelector('span.font-mono') as HTMLElement;
    expect(num(0).classList.contains('text-green-600')).toBeTrue();
    expect(num(1).classList.contains('text-yellow-600')).toBeTrue();
    expect(num(2).classList.contains('text-red-600')).toBeTrue();
    expect(num(3).classList.contains('text-red-600')).toBeTrue();
  });

  it('ghi rõ ngưỡng đang dùng bên dưới bảng', () => {
    render(matrix([{ symbol1: 'A', symbol2: 'B', correlation: 0.9 }]));

    expect(root().textContent).toContain('|r| > 0,7');
    expect(root().textContent).toContain('|r| > 0,5');
  });

  it('chưa đủ dữ liệu thì báo cần ít nhất 2 mã, không vẽ bảng', () => {
    render(matrix([]));

    expect(root().textContent).toContain('Cần ít nhất 2 mã');
    expect(root().querySelector('table')).toBeNull();
  });
});
