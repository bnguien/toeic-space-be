# Quản trị giáo viên, học viên và hệ thống

## Triển khai

- Áp dụng migration `20261219170000_AddTeacherApplicationsAndSettings` ở Identity và `20261219170000_AddCourseTeacher` ở Content trước khi chạy phiên bản mới. Kiểm tra trước thời gian tạo chỉ mục trên bảng Users. Tài khoản hiện có được giữ nguyên, khóa học cũ có `TeacherId = null`. Hai công tắc mặc định bật.
- Content gọi trực tiếp Identity để xác minh Admin và giáo viên trước khi thay đổi phân công, kể cả khi gỡ. Dùng `Identity:BaseUrl` hoặc địa chỉ Identity đã cấu hình ở `AdminAudit:IdentityBaseUrl`. Chỉ dùng đích nội bộ tin cậy. Không bật chuyển hướng. Admin mất quyền nhận 403. Khi không liên lạc được với Identity, thao tác trả 503 và không ghi thay đổi.
- Khi quay về ứng dụng cũ, có thể giữ các cột và bảng bổ sung. Sao lưu trước khi chạy Down vì sẽ mất đơn, phản hồi, cài đặt và phân công. Nhật ký đã ghi nằm ở bảng riêng.

## Chạy migration bằng PowerShell

Chọn một trong hai cách dưới đây. Sao lưu và xác nhận đúng máy chủ, tên hai cơ sở dữ liệu trước khi chạy. Các lệnh EF sẽ build dự án. Cả hai migration đã có trong mã nguồn, không cần tạo lại.

### EF Core trên máy

Dùng .NET SDK 10 và dotnet-ef 9.0.11. Trong cùng cửa sổ PowerShell, thiết lập `ConnectionStrings__IdentityDatabase` và `ConnectionStrings__ContentDatabase` từ nơi lưu cấu hình an toàn. Nếu chạy ngoài Docker, phải dùng địa chỉ và cổng MySQL truy cập được từ máy này. Identity cũng có thể lấy cấu hình từ appsettings hoặc user secrets. Factory của Content yêu cầu biến môi trường.

```powershell
Set-Location D:\PBL6\toeic-space-be
$identity = 'src/Services/Identity/ToeicSpace.Identity'
$content = 'src/Services/Content/ToeicSpace.Content.Infrastructure'
$identityArgs = @('--project', "$identity.Infrastructure", '--startup-project', "$identity.API", '--context', 'IdentityDbContext')
$contentArgs = @('--project', $content, '--startup-project', $content, '--context', 'ContentDbContext')
$identityTarget = '20261219170000_AddTeacherApplicationsAndSettings'
$contentTarget = '20261219170000_AddCourseTeacher'
dotnet ef migrations list @identityArgs
if ($LASTEXITCODE) { throw 'Không đọc được lịch sử Identity' }
dotnet ef migrations list @contentArgs
if ($LASTEXITCODE) { throw 'Không đọc được lịch sử Content' }
```

Đọc danh sách từng DB. Nếu đích đã được áp dụng, bỏ qua DB đó. Không chỉ định đích cũ khi DB đã có migration mới hơn vì EF có thể chạy Down. Nếu chưa xác nhận được trạng thái kết nối hoặc lịch sử, dừng trước khi cập nhật.

Tạo SQL để rà soát riêng. Ví dụ này giả sử cả hai DB đều vừa áp dụng `AddAdminAuditLogs`. Nếu khác, thay mốc đầu bằng ID migration cuối đã áp dụng của từng DB, dùng `0` cho DB trống. Chọn tên tệp mới nếu cần giữ bản SQL cũ.

```powershell
$previous = '20261219093000_AddAdminAuditLogs'
dotnet ef migrations script $previous $identityTarget @identityArgs --output "$env:TEMP\identity-admin.sql"
if ($LASTEXITCODE) { throw 'Không tạo được SQL Identity' }
dotnet ef migrations script $previous $contentTarget @contentArgs --output "$env:TEMP\content-admin.sql"
if ($LASTEXITCODE) { throw 'Không tạo được SQL Content' }
```

Sau khi xem SQL, dùng các lệnh sau để áp dụng các migration còn thiếu đến đúng đích. Nếu đã triển khai bằng SQL riêng thì chỉ kiểm tra lại lịch sử. Hai DB cập nhật độc lập. Nếu một bước thất bại, kiểm tra lịch sử và schema thực tế trước khi tiếp tục.

```powershell
dotnet ef database update $identityTarget @identityArgs
if ($LASTEXITCODE) { throw 'Cập nhật Identity thất bại' }
dotnet ef database update $contentTarget @contentArgs
if ($LASTEXITCODE) { throw 'Cập nhật Content thất bại' }
dotnet ef migrations list @identityArgs
dotnet ef migrations list @contentArgs
```

### Docker Compose

Dùng cấu hình Compose của repo nếu chạy DB trong Docker. Script `scripts/docker-migrate.sh` cài công cụ và build trong container, rồi áp dụng **tất cả migration đang chờ đến bản mới nhất** của service. Không truyền thêm ID migration cho script.

```powershell
Set-Location D:\PBL6\toeic-space-be
docker compose --profile identity --profile content up -d --wait identity-db content-db
if ($LASTEXITCODE) { throw 'MySQL chưa sẵn sàng' }
docker compose --profile tools run --rm migrations Identity
if ($LASTEXITCODE) { throw 'Cập nhật Identity thất bại' }
docker compose --profile tools run --rm migrations Content
if ($LASTEXITCODE) { throw 'Cập nhật Content thất bại' }
```

Kiểm tra `__EFMigrationsHistory` ở mỗi DB. Identity cần có `TeacherApplications`, `SystemSettings` với bản ghi ID 1 và chỉ mục mới trên `Users`. Content cần có `Courses.TeacherId` cho phép null và chỉ mục trên `TeacherId, UpdatedAt, Id`.

## API

Các đường dẫn dưới đây đã gồm tiền tố gateway. Các API quản trị mới chỉ nhận Admin trực tiếp. Không dùng quyền agent của API analytics.

| Phương thức và đường dẫn | Hợp đồng |
| --- | --- |
| GET /identity/api/v1/me/teacher-application | Học viên hoặc giáo viên xem trạng thái và phản hồi gần nhất. `open` là trạng thái nhận đơn, `isTeacher` phản ánh vai trò hiện tại trong Identity |
| POST /identity/api/v1/me/teacher-application | Học viên hoạt động, đã xác minh gửi `statement` tối đa 1.500 ký tự. Một đơn chờ tại một thời điểm |
| GET /identity/api/v1/admin/teacher-applications | `status` là Pending, Approved hoặc Rejected. Lọc `search`, `page`, `pageSize` tối đa 50 |
| PUT /identity/api/v1/admin/teacher-applications/{id}/decision | `approve` và `note` tối đa 500 ký tự. Từ chối phải ghi lý do. Xét lại đơn đã xử lý trả 409 |
| GET, PUT /identity/api/v1/admin/settings | Gửi đủ `version`, `allowEmailRegistration`, `allowTeacherApplications`, `teacherInstructions` tối đa 500 ký tự. Phiên bản cũ trả 409 |
| GET /identity/api/v1/admin/teachers/directory | Lặp tham số `ids` tối đa 50 lần. Trả ID, họ tên và điều kiện phân công hiện tại |
| GET /identity/api/v1/admin/teachers/eligibility | Content kiểm tra Admin còn hoạt động và `teacherId` đủ điều kiện. Bỏ qua ID khi gỡ giáo viên |
| GET /identity/api/v1/admin/users | `compact=true` bỏ số điện thoại và hoạt động gần nhất khỏi dữ liệu hiển thị. Chọn `sort=Name` để tránh tra bảng phiên |
| PUT /identity/api/v1/admin/users/{userId}/role | Gửi `role` và `expectedRole`. Trả 409 nếu vai trò ban đầu đã đổi. Client cũ có thể bỏ qua `expectedRole` |
| GET /content/api/v1/admin/teacher-courses | Lọc `search`, `teacherId` hoặc `unassigned=true`, `page`, `pageSize` tối đa 50 |
| PUT /content/api/v1/admin/teacher-courses/{courseId} | Gửi `expectedVersion` và `teacherId`. Giá trị null gỡ phân công. Khóa lưu trữ hoặc sai phiên bản trả 409 |
| GET /assessment/api/v1/admin/student-performance | Lặp `ids` tối đa 50 lần, `days` bằng 7, 30 hoặc 90. Chỉ trả nhóm có lượt làm bài |

Duyệt đơn, đổi vai trò, ghi outbox, ghi audit và thu hồi refresh token dùng chung giao dịch Identity. Access token đã cấp có thể còn hiệu lực đến khi hết hạn. Đóng nhận đơn không ảnh hưởng các đơn đã gửi. Tắt đăng ký email không chặn đăng nhập, xác minh tài khoản đã đăng ký hoặc Admin tạo tài khoản.

Mỗi khóa có tối đa một giáo viên phụ trách. Phân công này không tự cấp quyền sửa nội dung, không thay thế phân công lớp. Nếu giáo viên bị khóa hay đổi vai trò sau đó, dòng phân công cũ vẫn còn và trang hiển thị cảnh báo.

Báo cáo học viên là truy vấn quản trị theo ID, tách khỏi bộ chỉ số tổng hợp ẩn danh trong [analytics-catalog](analytics-catalog.md). Lọc theo StartTime trong khoảng UTC từ thời điểm hiện tại trừ số ngày đến trước thời điểm hiện tại. Đếm mọi lượt bắt đầu. Chỉ cộng số câu và câu đúng của lượt Completed. Điểm cao nhất chỉ lấy FullTest có đề và điểm quy đổi dương. Không trả đáp án hoặc lựa chọn của học viên.
