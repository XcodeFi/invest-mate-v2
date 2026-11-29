import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { DailyRoutineService } from './daily-routine.service';
import { AuthService } from './auth.service';
import { environment } from '../../../environments/environment';

describe('DailyRoutineService.setItemNote', () => {
  let service: DailyRoutineService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), DailyRoutineService, { provide: AuthService, useValue: { getToken: () => 'test-token' } }]
    });
    service = TestBed.inject(DailyRoutineService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('PUTs the note to the item path with a { note } body and the bearer token', () => {
    service.setItemNote('r-1', 2, 'giữ nguyên').subscribe();

    const req = http.expectOne(`${environment.apiUrl}/daily-routines/r-1/items/2/note`);
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual({ note: 'giữ nguyên' });
    expect(req.request.headers.get('Authorization')).toBe('Bearer test-token');
    req.flush({});
  });

  it('sends an empty string (not null) to clear a note', () => {
    service.setItemNote('r-1', 0, '').subscribe();

    const req = http.expectOne(`${environment.apiUrl}/daily-routines/r-1/items/0/note`);
    expect(req.request.body).toEqual({ note: '' });
    req.flush({});
  });
});
