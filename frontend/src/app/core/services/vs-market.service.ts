import { Injectable } from '@angular/core';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AuthService } from './auth.service';

/** Trạng thái thị trường lúc so sánh (nguyên văn từ MarketContext của backend). */
export interface VsMarketBlock {
  available: boolean;
  state: string | null;
  stateLabel: string | null;
  banner: string | null;
  asOf: string | null;
}

/** Lợi suất một kỳ: mã, VN-Index và chênh (điểm %), đều là phần trăm; thiếu dữ liệu thì null kèm `note`. */
export interface VsMarketReturn {
  stockPct: number | null;
  indexPct: number | null;
  differencePoints: number | null;
  note: string | null;
}

export interface VsMarketBeta {
  value: number | null;
  /** Beta do nhà cung cấp dữ liệu công bố, không tự tính và không phải tương quan. */
  source: string;
  note: string | null;
}

export interface VsMarketCorrelation {
  value: number | null;
  /** n: số lợi suất ngày đã dùng, luôn có. */
  sessions: number;
  shown: boolean;
  note: string | null;
}

export interface VsMarketRelativeStrength {
  changePct: number | null;
  trend: string | null;
  trendLabel: string | null;
  note: string | null;
}

export interface VsMarketDownDays {
  /** n: số phiên VN-Index giảm hơn 1%, luôn có. */
  sessions: number;
  shown: boolean;
  avgStockReturnPct: number | null;
  avgIndexReturnPct: number | null;
  note: string | null;
}

/** GET /market/{symbol}/vs-market: sự kiện đo được kèm quy tắc; không điểm số, không xếp hạng, không khuyến nghị. */
export interface SymbolVsMarket {
  symbol: string;
  available: boolean;
  unavailableReason: string | null;
  unavailableCode: string | null;
  market: VsMarketBlock;
  alignedSessions: number;
  overlapReturns: number;
  return20: VsMarketReturn;
  return60: VsMarketReturn;
  beta: VsMarketBeta;
  correlation: VsMarketCorrelation;
  relativeStrength20: VsMarketRelativeStrength;
  downDays: VsMarketDownDays;
  situation: string | null;
  disclaimer: string | null;
  rules: string[];
}

@Injectable({ providedIn: 'root' })
export class VsMarketService {
  private readonly apiUrl = `${environment.apiUrl}/market`;

  constructor(private http: HttpClient, private authService: AuthService) {}

  private getHeaders(): HttpHeaders {
    return new HttpHeaders({ 'Content-Type': 'application/json', Authorization: `Bearer ${this.authService.getToken()}` });
  }

  getSymbolVsMarket(symbol: string): Observable<SymbolVsMarket> {
    return this.http.get<SymbolVsMarket>(`${this.apiUrl}/${encodeURIComponent(symbol)}/vs-market`, { headers: this.getHeaders() });
  }
}
