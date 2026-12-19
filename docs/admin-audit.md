# Nhật ký quản trị theo service

Mở **Admin → Hệ thống → Audit Log** (`/admin/system/audit-log`) và chọn một dịch vụ. Mỗi dịch vụ chỉ truy vấn bảng `AdminAuditLogs` trong cơ sở dữ liệu của mình. Identity cung cấp tên hiện tại của người thực hiện theo ID. Nếu tra cứu tên thất bại, giao diện vẫn hiển thị ID.

| Dịch vụ | Các thay đổi được ghi |
| --- | --- |
| Identity | Tạo, sửa, đổi quyền, khóa và mở khóa, xóa mềm, khôi phục tài khoản, thu hồi phiên, xét đơn giáo viên và cập nhật cấu hình hệ thống |
| Classroom | Lớp, phân công, ghi danh, cơ sở, phòng, lịch, buổi học, điểm danh, tài liệu, bài tập, bảng điểm và bài đăng |
| Assessment | Các thao tác hiện có với đề, câu hỏi, đoạn văn, bộ luyện tập và liên kết câu hỏi |
| Content | Khóa học, chương, bài học, tài nguyên, video, khuyến mãi và số bản ghi mỗi lần lưu khi nhập nội dung |
| Payment | Mã giảm giá |
| Notification | Admin đánh dấu một hoặc tất cả thông báo của mình là đã đọc |

## Quyền và dữ liệu

- Các API đọc yêu cầu phiên đăng nhập trực tiếp có role `Admin`, `sub` là GUID hợp lệ, không có claim `scope` hoặc `act`. Quy tắc áp dụng cả cho lịch sử lịch học, buổi học, phòng mặc định và điểm danh.
- `AdminAuditInterceptor` ghi các thay đổi thuộc danh sách cho phép khi Admin gửi yêu cầu ghi qua controller. EF lưu nhật ký cùng lần lưu dữ liệu nghiệp vụ. Các thao tác thu hồi phiên và đánh dấu đã đọc dùng `ExecuteUpdate` nên ghi tường minh trong cùng giao dịch khi có hàng bị thay đổi.
- Chỉ lưu giá trị trước và sau của các trường cho phép. Với các trường khác như mật khẩu, liên kết tệp hay đáp án, nhật ký cập nhật chỉ báo trường đã thay đổi. Lý do khóa do Admin nhập là văn bản thuần, tối đa 500 ký tự. Tránh nhập bí mật hoặc dữ liệu riêng tư vào lý do.
- Trang chung chỉ có dữ liệu từ khi triển khai. Lịch sử chuyên biệt của Classroom tiếp tục đọc bảng cũ và có thể bao gồm thao tác của giáo viên. Tên hiển thị có thể thay đổi theo hồ sơ, ID trong nhật ký giữ nguyên.

## Khai báo audit khi thêm entity

Mỗi service đăng ký một lớp kế thừa `AdminAuditProfile` trong `Infrastructure/DependencyInjection.cs`. Cấu hình nằm ở `Infrastructure/Persistence/Interceptors/`. Khi ánh xạ API, `MapAdminAudit` đối chiếu profile với model EF trước khi nhận yêu cầu. Nếu một kiểu chưa được phân loại hoặc tên thuộc tính sai, service dừng khởi động và báo rõ vị trí cần sửa. Bước này không truy vấn cơ sở dữ liệu.

1. Dùng `Track<T>` để ghi từng thay đổi. Truyền danh sách thuộc tính được lưu giá trị bằng `nameof`, tiếp theo là các trường kỹ thuật cần bỏ qua. Trường mới ngoài hai nhóm này chỉ ghi `[changed]` khi cập nhật.
2. Dùng `Exclude<T>` khi không ghi riêng từng dòng, chẳng hạn token, outbox và dữ liệu nhập theo lô. Các lệnh `ExecuteUpdate` không đi qua change tracker nên phải xử lý audit tường minh nếu cần.
3. Đặt quy tắc nghiệp vụ tại service. Identity dùng `[AuditUserChanges]` để tách quản trị tài khoản khỏi sửa hồ sơ cá nhân. Content dùng `[AuditImport]` để ghi số lượng theo loại trong từng lần lưu và giữ thứ tự gốc khi sắp xếp chương, bài học. Assessment xử lý nội dung ngân hàng đề trong `ExamBankAuditProfile`.
4. Chạy test profile của service và kiểm tra cả trường hợp thiếu khai báo, quyền người thực hiện, giá trị nhạy cảm và giao dịch bị hủy.

## API qua gateway

Thay `{service}` bằng `identity`, `classroom`, `assessment`, `content`, `payment` hoặc `notification`.

- `GET /{service}/api/v1/admin/audit-logs` trả về `items`, `total`, `page`, `pageSize`. Mặc định trang 1, 20 dòng, tối đa 100 dòng mỗi trang. Lọc bằng `actorId`, `entityType`, `entityId`, `action`, `from` (bao gồm), `until` (loại trừ) và `search` (mã, loại đối tượng, thao tác hoặc lý do). Thời gian gửi theo ISO 8601 có múi giờ.
- `GET /{service}/api/v1/admin/audit-logs/{id}` trả thêm `previousValue`, `newValue` và `reason`.
- Danh sách có thể trả thêm `names`, ánh xạ ID sang họ tên hiện tại trên trang. Identity tra cả người thực hiện và tài khoản bị tác động. Năm dịch vụ còn lại gộp ID người thực hiện, gọi một lần tới Identity với quyền Admin của yêu cầu gốc. Nếu cả trang do người đang xem thực hiện thì dùng tên trong phiên.
- Đặt `AdminAudit:IdentityBaseUrl` trỏ trực tiếp tới Identity đáng tin cậy ở mạng nội bộ, không qua gateway. Cấu hình Development và Docker Compose đã có địa chỉ tương ứng. Không theo chuyển hướng, không chuyển cookie. Nếu thiếu cấu hình, lỗi hoặc quá một giây, danh sách vẫn trả về. Khi thiếu `names`, giao diện tra các ID chưa biết qua `GET /identity/api/v1/admin/audit-logs/actors?ids={id1}&ids={id2}` (tối đa 100 ID mỗi lần).
- Giao diện giữ danh sách theo dịch vụ, người xem và bộ lọc trong 15 giây. Lần ghi thành công trong Admin làm mới phạm vi liên quan. Nút **Làm mới** bỏ qua thời gian chờ.
- Chi tiết hiển thị giờ địa phương, múi giờ, mã nhật ký, mã đối tượng, người thực hiện, lý do nếu có và các trường được phép so sánh. Các trường chỉ có dấu `[changed]` được nhóm riêng. Nút **Làm mới** truy vấn lại danh sách ngay cả khi trang vừa được mở.

## Ngân hàng đề (ADM-12)

Assessment dùng lại `AdminAuditLogs` và `AdminAuditInterceptor`. `ExamBankAuditProfile` bổ sung thông tin ngay trong lần lưu của nghiệp vụ, sau bước loại bỏ cập nhật chỉ thay đổi thời gian hoặc phiên bản. Nếu kiểm tra bộ luyện tập thất bại sau khi lưu trong giao dịch, nhật ký cũng được hoàn tác. Không cần migration mới cho ADM-12.

| Đối tượng | Thao tác của Admin | Dữ liệu nhận diện |
| --- | --- | --- |
| `ToeicTest` | `Create`, `Update`, `ChangeStatus`, `Delete` | Mã, tên đề |
| `ToeicQuestion` | `Create`, `Update`, `ChangeStatus`, `Delete` | Trích câu hỏi hoặc lời thoại, Part, kỹ năng, số câu, ID đề và nhóm, chủ đề, độ khó, trạng thái, thứ tự, phiên bản và tùy chọn giải thích AI |
| `ToeicPassage` | `Create`, `Update`, `Delete` | Part, ID đề, tiêu đề và thứ tự |

- Khi xóa đề, bản ghi của đề có số câu và nhóm bị xóa hoặc giữ lại. Mỗi câu và nhóm bị ảnh hưởng có lịch sử riêng. `DetachFromTest` biểu thị chuyển từ đề sang ngân hàng độc lập, kể cả khi chuyển trực tiếp bằng form chỉnh sửa. Xóa câu ghi số liên kết bộ luyện tập đã gỡ.
- Các giá trị nhận diện có thể có ở cả hai phía. `QuestionPreview` trong `newValue` là trích đoạn nhận diện tối đa 240 ký tự. Các log mới lưu văn bản thuần trước và sau của các trường được phép như câu hỏi, phương án, giải thích, lời thoại, nội dung nhóm, bản dịch và mô tả đề. Giới hạn mỗi giá trị là 4.000 ký tự, kèm dấu ba chấm nếu cắt bớt. `ContentTranslation` và `TranscriptTranslation` tách riêng khỏi nguyên văn. Đáp án đúng, URL media, văn bản có dấu hiệu chứa liên kết hoặc thông tin xác thực và thay đổi không phân biệt được sau khi bỏ định dạng chỉ có dấu `[changed]`.
- Chi tiết câu hỏi có thể kèm `currentContext` tra theo ID, kể cả câu đã xóa mềm. Dữ liệu này gồm trích đoạn, Part, số câu, phiên bản, đề và nhóm hiện tại. Với log cũ chỉ đánh dấu thay đổi giải thích, có thể xem thêm giải thích hiện tại. Không suy ra giá trị trước hoặc sau từ dữ liệu hiện tại. Không có cách khôi phục văn bản đã bị loại bỏ khi ghi log cũ.
- Danh sách `GET /assessment/api/v1/admin/audit-logs` bổ sung `entityName` tùy chọn, dựng từ dữ liệu tại thời điểm ghi. Tên có thể thiếu ở bản ghi cũ. Bộ lọc `entityId` dùng ID đầy đủ. Tìm kiếm chung vẫn theo ID, loại, thao tác và lý do.
- Quyền CRUD của `ContentManager` không thay đổi. Chỉ thao tác của Admin trực tiếp được ghi vào nhật ký quản trị. Các lần đọc và hoạt động của giáo viên vẫn theo cơ chế log truy cập riêng.

## Triển khai và kiểm tra

Sao lưu dữ liệu và kiểm tra các migration còn chờ của từng dịch vụ trước khi áp dụng. Migration `20261219093000_AddAdminAuditLogs` tạo một bảng cùng ba chỉ mục trong mỗi cơ sở dữ liệu. Cần áp dụng cho cả sáu dịch vụ trước khi chạy phiên bản mới. Xem [hướng dẫn Docker](DOCKER_SETUP.md) và [script migration](../scripts/docker-migrate.sh). Ví dụ cho Identity dùng `docker compose --profile tools run --rm migrations Identity`. Nếu phải quay lại phiên bản ứng dụng cũ, có thể giữ bảng mới. Bước `Down` xóa bảng và toàn bộ lịch sử trong đó.

1. Trên dữ liệu thử nghiệm, khóa một tài khoản kèm lý do, mở lịch sử từ chi tiết tài khoản. Kiểm tra người thực hiện, thời gian, trạng thái trước và sau, lý do. Gửi lại trạng thái cũ và kiểm tra không có dòng trùng.
2. Sửa lịch, buổi học và điểm danh. Kiểm tra lịch sử tại lớp, tên học viên và thứ tự mới nhất trước. Xác nhận giáo viên vẫn điểm danh được nhưng không được đọc lịch sử.
3. Sửa câu hỏi, đổi thứ tự bài học, cập nhật mã giảm giá và đánh dấu thông báo đã đọc. Chọn lần lượt từng dịch vụ để đối chiếu dữ liệu. Kiểm tra không lộ đáp án hay đường dẫn tệp và thứ tự cũ đúng với giao diện trước khi sắp xếp.
4. Kiểm tra phân trang, khoảng ngày, bộ lọc và tình huống không có kết quả. Với token giáo viên, học viên và agent, kiểm tra API danh sách, chi tiết, tra tên và các API lịch sử của Classroom trả 403. Khi chưa xác thực, mong đợi 401.
5. Với giao dịch bị hủy, kiểm tra dữ liệu nghiệp vụ và nhật ký đều không được ghi. Thử lưu lại sau lỗi và kiểm tra mỗi thay đổi chỉ xuất hiện một lần.
