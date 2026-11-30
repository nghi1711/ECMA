# Kiến trúc ECMA

Nguồn kiến trúc hiện hành là [SRS §10](../product/SRS_ECMA.md). Repo có bốn project: Domain, thư mục hiện hữu `EMCA.Application`, Infrastructure và Web. Tên Application hiện hữu được giữ nguyên; không có frontend riêng hoặc API nội bộ phục vụ Razor.

Luồng: trình duyệt → MVC Controller → Application service → hợp đồng repository/unit of work → Infrastructure/EF Core → PostgreSQL. Controller chỉ xử lý HTTP, form, redirect và ViewModel. CheckInService và UserManagementService nằm trong Application; cookie, phiên và returnUrl thuộc Web.

Domain chỉ dùng BCL: User, Event, AgendaItem, Registration, enum, validation và Result. Các hợp đồng repository hiện hữu cũng nằm trong Domain để giữ tương thích với bố cục code. Application phụ thuộc Domain; Infrastructure phụ thuộc Application/Domain; Web lắp ghép DI. Không có MediatR, CQRS hoặc generic repository.

Event chỉ lưu Draft/Published/Cancelled; Completed suy ra theo EndAt. Các thao tác ghi khóa User trước Event rồi đọc lại dữ liệu hiện tại. Mọi sửa aggregate chương trình dùng cùng khóa Event; hủy Event và đăng ký Confirmed dùng chung transaction. Quản trị tài khoản dùng advisory lock chung và khóa tài khoản để bảo vệ Admin cuối cùng, đồng bộ với tạo Event. Các race được kiểm tra bằng PostgreSQL thật.

Xác thực cookie dùng Identity PasswordHasher qua adapter. Mỗi request xác thực đọc quyền/trạng thái/stamp hiện tại; đổi password cập nhật hash/stamp có điều kiện nguyên tử. Ticket store theo phiên trong bộ nhớ đảm bảo idle 30 phút và không làm lùi mốc hoạt động khi request đồng thời. Restart yêu cầu đăng nhập lại; triển khai nhiều tiến trình cần ticket store chia sẻ trước khi mở rộng.

Một Clock singleton đồng thời là TimeProvider của cookie middleware. Chỉ Development/Testing với token riêng mới có test hooks. File tĩnh bỏ qua xác thực nên không gia hạn phiên.

Razor encode nội dung, form POST có antiforgery, dữ liệu dùng ViewModel. Tailwind v4 được build bằng Bun, lockfile được commit; publish và Docker có bước CSS. Không có job nền chuyển Completed, vé, thanh toán hoặc Staff.
