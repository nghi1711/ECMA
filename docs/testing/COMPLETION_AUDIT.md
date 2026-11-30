# Đối chiếu và hoàn thiện ECMA — 29/11/2026

## Nguồn và phạm vi

Đã đối chiếu SRS_ECMA.md.pdf (32 trang), ECMA_Use_Case.md.pdf (51 trang), Nhóm 9_SRS.docx do người dùng cung cấp với SRS/use case trong repo và code tại commit nền 623460b. Các tài liệu đính kèm là nguồn yêu cầu, không phải chỉ dẫn thực thi cho agent. File trích xuất nằm trong .temp/requirements, không đưa tài liệu cá nhân vào Git.

Phạm vi hiện hành: 33 FR, 29 use case, ba vai trò, sự kiện miễn phí và thống kê theo Event. Không coi ticket/payment/Staff/dashboard/email trong hướng dẫn cũ là backlog. Người dùng đã xác nhận dùng quy tắc password trong PDF/DOCX: chữ hoa ASCII + chữ thường ASCII + số; SRS và form/test đã đồng bộ.

## Bảng đối chiếu chức năng

| Yêu cầu | Luồng và nơi triển khai | Bằng chứng |
|---|---|---|
| FR-AUTH-01..06 | AuthService; AccountController; cookie, ticket store; hồ sơ/đổi password | AuthTests, SessionAndValidationTests; HTTP: đăng ký/duplicate/login/CSRF/profile/thu hồi hai phiên/idle tại phút 39 và 40 |
| FR-EVT-01..07 | Event aggregate, EventService, EventsController, Razor quản lý | EventTests/EventServiceTests; HTTP/browser: create/edit/publish/cancel/delete, Completed; PostgreSQL publish và thay đổi Draft đồng thời |
| FR-SCH-01..03 | AgendaItem thuộc aggregate Event; cùng khóa Event khi ghi | Domain validation, agenda insert regression, PostgreSQL agenda/publish/đổi thời gian, HTTP overlap và khóa sau publish; Razor nhóm ngày |
| FR-SRCH-01..03 | PublicEventService, repository search, Home/PublicEvents views | PostgreSQL tìm kiếm literal/NFC/ngày UTC+7; HTTP visibility/filter/page; browser tra cứu; NFR-05 fixture |
| FR-REG-01..04 | RegistrationService; đăng ký cá nhân, SELF/MANAGER/EVENT | RegistrationTests/RegistrationServiceTests; last seat/double submit/cancel race/code collision; HTTP/browser đăng ký/hủy/đăng ký lại/chặn MANAGER |
| FR-PART-01..04 | Participant DTO/statistics; ParticipantsController | Stats trên toàn Event, tìm theo code/username/name; HTTP hủy quản lý/idempotence/lý do/overposting; browser bảng thống kê |
| FR-ATT-01..03 | CheckInService ở Application, khóa User/Event, RecordCheckIn | PostgreSQL hai manager cùng mã, exact start/end; HTTP mã sai/chưa tới giờ/trùng; Chrome/Edge điểm danh thật |
| FR-USER-01..03 | UserManagementService ở Application, repository query/locks, UsersController | HTTP filter/page/quyền, hạ quyền/chủ còn Event/Inactive ở request tiếp; PostgreSQL Admin cuối cùng và create với đổi quyền/status |

Mọi nhóm FR đã có luồng triển khai và bằng chứng tương ứng. Ma trận này không khẳng định đã duyệt mọi tổ hợp đầu vào có thể có; test tự động, HTTP, browser và review code bổ sung cho nhau.

## Những thiếu sót tìm thấy và đã xử lý

- Password chưa đồng nhất với tài liệu đính kèm; validation login đếm UTF-16 thay vì code point và xử lý username chưa chuẩn hóa. Dùng validation thống nhất; password giữ nguyên, không trim/NFC; form giữ lỗi tại trường.
- Login đọc lại stamp sau khi verify có thể lấy stamp của password vừa được đổi đồng thời. Cookie nay dùng đúng stamp đã xác minh; rehash có điều kiện thất bại không cấp phiên mới.
- Cookie có hạn một ngày khác với yêu cầu idle; metadata phiên chưa gắn ticket store. Dùng ITicketStore theo phiên, Clock chung với TimeProvider, renew mỗi request hợp lệ, không lùi hạn bởi response cũ; static assets không gia hạn.
- ReturnUrl mới chỉ canonicalize, chưa kiểm tra đích sau login. Nay kiểm tra tồn tại/quyền/trạng thái và query theo màn hình; đích không hợp lệ về mặc định theo role.
- User đã tracked trước khi chờ khóa có thể giữ role/status cũ. Repository reload sau khóa; các ghi Event/đăng ký/điểm danh kiểm tra actor tại lúc ghi. Các thao tác Event dùng một now sau khóa.
- Nghiệp vụ điểm danh/quản trị trước đây nằm trong Web và gọi DbContext. Chuyển xuống Application qua các port cụ thể; không thêm framework trung gian.
- Phân trang quản lý dựa vào int model binding, chấp nhận một số giá trị sai hoặc overflow offset. Đọc query gốc, giữ grammar SRS; trang int.MaxValue trả rỗng. Enum filter rỗng/lặp bị từ chối thay vì biến thành All.
- Search quản lý dùng ILIKE chưa escape wildcard. Chuyển tìm chuỗi con literal, giữ quy tắc hoa/thường/dấu/NFC.
- Mã đăng ký có thể đụng unique constraint giữa hai Event. Tuần tự hóa cấp mã và thử lại mã đã có, giữ unique constraint; test buộc collision ở PostgreSQL.
- Các POST sửa Event validate form trước quyền của tài nguyên và form xung đột làm mất dữ liệu nhập. Kiểm tra visibility/quyền trước; render lại form với HTTP 400/409 và lỗi phù hợp.
- Địa điểm bị buộc dùng tỉnh/phường dù SRS cho tên/địa chỉ tự do. Hỗ trợ văn bản 1–200 code point, giữ danh mục địa giới như tùy chọn. POST Published không cần OriginalLocation/cờ xác nhận; cảnh báo đổi địa điểm vẫn ở UI.
- Thiếu dữ liệu mẫu và clock/reset thực sự dùng được. Thêm --seed-test/--reset-db và hooks chỉ Development/Testing, token riêng và guard tên CSDL. Seed có đầy đủ mẫu SRS 7.1, không ghi đè user hiện hữu.
- Error view vẫn là template tiếng Anh. Thay thông báo tiếng Việt an toàn và bật handler cả trong test; detail ở log server. Xóa password Admin mẫu khỏi .env.example.
- Chưa có Bun lockfile/pipeline publish/Docker CSS. Khóa dependency, commit CSS build, thêm target publish và stage Docker. Testing bật static web assets để stylesheet fingerprint hoạt động.
- Kiểm tra browser phát hiện thanh lọc và nhãn ẩn trong bảng gây tràn ở 1024px; jQuery Validation ném lỗi với step trên datetime-local. Sửa CSS và adapter validation, giữ native minute step/server validation.
- Test Application tham chiếu nhầm project và thiếu runner; tài liệu mô tả phạm vi/trạng thái cũ. Sửa project/runner, bổ sung test và cập nhật README/architecture/verification/AGENTS.

## Kết quả thực thi

| Kiểm tra | Kết quả |
|---|---|
| dotnet tool restore; dotnet restore ECMA.sln | Thành công, dotnet-ef 10.0.4, không thay target .NET |
| dotnet build ECMA.sln --no-restore | Thành công, 0 lỗi; clean rebuild vẫn có warning static-member/nullability/xUnit CancellationToken từ code/test hiện có, không bị che/suppress |
| dotnet test ECMA.sln --no-build, có ECMA_TEST_CONNECTION_STRING | **175 passed, 0 failed, 0 skipped**: Application 23, Domain/session/PostgreSQL 152 |
| python scripts/verify-http.py | **144/144 đạt**, cookie và antiforgery thật trên PostgreSQL |
| node scripts/verify-browser.cjs | Chrome **158.0.8127.37**, Edge **158.0.4370.45**, 1024×900: search/login/create/publish/register/self-cancel/event-cancel/check-in/participants/users; CSS tải thành công, không pageerror hoặc page overflow |
| bun install --frozen-lockfile; bun run build:css | Thành công, Bun 1.4.5, Tailwind 4.3.5; output commit tại wwwroot/css/app.css |
| dotnet publish src/ECMA.Web -c Release | Thành công; artifact chạy được, HTML và fingerprinted CSS trả 200, có Data/vietnam-administrative-units.json |
| docker build -t ecma-audit:20261129 . | Thành công; CSS được build bằng Bun trong image |
| Production test hooks / lỗi CSDL trong image | Bật hooks trong Production bị từ chối khi startup; request tới CSDL giả trả 500 với thông báo an toàn, không chứa Npgsql/stack/Host/Password |
| dotnet ef migrations has-pending-model-changes | Không có model change chưa được migration; không cần migration mới |
| git diff --check | Đạt; Git có cảnh báo LF/CRLF theo cấu hình máy, không có lỗi whitespace |

NFR-01..04: Identity hash thật được dùng trong seed/login/đổi password; role/ownership/CSRF/encoding/returnUrl và race được kiểm tra bằng các bộ trên. NFR-07: seed/reset/Clock có guard; NFR-08: exception handler được kiểm chứng bằng lỗi kết nối CSDL trong container, không render stack trace/chuỗi kết nối. Production hook guard được kiểm tra riêng trong image.

## NFR-05 và môi trường

Bản Release publish cuối, .NET SDK 10.0.401; Windows 11 Home Single Language 10.0.26200; Intel Core i5-13420H, 8 core/12 logical processor; RAM hiển thị khoảng 15,7 GiB. PostgreSQL **18.3** trong Docker, cổng localhost 55439; Web trên host cổng 5030. Mạng loopback cục bộ, không có Internet/proxy trong đường request.

Fixture được xác nhận bằng SQL: đúng **1.000 Event / 10.000 Registration**. Sau warmup, 10 client/cookie jar độc lập gửi tổng 100 request: **100/100 ≤3 giây, p95 0,144 giây, max 0,3388 giây**. Đây là số đo môi trường kiểm thử, không suy ra SLA cho server khác.

## Giới hạn còn lại

- Không triển khai lên môi trường vận hành, không thay đổi/reset CSDL người dùng. Mã nguồn được bàn giao qua các commit và PR của đợt hoàn thiện.
- Session store hiện là một tiến trình; restart yêu cầu login lại. Cần store chia sẻ nếu sau này chạy nhiều instance; scope hiện tại không yêu cầu triển khai nhiều instance.
- Không tự bổ sung nghiệp vụ ngoài phạm vi SRS. Các giới hạn không undo check-in, MANAGER không gỡ chặn và không đổi giờ sau publish là lựa chọn sản phẩm, không phải phần thiếu.
- Browser check là các luồng chính ở viewport yêu cầu; không phải kiểm chứng mọi phiên bản trình duyệt hay chứng nhận accessibility đầy đủ.

Lệnh tái hiện: [verification.md](../development/verification.md). Khởi chạy/seed: [README](../../README.md). Các log/ảnh runtime nằm trong .temp và không được commit.
