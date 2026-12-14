# Secure Mail Ring cho classic Outlook (COM add-in, bản MVP dùng riêng)

Add-in kiểm tra mỗi thư trước khi gửi, so với các "ring" (nhóm người nhận của từng hồ sơ, khách hàng) khai báo trong một tệp JSON trên máy:

- **F1 Người nhận ngoài ring:** địa chỉ To, CC, BCC không thuộc ring của thư.
- **F4 Tệp đính kèm:** tệp không mang ký hiệu (token) của ring, hoặc mang ký hiệu của ring khác.
- **F6 Domain giống:** domain người nhận rất giống một domain tin cậy (ví dụ `abccrop.vn` so với `abccorp.vn`, chữ Cyrillic, thêm gạch nối, đổi đuôi).

Mỗi loại có ba mức: **warn** (cảnh báo, vẫn gửi được), **acknowledge** (phải tick xác nhận từng mục mới gửi được), **block** (không gửi được, phải sửa thư).

Add-in không có mã gọi mạng. Nội dung thư không rời khỏi máy. Nhật ký ở `%LOCALAPPDATA%\SecureMailRing\addin-log.txt` chỉ ghi loại sự kiện, số đếm và thời gian, không ghi địa chỉ, tiêu đề hay tên tệp.

## 1. Cài đặt (không cần quyền admin)

Cần: Windows 10/11, classic Outlook, .NET Framework 4.8.1. Chạy `scripts\check-environment.ps1` để kiểm tra (xem `docs\spike-runbook.md` mục 1).

1. Lấy bản build: tự build bằng `scripts\build.ps1` (cần .NET SDK 8), hoặc tải artifact `secure-mail-ring-com` từ tab Actions của nhánh. Add-in nằm trong thư mục `addin`.
2. Đóng Outlook.
3. Mở PowerShell thường (không "Run as administrator"), chạy từ thư mục `com` (hoặc thư mục giải nén artifact):
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\scripts\install-addin.ps1 -Name AddIn -Source .\out\addin
   ```
   Với artifact đã giải nén, `-Source` là `.\addin`.
4. Mở Outlook. Lần đầu, add-in tạo tệp cấu hình mẫu ở `%APPDATA%\SecureMailRing\config.json`.

Nếu đã cài spike, gỡ spike trước: `.\scripts\uninstall-addin.ps1 -Name Spike`.

Gỡ add-in: `.\scripts\uninstall-addin.ps1 -Name AddIn` (chỉ xoá khoá registry, giữ tệp; tệp cấu hình của anh không bị đụng tới).

## 2. Khai báo ring

Trên tab **Home** của cửa sổ chính có nhóm **Secure Mail Ring**:

- **Mở cấu hình:** mở `config.json` bằng Notepad.
- **Nạp lại cấu hình:** đọc lại tệp và báo số ring, các lỗi nếu có.
- **Trạng thái:** xem các ring đang dùng và lỗi cấu hình.

Add-in cũng tự đọc lại tệp khi tệp thay đổi, nên sửa xong lưu lại là lần gửi kế tiếp dùng bản mới.

Ví dụ:

```json
{
  "schema": "smr-com/1",
  "settings": {
    "language": "vi",
    "checkExternalWithoutRing": true,
    "policyFloor": { "foreignRingToken": "block" },
    "lookalikeExceptions": [["abccorp.vn", "abccorp.com"]]
  },
  "rings": [
    {
      "id": "KH-ABC",
      "name": "Khách hàng ABC – kiểm toán 2026",
      "subjectTag": "[KH-ABC]",
      "members": ["abccorp.vn", "*.abcgroup.com", "ke.toan@doitac.vn"],
      "tokens": ["KH-ABC", "ABC"],
      "internalDomain": "allow",
      "policy": { "outsider": "acknowledge", "missingToken": "warn", "foreignRingToken": "block", "lookalike": "block" },
      "expiresAt": "2027-06-30"
    }
  ]
}
```

| Trường | Ý nghĩa |
|---|---|
| `id` | Mã ring, duy nhất, tối đa 64 ký tự. |
| `name` | Tên hiển thị trên ribbon và hộp thoại. |
| `subjectTag` | Nhãn chèn vào tiêu đề khi chọn ring; còn giữ khi Reply/Forward nên thư trả lời tự nhận ring. Để trống nếu không muốn đổi tiêu đề. |
| `members` | `"a@b.vn"` là một địa chỉ; `"b.vn"` là đúng domain đó; `"*.b.vn"` là domain đó và mọi subdomain. Cũng nhận dạng `{ "kind": "address", "value": "a@b.vn" }`. |
| `tokens` | Ký hiệu phải có trong tên tệp đính kèm (không phân biệt hoa thường, dấu tiếng Việt, và phải đứng tách khỏi chữ khác). Để trống thì không kiểm tra F4 cho ring này. |
| `exemptExtensions` | Đuôi tệp không cần token, mặc định `.ics`, `.vcf`. |
| `ignoreInline` | `true` (mặc định): bỏ qua ảnh trong thân thư. |
| `internalDomain` | Người cùng domain với anh: `allow` (mặc định, coi như trong ring), `warn` (luôn chỉ cảnh báo), `outsider` (xử lý như người ngoài). |
| `policy` | Mức cho `outsider`, `missingToken`, `foreignRingToken`, `lookalike`: `warn`, `acknowledge` hoặc `block`. Thiếu thì là `warn`. |
| `expiresAt` | Ngày kết thúc hồ sơ (`YYYY-MM-DD`); sau ngày này ring được coi như không còn. |
| `settings.checkExternalWithoutRing` | Thư chưa gắn ring: cảnh báo mọi người nhận ngoài domain của anh. |
| `settings.policyFloor` | Mức tối thiểu áp cho mọi ring; ring không thể đặt thấp hơn. |
| `settings.lookalikeExceptions` | Cặp domain được coi là không phải giả mạo của nhau. |
| `settings.language` | `vi` hoặc `en`. |

Ring nào có lỗi (thiếu `members`, mức không hợp lệ, trùng `id`...) bị bỏ qua và được liệt kê trong **Trạng thái**; các ring khác vẫn chạy.

## 3. Dùng khi soạn thư

Trên tab **Message** của cửa sổ soạn thư (và của khung trả lời ngay trong cửa sổ chính) có nhóm **Secure Mail Ring**:

- **Ring:** chọn ring cho thư. Add-in chèn `subjectTag` vào tiêu đề (sau `RE:`/`FW:`) và ghi mã ring vào thư. Chọn "(Không chọn ring)" để gỡ.
- **Kiểm tra ngay:** xem trước kết quả kiểm tra mà không gửi.

Khi bấm **Send**, add-in xác định ring theo thứ tự: ring đã chọn trên ribbon, rồi nhãn trong tiêu đề. Thư không có ring thì kiểm tra người nhận ngoài domain của anh, kiểm tra domain giống, và gợi ý ring khớp nhất với người nhận.

Nếu có điểm cần lưu ý, hộp thoại hiện ra. Nút mặc định (Enter, Esc) là **Không gửi, quay lại sửa**. **Vẫn gửi** chỉ bấm được khi không có mục bị chặn và mọi mục "Cần xác nhận" đã được tick.

Nếu add-in gặp lỗi bất kỳ khi kiểm tra, thư vẫn được gửi bình thường (fail-open) và lỗi được ghi vào nhật ký.

## Thử nhanh sau khi cài (khoảng 15 phút)

Sửa `config.json` để có một ring thật, ví dụ ring `KH-TEST` với `members` là domain cá nhân của anh (`gmail.com`) và `tokens` là `["TEST"]`, `policy.outsider` là `acknowledge`, `policy.lookalike` là `block`.

| # | Làm | Kết quả đúng |
|---|---|---|
| 1 | Home › Secure Mail Ring › Trạng thái | Thấy `KH-TEST`, không có lỗi |
| 2 | Thư mới, chọn Ring = KH-TEST | Tiêu đề có `[KH-TEST]` |
| 3 | Gửi tới địa chỉ gmail của anh, đính kèm `TEST bao cao.txt` | Gửi đi, không có hộp thoại |
| 4 | Như bước 3 nhưng thêm CC một địa chỉ ngoài ring | Hộp thoại "Cần xác nhận"; Vẫn gửi chỉ bấm được sau khi tick |
| 5 | Gửi tới `ban@gmai1.com` (không bấm Vẫn gửi) | Mục "Chặn" về domain giống `gmail.com`; chỉ có nút Không gửi |
| 6 | Trả lời ngay trong khung đọc (inline reply), bấm Kiểm tra ngay | Có nhóm Secure Mail Ring trên tab Message; hộp thoại xem trước hiện ra |
| 7 | Đóng, mở lại Outlook 3 lần | Add-in vẫn bật trong File › Options › Add-ins |

Nếu bước 6 không thấy nhóm trên tab Message của khung trả lời, ghi lại; việc gửi vẫn được kiểm tra, chỉ thiếu nút trên ribbon.

## 4. Giới hạn của bản MVP

- Chỉ classic Outlook trên Windows. Không chạy trên new Outlook, Outlook web hay điện thoại.
- Danh sách phân phối (distribution list) được so như một địa chỉ; muốn cho phép thì thêm địa chỉ của list vào `members`.
- Chưa có: sắp xếp lại người nhận (F3), cảnh báo người nhận lần đầu (F7), luật theo trường To/CC/BCC (F8), trình sửa ring, mã chia sẻ ring, ký số bản cài và bộ cài MSI.
- Add-in chưa ký số. Nếu chính sách Office của công ty chỉ cho add-in đã ký, Outlook sẽ không nạp; khi đó cần IT.

## 5. Khi Outlook tắt add-in

Outlook có thể tắt add-in nếu cho rằng add-in làm chậm khởi động. Vào **File › Options › Add-ins**, mục **Manage: COM Add-ins › Go...**, tick lại **Secure Mail Ring**. Nếu nằm trong **Disabled Items**, bật lại ở đó. Gửi kèm `addin-log.txt` khi báo lỗi; tệp này không chứa nội dung thư.

## Phát triển

- `src/SecureMailRing.Core`: bộ quy tắc (netstandard2.0), bản C# của `packages/core`.
- `src/SecureMailRing.AddIn`: add-in .NET Framework 4.8.1; biên dịch luôn mã của Core vào một DLL duy nhất.
- `tests/SecureMailRing.Core.Tests`: `dotnet test com/tests/SecureMailRing.Core.Tests`.
- `tools/parity`: sinh `Fixtures/parity.json` từ `packages/core` để đối chiếu bản C# với bản TypeScript:
  ```bash
  node --experimental-strip-types --no-warnings --import ./com/tools/parity/register.mjs com/tools/parity/gen.mjs
  ```
  CI chạy lại lệnh này và báo lỗi nếu tệp lệch.
