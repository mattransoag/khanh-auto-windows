using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Principal;
using System.Text.Json;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length==1 && args[0]=="--self-test")
        {
            try { ProDashboard.SelfTestAsync().GetAwaiter().GetResult(); RescueDashboard.SelfTestAsync().GetAwaiter().GetResult(); return 0; }
            catch { return 1; }
        }
        ApplicationConfiguration.Initialize();
        Application.Run(new RescueDashboard());
        return 0;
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
        Text = "KHANH AUTO WINDOWS — Công cụ chẩn đoán";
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

internal sealed class ProDashboard : Form
{
    private readonly TextBox log = new() { Multiline = true, ReadOnly = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Both, WordWrap = true, BackColor = Color.FromArgb(19,34,57), ForeColor = Color.White, Font = new Font("Consolas",10) };
    private readonly FlowLayoutPanel actions = new() { Dock = DockStyle.Fill, AutoScroll = true, WrapContents = true };
    private readonly ProgressBar progress = new() { Dock = DockStyle.Fill, Minimum = 0, Maximum = 100 };
    private readonly Label state = new() { Text = "Sẵn sàng", Dock = DockStyle.Fill, ForeColor = Color.FromArgb(23,105,74), TextAlign = ContentAlignment.MiddleLeft };
    private readonly Button cancel = new() { Text = "Hủy tác vụ", Enabled = false, Dock = DockStyle.Right, Width = 130 };
    private CancellationTokenSource? cts;
    private bool busy;
    private string? labWim;
    private string? labHash;
    private static readonly string[] MicrosoftHosts = { "software.download.prss.microsoft.com", "software-download.microsoft.com", "download.microsoft.com", "go.microsoft.com", "www.microsoft.com" };
    private const long MaxIsoBytes = 20L * 1024 * 1024 * 1024;
    private const int MaxBackupFiles = 100000;
    private const long MaxManifestBytes = 32L * 1024 * 1024;

    public ProDashboard()
    {
        Text = "KHANH AUTO WINDOWS PRO — 2.0 Preview";
        StartPosition = FormStartPosition.CenterScreen; MinimumSize = new Size(850,650); ClientSize = new Size(1080,720);
        BackColor = Color.FromArgb(242,246,252); Font = new Font("Segoe UI",10);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 7, Padding = new Padding(22) };
        foreach (var size in new[] { 60, 60, 205, 22, 35 }) layout.RowStyles.Add(new RowStyle(SizeType.Absolute,size));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute,48));
        layout.Controls.Add(new Label { Text = "KHANH AUTO WINDOWS PRO 2.0", Dock = DockStyle.Fill, Font = new Font("Segoe UI",23,FontStyle.Bold), ForeColor = Color.FromArgb(18,51,106) },0,0);
        layout.Controls.Add(new Label { Text = "Tải ISO Microsoft • Sao lưu có SHA-256 • Phục hồi tệp sang thư mục mới • WIM phòng thử nghiệm. Không format, không cài Windows tự động, không thay đổi boot.", Dock = DockStyle.Fill },0,1);
        AddAction("Kiểm tra thiết bị", _ => { using var d = new Dashboard(); d.ShowDialog(this); return Task.CompletedTask; });
        AddAction("Tải ISO chính hãng", DownloadIsoAsync, true);
        AddAction("Kiểm tra ISO / SHA-256", HashLocalAsync, true);
        AddAction("Sao lưu thư mục", BackupAsync, true);
        AddAction("Xác minh bản sao lưu", VerifyBackupAsync, true);
        AddAction("Khôi phục tệp vào thư mục mới", RestoreBackupAsync, true);
        AddAction("Đọc thông tin WIM", InspectWimAsync);
        AddAction("Tạo WIM thử nghiệm", CaptureLabWimAsync);
        AddAction("Bung WIM thử nghiệm", ApplyLabWimAsync);
        AddAction("Mở hướng dẫn Microsoft WinPE", _ => { OpenWeb("https://learn.microsoft.com/windows-hardware/manufacture/desktop/capture-and-apply-windows-using-a-single-wim"); return Task.CompletedTask; });
        AddAction("Xuất nhật ký", _ => { using var d = new SaveFileDialog { Filter="Text (*.txt)|*.txt", FileName="KAW-Pro2-Log.txt", OverwritePrompt=true }; if(d.ShowDialog(this)==DialogResult.OK) File.WriteAllText(d.FileName,log.Text,Encoding.UTF8); return Task.CompletedTask; });
        layout.Controls.Add(actions,0,2); layout.Controls.Add(progress,0,3); layout.Controls.Add(state,0,4); layout.Controls.Add(log,0,5);
        var bottom = new Panel { Dock = DockStyle.Fill };
        bottom.Controls.Add(cancel); bottom.Controls.Add(new Label { Text = "PREVIEW • Chỉ dùng thiết bị thử nghiệm. WIM là ảnh thư mục thử, không phải bản sao toàn bộ hệ điều hành.", Dock = DockStyle.Fill, ForeColor = Color.FromArgb(126,75,21), TextAlign=ContentAlignment.MiddleLeft, Padding = new Padding(0,0,140,0) });
        layout.Controls.Add(bottom,0,6); Controls.Add(layout);
        cancel.Click += (_,_) => cts?.Cancel();
        FormClosing += (_,e) => { if(busy) { e.Cancel=true; MessageBox.Show(this,"Đang thực hiện tác vụ. Hủy nếu được hỗ trợ hoặc chờ hoàn tất.","An toàn",MessageBoxButtons.OK,MessageBoxIcon.Information); } };
        Write("Bản Preview 2.0. Tất cả tác vụ chỉ chạy sau lựa chọn và xác nhận của người dùng.");
    }

    private void AddAction(string title, Func<CancellationToken,Task> run, bool canCancel=false)
    {
        var b = new Button { Text=title, AutoSize=true, MinimumSize=new Size(176,40), Margin=new Padding(5), FlatStyle=FlatStyle.Flat, ForeColor=Color.White, BackColor=Color.FromArgb(32,102,229) };
        b.FlatAppearance.BorderSize=0;
        b.Click += async (_,_) =>
        {
            if (busy) return;
            busy=true; actions.Enabled=false; progress.Value=0; progress.Style=ProgressBarStyle.Continuous;
            using var token = new CancellationTokenSource(); cts=token; cancel.Enabled=canCancel; state.Text=title;
            try { await run(token.Token); state.Text="Đã kết thúc: " + title; }
            catch (OperationCanceledException) { state.Text="Đã hủy; dữ liệu chưa hoàn tất không được xem là bản sao hợp lệ."; Write(state.Text); }
            catch (Exception e) { state.Text="Không hoàn tất"; Write("LỖI: " + e.Message); MessageBox.Show(this,e.Message,"Không hoàn tất",MessageBoxButtons.OK,MessageBoxIcon.Warning); }
            finally { cts=null; cancel.Enabled=false; busy=false; actions.Enabled=true; progress.Style=ProgressBarStyle.Continuous; }
        };
        actions.Controls.Add(b);
    }

    private void Write(string message) => log.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
    private bool Confirm(string message) => MessageBox.Show(this,message,"Xác nhận thao tác",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
    private static void OpenWeb(string url) => Process.Start(new ProcessStartInfo(url){UseShellExecute=true});
    private string? Folder(string description)
    {
        using var d = new FolderBrowserDialog { Description=description, UseDescriptionForTitle=true, ShowNewFolderButton=true };
        return d.ShowDialog(this)==DialogResult.OK ? d.SelectedPath : null;
    }
    private string? PickFile(string title,string filter)
    {
        using var d = new OpenFileDialog { Title=title, Filter=filter, CheckFileExists=true, Multiselect=false };
        return d.ShowDialog(this)==DialogResult.OK ? d.FileName : null;
    }
    private string? SaveFile(string title,string filter,string name)
    {
        using var d = new SaveFileDialog { Title=title, Filter=filter, FileName=name, OverwritePrompt=false, AddExtension=true };
        if(d.ShowDialog(this)!=DialogResult.OK) return null;
        if(File.Exists(d.FileName)||Directory.Exists(d.FileName)) throw new IOException("Không ghi đè tệp hoặc thư mục đã có.");
        return d.FileName;
    }

    private static string LocalPath(string path)
    {
        var full=Path.GetFullPath(path);
        var root=Path.GetPathRoot(full) ?? throw new IOException("Không xác định được ổ đĩa.");
        if(root.Length!=3 || root[1]!=':' || root[2]!='\\' || !char.IsAsciiLetter(root[0])) throw new IOException("Chỉ chấp nhận đường dẫn ổ đĩa cục bộ có ký tự ổ.");
        var type=new DriveInfo(root).DriveType;
        if(type!=DriveType.Fixed && type!=DriveType.Removable) throw new IOException("Chỉ hỗ trợ ổ cục bộ hoặc ổ tháo rời, không hỗ trợ thư mục mạng.");
        return full;
    }
    private static void NoReparse(string path)
    {
        var full=LocalPath(path);
        string? p=full;
        while(p!=null)
        {
            if(File.Exists(p)||Directory.Exists(p))
                if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0) throw new IOException("Không hỗ trợ liên kết/junction hoặc điểm gắn ổ: "+p);
            p=Path.GetDirectoryName(p);
        }
    }
    private static bool Inside(string child,string parent)
    {
        var c=Path.GetFullPath(child); var p=Path.TrimEndingDirectorySeparator(Path.GetFullPath(parent));
        return c.Equals(p,StringComparison.OrdinalIgnoreCase)||c.StartsWith(p+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
    }
    private static string SafeSourceFolder(string path)
    {
        var p=LocalPath(path); NoReparse(p);
        if(!Directory.Exists(p)||Path.TrimEndingDirectorySeparator(p).Equals(Path.TrimEndingDirectorySeparator(Path.GetPathRoot(p)!),StringComparison.OrdinalIgnoreCase)) throw new IOException("Chọn thư mục con, không chọn toàn bộ ổ đĩa.");
        var windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var programs=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var programs86=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var common=Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        foreach(var protectedPath in new[]{windows,programs,programs86,common}) if(!string.IsNullOrWhiteSpace(protectedPath)&&(Inside(p,protectedPath)||Inside(protectedPath,p))) throw new IOException("Không hỗ trợ thư mục hệ thống hoặc thư mục chứa hệ thống.");
        return p;
    }
    private static string TargetParent(string path)
    {
        var p=LocalPath(path); NoReparse(p);
        if(!Directory.Exists(p)) throw new IOException("Thư mục đích chưa tồn tại.");
        var windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var programs=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var common=Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        foreach(var protectedPath in new[]{windows,programs,common}) if(!string.IsNullOrWhiteSpace(protectedPath)&&Inside(p,protectedPath)) throw new IOException("Không ghi vào thư mục hệ thống.");
        return p;
    }
    private static async Task<int> DiskNumberAsync(string path)
    {
        var root=Path.GetPathRoot(LocalPath(path))!; var letter=char.ToUpperInvariant(root[0]);
        var exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"System32","WindowsPowerShell","v1.0","powershell.exe");
        var psi=new ProcessStartInfo(exe){ UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true };
        psi.ArgumentList.Add("-NoProfile"); psi.ArgumentList.Add("-NonInteractive"); psi.ArgumentList.Add("-Command");
        psi.ArgumentList.Add("$ErrorActionPreference='Stop'; (Get-Partition -DriveLetter '"+letter+"').DiskNumber");
        using var p=Process.Start(psi)??throw new IOException("Không mở được công cụ kiểm tra đĩa.");
        var o=p.StandardOutput.ReadToEndAsync(); var e=p.StandardError.ReadToEndAsync();
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(20));
        try { await p.WaitForExitAsync(timeout.Token); } catch(OperationCanceledException){try{p.Kill();}catch{} throw new IOException("Không xác định được đĩa vật lý.");}
        var value=(await o).Trim(); _=await e;
        if(p.ExitCode!=0||!int.TryParse(value,out int n)||n<0) throw new IOException("Không xác định được một đĩa vật lý duy nhất. Dừng an toàn.");
        return n;
    }
    private static async Task RequireOtherDisk(string source,string dest)
    {
        if(await DiskNumberAsync(source)==await DiskNumberAsync(dest)) throw new IOException("Nguồn và đích nằm trên cùng đĩa vật lý. Chọn thiết bị lưu trữ khác.");
    }
    private static async Task RequireNonSystemDisk(string dest)
    {
        await RequireOtherDisk(Environment.SystemDirectory,dest);
    }

    private static bool ValidSha(string value) => value.Length==64 && value.All(Uri.IsHexDigit);
    private static bool AllowedUri(Uri? uri) => uri!=null && uri.IsAbsoluteUri && uri.Scheme==Uri.UriSchemeHttps && uri.Port==443 && string.IsNullOrEmpty(uri.UserInfo) && MicrosoftHosts.Contains(uri.IdnHost,StringComparer.OrdinalIgnoreCase);
    private (string url,string hash)? IsoDialog()
    {
        using var f=new Form { Text="Tải ISO từ Microsoft", Size=new Size(710,350), StartPosition=FormStartPosition.CenterParent, FormBorderStyle=FormBorderStyle.FixedDialog, MaximizeBox=false, MinimizeBox=false, Font=Font };
        var u=new TextBox { Dock=DockStyle.Fill }; var h=new TextBox { Dock=DockStyle.Fill };
        var open=new Button { Text="Mở Windows 11 chính hãng", AutoSize=true };
        open.Click+=(_,_)=>OpenWeb("https://www.microsoft.com/software-download/windows11");
        var open10=new Button { Text="Mở Windows 10", AutoSize=true }; open10.Click+=(_,_)=>OpenWeb("https://www.microsoft.com/software-download/windows10");
        var go=new Button{Text="Tiếp tục",DialogResult=DialogResult.OK,AutoSize=true}; var no=new Button{Text="Hủy",DialogResult=DialogResult.Cancel,AutoSize=true};
        var row=new FlowLayoutPanel{Dock=DockStyle.Fill}; row.Controls.Add(open);row.Controls.Add(open10);
        var last=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft};last.Controls.Add(go);last.Controls.Add(no);
        var t=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(15),RowCount=7,ColumnCount=1};
        foreach(var size in new[]{50,45,28,35,28,35,42}) t.RowStyles.Add(new RowStyle(SizeType.Absolute,size));
        t.Controls.Add(new Label{Text="Chọn phiên bản/ngôn ngữ trên Microsoft, sao chép liên kết tải ISO và SHA-256 tương ứng trong mục xác minh. Không dán liên kết bên thứ ba.",Dock=DockStyle.Fill});
        t.Controls.Add(row);t.Controls.Add(new Label{Text="Liên kết tải ISO HTTPS của Microsoft",Dock=DockStyle.Fill});t.Controls.Add(u);
        t.Controls.Add(new Label{Text="SHA-256 gồm 64 ký tự từ Microsoft (bắt buộc)",Dock=DockStyle.Fill});t.Controls.Add(h);t.Controls.Add(last);
        f.Controls.Add(t);f.AcceptButton=go;f.CancelButton=no;
        return f.ShowDialog(this)==DialogResult.OK?(u.Text.Trim(),h.Text.Trim()):null;
    }

    private async Task DownloadIsoAsync(CancellationToken ct)
    {
        var input=IsoDialog(); if(input==null)return;
        if(!Uri.TryCreate(input.Value.url,UriKind.Absolute,out var uri)||!AllowedUri(uri)||!ValidSha(input.Value.hash))throw new IOException("Liên kết hoặc SHA-256 không hợp lệ. Chỉ nhận HTTPS từ các máy chủ Microsoft được cho phép.");
        if(!uri.AbsolutePath.EndsWith(".iso",StringComparison.OrdinalIgnoreCase)) throw new IOException("Cần liên kết tải trực tiếp tới tệp .iso từ Microsoft.");
        string? selected=SaveFile("Lưu ISO đã xác minh","ISO (*.iso)|*.iso","Windows.iso");if(selected==null)return;
        var dest=LocalPath(selected); if(!dest.EndsWith(".iso",StringComparison.OrdinalIgnoreCase))throw new IOException("Tên tệp đích phải có đuôi .iso.");
        TargetParent(Path.GetDirectoryName(dest)!); NoReparse(dest);
        if(!Confirm("Tải bộ cài từ Microsoft vào:\n"+dest+"\nDung lượng có thể nhiều GB. Không tự chạy bộ cài."))return;
        var part=dest+".partial-"+Guid.NewGuid().ToString("N"); Write("Bắt đầu tải (không ghi URL có mã truy cập vào log).");
        using var handler=new HttpClientHandler { AllowAutoRedirect=false, UseCookies=false };
        using var http=new HttpClient(handler){Timeout=Timeout.InfiniteTimeSpan};
        HttpResponseMessage? response=null;
        try
        {
            for(int i=0;i<6;i++)
            {
                ct.ThrowIfCancellationRequested();
                if(!AllowedUri(uri)) throw new IOException("Đã chặn chuyển hướng ra ngoài máy chủ Microsoft.");
                response=await http.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead,ct);
                if((int)response.StatusCode>=300&&(int)response.StatusCode<400)
                {
                    var loc=response.Headers.Location ?? throw new IOException("Chuyển hướng thiếu địa chỉ.");
                    var next=loc.IsAbsoluteUri?loc:new Uri(uri!,loc);
                    response.Dispose(); response=null; uri=next; continue;
                }
                break;
            }
            if(response==null)throw new IOException("Quá nhiều chuyển hướng.");
            response.EnsureSuccessStatusCode();
            if(response.Content.Headers.ContentType?.MediaType?.Contains("html",StringComparison.OrdinalIgnoreCase)==true)throw new IOException("Máy chủ trả về trang web, không phải ISO.");
            long? total=response.Content.Headers.ContentLength;
            if(total.HasValue&&(total.Value<=0||total.Value>MaxIsoBytes))throw new IOException("Dung lượng ISO ngoài giới hạn 20 GiB.");
            if(total.HasValue&&new DriveInfo(Path.GetPathRoot(dest)!).AvailableFreeSpace<total.Value+64*1024*1024)throw new IOException("Ổ đĩa không đủ dung lượng.");
            long done=0; var sw=Stopwatch.StartNew(); byte[] buffer=new byte[1024*1024];
            await using(var network=await response.Content.ReadAsStreamAsync(ct))
            await using(var stream=new FileStream(part,FileMode.CreateNew,FileAccess.Write,FileShare.None,buffer.Length,true))
            {
                int n;
                while((n=await network.ReadAsync(buffer.AsMemory(),ct))>0)
                {
                    done+=n;if(done>MaxIsoBytes)throw new IOException("Quá giới hạn dung lượng.");
                    await stream.WriteAsync(buffer.AsMemory(0,n),ct);
                    if(sw.ElapsedMilliseconds>600){ state.Text=$"Tải: {done/1048576.0:F0} MiB"; if(total.HasValue)progress.Value=(int)Math.Min(99,done*100.0/total.Value);sw.Restart(); }
                }
                await stream.FlushAsync(ct);
            }
            if(done==0||(total.HasValue&&done!=total.Value))throw new IOException("Tải chưa đủ dữ liệu.");
            state.Text="Đang kiểm tra SHA-256...";
            var actual=await HashAsync(part,ct);
            if(!actual.Equals(input.Value.hash,StringComparison.OrdinalIgnoreCase))throw new IOException("SHA-256 KHÔNG KHỚP. Tệp .partial không được dùng.");
            ct.ThrowIfCancellationRequested();File.Move(part,dest,false); progress.Value=100;
            Write("ISO đã tải và khớp SHA-256 do người dùng cung cấp: "+dest); Write("SHA-256: "+actual);
        }
        catch(HttpRequestException){throw new IOException("Tải thất bại. Kiểm tra liên kết Microsoft, kết nối và hạn sử dụng; tệp dở dang không phải ISO hợp lệ.");}
        finally{response?.Dispose();}
    }

    private static async Task<string> HashAsync(string path,CancellationToken ct)
    {
        NoReparse(path); await using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,1024*1024,true);
        return Convert.ToHexString(await SHA256.HashDataAsync(stream,ct));
    }
    private async Task HashLocalAsync(CancellationToken ct)
    {
        var file=PickFile("Chọn ISO cần xác minh","ISO (*.iso)|*.iso");if(file==null)return;
        var hash=await HashAsync(file,ct);Write("SHA-256: "+hash+" — đối chiếu với giá trị công bố chính thức.");progress.Value=100;
    }

    public sealed record BackupItem(string RelativePath,long Size,string Sha256);
    public sealed record Manifest(string Format,string CreatedUtc,List<BackupItem> Files);

    private static List<string> WalkFiles(string source,CancellationToken ct)
    {
        NoReparse(source);var result=new List<string>();var pending=new Stack<string>();pending.Push(source);
        while(pending.Count>0)
        {
            ct.ThrowIfCancellationRequested();var dir=pending.Pop();NoReparse(dir);
            foreach(var entry in Directory.EnumerateFileSystemEntries(dir))
            {
                ct.ThrowIfCancellationRequested();var attr=File.GetAttributes(entry);
                if((attr&FileAttributes.ReparsePoint)!=0)throw new IOException("Phát hiện liên kết/junction; không sao lưu thiếu tệp: "+entry);
                if((attr&FileAttributes.Directory)!=0)pending.Push(entry);
                else {
                    if((attr&FileAttributes.Encrypted)!=0)throw new IOException("Tệp mã hóa EFS cần phương án chuyên dụng: "+entry);
                    result.Add(entry);if(result.Count>MaxBackupFiles)throw new IOException("Quá giới hạn số tệp. Sao lưu theo thư mục nhỏ hơn.");
                }
            }
        }
        return result;
    }
    private static string Under(string parent,string relative)
    {
        if(string.IsNullOrWhiteSpace(relative)||Path.IsPathRooted(relative)||relative.Contains(':')||relative.Split(new[]{'\\','/'},StringSplitOptions.RemoveEmptyEntries).Any(x=>x==".."||x=="."))throw new IOException("Đường dẫn manifest không an toàn.");
        var path=LocalPath(Path.Combine(parent,relative));
        if(!Inside(path,parent)||path.Equals(parent,StringComparison.OrdinalIgnoreCase))throw new IOException("Đường dẫn thoát thư mục đích.");
        NoReparse(path);return path;
    }
    private static string UniqueDirectory(string parent,string prefix)
    {
        NoReparse(parent);var candidate=Path.Combine(parent,prefix+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,8));
        if(Directory.Exists(candidate)||File.Exists(candidate))throw new IOException("Thư mục đích đã tồn tại.");
        Directory.CreateDirectory(candidate); NoReparse(candidate); return candidate;
    }
    private static async Task<BackupItem> CopyAndVerify(string source,string output,string relative,CancellationToken ct)
    {
        NoReparse(source);NoReparse(Path.GetDirectoryName(output)!);
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);NoReparse(output);
        string sha;long len;
        await using(var input=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read,1024*1024,true))
        {
            len=input.Length;
            await using(var target=new FileStream(output,FileMode.CreateNew,FileAccess.Write,FileShare.None,1024*1024,true)){await input.CopyToAsync(target,ct);await target.FlushAsync(ct);}
            input.Position=0;sha=Convert.ToHexString(await SHA256.HashDataAsync(input,ct));
        }
        if(new FileInfo(output).Length!=len||!sha.Equals(await HashAsync(output,ct),StringComparison.OrdinalIgnoreCase))throw new IOException("Tệp không khớp bản gốc: "+relative);
        return new BackupItem(relative,len,sha);
    }
    private async Task BackupAsync(CancellationToken ct)
    {
        var selected=Folder("Chọn thư mục tài liệu cần sao lưu"); if(selected==null)return;
        var from=SafeSourceFolder(selected);var d=Folder("Chọn thư mục trên ổ đĩa vật lý khác");if(d==null)return;
        var parent=TargetParent(d);if(Inside(parent,from)||Inside(from,parent))throw new IOException("Nguồn và đích không được lồng nhau.");
        await RequireOtherDisk(from,parent); await RequireNonSystemDisk(parent);
        if(!Confirm("Sao lưu chỉ tệp thông thường từ:\n"+from+"\nSang thiết bị khác: "+parent+"\nKhông ghi đè; không lưu ACL, ứng dụng, tệp khóa hoặc thuộc tính đặc biệt. Đóng các ứng dụng đang dùng dữ liệu."))return;
        var files=await Task.Run(()=>WalkFiles(from,ct),ct);
        if(files.Count==0)throw new IOException("Không có tệp để sao lưu.");
        long total=0;foreach(var file in files){ct.ThrowIfCancellationRequested();checked{total+=new FileInfo(file).Length;}}
        if(new DriveInfo(Path.GetPathRoot(parent)!).AvailableFreeSpace<total+64*1024*1024)throw new IOException("Đích không đủ dung lượng.");
        var working=UniqueDirectory(parent,"KAW-Backup-INCOMPLETE"); var data=Path.Combine(working,"files");Directory.CreateDirectory(data);
        Write("Thư mục sao lưu tạm: "+working);var list=new List<BackupItem>();
        foreach(var file in files)
        {
            ct.ThrowIfCancellationRequested();var rel=Path.GetRelativePath(from,file);var target=Under(data,rel);
            list.Add(await CopyAndVerify(file,target,rel,ct));
            progress.Value=Math.Min(99,list.Count*100/files.Count);state.Text=$"Đã kiểm tra {list.Count}/{files.Count} tệp";
            if(list.Count%25==0)Write(state.Text);
        }
        // Detect added/removed/modified source entries before certifying this copy.
        var second=await Task.Run(()=>WalkFiles(from,ct),ct);
        if(!files.ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(second))throw new IOException("Danh sách tệp nguồn đã thay đổi; không chứng nhận bản sao.");
        foreach(var entry in list)
        {
            var file=Under(from,entry.RelativePath);if(new FileInfo(file).Length!=entry.Size||!entry.Sha256.Equals(await HashAsync(file,ct),StringComparison.OrdinalIgnoreCase))throw new IOException("Dữ liệu nguồn thay đổi trong lúc sao lưu: "+entry.RelativePath);
        }
        var manifest=new Manifest("KAW-Backup-2",DateTime.UtcNow.ToString("O"),list);
        await File.WriteAllTextAsync(Path.Combine(working,"manifest.json"),JsonSerializer.Serialize(manifest,new JsonSerializerOptions{WriteIndented=true}),new UTF8Encoding(false),ct);
        var final=Path.Combine(parent,Path.GetFileName(working).Replace("INCOMPLETE-",""));
        ct.ThrowIfCancellationRequested();Directory.Move(working,final);progress.Value=100;Write("Đã sao lưu và đối chiếu "+list.Count+" tệp: "+final);
        Write("Không phải snapshot toàn bộ hệ thống; hãy thử mở các tệp quan trọng.");
    }
    private async Task<(string data,Manifest manifest)> ReadAndVerifyAsync(string folder,CancellationToken ct)
    {
        var root=LocalPath(folder);NoReparse(root);if(Path.GetFileName(Path.TrimEndingDirectorySeparator(root)).Contains("INCOMPLETE",StringComparison.OrdinalIgnoreCase))throw new IOException("Không dùng bản sao chưa hoàn tất.");
        string data=Path.Combine(root,"files"); string mf=Path.Combine(root,"manifest.json");NoReparse(data);NoReparse(mf);
        if(!Directory.Exists(data)||!File.Exists(mf)||new FileInfo(mf).Length>MaxManifestBytes)throw new IOException("Không phải bản sao lưu KAW hợp lệ.");
        var manifest=JsonSerializer.Deserialize<Manifest>(await File.ReadAllTextAsync(mf,ct))??throw new IOException("Manifest lỗi.");
        if(manifest.Format!="KAW-Backup-2"||manifest.Files==null||manifest.Files.Count==0||manifest.Files.Count>MaxBackupFiles)throw new IOException("Manifest không đúng định dạng.");
        var actual=await Task.Run(()=>WalkFiles(data,ct),ct);var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int n=0;
        foreach(var item in manifest.Files)
        {
            ct.ThrowIfCancellationRequested(); if(item==null||item.Sha256==null||!ValidSha(item.Sha256)||item.Size<0)throw new IOException("Manifest không hợp lệ.");
            var file=Under(data,item.RelativePath);if(!seen.Add(file)||!File.Exists(file)||new FileInfo(file).Length!=item.Size||!item.Sha256.Equals(await HashAsync(file,ct),StringComparison.OrdinalIgnoreCase))throw new IOException("Bản sao thiếu, trùng hoặc sai hash: "+item.RelativePath);
            progress.Value=Math.Min(99,++n*100/manifest.Files.Count);state.Text=$"Xác minh {n}/{manifest.Files.Count} tệp";
        }
        if(!seen.SetEquals(actual))throw new IOException("Bản sao chứa tệp ngoài manifest.");
        progress.Value=100;Write("Đã đối chiếu "+n+" tệp với manifest.");
        return(data,manifest);
    }
    private async Task VerifyBackupAsync(CancellationToken ct)
    {
        var root=Folder("Chọn thư mục KAW-Backup đã hoàn tất");if(root==null)return;
        await ReadAndVerifyAsync(root,ct);
    }
    private async Task RestoreBackupAsync(CancellationToken ct)
    {
        var folder=Folder("Chọn bản sao lưu KAW-Backup đã hoàn tất");if(folder==null)return;
        var verified=await ReadAndVerifyAsync(folder,ct);
        var d=Folder("Chọn thư mục cha để tạo bản khôi phục MỚI");if(d==null)return;
        var parent=TargetParent(d);
        if(Inside(parent,folder)||Inside(folder,parent))throw new IOException("Đích không được lồng với bản sao lưu.");
        if(!Confirm("Khôi phục vào một thư mục MỚI dưới:\n"+parent+"\nKhông ghi đè dữ liệu đang tồn tại."))return;
        long size=0;foreach(var item in verified.manifest.Files)checked{size+=item.Size;}
        if(new DriveInfo(Path.GetPathRoot(parent)!).AvailableFreeSpace<size+64*1024*1024)throw new IOException("Đích không đủ dung lượng.");
        var working=UniqueDirectory(parent,"KAW-Restore-INCOMPLETE");int n=0;Write("Khôi phục tạm: "+working);
        foreach(var item in verified.manifest.Files)
        {
            var source=Under(verified.data,item.RelativePath);var target=Under(working,item.RelativePath);
            var copy=await CopyAndVerify(source,target,item.RelativePath,ct);
            if(copy.Size!=item.Size||!copy.Sha256.Equals(item.Sha256,StringComparison.OrdinalIgnoreCase))throw new IOException("Bản sao đã thay đổi: "+item.RelativePath);
            progress.Value=Math.Min(99,++n*100/verified.manifest.Files.Count);state.Text=$"Khôi phục {n}/{verified.manifest.Files.Count}";
        }
        var final=Path.Combine(parent,Path.GetFileName(working).Replace("INCOMPLETE-",""));
        ct.ThrowIfCancellationRequested();Directory.Move(working,final);progress.Value=100;Write("Khôi phục và đối chiếu hoàn tất: "+final);
    }

    private static void RequireAdmin()
    {
        using var identity=WindowsIdentity.GetCurrent();
        if(!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))throw new IOException("DISM cần quyền quản trị. Chỉ thử trong máy ảo đã snapshot. Ứng dụng không tự nâng quyền.");
    }
    private async Task RunDismAsync(params string[] arguments)
    {
        RequireAdmin();var exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"System32","dism.exe");
        var psi=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
        psi.ArgumentList.Add("/English");foreach(var arg in arguments)psi.ArgumentList.Add(arg);
        using var p=Process.Start(psi)??throw new IOException("Không khởi chạy được DISM.");
        var o=p.StandardOutput.ReadToEndAsync();var e=p.StandardError.ReadToEndAsync();
        progress.Style=ProgressBarStyle.Marquee;state.Text="DISM đang hoạt động; không đóng ứng dụng.";
        await p.WaitForExitAsync();Write(await o);var err=await e;if(!string.IsNullOrWhiteSpace(err))Write(err);
        progress.Style=ProgressBarStyle.Continuous;
        if(p.ExitCode!=0)throw new IOException("DISM không thành công. Mã thoát "+p.ExitCode);
    }
    private async Task InspectWimAsync(CancellationToken _)
    {
        var file=PickFile("Chọn WIM chỉ đọc thông tin","WIM (*.wim)|*.wim");if(file==null)return;
        NoReparse(file);if(!file.EndsWith(".wim",StringComparison.OrdinalIgnoreCase))throw new IOException("Chỉ nhận WIM.");
        await RunDismAsync("/Get-ImageInfo","/ImageFile:"+file);progress.Value=100;
    }
    private async Task CaptureLabWimAsync(CancellationToken _)
    {
        RequireAdmin();
        var chosen=Folder("Chọn thư mục dữ liệu thử nghiệm có tên KAW-LAB-...");if(chosen==null)return;
        var source=SafeSourceFolder(chosen);if(!Path.GetFileName(Path.TrimEndingDirectorySeparator(source)).StartsWith("KAW-LAB-",StringComparison.OrdinalIgnoreCase))throw new IOException("Chỉ nhận thư mục thử nghiệm bắt đầu bằng KAW-LAB-. Không nhận ổ đĩa hoặc Windows đang chạy.");
        var sel=SaveFile("Lưu ảnh WIM mới trên đĩa khác hệ thống","WIM (*.wim)|*.wim","KAW-LAB.wim");if(sel==null)return;
        var dest=LocalPath(sel);if(!dest.EndsWith(".wim",StringComparison.OrdinalIgnoreCase))throw new IOException("Tên tệp phải có đuôi .wim.");
        var parent=TargetParent(Path.GetDirectoryName(dest)!);NoReparse(dest);
        await RequireOtherDisk(source,parent);await RequireNonSystemDisk(parent);
        if(Inside(dest,source))throw new IOException("Không lưu WIM trong thư mục nguồn.");
        if(!Confirm("CHỈ PHÒNG THỬ NGHIỆM: tạo ảnh WIM của thư mục dữ liệu\n"+source+"\nĐích: "+dest+"\nKhông chụp hệ điều hành hay phân vùng boot. Chỉ dùng máy ảo đã snapshot."))return;
        var files=await Task.Run(()=>WalkFiles(source,CancellationToken.None));if(files.Count==0)throw new IOException("Thư mục thử nghiệm rỗng.");
        string part=Path.Combine(parent,"KAW-LAB-INCOMPLETE-"+Guid.NewGuid().ToString("N")+".wim");
        await RunDismAsync("/Capture-Image","/ImageFile:"+part,"/CaptureDir:"+source,"/Name:KAW-LAB","/Compress:fast","/CheckIntegrity","/Verify");
        await RunDismAsync("/Get-ImageInfo","/ImageFile:"+part);
        var hash=await HashAsync(part,CancellationToken.None);File.Move(part,dest,false);
        labWim=dest;labHash=hash;progress.Value=100;Write("Đã tạo WIM thử nghiệm. SHA-256: "+labHash);Write("Có thể thử bung WIM này trong chính phiên làm việc hiện tại.");
    }
    private async Task ApplyLabWimAsync(CancellationToken _)
    {
        RequireAdmin();
        if(labWim==null||labHash==null||!File.Exists(labWim))throw new IOException("Chỉ cho phép WIM thử nghiệm do ứng dụng tạo trong phiên hiện tại.");
        if(!labHash.Equals(await HashAsync(labWim,CancellationToken.None),StringComparison.OrdinalIgnoreCase))throw new IOException("SHA-256 WIM đã thay đổi.");
        var choice=Folder("Chọn thư mục cha trên đĩa vật lý không chứa Windows");if(choice==null)return;
        var parent=TargetParent(choice);await RequireNonSystemDisk(parent);
        if(!Confirm("Thử bung WIM vào một thư mục hoàn toàn MỚI dưới:\n"+parent+"\nKhông format, không thay đổi boot, không cài Windows. Chỉ thực hiện trong máy ảo đã snapshot."))return;
        var target=UniqueDirectory(parent,"KAW-WIM-TEST-INCOMPLETE");Write("Thư mục test: "+target);
        await RunDismAsync("/Apply-Image","/ImageFile:"+labWim,"/Index:1","/ApplyDir:"+target,"/CheckIntegrity","/Verify");
        var final=Path.Combine(parent,Path.GetFileName(target).Replace("INCOMPLETE-",""));Directory.Move(target,final);progress.Value=100;Write("DISM đã bung ảnh vào thư mục thử nghiệm: "+final+" — chưa phải khôi phục hệ điều hành.");
    }

    // CI self-test uses only new fixture files in a uniquely named temp folder.
    // It does not access ISO servers, existing user files, or DISM.
    internal static async Task SelfTestAsync()
    {
        if(!AllowedUri(new Uri("https://software.download.prss.microsoft.com/fixture.iso"))||
           AllowedUri(new Uri("https://evil.example/fixture.iso"))||
           AllowedUri(new Uri("https://download.microsoft.com.evil.example/fixture.iso"))||
           AllowedUri(new Uri("http://download.microsoft.com/fixture.iso"))||
           AllowedUri(new Uri("https://user@download.microsoft.com/fixture.iso"))||
           ValidSha("invalid")) throw new InvalidOperationException("URL/hash validation test failed");
        var root=UniqueDirectory(Path.GetTempPath(),"KAW-CI-FIXTURE");
        var data=Path.Combine(root,"source");var dst=Path.Combine(root,"target");Directory.CreateDirectory(data);Directory.CreateDirectory(dst);
        var input=Path.Combine(data,"sample.txt");await File.WriteAllBytesAsync(input,new byte[]{97,98,99});
        var hash=await HashAsync(input,CancellationToken.None);
        if(hash!="BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD")throw new InvalidOperationException("SHA-256 fixture mismatch");
        var target=Under(dst,"sample.txt");var entry=await CopyAndVerify(input,target,"sample.txt",CancellationToken.None);
        if(entry.Size!=3||entry.Sha256!=hash||WalkFiles(dst,CancellationToken.None).Count!=1)throw new InvalidOperationException("Copy verification failed");
        bool rejected=false;try{_ = Under(dst,@"..\escape.txt");}catch(IOException){rejected=true;}if(!rejected)throw new InvalidOperationException("Path traversal not rejected");
        rejected=false;try{await CopyAndVerify(input,target,"sample.txt",CancellationToken.None);}catch(IOException){rejected=true;}if(!rejected)throw new InvalidOperationException("Overwrite not rejected");
        var manifest=new Manifest("KAW-Backup-2",DateTime.UtcNow.ToString("O"),new List<BackupItem>{entry});
        var serialized=JsonSerializer.Serialize(manifest);var parsed=JsonSerializer.Deserialize<Manifest>(serialized);
        if(parsed==null||parsed.Files.Count!=1||parsed.Files[0].Sha256!=hash)throw new InvalidOperationException("Manifest round trip failed");
        await File.WriteAllBytesAsync(target,new byte[]{120});if(await HashAsync(target,CancellationToken.None)==hash)throw new InvalidOperationException("Tamper detection failed");
    }
}
