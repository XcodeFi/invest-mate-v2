import { Component, EventEmitter, Input, Output } from '@angular/core';
import { CurrentScenario, CurrentScenarioState, OutcomeStat } from '../../core/services/market-data.service';

const num = (v: number, digits = 1): string => v.toLocaleString('vi-VN', { minimumFractionDigits: digits, maximumFractionDigits: digits });
const signed = (v: number): string => (v > 0 ? '+' : v < 0 ? '−' : '') + num(Math.abs(v));
const price = (v: number): string => v.toLocaleString('vi-VN', { maximumFractionDigits: 2 });
const day = (iso: string): string => new Date(iso).toLocaleDateString('vi-VN', { day: '2-digit', month: '2-digit', year: 'numeric' });

/**
 * Thẻ "Kịch bản hiện tại so với lịch sử": mã đang ở kịch bản nào, mức làm kịch bản sai (luôn in ra), tần suất lịch sử CÓ ĐIỀU KIỆN của những lần cùng trạng thái và cùng nhóm tuổi trên rổ VN30,
 * và các lần trước của chính mã (chỉ đếm, bấm ngày để đưa biểu đồ tới đó). Chỉ HIỂN THỊ số server đã tính; không tự tính, không điểm số, không xác suất, không dự đoán, không kết luận chung.
 * Mọi chuỗi (kể cả từ server) hiển thị dạng văn bản. Chỉ dùng class màu đã có trong bảng ánh xạ chế độ tối.
 */
@Component({
  selector: 'app-current-scenario-card',
  standalone: true,
  host: { class: 'block' },
  template: `
    @if (scenario; as s) {
      <section class="mb-4 rounded-lg border border-gray-200 bg-white p-4 text-sm text-gray-700" data-testid="scenario-card">
        <div class="flex flex-wrap items-baseline justify-between gap-2 mb-2">
          <h3 class="font-bold text-gray-800" data-testid="scenario-title">{{ s.label }}</h3>
          @if (s.asOfDate) {
            <span class="text-xs text-gray-600" data-testid="scenario-asof">Tính đến phiên {{ date(s.asOfDate) }}</span>
          }
        </div>

        @if (s.states.length === 0) {
          <p data-testid="scenario-reason">{{ s.reasonText }}</p>
        }

        @for (st of s.states; track st.key) {
          <div class="mb-3 rounded-lg border border-gray-200 bg-gray-50 px-3 py-2" data-testid="scenario-state" [attr.data-key]="st.key">
            <h4 class="font-semibold text-gray-800" data-testid="scenario-state-title">{{ st.titleVi }}</h4>
            <p class="text-xs text-gray-600" data-testid="scenario-state-age">{{ ageText(st) }}</p>
            <p class="mt-1 text-xs text-gray-600" data-testid="scenario-definition">{{ st.definition }}</p>
            <p class="mt-1" data-testid="scenario-levels">Mức {{ price(st.level) }} · mức làm kịch bản sai {{ price(st.invalidationLevel) }}</p>
            <p class="font-semibold text-red-700" data-testid="scenario-invalidation">{{ st.invalidationRule }}</p>

            @if (st.historicalMatch; as m) {
              <div class="mt-2 border-t border-gray-200 pt-2" data-testid="scenario-match">
                <p class="font-semibold text-gray-800" data-testid="scenario-match-label">{{ m.label }}</p>
                @if (m.isStale && m.staleWarning) {
                  <p role="alert" class="my-1 rounded-lg border border-amber-200 bg-amber-50 px-3 py-2 text-amber-800" data-testid="scenario-stale">{{ m.staleWarning }}</p>
                }
                <p class="text-xs text-gray-600" data-testid="scenario-match-meta">{{ m.universe }} · dữ liệu {{ date(m.windowStart) }}–{{ date(m.windowEnd) }} · chạy ngày {{ date(m.runDate) }}</p>
                @if (!m.ratesShown) {
                  <p class="mt-1" data-testid="scenario-counts">{{ m.countsText }}</p>
                } @else {
                  <p class="text-xs text-gray-600" data-testid="scenario-match-n">{{ m.episodes }} lần độc lập, dồn thành {{ m.clusters }} cụm ngày · nhóm tuổi {{ m.bucket }}</p>
                  @if (m.outcomes.length > 0) {
                    <ul class="mt-1 space-y-0.5">
                      @for (o of m.outcomes; track o.key) {
                        <li data-testid="scenario-outcome" [attr.data-key]="o.key">{{ line(o) }}</li>
                      }
                    </ul>
                  }
                  @if (m.noClearEdge && m.noClearEdgeText) {
                    <p class="mt-1 font-semibold text-amber-800" data-testid="scenario-no-edge">{{ m.noClearEdgeText }}</p>
                  }
                  @if (m.adverseExcursion; as a) {
                    <p class="mt-1" data-testid="scenario-excursion">{{ a.labelVi }}: 2 phiên đầu: p50 {{ n(a.twoSessions.p50) }}% · p90 {{ n(a.twoSessions.p90) }}%; cả lệnh: p50 {{ n(a.wholeTrade.p50) }}% · p90 {{ n(a.wholeTrade.p90) }}%</p>
                  }
                  @if (m.forwardChanges.length > 0) {
                    <ul class="mt-1 space-y-0.5">
                      @for (f of m.forwardChanges; track f.sessions) {
                        <li data-testid="scenario-forward">{{ f.labelVi }}: p10 {{ signed(f.p10) }}% · p50 {{ signed(f.p50) }}% · p90 {{ signed(f.p90) }}%</li>
                      }
                    </ul>
                  }
                  @if (m.closedBelowEntryAt10; as c) {
                    <p class="mt-1" data-testid="scenario-below-entry">{{ line(c) }}</p>
                  }
                  @if (m.maxFurtherDrop; as d) {
                    <p class="mt-1" data-testid="scenario-max-drop">Giảm thêm tối đa trong 20 phiên: p50 {{ n(d.p50) }}% · p90 {{ n(d.p90) }}%</p>
                  }
                  @if (m.becameBearTrap; as t) {
                    <p class="mt-1" data-testid="scenario-became-trap">{{ line(t) }}</p>
                  }
                }
              </div>
            } @else {
              <p class="mt-2 text-xs text-gray-600" data-testid="scenario-match-note">{{ st.historicalMatchNote }}</p>
            }

            <div class="mt-2 border-t border-gray-200 pt-2" data-testid="scenario-own">
              <p data-testid="scenario-own-count">{{ ownCount(st) }}</p>
              @if (st.ownEpisodes.dates.length > 0) {
                <div class="mt-1 flex flex-wrap gap-1.5">
                  @for (d of st.ownEpisodes.dates; track d) {
                    <button type="button" class="rounded-full border border-gray-300 bg-white px-2 py-0.5 text-xs text-gray-700" data-testid="scenario-own-date"
                            [attr.aria-label]="'Xem biểu đồ quanh ngày ' + date(d)" (click)="dateSelected.emit(d)">{{ date(d) }}</button>
                  }
                </div>
              }
              <p class="mt-1 text-xs text-gray-600" data-testid="scenario-own-note">{{ st.ownEpisodes.note }}</p>
            </div>
          </div>
        }

        @if (s.vn30Note) {
          <p class="text-xs text-gray-600" data-testid="scenario-vn30-note">{{ s.vn30Note }}</p>
        }
        <details class="mt-2 text-xs text-gray-600">
          <summary class="cursor-pointer">Giới hạn của số liệu</summary>
          <ul class="mt-1 list-disc pl-5 space-y-0.5">
            @for (c of s.caveats; track $index) {
              <li data-testid="scenario-caveat">{{ c }}</li>
            }
          </ul>
        </details>
        <p class="mt-2 text-xs text-gray-600" data-testid="scenario-disclaimer">{{ s.disclaimer }}</p>
      </section>
    }
  `
})
export class CurrentScenarioCardComponent {
  @Input() scenario: CurrentScenario | null | undefined = null;
  /** Bấm một ngày của các lần trước: phát ngày (ISO) để trang đưa biểu đồ tới đó. */
  @Output() dateSelected = new EventEmitter<string>();

  n = (v: number): string => num(v);
  signed = signed;
  price = price;
  date = day;

  ageText(s: CurrentScenarioState): string {
    return `Tín hiệu ngày ${day(s.signalDate)}, ${s.ageSessions === 0 ? 'đúng phiên tín hiệu' : `cách đây ${s.ageSessions} phiên`}`;
  }

  ownCount(s: CurrentScenarioState): string {
    return s.ownEpisodes.count > 0
      ? `Chính mã này: ${s.ownEpisodes.count} lần trước ở kịch bản này`
      : 'Chính mã này: chưa có lần nào trước đó trong chuỗi giá đã lưu';
  }

  line(o: OutcomeStat): string {
    return `${num(o.pct ?? 0)}% (khoảng 95%: ${num(o.low95 ?? 0)}–${num(o.high95 ?? 0)}%) · ${o.labelVi} · ${o.count} lần`;
  }
}
