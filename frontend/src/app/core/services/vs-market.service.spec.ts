import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { VsMarketService, SymbolVsMarket } from './vs-market.service';
import { AuthService } from './auth.service';
import { environment } from '../../../environments/environment';

describe('VsMarketService', () => {
  let svc: VsMarketService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: AuthService, useValue: { getToken: () => 'tok' } }]
    });
    svc = TestBed.inject(VsMarketService);
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => http.verify());

  it('GET /market/{symbol}/vs-market kèm Bearer, mã được mã hoá', () => {
    let got: SymbolVsMarket | undefined;
    svc.getSymbolVsMarket('A B').subscribe(r => (got = r));
    const req = http.expectOne(`${environment.apiUrl}/market/A%20B/vs-market`);
    expect(req.request.method).toBe('GET');
    expect(req.request.headers.get('Authorization')).toBe('Bearer tok');
    req.flush({ symbol: 'A B', available: true });
    expect(got!.available).toBeTrue();
  });
});
