# Quản trị ngân hàng đề TOEIC

Các đường dẫn dưới đây đi qua gateway với tiền tố `/assessment/api/v1`. Gateway bỏ `/assessment`. Quyền ghi và đọc chi tiết câu hỏi, nhóm câu dùng policy `ContentManager` hiện có (Admin, Teacher). Màn hình quản trị mới nằm trong khu vực Admin. Luồng học viên vẫn dùng DTO riêng, không nhận thêm trường đáp án hoặc bản dịch.

| Tài nguyên | Thao tác | Phản hồi thành công |
| --- | --- | --- |
| `/tests` | POST, PUT `/{id}`, PATCH `/{id}/status` | TestDetailDto |
| `/questions` | POST, PUT `/{id}` | QuestionDetailDto |
| `/questions` | PATCH `/{id}/status` | QuestionDto |
| `/passages` | GET danh sách, POST, PUT `/{id}` | Trang PassageDto hoặc một PassageDto |
| `/passages/{id}` | GET | PassageDetailDto kèm questions |
| Cả ba | DELETE `/{id}` | 204, xóa mềm |

Đề mới là `Draft`, câu mới là `Active`. PATCH nhận `{"status":"Active"}`, `Draft` hoặc `Archived`. Học viên chỉ thấy đề `Active` có `isActive=true`. Việc kiểm tra cấu trúc trước khi xuất bản và cập nhật trạng thái chạy trong cùng giao dịch khóa nội dung đề.

## Hợp đồng chỉnh sửa

- Triển khai Assessment trước giao diện. POST và PUT nhóm câu nhận thêm `contentTranslation`, câu hỏi nhận thêm `transcriptTranslation`. Client gửi cả nội dung gốc và bản dịch từ GET khi cập nhật. Giá trị bản dịch trống sẽ xóa bản dịch nếu nội dung gốc không chứa bản dịch gộp.
- Dữ liệu nhập kiểu cũ vẫn có thể dùng chuỗi gộp với `<translation_split>` cho nội dung hoặc `<hr>` cho transcript. Chỉ dùng một cách trong mỗi request. Không đổi schema cơ sở dữ liệu.
- GET `/passages` nhận thêm `Search` (tối đa 200 ký tự) để lọc theo tiêu đề, nội dung hoặc transcript trước khi phân trang. Dùng cùng `Part` và `TestId`, hoặc `BankOnly=true` với nhóm độc lập. `Page` bắt đầu từ 1, `PageSize` trong khoảng 1–100.
- PUT câu hỏi phải gửi `expectedVersion` lấy lúc mở form. Khi trả về HTTP 409 với `code=concurrency_conflict`, đọc lại chi tiết để người dùng đối chiếu trước khi sửa tiếp. Khi xóa đề, câu hỏi còn dùng trong bộ luyện tập sẽ được tách khỏi đề và tăng phiên bản.
- Lỗi nghiệp vụ dùng `ProblemDetails.code`, `detail` và `errors` nếu có. Đề chưa đủ điều kiện xuất bản trả về `test_not_publishable` kèm danh sách nguyên nhân. Nhóm còn câu hỏi trả về `passage_in_use` khi xóa hoặc chuyển đề/Part.
