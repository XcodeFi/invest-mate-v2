import { TOUR_ANCHORS } from './tour-anchors';

export interface TourStep {
  /** Giá trị `data-tour` của phần tử cần chỉ vào (luôn lấy từ TOUR_ANCHORS). */
  anchor: string;
  title: string;
  body: string;
  /** Trang nhiều tab: tab chứa mỏ neo này (tour hiện tab trước khi chỉ vào). Không có = luôn hiện. */
  tab?: string;
}

export interface TourDef {
  /** Đường dẫn trang (khớp một route trong app.routes.ts, không có dấu gạch đầu). */
  route: string;
  /** Tệp mã nguồn của component trang, tính từ src/app: spec kiểm mỏ neo được gắn ở đó. */
  page: string;
  title: string;
  /**
   * Mỏ neo chỉ hiện SAU khi dữ liệu trang tải xong (một trong các bước của tour). Có thì "Làm thử" đợi nó hiện rồi mới
   * mở tour, vì trang tải chậm hiện mỏ neo đầu trước phần còn lại vài giây và tour mở sớm bị cụt. Không có = mọi mỏ neo hiện ngay.
   */
  readyAnchor?: string;
  steps: TourStep[];
}

const A = TOUR_ANCHORS;

/**
 * Tour theo từng trang, mở CHỈ từ nút "Hướng dẫn trang này" trên trang đó (không bao giờ tự bật).
 * Mỗi bước nói khu vực này làm gì và việc tiếp theo cần làm.
 */
export const TOURS: Record<string, TourDef> = {
  'trade-plan': {
    route: 'trade-plan',
    page: 'features/trade-plan/trade-plan.component.ts',
    title: 'Kế hoạch giao dịch',
    steps: [
      {
        anchor: A.tradePlan.savedPlans,
        title: 'Kế hoạch đã lưu',
        body: 'Mọi kế hoạch bạn đã tạo nằm ở đây, lọc theo trạng thái. Bấm một dòng để mở lại và sửa. Muốn bắt đầu kế hoạch mới thì cứ điền form bên dưới.'
      },
      {
        anchor: A.tradePlan.setup,
        title: 'Thiết lập giao dịch',
        body: 'Nhập mã, giá vào, mức cắt lỗ và mục tiêu. Mức cắt lỗ là bắt buộc: đó là điểm bạn chịu sai, và mọi con số rủi ro bên phải đều tính từ nó.'
      },
      {
        anchor: A.tradePlan.exitStrategy,
        title: 'Chiến lược thoát lệnh',
        body: 'Quyết định trước khi vào lệnh: chốt lời ở đâu, bao nhiêu phần vị thế, và làm gì nếu giá đi ngược. Chế độ nâng cao cho phép vẽ kịch bản theo điều kiện giá.'
      },
      {
        anchor: A.tradePlan.discipline,
        title: 'Kỷ luật mua',
        body: 'Viết lý do đầu tư và những điều kiện làm lý do đó sai. Khi điều kiện xảy ra, đó là tín hiệu xem lại kế hoạch, không phải để hy vọng thêm.'
      },
      {
        anchor: A.tradePlan.sizing,
        title: 'Tính toán vị thế',
        body: 'Số cổ phiếu nên mua để nếu chạm cắt lỗ thì chỉ mất đúng mức rủi ro bạn đã chọn. Đây là gợi ý theo công thức, bạn quyết định con số cuối.'
      },
      {
        anchor: A.tradePlan.metrics,
        title: 'Chỉ số giao dịch',
        body: 'Tỷ lệ lời/lỗ (R) và các con số tóm tắt của kế hoạch. Kế hoạch có R quá thấp thường không đáng vào lệnh.'
      },
      {
        anchor: A.tradePlan.checklist,
        title: 'Checklist trước giao dịch',
        body: 'Rà từng mục trước khi lưu. Mục màu nghiêm trọng chưa đạt nghĩa là nên chờ. Xong thì bấm Lưu ở cuối khối này.'
      }
    ]
  },
  'risk-dashboard': {
    route: 'risk-dashboard',
    page: 'features/risk-dashboard/risk-dashboard.component.ts',
    readyAnchor: A.riskDashboard.health,
    title: 'Quản lý rủi ro',
    steps: [
      {
        anchor: A.riskDashboard.portfolioSelect,
        title: 'Chọn danh mục',
        body: 'Mọi con số trên trang này tính cho một danh mục. Chọn danh mục để xem rủi ro; đổi danh mục thì toàn bộ trang tính lại.'
      },
      {
        anchor: A.riskDashboard.health,
        tab: 'overview',
        title: 'Sức khỏe rủi ro',
        body: 'Điểm và các mục tính theo ngưỡng cố định của ứng dụng: sụt giảm từ đỉnh (8% và 15%), tỷ trọng một mã (20% và 30%), tương quan giữa các mã và việc vị thế đã có cắt lỗ hay chưa. Không phải giới hạn bạn đặt ở hồ sơ rủi ro. Mục nào báo nặng thì xử lý trước khi mở thêm vị thế.'
      },
      {
        anchor: A.riskDashboard.stopLoss,
        tab: 'overview',
        title: 'Trạng thái cắt lỗ',
        body: 'Số mức cắt lỗ đang hoạt động, số đã kích hoạt, và các vị thế gần mức cắt lỗ nhất. Vị thế gần mức cắt lỗ là chỗ cần xem trước.'
      },
      {
        anchor: A.riskDashboard.budget,
        tab: 'overview',
        title: 'Ngân sách rủi ro hôm nay',
        body: 'Số lệnh hôm nay so với số tối đa, lãi lỗ hôm nay so với giới hạn lỗ ngày, và trạng thái Bình thường hoặc Tạm khóa. Dừng mở lệnh mới chỉ khi trạng thái là Tạm khóa.'
      },
      {
        anchor: A.riskDashboard.stress,
        tab: 'profile',
        title: 'Mô phỏng stress test',
        body: 'Ước tính danh mục mất bao nhiêu nếu VN-Index giảm mạnh, dựa trên beta ước tính. Đây là mô phỏng để chuẩn bị tinh thần, không phải dự báo.'
      },
      {
        anchor: A.riskDashboard.profileSetup,
        tab: 'profile',
        title: 'Thiết lập hồ sơ rủi ro',
        body: 'Đặt các quy tắc cứng: rủi ro tối đa mỗi lệnh, tỷ trọng, số lệnh mỗi ngày. Kế hoạch giao dịch sẽ cảnh báo khi bạn vi phạm. Sửa xong bấm Lưu.'
      }
    ]
  },
  screener: {
    route: 'screener',
    page: 'features/screener/screener.component.ts',
    readyAnchor: A.screener.results,
    title: 'Sàng lọc cổ phiếu',
    steps: [
      {
        anchor: A.screener.criteria,
        title: 'Tiêu chí',
        body: 'Ngưỡng thanh khoản, giá, vốn hoá, ROE và xếp hạng sức mạnh. Mặc định đã hợp lý; chỉnh rồi bấm Lọc. Kết quả là danh sách theo tiêu chí, không phải khuyến nghị mua.'
      },
      {
        anchor: A.screener.preset,
        title: 'Chế độ Thị trường giảm',
        body: 'Một cú bấm đổi sang bộ tiêu chí khác: giữ lọc chất lượng, bỏ lọc xu hướng, thêm điều kiện P/E thấp hơn trung vị ngành. Chỉ áp dụng khi bạn bấm. Rẻ có thể rẻ hơn nữa, đây là danh sách theo dõi.'
      },
      {
        anchor: A.screener.market,
        title: 'Bối cảnh thị trường',
        body: 'Trạng thái VN-Index hiện tại. Chỉ để bạn đối chiếu, không loại mã nào. Khi thị trường nghịch, dòng gợi ý chế độ Thị trường giảm sẽ hiện ở đây.'
      },
      {
        anchor: A.screener.results,
        title: 'Mã đạt tiêu chí',
        body: 'Xếp theo bảng chữ cái, không có điểm số hay thứ hạng. Bấm So sánh dưới mã để xem định giá so với ngành; chọn mã rồi thêm vào watchlist hoặc gửi sang Bảng giá nhanh.'
      },
      {
        anchor: A.screener.excluded,
        title: 'Mã bị loại theo lý do',
        body: 'Số mã bị loại ở từng bước và vì sao, để bạn biết tiêu chí nào đang chặn nhiều nhất. Nới tiêu chí đó nếu danh sách quá ngắn.'
      },
      {
        anchor: A.screener.lookup,
        title: 'Vì sao mã X không có?',
        body: 'Nhập một mã để biết nó đạt hay bị loại và lý do cụ thể. Dùng khi bạn đang để mắt tới một mã mà không thấy trong danh sách.'
      }
    ]
  },
  'investment-tree': {
    route: 'investment-tree',
    page: 'features/investment-tree/investment-tree.component.ts',
    readyAnchor: A.investmentTree.scene,
    title: 'Cây đầu tư',
    steps: [
      {
        anchor: A.investmentTree.scene,
        title: 'Cây của bạn',
        body: 'Thân to theo lợi suất 12 tháng đã loại nạp/rút, cành rủ khi tháng này âm, lá đổi màu theo điểm kỷ luật, rễ theo bài học và review. Dòng chữ dưới tranh luôn in số thật; tranh không che được khoản lỗ nào.'
      },
      {
        anchor: A.investmentTree.panels,
        title: 'Các khối giải thích',
        body: 'Mỗi khối (thân, rễ, cành, lá, thời tiết) in con số chính xác điều khiển một phần của cây và nói một câu điều gì quyết định nó. Muốn biết vì sao cây trông như vậy thì đọc ở đây.'
      },
      {
        anchor: A.investmentTree.fruit,
        title: 'Quả theo tháng, quý, năm',
        body: 'Trái ngọt là lệnh bán đã chốt lãi, trái rụng là lệnh bán đã chốt lỗ (đã trừ phí và thuế). Đổi kỳ ở các nút Tháng, Quý, Năm thì số và tranh đổi cùng lúc. Trái xanh là vị thế đang lãi nhưng chưa chốt.'
      },
      {
        anchor: A.investmentTree.suggestion,
        title: 'Một việc tiếp theo',
        body: 'Chỉ một gợi ý, theo thứ tự cố định: cắt lỗ đang bị vượt, nhận xét lệnh đã đóng, review kế hoạch quá hạn, thói quen hôm nay, bài học tiếp theo. Đây không phải khuyến nghị mua bán.'
      }
    ]
  },
  'daily-routine': {
    route: 'daily-routine',
    page: 'features/daily-routine/daily-routine.component.ts',
    readyAnchor: A.dailyRoutine.history,
    title: 'Nhiệm vụ hàng ngày',
    steps: [
      {
        anchor: A.dailyRoutine.templates,
        title: 'Chọn mẫu nhiệm vụ',
        body: 'Mỗi mẫu là một quy trình khác nhau (ngày thường, cuối tuần, thị trường giảm...). Hệ thống gợi ý mẫu hợp hôm nay; bạn vẫn đổi được.'
      },
      {
        anchor: A.dailyRoutine.streak,
        title: 'Chuỗi ngày kỷ luật',
        body: 'Số ngày liên tiếp bạn hoàn thành các mục bắt buộc. Ngày không có lệnh vẫn tính nếu xong các mục bắt buộc.'
      },
      {
        anchor: A.dailyRoutine.checklist,
        title: 'Danh sách việc hôm nay',
        body: 'Tự bạn tick từng mục sau khi làm xong. Mục có nút dẫn thẳng tới trang liên quan, và bạn có thể ghi chú cho từng mục.'
      },
      {
        anchor: A.dailyRoutine.progress,
        title: 'Tiến độ',
        body: 'Phần trăm mục đã xong. Chuỗi ngày chỉ tăng khi mọi mục bắt buộc đã xong, nên hãy xem mục nào còn thiếu ở đây.'
      },
      {
        anchor: A.dailyRoutine.history,
        title: 'Lịch sử 30 ngày',
        body: 'Những ngày bạn đã hoàn thành và bỏ lỡ. Nhìn mẫu hình để biết ngày nào trong tuần bạn hay bỏ quy trình.'
      }
    ]
  },
  'symbol-timeline': {
    route: 'symbol-timeline/:symbol',
    page: 'features/symbol-timeline/symbol-timeline.component.ts',
    readyAnchor: A.symbolTimeline.chart,
    title: 'Dòng thời gian của mã',
    steps: [
      {
        anchor: A.symbolTimeline.range,
        title: 'Khoảng thời gian',
        body: 'Chọn khoảng xem (từ 1 tháng đến 5 năm). Biểu đồ, các mốc nhật ký, giao dịch, sự kiện và danh sách bên dưới đều đổi theo khoảng này.'
      },
      {
        anchor: A.symbolTimeline.groupBar,
        title: 'Nhóm chỉ báo',
        body: 'Mỗi nhóm bật một bộ chỉ báo trên biểu đồ (xu hướng, động lượng, khối lượng...). Chọn nhóm bạn đang cần đọc, không cần bật hết.'
      },
      {
        anchor: A.symbolTimeline.chart,
        title: 'Biểu đồ giá và các mốc',
        body: 'Giá của mã kèm các mốc T (giao dịch), J (nhật ký), E (sự kiện). Trỏ chuột vào một phiên có mốc để xem chi tiết.'
      },
      {
        anchor: A.symbolTimeline.fullscreen,
        title: 'Toàn màn hình',
        body: 'Phóng biểu đồ ra kín màn hình để xem kỹ hơn; khung Cách đọc của nhóm chỉ báo đang chọn nằm bên phải (trên màn hình hẹp là ngăn kéo phía dưới), đổi nhóm thì Cách đọc đổi theo. Biểu đồ giữ nguyên mức thu phóng và phần so sánh; bấm Thu nhỏ hoặc Esc để quay lại.'
      },
      {
        anchor: A.symbolTimeline.compareToggle,
        title: 'So với VN-Index',
        body: 'Bật để vẽ thêm đường VN-Index lên cùng biểu đồ. Cả hai đường đổi sang % thay đổi từ phiên đầu của khoảng đang xem, nên so được mã với thị trường trên một trục. Dưới biểu đồ có thêm ngăn sức mạnh tương đối: 100 là phiên đầu khoảng, lên trên 100 là mã đi mạnh hơn VN-Index kể từ đó. Mã VN-Index thì không có nút này.'
      },
      {
        anchor: A.symbolTimeline.compareCard,
        title: 'Thẻ So với thị trường',
        body: 'Lợi suất 20 và 60 phiên của mã so với VN-Index, sức mạnh tương đối, beta, tương quan và cách mã chạy những ngày VN-Index giảm hơn 1%. Mỗi số kèm số phiên n; thiếu dữ liệu thì ghi rõ chưa đủ dữ liệu. Câu tình huống ở cuối chỉ là bối cảnh, không phải khuyến nghị mua, bán hay chờ.'
      }
    ]
  }
};
