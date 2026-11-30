# Giao diện MVC/Razor

Giao diện tiếng Việt, desktop từ 1024px. Views ở `src/ECMA.Web/Views`, model form ở `Models`. Layout dùng Tailwind, không nạp Bootstrap. jQuery được nạp trước validation plugin; validation server vẫn là thẩm quyền.

Form dùng MVC Tag Helpers, nhãn, lỗi tại trường và summary; giữ dữ liệu hợp lệ khi lỗi, không điền lại mật khẩu. Thao tác thay đổi dùng POST/antiforgery và redirect sau thành công. Razor encode mọi nội dung người dùng.

Địa điểm chấp nhận tên/địa chỉ 1–200 code point theo SRS. Danh mục tỉnh/phường có sẵn là tùy chọn bổ sung; chọn đủ cặp hợp lệ để ghép địa chỉ. Đổi địa điểm Published cần xác nhận ở UI; server không yêu cầu cờ xác nhận.

Xác nhận hủy Event/đăng ký, xóa Draft và cập nhật quyền/trạng thái. Mã yêu cầu không hiển thị như nhãn sản phẩm. Navigation phản ánh role hiện tại; server vẫn kiểm tra quyền với request trực tiếp và ID Event.

Tailwind 4.3.5 được khóa trong package.json/bun.lock. Nguồn `Styles/app.css` quét Razor; đầu ra `wwwroot/css/app.css` được commit. Chạy `bun install --frozen-lockfile` và `bun run build:css` sau đổi Razor/CSS. Publish tự build CSS; Docker có stage Bun. Môi trường Testing bật static web assets cho bản chạy từ build output; artifact publish tự chứa assets.

`scripts/verify-browser.cjs` chạy luồng chính trên Chrome và Edge ở 1024×900, kiểm tra CSS thực sự được tải, overflow và lỗi JavaScript; ảnh lưu ở .temp/browser-results. Đây là kiểm chứng chức năng và layout, không phải audit toàn bộ WCAG.
