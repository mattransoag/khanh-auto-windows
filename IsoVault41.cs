using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

internal static class Pro41Entry
{
    [STAThread]
    internal static int Main(string[] args)
    {
        if (args.Length==1 && args[0]=="--self-test")
        {
            try
            {
                ProDashboard.SelfTestAsync().GetAwaiter().GetResult();
                RescueDashboard.SelfTestAsync().GetAwaiter().GetResult();
                PartitionLab4.SelfTest();
                IsoVaultCore.SelfTestAsync().GetAwaiter().GetResult();
                return 0;
            }
            catch(Exception e){Console.Error.WriteLine(e);return 1;}
        }
        ApplicationConfiguration.Initialize();
        Application.Run(new IsoVault41());
        return 0;
    }
}
internal static class IsoVaultCore
{
    internal const long MinIsoBytes=500L*1024*1024, MaxIsoBytes=20L*1024*1024*1024;
    private static readonly HashSet<string> Hosts=new(StringComparer.OrdinalIgnoreCase)
    {
        "software.download.prss.microsoft.com","software-download.microsoft.com","download.microsoft.com"
    };
    internal static string Catalog(string family,string arch)=>(family,arch) switch
    {
        ("Windows 11","x64")=>"https://www.microsoft.com/software-download/windows11",
        ("Windows 11","ARM64")=>"https://www.microsoft.com/software-download/windows11arm64",
        ("Windows 10","x64") or ("Windows 10","x86")=>"https://www.microsoft.com/software-download/windows10ISO",
        _=>throw new ArgumentException("Tổ hợp Windows / kiến trúc chưa hỗ trợ.")
    };
    internal static Uri ValidateUri(string value)
    {
        if(!Uri.TryCreate(value.Trim(),UriKind.Absolute,out var u)||u.Scheme!=Uri.UriSchemeHttps||!u.IsDefaultPort||
            !string.IsNullOrEmpty(u.UserInfo)||!string.IsNullOrEmpty(u.Fragment)||!Hosts.Contains(u.IdnHost)||
            !u.AbsolutePath.EndsWith(".iso",StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Chỉ chấp nhận HTTPS tải ISO trực tiếp từ máy chủ Microsoft được hỗ trợ; không nhập trang giới thiệu.");
        return u;
    }
    internal static string HashText(string value)
    {
        var s=value.Trim();
        if(s.Length!=64 || !s.All(Uri.IsHexDigit))throw new ArgumentException("SHA-256 phải đúng 64 ký tự hex từ trang Microsoft của chính ISO đó.");
        return s.ToUpperInvariant();
    }
    internal static bool Matches(string expected,byte[] actual)=>CryptographicOperations.FixedTimeEquals(Convert.FromHexString(HashText(expected)),actual);
    internal static string SafeDestination(string input)
    {
        string path=Path.GetFullPath(input);
        string root=Path.GetPathRoot(path)??throw new ArgumentException("Không nhận diện được ổ lưu.");
        if(root.StartsWith(@"\\") || root.Length!=3 || root[1]!=':' || path.Substring(3).Contains(':') ||
            !string.Equals(Path.GetExtension(path),".iso",StringComparison.OrdinalIgnoreCase) ||
            File.Exists(path)||Directory.Exists(path))throw new IOException("Chọn tên ISO mới trên ổ cục bộ, không ghi đè hoặc dùng đường dẫn mạng.");
        var dir=Path.GetDirectoryName(path)??throw new IOException("Chọn thư mục lưu.");
        if(Directory.GetParent(dir)==null||!Directory.Exists(dir))throw new IOException("Chọn thư mục con đã tồn tại.");
        foreach(var folder in new[]{Environment.GetFolderPath(Environment.SpecialFolder.Windows),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)})
        {
            if(string.IsNullOrWhiteSpace(folder))continue;
            string f=Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar);
            if(dir.Equals(f,StringComparison.OrdinalIgnoreCase)||dir.StartsWith(f+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new IOException("Không lưu trong thư mục hệ thống/chương trình.");
        }
        for(var d=new DirectoryInfo(dir);d!=null;d=d.Parent)
            if((d.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Không lưu đến junction/symlink.");
        var drive=new DriveInfo(root);
        if(drive.DriveType!=DriveType.Fixed && drive.DriveType!=DriveType.Removable)throw new IOException("Chỉ lưu trên ổ cố định hoặc ổ rời cục bộ.");
        return path;
    }
    // Production caller supplies a redirect-disabled handler. Fixture uses an in-memory handler.
    internal static async Task DownloadAsync(HttpClient http,string url,string expected,string dest,long min,long max,
        IProgress<(long done,long total)>? progress,CancellationToken ct,bool requireSpace)
    {
        var current=ValidateUri(url); expected=HashText(expected);
        if(File.Exists(dest)||Directory.Exists(dest))throw new IOException("Tệp đích đã có; không ghi đè.");
        string temp=dest+"."+Guid.NewGuid().ToString("N")+".part";
        bool owned=false;
        try
        {
            for(int hop=0;hop<=5;hop++)
            {
                using var request=new HttpRequestMessage(HttpMethod.Get,current);
                using var response=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,ct).ConfigureAwait(false);
                int code=(int)response.StatusCode;
                if(code is 301 or 302 or 303 or 307 or 308)
                {
                    if(hop==5||response.Headers.Location==null)throw new HttpRequestException("Chuyển hướng quá giới hạn hoặc thiếu địa chỉ.");
                    current=ValidateUri(new Uri(current,response.Headers.Location).AbsoluteUri);
                    continue;
                }
                if(response.StatusCode!=HttpStatusCode.OK)throw new HttpRequestException("Microsoft trả mã HTTP "+code+". Link có thể đã hết hạn; lấy link mới tại trang chính thức.");
                string media=response.Content.Headers.ContentType?.MediaType??"";
                if(media.StartsWith("text/",StringComparison.OrdinalIgnoreCase)||media.Contains("json",StringComparison.OrdinalIgnoreCase)||
                    media.Contains("xml",StringComparison.OrdinalIgnoreCase)||response.Content.Headers.ContentEncoding.Count>0)
                    throw new IOException("Phản hồi không phải luồng ISO nguyên bản.");
                long total=response.Content.Headers.ContentLength??-1;
                if(total<min||total>max)throw new IOException("Kích thước phản hồi thiếu, nhỏ hơn hoặc vượt giới hạn ISO.");
                if(requireSpace)
                {
                    string root=Path.GetPathRoot(dest)??throw new IOException("Không xác định được ổ.");
                    if(new DriveInfo(root).AvailableFreeSpace<total+256L*1024*1024)throw new IOException("Ổ lưu không đủ dung lượng ISO và vùng dự phòng 256 MiB.");
                    SafeDestination(dest);
                }
                long done=0;byte[] bytes=new byte[1024*1024]; var timer=Stopwatch.StartNew(); long latest=0;
                using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                await using(var input=await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false))
                await using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,1024*1024,FileOptions.Asynchronous|FileOptions.SequentialScan))
                {
                    owned=true;progress?.Report((0,total));
                    int read;
                    while((read=await input.ReadAsync(bytes.AsMemory(),ct).ConfigureAwait(false))!=0)
                    {
                        done=checked(done+read);
                        if(done>total||done>max)throw new IOException("Luồng vượt kích thước đã công bố.");
                        await output.WriteAsync(bytes.AsMemory(0,read),ct).ConfigureAwait(false);digest.AppendData(bytes,0,read);
                        if(timer.ElapsedMilliseconds-latest>=250){latest=timer.ElapsedMilliseconds;progress?.Report((done,total));}
                    }
                    await output.FlushAsync(ct).ConfigureAwait(false);
                }
                if(done!=total||!Matches(expected,digest.GetHashAndReset()))throw new IOException("ISO thiếu dữ liệu hoặc SHA-256 không khớp. Không lưu tệp ISO.");
                ct.ThrowIfCancellationRequested();
                File.Move(temp,dest,false);owned=false;progress?.Report((done,total));return;
            }
            throw new IOException("Không nhận được ISO.");
        }
        finally
        {
            if(owned){try{File.Delete(temp);}catch{/* do not touch any other file */}}
        }
    }
    private sealed class FakeHandler(Func<HttpRequestMessage,HttpResponseMessage> send):HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct){ct.ThrowIfCancellationRequested();return Task.FromResult(send(request));}
    }
    internal static async Task SelfTestAsync()
    {
        static void Assert(bool ok){if(!ok)throw new Exception("ISO vault assertion failed");}
        static void Reject(Action a){try{a();}catch(ArgumentException){return;}throw new Exception("Expected invalid URL/hash");}
        Assert(Catalog("Windows 11","x64").EndsWith("windows11"));
        Assert(Catalog("Windows 11","ARM64").EndsWith("windows11arm64"));
        Assert(Catalog("Windows 10","x86").EndsWith("windows10ISO"));
        Reject(()=>Catalog("Windows 11","x86"));Reject(()=>ValidateUri("http://download.microsoft.com/a.iso"));
        Reject(()=>ValidateUri("https://download.microsoft.com.evil.test/a.iso"));
        Reject(()=>ValidateUri("https://download.microsoft.com:444/a.iso"));
        Reject(()=>ValidateUri("https://a@download.microsoft.com/a.iso"));
        Reject(()=>ValidateUri("https://download.microsoft.com/a.exe"));
        Reject(()=>ValidateUri("https://download.microsoft.com/a.iso#fragment"));
        Reject(()=>HashText("1234"));
        const string first="https://software.download.prss.microsoft.com/dbazure/a.iso?token=fixture";
        const string second="https://software-download.microsoft.com/a.iso";
        Assert(ValidateUri(first).Scheme=="https");
        byte[] data=System.Text.Encoding.UTF8.GetBytes("synthetic-kaw-iso-fixture");
        string hash=Convert.ToHexString(SHA256.HashData(data));
        Assert(Matches(hash,SHA256.HashData(data)));
        Assert(!Matches(new string('0',64),SHA256.HashData(data)));
        var root=Path.Combine(Path.GetTempPath(),"KAW-ISO-FIXTURE-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        try
        {
            using var good=new HttpClient(new FakeHandler(req=>req.RequestUri!.AbsoluteUri==first?
                new HttpResponseMessage(HttpStatusCode.Found){Headers={Location=new Uri(second)}}:
                new HttpResponseMessage(HttpStatusCode.OK){Content=new ByteArrayContent(data)}));
            string success=Path.Combine(root,"good.iso");
            await DownloadAsync(good,first,hash,success,1,1024,null,CancellationToken.None,false);
            Assert(File.ReadAllBytes(success).SequenceEqual(data));
            async Task RejectDownload(HttpClient c,string target,string h,long max=1024)
            {
                bool blocked=false;
                try{await DownloadAsync(c,first,h,target,1,max,null,CancellationToken.None,false);}
                catch(ArgumentException){blocked=true;}catch(IOException){blocked=true;}catch(HttpRequestException){blocked=true;}
                Assert(blocked);
            }
            string mismatch=Path.Combine(root,"mismatch.iso");
            await RejectDownload(good,mismatch,new string('0',64));Assert(!File.Exists(mismatch));
            await RejectDownload(good,success,hash);Assert(File.ReadAllBytes(success).SequenceEqual(data));
            using var bad=new HttpClient(new FakeHandler(_=>new HttpResponseMessage(HttpStatusCode.Found){Headers={Location=new Uri("https://evil.test/a.iso")}}));
            var redirect=Path.Combine(root,"redirect.iso");await RejectDownload(bad,redirect,hash);Assert(!File.Exists(redirect));
            using var html=new HttpClient(new FakeHandler(_=>new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("<html>expired</html>")}));
            await RejectDownload(html,Path.Combine(root,"html.iso"),hash);
            await RejectDownload(good,Path.Combine(root,"large.iso"),hash,4);
            using var cts=new CancellationTokenSource();cts.Cancel();bool cancelled=false;
            try{await DownloadAsync(good,first,hash,Path.Combine(root,"cancel.iso"),1,1024,null,cts.Token,false);}catch(OperationCanceledException){cancelled=true;}
            Assert(cancelled);Assert(Directory.GetFiles(root).Length==1);
        }
        finally{Directory.Delete(root,true);}
    }
}

internal sealed class IsoVault41:Form
{
    private readonly Color blue=Color.FromArgb(30,100,219),navy=Color.FromArgb(20,35,58),pale=Color.FromArgb(242,245,250);
    private readonly ComboBox windows=new(){DropDownStyle=ComboBoxStyle.DropDownList,Width=175};
    private readonly ComboBox edition=new(){DropDownStyle=ComboBoxStyle.DropDownList,Width=120};
    private readonly ComboBox arch=new(){DropDownStyle=ComboBoxStyle.DropDownList,Width=112};
    private readonly ComboBox language=new(){DropDownStyle=ComboBoxStyle.DropDownList,Width=230};
    private readonly TextBox url=new(){Width=810,PlaceholderText="Dán liên kết tải .iso trực tiếp do Microsoft cấp"};
    private readonly TextBox hash=new(){Width=810,PlaceholderText="Dán SHA-256 từ bảng Verify your download, đúng bản/kiến trúc/ngôn ngữ"};
    private readonly Label info=new(){AutoSize=false,Height=71,Width=810,Padding=new Padding(6),ForeColor=Color.FromArgb(78,91,112)};
    private readonly Label status=new(){Dock=DockStyle.Bottom,Height=54,Padding=new Padding(12),BackColor=Color.FromArgb(222,233,249),TextAlign=ContentAlignment.MiddleLeft,Text="Sẵn sàng • Không tự tải/cài Windows hoặc thay đổi phân vùng khi mở app."};
    private readonly ProgressBar progress=new(){Dock=DockStyle.Bottom,Height=16,Minimum=0,Maximum=1000};
    private readonly FlowLayoutPanel panel=new(){Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=new Padding(18)};
    private CancellationTokenSource? active;
    private Button? download,verify,cancel,tools;
    private bool changing=false;
    internal IsoVault41()
    {
        Text="KHANH AUTO WINDOWS PRO 4.1 | KHO WINDOWS CHÍNH HÃNG";StartPosition=FormStartPosition.CenterScreen;Size=new Size(1000,740);MinimumSize=new Size(700,580);BackColor=pale;Font=new Font("Segoe UI",10);
        var head=new Label{Dock=DockStyle.Top,Height=84,Padding=new Padding(20,7,0,0),BackColor=navy,ForeColor=Color.White,Font=new Font("Segoe UI",19,FontStyle.Bold),Text="KHANH AUTO WINDOWS PRO 4.1\r\nKho Windows chính hãng • ISO Vault"};
        Controls.Add(panel);Controls.Add(progress);Controls.Add(status);Controls.Add(head);
        windows.Items.AddRange(new object[]{"Windows 11","Windows 10"});edition.Items.AddRange(new object[]{"Home","Pro"});
        language.Items.AddRange(new object[]{"English (United States)","English International","Tiếng Việt / khác nếu có"});
        edition.SelectedIndex=1;language.SelectedIndex=0;
        windows.SelectedIndexChanged+=(s,e)=>UpdateArch();arch.SelectedIndexChanged+=(s,e)=>{if(!changing)RefreshInfo();};edition.SelectedIndexChanged+=(s,e)=>RefreshInfo();language.SelectedIndexChanged+=(s,e)=>RefreshInfo();
        windows.SelectedIndex=0;
        panel.Controls.Add(Heading("1. Chọn Windows và lấy liên kết ISO chính hãng"));
        var row=Row();row.Controls.Add(Field("Windows",windows));row.Controls.Add(Field("Giấy phép dự kiến",edition));row.Controls.Add(Field("Kiến trúc",arch));row.Controls.Add(Field("Ngôn ngữ dự kiến",language));panel.Controls.Add(row);
        panel.Controls.Add(info);
        row=Row();row.Controls.Add(Make("Mở nguồn Microsoft",()=>OpenOfficial(IsoVaultCore.Catalog(windows.Text,arch.Text))));row.Controls.Add(Make("Yêu cầu Windows 11",()=>OpenOfficial("https://www.microsoft.com/windows/windows-11-specifications")));panel.Controls.Add(row);
        panel.Controls.Add(Heading("2. Tải ISO và kiểm chứng SHA-256"));
        panel.Controls.Add(new Label{Text="Tại Microsoft: chọn ISO, ngôn ngữ và kiến trúc; sao chép địa chỉ nút tải và mã SHA-256 tương ứng. Link có thể hết hạn.",AutoSize=true,MaximumSize=new Size(820,0)});
        panel.Controls.Add(url);panel.Controls.Add(hash);
        row=Row();download=Make("Tải ISO đã chọn",()=>_=DownloadClickedAsync());verify=Make("Kiểm tra ISO có sẵn",()=>_=VerifyClickedAsync());cancel=Make("Hủy",()=>active?.Cancel());cancel.Enabled=false;row.Controls.Add(download);row.Controls.Add(verify);row.Controls.Add(cancel);panel.Controls.Add(row);
        panel.Controls.Add(Heading("3. Công cụ PRO 4.0 / 3.0"));
        row=Row();tools=Make("Mở ALL IN ONE • Phân vùng, cứu hộ, driver",()=>{using var f=new AllInOne4();f.ShowDialog(this);});row.Controls.Add(tools);row.Controls.Add(Make("Tải bản cập nhật",()=>OpenOfficial("https://github.com/mattransoag/khanh-auto-windows/actions")));panel.Controls.Add(row);
        panel.Controls.Add(new Label{AutoSize=true,MaximumSize=new Size(820,0),ForeColor=Color.FromArgb(137,78,23),Text="Bản preview chưa ký số; chỉ thử trên máy ảo. ISO Home/Pro là multi-edition nếu Microsoft cung cấp; giấy phép quyết định bản cài. Không bao gồm bản quyền, không tự chạy Setup, format hay clone đĩa."});
        Resize+=(s,e)=>{int w=Math.Max(350,panel.ClientSize.Width-46);url.Width=w;hash.Width=w;info.Width=w;};
        FormClosing+=(s,e)=>{if(active!=null){active.Cancel();e.Cancel=true;status.Text="Đang hủy. Đóng lại sau khi tác vụ kết thúc.";}};
        RefreshInfo();
    }
    private static Label Heading(string s)=>new(){Text=s,AutoSize=true,Font=new Font("Segoe UI",13,FontStyle.Bold),Margin=new Padding(0,13,0,6)};
    private static FlowLayoutPanel Row()=>new(){AutoSize=true,WrapContents=true,MaximumSize=new Size(900,0),Margin=new Padding(0,3,0,3)};
    private static FlowLayoutPanel Field(string label,Control value){var f=new FlowLayoutPanel{AutoSize=true,FlowDirection=FlowDirection.TopDown,WrapContents=false,Margin=new Padding(0,0,8,0)};f.Controls.Add(new Label{Text=label,AutoSize=true});f.Controls.Add(value);return f;}
    private Button Make(string label,Action action)
    {
        var b=new Button{Text=label,AutoSize=true,MinimumSize=new Size(105,38),BackColor=blue,ForeColor=Color.White,FlatStyle=FlatStyle.Flat,Margin=new Padding(0,3,8,3)};
        b.FlatAppearance.BorderSize=0;b.Click+=(s,e)=>{try{action();}catch(Exception ex){status.Text=ex.Message;}};return b;
    }
    private void UpdateArch()
    {
        changing=true;arch.Items.Clear();
        arch.Items.Add("x64");
        arch.Items.Add(windows.Text=="Windows 11"?"ARM64":"x86");
        arch.SelectedIndex=windows.Text=="Windows 11"&&RuntimeInformation.OSArchitecture==Architecture.Arm64?1:0;
        changing=false;RefreshInfo();
    }
    private void RefreshInfo()
    {
        if(windows.SelectedIndex<0||arch.SelectedIndex<0)return;
        string life=windows.Text=="Windows 10"?"Windows 10 Home/Pro hết hỗ trợ tiêu chuẩn 14/10/2025; cân nhắc Windows 11 hoặc ESU hợp lệ. ":"Khuyến nghị Windows 11 nếu máy đủ điều kiện. ";
        info.Text=life+$"Lựa chọn dự kiến: {windows.Text} {edition.Text}, {arch.Text}, {language.Text}. Chỉ lấy bản/ngôn ngữ thực sự có trên Microsoft; ứng dụng không tự xác định quyền tương thích hay nội dung ISO. Kiến trúc máy hiện tại: {RuntimeInformation.OSArchitecture}.";
    }
    private static void OpenOfficial(string s)=>Process.Start(new ProcessStartInfo(s){UseShellExecute=true});
    private void Busy(bool busy)
    {
        if(download!=null)download.Enabled=!busy;if(verify!=null)verify.Enabled=!busy;if(cancel!=null)cancel.Enabled=busy;if(tools!=null)tools.Enabled=!busy;
        windows.Enabled=edition.Enabled=arch.Enabled=language.Enabled=url.Enabled=hash.Enabled=!busy;
    }
    private async Task DownloadClickedAsync()
    {
        if(active!=null)return;
        try
        {
            string direct=IsoVaultCore.ValidateUri(url.Text).AbsoluteUri, expected=IsoVaultCore.HashText(hash.Text);
            using var save=new SaveFileDialog{Filter="Windows ISO (*.iso)|*.iso",FileName="Windows-"+(windows.Text=="Windows 11"?"11":"10")+"-"+arch.Text+".iso",DefaultExt="iso",AddExtension=true,OverwritePrompt=true};
            if(save.ShowDialog(this)!=DialogResult.OK)return;
            string target=IsoVaultCore.SafeDestination(save.FileName);
            if(MessageBox.Show(this,"Tải ISO từ máy chủ Microsoft được hỗ trợ vào tệp mới:\r\n"+target+"\r\nĐã đối chiếu SHA-256 từ nguồn Microsoft đúng bản? Không cài đặt Windows.","Xác nhận tải",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
            using var cts=new CancellationTokenSource(TimeSpan.FromHours(3));active=cts;Busy(true);progress.Value=0;status.Text="Đang kết nối Microsoft...";
            try
            {
                using var handler=new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,AutomaticDecompression=DecompressionMethods.None};
                using var http=new HttpClient(handler){Timeout=Timeout.InfiniteTimeSpan};
                var p=new Progress<(long done,long total)>(x=>{progress.Value=(int)Math.Clamp(x.done*1000.0/x.total,0,1000);status.Text=$"Đang tải / băm: {x.done/1073741824.0:F2} / {x.total/1073741824.0:F2} GiB";});
                await IsoVaultCore.DownloadAsync(http,direct,expected,target,IsoVaultCore.MinIsoBytes,IsoVaultCore.MaxIsoBytes,p,cts.Token,true);
                progress.Value=1000;status.Text="ĐÃ TẢI: SHA-256 khớp mã anh nhập. ISO được lưu: "+target;
                MessageBox.Show(this,"Đã lưu ISO và đối chiếu SHA-256. Không cài hoặc mount. Kiểm tra đúng phiên bản trong Microsoft trước khi sử dụng.","Hoàn tất",MessageBoxButtons.OK,MessageBoxIcon.Information);
            }
            finally{active=null;Busy(false);}
        }
        catch(OperationCanceledException){status.Text="Đã hủy hoặc quá thời hạn; không công bố ISO chưa kiểm chứng.";}
        catch(HttpRequestException ex){status.Text=ex.StatusCode.HasValue?"Kết nối lỗi HTTP. Hãy lấy link mới.":"Tải không thành công. Kiểm tra mạng hoặc lấy lại link Microsoft.";}
        catch(Exception ex){status.Text=ex.Message;}
    }
    private async Task VerifyClickedAsync()
    {
        if(active!=null)return;
        try
        {
            var expected=IsoVaultCore.HashText(hash.Text);
            using var open=new OpenFileDialog{Filter="ISO (*.iso)|*.iso",CheckFileExists=true,Multiselect=false};
            if(open.ShowDialog(this)!=DialogResult.OK)return;
            using var cts=new CancellationTokenSource(TimeSpan.FromHours(1));active=cts;Busy(true);progress.Value=0;status.Text="Đang đọc SHA-256, không sửa tệp...";
            try
            {
                await using var f=new FileStream(open.FileName,FileMode.Open,FileAccess.Read,FileShare.Read,1024*1024,FileOptions.Asynchronous|FileOptions.SequentialScan);
                if(f.Length<IsoVaultCore.MinIsoBytes||f.Length>IsoVaultCore.MaxIsoBytes)throw new IOException("Kích thước ISO ngoài giới hạn 500 MiB–20 GiB.");
                var actual=await SHA256.HashDataAsync(f,cts.Token);
                bool good=IsoVaultCore.Matches(expected,actual);progress.Value=1000;
                status.Text=(good?"KHỚP":"KHÔNG KHỚP")+" SHA-256: "+Convert.ToHexString(actual);
                MessageBox.Show(this,status.Text+(good?"\r\nChỉ xác nhận khớp mã nhập, không kiểm chứng edition.":"\r\nKhông sử dụng ISO này."),"Kiểm tra chỉ đọc",MessageBoxButtons.OK,good?MessageBoxIcon.Information:MessageBoxIcon.Warning);
            }
            finally{active=null;Busy(false);}
        }
        catch(OperationCanceledException){status.Text="Đã hủy xác minh.";}
        catch(Exception ex){status.Text=ex.Message;}
    }
}
