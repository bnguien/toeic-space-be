# Thông báo đẩy (FCM)

Notification service gửi thông báo tới điện thoại qua Firebase Cloud Messaging (FCM), kể cả khi app đang đóng. Đây là kênh bổ sung: danh sách thông báo lưu trong MySQL vẫn là nguồn dữ liệu chính, SignalR vẫn cập nhật khi app hoặc web đang mở.

## Luồng gửi

1. App đăng nhập xong thì gửi FCM token lên `PUT /notification/api/v1/devices`.
2. Có sự kiện mới, `CreateNotificationHandler` lưu thông báo, gửi SignalR cho từng người nhận, rồi đưa phần gửi FCM vào queue `notification-push`.
3. `PushNotificationsRequestedConsumer` đọc queue đó và gửi FCM. FCM chậm không làm trễ thông báo trong app.
4. Token mà FCM báo không còn dùng được (gỡ app, đổi token) bị xóa khỏi bảng `DeviceTokens`. Lỗi `SenderIdMismatch` không xóa token mà ghi log mức Error, vì thường do dùng nhầm khóa của project khác.
5. Identity thu hồi mọi phiên của người dùng (đổi hoặc đặt lại mật khẩu, khóa, xóa, đổi vai trò, admin thu hồi phiên) thì phát `UserSessionsRevokedIntegrationEvent`. Notification xóa các thiết bị đã đăng ký trước thời điểm đó.

Gửi FCM lỗi thì chỉ ghi log, không làm hỏng sự kiện và không gửi lại. Sự kiện được giao lại không gửi trùng, vì chỉ thông báo vừa được lưu mới được đẩy đi.

## API

Cả hai đều cần access token. Người dùng lấy từ JWT, không nhận từ body.

| Endpoint | Body | Kết quả |
|---|---|---|
| `PUT /api/v1/devices` | `{ "token": "<FCM token>" }` | `204`. Gọi lại nhiều lần vẫn an toàn. Token đang thuộc tài khoản khác thì chuyển sang tài khoản hiện tại. Mỗi tài khoản giữ 10 thiết bị đăng ký gần nhất |
| `DELETE /api/v1/devices` | `{ "token": "<FCM token>" }` | `204`. Chỉ xóa khi token còn thuộc tài khoản hiện tại |

App gọi `PUT` sau mỗi lần đăng nhập và mỗi khi FCM đổi token, gọi `DELETE` **trước khi** đăng xuất.

Phần `data` của mỗi thông báo đẩy gồm `notificationId`, `type`, và nếu có thì `relatedEntityId`, `navigationPath`. Ý nghĩa giống các trường cùng tên của `GET /api/v1/notifications`.

## Cấu hình

`FIREBASE_SERVICE_ACCOUNT_BASE64` để trống thì tắt FCM, các phần khác chạy bình thường. Có giá trị nhưng sai định dạng hoặc thiếu `project_id` thì service dừng ngay lúc khởi động và báo rõ tên cấu hình.

1. Firebase Console → **Project settings** → **Service accounts** → **Generate new private key**. Dùng đúng project có trong `google-services.json` của app. Lưu file **ngoài** thư mục repo.
2. Đổi file sang Base64 trên một dòng.

   PowerShell (chép thẳng vào clipboard):

   ```powershell
   [Convert]::ToBase64String([IO.File]::ReadAllBytes("C:\duong-dan\service-account.json")) | Set-Clipboard
   ```

   Linux:

   ```bash
   base64 -w0 service-account.json
   ```

3. Dán vào `FIREBASE_SERVICE_ACCOUNT_BASE64` trong `.env`.
4. Chạy migration, rồi build lại service:

   ```bash
   ./scripts/update-migrations.sh notification
   docker compose --profile notification up -d --build notification-api
   ```

Đây là khóa bí mật: không commit, không gửi qua chat. Nếu lộ thì xóa khóa trong Google Cloud Console rồi tạo khóa mới.

## Khi deploy

- Chạy migration **trước** khi chạy bản mới.
- Deploy cả Identity và Notification: Identity phát sự kiện thu hồi phiên. Nên chạy Notification trước để queue đã sẵn sàng.
- Máy chủ phải gọi được HTTPS tới `oauth2.googleapis.com` và `fcm.googleapis.com`.
- Cần tắt khẩn cấp: xóa giá trị `FIREBASE_SERVICE_ACCOUNT_BASE64` rồi tạo lại container.
