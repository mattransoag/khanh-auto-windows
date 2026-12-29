using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

internal static class Pro5Entry
{
    [STAThread]
    internal static int Main(string[] args)
    {
        if (args.Length == 1 && args[0] == "--self-test")
        {
            try
            {
                if (Pro41Entry.Main(args) != 0) return 1;
                return Lab5.Run("SelfTest", new()).GetAwaiter().GetResult().Code;
            }
            catch { return 1; }
        }
        if (args.Length == 1 && args[0] == "--lab-integration-test")
        {
            if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true" ||
                Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT") != "github-hosted") return 2;
            return Lab5.Integration().GetAwaiter().GetResult();
        }
        bool smoke = args.Length == 1 && args[0] == "--startup-smoke-test";
        bool shown = false;
        string? logPath = null;
        try
        {
            try
            {
                var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KhanhAutoWindows");
                Directory.CreateDirectory(dir);
                logPath = Path.Combine(dir, "startup.log");
                File.WriteAllText(logPath, "PRO 5.0.1 startup " + DateTimeOffset.Now.ToString("O") + Environment.NewLine);
            }
            catch { logPath = null; }
            WriteStartup(logPath, "Managed entry reached; process architecture: " + System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            ApplicationConfiguration.Initialize();
            using var window = new Technician5();
            window.Shown += (_, _) =>
            {
                shown = true;
                WriteStartup(logPath, "GUI_READY");
                if (smoke) window.BeginInvoke(new Action(window.Close));
            };
            Application.Run(window);
            if (smoke && !shown) { WriteStartup(logPath, "GUI never shown"); return 3; }
            WriteStartup(logPath, "Exited normally");
            return 0;
        }
        catch (Exception ex)
        {
            WriteStartup(logPath, ex.ToString());
            if (!smoke)
            {
                try { MessageBox.Show("Khong khoi dong duoc PRO 5.0.1. " + ex.Message + Environment.NewLine +
                    (logPath == null ? "Khong tao duoc nhat ky." : "Nhat ky: " + logPath), "Khanh Auto Windows", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                catch { }
            }
            return 3;
        }
    }
    private static void WriteStartup(string? path, string message)
    {
        if (path == null) return;
        try { File.AppendAllText(path, message + Environment.NewLine); } catch { }
    }
}

internal static class Lab5
{
    internal sealed record Result(int Code,string Text);
    private static readonly HashSet<string> Ops = new(StringComparer.Ordinal)
    {"SelfTest","Create","Inspect","IdentifyData","Partition","Format","Resize","Merge","Delete","Capture","Apply","Boot","Clone","Detach","Setup"};
    internal static string NewSession(string folder)
    {
        var full=Path.GetFullPath(folder);
        var root=Path.GetPathRoot(full)??throw new IOException("No local disk.");
        if(root.Length!=3 || root[1]!=':' || full.TrimEnd('\\').Equals(root.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))
            throw new IOException("Chọn thư mục con cục bộ, không phải gốc ổ.");
        foreach(var protectedFolder in new[]{Environment.GetFolderPath(Environment.SpecialFolder.Windows),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)})
        {
            if(string.IsNullOrWhiteSpace(protectedFolder))continue;
            var p=Path.GetFullPath(protectedFolder).TrimEnd('\\');
            if(full.Equals(p,StringComparison.OrdinalIgnoreCase)||full.StartsWith(p+"\\",StringComparison.OrdinalIgnoreCase))
                throw new IOException("Không tạo LAB trong thư mục hệ thống/chương trình.");
        }
        var dir=new DirectoryInfo(full);
        if(!dir.Exists)throw new IOException("Thư mục không tồn tại.");
        for(DirectoryInfo? d=dir;d!=null;d=d.Parent)
            if((d.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Junction hoặc symlink bị chặn.");
        var drive=new DriveInfo(root);
        if(drive.DriveType!=DriveType.Fixed&&drive.DriveType!=DriveType.Removable)throw new IOException("Cần ổ cục bộ.");
        var path=Path.Combine(full,"KAW5-LAB-"+Guid.NewGuid().ToString("N"));
        if(Directory.Exists(path)||File.Exists(path))throw new IOException("Session đã tồn tại.");
        Directory.CreateDirectory(path);
        return path;
    }
    internal static async Task<Result> Run(string op,Dictionary<string,string> vars)
    {
        if(!Ops.Contains(op))throw new ArgumentException("Unknown operation.");
        using var embedded=Assembly.GetExecutingAssembly().GetManifestResourceStream("KawLab5.ps1")??throw new IOException("Missing embedded lab script.");
        using var reader=new StreamReader(embedded,Encoding.UTF8);
        var script=await reader.ReadToEndAsync();
        var exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"WindowsPowerShell","v1.0","powershell.exe");
        var start=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
            StandardInputEncoding=Encoding.ASCII,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
        foreach(var s in new[]{"-NoProfile","-NonInteractive","-Command","-"})start.ArgumentList.Add(s);
        foreach(var key in new[]{"KAW5_SESSION","KAW5_SIZE","KAW5_PART","KAW5_FS","KAW5_STYLE","KAW5_IMAGE","KAW5_INDEX","KAW5_HASH","KAW5_CONFIRM"})
            start.Environment[key]=vars.TryGetValue(key,out var value)?value:"";
        start.Environment["KAW5_OP"]=op;
        using var child=Process.Start(start)??throw new IOException("Could not launch Windows PowerShell.");
        var stdout=child.StandardOutput.ReadToEndAsync();var stderr=child.StandardError.ReadToEndAsync();
        // Run the fixed embedded code via stdin, with all values in environment variables.
        // No ExecutionPolicy bypass, no arbitrary PowerShell input from the operator.
        await child.StandardInput.WriteAsync("try { & {\n"+script+"\n} -Operation $env:KAW5_OP; exit 0 } catch { [Console]::Error.WriteLine($_.Exception.Message); exit 1 }\n");
        child.StandardInput.Close();
        await child.WaitForExitAsync();
        return new(child.ExitCode,await stdout+"\r\n"+await stderr);
    }
    internal static async Task<int> Integration()
    {
        // Explicitly gated to a hosted GitHub runner. This is NOT a PC deployment test.
        string? session=null;bool attached=false;
        try
        {
            session=NewSession(Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar));
            Dictionary<string,string> p=new(){["KAW5_SESSION"]=session,["KAW5_SIZE"]="4",["KAW5_STYLE"]="GPT",["KAW5_PART"]="1",["KAW5_FS"]="NTFS"};
            async Task Do(string action)
            {
                p["KAW5_CONFIRM"]="LAB-"+action;
                var r=await Run(action,p);
                if(r.Code!=0)throw new IOException(action+": "+r.Text);
            }
            await Do("Create");attached=true;
            p["KAW5_SIZE"]="1";await Do("Partition");
            // Identify exactly one basic data partition on the session VHD. Never guess.
            var identified=await Run("IdentifyData",p);
            var match=System.Text.RegularExpressions.Regex.Match(identified.Text,@"(?m)^KAW5_PARTITION=(\d+)\s*$");
            if(identified.Code!=0||!match.Success)throw new IOException("Could not identify lab partition.");
            p["KAW5_PART"]=match.Groups[1].Value;
            await Do("Format");
            p["KAW5_SIZE"]="2";await Do("Resize");
            await Do("Inspect");
            await Do("Detach");attached=false;
            await Do("Clone");
            return 0;
        }
        catch(Exception e){Console.Error.WriteLine(e);return 1;}
        finally
        {
            if(attached&&session!=null){try{var r=await Run("Detach",new(){["KAW5_SESSION"]=session,["KAW5_CONFIRM"]="LAB-Detach"});attached=r.Code!=0;}catch{}}
            // The runner cleans its disposable workspace. Do not recursively delete
            // the lab folder in case VHD attachment or cleanup status is uncertain.
        }
    }
}

internal sealed class Technician5:Form
{
    private readonly Color blue=Color.FromArgb(30,100,219),navy=Color.FromArgb(20,35,58);
    private readonly TextBox log=new(){Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,WordWrap=false,Font=new Font("Consolas",10)};
    private readonly TextBox sessionText=new(){Width=600,ReadOnly=true};
    private readonly ComboBox style=new(){DropDownStyle=ComboBoxStyle.DropDownList,Width=83};
    private readonly ComboBox fs=new(){DropDownStyle=ComboBoxStyle.DropDownList,Width=95};
    private readonly NumericUpDown size=new(){Minimum=1,Maximum=128,Value=64,Width=75};
    private readonly NumericUpDown part=new(){Minimum=1,Maximum=128,Value=1,Width=70};
    private readonly NumericUpDown index=new(){Minimum=1,Maximum=128,Value=1,Width=70};
    private readonly TextBox image=new(){Width=600,ReadOnly=true};
    private readonly TextBox hash=new(){Width=600,PlaceholderText="SHA-256 nguồn tin cậy (64 hex)"};
    private readonly TextBox challenge=new(){Width=280,PlaceholderText="LAB-Operation hoặc START-INTERACTIVE-SETUP"};
    private readonly FlowLayoutPanel tools=new(){Dock=DockStyle.Top,Height=305,AutoScroll=true,Padding=new Padding(10),WrapContents=true};
    private bool busy;private string? session;
    internal Technician5()
    {
        Text="KHANH AUTO WINDOWS PRO 5.0.1 | TECHNICIAN EDITION — DEVELOPMENT PREVIEW";
        Size=new Size(1150,800);MinimumSize=new Size(850,650);StartPosition=FormStartPosition.CenterScreen;Font=new Font("Segoe UI",10);
        var top=new Label{Text="  KHANH AUTO WINDOWS PRO 5.0.1\r\n  KỸ THUẬT VIÊN | ISO • VHD LAB • WIM • BOOT",Dock=DockStyle.Top,Height=80,BackColor=navy,ForeColor=Color.White,Font=new Font("Segoe UI",18,FontStyle.Bold)};
        var bottom=new Label{Dock=DockStyle.Bottom,Height=48,Text="PREVIEW: thao tác ghi chỉ VHDX mới do app tạo, không ghi ổ vật lý; Setup chỉ tương tác sau xác minh và xác nhận. Không tự cài driver/Office.",Padding=new Padding(8)};
        Controls.Add(log);Controls.Add(tools);Controls.Add(bottom);Controls.Add(top);
        style.Items.AddRange(new object[]{"GPT","MBR"});style.SelectedIndex=0;fs.Items.AddRange(new object[]{"NTFS","FAT32","exFAT"});fs.SelectedIndex=0;
        Add("Kho ISO 4.1",()=>{using var f=new IsoVault41();f.ShowDialog(this);});
        Add("Thư mục LAB mới",()=>{if(session!=null)throw new InvalidOperationException("Đã tạo phiên. Để mở phiên khác, detach rồi thoát ứng dụng.");using var dlg=new FolderBrowserDialog{Description="Chọn thư mục cục bộ để chứa VHDX mới"};if(dlg.ShowDialog(this)!=DialogResult.OK)return;session=Lab5.NewSession(dlg.SelectedPath);sessionText.Text=session;});
        tools.Controls.Add(sessionText);Caption("Chuẩn");tools.Controls.Add(style);Caption("GiB");tools.Controls.Add(size);Caption("Phân vùng #");tools.Controls.Add(part);Caption("FS");tools.Controls.Add(fs);
        AddOp("Tạo VHDX","Create");AddOp("Kiểm tra VHDX","Inspect");AddOp("Tạo phân vùng","Partition");AddOp("Format LAB","Format");AddOp("Resize LAB","Resize");AddOp("Gộp phải rỗng","Merge");AddOp("Xóa LAB","Delete");
        Add("Chọn ISO/WIM/ESD",()=>{using var d=new OpenFileDialog{Filter="Ảnh Windows (*.iso;*.wim;*.esd)|*.iso;*.wim;*.esd",CheckFileExists=true};if(d.ShowDialog(this)==DialogResult.OK)image.Text=d.FileName;});
        tools.Controls.Add(image);tools.Controls.Add(hash);Caption("Index WIM");tools.Controls.Add(index);Caption("Xác nhận lệnh");tools.Controls.Add(challenge);
        AddOp("Chụp WIM LAB","Capture");AddOp("Bung WIM vào LAB","Apply");AddOp("Tạo EFI/Boot LAB","Boot");AddOp("Detach LAB","Detach");AddOp("Clone VHDX","Clone");AddOp("Mở Windows Setup","Setup");
        Add("WinPE ISO / ADK",()=>Process.Start(new ProcessStartInfo("https://learn.microsoft.com/windows-hardware/manufacture/desktop/winpe-create-usb-bootable-drive"){UseShellExecute=true}));
        log.Text="Không có hoạt động tự chạy. Dùng VM snapshot; quyền admin chỉ khi cần. Xác nhận cụ thể ở ô lệnh: LAB-Create, LAB-Format, LAB-Apply... hoặc START-INTERACTIVE-SETUP.\r\nChọn số phân vùng từ báo cáo VHDX; không bao giờ nhập số đĩa vật lý.\r\nChức năng WinPE là nguồn Microsoft và script ISO riêng. Clone chỉ VHDX đã detach; không clone SSD thật.";
        FormClosing+=(s,e)=>{if(busy){e.Cancel=true;MessageBox.Show(this,"Đang thực hiện, không đóng ứng dụng hay ngắt thao tác.");}};
    }
    private void Caption(string s)=>tools.Controls.Add(new Label{Text=s,AutoSize=true,Margin=new Padding(5,10,3,0)});
    private void Add(string label,Action a)
    {
        var b=new Button{Text=label,AutoSize=true,MinimumSize=new Size(110,34),BackColor=blue,ForeColor=Color.White,FlatStyle=FlatStyle.Flat,Margin=new Padding(4)};
        b.Click+=(s,e)=>{if(busy)return;try{a();}catch(Exception ex){MessageBox.Show(this,ex.Message);}};tools.Controls.Add(b);
    }
    private void AddOp(string label,string op)=>Add(label,()=>_=Execute(op));
    private async Task Execute(string op)
    {
        if(busy)return;
        try
        {
            if(op!="Setup"&&session==null)throw new IOException("Tạo thư mục LAB mới trước.");
            string expected=op=="Setup"?"START-INTERACTIVE-SETUP":"LAB-"+op;
            if(op!="Inspect"&&challenge.Text!=expected)throw new IOException("Nhập chính xác: "+expected);
            string consequence=op=="Setup"?"Windows Setup có thể thay đổi Windows và khởi động lại máy nếu anh tiếp tục trong trình cài của Microsoft. Chỉ thử trong VM.":"Thao tác trên VHDX của phiên này. Format/xóa/gộp làm mất dữ liệu trong LAB; không có rollback tự động.";
            if(op!="Inspect"&&MessageBox.Show(this,op+"\r\n"+consequence+"\r\nĐích: "+(op=="Setup"?image.Text:session),"Xác nhận kỹ thuật viên",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return;
            var vars=new Dictionary<string,string>{["KAW5_SESSION"]=session??"",["KAW5_SIZE"]=size.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),["KAW5_PART"]=part.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),["KAW5_INDEX"]=index.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),["KAW5_FS"]=fs.Text,["KAW5_STYLE"]=style.Text,["KAW5_IMAGE"]=image.Text,["KAW5_HASH"]=hash.Text.Trim(),["KAW5_CONFIRM"]=challenge.Text};
            challenge.Clear();busy=true;tools.Enabled=false;log.AppendText("\r\n--- "+op+" ---\r\n");
            var result=await Lab5.Run(op,vars);
            log.AppendText(result.Text+"\r\nExit code: "+result.Code+"\r\n");
            if(result.Code!=0)MessageBox.Show(this,"Thao tác không thành công; kiểm tra log. Không lặp lại mù quáng.","PRO 5.0");
        }
        catch(Exception e){log.AppendText("\r\nERROR: "+e.Message);}
        finally{busy=false;tools.Enabled=true;}
    }
}
