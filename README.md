# KHANH AUTO WINDOWS PRO 4.1 — ALL IN ONE / ISO VAULT

Bản **4.1.0-preview** tiếng Việt cho Windows x64, phát triển từ PRO 4.0. Không phải trình cài/ghost 1-click đã được kiểm chứng phục hồi.

- [Giao diện và kho Windows](https://mattransoag.github.io/khanh-auto-windows/)
- [Build #12 thành công · tải gói EXE PRO 4.1 (45,1 MB)](https://github.com/mattransoag/khanh-auto-windows/actions/runs/52552528077#artifacts)
- [Mã nguồn PRO 4.0 bảo toàn](https://github.com/mattransoag/khanh-auto-windows/tree/release/4.0-preview) · [Gói 4.0](https://github.com/mattransoag/khanh-auto-windows/actions/runs/52549760413#artifacts)
- [Mã nguồn PRO 3.0](https://github.com/mattransoag/khanh-auto-windows/tree/release/3.0-preview) · [Mã nguồn PRO 2.0](https://github.com/mattransoag/khanh-auto-windows/tree/release/2.0-preview)

## Kho tải Windows 4.1

| Danh mục | Nguồn chính hãng |
| --- | --- |
| Windows 11 x64 | https://www.microsoft.com/software-download/windows11 |
| Windows 11 ARM64 | https://www.microsoft.com/software-download/windows11arm64 |
| Windows 10 x64/x86 | https://www.microsoft.com/software-download/windows10ISO |

Home/Pro và ngôn ngữ chỉ là lựa chọn dự kiến; Microsoft thường cung cấp ISO multi-edition và giấy phép quyết định bản cài. Chọn đúng kiến trúc, edition và ngôn ngữ thực sự được cung cấp. Windows 10 Home/Pro hết hỗ trợ tiêu chuẩn từ 14/10/2025. Ưu tiên Windows 11 nếu đủ điều kiện, hoặc xem chương trình ESU hợp lệ.

1. Tải artifact **KhanhAutoWin-PRO-4.1-preview-win-x64**, giải nén, kiểm tra SHA256.txt. Chỉ thử EXE chưa ký số trong VM có snapshot. Không tắt Defender/SmartScreen.
2. Trong ISO Vault, chọn họ Windows, kiến trúc, bản quyền và ngôn ngữ dự kiến; nhấn **Mở nguồn Microsoft**.
3. Ở trang Microsoft, chọn ISO/cấu hình thực sự được cung cấp, sao chép địa chỉ nút tải .iso trực tiếp do Microsoft cấp và mã SHA-256 từ bảng Verify your download (đúng bản, kiến trúc, ngôn ngữ). Nếu Microsoft chuyển đến Media Creation Tool, mở theo hướng dẫn của hãng để lấy ISO, không dùng link của nguồn khác.
4. Dán link tải và SHA-256 vào app, nhấn **Tải ISO đã chọn**, chọn tệp mới trên ổ cục bộ, xác nhận. Tệp tạm riêng .part, kiểm tra kích thước 500 MiB–20 GiB, dung lượng trống (và 256 MiB dự phòng), chỉ HTTPS trên danh sách máy chủ Microsoft được hỗ trợ, kiểm tra lại mọi chuyển hướng, tải luồng dữ liệu và băm SHA-256. Chỉ chuyển tệp sang .iso khi hash khớp. Không ghi đè, có thể hủy. Khi lỗi cố gắng xóa riêng tệp tạm do app tạo; nếu xóa thất bại, kiểm tra tệp .part.
5. Nếu đã có ISO, dán SHA-256 Microsoft và chọn **Kiểm tra ISO có sẵn**; chức năng chỉ đọc. Kết quả khớp mã người dùng nhập không phải chứng nhận edition/kiến trúc hay quyền sử dụng.
6. Mở **ALL IN ONE** để sử dụng bộ công cụ PRO 4.0/3.0. App không chứa ảnh ISO, không phát hành link Microsoft tự sinh, không tự mount hay chạy Setup. Link trực tiếp có hạn và máy chủ hỗ trợ có thể thay đổi; nếu bị từ chối, tải bằng trình duyệt Microsoft rồi dùng tính năng xác minh.

## Các nhóm kế thừa

- PRO 4.0: phòng thử phân vùng in-memory GPT/MBR (tạo/chia/gộp/resize/xóa/format mẫu, khóa phân vùng hệ thống), kiểm tra ổ thật chỉ đọc, SMART/reliability nếu thiết bị hỗ trợ, UEFI/TPM/RAM, kế hoạch cài lại/SSD/WinPE, xuất báo cáo. Không có engine ghi ổ thật hoặc clone.
- PRO 3.0/2.0: kiểm tra ISO, mount chỉ đọc và xác minh Setup; backup tệp, WBAdmin/VSS có xác nhận, WIM offline sang ổ riêng, thử bung thư mục mới; driver, mạng, WinRE, máy in, máy scan và ký số MTTQ; phần mềm và hướng dẫn nguồn chính hãng. Không tự cài/ghost hoàn chỉnh, sửa boot hoặc tạo WinPE.
- [Tài liệu chi tiết 4.0](https://github.com/mattransoag/khanh-auto-windows/tree/release/4.0-preview#readme).

## Kiểm thử

GitHub Actions #12 thành công. .NET 10 Windows x64 self-contained, bốn bộ self-test 2.0/3.0/4.0/4.1. ISO Vault dùng HTTP handler giả lập và tệp fixture riêng: danh mục, URL HTTPS allowlist, chặn cổng lạ, thông tin đăng nhập, tên miền giả, chuyển hướng sai, SHA-256, không ghi đè, phản hồi HTML, giới hạn dung lượng và hủy. Không tải ISO thật, không kiểm thử kết nối trực tiếp Microsoft từ EXE, không thử GUI desktop trong VM, không chạy Setup, WBAdmin, DISM, format hoặc sửa phân vùng/boot trên máy thật. Còn cảnh báo biên dịch kế thừa tên phương thức RescueDashboard.Parent trùng Control.Parent. Artifact lưu 14 ngày; EXE chưa ký số.

Build cục bộ:
```powershell
dotnet publish KhanhAutoWin.csproj -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true
```
