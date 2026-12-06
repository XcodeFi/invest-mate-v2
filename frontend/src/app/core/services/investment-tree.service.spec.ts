import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { InvestmentTreeService } from './investment-tree.service';
import { AuthService } from './auth.service';
import { environment } from '../../../environments/environment';

describe('InvestmentTreeService', () => {
  let service: InvestmentTreeService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(), provideHttpClientTesting(), InvestmentTreeService,
        { provide: AuthService, useValue: { getToken: () => 'test-token' } }
      ]
    });
    service = TestBed.inject(InvestmentTreeService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('GET /me/investment-tree kèm Authorization (không có interceptor toàn cục)', () => {
    let got: any;
    service.getTree().subscribe(t => got = t);

    const req = http.expectOne(`${environment.apiUrl}/me/investment-tree`);
    expect(req.request.method).toBe('GET');
    expect(req.request.headers.get('Authorization')).toBe('Bearer test-token');
    req.flush({ growthState: 'Young' });

    expect(got.growthState).toBe('Young');
  });

  it('lỗi từ server được chuyển tiếp cho người gọi', () => {
    let status = 0;
    service.getTree().subscribe({ error: e => status = e.status });

    http.expectOne(`${environment.apiUrl}/me/investment-tree`).flush('boom', { status: 500, statusText: 'Server Error' });

    expect(status).toBe(500);
  });
});
