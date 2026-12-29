using System;
using System.IO;
using System.IO.Compression;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;
using Windows.Data.Pdf;

namespace PointTutor {
static partial class Reading {
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd,int flag);
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h,out int id);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder name,int count);
    public static string Cut(string s,int n)=>string.IsNullOrWhiteSpace(s)?"":s.Length<=n?s:s.Substring(0,n);
    static byte[] ImageBytes(Image image,int size=1152){
        double scale=Math.Min(1,size/(double)Math.Max(image.Width,image.Height));
        using(var b=new Bitmap(Math.Max(1,(int)(image.Width*scale)),Math.Max(1,(int)(image.Height*scale))))
        using(var g=Graphics.FromImage(b))
        using(var output=new MemoryStream()){
            g.Clear(Color.White);
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.DrawImage(image,0,0,b.Width,b.Height);
            b.Save(output,ImageFormat.Jpeg);
            return output.ToArray();
        }
    }
    internal static async Task<string> Ocr(byte[] data){
        using(var stream=new InMemoryRandomAccessStream()){
            var writer=stream.AsStreamForWrite();
            await writer.WriteAsync(data,0,data.Length);
            await writer.FlushAsync();
            stream.Seek(0);
            var decoder=await BitmapDecoder.CreateAsync(stream);
            using(var bitmap=await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Premultiplied)){
                var engine=OcrEngine.TryCreateFromUserProfileLanguages();
                if(engine==null)throw new Exception(Locale.T("系统没有可用的文字识别语言包。"));
                var result=await engine.RecognizeAsync(bitmap);
                return string.Join("\n",result.Lines.Select(l=>l.Text));
            }
        }
    }
    internal static async Task<string> OcrNearPoint(byte[] clean,Point pos){
        using(var stream=new InMemoryRandomAccessStream()){
            var writer=new DataWriter(stream);writer.WriteBytes(clean);
            await writer.StoreAsync();writer.DetachStream();writer.Dispose();stream.Seek(0);
            var decoder=await BitmapDecoder.CreateAsync(stream);
            using(var bitmap=await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Premultiplied)){
                var engine=OcrEngine.TryCreateFromUserProfileLanguages();
                if(engine==null)return "";
                var result=await engine.RecognizeAsync(bitmap);
                string best="";double score=double.MaxValue;
                foreach(var line in result.Lines){
                    if(line.Words.Count==0)continue;
                    double l=line.Words.Min(v=>v.BoundingRect.X),r=line.Words.Max(v=>v.BoundingRect.X+v.BoundingRect.Width);
                    double t=line.Words.Min(v=>v.BoundingRect.Y),b=line.Words.Max(v=>v.BoundingRect.Y+v.BoundingRect.Height);
                    double dx=Math.Max(0,Math.Max(l-pos.X,pos.X-r)),dy=Math.Max(0,Math.Max(t-pos.Y,pos.Y-b));
                    double distance=dx+dy*2.0+Math.Abs(pos.Y-(t+b)/2)*0.05;
                    if(distance<score){score=distance;best=line.Text;}
                }
                return score<=70?Cut(best,240):"";
            }
        }
    }
    static async Task<Material> Picture(string title,byte[] data,bool vision){
        if(vision)return new Material {Scope=title,Jpeg=data};
        string t=await Ocr(data);
        if(string.IsNullOrWhiteSpace(t))throw new Exception(Locale.T("没有识别到文字。请在设置里启用图片输入。"));
        return new Material {Scope=title+Locale.T(" · 仅 OCR 文字"),Text=Cut(t,3500)};
    }
    static async Task<Material> Pdf(string path,bool vision){
        var name=Path.GetFileName(path);
        var exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Programs\MiKTeX\miktex\bin\x64\pdftotext.exe");
        if(File.Exists(exe)){
            var si=new ProcessStartInfo(exe,"-f 1 -l 5 -enc UTF-8 \""+path+"\" -"){
                RedirectStandardOutput=true,RedirectStandardError=true,UseShellExecute=false,CreateNoWindow=true,StandardOutputEncoding=Encoding.UTF8
            };
            try{
                using(var pr=Process.Start(si)){
                    var t=pr.StandardOutput.ReadToEndAsync();
                    pr.BeginErrorReadLine();
                    if(!pr.WaitForExit(3200))pr.Kill();
                    else if(pr.ExitCode==0){
                        string s=(await t).Trim();
                        if(s.Length>10)return Excerpt(name+Locale.T(" · 最多前 5 页"),s);
                    }
                }
            }catch{}
        }
        using(var input=File.OpenRead(path)){
            var doc=await PdfDocument.LoadFromStreamAsync(input.AsRandomAccessStream());
            using(var page=doc.GetPage(0))
            using(var output=new InMemoryRandomAccessStream()){
                var options=new PdfPageRenderOptions{DestinationWidth=(uint)Math.Max(1,1200*page.Size.Width/Math.Max(page.Size.Width,page.Size.Height))};
                await page.RenderToStreamAsync(output,options);
                output.Seek(0);
                using(var stream=output.AsStreamForRead())
                using(var image=Image.FromStream(stream))
                    return await Picture(name+Locale.T(" · 仅第 1 页，共 ")+doc.PageCount+Locale.T(" 页"),ImageBytes(image,1200),vision);
            }
        }
    }
    static Material Excerpt(string scope,string text){
        if(string.IsNullOrWhiteSpace(text))throw new Exception(Locale.T("文件中没有可读取的文字。"));
        return new Material{Scope=scope+(text.Length>3500?Locale.T(" · 前 3500 字符"):Locale.T(" · 文本")),Text=Cut(text,3500)};
    }
    static string Office(string file,bool slides){
        var content=new StringBuilder();
        using(var zip=new ZipArchive(File.OpenRead(file),ZipArchiveMode.Read)){
            for(int i=1;i<=(slides?8:1);i++){
                var e=zip.GetEntry(slides?"ppt/slides/slide"+i+".xml":"word/document.xml");
                if(e==null)break;
                if(e.Length>15000000)throw new Exception(Locale.T("文档过大，请打开后指向要讲的段落。"));
                using(var input=e.Open())
                using(var xml=XmlReader.Create(input,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=15000000})){
                    var root=XDocument.Load(xml);
                    foreach(var p in root.Descendants().Where(x=>x.Name.LocalName=="p"))
                        content.AppendLine(string.Concat(p.Descendants().Where(x=>x.Name.LocalName=="t").Select(x=>x.Value)));
                }
                if(content.Length>=3500)break;
            }
        }
        return content.ToString().Trim();
    }
    internal static async Task<Material> ReadFile(string file,bool vision){
        var fi=new FileInfo(file);
        if(!fi.Exists || fi.Length>128L*1024*1024)throw new Exception(Locale.T("文件无法读取或超过 128 MB，请打开后指向具体内容。"));
        var ext=fi.Extension.ToLowerInvariant();
        if(ext==".pdf")return await Pdf(file,vision);
        if(ext==".docx"||ext==".pptx")return Excerpt(fi.Name+(ext==".pptx"?Locale.T(" · 最多前 8 个幻灯片文件"):""),Office(file,ext==".pptx"));
        if(new[]{".jpg",".png",".jpeg",".gif",".bmp",".tif",".tiff"}.Contains(ext)){
            using(var img=Image.FromFile(file))return await Picture(fi.Name+Locale.T(" · 图片"),ImageBytes(img),vision);
        }
        if(".txt .md .py .cs .c .cpp .h .vfl .vex .js .ts .tsx .jsx .java .json .csv .xml .yml .yaml .html .css .log .rs .go .sql .bat .ps1 .ini .srt .glsl .hlsl".Split(' ').Contains(ext)){
            byte[] buf=new byte[Math.Min(20000,(int)fi.Length)];
            int count;
            using(var s=fi.OpenRead())count=s.Read(buf,0,buf.Length);
            string text;
            try{
                using(var r=new StreamReader(new MemoryStream(buf,0,count),new UTF8Encoding(false,true),true))text=r.ReadToEnd();
            }catch(DecoderFallbackException){
                if(count>19990)text=Encoding.UTF8.GetString(buf,0,count);
                else text=Encoding.GetEncoding(936).GetString(buf,0,count);
            }
            return Excerpt(fi.Name,text);
        }
        return new Material {Scope=fi.Name+Locale.T(" · 仅读取扩展名"),Text="文件类型 "+ext+"，未读取内部。可根据目录、软件和截图说明可能用途，标明推测，不能编造内部细节。"};
    }
    internal static void Mark(Graphics g,Point p,int w,int h){
        var state=g.Save();
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TranslateTransform(p.X,p.Y);
        g.ScaleTransform(p.X>w-60?-1:1,p.Y>h-60?-1:1);
        var arrow=new[]{new Point(2,2),new Point(25,9),new Point(18,13),new Point(38,33),new Point(33,38),new Point(13,18),new Point(9,25)};
        using(var pen=new Pen(Color.White,4){LineJoin=LineJoin.Round})g.DrawPolygon(pen,arrow);
        g.FillPolygon(Brushes.Red,arrow);g.Restore(state);
    }
    internal static string ResolveFolder(string dir,string item) {
        if(string.IsNullOrWhiteSpace(dir)||!Directory.Exists(dir)||string.IsNullOrWhiteSpace(item)||item.IndexOfAny(Path.GetInvalidFileNameChars())>=0)return null;
        // Hidden extensions and duplicate display names must never silently pick a different file.
        string match=null;
        foreach(string f in Directory.EnumerateFiles(dir,item+"*")){
            if(!string.Equals(Path.GetFileName(f),item,StringComparison.OrdinalIgnoreCase) &&
               !string.Equals(Path.GetFileNameWithoutExtension(f),item,StringComparison.OrdinalIgnoreCase))continue;
            if(match!=null)return null;
            match=f;
        }
        return match;
    }
    static string Inspect(Point pos){
        var pt=new System.Windows.Point(pos.X,pos.Y);
        var el=AutomationElement.FromPoint(pt);
        for(int i=0;el!=null && i<6;i++,el=TreeWalker.ControlViewWalker.GetParent(el)){
            if(el.Current.IsPassword)return "!blocked";
            if(el.TryGetCurrentPattern(TextPattern.Pattern,out object pattern)){
                var r=((TextPattern)pattern).RangeFromPoint(pt);
                r.ExpandToEnclosingUnit(System.Windows.Automation.Text.TextUnit.Line);
                var t=r.GetText(300);
                if(!string.IsNullOrWhiteSpace(t))return "附近文字："+t;
            }
            if(i==0 && !string.IsNullOrWhiteSpace(el.Current.Name))return "附近控件："+Cut(el.Current.Name,160);
            if(el.Current.ControlType==ControlType.Window)break;
        }
        return null;
    }
    public static async Task<Material> Capture(Point pos,bool vision,HoverSample cached=null){
        var root=GetAncestor(WindowFromPoint(pos),2);
        GetWindowThreadProcessId(root,out int pid);
        if(pid==Process.GetCurrentProcess().Id)throw new Exception(Locale.T("请先把鼠标移到要讲解的地方，再按快捷键。"));
        var name=new StringBuilder(128);GetClassName(root,name,128);
        bool shell=name.ToString()=="CabinetWClass"||name.ToString()=="ExploreWClass";
        string app=Locale.T("桌面");try{app=Process.GetProcessById(pid).ProcessName;}catch{}
        var title=new StringBuilder(220);GetWindowText(root,title,220);
        var hit=shell?Task.Run(()=>Explorer(pos,root)):null;
        var inspection=shell?null:Task.Run(()=>{try{return Inspect(pos);}catch{return null;}});
        var area=Crop(root,pos);
        var local=new Point(pos.X-area.X,pos.Y-area.Y);
        PointFrame frame;bool reuse;
        using(var b=new Bitmap(area.Width,area.Height)){
            using(var g=Graphics.FromImage(b))g.CopyFromScreen(area.Location,Point.Empty,area.Size);
            reuse=vision&&cached!=null&&cached.Matches(root,area,pos,b);
            frame=reuse?cached.Frame:PointFrame.Create(b,local);
        }
        byte[] data=frame.Clean;
        var nearby=vision&&!shell?(reuse?Task.FromResult(cached.Line):
            Task.Run(async ()=>{try{return await OcrNearPoint(data,local);}catch{return "";}})):null;
        if(shell){
            var item=await Task.WhenAny(hit,Task.Delay(650))==hit?await hit:new ExplorerHit();
            if(string.IsNullOrEmpty(item.Folder)&&string.IsNullOrEmpty(item.Label))item.Label=Path.GetFileName(title.ToString());
            var material=await FromExplorer(item,data,vision);
            if(object.ReferenceEquals(material.Jpeg,data)||material.Jpeg==null){
                // Preserve the extracted file content if it has its own image.
                frame.Attach(material,vision&&object.ReferenceEquals(material.Jpeg,data));
            }
            return material;
        }
        string hint=await Task.WhenAny(inspection,Task.Delay(170))==inspection?await inspection:null;
        if(hint=="!blocked")throw new Exception(Locale.T("检测到密码输入框，已停止。"));
        if(reuse&&hint==null){
            // Never let an old UI inspection authorize a cached screen.
            var check=Task.Run(()=>{try{return CanPrepare(pos,root);}catch{return false;}});
            if(await Task.WhenAny(check,Task.Delay(250))!=check||!await check)
                throw new Exception(Locale.T("无法核对预读区域，请重新指向目标后再试。"));
        }
        var m=frame.Attach(await Picture(app+Locale.T(" · 鼠标附近"),data,vision),vision);
        if(nearby!=null&&await Task.WhenAny(nearby,Task.Delay(100))==nearby){
            var line=await nearby;
            if(!string.IsNullOrWhiteSpace(line))m.Text="本地OCR鼠标附近行（仅辅助，公式符号可能误读）："+line+"\n"+m.Text;
        }
        string caption=title.ToString();
        if(caption.Contains(@"\")||caption.Contains("/"))caption=Path.GetFileName(caption);
        m.Text="当前应用："+app+"，窗口标题："+Cut(caption,120)+"。\n"+hint+"\n"+m.Text;
        return m;
    }
}
}
