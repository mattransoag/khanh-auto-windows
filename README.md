# KHANH AUTO WINDOWS PRO — Preview 2.0

Ứng dụng hỗ trợ kỹ thuật cài đặt, sao lưu và phục hồi Windows có kiểm soát. Giao diện tiếng Việt.

- [Website PRO 2.0](https://mattransoag.github.io/khanh-auto-windows/)
- [Build và gói thử nghiệm PRO 2.0 x64](https://github.com/mattransoag/khanh-auto-windows/actions/runs/52542628899#artifacts)
- [GitHub Actions](https://github.com/mattransoag/khanh-auto-windows/actions)
- [Lượt build 1.0 để tham khảo](https://github.com/mattransoag/khanh-auto-windows/actions/runs/52540160720) (artifact có thời hạn)

## Chức năng desktop PRO 2.0

| Chức năng | Phạm vi |
|---|---|
| Chẩn đoán thiết bị | OS, CPU, RAM, ổ đĩa, TPM, Secure Boot nếu quyền cho phép |
| Tải ISO | Dán URL tải ISO trực tiếp do Microsoft cung cấp và SHA-256 tương ứng; chọn tệp đích mới, tiến độ và nút hủy; kiểm tra máy chủ ở từng chuyển hướng; hash phải khớp trước khi đổi tên .iso |
| Sao lưu thư mục | Chọn thư mục con, chọn đích trên đĩa vật lý khác và không chứa hệ thống; copy không ghi đè, SHA-256 từng tệp, kiểm tra lại nguồn và manifest |
| Kiểm tra và khôi phục tệp | Đối chiếu manifest; chống đường dẫn thoát; tạo thư mục mới và kiểm tra từng tệp |
| WIM lab | DISM đọc WIM; tạo ảnh thư mục thử KAW-LAB- trên đĩa khác hệ thống; bung ảnh do ứng dụng tạo trong chính phiên vào thư mục mới trên đĩa không chứa hệ thống |
| Nhật ký | Xuất cục bộ theo lựa chọn của người dùng |

Website chỉ mô phỏng và lập kế hoạch, không truy cập ổ đĩa hoặc thực thi cài đặt.

## Tải và thử nghiệm

Mở trang build 2.0 > **Artifacts** > **KhanhAutoWin-PRO-2.0-preview-win-x64** (gói khoảng 45 MB, lưu 14 ngày).
Gói gồm KhanhAutoWin.exe và SHA256.txt. So sánh SHA-256 sau giải nén để kiểm tra tính toàn vẹn; hash không thay thế chữ ký số. EXE chưa ký số, chưa kiểm thử giao diện/luồng nghiệp vụ đầy đủ trên Windows thật. Chỉ thử trong máy ảo có snapshot và dữ liệu mẫu; không bỏ qua cảnh báo bảo mật.

Ví dụ quy trình an toàn:
1. Dùng chức năng kiểm tra thiết bị.
2. Chọn Windows trên [Microsoft](https://www.microsoft.com/software-download/windows11), sao chép URL ISO trực tiếp và SHA-256 công bố tương ứng. URL thay đổi hoặc hết hạn có thể bị từ chối; không dùng nguồn thứ ba.
3. Dùng thư mục mẫu và hai đĩa ảo riêng để thử sao lưu. Mở lại từng tệp quan trọng và thử khôi phục sang thư mục mới. Thư mục INCOMPLETE hoặc tệp .partial không phải kết quả hợp lệ.
4. Nếu thử DISM, dùng máy ảo đã snapshot, thư mục mẫu KAW-LAB-... và đĩa ảo ngoài hệ thống. Chức năng cần quản trị viên nhưng không tự nâng quyền. Chỉ bung WIM tạo trong cùng phiên, không định dạng hay tạo boot.

## Build và kiểm thử tự động
Ứng dụng Windows x64 dùng .NET SDK 10.

```powershell
dotnet publish KhanhAutoWin.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
$p = Start-Process -FilePath (Resolve-Path publish/KhanhAutoWin.exe).Path -ArgumentList '--self-test' -PassThru -Wait
if ($p.ExitCode -ne 0) { throw 'Self-test failed' }
Get-FileHash publish/KhanhAutoWin.exe -Algorithm SHA256
```

CI #5: build và self-test thành công. Bài kiểm thử dùng tệp mẫu trong thư mục tạm: chặn host ngoài Microsoft, kiểm tra SHA-256, sao chép, chặn ghi đè/đường dẫn thoát, manifest và phát hiện sửa nội dung. Không chạy tải ISO nhiều GB, DISM thật, phân vùng hay kiểm thử phục hồi hệ điều hành.

## Giới hạn quan trọng
- Không tự chọn ISO/phiên bản từ Microsoft; người dùng cần chọn liên kết và checksum chính hãng.
- Sao lưu tệp thường, **không phải** snapshot/backup hệ thống: không giữ ACL, tệp mã hóa EFS, junction, ứng dụng, thư mục rỗng hay partition boot. Có thể dừng nếu tệp bị khóa hoặc không xác định được đĩa vật lý.
- WIM thử nghiệm là ảnh thư mục dữ liệu, không phải ghost Windows đầy đủ. Không format, không thay đổi BCD/boot, không cài Windows tự động, không bung vào phân vùng đang sử dụng.
- Chưa phát hành Release chính thức hay ký số. Không dùng trên máy cơ quan/máy chứa dữ liệu thật nếu chưa đánh giá, kiểm thử và có bản sao lưu đã phục hồi thử.

Microsoft hướng dẫn [tạo và áp dụng ảnh WIM](https://learn.microsoft.com/windows-hardware/manufacture/desktop/capture-and-apply-windows-using-a-single-wim) với môi trường WinPE và chuẩn bị phân vùng. Đó là giai đoạn tiếp theo, phải kiểm thử trong máy ảo và xác nhận đúng ổ đích. Dự án độc lập, không liên kết chính thức với Microsoft.
