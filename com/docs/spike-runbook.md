# Spike G-COM trên máy của anh (khoảng 20 phút)

Mục tiêu: chứng minh trên chính máy anh rằng một COM add-in cài theo user (không cần admin) nạp được vào classic Outlook, đọc được địa chỉ người nhận mà không bật hộp thoại bảo mật, và chặn được thư khi bấm Send. Đây là điều kiện G1 và G2 của bản đánh giá, thu gọn cho phạm vi dùng riêng.

Spike không ghi địa chỉ, tiêu đề hay tên tệp. Nhật ký chỉ có số đếm và thời gian, nằm ở `%LOCALAPPDATA%\SecureMailRing\spike\`.

## 0. Lấy bản build

Chọn một trong hai cách:

- **Tự build (cần .NET SDK 8 trở lên).** Kiểm tra bằng `dotnet --list-sdks`. Sau đó:
  ```powershell
  git fetch origin
  git checkout claude/COM-01-outlook-com-mvp
  powershell -ExecutionPolicy Bypass -File .\com\scripts\build.ps1
  ```
  Kết quả nằm ở `com\out\spike` và `com\out\addin`.
- **Tải bản build sẵn.** Trên GitHub, tab Actions, workflow "COM add-in", lần chạy mới nhất của nhánh `claude/COM-01-outlook-com-mvp`, tải artifact `secure-mail-ring-com` và giải nén. Thư mục `scripts` nằm sẵn bên trong.

`-ExecutionPolicy Bypass` chỉ áp dụng cho lần chạy đó, không đổi cài đặt máy.

## 1. Kiểm tra môi trường (G1, G2)

```powershell
powershell -ExecutionPolicy Bypass -File .\com\scripts\check-environment.ps1
```

Script chỉ đọc, không thay đổi gì. Cần xem:

| Dòng | Đạt khi |
|---|---|
| `OUTLOOK.EXE (classic)` | Có số phiên bản |
| `Cong tac 'Try the new Outlook'` | `chua dat` hoặc `0` |
| `.NET Framework Release` | `4.8.1 tro len - DAT` |
| Chính sách Office | Không có `RestrictToList = 1` trong `Outlook\Resiliency`; không có chính sách tắt mọi add-in |
| `Phien PowerShell ... quyen admin` | Ghi lại giá trị; các bước sau phải chạy được khi giá trị là `False` |

## 2. Cài spike (không cần admin)

Mở PowerShell thường (không "Run as administrator"):

```powershell
powershell -ExecutionPolicy Bypass -File .\com\scripts\install-addin.ps1 -Name Spike -Source .\com\out\spike
```

Đóng hẳn Outlook (kiểm tra Task Manager không còn `OUTLOOK.EXE`) rồi mở lại.

## 3. Sáu phép thử

Chỉ gửi thư tới các địa chỉ của chính anh.

| # | Làm gì | Kết quả mong đợi |
|---|---|---|
| T1 | File > Options > Add-ins | "Secure Mail Ring (spike)" nằm trong *Active Application Add-ins* |
| T2 | New Email, tab Message, nhóm **SMR Spike**, bấm **Kiểm tra spike** | Hộp thoại báo số người nhận |
| T3 | Soạn thư mới: To, CC và BCC là địa chỉ của anh, đính kèm 1 tệp, bấm Send | Bảng spike hiện số địa chỉ SMTP đọc được bằng tổng số người nhận. **Không** có hộp thoại bảo mật "A program is trying to access e-mail address information" xuất hiện trước đó. Bấm **Yes**: thư vẫn mở, chưa gửi. Bấm Send lần nữa, chọn **No**: thư đi |
| T4 | Trả lời một thư ngay trong khung đọc (inline reply), bấm Send | Bảng spike ghi "trả lời trong khung đọc"; **Yes** chặn được |
| T5 | Nếu hộp thư là Exchange/Microsoft 365: gửi tới một người trong sổ địa chỉ công ty (chọn Yes để chặn, không gửi thật) | Số SMTP đọc được vẫn bằng tổng số người nhận |
| T6 | Đóng và mở Outlook 3 lần, rồi xem File > Info > *Slow and Disabled Add-ins* | Spike không bị Outlook tắt; thời gian nạp dưới 0,5 giây |

## 4. Gửi kết quả cho Claude

Dán vào thread nội dung hai tệp (chỉ có số đếm và thời gian):

- `%LOCALAPPDATA%\SecureMailRing\spike\environment.txt`
- `%LOCALAPPDATA%\SecureMailRing\spike\spike-log.txt`

kèm ghi chú: T3 có hay không hộp thoại bảo mật, T6 có bị tắt không.

## 5. Gỡ spike

```powershell
powershell -ExecutionPolicy Bypass -File .\com\scripts\uninstall-addin.ps1 -Name Spike
```

Script chỉ xóa các khóa registry đã ghi. Tệp đã chép vẫn ở `%LOCALAPPDATA%\Programs\SecureMailRing\Spike` để anh tự xóa.

## Diễn giải

| Kết quả | Ý nghĩa |
|---|---|
| T1–T4 đạt | Hướng COM dùng được trên máy anh; cài MVP theo cùng cách |
| T1 không đạt, `LoadBehavior = 2` | Outlook đã tắt add-in khi nạp. Gửi `spike-log.txt` để tìm lỗi |
| T1 không đạt, có `RestrictToList = 1` | Máy bị chính sách chặn add-in không được quản lý; chỉ IT mở được |
| T3 có hộp thoại bảo mật | Phải đổi cách đọc địa chỉ trước khi làm tiếp MVP |
| T4 không thấy bảng spike | ItemSend không bắt được inline reply trên bản Outlook này; ghi phiên bản Outlook |
