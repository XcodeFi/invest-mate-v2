import { Injectable } from '@angular/core';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AuthService } from './auth.service';

export type TreeGrowthState = 'Seedling' | 'Young' | 'Growing';
export type TreeWeather = 'sunny' | 'cloudy' | 'storm' | 'none';
export type TreePeriod = 'month' | 'quarter' | 'year';

export interface PeriodFruit {
  sweetCount: number;
  sweetSum: number;
  fallenCount: number;
  /** Số âm: tổng lỗ của các lệnh bán lỗ. */
  fallenSum: number;
}

export interface TreeSuggestion {
  code: string;
  text: string;
  route: string | null;
}

/** Khớp `InvestmentTreeDto` của máy chủ. Phần trăm theo đơn vị phần trăm (−8,0 = −8%). */
export interface InvestmentTreeDto {
  growthState: TreeGrowthState;
  isStale: boolean;
  latestSnapshotDate: string | null;
  firstSnapshotDate: string | null;
  twr12m: number | null;
  /** Lợi suất < −100%: người chỉ mua không thể lỗ quá mức đó, nên số này là dữ liệu nạp/rút/snapshot lệch. */
  twr12mSuspect: boolean;
  mtdReturn: number | null;
  mtdSuspect: boolean;
  vnIndexMtd: number | null;
  weather: TreeWeather;
  weatherTextSuppressed: boolean;
  discipline: number | null;
  careDays: number;
  breachedSymbols: string[];
  branches: number;
  roots: { lessons: number; reviews: number; lossReviews: number };
  periods: Record<TreePeriod, PeriodFruit>;
  greenCount: number;
  unrealizedSum: number;
  suggestion: TreeSuggestion;
  generatedAt: string;
}

@Injectable({ providedIn: 'root' })
export class InvestmentTreeService {
  private readonly API_URL = `${environment.apiUrl}/me`;

  constructor(private http: HttpClient, private authService: AuthService) {}

  private getHeaders(): HttpHeaders {
    return new HttpHeaders({
      'Content-Type': 'application/json',
      Authorization: `Bearer ${this.authService.getToken()}`,
    });
  }

  getTree(): Observable<InvestmentTreeDto> {
    return this.http.get<InvestmentTreeDto>(`${this.API_URL}/investment-tree`, { headers: this.getHeaders() });
  }
}
