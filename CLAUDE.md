# Project Guidelines — Investment Mate v2

## Tài liệu tham chiếu (đọc theo thứ tự ưu tiên)

1. **Architecture & codebase map:** [`docs/architecture.md`](docs/architecture.md) — đọc TRƯỚC khi làm bất kỳ thay đổi nào. Chứa directory structure, key files, service dependencies, API endpoints.
2. **Nghiệp vụ & Entity map:** [`docs/business-domain.md`](docs/business-domain.md) — entity relationships, business rules, external APIs.
3. **Project context & decisions:** [`docs/project-context.md`](docs/project-context.md) — goals, UX decisions, improvement plan, known pitfalls.
4. **Tính năng theo phase:** [`docs/features.md`](docs/features.md)
5. **Architectural Decision Records:** [`docs/adr/`](docs/adr/) — các quyết định quan trọng (why X over Y). Đọc [README](docs/adr/README.md) trước khi tra/viết ADR.
6. **Coding patterns:** [`.github/copilot-instructions.md`](.github/copilot-instructions.md)

## Vietnamese Text (UI)

- **Luôn viết tiếng Việt có dấu đầy đủ** cho tất cả text hiển thị: labels, buttons, placeholders, messages, errors, notifications, tooltips.
- Không bao giờ viết không dấu (VD: ~~"Sap xep"~~ → "Sắp xếp", ~~"Tat ca"~~ → "Tất cả").
- Kiểm tra lại trước khi commit.

## Symbol Input

- Mọi input nhập mã chứng khoán (symbol) phải dùng `appUppercase` directive (`UppercaseDirective` trong `shared/directives/uppercase.directive.ts`).
- Không dùng CSS class `uppercase` hay inline `toUpperCase()` cho symbol inputs.
- Backend entity (Trade, TradePlan) đã tự normalize `ToUpper().Trim()` — đây là lớp bảo vệ cuối.

## Symbol Display

- Mã chứng khoán **hiển thị** (không phải input) dùng `appSymbolLink` (`SymbolLinkDirective` trong `shared/directives/symbol-link.directive.ts`) để bấm được sang `/symbol-timeline/:symbol`:
  ```html
  <span [appSymbolLink]="p.symbol">{{ p.symbol }}</span>
  ```
- **Chỉ gắn khi mã định danh một dòng/thẻ trong danh sách** — người dùng đang chọn một trong nhiều.
- ⛔ **Tuyệt đối không gắn khi phần tử bao ngoài có `(click)` là hành động chính** (hàng nạp kế hoạch, thẻ chọn mã, kết quả tìm kiếm, ô tra cứu giá). Directive **nuốt** click của cha, nên gắn vào đó là **cướp mất** hành động người dùng thực sự cần. Build xanh, unit test xanh, chỉ bấm thật mới thấy.
  Cách rà trước khi gắn: từ dòng có mã, đọc ngược ~12 dòng xem thẻ cha có `(click)=` không.
- **Không gắn** khi mã nằm trong câu văn, trong `<option>`, trong tiêu đề nói về thứ đang mở sẵn, khi nó không phải mã cổ phiếu (chỉ số như VNINDEX), hoặc khi chỗ đó đã là link.
- **Trang đã có đường đi riêng tới timeline** (icon 📊 cạnh mã): hoặc gắn directive rồi **bỏ icon** (nếu icon đi cùng chỗ — như trang Vị thế), hoặc không gắn (nếu mã trỏ đi nơi khác — như Watchlist). Không để hai control cạnh nhau đi cùng một chỗ.
- Directive tự lo trợ năng (`role`, `tabindex`, Enter/Space) và tự tắt hoàn toàn khi mã rỗng. Mã rỗng thì click vẫn nổi lên cha.
- Bảng phân loại đầy đủ 77 chỗ hiển thị mã: [`docs/superpowers/plans/done/2026-08-10-dossier-symbol-links-and-timeline.md`](docs/superpowers/plans/done/2026-08-10-dossier-symbol-links-and-timeline.md).

## Tech Stack

- **Frontend:** Angular 19, standalone components, inline templates, Tailwind CSS, ngModel (template-driven forms)
- **Backend:** .NET 9, Clean Architecture (Domain → Application → Infrastructure → Api), MongoDB (Driver 3.6.0)
- **Shared directives:** `NumMaskDirective` (số có dấu phân cách), `UppercaseDirective` (uppercase symbol)
- **Pipes:** `VndCurrencyPipe` (format tiền VND)

## TDD (Test-Driven Development)

- **Bắt buộc viết unit test trước** khi thêm feature mới hoặc thay đổi business logic.
- Quy trình: **Red → Green → Refactor**
  1. Viết test cho behavior mong muốn (test fail)
  2. Implement code để pass test
  3. Refactor nếu cần
- **Backend tests:** xUnit + FluentAssertions + Moq, trong thư mục `tests/`
  - `InvestmentApp.Domain.Tests` — entity, value object tests
  - `InvestmentApp.Application.Tests` — command/query handler tests (Moq repositories)
  - `InvestmentApp.Infrastructure.Tests` — service tests (Moq dependencies)
- **Frontend tests:** Karma + Jasmine (`.spec.ts` files)
- Chạy `dotnet test` trước khi commit để đảm bảo tất cả tests pass.
- **Sau mỗi fix bug hoặc thêm feature:** chạy lại tests liên quan để verify không regression. Nếu sửa Domain → chạy `dotnet test tests/InvestmentApp.Domain.Tests`, sửa Application → chạy `dotnet test tests/InvestmentApp.Application.Tests`, sửa Infrastructure → chạy `dotnet test tests/InvestmentApp.Infrastructure.Tests`.

## Code Conventions

- Inline templates trong `@Component({ template: \`...\` })` — không dùng file `.html` riêng.
- Services nằm trong `core/services/`, shared code trong `shared/`.
- **Route mới (không có tham số) phải vào menu**: thêm một mục vào `NAV_GROUPS` trong `frontend/src/app/shared/nav/nav-config.ts` (hoặc vào `NAV_EXCLUDED_ROUTES` kèm lý do). Test `nav-config.spec.ts` đối chiếu với `app.routes.ts` nên thiếu là đỏ. Menu trái và danh sách "Thêm" của menu điện thoại đọc cùng cấu hình này (thanh dưới chỉ giữ cứng bốn trang chính), không viết mục menu cứng ở nơi khác; test `bottom-nav.component.spec.ts` đỏ nếu một trang trong cấu hình không vào được từ điện thoại.
- **Action REST mới (`[Http*]` trong controller người dùng) phải có tool MCP**: thêm tool rồi chuyển action sang `Covered` trong `tests/InvestmentApp.Api.Tests/Mcp/McpParityTests.cs`, hoặc khai vào `Excluded` kèm lý do (hoặc `Pending` kèm lát cắt PR). Test đối chiếu bằng reflection nên thiếu là đỏ, cùng hình dạng với `nav-config.spec.ts` đối chiếu `app.routes.ts`. Tool mới cũng phải vào `ReadTools`/`WriteTools` của `McpToolDiscoveryTests`.
- **Commit message bằng tiếng Việt có dấu đầy đủ**, rõ và cụ thể (VD: `fix(mcp): nhận tham số phẳng thay cho lớp bọc command`). Giữ prefix conventional-commit tiếng Anh (`feat`/`fix`/`docs`/`refactor`). UI text cũng tiếng Việt có dấu.

## Chế độ tối (mặc định)

- App mở ở chế độ tối (`html.dark`, ThemeService, script trong `index.html`). Màu sáng của Tailwind được ánh xạ toàn cục trong `frontend/src/styles/dark-theme.css`: **component mới dùng các class sẵn có** (`bg-white`, `bg-gray-50`, `text-gray-500/700`, `border-gray-200/300`, `bg-red-50`, `text-green-600`...) là tự đúng ở cả hai chế độ, hoặc dùng biến thể `dark:` (đã bật `darkMode: 'class'`).
- **Không** viết cứng màu sáng ngoài bảng ánh xạ (hex trong `styles: [...]` hoặc `style="..."`): nếu bắt buộc, thêm luật `html.dark ...` tương ứng vào `dark-theme.css`. Màu mới trong `dark-theme.css` phải đạt WCAG AA (test `dark-theme-contrast.spec.ts` đọc file này).
- Biểu đồ: lightweight-charts lấy màu từ `indicator-chart.theme.ts`; Chart.js dùng `chartjs-theme.ts` (đặt mặc định và dựng lại khi đổi chế độ). **Xem thử mọi giao diện mới ở chế độ tối trước khi commit.**

## Trước khi Commit

- **Cập nhật tài liệu liên quan** mỗi khi thay đổi code:
  - Thêm/sửa entity, API, route → update [`docs/business-domain.md`](docs/business-domain.md)
  - Thêm/sửa tính năng → update [`docs/features.md`](docs/features.md)
  - Thêm/sửa convention, directive, pipe → update `CLAUDE.md` (file này)
  - Release/bugfix → update [`frontend/src/assets/CHANGELOG.md`](frontend/src/assets/CHANGELOG.md)
- Không commit nếu tài liệu chưa đồng bộ với code.

- **Cập nhật architecture** — thêm/xóa service, controller, repository, feature page, shared component, external integration → update [`docs/architecture.md`](docs/architecture.md)
- **Cập nhật project context** — phát hiện bug pattern mới, hoàn thành improvement plan item, quyết định UX/architecture quan trọng → update [`docs/project-context.md`](docs/project-context.md)
- **Viết ADR cho quyết định quan trọng** — đổi schema, đổi contract cross-layer, đi ngược convention, có trade-off giữa ≥ 2 option → tạo file trong [`docs/adr/`](docs/adr/) theo [template](docs/adr/template.md). Chi tiết trigger xem [`docs/adr/README.md`](docs/adr/README.md). Skill `/ship` sẽ tự prompt ở Phase 1.3.
