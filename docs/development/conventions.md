# Quy ước phát triển

Nguồn nghiệp vụ là SRS và use case trong docs/product; các file kiến trúc mô tả code hiện hành. Không thêm module ngoài phạm vi. Đọc lại code thay vì suy ra trạng thái từ tài liệu cũ.

C# dùng PascalCase, nullable reference types, async/CancellationToken và DI qua constructor. Project Application hiện có tên EMCA.Application; dùng đúng đường dẫn khi build. Domain không phụ thuộc EF/MVC. Controller không truy vấn DbContext; nghiệp vụ nằm trong Application. Auth/test hooks là hạ tầng kỹ thuật của Web.

Dùng ViewModel chỉ chứa trường được phép sửa. Validate dữ liệu ở server, chuẩn hóa văn bản NFC → trim → code point; giữ nguyên password. Password có chữ hoa ASCII, chữ thường ASCII và số, 8–32 code point, không whitespace. Các bộ lọc enum nhận đúng giá trị/hoa thường, không trim hay coi chuỗi rỗng là mặc định. Page phải được đọc dưới dạng query gốc để phân biệt thiếu/rỗng/lặp.

Thao tác ghi khóa và đọc lại dữ liệu hiện tại; khóa User trước Event. Lấy một now sau khi chờ khóa và dùng xuyên suốt thao tác. Không dùng dữ liệu từ form hoặc entity tracked trước lúc chờ để quyết định quyền/sức chứa/trạng thái. SQL có tham số; không ghép dữ liệu người dùng thành SQL.

HTTP theo SRS 4.2–4.6: 302 với phiên không hợp lệ, 400 dữ liệu sai, 404 không thấy/bị ẩn, 403 thiếu quyền trên bản ghi nhìn thấy, 409 xung đột. Login sai credential hợp lệ render 200. Form lỗi giữ thông tin nhập và lỗi rõ ràng. ReturnUrl cần canonicalize và kiểm tra lại quyền/khả năng truy cập sau login.

Mọi thay đổi trạng thái dùng POST với antiforgery. Test hooks dùng token riêng và chỉ Development/Testing. Không ghi password/stamp/cookie/chuỗi kết nối vào log. Exception handler trả thông báo tiếng Việt an toàn; chi tiết lỗi ở log máy chủ.

Build lại CSS sau thay đổi view/style. Test hành vi và race bằng test phù hợp; test skipped hoặc zero-test không phải bằng chứng đạt. Xem verification.md và docs/testing/COMPLETION_AUDIT.md cho lệnh và kết quả.
