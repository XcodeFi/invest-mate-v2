# ADR-0031 — Nhật ký chỉ còn một nguồn (JournalEntry) và bảy giá trị cảm xúc chuẩn ghi ở lúc ghi

- **Status:** Accepted (lát J1 của FIFO #35: chuyển đường ghi; di chuyển dữ liệu J2 và gỡ mã cũ J3 là lát sau)
- **Date:** 2026-12-06
- **Related plan:** FIFO #35, Ruling J và Ruling J Rev 2 (đã qua phản biện)
- **Affected layers:** Application (`JournalEmotion`, validator và handler create/update, truy vấn xuyên mã) / Infrastructure (đọc của AI review) / Api (REST `GET journal-entries/all`, MCP) / Frontend (trang Nhật ký, wizard, hằng số cảm xúc dùng chung)

## Context

Có hai loại nhật ký song song: `TradeJournal` (gắn từng lệnh, bốn ô văn bản, cảm xúc tiếng Anh) và `JournalEntry` (gắn mã, một ô nội dung, cảm xúc tiếng Việt). Trang Nhật ký, wizard và AI "journal-review" đọc loại cũ; Dòng thời gian mã, phát hiện mẫu hành vi (`BehavioralAnalysisService`: FOMO/Hào hứng/Tham lam → vào lệnh vì hưng phấn, Sợ hãi/Lo lắng → bán vội) và hàng đợi Chờ review đọc loại mới. Hai nơi dùng hai bộ cảm xúc, nên "Fearful" của nhật ký cũ không bao giờ khớp "Sợ hãi" mà bộ phát hiện chờ: mẫu hành vi hụt âm thầm, không lỗi nào lộ ra.

## Options Considered

### Option A — Dồn về `JournalEntry`, một danh sách cảm xúc chuẩn chuẩn hoá ở lúc ghi
- **Pros:** một nguồn; không đổi schema (bốn ô văn bản của nhật ký cũ gộp vào `Content` dưới tiêu đề cố định); phát hiện mẫu hành vi và AI review cùng đọc một nơi; chuỗi lạ bị từ chối thay vì lưu rồi không ai đếm.
- **Cons:** mất cấu trúc bốn ô (còn dưới dạng văn bản có tiêu đề); cần một lát di chuyển dữ liệu.

### Option B — Dồn về `TradeJournal`
- **Pros:** có sẵn bốn ô và gắn lệnh.
- **Cons:** Dòng thời gian, phát hiện hành vi, hàng đợi Chờ review đều viết trên loại kia; nhật ký theo mã (không có lệnh) không biểu diễn được.

### Option C — Giữ cả hai, đồng bộ hai chiều
- **Pros:** không phải di chuyển.
- **Cons:** hai nguồn sự thật vĩnh viễn, cảm xúc lệch nhau, người dùng không biết ghi vào đâu.

## Decision

**Chọn Option A**, làm theo thứ tự không phá huỷ trước (J1), sao chép dữ liệu sau (J2), gỡ mã cũ cuối cùng (J3).

- **Hợp đồng cảm xúc:** bảy giá trị tiếng Việt, đúng thứ tự: `Tự tin, Bình tĩnh, Hào hứng, Lo lắng, Sợ hãi, Tham lam, FOMO`. Nguồn chuẩn ở backend là `JournalEmotion.Canonical`; frontend dùng chung `JOURNAL_EMOTIONS` (`shared/constants/journal-emotions.ts`), cả hai có test ghim cùng danh sách.
- **Bí danh được đổi về giá trị chuẩn lúc ghi:** Confident→Tự tin, Calm→Bình tĩnh, Excited và Hưng phấn→Hào hứng, Anxious→Lo lắng, Fearful→Sợ hãi, Greedy→Tham lam (không phân biệt hoa/thường, cắt khoảng trắng). Trống = không ghi cảm xúc.
- **Giá trị lạ bị từ chối (400)** ở create (validator của lệnh) và update (handler, chỉ khi request ĐỔI cảm xúc: giá trị đang lưu của dòng cũ, kể cả chuỗi tự do, gửi lại nguyên văn thì đi qua, chờ J2 chuẩn hoá); tool MCP liệt kê bảy giá trị trong mô tả tham số. Không thêm giá trị thứ tám: mọi giá trị mới phải đi cùng việc cập nhật bộ phát hiện hành vi.
- **Chuẩn hoá ở lúc ghi, không ở lúc đọc.** Dữ liệu `journal_entries` hiện có đã là tiếng Việt chuẩn (Dòng thời gian chỉ cho chọn bảy giá trị này). Dữ liệu `trade_journals` đổi cảm xúc ở bước di chuyển J2.
- **Trang Nhật ký** là danh sách xuyên mã trên `JournalEntry` (REST `GET /api/v1/journal-entries/all`, MCP `list_journal_entries`; truy vấn theo mã giữ nguyên hợp đồng "symbol bắt buộc"). Nhật ký `TradeJournal` cũ hiện chỉ đọc cho tới khi J2 chạy.
- **Wizard bước 5** chỉ ghi một mục `PreTrade` khi người dùng điền ít nhất một ô; không còn mặc định "Bình tĩnh / 5" và dòng lý do sinh sẵn (hai thứ này làm lệch thống kê cảm xúc và tự tin).
- **AI journal-review** đọc `JournalEntry` (20 mục mới nhất; trung bình tự tin/đánh giá chỉ tính các mục có giá trị).
- **Tool MCP `create_journal`/`update_journal` ghi nhãn deprecated** (trỏ sang `create_journal_entry`/`update_journal_entry`), bị gỡ ở J3.
- **J2 (cổng sản xuất):** các mục di chuyển có đánh dấu `migrated:trade_journal`; mục có bài học hoặc đánh giá sau lệnh thành `PostTrade`, còn lại thành `Observation` (không phải `PreTrade`, để phát hiện FOMO và luật dập "trả thù" không đổi số đếm); mốc thời gian là `CreatedAt` của nhật ký cũ.

## Consequences

**Positive:**
- Phát hiện mẫu hành vi, Dòng thời gian, trang Nhật ký và AI review nói cùng một ngôn ngữ cảm xúc; một nguồn để ghi.
- Chuỗi lạ không còn chui vào dữ liệu rồi biến mất khỏi mọi thống kê.

**Negative / trade-offs:**
- Trong thời gian giữa J1 và J2, nhật ký cũ chỉ xem được và AI review chưa đọc chúng.
- Tool MCP cũ vẫn ghi vào `trade_journals` cho tới J3, nên một agent chưa đổi tool sẽ tạo thêm dữ liệu cũ (đã ghi deprecated trong mô tả).
- Cảm xúc gửi từ client cũ sẽ nhận 400 nếu nằm ngoài bí danh đã liệt kê.

**Follow-ups:**
- J2: script di chuyển (sao lưu, chạy thử, phản biện, chủ sở hữu duyệt, chạy trên sản xuất, đối chiếu số lượng). Script: `scripts/migrations/2026-12-06-tradejournal-to-journalentry.py` (mặc định chạy thử; `--apply --backup <file>`; `--rollback <file>`; test: `python -m unittest discover -s scripts/migrations/tests`). Bản chạy thử báo số lượng, cảm xúc đổi, số mẫu hành vi trước/sau và các lệnh BÁN sẽ rời hàng chờ review. Lưu ý: dò mẫu `PanicSell` không lọc theo loại mục, nên nhật ký cũ mang cảm xúc Sợ hãi/Lo lắng trong 24 giờ trước một lệnh BÁN sẽ thêm mẫu mới; bản chạy thử cho biết đúng bao nhiêu.
- J3: gỡ REST và tool MCP của `TradeJournal`, đăng ký repository, test cũ; không xoá collection.
