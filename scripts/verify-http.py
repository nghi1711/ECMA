"""Real MVC smoke checks. Run only against a disposable server with test hooks enabled.

ECMA_HTTP_URL=http://127.0.0.1:5028 ECMA_TEST_TOKEN=<token> python scripts/verify-http.py
Resets that server's test database through its guarded test endpoint.
"""
import datetime as dt
import html
import http.cookiejar
import os
import re
import urllib.error
import urllib.parse
import urllib.request

BASE = os.environ.get("ECMA_HTTP_URL", "http://127.0.0.1:5028")
TOKEN = os.environ.get("ECMA_TEST_TOKEN")
assert TOKEN, "Set ECMA_TEST_TOKEN for the disposable test server."
COUNT = 0
GUID = r"[0-9a-f]{8}-[0-9a-f-]{27}"


class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        return None


class Client:
    def __init__(self):
        self.jar = http.cookiejar.CookieJar()
        self.opener = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(self.jar), NoRedirect())
        self.csrf = None

    def request(self, path, data=None, expected=200, csrf=True, contains=None, headers=None):
        global COUNT
        if data is not None:
            data = dict(data)
            if csrf and self.csrf:
                data["__RequestVerificationToken"] = self.csrf
            data = urllib.parse.urlencode(data).encode()
        req = urllib.request.Request(BASE + path, data=data, headers=headers or {})
        try:
            response = self.opener.open(req, timeout=30)
        except urllib.error.HTTPError as error:
            response = error
        text = response.read().decode("utf-8")
        assert response.code == expected, (path, response.code, expected, re.findall(r'class="(?:field-validation-error|validation-summary-errors)[^>]*>.*?</(?:span|div)>', html.unescape(text), re.S) or text[:700])
        if contains:
            assert contains in html.unescape(text), (path, "missing expected text", contains)
        match = re.search(r'name="__RequestVerificationToken"[^>]*value="([^"]+)"', text)
        if match:
            self.csrf = match[1]
        COUNT += 1
        return response.headers, text

    def login(self, username, return_url=None):
        path = "/account/login" + ("?" + urllib.parse.urlencode({"returnUrl": return_url}) if return_url else "")
        self.request(path)
        headers, _ = self.request("/account/login", {"Username": username, "Password": "EcmaTest123", "ReturnUrl": return_url or ""}, 302)
        self.request("/account/profile")
        return headers.get("Location")


def hook(data=None, path="clock", expected=200, token=TOKEN):
    return Client().request("/__test/" + path, data or {}, expected, csrf=False, headers={"X-Test-Token": token})


def event_id(client, title, managed=False):
    prefix = "/events/manage" if managed else ""
    _, text = client.request(prefix + "?" + urllib.parse.urlencode({"keyword": title}))
    match = re.search(r'href="/events/' + ("manage/" if managed else "") + "(" + GUID + ")", text)
    assert match, title
    return match[1]


def main():
    hook(path="reset")
    hook(expected=404, token="wrong-token")
    guest = Client()
    guest.request("/", contains="Tra cứu sự kiện")
    guest.request("/css/app.css")
    guest.request("/events/manage", expected=302)
    guest.request("/events/not-a-guid", expected=400)
    guest.request("/events/" + "00000000-0000-0000-0000-000000000000", expected=404)
    for page in ["", "0", "-1", "1.5", "abc", "2147483648", "1&page=2"]:
        guest.request("/?page=" + page, expected=400, contains="Tham số trang không hợp lệ")
    guest.request("/?page=2147483647", contains="Không có sự kiện")
    guest.request("/account/register")
    payload = {"Username": "smoke_user", "FullName": "Người dùng kiểm thử", "Password": "lowercase1", "ConfirmPassword": "lowercase1"}
    guest.request("/account/register", payload, expected=400)
    payload.update(Password="EcmaTest123", ConfirmPassword="EcmaTest123", Role="Admin", Status="Inactive")
    guest.request("/account/register", payload, expected=302)
    guest.request("/account/register", payload, expected=400, contains="Tên đăng nhập đã tồn tại")
    guest.request("/account/login", {"Username": "smoke_user", "Password": "WrongPass1"}, contains="Không thể đăng nhập")
    guest.request("/account/login", {"Username": "inactive_user", "Password": "EcmaTest123"}, contains="Không thể đăng nhập")
    attendee = Client()
    assert attendee.login("attendee_two") == "/"
    attendee.request("/admin/users", expected=403)
    attendee.request("/events/manage", expected=403)
    attendee.request("/account/register?returnUrl=/admin/users", expected=302)
    attendee.request("/account/profile", {"FullName": "Tên hiện tại <script>evil()</script>"}, expected=302)
    _, profile = attendee.request("/account/profile")
    assert "<script>evil()</script>" not in profile
    attendee.request("/account/profile", {"FullName": "CSRF"}, expected=400, csrf=False)
    owner = Client(); assert owner.login("organizer_one") == "/events/manage"
    admin = Client(); assert admin.login("admin_test") == "/events/manage"
    other = Client(); other.login("organizer_two")
    target = event_id(owner, "Sự kiện sắp tới còn chỗ", True)
    draft = event_id(owner, "Bản nháp sự kiện", True)
    conference = event_id(owner, "Hội nghị thiếu chương trình", True)
    for client in [guest, attendee, other]:
        client.request("/events/" + draft, expected=404)
    admin.request("/events/" + draft)
    for page in ["", "-1", "1.5", "abc", "1&page=2"]:
        owner.request("/events/manage?page=" + page, expected=400, contains="Tham số trang không hợp lệ")
        admin.request("/admin/users?page=" + page, expected=400, contains="Tham số trang không hợp lệ")
    owner.request("/events/manage?page=2147483647")
    admin.request("/admin/users?page=2147483647")
    for suffix in ["?role=", "?status=", "?role=admin", "?status=Active&status=Inactive"]:
        admin.request("/admin/users" + suffix, expected=400)
    other.request("/events/manage/" + target + "/edit-published", expected=403)
    other.request("/events/manage/" + draft + "/edit-draft", {}, expected=404)
    attendee.request("/events/" + target + "/register", {}, expected=302)
    attendee.request("/events/" + target + "/register", {}, expected=302)
    _, registrations = attendee.request("/my-registrations")
    registration = re.search("/events/" + target + r"/registrations/(" + GUID + r")/cancel", registrations)[1]
    attendee.request("/events/" + target + "/registrations/" + registration + "/cancel", {}, expected=302)
    attendee.request("/events/" + target + "/registrations/" + registration + "/cancel", {}, expected=302)
    attendee.request("/events/" + target + "/register", {}, expected=302)
    owner.request("/events/" + target + "/register", {}, expected=403)
    published_form = {"Title": "Sự kiện sắp tới còn chỗ", "Description": "Mô tả cập nhật", "StreetAddress": "Hội trường mới", "Capacity": "20"}
    owner.request(f"/events/manage/{target}/edit-published", published_form, expected=302)
    published_form["Capacity"] = "19"
    owner.request(f"/events/manage/{target}/edit-published", published_form, expected=409, contains="Sức chứa chỉ được giữ nguyên hoặc tăng")
    owner.request("/events/manage/" + conference + "/publish", {}, expected=409, contains="Hội nghị cần ít nhất một mục")
    owner.request("/events/manage/" + target + "/check-in", {"Code": "invalid"}, expected=409, contains="Chưa đến giờ điểm danh")
    ongoing = event_id(owner, "Sự kiện đang diễn ra", True)
    owner.request(f"/events/manage/{ongoing}/check-in", {"Code": "invalid"}, expected=400, contains="Mã đăng ký không hợp lệ")
    owner.request(f"/events/manage/{ongoing}/check-in", {"Code": "reg-000000000006"}, expected=302)
    owner.request(f"/events/manage/{ongoing}/check-in", {"Code": "REG-000000000006"}, expected=409, contains="Đã điểm danh lúc")
    owner.request(f"/events/manage/{target}/participants/{registration}/cancel", {"Reason": ""}, expected=400)
    owner.request(f"/events/manage/{target}/participants/{registration}/cancel", {"Reason": "Hủy từ quản lý", "CancelSource": "SELF"}, expected=302)
    owner.request(f"/events/manage/{target}/participants/{registration}/cancel", {}, expected=302)
    attendee.request(f"/events/{target}/register", {}, expected=403, contains="ban tổ chức hủy")
    # Full lifecycle from MVC form with plain-text venue, and encoded content.
    start = (dt.datetime.now(dt.timezone.utc) + dt.timedelta(days=3, hours=7)).replace(second=0, microsecond=0)
    form = {"Type": "Conference", "Title": "Hội nghị HTTP mới", "Description": "<script>evil()</script>", "StreetAddress": "Hội trường A", "ProvinceCode": "", "WardCode": "", "StartAt": start.strftime("%Y-%m-%dT%H:%M"), "EndAt": (start + dt.timedelta(hours=2)).strftime("%Y-%m-%dT%H:%M"), "Capacity": "5"}
    headers, _ = owner.request("/events/manage/create", form, expected=302)
    created = headers["Location"].split("/")[-1]
    agenda = {"Title": "Khai mạc", "Content": "<script>speaker()</script>", "StartAt": form["StartAt"], "EndAt": (start + dt.timedelta(minutes=30)).strftime("%Y-%m-%dT%H:%M")}
    owner.request(f"/events/manage/{created}/agenda/add", agenda, expected=302)
    owner.request(f"/events/manage/{created}/agenda/add", agenda, expected=409, contains="chồng lấn")
    owner.request(f"/events/manage/{created}/publish", {}, expected=302)
    _, details = guest.request(f"/events/{created}")
    assert "<script>speaker()</script>" not in details and "<script>evil()</script>" not in details
    owner.request(f"/events/manage/{created}/agenda/add", agenda, expected=409)
    owner.request(f"/events/manage/{created}/delete", {}, expected=409)
    owner.request(f"/events/manage/{created}/cancel", {"Reason": "Hủy kiểm thử"}, expected=302)
    guest.request(f"/events/{created}", expected=404)
    owner.request(f"/events/manage/{draft}/delete", {}, expected=302)
    owner.request(f"/events/manage/{draft}/publish", {}, expected=404)
    # Login destination is checked after authentication with current visibility/role.
    assert Client().login("attendee_one", f"/events/{draft}") == "/"
    assert Client().login("attendee_one", "/admin/users") == "/"
    assert Client().login("attendee_one", "/?page=abc") == "/"
    assert Client().login("attendee_one", "https://evil.example") == "/"
    _, user_list = admin.request("/admin/users")
    def user_id(name):
        row = next(r for r in re.findall(r"<tr>.*?</tr>", user_list, re.S) if name in r)
        return re.search(r"/admin/users/(" + GUID + r")/update", row)[1]
    admin.request(f"/admin/users/{user_id('organizer_one')}/update", {"role": "Attendee", "status": "Active"}, expected=409)
    admin.request(f"/admin/users/{user_id('organizer_two')}/update", {"role": "Organizer", "status": "Inactive"}, expected=302)
    other.request("/account/profile", expected=302)
    admin.request(f"/admin/users/{user_id('organizer_two')}/update", {"role": "Organizer", "status": "Active"}, expected=302)
    admin.request(f"/admin/users/{user_id('admin_test')}/update", {"role": "Attendee", "status": "Active"}, expected=302)
    admin.request("/admin/users", expected=403)
    admin_two = Client(); admin_two.login("admin_two")
    admin_two.request(f"/admin/users/{user_id('admin_two')}/update", {"role": "Attendee", "status": "Active"}, expected=409)
    # Exact idle boundaries, independent sessions; static assets do not renew activity.
    origin = dt.datetime.now(dt.timezone.utc).replace(microsecond=0)
    hook({"instant": origin.isoformat()})
    a = Client(); a.login("attendee_one")
    b = Client(); b.login("attendee_one")
    hook({"instant": (origin + dt.timedelta(minutes=10)).isoformat()})
    a.request("/account/profile"); b.request("/account/profile")
    hook({"instant": (origin + dt.timedelta(minutes=39)).isoformat()})
    a.request("/account/profile"); b.request("/css/app.css")
    hook({"instant": (origin + dt.timedelta(minutes=40)).isoformat()})
    b.request("/account/profile", expected=302); a.request("/account/profile")
    hook({"reset": "true"})
    # Password change revokes another device, while wrong current password preserves both.
    c = Client(); c.login("smoke_user")
    d = Client(); d.login("smoke_user")
    c.request("/account/change-password", {"CurrentPassword": "WrongPass1", "NewPassword": "EcmaNew123", "ConfirmNewPassword": "EcmaNew123"}, expected=400)
    d.request("/account/profile")
    c.request("/account/change-password", {"CurrentPassword": "EcmaTest123", "NewPassword": "EcmaNew123", "ConfirmNewPassword": "EcmaNew123"}, expected=302)
    d.request("/account/profile", expected=302)
    print(f"HTTP checks passed: {COUNT}")


if __name__ == "__main__":
    main()
