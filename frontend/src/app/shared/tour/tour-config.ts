import { TOUR_ANCHORS } from './tour-anchors';

export interface TourStep {
  /** Giá trị `data-tour` của phần tử cần chỉ vào (luôn lấy từ TOUR_ANCHORS). */
  anchor: string;
  title: string;
  body: string;
}

export interface TourDef {
  /** Đường dẫn trang (khớp một route trong app.routes.ts, không có dấu gạch đầu). */
  route: string;
  /** Tệp mã nguồn của component trang, tính từ src/app: spec kiểm mỏ neo được gắn ở đó. */
  page: string;
  title: string;
  steps: TourStep[];
}

const A = TOUR_ANCHORS;

/**
 * Tour theo từng trang, mở CHỈ từ nút "Hướng dẫn" trên trang đó (không bao giờ tự bật).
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
  }
};
