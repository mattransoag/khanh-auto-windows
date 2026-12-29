using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new Dashboard());
    }
}

internal sealed class Dashboard : Form
{
    private readonly TextBox output = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, Dock = DockStyle.Fill, BackColor = Color.FromArgb(17, 30, 50), ForeColor = Color.White, Font = new Font("Consolas", 10), WordWrap = false };
    private readonly ComboBox os = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 210 };
    private readonly FlowLayoutPanel buttons = new() { Dock = DockStyle.Fill, AutoScroll = true, WrapContents = true, Padding = new Padding(0, 8, 0, 8) };
    private bool busy;

    public Dashboard()
    {
        Text = "KHANH AUTO WINDOWS PRO — 1.0 Preview";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(760, 540);
        ClientSize = new Size(980, 630);
        BackColor = Color.FromArgb(242, 246, 252);
        Font = new Font("Segoe UI", 10);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(22) };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 115));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        var heading = new Label { Text = "KHANH AUTO WINDOWS PRO", Dock = DockStyle.Fill, Font = new Font("Segoe UI", 24, FontStyle.Bold), ForeColor = Color.FromArgb(19, 53, 110) };
        layout.Controls.Add(heading, 0, 0);
        layout.Controls.Add(new Label { Text = "Bản thử nghiệm chỉ đọc • Không format, không khởi động lại, không sửa phân vùng. Chưa thể tự cài hoặc bung ghost. Kiểm tra trước khi sử dụng trên máy thật.", Dock = DockStyle.Fill, ForeColor = Color.FromArgb(85, 100, 120) }, 0, 1);
        os.Items.AddRange(new object[] { "Windows 11", "Windows 10" }); os.SelectedIndex = 0;
        buttons.Controls.Add(os);
        AddButton("Kiểm tra thiết bị", async () => await RunScanAsync());
        AddButton("Mở trang tải Microsoft", () => { OpenOfficial(); return Task.CompletedTask; });
        AddButton("Tính SHA-256 ISO", async () => await HashIsoAsync());
        AddButton("Xuất báo cáo", () => { SaveReport(); return Task.CompletedTask; });
        AddButton("Lập kế hoạch", () => { ShowPlan(); return Task.CompletedTask; });
        layout.Controls.Add(buttons, 0, 2);
        layout.Controls.Add(output, 0, 3);
        layout.Controls.Add(new Label { Text = "An toàn: Không gửi dữ liệu ra ngoài. Chỉ mở trang Microsoft theo yêu cầu. Không có chức năng cài đặt tự động trong bản này.", Dock = DockStyle.Fill, ForeColor = Color.FromArgb(36, 112, 75), TextAlign = ContentAlignment.MiddleLeft }, 0, 4);
        Controls.Add(layout);
        Append("Sẵn sàng kiểm tra thiết bị. Hãy chọn chức năng.");
    }

    private void AddButton(string title, Func<Task> action)
    {
        var b = new Button { Text = title, AutoSize = true, MinimumSize = new Size(120, 38), BackColor = Color.FromArgb(32, 102, 229), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Margin = new Padding(5) };
        b.FlatAppearance.BorderSize = 0;
        b.Click += async (_, _) =>
        {
            if (busy) return;
            busy = true;
            buttons.Enabled = false;
            try { await action(); }
            catch (Exception e) { Append("Lỗi: " + e.Message); }
            finally { busy = false; buttons.Enabled = true; }
        };
        buttons.Controls.Add(b);
    }

    private void Append(string value) => output.AppendText(value + Environment.NewLine);

    private void OpenOfficial()
    {
        var url = os.SelectedIndex == 0 ? "https://www.microsoft.com/software-download/windows11" : "https://www.microsoft.com/software-download/windows10";
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        Append("Đã mở trang Microsoft. Chọn bộ cài phù hợp, không tải bản ghost không rõ nguồn.");
    }

    private async Task RunScanAsync()
    {
        Append("=== THÔNG TIN THIẾT BỊ (chỉ đọc) ===");
        Append("Kiến trúc: " + RuntimeInformation.OSArchitecture + " | OS: " + RuntimeInformation.OSDescription);
        foreach (var drive in DriveInfo.GetDrives())
        {
            try { if (drive.IsReady) Append($"{drive.Name} | {drive.DriveType} | {drive.AvailableFreeSpace / 1073741824.0:F1} GB trống / {drive.TotalSize / 1073741824.0:F1} GB"); }
            catch (IOException) { Append(drive.Name + " không đọc được."); }
            catch (UnauthorizedAccessException) { Append(drive.Name + " không có quyền đọc."); }
        }
        // The command is fixed and has no user-supplied arguments; no execution-policy changes.
        var command = "$ErrorActionPreference='Continue'; Get-CimInstance Win32_Processor | Select-Object Name,NumberOfCores; Get-CimInstance Win32_ComputerSystem | Select-Object TotalPhysicalMemory; Get-Disk | Select-Object Number,PartitionStyle,HealthStatus; Get-Tpm | Select-Object TpmPresent,TpmReady; try { 'SecureBoot: ' + (Confirm-SecureBootUEFI -ErrorAction Stop) } catch { 'SecureBoot: not verified' }";
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "WindowsPowerShell", "v1.0", "powershell.exe");
        var info = new ProcessStartInfo(path) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        info.ArgumentList.Add("-NoLogo"); info.ArgumentList.Add("-NoProfile"); info.ArgumentList.Add("-NonInteractive"); info.ArgumentList.Add("-Command"); info.ArgumentList.Add(command);
        using var proc = Process.Start(info) ?? throw new InvalidOperationException("Không thể mở PowerShell.");
        Task<string> stdout = proc.StandardOutput.ReadToEndAsync();
        Task<string> stderr = proc.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try { await proc.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException) { try { proc.Kill(); } catch (InvalidOperationException) { } Append("Hết thời gian kiểm tra. Chưa thể xác minh thiết bị."); return; }
        Append(await stdout); var warning = await stderr; if (!string.IsNullOrWhiteSpace(warning)) Append("Cảnh báo: " + warning);
        Append("Kết quả không chứng nhận khả năng tương thích Windows. Không có thay đổi hệ thống.");
    }

    private async Task HashIsoAsync()
    {
        using var dialog = new OpenFileDialog { Filter = "Windows ISO (*.iso)|*.iso", CheckFileExists = true, Multiselect = false };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        if (!string.Equals(Path.GetExtension(dialog.FileName), ".iso", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Chọn đúng tệp ISO.");
        Append("Đang đọc tệp ISO để tính SHA-256...");
        var hash = await Task.Run(async () => { await using var stream = File.OpenRead(dialog.FileName); return Convert.ToHexString(await SHA256.HashDataAsync(stream)); });
        Append("SHA-256: " + hash);
        Append("So sánh với giá trị SHA-256 do Microsoft cung cấp nếu có. Tính hash không tự chứng minh nguồn gốc.");
    }

    private void SaveReport()
    {
        using var dialog = new SaveFileDialog { Filter = "Text (*.txt)|*.txt", FileName = "KhanhAutoWin-Report.txt", OverwritePrompt = true };
        if (dialog.ShowDialog(this) == DialogResult.OK) { File.WriteAllText(dialog.FileName, output.Text, Encoding.UTF8); Append("Đã lưu báo cáo tại vị trí anh chọn."); }
    }

    private void ShowPlan()
    {
        Append("=== KẾ HOẠCH " + (os.SelectedItem?.ToString() ?? "Windows") + " ===");
        Append("1. Kiểm tra thiết bị và giấy phép.");
        Append("2. Sao lưu tài liệu ra ổ khác, thử mở lại; lưu khóa BitLocker an toàn nếu có.");
        Append("3. Tải ISO chính hãng và kiểm tra hash nếu có.");
        Append("4. Kiểm thử cài đặt và phục hồi WIM trên máy ảo.");
        Append("5. Xác nhận ổ đích và phương án phục hồi trước khi cài bằng công cụ Microsoft.");
        Append("Chức năng thực thi cài đặt/ghost chưa được triển khai.");
    }
}
