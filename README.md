# KHANH AUTO WINDOWS PRO — Preview 1.0

Công cụ hỗ trợ chuẩn bị cài đặt Windows an toàn, giao diện tiếng Việt.

- [Website demo](https://mattransoag.github.io/khanh-auto-windows/)
- [Kết quả build Windows x64](https://github.com/mattransoag/khanh-auto-windows/actions/runs/52540160720#artifacts)
- [GitHub Actions](https://github.com/mattransoag/khanh-auto-windows/actions)

## Đã triển khai

- Web: chọn hệ điều hành, chế độ dự kiến, checklist sao lưu, mô phỏng quy trình và xuất kế hoạch JSON.
- Desktop C# WinForms: đọc thông tin OS, CPU, RAM, ổ đĩa, TPM/Secure Boot nếu có quyền; tính SHA-256 ISO theo tệp người dùng chọn; mở nguồn tải chính hãng; xuất báo cáo cục bộ.
- Công cụ PowerShell chỉ đọc có thể tải từ website.
- CI GitHub Actions: build standalone Windows x64 và tạo SHA256.txt. Lượt build đầu tiên thành công; có gói thử nghiệm (khoảng 45 MB, lưu 14 ngày).

## Gói thử nghiệm

Mở Actions > Build Windows preview > lượt chạy thành công > Artifacts. Gói zip chứa KhanhAutoWin.exe và SHA256.txt. **EXE chưa được ký số, chưa kiểm thử chạy thực tế trên Windows. Chỉ thử trên máy ảo đã sao lưu/snapshot, không tắt cơ chế bảo mật hoặc bỏ qua cảnh báo.** Sau khi giải nén, đối chiếu SHA-256 với SHA256.txt. Kiểm tra hash chỉ giúp so sánh tính toàn vẹn, không thay thế chữ ký số.

## Build từ mã nguồn

Yêu cầu Windows x64 và .NET SDK 10.

```powershell
dotnet publish KhanhAutoWin.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
Get-FileHash publish/KhanhAutoWin.exe -Algorithm SHA256
```

## Chưa triển khai

- Tự động tải ISO hoàn chỉnh, tự cài Windows, tạo/bung ghost WIM/WinPE.
- Tự động sao lưu, cài driver/phần mềm hoặc chuyển đổi phân vùng.
- Ký số EXE, kiểm thử Windows thật và phát hành Release chính thức.

## Nguyên tắc an toàn

Không có lệnh format, ghi phân vùng, tự khởi động lại hoặc vô hiệu hóa bảo mật. Không thu thập dữ liệu từ xa, không chứa bản Windows/Office không phép. Không sử dụng máy cơ quan để thử cài Windows. Cần kiểm thử khôi phục trên máy ảo, bản sao lưu ngoài ổ đích được kiểm tra, khóa BitLocker nếu có và xác nhận của người dùng trước khi bổ sung thao tác cài/thay đổi dữ liệu.

Dự án độc lập, không liên kết chính thức với Microsoft.
