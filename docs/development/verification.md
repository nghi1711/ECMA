# Kiểm chứng ECMA

Chạy từ gốc repo với .NET 10 SDK, PostgreSQL và Bun. Không coi build thành công hoặc test skipped là bằng chứng nghiệp vụ đã đạt.

## Build và test

```powershell
dotnet tool restore
dotnet restore ECMA.sln
dotnet build ECMA.sln --no-restore
$env:ECMA_TEST_CONNECTION_STRING = 'Host=localhost;Port=5432;Database=postgres;Username=<test user>;Password=<password>'
dotnet test ECMA.sln --no-build
```

Test PostgreSQL tạo CSDL ecma_test_* riêng, áp migrations rồi xóa đúng CSDL đó; tài khoản cần CREATEDB. Chỉ dùng server thử nghiệm. Không đặt biến kết nối thì integration test được báo skipped. Domain.Tests gồm domain/application, session và integration; Application.Tests kiểm tra grammar query/Unicode; E2E.Tests còn là placeholder, kiểm tra E2E thực tế dùng script bên dưới.

## Web và đồng hồ kiểm thử

Tạo CSDL riêng có tên chứa dev/test. Đặt các biến rồi chạy server:

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Testing'
$env:ConnectionStrings__ECMA = 'Host=localhost;Database=ecma_test_web;Username=<test user>;Password=<password>'
$env:TestHooks__Enabled = 'true'
$env:TestHooks__Token = '<random local test token>'
dotnet run --project src/ECMA.Web --no-launch-profile -- --seed-test
dotnet run --project src/ECMA.Web --no-launch-profile --urls http://127.0.0.1:5028
```

Test hooks mặc định tắt, chỉ cho Development/Testing với token không rỗng. Bật trong môi trường khác làm startup thất bại. POST /__test/clock nhận instant ISO 8601, advanceMinutes hoặc reset=true; POST /__test/reset đặt lại đúng CSDL thử nghiệm đã cấu hình và seed. Header X-Test-Token bắt buộc; token sai/tắt trả 404. Không có run-jobs vì Completed được suy ra, không cần worker.

Trong terminal khác:

```powershell
$env:ECMA_TEST_TOKEN = '<same local test token>'
$env:ECMA_HTTP_URL = 'http://127.0.0.1:5028'
python scripts/verify-http.py
npm.cmd install --prefix .temp/browser playwright --ignore-scripts
node scripts/verify-browser.cjs
```

Hai script reset CSDL thông qua hook: chỉ trỏ vào server dùng một lần và chạy tuần tự. HTTP kiểm tra cookie/antiforgery, vai trò, hidden/not-found, dữ liệu sai, Unicode/encoding, vòng đời, quyền quản trị, thu hồi phiên và mốc idle. Browser script dùng Chrome/Edge đã cài; kiểm tra CSS, 1024px, luồng và pageerror. Ảnh lưu .temp/browser-results; không commit runtime artifact.

## CSS, publish và migrations

```powershell
Set-Location src/ECMA.Web
bun install --frozen-lockfile
bun run build:css
Set-Location ../..
dotnet publish src/ECMA.Web -c Release -o .temp/publish
docker build -t ecma-local .
dotnet ef migrations has-pending-model-changes --project src/ECMA.Infrastructure --startup-project src/ECMA.Web --no-build
```

Publish tự build CSS và chứa wwwroot cùng danh mục địa điểm. Docker build CSS ở stage Bun riêng. Không dùng SkipCssBuild nếu pipeline chưa build CSS. Mỗi thay đổi schema cần migration được review trước khi áp; kiểm tra migration history thật sau khi áp.

## Hiệu năng NFR-05

Dùng CSDL dev/test mới trống đã áp migrations và seed Admin bằng --seed. Nạp scripts/performance-fixture.sql bằng psql với ON_ERROR_STOP=1; script từ chối CSDL không có dev/test hoặc đã có Event. Kết quả phải đúng 1000 Event và 10000 Registration. Chạy server riêng không bật hooks trên CSDL này:

```powershell
$env:ECMA_HTTP_URL = 'http://127.0.0.1:5030'
python scripts/verify-performance.py
```

Script warmup rồi tạo 10 client riêng, mỗi client 10 yêu cầu. Tiêu chí ≥95/100 phản hồi trong 3 giây. Ghi CPU/RAM, hệ điều hành, PostgreSQL, cấu hình runtime và mạng cùng kết quả; số đo local không phải cam kết môi trường vận hành.

## Review

Rà git diff --check, toàn bộ diff và file mới; đối chiếu FR/BR/quyền/thứ tự lỗi. Kiểm tra persisted state và race ở PostgreSQL. Dừng server/container do phiên kiểm thử tạo sau khi xong; không reset/drop CSDL người dùng.

Báo cáo mới nhất: [COMPLETION_AUDIT.md](../testing/COMPLETION_AUDIT.md). Các tài liệu TV5 cũ là snapshot lịch sử, không thay thế báo cáo hiện hành.
