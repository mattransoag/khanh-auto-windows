using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

internal static class Pro4Entry
{
    [STAThread]
    internal static int Main(string[] args)
    {
        if (args.Length == 1 && args[0] == "--self-test")
        {
            try
            {
                ProDashboard.SelfTestAsync().GetAwaiter().GetResult();
                RescueDashboard.SelfTestAsync().GetAwaiter().GetResult();
                PartitionLab4.SelfTest();
                return 0;
            }
            catch (Exception e) { Console.Error.WriteLine(e); return 1; }
        }
        ApplicationConfiguration.Initialize();
        Application.Run(new AllInOne4());
        return 0;
    }
}

// A bounded, entirely in-memory disk model. It has NO operating-system disk identity,
// no device access, no commands, no execution or conversion to real disk operations.
internal sealed class PartitionLab4
{
    internal sealed record Part(int Id, string Name, int Start, int Size, string Fs, int Used, bool Protected)
    { public int End => checked(Start + Size); }
    private readonly List<Part> parts = new();
    private int next = 1;
    internal int Capacity { get; }
    internal string Style { get; }
    internal IReadOnlyList<Part> Parts => parts.OrderBy(x => x.Start).ToArray();
    internal int Free => Capacity - parts.Sum(p => p.Size);
    internal PartitionLab4(int capacity, string style, bool sample = true)
    {
        if (capacity < 16 || capacity > 2048 || (style != "GPT" && style != "MBR")) throw new ArgumentException("Mô hình chỉ 16–2048 GiB, GPT/MBR.");
        Capacity = capacity; Style = style;
        if (sample && capacity >= 256)
        {
            parts.Add(new(next++, "HỆ THỐNG (khóa)", 0, 128, "NTFS", 82, true));
            parts.Add(new(next++, "DỮ LIỆU A", 128, 64, "NTFS", 20, false));
            parts.Add(new(next++, "DỮ LIỆU B", 192, 32, "NTFS", 4, false));
            parts.Add(new(next++, "RECOVERY (khóa)", 224, 2, "RAW", 1, true));
        }
    }
    internal Part Get(int id) => parts.SingleOrDefault(p => p.Id == id) ?? throw new InvalidOperationException("Chọn phân vùng mẫu.");
    private Part Editable(int id)
    {
        var p = Get(id);
        if (p.Protected) throw new InvalidOperationException("Phân vùng hệ thống/khôi phục mẫu bị khóa.");
        return p;
    }
    private static void FileSystem(string fs, int size)
    {
        if (fs != "NTFS" && fs != "FAT32" && fs != "exFAT") throw new ArgumentException("Hệ tệp không hỗ trợ.");
        if (fs == "FAT32" && size > 32) throw new InvalidOperationException("Lab áp dụng giới hạn FAT32 bảo thủ 32 GiB.");
    }
    private void CheckSlot()
    {
        if (parts.Count >= (Style == "MBR" ? 4 : 128)) throw new InvalidOperationException("Đã đạt số phân vùng cho mô hình.");
    }
    internal int Create(int size, string fs)
    {
        if (size < 1 || size > Capacity) throw new ArgumentException("Dung lượng không hợp lệ.");
        FileSystem(fs,size); CheckSlot();
        int start = 0;
        foreach (var p in Parts)
        {
            if (p.Start - start >= size) break;
            start = p.End;
        }
        if (Capacity - start < size || parts.Any(p => p.Start < start+size && p.End > start)) throw new InvalidOperationException("Không đủ vùng trống liên tục.");
        int id=next++;
        parts.Add(new(id,"MẪU "+id,start,size,fs,0,false));
        Validate(); return id;
    }
    internal void Delete(int id) { var p=Editable(id); parts.Remove(p); Validate(); }
    internal void Format(int id,string fs)
    {
        var p=Editable(id); FileSystem(fs,p.Size);
        Replace(p,p with { Fs=fs,Used=0 }); Validate();
    }
    internal void Resize(int id,int size)
    {
        var p=Editable(id);
        if (size < Math.Max(1,p.Used) || size > Capacity) throw new InvalidOperationException("Không được nhỏ hơn dữ liệu mẫu hoặc vượt đĩa.");
        FileSystem(p.Fs,size);
        int boundary=parts.Where(x=>x.Start>p.Start).Select(x=>x.Start).DefaultIfEmpty(Capacity).Min();
        if (p.Start+size>boundary) throw new InvalidOperationException("Mở rộng cần khoảng trống liên tục bên phải.");
        Replace(p,p with { Size=size }); Validate();
    }
    internal void Split(int id,int newSize,string fs)
    {
        var p=Editable(id); CheckSlot();
        if (p.Fs!="NTFS") throw new InvalidOperationException("Mô hình chỉ chia phân vùng NTFS.");
        if (newSize<1 || p.Size-newSize<Math.Max(1,p.Used)) throw new InvalidOperationException("Không đủ dung lượng trống mẫu để chia.");
        FileSystem(fs,newSize);
        int left=p.Size-newSize;
        Replace(p,p with { Size=left });
        int second=next++; parts.Add(new(second,"MẪU "+second,p.Start+left,newSize,fs,0,false)); Validate();
    }
    internal void Merge(int id,int rightId)
    {
        var a=Editable(id); var b=Editable(rightId);
        if (a.Id==b.Id || a.End!=b.Start || a.Fs!="NTFS" || b.Fs!="NTFS" || b.Used!=0) throw new InvalidOperationException("Chỉ gộp NTFS liền kề, phân vùng bên phải phải rỗng.");
        parts.Remove(b); Replace(a,a with { Size=a.Size+b.Size }); Validate();
    }
    private void Replace(Part old,Part fresh) { parts[parts.IndexOf(old)]=fresh; }
    internal void Validate()
    {
        int end=0;
        foreach (var p in Parts)
        {
            if(p.Start<end || p.Size<1 || p.End>Capacity || p.Used<0 || p.Used>p.Size) throw new InvalidOperationException("Mô hình phân vùng không hợp lệ.");
            end=p.End;
        }
        if(Free<0 || parts.Count>(Style=="MBR"?4:128)) throw new InvalidOperationException("Vượt giới hạn.");
    }
    internal string Report()
    {
        var b=new StringBuilder($"KAW PRO 4.0 — MÔ PHỎNG, KHÔNG THỰC THI\r\nĐĩa mẫu {Style} {Capacity} GiB | Trống: {Free} GiB\r\n");
        foreach(var p in Parts) b.AppendLine($"#{p.Id} {p.Name} | {p.Start}–{p.End} GiB | {p.Size} GiB | {p.Fs} | dùng {p.Used} GiB | {(p.Protected?"KHÓA":"MẪU")}");
        return b.ToString();
    }
    internal static void SelfTest()
    {
        static void Require(bool ok){if(!ok)throw new Exception("Partition lab assertion failed");}
        static void Reject(Action a){try{a();}catch(InvalidOperationException){return;}catch(ArgumentException){return;}throw new Exception("Expected rejection");}
        var m=new PartitionLab4(512,"GPT");
        Require(m.Free==286);
        Reject(()=>m.Delete(1)); Reject(()=>m.Format(4,"NTFS")); Reject(()=>m.Resize(1,64));
        Reject(()=>m.Resize(2,80)); Reject(()=>m.Resize(2,19)); Reject(()=>m.Merge(2,3));
        Reject(()=>m.Create(400,"NTFS")); Reject(()=>m.Create(64,"FAT32")); Reject(()=>m.Create(-1,"NTFS")); Reject(()=>m.Create(2,"BAD"));
        var a=m.Create(64,"NTFS"); Require(m.Free==222 && m.Get(a).Start==226);
        m.Split(a,16,"NTFS"); var b=m.Parts.Single(x=>x.Start==274).Id; Require(m.Get(a).Size==48 && m.Get(b).Size==16);
        m.Merge(a,b); Require(m.Get(a).Size==64);
        m.Resize(a,96); Require(m.Get(a).Size==96);
        m.Resize(a,32); m.Format(a,"FAT32"); Require(m.Get(a).Fs=="FAT32");
        m.Delete(a); Require(m.Free==286); m.Validate();
        var mbr=new PartitionLab4(512,"MBR"); Reject(()=>mbr.Create(10,"NTFS"));
        var empty=new PartitionLab4(64,"GPT",false); int x=empty.Create(16,"NTFS"); int y=empty.Create(16,"NTFS");
        empty.Delete(x); Reject(()=>empty.Create(36,"NTFS")); empty.Delete(y); Require(empty.Create(64,"NTFS")>0); empty.Validate();
        Require(m.Report().Contains("KHÔNG THỰC THI"));
    }
}

internal sealed class AllInOne4 : Form
{
    private readonly Color navy=Color.FromArgb(17,31,53), blue=Color.FromArgb(30,101,202), pale=Color.FromArgb(239,244,251);
    private readonly TabControl tabs=new(){Dock=DockStyle.Fill};
    private readonly TextBox report=new(){Multiline=true,ReadOnly=true,Dock=DockStyle.Fill,ScrollBars=ScrollBars.Both,WordWrap=false,Font=new Font("Consolas",10)};
    private readonly DataGridView grid=new(){Dock=DockStyle.Fill,ReadOnly=true,AutoGenerateColumns=false,AllowUserToAddRows=false,AllowUserToDeleteRows=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false,RowHeadersVisible=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill};
    private readonly ComboBox style=new(){DropDownStyle=ComboBoxStyle.DropDownList,Width=85};
    private readonly ComboBox fs=new(){DropDownStyle=ComboBoxStyle.DropDownList,Width=90};
    private readonly NumericUpDown size=new(){Minimum=1,Maximum=2048,Value=32,Width=78};
    private readonly NumericUpDown cap=new(){Minimum=256,Maximum=2048,Value=512,Width=86};
    private readonly Label labInfo=new(){Dock=DockStyle.Top,Height=48,Padding=new Padding(8),ForeColor=Color.FromArgb(105,56,12)};
    private PartitionLab4 lab=new(512,"GPT");
    private readonly ComboBox planType=new(){DropDownStyle=ComboBoxStyle.DropDownList,Width=290};
    private readonly CheckedListBox checks=new(){Dock=DockStyle.Fill,CheckOnClick=true,Font=new Font("Segoe UI",11)};
    private bool reading=false;
    private readonly Label footer=new(){Dock=DockStyle.Bottom,Height=35,TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(12,0,0,0),Text="PREVIEW • Không tự format, ghi boot, cài/khởi động lại Windows • Kết nối PRO 3.0",BackColor=Color.FromArgb(229,237,247)};
    internal AllInOne4()
    {
        Text="KHANH AUTO WINDOWS PRO 4.0 | ALL IN ONE"; StartPosition=FormStartPosition.CenterScreen;
        Size=new Size(1120,760); MinimumSize=new Size(850,620); Font=new Font("Segoe UI",10); BackColor=pale;
        var header=new Label{Dock=DockStyle.Top,Height=82,Text="  KHANH AUTO WINDOWS PRO 4.0\r\n  ALL IN ONE  |  QUẢN LÝ Ổ ĐĨA • CỨU HỘ • TRIỂN KHAI",Font=new Font("Segoe UI",18,FontStyle.Bold),ForeColor=Color.White,BackColor=navy,TextAlign=ContentAlignment.MiddleLeft};
        Controls.Add(tabs); Controls.Add(footer); Controls.Add(header);
        BuildInventory(); BuildLab(); BuildPlan(); BuildTools();
        RefreshLab();
    }
    private TabPage Page(string title){var p=new TabPage(title){Padding=new Padding(12),BackColor=pale};tabs.TabPages.Add(p);return p;}
    private FlowLayoutPanel Bar(int height=95)=>new(){Dock=DockStyle.Top,Height=height,AutoScroll=true,WrapContents=true,Padding=new Padding(3)};
    private Button Button(string title,Action run)
    {
        var b=new Button{Text=title,AutoSize=true,MinimumSize=new Size(120,36),Margin=new Padding(4),BackColor=blue,ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
        b.FlatAppearance.BorderSize=0;b.Click+=(s,e)=>{try{run();}catch(Exception ex){MessageBox.Show(this,ex.Message,"KHANH AUTO WINDOWS",MessageBoxButtons.OK,MessageBoxIcon.Warning);}};return b;
    }
    private static Label Caption(string s)=>new(){Text=s,AutoSize=true,Margin=new Padding(6,12,5,0)};
    private void BuildInventory()
    {
        var p=Page("01  Ổ đĩa & SMART"); var bar=Bar(85);
        bar.Controls.Add(Button("Đọc ổ đĩa thật (chỉ đọc)",()=>_=ReadAsync(DiskScript)));
        bar.Controls.Add(Button("Sức khỏe HDD / SSD / NVMe",()=>_=ReadAsync(HealthScript)));
        bar.Controls.Add(Button("UEFI / TPM / RAM",()=>_=ReadAsync(SystemScript)));
        bar.Controls.Add(Button("Xuất báo cáo cục bộ",()=>SaveNew(report.Text,"KAW4-inventory.txt")));
        p.Controls.Add(report);p.Controls.Add(bar);
        report.Text="Nhấn nút để đọc thông tin. Không chạy tự động khi mở app.\r\nKhông xuất số serial, khóa BitLocker hay mật khẩu. Kết quả SMART phụ thuộc thiết bị và quyền; thiếu số liệu không có nghĩa ổ đĩa tốt.";
    }
    private const string DiskScript=@"$ErrorActionPreference='Stop'
'=== DISK / GPT / MBR ==='
Get-Disk | Select-Object Number,FriendlyName,BusType,PartitionStyle,Size,AllocatedSize,HealthStatus,OperationalStatus,IsBoot,IsSystem,IsReadOnly,IsOffline | Format-Table -AutoSize | Out-String -Width 220
'=== PARTITIONS ==='
Get-Partition | Select-Object DiskNumber,PartitionNumber,DriveLetter,Type,Offset,Size,IsBoot,IsSystem,IsReadOnly,IsHidden | Format-Table -AutoSize | Out-String -Width 220
'=== VOLUMES ==='
Get-Volume | Select-Object DriveLetter,FileSystem,DriveType,HealthStatus,Size,SizeRemaining | Format-Table -AutoSize | Out-String -Width 220";
    private const string HealthScript=@"$ErrorActionPreference='Stop'
Get-PhysicalDisk | ForEach-Object {
  $d=$_
  $d | Select-Object DeviceId,FriendlyName,MediaType,BusType,HealthStatus,OperationalStatus,Size | Format-List | Out-String
  try { $d | Get-StorageReliabilityCounter -ErrorAction Stop | Select-Object Temperature,Wear,ReadErrorsTotal,WriteErrorsTotal,PowerOnHours | Format-List | Out-String }
  catch { 'Reliability counters unavailable (not a health certification).' }
}";
    private const string SystemScript=@"$ErrorActionPreference='Stop'
Get-CimInstance Win32_OperatingSystem | Select-Object Caption,Version,OSArchitecture | Format-List | Out-String
Get-CimInstance Win32_ComputerSystem | Select-Object Manufacturer,Model,TotalPhysicalMemory | Format-List | Out-String
Get-CimInstance Win32_Processor | Select-Object Name,NumberOfCores | Format-List | Out-String
try { Get-ComputerInfo -Property BiosFirmwareType | Format-List | Out-String } catch { 'Firmware unknown' }
try { Get-Tpm -ErrorAction Stop | Select-Object TpmPresent,TpmReady,TpmEnabled | Format-List | Out-String } catch { 'TPM unknown' }
try { 'Secure Boot enabled: '+(Confirm-SecureBootUEFI -ErrorAction Stop) } catch { 'Secure Boot unavailable/unknown' }
'Windows compatibility requires official PC Health Check, CPU support, TPM version, storage and licensing checks.'";
    private async Task ReadAsync(string script)
    {
        if(reading){MessageBox.Show(this,"Đang đọc, vui lòng đợi.");return;}
        reading=true; report.Text="Đang truy vấn chỉ đọc...";
        try
        {
            var exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"WindowsPowerShell","v1.0","powershell.exe");
            var start=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
            start.ArgumentList.Add("-NoProfile");start.ArgumentList.Add("-NonInteractive");start.ArgumentList.Add("-EncodedCommand");
            start.ArgumentList.Add(Convert.ToBase64String(Encoding.Unicode.GetBytes("[Console]::OutputEncoding=[Text.Encoding]::UTF8; "+script)));
            using var child=Process.Start(start)??throw new InvalidOperationException("Không mở được PowerShell.");
            var output=child.StandardOutput.ReadToEndAsync();var errors=child.StandardError.ReadToEndAsync();
            using var cts=new CancellationTokenSource(TimeSpan.FromSeconds(60));
            try{await child.WaitForExitAsync(cts.Token);}catch(OperationCanceledException){try{child.Kill(true);}catch{} throw new TimeoutException("Hết thời gian truy vấn.");}
            report.Text="KAW 4.0 | CHỈ ĐỌC | "+DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"\r\n"+await output+"\r\n"+await errors+"\r\nExit code: "+child.ExitCode;
        }
        catch(Exception ex){report.Text="Không đọc được hoặc thiếu quyền: "+ex.Message;}
        finally{reading=false;}
    }
    private void BuildLab()
    {
        var p=Page("02  Phân vùng LAB");
        style.Items.AddRange(new object[]{"GPT","MBR"});style.SelectedIndex=0;fs.Items.AddRange(new object[]{"NTFS","FAT32","exFAT"});fs.SelectedIndex=0;
        var bar=Bar(140);
        bar.Controls.Add(Caption("Đĩa mẫu GiB"));bar.Controls.Add(cap);bar.Controls.Add(style);
        bar.Controls.Add(Button("Tạo lại mô hình",()=>{lab=new((int)cap.Value,(string)style.SelectedItem!);RefreshLab();}));
        bar.Controls.Add(Caption("Dung lượng GiB"));bar.Controls.Add(size);bar.Controls.Add(fs);
        bar.Controls.Add(Button("Tạo",()=>Edit(()=>lab.Create((int)size.Value,(string)fs.SelectedItem!))));
        bar.Controls.Add(Button("Chia",()=>Edit(()=>lab.Split(Selected(),(int)size.Value,(string)fs.SelectedItem!))));
        bar.Controls.Add(Button("Đổi kích thước",()=>Edit(()=>lab.Resize(Selected(),(int)size.Value))));
        bar.Controls.Add(Button("Gộp bên phải",()=>Edit(()=>{var a=lab.Get(Selected());var b=lab.Parts.FirstOrDefault(x=>x.Start==a.End)??throw new InvalidOperationException("Không có phân vùng liền phải.");lab.Merge(a.Id,b.Id);})));
        bar.Controls.Add(Button("Format mẫu",()=>ConfirmLab("định dạng",()=>lab.Format(Selected(),(string)fs.SelectedItem!))));
        bar.Controls.Add(Button("Xóa mẫu",()=>ConfirmLab("xóa",()=>lab.Delete(Selected()))));
        bar.Controls.Add(Button("Xuất sơ đồ LAB",()=>SaveNew(lab.Report(),"KAW4-plan.txt")));
        foreach(var title in new[]{"ID","Tên mẫu","Bắt đầu GiB","Size GiB","Hệ tệp","Đã dùng GiB","Trạng thái"}) grid.Columns.Add(title,title);
        p.Controls.Add(grid);p.Controls.Add(bar);p.Controls.Add(labInfo);
    }
    private int Selected()=>grid.CurrentRow?.Cells[0].Value is int id?id:throw new InvalidOperationException("Chọn một phân vùng mẫu.");
    private void Edit(Action a){a();RefreshLab();}
    private void ConfirmLab(string action,Action a)
    {
        if(MessageBox.Show(this,$"Chỉ {action} phân vùng mô phỏng (sẽ mất dữ liệu MẪU). Không có thao tác ổ thật. Tiếp tục?","LAB",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes)Edit(a);
    }
    private void RefreshLab()
    {
        grid.Rows.Clear();
        foreach(var a in lab.Parts)
        {
            var i=grid.Rows.Add(a.Id,a.Name,a.Start,a.Size,a.Fs,a.Used,a.Protected?"KHÓA":"MẪU");
            grid.Rows[i].DefaultCellStyle.BackColor=a.Protected?Color.FromArgb(238,224,203):Color.FromArgb(227,242,255);
        }
        labInfo.Text=$"CHỈ MÔ PHỎNG • {lab.Style} • {lab.Capacity} GiB • chưa cấp phát {lab.Free} GiB.\r\nChia = tạo phần bên phải; Đổi kích thước = tổng dung lượng mới; Gộp = NTFS liền phải rỗng. Không có lệnh thực thi.";
    }
    private void BuildPlan()
    {
        var p=Page("03  Kế hoạch Windows / SSD");
        var bar=Bar(95);
        planType.Items.AddRange(new object[]{"Cài lại giữ dữ liệu (Setup tương tác)","Cài mới (VM có snapshot)","Di chuyển Windows sang SSD","Khôi phục ảnh hệ thống / WinPE"});
        planType.SelectedIndex=0;bar.Controls.Add(Caption("Kịch bản"));bar.Controls.Add(planType);
        bar.Controls.Add(Button("Xuất checklist",()=>SaveNew(Plan(),"KAW4-checklist.txt")));
        bar.Controls.Add(Button("Nguồn ISO Microsoft",()=>OpenOfficial("https://www.microsoft.com/software-download/windows11")));
        bar.Controls.Add(Button("Yêu cầu Windows 11",()=>OpenOfficial("https://www.microsoft.com/windows/windows-11-specifications")));
        foreach(var s in new[]{"Đã định danh đích bằng dung lượng, số đĩa và mã nhận diện; không nhầm ổ.","Đã kiểm tra ổ nguồn/đích, GPT/MBR, UEFI, TPM, Secure Boot và hỗ trợ CPU.","Đã sao lưu dữ liệu và driver sang đĩa vật lý khác, mở thử bản sao.","Đã lưu khóa phục hồi BitLocker ở nơi an toàn; không nhập khóa vào app.","ISO chính hãng, SHA-256 từ nguồn đáng tin cậy; kiểm tra chữ ký Setup.","Có snapshot VM / phương án WinRE hoặc WinPE và bản sao hệ thống.","Đã kiểm tra dung lượng SSD đích, phân vùng EFI/MSR/Recovery và giấy phép.","Đã thử phục hồi và khởi động trên máy ảo; kiểm tra mạng, driver, máy in, ký số."})checks.Items.Add(s,false);
        var note=new Label{Dock=DockStyle.Bottom,Height=65,Text="Checklist chỉ ghi nhận kế hoạch, không xác minh thực tế và không mở khóa lệnh ghi ổ. PRO 4.0 chưa có clone SSD, bộ tạo WinPE hoặc tự chạy Setup/BCDBoot. Mở PRO 3.0 để chuẩn bị ISO, WBAdmin, WIM thử nghiệm và driver.",Padding=new Padding(8),ForeColor=Color.FromArgb(105,56,12)};
        p.Controls.Add(checks);p.Controls.Add(note);p.Controls.Add(bar);
    }
    private string Plan()
    {
        var b=new StringBuilder("KAW PRO 4.0 | CHECKLIST — KHÔNG THỰC THI\r\n"+planType.Text+"\r\n");
        for(int i=0;i<checks.Items.Count;i++)b.AppendLine($"[{(checks.GetItemChecked(i)?"x":" ")}] {checks.Items[i]}");
        b.AppendLine("Không coi đây là chứng nhận an toàn. Chưa kiểm thử tích hợp trên máy ảo.");return b.ToString();
    }
    private void BuildTools()
    {
        var p=Page("04  Cứu hộ & MTTQ");
        var bar=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true,Padding=new Padding(10),WrapContents=true};
        void Add(string title,string body,Action action)
        {
            var card=new Panel{Width=300,Height=140,BackColor=Color.White,Margin=new Padding(8)};
            var h=new Label{Text=title,Font=new Font("Segoe UI",12,FontStyle.Bold),Dock=DockStyle.Top,Height=31,Padding=new Padding(8,4,0,0)};
            var d=new Label{Text=body,Dock=DockStyle.Top,Height=59,Padding=new Padding(8,2,8,0)};
            var b=Button("Mở",action);b.Dock=DockStyle.Bottom;card.Controls.Add(b);card.Controls.Add(d);card.Controls.Add(h);bar.Controls.Add(card);
        }
        Add("PRO 3.0 / Cứu hộ","ISO, sao lưu, WBAdmin, WIM lab, driver, máy in, scan và ký số. Giữ nguyên mã 3.0.",()=>{using var f=new RescueDashboard();f.ShowDialog(this);});
        Add("Disk Management (Windows)","Chỉ mở công cụ gốc; không tự chọn đĩa hay chạy lệnh. Chỉ dùng trong VM thử nghiệm.",()=>{if(MessageBox.Show(this,"Mở Disk Management của Windows? Không thao tác trên máy thật. Chỉ tiếp tục trong VM.","Công cụ Windows",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)==DialogResult.Yes)Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"diskmgmt.msc")){UseShellExecute=true});});
        Add("WinPE / ADK","Trang hướng dẫn Microsoft và nguồn ADK chính thức. Không tự cài hoặc tạo media.",()=>OpenOfficial("https://learn.microsoft.com/windows-hardware/manufacture/desktop/download-winpe--windows-pe"));
        Add("WinRE / phục hồi","Mở hướng dẫn phục hồi Windows, không reboot.",()=>OpenOfficial("https://support.microsoft.com/windows"));
        Add("Windows Update / driver","Mở hướng dẫn và chọn đúng hãng, model; không cài tự động.",()=>OpenOfficial("https://support.microsoft.com/windows"));
        Add("Office / Microsoft 365","Chọn bản có giấy phép, không tự kích hoạt.",()=>OpenOfficial("https://www.microsoft365.com/"));
        Add("Chrome","Trang tải trình duyệt chính hãng.",()=>OpenOfficial("https://www.google.com/chrome/"));
        Add("UniKey","Trang tác giả, chọn phiên bản phù hợp.",()=>OpenOfficial("https://www.unikey.org/"));
        Add("7-Zip","Trang chính thức, chọn bản x64.",()=>OpenOfficial("https://www.7-zip.org/"));
        Add("Cập nhật PRO 4.0","Mở danh sách GitHub Actions; chọn run thành công, đúng artifact. Không tự cập nhật.",()=>OpenOfficial("https://github.com/mattransoag/khanh-auto-windows/actions"));
        p.Controls.Add(bar);
    }
    private static void OpenOfficial(string url)=>Process.Start(new ProcessStartInfo(url){UseShellExecute=true});
    private void SaveNew(string body,string name)
    {
        if(string.IsNullOrWhiteSpace(body))throw new InvalidOperationException("Chưa có báo cáo.");
        using var d=new SaveFileDialog{Filter="Text (*.txt)|*.txt",FileName=name,AddExtension=true,DefaultExt="txt",OverwritePrompt=true};
        if(d.ShowDialog(this)!=DialogResult.OK)return;
        using var output=new FileStream(d.FileName,FileMode.CreateNew,FileAccess.Write,FileShare.None);
        using var writer=new StreamWriter(output,new UTF8Encoding(true));writer.Write(body);
        MessageBox.Show(this,"Đã lưu tệp mới. Không ghi đè tệp cũ.");
    }
}
