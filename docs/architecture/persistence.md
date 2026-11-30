# PostgreSQL và EF Core

`ECMA.Infrastructure/Data/EcmaDbContext.cs` quản lý User, Event, AgendaItem và Registration. Mapping từng entity ở `Data/Configurations/`; repository ở `Repositories/`; migrations ở `Migrations/`. Chuỗi kết nối: `ConnectionStrings:ECMA`. Không commit credential.

Docker Compose dùng `postgres:18.3-alpine`. Đọc [README](../../README.md) để cấu hình `.env`. Startup thông thường không tự áp migration. Công cụ dotnet-ef 10.0.4 được pin tại `.config/dotnet-tools.json`.

## Migrations

```text
dotnet tool restore
dotnet ef migrations add FeatureName --project src/ECMA.Infrastructure --startup-project src/ECMA.Web --output-dir Migrations
dotnet ef migrations script --idempotent --project src/ECMA.Infrastructure --startup-project src/ECMA.Web
dotnet ef database update --project src/ECMA.Infrastructure --startup-project src/ECMA.Web
```

Review operations, snapshot và SQL trước khi áp dụng. Không sửa migration đã chia sẻ hoặc suy ra migration đã áp chỉ từ việc generate thành công. Đợt hoàn thiện 29/11/2026 không thay đổi schema nên không cần migration mới.

## Bất biến và giao dịch

Username lưu chữ thường với unique constraint. Registration có unique code và cặp Event/User, FK restrict và check constraints cho trạng thái, nguồn hủy, cặp trường điểm danh. Event có xmin concurrency token, check thời lượng/sức chứa/trạng thái/hủy/xóa; Agenda có check thời lượng và độ chính xác đến phút.

Khóa hàng Event tuần tự hóa đăng ký, tăng capacity, hủy, điểm danh và sửa/publish chương trình. Khóa User và đọc lại entity sau khi chờ khóa ngăn dùng role/status đã được cookie validation cache từ trước. Advisory lock quản trị bảo vệ Admin Active cuối cùng. Reservation mã đăng ký dùng advisory lock để xử lý mã trùng trước khi insert; unique constraint vẫn là lớp bảo vệ cuối.

Lưu timestamp UTC, hiển thị UTC+7. Văn bản chuẩn hóa NFC trước validation theo code point. Tìm kiếm chuỗi con không dùng wildcard do người dùng nhập. Trang lớn hợp lệ trả danh sách rỗng và không overflow offset.

## Seed và reset

`--seed` tạo Admin từ cấu hình; không ghi đè tài khoản đã có. `--seed-test` tạo dữ liệu SRS 7.1 với credential mẫu chỉ trong Development/Testing. `--reset-db` và test hook reset từ chối tên CSDL không chứa dev/test và từ chối môi trường vận hành.

Integration test tạo CSDL ecma_test_* riêng trên server của ECMA_TEST_CONNECTION_STRING rồi xóa đúng CSDL đó. Tài khoản cần CREATEDB. Dùng server dùng một lần; không trỏ vào môi trường vận hành. Mock không thay thế kiểm chứng race thật.
