# KHANH AUTO WINDOWS PRO 4.0 — ALL IN ONE

Bản **4.0.0-preview** tiếng Việt cho Windows x64, phát triển từ PRO 3.0. Đây là bản thử nghiệm, không phải trình cài/ghost 1-click đã được kiểm chứng phục hồi.

- [Website 4.0 và phòng thử chia ổ](https://mattransoag.github.io/khanh-auto-windows/)
- [GitHub Actions #10: gói EXE PRO 4.0, 45.1 MB, build và self-test thành công](https://github.com/mattransoag/khanh-auto-windows/actions/runs/52549760413#artifacts)
- [Mã nguồn PRO 3.0 được bảo toàn](https://github.com/mattransoag/khanh-auto-windows/tree/release/3.0-preview) · [Gói 3.0](https://github.com/mattransoag/khanh-auto-windows/actions/runs/52544745674#artifacts)
- [Mã nguồn PRO 2.0](https://github.com/mattransoag/khanh-auto-windows/tree/release/2.0-preview)

## Chức năng 4.0

| Nhóm | Phạm vi thực tế |
|---|---|
| Quản lý phân vùng LAB | Tạo, chia, gộp NTFS liền kề (bên phải rỗng), thay đổi kích thước, xóa, định dạng NTFS/FAT32/exFAT **chỉ trên mô hình in-memory**. GPT/MBR, giới hạn dung lượng, khóa hệ thống/Recovery mẫu và kiểm tra vùng trống liên tục. Không truy cập đĩa thật. |
| Ổ đĩa thật | Truy vấn Get-Disk, Get-Partition, Get-Volume chỉ đọc, nhận diện GPT/MBR, đĩa hệ thống/boot, bus type, dung lượng và sức khỏe. Có thể mở Disk Management gốc của Windows theo xác nhận, chỉ thử trên VM; ứng dụng không thực thi thao tác ghi. |
| SMART / reliability | Get-PhysicalDisk và Get-StorageReliabilityCounter nếu được thiết bị hỗ trợ; không có số đo không đồng nghĩa tốt. Không hiển thị serial/khóa bí mật. |
| Cấu hình | CPU, RAM, BIOS/UEFI, TPM và Secure Boot nếu hỗ trợ. Không tự chứng nhận tương thích Windows 11. |
| Cài lại / SSD / WinPE | Checklist có thể xuất ra tệp mới; hướng dẫn nguồn Microsoft và các bước sao lưu, khôi phục. Chưa triển khai clone SSD, sửa EFI/BCD, tự tạo WinPE hoặc tự chạy Setup. |
| ISO và backup | Giữ nguyên PRO 3.0: URL Microsoft và SHA-256 do người dùng cung cấp, mount ISO chỉ đọc, xác minh chữ ký Setup, sao lưu tệp sang đĩa vật lý riêng, WBAdmin/VSS có xác nhận. |
| Ghost/WIM | PRO 3.0 chụp volume Windows offline chỉ đọc và thử bung WIM vào thư mục riêng. Không phải phục hồi Windows khởi động được. |
| Driver, MTTQ | PRO 3.0 chẩn đoán và xuất driver, máy in, scan, mạng, dịch vụ ký số; danh mục Office/Chrome/UniKey/7-Zip và nguồn chính hãng. Không tự cài hoặc kích hoạt. |
| Báo cáo và cập nhật | Xuất báo cáo/checklist/sơ đồ LAB cục bộ, tệp mới không ghi đè; liên kết build GitHub, không tự thay EXE. |

## Kiểm thử và sử dụng

GitHub Actions #10: **Success**, artifact `KhanhAutoWin-PRO-4.0-preview-win-x64` (45.1 MB), checksum EXE kèm theo, lưu 14 ngày. Workflow .NET 10 Windows x64 kiểm thử 3 bộ fixture 2.0, 3.0, 4.0 trước khi đóng gói. Kiểm thử 4.0 chạy mô hình bộ nhớ: vùng trống, giới hạn MBR, tạo/chia/gộp/resize/format/xóa mẫu, chặn thao tác với phân vùng khóa, sai dung lượng, phân vùng liền kề, hệ tệp không hỗ trợ. CI không gọi các tác vụ Setup, WBAdmin, DISM, SMART hay Disk Management thực tế. Vẫn có cảnh báo biên dịch kế thừa ở tên phương thức RescueDashboard.Parent trùng Control.Parent.

1. Thử LAB trên website; không cần tải EXE.
2. Nếu thử ứng dụng desktop, tải artifact đăng nhập GitHub nếu cần, giải nén, kiểm tra SHA-256 EXE theo SHA256.txt. Bản chưa ký số; không tắt Defender hoặc SmartScreen.
3. Chỉ thử trên VM Windows x64 có snapshot và đĩa mẫu tách biệt. Chưa kiểm thử tích hợp thực tế truy vấn thiết bị, backup/restore hệ thống, GUI desktop trên Windows hoặc cài/boot Windows.
4. Không tự format, cài Windows, thay đổi phân vùng, BCD/EFI hay reboot máy thật. Việc sử dụng Disk Management ngoài mô hình là thao tác riêng do kỹ thuật viên quyết định; bản preview không tự thực thi.

## Build từ mã nguồn

```powershell
dotnet publish KhanhAutoWin.csproj -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true
```

Chỉ sử dụng phần mềm có giấy phép hợp lệ. Nhánh main dùng điểm khởi động Pro4Entry; mã nguồn 2.0/3.0 không bị xóa. Tài liệu chính thức: [Windows PE](https://learn.microsoft.com/windows-hardware/manufacture/desktop/winpe-intro), [Storage reliability](https://learn.microsoft.com/powershell/module/storage/get-storagereliabilitycounter), [Windows 11 specifications](https://www.microsoft.com/windows/windows-11-specifications).
