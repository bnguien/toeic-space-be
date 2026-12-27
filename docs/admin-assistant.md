# Trợ lý AI cho quản trị: hỏi số liệu, soạn thao tác, mở đúng trang

Admin chat tiếng Việt ở nút **Hỏi AI** hoặc trang `/admin/assistant`. SeasonedAgents (SA) hiểu câu hỏi, đọc số liệu qua
API của hệ thống và **soạn** thao tác. Trợ lý không tự thay đổi dữ liệu: admin xem thẻ rồi bấm **Xác nhận** thì Identity
mới gọi API thật, bằng phiên đăng nhập của chính admin đó. Trợ lý giáo viên: `teacher-assistant.md`.

## Luồng

```
FE ──JWT admin──▶ Identity /api/v1/admin/assistant/messages ──▶ SA (chọn chuyên viên, chọn thao tác)
SA ──token agent.read──▶ Gateway → API phân tích, site-map, actions/catalog, actions/preview (chỉ đọc)
FE ──JWT admin──▶ Identity /api/v1/admin/assistant/actions/execute { previewToken } ──▶ Gateway → service
```

1. SA gửi tên thao tác và tham số người dùng nói (tên lớp, email, ngày) tới `actions/preview`.
2. Identity tìm đúng đối tượng, kiểm tra điều kiện, trả thẻ: tóm tắt, từng thay đổi trước → sau, hạn dùng.
   Khớp nhiều đối tượng thì trả danh sách để chọn, không đoán.
3. Admin bấm **Xác nhận**. Identity dựng lại kế hoạch và so với thẻ: dữ liệu đã đổi thì từ chối, phải soạn lại.
4. Thao tác đảo ngược được sẽ kèm `undoToken` cho nút **Hoàn tác**.

Thẻ dùng một lần và hết hạn sau 10 phút; hoàn tác dùng được trong 1 giờ. Bấm lại thẻ đã dùng trả 410.

## Ba mức thao tác

| Mức | Cách làm |
|---|---|
| Nhẹ | Soạn thẻ, bấm Xác nhận |
| Cẩn thận | Như trên, thẻ nói rõ ảnh hưởng và có hoàn tác được không |
| Trên trang | Trợ lý chỉ mở đúng trang; không xác nhận trong chat được |

| Nhóm | Trong chat | Chỉ mở trang |
|---|---|---|
| Tài khoản | khoá, mở khoá, đăng xuất mọi thiết bị, sửa tên và số điện thoại | tạo, tìm, đổi vai trò, xoá, duyệt hồ sơ giáo viên, cài đặt |
| Lớp | tạo, mở, tạm dừng, kết thúc, sửa thông tin và sĩ số, gán hoặc gỡ giáo viên, thêm hoặc rút học viên | xoá lớp |
| Lịch | xếp lịch hằng tuần, thêm, dời, huỷ buổi, cho nghỉ nhiều ngày | |
| Khoá học, bán hàng | mở bán, lưu trữ, đổi giá, khuyến mãi, mã giảm giá | tạo khoá học |
| Đề thi | xuất bản, lưu trữ | soạn câu hỏi |
| Cơ sở | thêm cơ sở, phòng học | |

Danh sách đúng nhất luôn là `GET api/v1/agent/actions/catalog`. Trợ lý không đọc hồ sơ giáo viên, cài đặt và nhật ký:
các mục đó theo `AdminAuditApi.Policy`, chỉ admin mở trang xem. Không có thao tác gửi email hay tin nhắn hàng loạt.

## Endpoint (Identity, qua gateway thêm tiền tố `/identity`)

| Endpoint | Token | Ghi chú |
|---|---|---|
| `POST api/v1/admin/assistant/messages` | admin | `{ text, context }`, `context` tối đa 6 lượt gần nhất |
| `GET api/v1/admin/assistant/tasks/{id}` | admin | kết quả của một câu hỏi |
| `POST api/v1/admin/assistant/actions/execute` | admin, không nhận token agent | `{ previewToken }`; hoàn tác cũng gọi endpoint này với `undoToken` |
| `GET api/v1/agent/site-map` | agent.read | trang quản trị mà câu trả lời được dẫn link |
| `GET api/v1/agent/actions/catalog` | agent.read | thao tác và tham số |
| `POST api/v1/agent/token` | `X-Agent-Key` | đổi khoá lấy token ngắn hạn |

## Cấu hình

| Biến môi trường | Ý nghĩa |
|---|---|
| `AGENT_ACCESS_KEY_SHA256`, `AGENT_ACCESS_SUBJECT_ID` | khoá agent (chỉ lưu SHA-256) và tài khoản đứng tên khi trợ lý đọc dữ liệu |
| `SEASONED_AGENTS_BASE_URL` | địa chỉ SA mà Identity gọi tới |
| `SEASONED_AGENTS_CLIENT_KEY`, `SEASONED_AGENTS_TEACHER_CLIENT_KEY` | khoá tích hợp cửa admin và cửa giáo viên |
| `ASSISTANT_ACTIONS_GATEWAY_URL` | gateway nhìn từ Identity; để trống là tắt thao tác, chỉ còn hỏi đáp |
| `ASSISTANT_SITE_URL` | địa chỉ công khai của web, dùng cho link trong câu trả lời |

Giá trị thật chỉ nằm trong biến môi trường, không commit. SA phía bản chính là tổ chức `ORG-TOEICMAIN`, có khoá model
riêng. Script `SetupToeicMain.py` của SA ghi các khoá trên và phải chạy lại khi danh mục thao tác đổi.

## Thêm một thao tác

1. Khai báo trong `Assistant/Actions/Definitions`: tên, mức, mô tả một câu, tham số, câu ví dụ, hàm dựng kế hoạch.
2. Kế hoạch chỉ gọi API sẵn có qua gateway, để quyền, kiểm tra và nhật ký của service vẫn áp dụng.
3. Có đường quay lại thì khai báo `Undo`.
4. Thêm test trong `AdminActionTests`, rồi chạy lại script setup.
