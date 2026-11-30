# ECMA — Quản lý sự kiện và hội nghị

ECMA là ứng dụng ASP.NET Core MVC trên .NET 10, Razor, PostgreSQL/EF Core và Tailwind CSS v4. Giao diện tiếng Việt. Sự kiện miễn phí; mỗi tài khoản đăng ký một suất cho chính mình.

Ba vai trò là Attendee, Organizer và Admin. Ứng dụng có tài khoản/hồ sơ, quản lý sự kiện và chương trình, tra cứu công khai, đăng ký/hủy đăng ký, quản lý người tham dự và thống kê, điểm danh, quản lý người dùng. Không có bán vé, thanh toán, Staff, email hoặc dashboard riêng. [SRS](docs/product/SRS_ECMA.md) và [use case](docs/product/ECMA_Use_Case.md) là nguồn yêu cầu.

## Chạy cục bộ

Cần .NET 10 SDK, PostgreSQL 18 hoặc Docker và Bun. Từ thư mục gốc:

```powershell
Copy-Item .env.example .env
# Điền POSTGRES_DB, POSTGRES_USER, POSTGRES_PASSWORD và ECMA_CONNECTION_STRING trong .env.
docker compose up -d postgres
dotnet tool restore
dotnet restore ECMA.sln
dotnet ef database update --project src/ECMA.Infrastructure --startup-project src/ECMA.Web
dotnet run --project src/ECMA.Web --launch-profile http
```

Mở http://localhost:5028. Development hỗ trợ HTTP cục bộ; môi trường vận hành yêu cầu HTTPS. Chuỗi kết nối dùng khóa `ConnectionStrings:ECMA` hoặc `ConnectionStrings__ECMA` từ môi trường. Startup cục bộ cũng đọc `ECMA_CONNECTION_STRING` từ file `.env` nếu cấu hình chưa có. Không commit `.env`.

Tạo Admin vận hành bằng cách đặt `Seed__AdminUsername`, `Seed__AdminFullName`, `Seed__AdminPassword` rồi chạy `dotnet run --project src/ECMA.Web -- --seed`. Không có mật khẩu Admin mặc định. Seed không ghi đè tài khoản đã tồn tại.

## Dữ liệu kiểm thử

Chỉ dùng trên CSDL dùng một lần có tên chứa `dev` hoặc `test`:

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Testing'
$env:ConnectionStrings__ECMA = 'Host=localhost;Database=ecma_test;Username=<user>;Password=<password>'
dotnet run --project src/ECMA.Web --no-launch-profile -- --seed-test
# Xóa toàn bộ dữ liệu của đúng CSDL kiểm thử đã cấu hình và seed lại:
dotnet run --project src/ECMA.Web --no-launch-profile -- --reset-db
```

Các tài khoản mẫu cùng mật khẩu **EcmaTest123**: `admin_test`, `admin_two`, `organizer_one`, `organizer_two`, `attendee_one`, `attendee_two`, `attendee_three`, `inactive_user`. Tài khoản cuối Inactive. Không dùng credential mẫu cho môi trường vận hành.

Seed có Draft, Conference thiếu/có chương trình, Published còn/đủ chỗ, đang diễn ra, Cancelled, Completed và Draft đã xóa; đăng ký có đủ nguồn hủy và trạng thái điểm danh. Chạy lại không ghi đè credential/quyền/trạng thái. Phiên đăng nhập lưu trong bộ nhớ của một tiến trình; khởi động lại ứng dụng yêu cầu đăng nhập lại.

## CSS và publish

```powershell
Set-Location src/ECMA.Web
bun install --frozen-lockfile
bun run build:css
# Hoặc bun run watch:css
Set-Location ../..
dotnet publish src/ECMA.Web -c Release -o .temp/publish
```

Nguồn CSS `Styles/app.css`, đầu ra được commit `wwwroot/css/app.css`. Publish tự chạy Bun và đưa CSS vào artifact. Docker có stage Bun riêng. `SkipCssBuild=true` chỉ dành cho pipeline đã build CSS trước, như Dockerfile của repo.

## Kiểm chứng và cấu trúc

```powershell
dotnet build ECMA.sln --no-restore
dotnet test ECMA.sln --no-build
```

Test PostgreSQL chỉ chạy khi có `ECMA_TEST_CONNECTION_STRING`; mỗi test dùng CSDL `ecma_test_*` riêng. Không đặt biến này thì các integration test được báo skipped. Hướng dẫn HTTP, Chrome/Edge, clock và hiệu năng ở [verification](docs/development/verification.md); kết quả và bảng đối chiếu ở [báo cáo hoàn thiện](docs/testing/COMPLETION_AUDIT.md).

- `src/ECMA.Domain`: thực thể, quy tắc và các hợp đồng BCL hiện có.
- `src/EMCA.Application`: use-case services và DTO. Giữ tên thư mục hiện hữu để tránh đổi đường dẫn ngoài nhu cầu nghiệp vụ.
- `src/ECMA.Infrastructure`: EF Core, repository, migrations, adapter và seed.
- `src/ECMA.Web`: MVC, cookie/antiforgery, ViewModel/Razor, CSS.
- `tests`: unit và integration test; `scripts/verify-*` kiểm tra web/trình duyệt/hiệu năng.

Thời gian lưu UTC, nhập/hiển thị UTC+7. Mật khẩu 8–32 code point, có chữ hoa ASCII, chữ thường ASCII và số, không có khoảng trắng; dùng Identity PasswordHasher.
