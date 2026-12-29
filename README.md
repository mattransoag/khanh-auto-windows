# KHANH AUTO WINDOWS PRO 5.0.1 — TECHNICIAN (Startup Fix Preview)

Bản thử nghiệm Windows x64 dành cho kỹ thuật viên, giao diện tiếng Việt. Không tự cài driver hoặc Office. Không phải một bộ Windows ISO và không kèm Windows hay công cụ cấp phép.

## Tải và kiểm thử
- [Website](https://mattransoag.github.io/khanh-auto-windows/)
- [Tải 5.0.1 — gói đầy đủ thư viện, build #16 thành công](https://github.com/mattransoag/khanh-auto-windows/actions/runs/52559193416#artifacts). Giải nén toàn bộ ZIP `KhanhAutoWin-PRO-5.0.1-startup-fix-win-x64-full` (49,1 MB) vào thư mục cục bộ. Không di chuyển EXE riêng khỏi các DLL. Đối chiếu SHA256.txt. Artifact lưu 14 ngày; đăng nhập GitHub để tải.
- Mở KhanhAutoWin.exe. Gói tự chứa .NET 10 theo thư mục, tránh giải nén runtime từ EXE đơn. Không cần tự cài .NET; chưa ký số, dùng thử trong máy ảo Windows x64 trước.
- Nếu không mở được, chạy KIEM-TRA-KHOI-DONG.cmd. Chỉ kiểm tra mở và tự đóng cửa sổ, không chạy Setup hoặc lệnh đĩa. Nhật ký ứng dụng trong %LOCALAPPDATA%/KhanhAutoWindows/startup.log. Nhật ký host ở đường dẫn được hiện trong CMD. Không tắt bảo mật; nhật ký có thể chứa đường dẫn cá nhân, chỉ chia sẻ lỗi cần thiết.
- CI #16: biên dịch thành công, kiểm tra PowerShell, mở giao diện Technician thật và tự đóng (GUI_READY), 5 bộ fixture, manifest SHA-256 của tất cả file. Chưa xác minh trên máy người dùng. Tích hợp VHDX chỉ chạy khi chọn workflow_dispatch; chưa xác nhận ghi VHDX thực tế, cài Windows, boot WinPE hoặc khôi phục Windows hoàn chỉnh.
- [Build PRO 5.0 cũ để tham chiếu](https://github.com/mattransoag/khanh-auto-windows/actions/runs/52556793047#artifacts).

## Tính năng
- **ISO Vault:** dùng nguồn tải Microsoft, URL ISO và SHA-256 được cung cấp bởi người dùng từ Microsoft, kiểm tra hash ISO.
- **Setup tương tác:** ISO xác minh hash, mount chỉ đọc, xác minh chữ ký Microsoft, quản trị viên và xác nhận START-INTERACTIVE-SETUP. Không unattended, không tự kích hoạt Windows. Setup thật có thể thay đổi hệ thống và khởi động lại nếu người dùng tiếp tục; không dùng trong kiểm thử.
- **Disk LAB:** tạo VHDX mới theo GPT/MBR và thao tác phân vùng trên duy nhất ổ ảo do ứng dụng tạo, kiểm tra lại đường dẫn và ánh xạ, từ chối ổ hệ thống/boot/ổ vật lý. Xác nhận riêng cho thao tác ghi. Không phân vùng hoặc chuyển đổi GPT/MBR trên SSD/HDD vật lý.
- **Ghost LAB:** capture WIM và apply WIM/ESD bằng DISM trên VHDX; không phục hồi ổ Windows thật. Chuẩn bị boot EFI trên VHDX; chưa được thử boot.
- **Clone LAB:** sao chép file VHDX đã detach, xác minh SHA-256; không clone đĩa vật lý.
- **WinPE:** Build-WinPE-ISO.cmd yêu cầu Windows ADK và WinPE Add-on chính hãng đã cài đặt. Tạo ISO, không tạo hoặc format USB tự động.
- **Driver/Office:** kỹ thuật viên tự thực hiện.
- Tính năng mô phỏng web và các tiện ích bản cũ vẫn có sẵn.

## Bảo toàn mã nguồn
- [PRO 4.1](https://github.com/mattransoag/khanh-auto-windows/tree/release/4.1-preview)
- [PRO 4.0](https://github.com/mattransoag/khanh-auto-windows/tree/release/4.0-preview)
- [PRO 3.0](https://github.com/mattransoag/khanh-auto-windows/tree/release/3.0-preview)
- [PRO 2.0](https://github.com/mattransoag/khanh-auto-windows/tree/release/2.0-preview)

## Build / kiểm thử phát triển
Xem `.github/workflows/build.yml`. `dotnet publish` tạo Windows x64 self-contained; `--self-test` kiểm tra fixture. `vhd_integration` là kiểm thử tùy chọn với ổ ảo mới, chỉ GitHub-hosted runner; không chạy trên máy cá nhân. Không chạy các chức năng ghi ngoài môi trường thử nghiệm.
