# KHANH AUTO WINDOWS PRO 3.0 — Rescue & Deployment

Ứng dụng Windows x64 hỗ trợ chuẩn bị cài lại Windows, sao lưu, phục hồi thử nghiệm, chẩn đoán và hỗ trợ kỹ thuật. Phiên bản **3.0.0-preview**, giao diện tiếng Việt.

- [Trang giới thiệu và mô phỏng](https://mattransoag.github.io/khanh-auto-windows/)
- [Tải gói desktop PRO 3.0 (GitHub Actions, 45.1 MB)](https://github.com/mattransoag/khanh-auto-windows/actions/runs/52544745674#artifacts)
- [Mã nguồn PRO 2.0 bảo toàn](https://github.com/mattransoag/khanh-auto-windows/tree/release/2.0-preview)
- [Gói PRO 2.0 đã build](https://github.com/mattransoag/khanh-auto-windows/actions/runs/52542628899#artifacts)

## Các nhóm chức năng

| Nhóm | Khả năng / giới hạn |
|---|---|
| ISO Windows | Tải từ URL Microsoft do người dùng cung cấp; đối chiếu SHA-256 từ nguồn đáng tin cậy. |
| Chuẩn bị cài lại Windows | Mount ISO đã kiểm tra ở chế độ chỉ đọc; kiểm tra chữ ký Microsoft của setup.exe; chỉ mở Explorer theo lựa chọn. Không tự chạy Setup. |
| Sao lưu dữ liệu | Chọn dữ liệu Desktop, Documents và thư mục khác; sao lưu sang ổ vật lý riêng; kiểm tra manifest; phục hồi vào thư mục mới. |
| Ảnh hệ thống | WBAdmin/VSS, yêu cầu quản trị, ổ đích NTFS vật lý riêng và trống; xác nhận rõ trước khi chạy. |
| Ghost/WIM | Chụp phân vùng Windows offline chỉ đọc sang ổ riêng; kiểm tra WIM và SHA-256; thử bung vào thư mục mới trên ổ không hệ thống. Không ghi EFI, BCD hoặc phân vùng. |
| WinPE/WinRE | Danh sách kiểm tra, hướng dẫn chính thức và xuất kế hoạch; chưa tự tạo USB/WinPE hoặc tự khởi động. |
| Driver và phần mềm | Chẩn đoán và xuất driver; danh mục Office, Chrome, UniKey, 7-Zip và Windows Update từ nguồn chính thức; không tự cài. |
| Hỗ trợ kỹ thuật | DISM CheckHealth, SFC verifyonly, WinRE, mạng, máy in, máy scan, dịch vụ thẻ thông minh và số lượng chứng thư; không thu thập khóa/PIN. |
| Cập nhật | Kiểm tra build thành công trên GitHub; chỉ mở trang artifact, không tự thay thế EXE. |

## Dùng thử an toàn

1. Mở trang giới thiệu để chạy mô phỏng (không đụng tới máy).
2. Tại trang Actions, đăng nhập GitHub nếu cần, tải artifact **KhanhAutoWin-PRO-3.0-preview-win-x64**; giải nén. Kiểm tra SHA-256 file EXE theo file checksum kèm theo.
3. Thử trước trên máy ảo Windows x64, có snapshot và ổ dữ liệu thử nghiệm riêng. Không chạy chế độ quản trị hay thao tác sao lưu/ảnh hệ thống trên máy làm việc trước khi kiểm chứng.
4. Bản preview chưa có chữ ký số nhà phát hành. Không tắt SmartScreen/Defender để chạy chương trình.

## Kiểm thử

GitHub Actions build .NET 10 Windows x64 self-contained; chạy hai bộ self-test PRO 2.0 và 3.0, kiểm tra điều kiện đường dẫn/ổ đĩa, SHA-256, đối số, URL, fixture tạo riêng và các rào chắn logic. Run #8: **Success**. Artifact lưu 14 ngày theo workflow. Có cảnh báo biên dịch tên phương thức Parent trùng tên thuộc tính Control.Parent; build vẫn thành công.

Self-test không gọi Setup, WBAdmin, DISM capture/apply, format, thay đổi BCD hay khởi động lại. Chưa có kiểm thử tích hợp tạo và phục hồi ảnh hệ thống trong máy ảo; không coi đây là bản đã chứng nhận phục hồi Windows hoàn chỉnh. Không có thao tác cài Windows, format hoặc chỉnh phân vùng trên máy thật trong quá trình phát triển.

## Build từ mã nguồn

```powershell
dotnet publish KhanhAutoWin.csproj -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true
```

Mã nguồn 2.0 được bảo toàn ở nhánh release/2.0-preview; nhánh main là 3.0 preview. Chỉ sử dụng Windows/phần mềm có giấy phép phù hợp.
