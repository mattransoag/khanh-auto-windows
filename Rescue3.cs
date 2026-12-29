using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed class RescueDashboard : Form
{
    private readonly TextBox log = new() { Multiline=true, ReadOnly=true, Dock=DockStyle.Fill, ScrollBars=ScrollBars.Both, WordWrap=true, BackColor=Color.FromArgb(15,29,49), ForeColor=Color.FromArgb(218,232,250), Font=new Font("Consolas",10) };
    private readonly FlowLayoutPanel tools = new() { Dock=DockStyle.Fill, AutoScroll=true, WrapContents=true, Padding=new Padding(0,4,0,4) };
    private readonly Label status = new() { Dock=DockStyle.Fill, Text="Sẵn sàng · Chế độ an toàn", ForeColor=Color.FromArgb(32,117,78), TextAlign=ContentAlignment.MiddleLeft };
    private readonly ProgressBar progress = new() { Dock=DockStyle.Fill, Style=ProgressBarStyle.Continuous, Maximum=100 };
    private bool busy;
    private string? ownedIso;
    private string? offlineWim;
    private string? offlineHash;
    private readonly Color ink = Color.FromArgb(20,36,60);
    private readonly Color blue = Color.FromArgb(32,102,229);
    private const string Repo = "https://github.com/mattransoag/khanh-auto-windows";
    private const string Official11 = "https://www.microsoft.com/software-download/windows11";
    private const string Official10 = "https://www.microsoft.com/software-download/windows10";
    private const string WinPE = "https://learn.microsoft.com/windows-hardware/manufacture/desktop/capture-and-apply-windows-using-a-single-wim";
    private const string BackupDocs = "https://learn.microsoft.com/windows-server/administration/windows-commands/wbadmin-start-backup";
    private const string SetupDocs = "https://support.microsoft.com/windows/reinstall-windows-with-the-installation-media";
    private static readonly string[] ProtectedDirs = { Environment.GetFolderPath(Environment.SpecialFolder.Windows),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData) };

    public RescueDashboard()
    {
        Text="KHANH AUTO WINDOWS PRO 3.0 — Rescue & Deployment Preview";
        StartPosition=FormStartPosition.CenterScreen; MinimumSize=new Size(850,640);ClientSize=new Size(1130,730);
        BackColor=Color.FromArgb(242,246,252); Font=new Font("Segoe UI",10);
        var layout=new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=1, RowCount=7, Padding=new Padding(22) };
        foreach(var s in new[]{68,45,250,26,30})layout.RowStyles.Add(new RowStyle(SizeType.Absolute,s));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,43));
        var heading = new Label { Text="KHANH AUTO WINDOWS PRO 3.0", Dock=DockStyle.Fill, Font=new Font("Segoe UI",25,FontStyle.Bold), ForeColor=ink };
        layout.Controls.Add(heading,0,0);
        layout.Controls.Add(new Label { Text="Trung tâm kỹ thuật MTTQ  •  Windows Rescue & Deployment  •  Không format, không thay đổi boot, không cài Windows tự động", Dock=DockStyle.Fill, ForeColor=Color.FromArgb(82,100,126) },0,1);
        Add("Tải ISO & sao lưu tệp 2.0","Các chức năng tải, đối chiếu, phục hồi thư mục.",_=>{ using var f=new ProDashboard();f.ShowDialog(this);return Task.CompletedTask;});
        Add("Chuẩn bị cài Windows","Xác minh hash, mount ISO chỉ đọc, kiểm tra chữ ký Setup.",PrepareSetupAsync);
        Add("Tháo ISO đã gắn bởi app","Không tháo ảnh do chương trình khác gắn.",DetachIsoAsync);
        Add("Sao lưu ảnh hệ thống","WBAdmin VSS, đĩa đích riêng rỗng, yêu cầu quản trị.",SystemBackupAsync);
        Add("Xem phiên bản sao lưu","Đọc catalog WBAdmin; chưa chứng nhận khôi phục.",ListBackupAsync);
        Add("Tạo WIM Windows offline","Chỉ đĩa Windows offline chỉ đọc, khác đĩa hệ thống.",CaptureOfflineAsync);
        Add("Thử bung WIM đã tạo","Thư mục mới trên đĩa khác; không ghi phân vùng.",ApplyOfflineLabAsync);
        Add("Kế hoạch cứu hộ WinPE","Hướng dẫn WinPE, WinRE, phục hồi có kiểm soát.",RecoveryPlanAsync);
        Add("Kiểm tra & xuất driver","PnPUtil, Windows Update, xuất sang thư mục mới.",DriversAsync);
        Add("Danh mục phần mềm MTTQ","Nguồn chính hãng, Office có giấy phép, UniKey.",SoftwareCatalogAsync);
        Add("Kiểm tra sức khỏe Windows","DISM CheckHealth, SFC VerifyOnly, WinRE.",HealthAsync);
        Add("Mạng, máy in, máy scan","Đọc cấu hình cục bộ, không đổi cài đặt mạng.",OfficeDiagnosticsAsync);
        Add("Hỗ trợ ký số","Đọc trạng thái thiết bị thẻ, không đọc PIN/khóa.",SigningAsync);
        Add("Kiểm tra cập nhật GitHub","Tra lượt build thành công; không tự thay EXE.",UpdateAsync);
        Add("Xuất báo cáo kỹ thuật","Lưu nhật ký theo lựa chọn của người dùng.",ExportLogAsync);
        layout.Controls.Add(tools,0,2);layout.Controls.Add(status,0,3);layout.Controls.Add(progress,0,4);layout.Controls.Add(log,0,5);
        layout.Controls.Add(new Label{Text="PREVIEW 3.0 · Kiểm thử trên máy ảo có snapshot và đĩa ảo riêng. Không coi backup là đã phục hồi thành công khi chưa thử. Không tự tải nguồn không xác thực.", Dock=DockStyle.Fill, ForeColor=Color.FromArgb(127,78,23), TextAlign=ContentAlignment.MiddleLeft},0,6);
        Controls.Add(layout); FormClosing+=(_,e)=>{if(busy){e.Cancel=true;MessageBox.Show(this,"Tác vụ đang chạy. Chờ kết thúc để tránh tệp không đầy đủ.","An toàn");}};
        Write("Sẵn sàng. Các nút mở quy trình riêng, không có thao tác thay đổi phân vùng hay cài hệ điều hành tự động.");
    }

    private void Add(string title,string summary,Func<CancellationToken,Task> run)
    {
        var card=new Panel { Width=327, Height=90, Margin=new Padding(5), BackColor=Color.White, BorderStyle=BorderStyle.FixedSingle };
        var b=new Button { Text=title, Dock=DockStyle.Top, Height=38, FlatStyle=FlatStyle.Flat, ForeColor=Color.White, BackColor=blue, Font=new Font("Segoe UI",10,FontStyle.Bold) };b.FlatAppearance.BorderSize=0;
        var text=new Label { Text=summary,Dock=DockStyle.Fill,Padding=new Padding(8,5,8,4),ForeColor=ink };
        card.Controls.Add(text);card.Controls.Add(b);tools.Controls.Add(card);
        b.Click+=async(_,_)=>{
            if(busy)return;busy=true;tools.Enabled=false;status.Text=title;progress.Value=0;
            try{await run(CancellationToken.None);status.Text="Đã kết thúc · "+title;}
            catch(Exception ex){status.Text="Dừng an toàn · "+title;Write("LỖI: "+ex.Message);MessageBox.Show(this,ex.Message,"Không hoàn tất",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
            finally{busy=false;tools.Enabled=true;progress.Style=ProgressBarStyle.Continuous;}
        };
    }
    private void Write(string text)=>log.AppendText($"[{DateTime.Now:HH:mm:ss}] {text}{Environment.NewLine}");
    private static void Open(string uri)=>Process.Start(new ProcessStartInfo(uri){UseShellExecute=true});
    private bool Confirm(string text)=>MessageBox.Show(this,text,"Xác nhận thao tác",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
    private bool Phrase(string title,string message,string required)
    {
        using var f=new Form{Text=title,StartPosition=FormStartPosition.CenterParent,Size=new Size(690,310),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,Font=Font};
        var label=new Label{Text=message+"\n\nNhập chính xác: "+required,Dock=DockStyle.Fill,Padding=new Padding(13),AutoSize=false};
        var input=new TextBox{Dock=DockStyle.Top};var row=new FlowLayoutPanel{Dock=DockStyle.Bottom,FlowDirection=FlowDirection.RightToLeft,Height=54,Padding=new Padding(6)};
        var ok=new Button{Text="Xác nhận",Enabled=false,DialogResult=DialogResult.OK,AutoSize=true};var no=new Button{Text="Hủy",DialogResult=DialogResult.Cancel,AutoSize=true};row.Controls.Add(ok);row.Controls.Add(no);
        input.TextChanged+=(_,_)=>ok.Enabled=string.Equals(input.Text.Trim(),required,StringComparison.Ordinal);
        f.Controls.Add(label);f.Controls.Add(input);f.Controls.Add(row);f.AcceptButton=ok;f.CancelButton=no;
        return f.ShowDialog(this)==DialogResult.OK && input.Text.Trim()==required;
    }
    private string? TextPrompt(string title,string hint)
    {
        using var f=new Form{Text=title,StartPosition=FormStartPosition.CenterParent,Size=new Size(660,210),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,Font=Font};
        var label=new Label{Text=hint,Dock=DockStyle.Top,Height=55,Padding=new Padding(10)};
        var field=new TextBox{Dock=DockStyle.Top};var row=new FlowLayoutPanel{Dock=DockStyle.Bottom,FlowDirection=FlowDirection.RightToLeft,Height=45};
        var ok=new Button{Text="Tiếp tục",DialogResult=DialogResult.OK,AutoSize=true};var no=new Button{Text="Hủy",DialogResult=DialogResult.Cancel,AutoSize=true};row.Controls.Add(ok);row.Controls.Add(no);
        f.Controls.Add(field);f.Controls.Add(label);f.Controls.Add(row);f.AcceptButton=ok;f.CancelButton=no;
        return f.ShowDialog(this)==DialogResult.OK?field.Text.Trim():null;
    }
    private string? FileInput(string title,string filter)
    {
        using var d=new OpenFileDialog{Title=title,Filter=filter,Multiselect=false,CheckFileExists=true};
        return d.ShowDialog(this)==DialogResult.OK?d.FileName:null;
    }
    private string? FolderInput(string title)
    {
        using var d=new FolderBrowserDialog{Description=title,UseDescriptionForTitle=true,ShowNewFolderButton=true};return d.ShowDialog(this)==DialogResult.OK?d.SelectedPath:null;
    }
    private string? SaveInput(string title,string filter,string name)
    {
        using var d=new SaveFileDialog{Title=title,Filter=filter,FileName=name,OverwritePrompt=false,AddExtension=true};
        if(d.ShowDialog(this)!=DialogResult.OK)return null;
        if(File.Exists(d.FileName)||Directory.Exists(d.FileName))throw new IOException("Không ghi đè tệp hoặc thư mục có sẵn.");
        return d.FileName;
    }
    private static bool ValidHash(string s)=>s.Length==64&&s.All(Uri.IsHexDigit);
    private static string LocalPath(string path)
    {
        string f=Path.GetFullPath(path),root=Path.GetPathRoot(f)??"";
        if(root.Length!=3||root[1]!=':'||root[2]!='\\'||!char.IsAsciiLetter(root[0])) throw new IOException("Chỉ nhận đường dẫn ổ đĩa cục bộ.");
        var t=new DriveInfo(root).DriveType;
        if(t!=DriveType.Fixed&&t!=DriveType.Removable)throw new IOException("Không hỗ trợ ổ mạng hoặc ổ quang làm đích.");
        return f;
    }
    private static string RootDrive(string p)
    {
        string path=LocalPath(p);var root=Path.GetPathRoot(path)!;
        if(!Path.TrimEndingDirectorySeparator(path).Equals(Path.TrimEndingDirectorySeparator(root),StringComparison.OrdinalIgnoreCase))throw new IOException("Chọn đúng thư mục gốc ổ đĩa (ví dụ E:\\), không chọn thư mục con.");
        return root;
    }
    private static string DriveKey(string path)=>char.ToUpperInvariant(Path.GetPathRoot(LocalPath(path))![0])+":";
    private static bool Under(string p,string basePath)
    {
        string full=Path.GetFullPath(p),baseFull=Path.GetFullPath(basePath);
        string prefix=Path.EndsInDirectorySeparator(baseFull)?baseFull:baseFull+Path.DirectorySeparatorChar;
        return full.Equals(baseFull,StringComparison.OrdinalIgnoreCase)||full.StartsWith(prefix,StringComparison.OrdinalIgnoreCase);
    }
    private static void NoReparse(string path)
    {
        for(string? p=LocalPath(path);p!=null;p=Path.GetDirectoryName(p))
            if(File.Exists(p)||Directory.Exists(p))
                if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new IOException("Không dùng đường dẫn liên kết/junction: "+p);
    }
    private static string Parent(string p)
    {
        string f=LocalPath(p);NoReparse(f);if(!Directory.Exists(f))throw new IOException("Thư mục đích không tồn tại.");
        foreach(var prot in ProtectedDirs)if(!string.IsNullOrWhiteSpace(prot)&&Under(f,prot))throw new IOException("Không ghi vào thư mục hệ thống.");
        return f;
    }
    private static string UniqueDir(string parent,string prefix)
    {
        Parent(parent);var p=Path.Combine(parent,prefix+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,8));
        if(File.Exists(p)||Directory.Exists(p))throw new IOException("Trùng thư mục đích.");Directory.CreateDirectory(p);NoReparse(p);return p;
    }
    private static async Task<string> Hash(string path)
    {
        NoReparse(path);await using var s=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,1024*1024,true);return Convert.ToHexString(await SHA256.HashDataAsync(s));
    }
    private static void Admin()
    {
        using var id=WindowsIdentity.GetCurrent();if(!new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator))throw new IOException("Cần quyền quản trị trong máy ảo thử nghiệm. Ứng dụng không tự nâng quyền.");
    }
    private static string SystemExe(string file)=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"System32",file);
    private sealed record CmdResult(int Code,string Stdout,string Stderr);
    private static async Task<CmdResult> Command(string exe,IEnumerable<string> args,IReadOnlyDictionary<string,string>? env=null,int? timeoutSeconds=120)
    {
        var psi=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var a in args)psi.ArgumentList.Add(a);if(env!=null)foreach(var kv in env)psi.Environment[kv.Key]=kv.Value;
        using var p=Process.Start(psi)??throw new IOException("Không khởi chạy được công cụ Windows.");
        var stdout=p.StandardOutput.ReadToEndAsync();var stderr=p.StandardError.ReadToEndAsync();
        if(timeoutSeconds.HasValue)
        {
            using var ct=new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds.Value));
            try{await p.WaitForExitAsync(ct.Token);}
            catch(OperationCanceledException){try{p.Kill();}catch(InvalidOperationException){} throw new IOException("Quá thời gian kiểm tra. Không có kết luận chắc chắn.");}
        }
        else await p.WaitForExitAsync();
        return new CmdResult(p.ExitCode,await stdout,await stderr);
    }
    private static Task<CmdResult> Ps(string fixedScript,IReadOnlyDictionary<string,string>? env=null,int? timeout=120)
        =>Command(SystemExe(Path.Combine("WindowsPowerShell","v1.0","powershell.exe")),new[]{"-NoLogo","-NoProfile","-NonInteractive","-Command",fixedScript},env,timeout);
    private void Result(string title,CmdResult result,bool requireSuccess=true)
    {
        Write(title+" | exit "+result.Code);if(!string.IsNullOrWhiteSpace(result.Stdout))Write(result.Stdout.Trim());if(!string.IsNullOrWhiteSpace(result.Stderr))Write(result.Stderr.Trim());
        if(requireSuccess&&result.Code!=0)throw new IOException(title+" không thành công: "+result.Code);
    }
    private sealed record DiskData(int Number,bool IsBoot,bool IsSystem,bool IsReadOnly,bool IsOffline,string UniqueId,string FriendlyName);
    private static async Task<DiskData> DiskInfo(string path)
    {
        var key=DriveKey(path);
        var r=await Ps("$ErrorActionPreference='Stop'; $p=@(Get-Partition -DriveLetter $env:KAW_DRIVE.Substring(0,1)); if($p.Count -ne 1){throw 'Ambiguous partition'}; $d=Get-Disk -Number $p[0].DiskNumber; $d | Select-Object Number,IsBoot,IsSystem,IsReadOnly,IsOffline,UniqueId,FriendlyName | ConvertTo-Json -Compress",new Dictionary<string,string>{{"KAW_DRIVE",key}},20);
        if(r.Code!=0)throw new IOException("Không xác định được đĩa vật lý: "+key);
        var d=JsonSerializer.Deserialize<DiskData>(r.Stdout.Trim(),new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??throw new IOException("Thông tin đĩa không hợp lệ.");
        if(d.Number<0||string.IsNullOrWhiteSpace(d.UniqueId)||d.IsOffline)throw new IOException("Đĩa không được xác minh đầy đủ.");
        return d;
    }
    private static bool SameDisk(DiskData a,DiskData b)=>a.Number==b.Number||a.UniqueId.Equals(b.UniqueId,StringComparison.OrdinalIgnoreCase);
    private static async Task<DiskData> SafeTarget(string target)
    {
        var d=await DiskInfo(target);var os=await DiskInfo(Environment.SystemDirectory);
        if(d.IsBoot||d.IsSystem||d.IsReadOnly||SameDisk(d,os))throw new IOException("Đích phải là đĩa vật lý khác Windows, ghi được, không phải đĩa boot/system.");
        return d;
    }
    private static async Task Recheck(string path,DiskData expected)
    {
        var now=await DiskInfo(path);
        if(now.Number!=expected.Number||!now.UniqueId.Equals(expected.UniqueId,StringComparison.OrdinalIgnoreCase)||now.IsBoot!=expected.IsBoot||now.IsSystem!=expected.IsSystem||now.IsReadOnly!=expected.IsReadOnly||now.IsOffline!=expected.IsOffline)throw new IOException("Danh tính hoặc trạng thái đĩa đã thay đổi; dừng.");
    }
    private static bool DedicatedRoot(string root)
    {
        NoReparse(root);return Directory.EnumerateFileSystemEntries(root).All(p=>{
            var n=Path.GetFileName(p);return n.Equals("System Volume Information",StringComparison.OrdinalIgnoreCase)||n.Equals("$RECYCLE.BIN",StringComparison.OrdinalIgnoreCase);
        });
    }
    private static string[] BackupArgs(string systemDrive,string targetDrive)
    {
        static bool Key(string s)=>s.Length==2&&char.IsAsciiLetter(s[0])&&s[1]==':';
        if(!Key(systemDrive)||!Key(targetDrive)||systemDrive.Equals(targetDrive,StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Ổ sao lưu không hợp lệ.");
        return new[]{"start","backup","-backupTarget:"+targetDrive,"-include:"+systemDrive,"-allCritical","-vssCopy","-quiet"};
    }
    private async Task SystemBackupAsync(CancellationToken _)
    {
        Admin();string? chosen=FolderInput("Chọn GỐC một ổ NTFS chuyên sao lưu, chưa chứa dữ liệu");if(chosen==null)return;
        string root=RootDrive(chosen);NoReparse(root);var target=await SafeTarget(root);
        var drive=new DriveInfo(root);if(!drive.DriveFormat.Equals("NTFS",StringComparison.OrdinalIgnoreCase)||!DedicatedRoot(root))throw new IOException("Đích phải là ổ NTFS riêng, rỗng (không có dữ liệu/bản backup trước). Ứng dụng không xóa hoặc format.");
        var source=new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)!);
        long used=source.TotalSize-source.AvailableFreeSpace;
        if(drive.AvailableFreeSpace<used+1024L*1024*1024)throw new IOException("Dung lượng đích chưa đủ cho ước tính tối thiểu. Các phân vùng critical có thể cần thêm dung lượng.");
        if(!Phrase("Sao lưu ảnh hệ thống",$"WBAdmin VSS copy sẽ ghi một bản sao hệ thống mới lên {root}\nĐĩa số {target.Number}: {target.FriendlyName}\nChỉ thử trong máy ảo hoặc ổ dành riêng đã được xác nhận rỗng. Không format hay xóa dữ liệu. Quá trình có thể lâu và không tự dừng.", "SAO LUU HE THONG"))return;
        await Recheck(root,target);if(!DedicatedRoot(root))throw new IOException("Ổ đích không còn rỗng; dừng.");
        progress.Style=ProgressBarStyle.Marquee;
        var args=BackupArgs(DriveKey(Environment.SystemDirectory),DriveKey(root));
        var backup=await Command(SystemExe("wbadmin.exe"),args,null,null);Result("WBAdmin start backup",backup);
        var versions=await Command(SystemExe("wbadmin.exe"),new[]{"get","versions","-backupTarget:"+DriveKey(root)},null,180);Result("WBAdmin catalog",versions);
        progress.Value=100;Write("WBAdmin báo tạo và đọc được catalog. Chưa chứng nhận phục hồi; thử System Image Recovery trong máy ảo với bản sao này.");
    }
    private async Task ListBackupAsync(CancellationToken _)
    {
        Admin();var selected=FolderInput("Chọn gốc ổ chứa WindowsImageBackup");if(selected==null)return;var root=RootDrive(selected);NoReparse(root);
        Result("WBAdmin get versions",await Command(SystemExe("wbadmin.exe"),new[]{"get","versions","-backupTarget:"+DriveKey(root)},null,120));progress.Value=100;
    }

    private async Task PrepareSetupAsync(CancellationToken _)
    {
        Admin();var iso=FileInput("Chọn ISO Windows tải từ Microsoft","ISO (*.iso)|*.iso");if(iso==null)return;
        iso=LocalPath(iso);NoReparse(iso);if(!iso.EndsWith(".iso",StringComparison.OrdinalIgnoreCase))throw new IOException("Chỉ nhận tệp ISO.");
        var expected=TextPrompt("Xác minh ISO","Nhập SHA-256 64 ký tự do Microsoft công bố đúng phiên bản/ngôn ngữ. Không nhập hash từ nguồn không tin cậy.");if(expected==null)return;
        if(!ValidHash(expected))throw new IOException("SHA-256 không hợp lệ.");
        if(!Confirm("Kiểm tra hash rồi gắn ISO chỉ đọc:\n"+iso+"\nỨng dụng không tự chạy setup.exe, không cài đặt hay đổi boot. Chỉ thử trên máy ảo."))return;
        status.Text="Đang đọc SHA-256 ISO...";
        var actual=await Hash(iso);if(!actual.Equals(expected,StringComparison.OrdinalIgnoreCase))throw new IOException("ISO không khớp SHA-256. Không gắn.");
        Write("ISO khớp SHA-256 do người dùng cung cấp: "+actual);
        var env=new Dictionary<string,string>{{"KAW_ISO",iso}};
        // The input path is passed through an environment variable, not interpolated into PowerShell.
        var check=await Ps("$ErrorActionPreference='Stop'; $i=Get-DiskImage -ImagePath $env:KAW_ISO; if($i.Attached){'attached'}else{'not-attached'}",env,40);
        if(check.Code!=0||check.Stdout.Trim()!="not-attached")throw new IOException("ISO đang gắn hoặc không xác định được trạng thái. Không quản lý ảnh của chương trình khác.");
        if(ownedIso!=null)throw new IOException("Ứng dụng đã gắn một ISO khác; tháo ISO trước.");
        var mounted=await Ps("$ErrorActionPreference='Stop'; Mount-DiskImage -ImagePath $env:KAW_ISO -Access ReadOnly -PassThru | Out-Null; 'MOUNTED'",env,90);
        if(mounted.Code!=0||!mounted.Stdout.Contains("MOUNTED"))throw new IOException("Không xác minh được quá trình mount. Kiểm tra File Explorer trước khi thử lại.");
        ownedIso=iso;
        var info=await Ps("$ErrorActionPreference='Stop'; $i=Get-DiskImage -ImagePath $env:KAW_ISO; $v=@($i|Get-Volume|Where-Object DriveLetter); if($v.Count -ne 1){throw 'Ambiguous mounted volume'}; $root=([string]$v[0].DriveLetter)+':\\'; $s=Join-Path $root 'setup.exe'; if(-not(Test-Path -LiteralPath $s -PathType Leaf)){throw 'No setup.exe'}; $sig=Get-AuthenticodeSignature -LiteralPath $s; [pscustomobject]@{Root=$root;Setup=$s;Status=$sig.Status.ToString();Subject=$sig.SignerCertificate.Subject}|ConvertTo-Json -Compress",env,60);
        if(info.Code!=0)throw new IOException("Không xác minh được Setup. Dùng nút tháo ISO do app đã gắn.");
        using var parsed=JsonDocument.Parse(info.Stdout);var value=parsed.RootElement;string? root=value.GetProperty("Root").GetString(),subject=value.GetProperty("Subject").GetString(),sig=value.GetProperty("Status").GetString();
        if(root==null||root.Length!=3||root[1]!=':'||root[2]!='\\'||!char.IsAsciiLetter(root[0])||sig!="Valid"||!MicrosoftSubject(subject))throw new IOException("Chữ ký Setup chưa xác minh là Microsoft hợp lệ. Không mở bộ cài. Dùng nút tháo ISO.");
        Write("Setup.exe có Authenticode hợp lệ, tổ chức ký Microsoft Corporation. Ổ ISO chỉ đọc: "+root);
        if(Confirm("Mở thư mục ISO đã xác minh chữ ký tại "+root+"? Ứng dụng chỉ mở File Explorer, không chạy setup.exe. Chỉ sử dụng máy ảo thử nghiệm; chọn giữ dữ liệu theo hướng dẫn Microsoft."))Open(root);
        progress.Value=100;Write("Đã chuẩn bị bộ cài. Chưa chạy cài Windows. Không thay đổi boot.");
    }
    private static bool MicrosoftSubject(string? s)=>!string.IsNullOrWhiteSpace(s)&&s.Split(',').Any(part=>part.Trim().Equals("O=Microsoft Corporation",StringComparison.OrdinalIgnoreCase));
    private async Task DetachIsoAsync(CancellationToken _)
    {
        if(ownedIso==null){Write("Không có ảnh ISO nào do app gắn trong phiên này.");return;}
        if(!Confirm("Tháo ISO do app đã gắn?\n"+ownedIso))return;
        var r=await Ps("$ErrorActionPreference='Stop'; $i=Get-DiskImage -ImagePath $env:KAW_ISO; if($i.Attached){Dismount-DiskImage -ImagePath $env:KAW_ISO|Out-Null}; 'DETACHED'",new Dictionary<string,string>{{"KAW_ISO",ownedIso}},90);
        Result("Tháo ISO",r);ownedIso=null;progress.Value=100;
    }

    private static string[] CaptureArgs(string source,string output)=>new[]{"/English","/Capture-Image","/ImageFile:"+output,"/CaptureDir:"+source,"/Name:KAW-Offline-Windows","/Compress:fast","/CheckIntegrity","/Verify"};
    private async Task CaptureOfflineAsync(CancellationToken _)
    {
        Admin();var choice=FolderInput("Chọn gốc đĩa Windows OFFLINE đã gắn chỉ đọc (không phải máy đang chạy)");if(choice==null)return;
        var root=RootDrive(choice);NoReparse(root);var source=await DiskInfo(root);var live=await DiskInfo(Environment.SystemDirectory);
        if(source.IsBoot||source.IsSystem||!source.IsReadOnly||SameDisk(source,live))throw new IOException("Nguồn phải là đĩa offline theo nghĩa không chạy Windows hiện tại, đã gắn chỉ đọc, khác đĩa hệ thống và không phải boot/system.");
        if(!File.Exists(Path.Combine(root,"Windows","System32","config","SYSTEM"))||!Directory.Exists(Path.Combine(root,"Windows","System32")))throw new IOException("Không tìm thấy cấu trúc Windows offline.");
        var selected=SaveInput("Chọn tệp WIM mới trên đĩa thứ ba","WIM (*.wim)|*.wim","Windows-offline.wim");if(selected==null)return;
        string dest=LocalPath(selected);if(!dest.EndsWith(".wim",StringComparison.OrdinalIgnoreCase))throw new IOException("Đuôi tệp phải .wim.");
        string parent=Parent(Path.GetDirectoryName(dest)!);var target=await SafeTarget(parent);if(SameDisk(source,target))throw new IOException("Đích WIM phải khác đĩa nguồn.");
        if(!new DriveInfo(Path.GetPathRoot(dest)!).DriveFormat.Equals("NTFS",StringComparison.OrdinalIgnoreCase))throw new IOException("Đích phải NTFS để lưu WIM dung lượng lớn.");
        string checksum=dest+".sha256.txt";if(File.Exists(checksum)||Directory.Exists(checksum))throw new IOException("Tệp kiểm tra đã có; không ghi đè.");
        if(!Phrase("Chụp WIM offline",$"Nguồn chỉ đọc: {root} (đĩa {source.Number})\nĐích: {dest} (đĩa {target.Number})\nDISM chụp phân vùng Windows offline, không chụp EFI/Recovery. Chỉ kiểm thử máy ảo; không format, không sửa boot.","CHUP WIM OFFLINE"))return;
        await Recheck(root,source);await Recheck(parent,target);
        string part=Path.Combine(parent,"KAW-OFFLINE-INCOMPLETE-"+Guid.NewGuid().ToString("N")+".wim");
        progress.Style=ProgressBarStyle.Marquee;Result("DISM Capture",await Command(SystemExe("dism.exe"),CaptureArgs(root,part),null,null));
        Result("DISM Get-ImageInfo",await Command(SystemExe("dism.exe"),new[]{"/English","/Get-ImageInfo","/ImageFile:"+part},null,180));
        var sha=await Hash(part);File.Move(part,dest,false);
        await using(var f=new FileStream(checksum,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        {var bytes=Encoding.UTF8.GetBytes(sha+"  "+Path.GetFileName(dest)+Environment.NewLine);await f.WriteAsync(bytes);}
        offlineWim=dest;offlineHash=sha;progress.Style=ProgressBarStyle.Continuous;progress.Value=100;
        Write("WIM offline tạo thành công, SHA-256: "+sha+". Đây là ảnh một phân vùng, không phải bản sao khởi động hoàn chỉnh.");
    }
    private async Task ApplyOfflineLabAsync(CancellationToken _)
    {
        Admin();if(offlineWim==null||offlineHash==null||!File.Exists(offlineWim))throw new IOException("Chỉ thử bung WIM offline do app tạo trong phiên này.");
        if(!offlineHash.Equals(await Hash(offlineWim),StringComparison.OrdinalIgnoreCase))throw new IOException("Hash WIM đã thay đổi.");
        var choice=FolderInput("Chọn thư mục CHA trên đĩa không chứa Windows");if(choice==null)return;
        var parent=Parent(choice);var target=await SafeTarget(parent);
        if(!Phrase("Bung WIM thư mục thử nghiệm",$"Ảnh: {offlineWim}\nTạo thư mục MỚI dưới {parent} (đĩa {target.Number})\nKhông format, không tạo phân vùng, không BCDBoot và không thay thế Windows.","BUNG WIM THU NGHIEM"))return;
        await Recheck(parent,target);var working=UniqueDir(parent,"KAW-OFFLINE-RESTORE-INCOMPLETE");progress.Style=ProgressBarStyle.Marquee;
        Result("DISM Apply vào thư mục mới",await Command(SystemExe("dism.exe"),new[]{"/English","/Apply-Image","/ImageFile:"+offlineWim,"/Index:1","/ApplyDir:"+working,"/CheckIntegrity","/Verify"},null,null));
        if(!File.Exists(Path.Combine(working,"Windows","System32","config","SYSTEM")))throw new IOException("Không tìm thấy cấu trúc Windows trong thư mục bung.");
        var final=Path.Combine(parent,Path.GetFileName(working).Replace("INCOMPLETE-",""));Directory.Move(working,final);
        progress.Style=ProgressBarStyle.Continuous;progress.Value=100;Write("Ảnh đã bung vào thư mục thử nghiệm: "+final+". Chưa boot được, chưa chứng nhận bare-metal recovery.");
    }

    private Task RecoveryPlanAsync(CancellationToken _)
    {
        using var form=new Form{Text="Cứu hộ / chuẩn bị WinPE - PRO 3.0",StartPosition=FormStartPosition.CenterParent,Size=new Size(780,560),Font=Font};
        var list=new CheckedListBox{Dock=DockStyle.Fill,CheckOnClick=true};
        foreach(var item in new[]{"Có máy ảo riêng và snapshot đã tạo","Sao lưu tài liệu ra đĩa vật lý khác, đã thử mở lại","Ảnh hệ thống và catalog WBAdmin đã kiểm tra","ISO Microsoft đúng phiên bản và SHA-256 đã đối chiếu","Có khóa khôi phục BitLocker nếu áp dụng, lưu riêng an toàn","Đã xác định nguồn/đích theo danh tính đĩa, không dựa riêng ký tự ổ","Đã thử phục hồi trên đĩa ảo trống; kiểm tra boot và dữ liệu"})list.Items.Add(item);
        var buttons=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=86,WrapContents=true};var docs=new Button{Text="Hướng dẫn WinPE",AutoSize=true};docs.Click+=(_,_)=>Open(WinPE);
        var bdoc=new Button{Text="Hướng dẫn WBAdmin",AutoSize=true};bdoc.Click+=(_,_)=>Open(BackupDocs);
        var settings=new Button{Text="Mở Windows Recovery",AutoSize=true};settings.Click+=(_,_)=>Open("ms-settings:recovery");
        var save=new Button{Text="Xuất checklist",AutoSize=true};save.Click+=(_,_)=>{
            var name=SaveInput("Lưu kế hoạch","Text (*.txt)|*.txt","KAW3-Recovery-Checklist.txt");if(name==null)return;
            try{using var f=new StreamWriter(new FileStream(name,FileMode.CreateNew,FileAccess.Write,FileShare.None),Encoding.UTF8);f.WriteLine("KAW3 — KẾ HOẠCH THỬ NGHIỆM, KHÔNG PHẢI CHỨNG NHẬN");for(int i=0;i<list.Items.Count;i++)f.WriteLine((list.GetItemChecked(i)?"[x] ":"[ ] ")+list.Items[i]);f.WriteLine("\nKhông có lệnh format, thay đổi boot hoặc khôi phục tự động.\n"+WinPE+"\n"+BackupDocs);Write("Đã xuất checklist.");}catch(Exception ex){MessageBox.Show(form,ex.Message);}
        };
        buttons.Controls.Add(docs);buttons.Controls.Add(bdoc);buttons.Controls.Add(settings);buttons.Controls.Add(save);
        form.Controls.Add(list);form.Controls.Add(buttons);form.Controls.Add(new Label{Text="Checklist chỉ là tự khai. Ứng dụng không tạo USB/WinPE, không chạy boot, không khôi phục phân vùng thật. Hoàn thành và thử trên máy ảo trước.",Dock=DockStyle.Top,Height=65,Padding=new Padding(10)});
        form.ShowDialog(this);return Task.CompletedTask;
    }

    private async Task DriversAsync(CancellationToken _)
    {
        Result("Thiết bị có vấn đề (PnPUtil)",await Command(SystemExe("pnputil.exe"),new[]{"/enum-devices","/problem"}),false);
        Result("Driver bên thứ ba (PnPUtil)",await Command(SystemExe("pnputil.exe"),new[]{"/enum-drivers"}),false);
        if(!Confirm("Có muốn xuất bản sao driver hiện có sang một thư mục MỚI trên đĩa khác hệ thống? Không tự cài hoặc thay driver.")){progress.Value=100;return;}
        Admin();var choice=FolderInput("Chọn thư mục cha trên đĩa khác Windows");if(choice==null)return;
        var parent=Parent(choice);var target=await SafeTarget(parent);if(!Confirm("Xuất driver vào thư mục mới dưới "+parent+"?"))return;
        await Recheck(parent,target);var output=UniqueDir(parent,"KAW-Drivers-INCOMPLETE");
        progress.Style=ProgressBarStyle.Marquee;Result("PnPUtil export-driver",await Command(SystemExe("pnputil.exe"),new[]{"/export-driver","*",output},null,null));
        if(!Directory.EnumerateFileSystemEntries(output).Any())throw new IOException("Không có driver được xuất.");
        var final=Path.Combine(parent,Path.GetFileName(output).Replace("INCOMPLETE-",""));Directory.Move(output,final);
        progress.Style=ProgressBarStyle.Continuous;progress.Value=100;Write("Driver đã xuất: "+final+". Chưa tự cài driver; dùng Windows Update hoặc hãng máy.");
    }
    private Task SoftwareCatalogAsync(CancellationToken _)
    {
        using var f=new Form{Text="Danh mục phần mềm hỗ trợ MTTQ",StartPosition=FormStartPosition.CenterParent,Size=new Size(780,570),Font=Font};
        var panel=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(12)};
        var links=new (string Name,string Url,string Note)[]{
            ("Microsoft 365 / Office","https://www.microsoft365.com/","Cần tài khoản và giấy phép hợp lệ; không kích hoạt không phép."),
            ("Google Chrome","https://www.google.com/chrome/","Nguồn hãng; người dùng kiểm tra chữ ký và tự cài."),
            ("UniKey","https://www.unikey.org/","Nguồn chính thức, chọn phiên bản phù hợp."),
            ("7-Zip","https://www.7-zip.org/","Nguồn chính thức."),
            ("Windows Update và driver","ms-settings:windowsupdate","Chọn cập nhật phù hợp; không cài tự động bởi app."),
            ("Windows 11 chính hãng",Official11,"Chọn ISO/Media Creation Tool trực tiếp trên Microsoft."),
            ("Windows 10 chính hãng",Official10,"Kiểm tra điều kiện hỗ trợ trước khi sử dụng."),
            ("Hướng dẫn cài lại Windows",SetupDocs,"Hướng dẫn từ Microsoft; không thực thi cài đặt.")
        };
        foreach(var item in links)
        {
            var row=new FlowLayoutPanel{Width=720,Height=55,Margin=new Padding(0,3,0,3)};
            var button=new Button{Text=item.Name,Width=250,Height=34};button.Click+=(_,_)=>Open(item.Url);
            row.Controls.Add(button);row.Controls.Add(new Label{Text=item.Note,Width=440,Height=45});panel.Controls.Add(row);
        }
        panel.Controls.Add(new Label{Text="Ký số: chỉ tải middleware từ nhà cung cấp đã xác nhận của cơ quan. Không lưu mã PIN, không cài chứng thư/driver token tự động.",Width=710,Height=60,Padding=new Padding(5)});
        f.Controls.Add(panel);f.ShowDialog(this);return Task.CompletedTask;
    }
    private async Task HealthAsync(CancellationToken _)
    {
        Admin();if(!Confirm("Chạy chẩn đoán DISM CheckHealth, SFC VerifyOnly, ReAgentC /info. Không sửa file, không đổi boot, không khởi động lại."))return;
        progress.Style=ProgressBarStyle.Marquee;
        Result("DISM CheckHealth",await Command(SystemExe("dism.exe"),new[]{"/English","/Online","/Cleanup-Image","/CheckHealth"},null,300),false);
        Result("SFC VerifyOnly",await Command(SystemExe("sfc.exe"),new[]{"/verifyonly"},null,900),false);
        Result("WinRE status",await Command(SystemExe("reagentc.exe"),new[]{"/info"},null,120),false);
        progress.Style=ProgressBarStyle.Continuous;progress.Value=100;Write("Chỉ chẩn đoán. Xem mã thoát và báo cáo, không tự chạy sửa chữa.");
    }
    private async Task OfficeDiagnosticsAsync(CancellationToken _)
    {
        if(!Confirm("Đọc cấu hình mạng, tình trạng Print Spooler, thiết bị máy in/máy scan tại máy này. Nhật ký cục bộ có thể chứa địa chỉ IP/tên thiết bị; không gửi lên GitHub."))return;
        Result("Mạng & ngoại vi",await Ps("$ErrorActionPreference='Continue'; Get-NetIPConfiguration | Select-Object InterfaceAlias,IPv4Address,IPv4DefaultGateway | Format-List; Get-Service Spooler | Select-Object Name,Status | Format-Table; Get-Printer | Select-Object Name,DriverName,PrinterStatus | Format-Table; Get-PnpDevice -Class Image -PresentOnly | Select-Object FriendlyName,Status | Format-Table",null,90),false);
        if(Confirm("Mở cài đặt máy in & máy scan của Windows? Không tự chỉnh cấu hình."))Open("ms-settings:printers");
        progress.Value=100;
    }
    private async Task SigningAsync(CancellationToken _)
    {
        Result("Thẻ thông minh / ký số",await Ps("$ErrorActionPreference='Continue'; Get-Service SCardSvr | Select-Object Name,Status | Format-Table; Get-PnpDevice -Class SmartCardReader -PresentOnly | Select-Object FriendlyName,Status | Format-Table; 'So chung thu ca nhan (chi dem, khong doc khoa): '+@(Get-ChildItem Cert:\\CurrentUser\\My).Count",null,60),false);
        Write("Chọn middleware từ nhà cung cấp ký số do cơ quan xác nhận. Không đọc hoặc ghi PIN, khóa riêng, nội dung chứng thư; không tắt bảo mật.");progress.Value=100;
    }
    private async Task UpdateAsync(CancellationToken _)
    {
        if(!Confirm("Tra cứu lượt build Preview thành công từ GitHub API công khai? Không gửi thông tin máy hay nhật ký; không tải hoặc ghi đè EXE tự động."))return;
        using var handler=new HttpClientHandler{AllowAutoRedirect=false};using var client=new HttpClient(handler){Timeout=TimeSpan.FromSeconds(20)};
        client.DefaultRequestHeaders.UserAgent.ParseAdd("KhanhAutoWindows/3.0");
        try{
            using var response=await client.GetAsync("https://api.github.com/repos/mattransoag/khanh-auto-windows/actions/workflows/build.yml/runs?status=success&branch=main&per_page=1");
            response.EnsureSuccessStatusCode();using var doc=JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var runs=doc.RootElement.GetProperty("workflow_runs");
            if(runs.GetArrayLength()>0){var first=runs[0];var name=first.GetProperty("display_title").GetString();var url=first.GetProperty("html_url").GetString();Write("Lượt build thành công mới nhất: "+name);if(IsOwnRun(url)&&Confirm("Mở trang build đã xác minh thuộc repo? Không tự cập nhật EXE."))Open(url!+"#artifacts");}
            else Write("Chưa tìm thấy build thành công.");
        }catch(HttpRequestException){Write("Không truy cập được GitHub API; mở trang Actions nếu cần.");if(Confirm("Mở GitHub Actions?"))Open(Repo+"/actions");}
        progress.Value=100;
    }
    private static bool IsOwnRun(string? s)
    {
        return Uri.TryCreate(s,UriKind.Absolute,out var u)&&u.Scheme=="https"&&u.IdnHost=="github.com"&&u.Port==443&&string.IsNullOrEmpty(u.UserInfo)&&string.IsNullOrEmpty(u.Query)&&string.IsNullOrEmpty(u.Fragment)&&u.AbsolutePath.StartsWith("/mattransoag/khanh-auto-windows/actions/runs/",StringComparison.Ordinal)&&u.AbsolutePath.Split('/').Last().All(char.IsAsciiDigit)&&u.AbsolutePath.Split('/').Last().Length>0;
    }
    private Task ExportLogAsync(CancellationToken _)
    {
        if(!Confirm("Nhật ký có thể chứa thông tin thiết bị, đường dẫn hoặc IP cục bộ. Chỉ lưu tại vị trí được phép; không tự gửi ra ngoài."))return Task.CompletedTask;
        string? name=SaveInput("Lưu báo cáo","Text (*.txt)|*.txt","KAW-PRO3-BaoCao.txt");if(name==null)return Task.CompletedTask;
        using var s=new StreamWriter(new FileStream(name,FileMode.CreateNew,FileAccess.Write,FileShare.None),Encoding.UTF8);
        s.WriteLine("KHANH AUTO WINDOWS PRO 3.0 — Nhật ký kỹ thuật");
        s.Write(log.Text);Write("Đã lưu báo cáo cục bộ.");return Task.CompletedTask;
    }

    // Only pure cases and generated fixtures; CI does not invoke Windows setup, DISM, WBAdmin, or write disks.
    public static async Task SelfTestAsync()
    {
        if(!ValidHash(new string('A',64))||ValidHash("abc")||ValidHash(new string('Z',64)))throw new InvalidOperationException("Hash validator failed");
        if(!MicrosoftSubject("CN=Microsoft Corporation, O=Microsoft Corporation, C=US")||MicrosoftSubject("CN=Microsoft Corporation, O=Other Corp")||MicrosoftSubject(null))throw new InvalidOperationException("Signer test failed");
        var clean=BackupArgs("C:","V:");if(!clean.Contains("-allCritical")||!clean.Contains("-vssCopy")||!clean.Contains("-backupTarget:V:")||clean.Any(x=>x.Contains("format",StringComparison.OrdinalIgnoreCase)))throw new InvalidOperationException("Backup args test failed");
        bool rejected=false;try{_ = BackupArgs("C:","C:");}catch(ArgumentException){rejected=true;}if(!rejected)throw new InvalidOperationException("Same drive not blocked");
        rejected=false;try{_ = BackupArgs("C:","D: /anything");}catch(ArgumentException){rejected=true;}if(!rejected)throw new InvalidOperationException("Drive injection not blocked");
        if(!IsOwnRun("https://github.com/mattransoag/khanh-auto-windows/actions/runs/123")||IsOwnRun("https://github.com.evil.test/mattransoag/khanh-auto-windows/actions/runs/123")||IsOwnRun("https://github.com/other/repo/actions/runs/123"))throw new InvalidOperationException("Update URL restriction failed");
        var d1=new DiskData(1,false,false,false,false,"source","A");var d2=new DiskData(2,false,false,true,false,"SOURCE","B");if(!SameDisk(d1,d2))throw new InvalidOperationException("Disk identity check failed");
        var args=CaptureArgs(@"R:\",@"T:\sample.wim");if(!args.Contains("/Capture-Image")||!args.Contains("/CheckIntegrity")||!args.Contains("/Verify")||args.Contains("/Apply-Image"))throw new InvalidOperationException("WIM argument plan failed");
        var fixture=UniqueDir(Path.GetTempPath(),"KAW3-CI-FIXTURE");if(!DedicatedRoot(fixture))throw new InvalidOperationException("Empty target check failed");
        var marker=Path.Combine(fixture,"sample.txt");await File.WriteAllBytesAsync(marker,new byte[]{97,98,99});if(DedicatedRoot(fixture))throw new InvalidOperationException("Nonempty target accepted");
        if(await Hash(marker)!="BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD")throw new InvalidOperationException("Fixture hash failed");
    }
}
