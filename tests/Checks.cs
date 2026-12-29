using System;
using System.IO;
using System.IO.Compression;
using System.Threading;
using System.Threading.Tasks;
using System.Speech.Synthesis;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Text;
using System.Net;
using System.Net.Http;
using System.Windows.Forms;
using System.Linq;
namespace PointTutor {
class Fake:HttpMessageHandler {
    internal string Uri;
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken ct){
        var body=await req.Content.ReadAsStringAsync();Uri=req.RequestUri.ToString();
        if(Uri=="https://api.anthropic.com/v1/messages"){
            if(req.Headers.Authorization!=null||req.Headers.GetValues("x-api-key").Single()!="dummy-key"||
                !req.Headers.Contains("anthropic-version")||!body.Contains("\"media_type\":\"image/jpeg\"")||
                body.Contains("image_url")||body.Contains("stream_options")||!body.Contains("\"system\":"))
                throw new Exception("Invalid Claude request");
            new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(body);
            string result="data: {\"type\":\"message_start\",\"message\":{\"usage\":{\"input_tokens\":120,\"output_tokens\":1}}}\n\n"+
                "data: {\"type\":\"content_block_delta\",\"delta\":{\"type\":\"text_delta\",\"text\":\"测试完成。\"}}\n\n"+
                "data: {\"type\":\"message_delta\",\"usage\":{\"output_tokens\":21}}\n\ndata: {\"type\":\"message_stop\"}\n\n";
            return new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(result,Encoding.UTF8,"text/event-stream")};
        }
        if(req.Headers.Authorization.Parameter!="dummy-key"||!body.Contains("data:image/jpeg;base64")||!body.Contains("\"stream\":true"))throw new Exception("invalid request");
        if(!Uri.StartsWith("http://127.")&&!body.Contains("\"include_usage\":true"))throw new Exception("missing usage flag");
        return new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("data: {\"choices\":[{\"delta\":{\"reasoning_content\":\"ignore\"}}]}\n\ndata: {\"choices\":[{\"delta\":{\"content\":\"测试\"}}]}\n\ndata: {\"choices\":[{\"delta\":{\"content\":\"完成。\"}}]}\n\ndata: {\"choices\":[],\"usage\":{\"prompt_tokens\":120,\"completion_tokens\":21,\"total_tokens\":141}}\n\ndata: [DONE]\n\n",Encoding.UTF8,"text/event-stream")};
    }
}
class Checks {
    static string tmp=Path.Combine(ProjectPaths.Root,"tests","tmp")+Path.DirectorySeparatorChar;
    static void Assert(bool ok,string msg){if(!ok)throw new Exception(msg);Console.WriteLine("OK "+msg);}
    [STAThread] static void Main(string[] args){
        Locale.ForTest(args.Length>0&&args[0]=="english");
        Program.Setup();
        if(args.Length>0&&args[0]=="english"){
            var p=Config.Defaults()[3];
            using(var prefs=new Settings(p)){
                Assert(prefs.Text.Contains("Preferences")&&prefs.SelectedEnglish,"English preferences");
                Assert(prefs.Controls.OfType<ChoiceBox>().Any(x=>x.Items.Contains("English")&&x.Items.Contains("简体中文")),"language picker");
                Assert(prefs.Controls.OfType<Button>().Any(x=>x.Text=="Connection"),"English API settings");
                Assert(!prefs.Controls.Cast<Control>().Any(x=>x.Text.Contains("匿名统计")),"no remote analytics");
            }
            using(var panel=new StructurePanel(new ExplanationChoice())){
                Assert(panel.Text.Contains("Explanation style")&&panel.Modes.Items[1]=="Definition & purpose","English explanation presets");
            }
            Assert(Config.Defaults()[0].Alias=="Local · Fast","English model alias");
            var body=Engine.Body(p,new Material{Text="Test",Scope="Local"},"What is this?","");
            Assert(body.Contains("Reply in clear, natural English"),"English model response");
            Assert(Locale.T("语音提问")=="Voice ask","English voice prompt");
            Assert(MathText.FormulaWords("x^2+y=3").Contains("squared")&&MathText.FormulaWords("x^2+y=3").Contains("equals"),"English formula words");
            // Model instruction parsing retains stable tag identifiers even when presentation is English.
            Assert(!Locale.T("实时陪练").Contains("陪练"),"English coaching label");
            Console.WriteLine("PASS English localisation");return;
        }
        Console.OutputEncoding=Encoding.UTF8;
        Directory.CreateDirectory(tmp);
        if(args.Length>0&&args[0]=="resolve-preview"){
            // Local-only, read-only integration probe. Never operate the installer or persist pixels.
            var proc=Process.GetProcessesByName("SetupResolve").Single(x=>x.MainWindowTitle=="DaVinci Resolve Installer");
            var root=proc.MainWindowHandle;
            if(!Reading.WindowArea(root,out var area))throw new Exception("not visible");
            area.Inflate(-9,-9);
            var region=new LessonRegion(area);
            var lesson=new Lesson("教我安装达芬奇 DaVinci Resolve");
            using(var engine=new Engine())
            using(var timer=new CancellationTokenSource(TimeSpan.FromSeconds(70))){
                for(int round=0;round<2;round++){
                    for(int i=0;i<9;i++)Assert(Reading.RootAt(new Point(area.Left+area.Width*(1+4*(i%3))/10,area.Top+area.Height*(1+4*(i/3))/10))==root,"installer visible");
                    var m=region.Frame(timer.Token).GetAwaiter().GetResult();
                    var output=new StringBuilder();
                    engine.Ask(Config.Defaults()[0],m,lesson.Goal,lesson.Context(""),s=>output.Append(s),timer.Token).GetAwaiter().GetResult();
                    Console.WriteLine(output.ToString());
                    var speech=lesson.Apply(output.ToString(),"");
                    Console.WriteLine("Speech: "+speech);
                    if(round==0)Assert(!speech.Contains("点击")&&!speech.Contains("按下"),"review before installation");
                    Assert(!lesson.Finished,"still on component selection");
                }
            }
            return;
        }
        if(args.Length>0&&args[0]=="practice-entry"){
            SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
            using(var sample=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"coach-target"){UseShellExecute=false,CreateNoWindow=true}))
            using(var desk=new Desk(true))
            using(var timer=new System.Windows.Forms.Timer{Interval=150}){
                int phase=0;
                var clock=Stopwatch.StartNew();
                try{
                    for(int i=0;i<50&&sample.MainWindowHandle==IntPtr.Zero;i++){Thread.Sleep(100);sample.Refresh();}
                    if(!Reading.ClientArea(sample.MainWindowHandle,out var area))throw new Exception("no sample");
                    var loop=new ApplicationContext();
                    Assert(desk.Controls.OfType<Button>().All(b=>b.Text!="AI 指路"),"single practice entry");
                    timer.Tick+=(s,e)=>{
                        var setup=Application.OpenForms.OfType<CoachGoal>().FirstOrDefault();
                        var bar=Application.OpenForms.OfType<CoachBar>().FirstOrDefault();
                        var picker=Application.OpenForms.OfType<RegionPicker>().FirstOrDefault();
                        if(clock.Elapsed.TotalSeconds>55){
                            picker?.Close();
                            timer.Stop();setup?.Close();bar?.End.PerformClick();return;
                        }
                        if(phase==0&&setup!=null){
                            phase=1;
                            var goal=setup.Controls.OfType<TextBox>().Single();
                            goal.Text="教我导出图片";
                            if(args.Contains("enter")){
                                goal.Focus();
                                PostMessage(goal.Handle,0x0100,(IntPtr)Keys.Enter,IntPtr.Zero);
                            }else setup.Controls.OfType<SoftButton>().Single(b=>b.Text=="框选并开始").PerformClick();
                        }else if(phase==1&&picker!=null){
                            phase=4;
                            void Drag(string method,Point point){
                                var p=picker.PointToClient(point);
                                typeof(RegionPicker).GetMethod(method,System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)
                                    .Invoke(picker,new object[]{new MouseEventArgs(MouseButtons.Left,1,p.X,p.Y,0)});
                            }
                            Drag("OnMouseDown",area.Location);
                            Drag("OnMouseUp",new Point(area.Right,area.Bottom));
                        }else if(phase==4&&bar!=null&&bar.Next.Text=="做好了"){
                            phase=2;
                            Console.WriteLine(bar.Info.Text);
                            bar.End.PerformClick();
                        }else if(phase==2&&desk.Visible){phase=3;timer.Stop();}
                    };
                    desk.Shown+=(sender,e)=>desk.BeginInvoke(new Action(()=>{
                        timer.Start();
                        desk.Controls.OfType<Button>().Single(b=>b.Text=="实时陪练").PerformClick();
                    }));
                    timer.Tick+=(sender,e)=>{if(!timer.Enabled)loop.ExitThread();};
                    desk.Show();
                    Application.Run(loop);
                    Assert(phase==3,"enter practice without locking a window and return");
                }catch(Exception ex){Console.WriteLine(ex);Environment.ExitCode=1;}
                finally{
                    if(!sample.HasExited)sample.CloseMainWindow();
                    ((Engine)typeof(Desk).GetField("engine",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(desk)).Dispose();
                }
            }
            return;
        }
        if(args.Length>0&&args[0]=="coach-target"){
            using(var form=new Form{StartPosition=FormStartPosition.Manual,Location=new Point(80,80),
                TopMost=true,ClientSize=new Size(820,400),BackColor=Color.White,Text="PointTutor exercise"}){
                var prompt=new Label{Text="我的作品",Bounds=new Rectangle(30,52,470,90),Font=Pane.Face(16)};
                var button=new Button{Text="导出图片",Bounds=new Rectangle(580,20,180,62),Font=Pane.Face(14)};
                var wrong=new Button{Text="导出 PDF",Bounds=new Rectangle(580,135,180,62),Font=Pane.Face(14)};
                wrong.Click+=(s,e)=>{
                    prompt.Text="当前格式为 PDF，请改选图片";
                    prompt.BackColor=Color.Pink;
                };
                button.Click+=(s,e)=>{
                    wrong.Visible=button.Visible=false;
                    prompt.Text="图片已经成功导出";
                    prompt.BackColor=Color.LightBlue;
                };
                form.Controls.AddRange(new Control[]{prompt,button,wrong});
                form.Shown+=(s,e)=>form.Activate();
                Application.Run(form);
            }
            return;
        }
        if(args.Length>0&&args[0]=="practice"){
            try{PracticeTest(args.Contains("local"));}catch(Exception e){Console.WriteLine(e);Environment.ExitCode=1;}
            return;
        }
        if(args.Length>0&&args[0]=="look"){
            using(var sample=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"coach-target"){UseShellExecute=false,CreateNoWindow=true})){
                try{
                    for(int i=0;i<40&&sample.MainWindowHandle==IntPtr.Zero;i++){Thread.Sleep(100);sample.Refresh();}
                    var root=sample.MainWindowHandle;
                    for(int i=0;i<12&&Reading.ActiveTarget()!=root;i++){
                        Reading.SetForegroundWindow(root);Thread.Sleep(100);
                    }
                    Assert(Reading.ActiveTarget()==root,"test foreground");
                    Assert(Reading.ClientArea(root,out var area),"target area");var region=new LessonRegion(area);var capture=region.Frame(CancellationToken.None);
                    while(!capture.IsCompleted){Application.DoEvents();Thread.Sleep(30);}
                    Assert(capture.Result.Jpeg.Length>1000&&capture.Result.CoachApp==sample.ProcessName,"one explicit snapshot");
                    ShowWindowAsync(root,6);Thread.Sleep(200);
                    var hidden=region.Frame(CancellationToken.None);while(!hidden.IsCompleted){Application.DoEvents();Thread.Sleep(30);}
                    Assert(hidden.IsFaulted&&hidden.Exception.GetBaseException() is LookFailed,"refuse minimized window");
                }catch(Exception ex){Console.WriteLine(ex);Environment.ExitCode=1;}
                finally{if(!sample.HasExited)sample.CloseMainWindow();}
            }
            return;
        }
        if(args.Length>0&&args[0]=="region"){
            foreach(bool cancel in new[]{false,true}){
                using(var picker=new RegionPicker()){
                    picker.Opacity=0;
                    void Mouse(string method,MouseButtons button,int x,int y){
                        var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
                        typeof(RegionPicker).GetMethod(method,flags).Invoke(picker,new object[]{new MouseEventArgs(button,1,x,y,0)});
                    }
                    picker.Shown+=(sender,e)=>picker.BeginInvoke(new Action(()=>{
                        Mouse("OnMouseDown",MouseButtons.Left,400,300);
                        Mouse("OnMouseUp",MouseButtons.Left,402,301);
                        if(cancel)Mouse("OnMouseDown",MouseButtons.Right,10,10);
                        else{
                            Mouse("OnMouseDown",MouseButtons.Left,400,300);
                            Mouse("OnMouseMove",MouseButtons.Left,80,90);
                            Mouse("OnMouseUp",MouseButtons.Left,80,90);
                        }
                    }));
                    if(picker.ShowDialog()!=(cancel?DialogResult.Cancel:DialogResult.OK))throw new Exception("picker result");
                    if(cancel)continue;
                    var material=Reading.Region(picker.Crop(),true).GetAwaiter().GetResult();
                    using(var image=Image.FromStream(new MemoryStream(material.Jpeg))){
                        if(image.Size!=new Size(320,210)||material.TargetHint.Length==0)throw new Exception("crop mismatch");
                    }
                }
            }
            Console.WriteLine("PASS tiny drag, reverse drag, crop bounds, group prompt and cancel");
            return;
        }
        if(args.Length>0&&args[0]=="speed"){
            try{SpeedTest();}catch(Exception ex){Console.WriteLine(ex.Message+" "+ex.StackTrace);Environment.ExitCode=1;}return;
        }
        if(args.Length>0&&args[0]=="make-icon"){MakeIcon();return;}
        if(args.Length>0&&args[0]=="fonts"){
            using(var f=Pane.Face())using(var medium=Typefaces.Medium(10))using(var b=Pane.Face(10,true)){
                Assert(f.Name=="OPPOSans R"&&medium.Name=="OPPOSans M"&&b.Name=="OPPOSans B","GDI+ faces "+f.Name+", "+medium.Name+", "+b.Name);
                var t=new System.Windows.Media.Typeface(Typefaces.Document(),System.Windows.FontStyles.Normal,System.Windows.FontWeights.Normal,System.Windows.FontStretches.Normal);
                Assert(t.TryGetGlyphTypeface(out var glyph)&&glyph.FontUri.LocalPath.EndsWith("OPPOSans-R.ttf",StringComparison.OrdinalIgnoreCase),"WPF document "+glyph?.FontUri);
            }
            using(var d=new Desk(true)){
                d.Opacity=0;d.ShowInTaskbar=false;d.Show();Application.DoEvents();
                var answer=d.Controls.OfType<RichTextBox>().Single();
                answer.Text="讲解 OPPOSans 123";
                answer.Select(0,1);
                Assert(answer.SelectionFont?.Name=="OPPOSans R","RichEdit "+answer.SelectionFont?.Name);
                Assert(d.Controls.OfType<TextBox>().Single().Font.Name=="OPPOSans R","question text");
                Assert(d.Controls.OfType<SoftButton>().All(b=>b.Font.Name=="OPPOSans M"),"button text");
            }
            return;
        }
        if(args.Length>0&&args[0]=="panels"){
            try{PanelTest();}catch(Exception ex){Console.WriteLine(ex);Environment.ExitCode=1;}return;
        }
        if(args.Length>0&&args[0]=="badge-demo"){
            try{
                var levels=PcmOutput.Envelope(File.ReadAllBytes(tmp+"voice-style0.wav"));
                Directory.CreateDirectory(tmp+"badge-motion");
                using(var badge=new Badge()){
                    badge.Prepare("正在听","本机收音",()=>0);
                    using(var screen=new Bitmap(badge.Width,badge.Height))
                    using(var frame=new Bitmap(badge.Width+48,badge.Height+48))
                    using(var g=Graphics.FromImage(frame)){
                        for(int i=0;i<levels.Length;i++){
                            badge.Frame(levels[i]);
                            badge.DrawToBitmap(screen,new Rectangle(Point.Empty,screen.Size));
                            g.Clear(Night.Hex(0x111119));
                            using(var mask=Night.Round(new Rectangle(24,24,badge.Width,badge.Height),badge.Height/2f)){
                                g.SetClip(mask);g.DrawImageUnscaled(screen,24,24);g.ResetClip();
                            }
                            frame.Save(tmp+"badge-motion/"+i.ToString("D3")+".png");
                        }
                        Console.WriteLine("Rendered "+levels.Length+" audio frames");
                    }
                }
            }catch(Exception ex){Console.WriteLine(ex);Environment.ExitCode=1;}
            return;
        }
        if(args.Length>0&&args[0]=="wave-demo"){
            var levels=PcmOutput.Envelope(File.ReadAllBytes(tmp+"voice-style0.wav"));
            Directory.CreateDirectory(tmp+"meter");
            using(var d=new Desk(true)){
                d.Opacity=0;d.ShowInTaskbar=false;d.Show();d.ClientSize=new Size(570,780);
                var wave=d.Controls.OfType<Ribbon>().Single();
                var start=d.PointToScreen(Point.Empty);
                using(var bmp=new Bitmap(d.Width,d.Height)){
                    for(int i=0;i<levels.Length;i++){
                        wave.Frame("等待提问",levels[i],false,false);
                        if(i%2!=0)continue;
                        Application.DoEvents();
                        d.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));
                        using(var area=bmp.Clone(new Rectangle(start.X-d.Left,start.Y-d.Top,d.ClientSize.Width,d.ClientSize.Height),bmp.PixelFormat))
                            area.Save(tmp+"meter/"+(i/2).ToString("D3")+".png");
                    }
                }
            }
            return;
        }
        if(args.Length>0&&args[0]=="live-ui"){
            try{LiveUi();}catch(Exception ex){Console.WriteLine(ex);Environment.ExitCode=1;}return;
        }
        if(args.Length>0&&args[0]=="studio"){
            try{
            using(var d=new Desk(true)){
                d.Opacity=0;d.ShowInTaskbar=false;d.Show();Application.DoEvents();
                var wave=d.Controls.OfType<Ribbon>().Single();
                var sourceButtons=d.Controls.Cast<Control>().SelectMany(c=>c.Controls.OfType<SoftButton>()).ToArray();
                var select=sourceButtons.Single(b=>b.Text=="框选");
                var clear=sourceButtons.Single(b=>b.Text=="清空");
                Assert(!sourceButtons.Any(b=>b.Text=="文件")&&d.AllowDrop,"drag files without file button");
                foreach(var size in new[]{new Size(570,780),new Size(452,534),new Size(936,555),new Size(1150,720),new Size(490,660),new Size(1420,870)}){
                    d.ClientSize=size;
                    wave.Frame("等待提问",size.Width>900?85:-1,false,false);
                    Application.DoEvents();
                    using(var bmp=new Bitmap(d.Width,d.Height)){
                        d.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));
                        using(var area=bmp.Clone(new Rectangle(d.PointToScreen(Point.Empty).X-d.Left,d.PointToScreen(Point.Empty).Y-d.Top,d.ClientSize.Width,d.ClientSize.Height),bmp.PixelFormat))
                            area.Save(tmp+"desk-"+size.Width+".png");
                    }
                    var items=d.Controls.Cast<Control>().Where(c=>c.Visible).ToList();
                    foreach(var item in items){
                        if(!d.ClientRectangle.Contains(item.Bounds))throw new Exception("outside: "+item.Text+" "+item.Bounds);
                        if(items.Any(x=>x!=item&&x.Bounds.IntersectsWith(item.Bounds)))throw new Exception("OVERLAP: "+item.Text+" "+item.Bounds+" "+items.First(x=>x!=item&&x.Bounds.IntersectsWith(item.Bounds)).Text);
                    }
                    Assert(select.Right<=clear.Left&&clear.Right<=clear.Parent.ClientSize.Width,"source actions fit");
                    Console.WriteLine("OK "+size);
                }
                void SelectOption(string before,string next){
                    var b=d.Controls.OfType<SoftButton>().Single(x=>x.Text==before);
                    d.TestChoices=menu=>menu.Items.Cast<ToolStripItem>().Single(x=>x.Text.Contains(next)).PerformClick();
                    b.PerformClick();
                    Assert(b.Text==next,"quick select "+next);
                }
                SelectOption("温柔女声","成熟男声");SelectOption("自然对话","耐心讲解");SelectOption("1.0×","1.5×");
                SelectOption("成熟男声","清亮女声");SelectOption("清亮女声","温柔女声");
                Assert(d.Controls.OfType<SoftButton>().Any(x=>x.Text=="耐心讲解"),"style retained");
                Assert(d.Controls.OfType<SoftButton>().Any(x=>x.Text=="1.5×"),"speed retained");
            }
            }catch(Exception e){Console.WriteLine(e.GetType().Name+" "+e.Message+" "+e.StackTrace);Environment.ExitCode=1;}
            return;
        }
        if(args.Length>0&&args[0]=="structure"){
            try{StructureTest();}catch(Exception e){Console.WriteLine(e);Environment.ExitCode=1;}return;
        }
        if(args.Length>0&&args[0]=="structure-model"){
            try{Task.Run(()=>StructureModel()).GetAwaiter().GetResult();}catch(Exception e){Console.WriteLine(e);Environment.ExitCode=1;}return;
        }
        if(args.Length>0&&args[0]=="point-model"){
            try{Task.Run(()=>PointModelTest()).GetAwaiter().GetResult();}catch(Exception e){Console.WriteLine(e);Environment.ExitCode=1;}return;
        }
        if(args.Length>0&&args[0]=="point-preview"){
            try{PointPreviewTest();}catch(Exception e){Console.WriteLine(e);Environment.ExitCode=1;}return;
        }
        if(args.Length>0&&args[0]=="intonation"){
            using(var v=new ReaderVoice())
            using(var done=new AutoResetEvent(false))
            using(var file=new MemoryStream()){
                v.TestSink=b=>file.Write(b,44,b.Length-44);
                v.TestStreamDone=()=>done.Set();v.Start();
                var t=new VoiceChoice{speaker=103};
                v.Warm(t);
                foreach(int style in new[]{0,1,2,3}){
                    t.style=style;file.SetLength(0);
                    Assert(v.Queue("离中心越近，这个点的分量就越大。那把它们加起来呢？",t),"request style "+style);
                    Assert(done.WaitOne(60000)&&file.Length>48000&&v.QwenStatus=="READY","received style "+style);
                    var bytes=file.ToArray();int len=bytes.Length;
                    using(var writer=new BinaryWriter(File.Create(tmp+"voice-style"+style+".wav"))){
                        writer.Write(Encoding.ASCII.GetBytes("RIFF"));writer.Write(36+len);writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                        foreach(int val in new[]{16,65537,24000,48000,1048578})writer.Write(val);
                        writer.Write(Encoding.ASCII.GetBytes("data"));writer.Write(len);writer.Write(bytes);
                    }
                }
            }
            return;
        }
        if(args.Length>0&&args[0]=="qwen-all-voices"){
            try{QwenAllVoices();}catch(Exception e){Console.WriteLine(e);Environment.ExitCode=1;}return;
        }
        if(args.Length>0&&args[0]=="pcm-device"){
            try{
                var wave=File.ReadAllBytes(tmp+"fast-qwen-2.wav");
                // Silence only: verify the real audio device queue without disturbing the user.
                Array.Clear(wave,44,wave.Length-44);
                using(var pcm=new PcmOutput()){pcm.Queue(wave);pcm.Queue(wave);Thread.Sleep(150);
                    Assert(pcm.Level()==0,"device sees silent buffer");pcm.Stop();
                    Assert(pcm.Level()==-1,"stop clears meter");
                    var signal=new byte[44+1200*3];
                    for(int j=1244;j<2444;j+=2)signal[j+1]=36;
                    var levels=PcmOutput.Envelope(signal);
                    Assert(levels[0]==0&&levels[1]>60&&levels[2]==0,"wave follows loudness");}
                Console.WriteLine("OK native PCM device two buffers and immediate stop");
            }catch(Exception e){Console.WriteLine(e);Environment.ExitCode=1;}return;
        }
        if(args.Length>0&&args[0]=="fast-voice"){
            try{FastVoiceTest();}catch(Exception e){Console.WriteLine(e);Environment.ExitCode=1;}return;
        }
        if(args.Length>0&&args[0]=="qwen-voice"){
            try{QwenVoiceTest();}catch(Exception e){Console.WriteLine(e);Environment.ExitCode=1;}return;
        }
        if(args.Length>0&&args[0]=="voice"){
            try{ToneTest();}catch(Exception e){Console.WriteLine(e);Environment.ExitCode=1;}return;
        }
        if(args.Length>0&&args[0]=="math"){
            try{MathTest(args);}catch(Exception e){Console.WriteLine(e);Environment.ExitCode=1;}
            return;
        }
        if(args.Length>1&&args[0]=="explorer"){Task.Run(()=>ProbeExplorer(new IntPtr(int.Parse(args[1])))).GetAwaiter().GetResult();return;}
        if(args.Length>0&&args[0]=="context"){Task.Run(()=>ContextTest(args)).GetAwaiter().GetResult();return;}
        if(args.Length>0&&args[0]=="desk"){try{DeskTest();}catch(Exception e){Console.WriteLine(e.Message);Environment.ExitCode=1;}return;}
        if(args.Length>0){Task.Run(()=>Bench(int.Parse(args[0]))).GetAwaiter().GetResult();return;}
        using(var desk=new Desk(true)){
            desk.Opacity=0;desk.ShowInTaskbar=false;desk.Show();Application.DoEvents();
            using(var surface=new Bitmap(desk.Width,desk.Height)){desk.DrawToBitmap(surface,new Rectangle(0,0,desk.Width,desk.Height));surface.Save(tmp+"ui.png");}
        }
        try{CoachRules();Task.Run(()=>Run()).GetAwaiter().GetResult();
            var book=new UsageBook(Path.GetFullPath(tmp+"usage.jsonl"));
            using(var panel=new UsagePanel(book,false)){
                panel.Opacity=0;panel.ShowInTaskbar=false;panel.Show();Application.DoEvents();
                using(var b=new Bitmap(panel.Width,panel.Height)){panel.DrawToBitmap(b,new Rectangle(0,0,b.Width,b.Height));b.Save(tmp+"usage.png");}
                panel.Controls.OfType<Button>().Single(b=>b.Text=="逐次记录").PerformClick();
                Assert(panel.Controls.OfType<UsageGrid>().First().Items.Count==5,"usage detail");
                panel.Close();
            }
        }
        catch(Exception e){Console.WriteLine(e.GetType().Name+" "+e.HResult+" "+e.Message);Environment.ExitCode=1;}
    }
    static void CoachRules(){
        var legacy=ShortcutKeys.Defaults().Take(5).ToArray();
        legacy[0]=Keys.Alt|Keys.Control|Keys.G;
        legacy[2]=Keys.Alt|Keys.F;
        var migrated=ShortcutKeys.Read(legacy.Select(key=>(int)key).ToArray());
        Assert(migrated.Distinct().Count()==6&&migrated.Take(5).SequenceEqual(legacy),"legacy shortcut conflicts");
        var old=migrated.Take(5).Concat(new[]{Keys.F7,Keys.F8}).Select(k=>(int)k).ToArray();
        Assert(ShortcutKeys.Read(old).Last()==Keys.F8&&ShortcutKeys.Names.Length==6,"preserve custom practice shortcut");
        var setup=new Lesson("安装软件");
        Assert(!setup.Apply("【下一步】核对清理项，确认后可点击 Install。","").Contains("Install"),"no premature installation");
        var lesson=new Lesson("画个圆");
        lesson.Apply("【下一步】请新建文档，然后点文件。","");
        Assert(lesson.Current=="请新建文档。","one instruction");
        lesson.Apply("【答疑】从文件菜单找。","哪里？");
        Assert(lesson.Active&&lesson.Confirmed==0&&lesson.Count==1&&!lesson.Finished,"answer stays on same step");
        lesson.Apply("【调整】请新建文档。","");
        lesson.Apply("【下一步】请新建文档。","");
        Assert(lesson.Confirmed==0&&lesson.Adjusting,"correction and duplicate stay on current step");
        try{lesson.Apply("无效回复","");throw new Exception("unexpected parse");}catch(InvalidOperationException){}
        lesson.Apply("【下一步】点椭圆工具。","");
        Assert(lesson.Confirmed==1&&lesson.Context("").Contains("学生已确认"),"confirm only on valid response");
        lesson.Back();
        Assert(lesson.Count==1&&lesson.Confirmed==0&&lesson.Current.Contains("新建")&&lesson.Notes().Contains("哪里"),"undo retains journal");
        lesson.Apply("【完成】完成啦。","");
        Assert(lesson.Finished&&lesson.Confirmed==1,"end after explicit confirmation");
        lesson.Clear();
        Assert(lesson.Count==0&&!lesson.Notes().Contains("哪里"),"clear memory");
    }
    class LessonFake:HttpMessageHandler {
        internal int Calls;
        internal string Last;
        internal bool Fail;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken ct){
            Last=await req.Content.ReadAsStringAsync();Calls++;
            await Task.Delay(170,ct);
            if(Fail)return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
            string s=Last.Contains("仅答疑")?"【答疑】在右上方。":Last.Contains("重新框选，结合")?"【调整】请点击导出图片。":Last.Contains("待核对")?"【完成】图片导出成功。":"【下一步】点右上方的导出图片。";
            return new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("data: {\"choices\":[{\"delta\":{\"content\":\""+s+"\"}}]}\n\ndata: [DONE]\n\n",Encoding.UTF8,"text/event-stream")};
        }
    }
    class LessonMic:ILessonAudio {
        public int Level=>Hot?45:0;
        TaskCompletionSource<string> wait;
        internal bool Hot=>wait!=null;
        internal bool Commands,Overlap;
        long until;
        public bool Playing=>DateTime.UtcNow.Ticks<until;
        public void Speak(string words){Overlap|=Hot;until=DateTime.UtcNow.AddMilliseconds(240).Ticks;}
        public Task<string> Listen(bool commands){
            Overlap|=Playing||Hot;Commands=commands;
            wait=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            return wait.Task;
        }
        internal string Dictation="";
        public void Finish()=>Send(Dictation);
        public void Send(string words){var t=wait;wait=null;t.SetResult(words);}
        public void Cancel(){until=0;wait?.TrySetCanceled();wait=null;}
    }
    static void PracticeTest(bool real){
        void Until(Func<bool> ready,string title,int ms=10000){
            var watch=Stopwatch.StartNew();
            do{
                Application.DoEvents();Thread.Sleep(20);
                if(ready()){Assert(true,title);return;}
            }while(watch.ElapsedMilliseconds<ms);
            throw new Exception("timeout "+title+" "+Application.OpenForms.OfType<CoachBar>().FirstOrDefault()?.Status.Text);
        }
        void Shot(Form f,string name){
            using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,f.ClientRectangle);b.Save(tmp+name+".png");}
        }
        CoachRules();
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());var api=new LessonFake();
        var mic=new LessonMic();
        var profile=Config.Defaults()[real?0:4];
        if(!real)profile.Key="dummy-key";
        var goalKey=ShortcutKeys.Defaults()[ShortcutKeys.GoalIndex];
        Assert(goalKey==(Keys.Alt|Keys.F),"Alt+F default goal key");
        Assert(!ShortcutKeys.GlobalOrder.Contains(ShortcutKeys.GoalIndex),"goal is not a global launcher");
        using(var owner=new Form()){
            foreach(var key in new[]{goalKey,Keys.Control|Keys.Shift|Keys.F9}){
                using(var setup=new CoachGoal(true,"",mic,key)){
                    setup.Show();Application.DoEvents();
                    var button=setup.Controls.OfType<SoftButton>().Single(b=>b.Text.StartsWith("说出目标"));
                    Assert(!mic.Hot&&button.Text.Contains(ShortcutKeys.Format(key)),"click opens goal without recording: "+button.Text);
                    Assert(!ShortcutKeys.Bind(owner.Handle,451,key),"dialog holds shortcut");
                    if(key==goalKey)Shot(setup,"practice-goal");
                    void PressGoal()=>PostMessage(setup.Handle,0x0312,(IntPtr)306,IntPtr.Zero);
                    PressGoal();
                    Until(()=>mic.Hot&&!mic.Commands&&button.Text.StartsWith("结束收音"),"shortcut starts goal mic");
                    Until(()=>button.Pulse!=null&&button.Pulse.Energy>0,"wave follows microphone");
                    if(key==goalKey){for(int k=0;k<22;k++){Application.DoEvents();Thread.Sleep(23);}Shot(setup,"practice-listening");}
                    Assert(!setup.Controls.OfType<Switch>().Any(),"no hands-free switch");
                    mic.Dictation="教我创建球体";
                    PressGoal();
                    Until(()=>!mic.Hot&&setup.Goal==mic.Dictation&&button.Text.StartsWith("说出目标"),"second press returns editable transcript");
                    Assert(setup.Visible&&setup.DialogResult!=DialogResult.OK,"no auto-submit");
                    button.PerformClick();
                    Assert(mic.Hot,"mouse dictation");
                    setup.Close();Application.DoEvents();
                    Assert(!mic.Hot&&ShortcutKeys.Bind(owner.Handle,451,key),"closing releases hotkey and mic");
                }
                using(var conflict=new CoachGoal(false,"",mic,key)){
                    conflict.Show();Application.DoEvents();
                    var manual=conflict.Controls.OfType<SoftButton>().Single(b=>b.Text=="说出目标");
                    manual.PerformClick();
                    Assert(mic.Hot&&manual.Text=="结束收音","occupied: manual dictation still works");
                    conflict.Close();Application.DoEvents();
                }
                ShortcutKeys.UnregisterHotKey(owner.Handle,451);
            }
        }
        using(var sample=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"coach-target"){UseShellExecute=false,CreateNoWindow=true}))
        try{
            Until(()=>{sample.Refresh();return sample.MainWindowHandle!=IntPtr.Zero;},"sample open");
            var root=sample.MainWindowHandle;
            Reading.SetForegroundWindow(root);
            Until(()=>Reading.ActiveTarget()==root,"sample visible");
            Assert(Reading.ClientArea(root,out var area),"visible area");
            using(var http=new HttpClient(api))
            using(var engine=real?new Engine():new Engine(http))
            using(var session=new CoachSession(new LessonRegion(area),"教我导出图片",profile,engine,mic)){
                var task=session.Run();
                var bar=Application.OpenForms.OfType<CoachBar>().Single();
                var lesson=session.Lesson;
                Until(()=>lesson.Active&&bar.Next.Enabled,"first step",55000);
                Console.WriteLine(bar.Info.Text);
                Shot(bar,"practice-bar");
                bar.Fold(true);Assert(bar.IsFolded,"fold");bar.Fold(false);
                string ImagePart(){
                    var m=System.Text.RegularExpressions.Regex.Match(api.Last,@"base64,([a-zA-Z0-9+/=]+)");
                    using(var stream=new MemoryStream(Convert.FromBase64String(m.Groups[1].Value)))
                    using(var b=Image.FromStream(stream))Assert(b.Size==area.Size,"only selected rectangle");
                    return m.Groups[1].Value;
                }
                var first=real?"":ImagePart();
                bar.Replay.PerformClick();
                Thread.Sleep(500);Application.DoEvents();
                Assert(!mic.Hot&&(real||api.Calls==1),"no ambient mic or polling");
                session.Interrupt();
                Until(()=>mic.Hot&&!mic.Commands,"explicit question");
                mic.Send("在哪里找？");
                Until(()=>bar.Next.Enabled,"answer",30000);
                Assert(lesson.Notes().Contains("在哪里找")&&lesson.Count==1&&lesson.Confirmed==0&&(real||!api.Last.Contains("data:image")),"question without capture or advance");
                if(!real){
                    bar.Next.PerformClick();Until(()=>bar.Visible&&!bar.Next.Enabled,"request running");bar.Pause.PerformClick();
                    Until(()=>bar.Pause.Text=="继续"&&bar.Visible,"pause cancels request");
                    Assert(lesson.Confirmed==0,"pause keeps pending step");
                    bar.Pause.PerformClick();
                    api.Fail=true;bar.Next.PerformClick();
                    Until(()=>bar.Next.Enabled&&bar.Status.Text.Contains("未推进"),"failure exposes retry");
                    Assert(lesson.Confirmed==0,"network failure keeps progress");
                    api.Fail=false;
                    bar.Look.PerformClick();
                    Until(()=>Application.OpenForms.OfType<RegionPicker>().Any(),"reselect opens picker");
                    Application.OpenForms.OfType<RegionPicker>().Single().Close();
                    Until(()=>bar.Visible&&bar.Next.Enabled,"cancel reselect");
                }
                var point=new Point(area.Left+660,area.Top+46);
                Until(()=>Reading.RootAt(point)==root,"only operate synthetic target",1500);
                PostMessage(WindowFromPoint(point),245,IntPtr.Zero,IntPtr.Zero);
                Thread.Sleep(300);
                int calls=api.Calls;
                bar.Next.PerformClick();bar.Next.PerformClick();
                Until(()=>bar.Next.Enabled&&bar.Visible,"verify updated image",45000);
                Console.WriteLine(lesson.Notes());
                if(!real)Assert(api.Calls==calls+1&&first!=ImagePart()&&api.Last.Contains("待核对"),"one fresh jpeg and previous step on double-click");
                Assert(lesson.Finished&&lesson.Confirmed==1,"confirmed success");
                using(var notes=new LessonNotes(lesson.Notes())){notes.Show();Application.DoEvents();Shot(notes,"practice-notes");notes.Close();}
                Assert(!mic.Overlap,"mic never overlaps");
                bar.End.PerformClick();
                Until(()=>task.IsCompleted&&!mic.Hot&&lesson.Count==0,"clean exit");
            }
        }finally{if(!sample.HasExited)sample.CloseMainWindow();}
    }
    static void StructureTest(){
        var c=new Config();
        var serializer=new System.Web.Script.Serialization.JavaScriptSerializer();
        var m=new Material{Text="Houdini Attribute Wrangle",Scope="test"};
        string standard=Engine.Body(c.Active,m,"这个是什么？","");
        Assert(Engine.Body(c.Active,m,"这个是什么？","",new ExplanationChoice())==standard,"automatic prompt unchanged");
        var preset=new ExplanationChoice{mode=1};
        var saved=serializer.Deserialize<Config.Saved>(serializer.Serialize(new Config.Saved{explanation=preset}));
        Assert(saved.explanation.mode==1&&saved.explanation.Instruction.Contains("只讲两点"),"preset survives settings serialization");
        Assert((serializer.Deserialize<Config.Saved>("{}").explanation??new ExplanationChoice()).mode==0,"legacy settings use auto");
        var request=Engine.Body(c.Active,m,"这个是什么？","",saved.explanation);
        Assert(request.Contains("只讲两点")&&!request.Contains("用具体小例子解释"),"concise preset replaces conflicting instructions");
        using(var desk=new Desk(true)){
            desk.Opacity=0;desk.ShowInTaskbar=false;desk.Show();Application.DoEvents();
            Assert(desk.Controls.OfType<Button>().Any(b=>b.Text=="结构：自动"),"main panel structure button");
            using(var bitmap=new Bitmap(desk.Width,desk.Height)){desk.DrawToBitmap(bitmap,new Rectangle(0,0,desk.Width,desk.Height));bitmap.Save(tmp+"structure-desk.png");}
            desk.Close();
        }
        using(var panel=new StructurePanel(preset)){
            panel.Opacity=0;panel.ShowInTaskbar=false;panel.Show();Application.DoEvents();
            Assert(panel.Modes.SelectedIndex==1&&panel.Modes.Items.Count==5,"preset dialog loaded");
            using(var bitmap=new Bitmap(panel.Width,panel.Height)){panel.DrawToBitmap(bitmap,new Rectangle(0,0,panel.Width,panel.Height));bitmap.Save(tmp+"structure-panel.png");}
            Assert(panel.Custom.Visible&&panel.Custom.Enabled&&panel.Custom.Text.Contains("只讲两点"),"built-in prompt editable");
            panel.NameEdit.Text="我的简洁讲解";
            panel.Custom.Text="先说用途，再用一句大白话讲原理。";
            panel.Modes.SelectedIndex=2;
            Assert(panel.Custom.Text.Contains("为什么有效"),"individual prompt loaded");
            panel.Modes.SelectedIndex=1;
            Assert(panel.NameEdit.Text=="我的简洁讲解"&&panel.Custom.Text=="先说用途，再用一句大白话讲原理。","edits kept when switching");
            panel.AddPreset.PerformClick();Application.DoEvents();
            Assert(panel.Modes.Items.Count==6,"new preset added");
            panel.NameEdit.Text="公式讲解";
            panel.Custom.Text="说出每个变量的含义，不推导。";
            panel.Modes.SelectedIndex=1;
            Assert(panel.Custom.Visible&&panel.Custom.Enabled,"custom editable");
            panel.Apply.PerformClick();Application.DoEvents();
            Assert(panel.Result.mode==1&&panel.Result.Instruction==panel.Custom.Text,"apply custom selection");
            Assert(Engine.Body(c.Active,m,"q","",panel.Result).Contains(panel.Custom.Text),"custom in request");
            var restored=serializer.Deserialize<ExplanationChoice>(serializer.Serialize(panel.Result)).Normalized();
            Assert(restored.presets.Length==6&&restored.presets[5].name=="公式讲解"&&restored.presets[5].prompt.Contains("不推导")&&restored.Name=="我的简洁讲解","all edits persist independently");
            panel.Close();
        }
    }
    static async Task StructureModel(){
        using(var e=new Engine())using(var ct=new CancellationTokenSource(TimeSpan.FromSeconds(100))){
            var p=Config.Defaults()[0];var m=new Material{Scope="Houdini SOP",Text="Attribute Wrangle"};
            string result="";
            await e.Ask(p,m,"我指的这个是什么意思？","",x=>result+=x,ct.Token,new ExplanationChoice{mode=1});
            Console.WriteLine("4B concise: "+result);
            Assert(result.Length>10&&result.Length<300&&result.Contains("节点"),"real local model concise answer");
        }
    }
    static async Task PointModelTest(){
        using(var e=new Engine())using(var ct=new CancellationTokenSource(TimeSpan.FromSeconds(100)))
        using(var b=new Bitmap(800,448))using(var g=Graphics.FromImage(b))using(var font=new Font("Arial",24)){
            g.Clear(Color.White);g.DrawString("Alpha = 42",font,Brushes.Black,185,130);g.DrawString("Beta = 17",font,Brushes.Black,185,265);
            var p=Config.Defaults()[0];await e.Warm(p,ct.Token);
            foreach(var trial in new[]{(new Point(260,151),"42"),(new Point(260,286),"17")}){
                var m=PointFrame.Create(b,trial.Item1).Attach(new Material{Scope="合成参数面板"},true);
                string answer="";await e.Ask(p,m,"我鼠标指向的参数数值是多少？只说数值。","",s=>answer+=s,ct.Token);
                Console.WriteLine("Point "+trial.Item1+": "+answer);Assert(answer.Contains(trial.Item2),"correct target "+trial.Item2);
            }
        }
    }
    static void PointPreviewTest(){
        PointFrame frame;
        using(var b=new Bitmap(800,448))using(var g=Graphics.FromImage(b))using(var font=new Font("Arial",22)){
            g.Clear(Color.White);
            g.DrawString("Width 5; Height 12",font,Brushes.Black,120,130);
            g.DrawString("Target: Alpha = 42",font,Brushes.Black,180,218);
            frame=PointFrame.Create(b,new Point(365,236));
            using(var raw=new Bitmap(new MemoryStream(frame.Clean)))using(var marked=new Bitmap(new MemoryStream(frame.Located))){
                Assert(marked.Width==828&&marked.Height==476,"border dimensions");
                bool same=true;
                for(int y=0;y<b.Height&&same;y++)for(int x=0;x<b.Width;x++){
                    if(raw.GetPixel(x,y).ToArgb()!=marked.GetPixel(x+14,y+14).ToArgb()){same=false;break;}
                }
                Assert(same,"every screenshot pixel unchanged");
                Assert(marked.GetPixel(379,5).R>180&&marked.GetPixel(379,5).G<100,"aligned outer marker");
                marked.Save(tmp+"point-guides.png");
            }
        }
        Material m=frame.Attach(new Material{Scope="synthetic point test"},true);
        var req=Engine.Body(Config.Defaults()[0],m,"这个是什么意思？","");
        Assert(req.Contains("data:image/png;base64")&&req.Contains("x=365, y=236")&&req.Contains("x=379, y=250")&&req.Contains(Convert.ToBase64String(m.FocusImage)),"model receives clean-interior PNG, focused crop and exact location");
        using(var desk=new Desk(true)){
            desk.Opacity=0;desk.ShowInTaskbar=false;desk.Show();Application.DoEvents();
            desk.SetTarget(m);
            var picture=desk.Controls.OfType<Panel>().SelectMany(p=>p.Controls.OfType<PictureBox>()).Single();
            Assert(picture.Cursor==Cursors.Hand,"thumbnail clickable");
            typeof(Control).GetMethod("OnClick",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(picture,new object[]{EventArgs.Empty});
            Application.DoEvents();
            var viewer=desk.OwnedForms.OfType<ImagePreview>().Single();
            viewer.Opacity=0;viewer.ShowInTaskbar=false;viewer.Zoom(2);
            Assert(viewer.ZoomFactor==2,"200 percent zoom");
            viewer.Fit();
            using(var canvas=new Bitmap(viewer.Width,viewer.Height)){viewer.DrawToBitmap(canvas,new Rectangle(0,0,viewer.Width,viewer.Height));canvas.Save(tmp+"point-preview-window.png");}
            viewer.Close();desk.Close();
        }
    }
    [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    static extern uint PrivateExtractIcons(string path,int index,int width,int height,out IntPtr icon,out uint id,uint count,uint flags);
    [System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr icon);
    // Build the executable's multi-resolution icon from the same geometry as the header.
    static void MakeIcon(){
        int[] sizes={16,20,24,32,40,48,64,96,128,256};
        var entries=sizes.Select(n=>{
            using(var bmp=Brand.Tile(n))
            using(var data=new MemoryStream())
            using(var writer=new BinaryWriter(data)){
                bmp.Save(tmp+"mark-"+n+".png",ImageFormat.Png);
                if(n==256)bmp.Save(data,ImageFormat.Png);
                else{
                    int mask=(n+31)/32*4;
                    writer.Write(40);writer.Write(n);writer.Write(2*n);
                    writer.Write((ushort)1);writer.Write((ushort)32);
                    writer.Write(0);writer.Write(n*n*4);writer.Write(new byte[16]);
                    for(int y=n-1;y>=0;y--)for(int x=0;x<n;x++)writer.Write(bmp.GetPixel(x,y).ToArgb());
                    for(int y=n-1;y>=0;y--){
                        var row=new byte[mask];
                        for(int x=0;x<n;x++)if(bmp.GetPixel(x,y).A==0)row[x/8]|=(byte)(128>>(x%8));
                        writer.Write(row);
                    }
                }
                return data.ToArray();
            }
        }).ToArray();
        using(var buf=new MemoryStream())
        using(var ico=new BinaryWriter(buf)){
            ico.Write((ushort)0);ico.Write((ushort)1);ico.Write((ushort)entries.Length);
            int offset=6+entries.Length*16;
            for(int i=0;i<sizes.Length;i++){
                ico.Write((byte)sizes[i]);ico.Write((byte)sizes[i]);ico.Write((ushort)0);
                ico.Write((ushort)1);ico.Write((ushort)32);
                ico.Write(entries[i].Length);ico.Write(offset);offset+=entries[i].Length;
            }
            foreach(var image in entries)ico.Write(image);
            var bytes=buf.ToArray();
            string icoPath=tmp+"test-mark.ico";File.WriteAllBytes(icoPath,bytes);
            foreach(int n in sizes){
                Assert(PrivateExtractIcons(icoPath,0,n,n,out var handle,out _,1,0)==1&&handle!=IntPtr.Zero,"load icon "+n);
                try{
                    using(var icon=Icon.FromHandle(handle))using(var tile=icon.ToBitmap())
                        Assert(icon.Width==n&&icon.Height==n&&tile.GetPixel(n/2,n/2).R>180&&tile.GetPixel(n/2,n/2).B<125,"wave icon "+n);
                }finally{DestroyIcon(handle);}
            }
            File.WriteAllBytes(Path.Combine(ProjectPaths.Root,"src","desktop","PointTutor.ico"),bytes);
        }
    }
    // Exercise the live window compositor, including resizes and the WPF child.
    // DrawToBitmap doesn't follow WM_PAINT's normal buffer reuse.
    static void LiveUi(){
        using(var d=new Desk(true)){
            d.ShowInTaskbar=false;d.TopMost=true;d.Show();
            var wave=d.Controls.OfType<Ribbon>().Single();
            var answer=d.Controls.OfType<RichTextBox>().Single();
            var buttons=d.Controls.OfType<SoftButton>().ToArray();
            d.SetTarget(new Material{Scope="WPS · 鼠标附近",PreviewImage=File.ReadAllBytes(tmp+"sample.jpg")});
            var fields=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            var cfg=(Config)typeof(Desk).GetField("cfg",fields).GetValue(d);
            cfg.Selected=4;
            ((Label)typeof(Desk).GetField("notice",fields).GetValue(d)).Text="云端处理  ·  局部图文和问题（可能计费） · 录音本地";
            ((Label)typeof(Desk).GetField("delay",fields).GetValue(d)).Text="首字 509 ms  ·  提交朗读 725 ms";
            buttons.Single(x=>x.Text=="1.0×").Text="1.5×";
            buttons.Single(x=>x.Text=="结构：自动").Text="结构：定义与作用";
            d.Controls.OfType<TextBox>().Single().Text="这是什么意思？";
            answer.Text="这是描述波面高度随时间和空间变化的波动方程。"+Environment.NewLine+@"\[\partial_{tt}^2 h = c\Delta h,\]"+"它用来描述波面高度的变化，模拟水面波动的传播。";
            foreach(int width in new[]{570,952,452,624}){
                d.ClientSize=new Size(width,width==452?534:780);var rect=Screen.FromControl(d).WorkingArea;d.Location=new Point(rect.X+(rect.Width-d.Width)/2,rect.Y+(rect.Height-d.Height)/2);
                for(int i=0;i<14;i++){
                    wave.Frame("可继续追问",-1,false,false);
                    if(i<10){
                        buttons[i%buttons.Length].Focus();
                        d.ClientSize=new Size(width+9-i,d.ClientSize.Height);
                        d.Invalidate(true);
                    }
                    Application.DoEvents();Thread.Sleep(18);
                }
                Application.DoEvents();
                var origin=d.PointToScreen(Point.Empty);
                Assert(WindowFromPoint(new Point(origin.X+20,origin.Y+20))!=IntPtr.Zero&&GetAncestor(WindowFromPoint(new Point(origin.X+20,origin.Y+20)),2)==d.Handle,"visible test form");
                using(var bmp=new Bitmap(d.ClientSize.Width,d.ClientSize.Height)){
                    using(var g=Graphics.FromImage(bmp))g.CopyFromScreen(origin,Point.Empty,bmp.Size);
                    bmp.Save(tmp+"live-"+width+".png");
                    // Check all four corners of each rounded button after actual
                    // composited paints. A reused buffer used to leave colored blocks here.
                    var tile=d.Controls.OfType<Tile>().Single();
                    foreach(var b in buttons.Cast<Control>().Concat(tile.Controls.OfType<SoftButton>()).Concat(d.Controls.OfType<Switch>())){
                        if(!b.Visible||b.Text=="发送")continue;
                        var br=d.RectangleToClient(b.RectangleToScreen(b.ClientRectangle));
                        using(var backdrop=new Bitmap(b.Width,b.Height))
                        using(var g=Graphics.FromImage(backdrop)){
                            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                            Hardware.Under(g,b);
                            foreach(var x in new[]{1,b.Width-2})foreach(var y in new[]{1,b.Height-2}){
                                var actual=bmp.GetPixel(br.Left+x,br.Top+y);var expected=backdrop.GetPixel(x,y);
                                if(Math.Abs(actual.R-expected.R)+Math.Abs(actual.G-expected.G)+Math.Abs(actual.B-expected.B)>12)
                                    throw new Exception(b.Text+" background "+x+","+y+" "+actual+" vs "+expected);
                            }
                        }
                    }
                    Console.WriteLine("OK real button edges "+width);
                }
            }
            d.Close();
        }
    }
    static void SpeedTest(){
        var cfg=new Config();
        Assert(!cfg.Hover,"hover off by default");
        using(var settings=new Settings(cfg.Active)){
            settings.Opacity=0;settings.ShowInTaskbar=false;settings.Show();Application.DoEvents();
            Assert(!settings.HoverEnabled,"no implicit capture");
            using(var surface=new Bitmap(settings.Width,settings.Height)){
                settings.DrawToBitmap(surface,new Rectangle(Point.Empty,surface.Size));surface.Save(tmp+"speed-settings.png");
            }
        }
        var p=cfg.Active;
        var m=new Material{Scope="same target",Jpeg=Card(),FocusImage=new byte[]{1,2,3}};
        string prefix=m.ImagePrefix();
        var json=new System.Web.Script.Serialization.JavaScriptSerializer();
        string read=Engine.Body(p,m,"它的值？","上一轮");
        Assert(json.DeserializeObject(read)!=null&&read.Contains("cache_prompt")&&object.ReferenceEquals(prefix,m.ImagePrefix()),"valid payload, stable prefix and local cache flag");
        Assert(!Engine.Body(p,m,"讲简单一点。","上一轮").Contains("image_url")&&Engine.Body(p,m,"上方数字？","上一轮").Contains("image_url"),"only pure paraphrases omit images");
        Assert(!Engine.Body(cfg.List[4],m,"问题","").Contains("cache_prompt"),"no local options sent to API");
        using(var b=new Bitmap(800,448)){
            var sample=new HoverSample{CursorAt=new Point(3,4),Area=new Rectangle(0,0,800,448),Window=(IntPtr)1};
            Assert(sample.Check(b,true)&&sample.Matches((IntPtr)1,sample.Area,sample.CursorAt,b),"hover cache identical frame");
            Assert(!sample.Matches((IntPtr)2,sample.Area,sample.CursorAt,b)&&!sample.Matches((IntPtr)1,sample.Area,Point.Empty,b),"different window or position invalidates");
            b.SetPixel(799,447,Color.AliceBlue);
            Assert(!sample.Matches((IntPtr)1,sample.Area,sample.CursorAt,b),"one pixel invalidates");
            sample.Created-=Stopwatch.Frequency*5;Assert(sample.Expired,"expires");
        }
        string first="它算的是周围的点有多密。",eq=@"\[\rho_j=\sum_k K_j(x_k)\]";
        var phrases=new Phrases(false,true);
        string audible="";phrases.Push(first,s=>audible+=MathText.Speak(s,true));
        Assert(audible==first&&MathText.DisplayOrder(first+"\n"+eq+"\n后文").StartsWith(eq),"early speech with equation shown first");
        using(var model=new Engine())
        using(var limit=new CancellationTokenSource(TimeSpan.FromSeconds(65)))
        using(var worker=new ReaderVoice())
        using(var ready=new AutoResetEvent(false)){
            var tone=new VoiceChoice{speaker=103,speed=150};
            int bytes=0,parts=0;
            long firstPacket=-1;var sw=Stopwatch.StartNew();
            worker.TestSink=wave=>{if(parts++==0)firstPacket=sw.ElapsedMilliseconds;bytes+=wave.Length-44;};
            worker.TestStreamDone=()=>ready.Set();
            worker.Start();worker.Warm(tone);
            model.Warm(p,limit.Token).GetAwaiter().GetResult();
            Assert(SpinWait.SpinUntil(()=>worker.QwenStatus=="READY",50000),"both local models resident");
            var card=new Material{Scope="练习",Jpeg=Card()};
            string prev="";
            for(int i=0;i<3;i++){
                var parser=new Phrases(false,true);
                string full="";long ttft=-1,queued=-1;parts=bytes=0;firstPacket=-1;
                worker.Stop();worker.BeginAnswer(tone);
                void Speak(string sentence){
                    string t=MathText.Speak(sentence,true);
                    if(t.Length==0)return;
                    if(queued<0)queued=sw.ElapsedMilliseconds;
                    worker.Queue(t,tone);
                }
                sw.Restart();
                model.Ask(p,card,"红箭头指向的宽度是多少？只用一句话。",prev,chunk=>{
                    if(ttft<0)ttft=sw.ElapsedMilliseconds;
                    full+=chunk;parser.Push(chunk,Speak);
                },limit.Token).GetAwaiter().GetResult();
                parser.Push("",Speak,true);worker.Seal(full);
                Assert(SpinWait.SpinUntil(()=>worker.HasReplay,26000),"complete answer cached");
                Assert(worker.QwenStatus=="READY"&&bytes>0&&firstPacket>=0&&(full.Contains("5")||full.Contains("五")),"local voice answer "+full);
                Console.WriteLine("ttft="+ttft+" submitted="+queued+" first audio="+firstPacket+" cached tokens="+model.LastCachedTokens);
                prev="上次讲解："+full;
                worker.Stop();
                int size=bytes;bytes=0;parts=0;sw.Restart();
                Assert(worker.Replay(full,tone)&&bytes==size&&parts==1,"same PCM replay in "+sw.Elapsed.TotalMilliseconds.ToString("F2")+"ms");
                Assert(!worker.Replay(full+"改",tone)&&!worker.Replay(full,new VoiceChoice{speed=200}),"cache key guards");
                worker.Forget();Assert(!worker.Replay(full,tone),"clear removes audio");
            }
            worker.BeginAnswer(tone);worker.Queue("这句被打断了，不应该保存。",tone);worker.Stop();
            Assert(!worker.HasReplay,"no partial cache");
        }
    }
    static void FastVoiceTest(){
        using(var worker=new ReaderVoice())
        using(var signal=new AutoResetEvent(false)){
            byte[] audio=null;worker.TestSink=b=>{audio=b;signal.Set();};worker.Start();
            Assert(SpinWait.SpinUntil(()=>worker.Ready,25000),"Qwen READY");
            var p=new Phrases(true);string first=null;
            p.Push("这个节点可以帮助你调整模型的形状，",x=>first=x);
            Assert(first!=null&&first.EndsWith("，"),"first complete clause queued before end of answer");
            var voice=new VoiceChoice{speaker=103,speed=100};
            var sw=Stopwatch.StartNew();Assert(worker.Queue(first,voice),"first clause queue");
            Assert(signal.WaitOne(10000)&&audio.Length>20000&&Encoding.ASCII.GetString(audio,0,4)=="RIFF","first audio");
            Console.WriteLine("Qwen warm first-clause ms: "+sw.ElapsedMilliseconds+", duration "+((audio.Length-44)/48000.0).ToString("0.00")+" s");
            worker.Stop();
            var natural=new Phrases(false);string q=null;
            natural.Push("这个节点可以帮助你调整模型的形状，",x=>q=x);
            Assert(q!=null,"streaming natural mode starts with a complete early clause");
        }
    }
    static void QwenAllVoices(){
        using(var worker=new ReaderVoice())
        using(var done=new AutoResetEvent(false)){
            long bytes=0;int chunks=0;worker.TestSink=b=>{bytes+=b.Length-44;chunks++;};worker.TestStreamDone=()=>done.Set();worker.Start();
            Assert(SpinWait.SpinUntil(()=>worker.Ready,25000),"Qwen ready");
            worker.Warm(new VoiceChoice{speaker=103});
            Assert(SpinWait.SpinUntil(()=>worker.QwenStatus=="READY"||worker.QwenStatus=="FALLBACK",250000)&&worker.QwenStatus=="READY","Qwen ready");
            foreach(var p in TonePanel.QwenPicks){
                bytes=0;chunks=0;Assert(worker.Queue("你好，欢迎开始学习。",new VoiceChoice{speaker=p.id,speed=100}),p.name);
                Assert(done.WaitOne(30000)&&bytes>5000&&chunks>1&&worker.QwenStatus=="READY","actual voice "+p.id);
            }
            bytes=0;chunks=0;
            Assert(worker.Queue("我们今天来学习一个简单的数学公式，看看它的每一个部分是什么意思。",new VoiceChoice{speaker=103,speed=500}),"5x request");
            Assert(done.WaitOne(30000)&&bytes>1000&&worker.QwenStatus=="READY","5x audio");
            Console.WriteLine("5x duration "+(bytes/48000.0).ToString("0.00")+"s");
        }
    }
    static void QwenVoiceTest(){
        using(var worker=new ReaderVoice())
        using(var signal=new AutoResetEvent(false)){
            long firstMs=-1,totalBytes=0;int chunks=0;var timer=Stopwatch.StartNew();
            worker.TestSink=b=>{if(chunks++==0)firstMs=timer.ElapsedMilliseconds;totalBytes+=b.Length-44;};
            worker.TestStreamDone=()=>signal.Set();
            worker.Start();
            Assert(SpinWait.SpinUntil(()=>worker.Ready,25000),"Qwen ready");
            var tone=new VoiceChoice{speaker=103,speed=100};
            var sw=Stopwatch.StartNew();worker.Warm(tone);
            Assert(SpinWait.SpinUntil(()=>worker.QwenStatus=="READY"||worker.QwenStatus=="FALLBACK",250000),"Qwen warm completed");
            Assert(worker.QwenStatus=="READY","Qwen GPU ready");
            Console.WriteLine("Qwen cold load ms: "+sw.ElapsedMilliseconds);
            foreach(var sentence in new[]{"你看，导数就是用来描述变化有多快的。","比如水流速度越大，粒子的位置每秒变化就越多。"}){
                chunks=0;firstMs=-1;totalBytes=0;timer.Restart();Assert(worker.Queue(sentence,tone),"queue Qwen sentence");
                Assert(signal.WaitOne(120000)&&chunks>1&&totalBytes>20000&&firstMs>=0,"multi-chunk streaming PCM");
                Assert(worker.QwenStatus=="READY","no fallback");
                Console.WriteLine("Qwen FIRST_AUDIO_MS "+firstMs+", total_ms "+timer.ElapsedMilliseconds+", chunks "+chunks+", duration "+(totalBytes/48000.0).ToString("0.00")+" s");
            }
            using(var started=new AutoResetEvent(false)){
                worker.TestSink=b=>started.Set();
                Assert(worker.Queue("这是第一段较长讲解，我们现在开始讨论这个示例，接下来的内容将被及时停止而不应该继续播放。",tone),"queue interrupt");
                Assert(started.WaitOne(10000),"first interrupt chunk received");
                worker.Stop();
                // New request must use the resident model, not reload it.
                chunks=0;firstMs=-1;totalBytes=0;timer.Restart();
                worker.TestSink=b=>{if(chunks++==0)firstMs=timer.ElapsedMilliseconds;totalBytes+=b.Length-44;};
                Assert(worker.Queue("我们继续讲解。",tone),"queue after cancel");
                Assert(signal.WaitOne(10000)&&chunks>1&&firstMs>=0&&firstMs<3000&&worker.QwenStatus=="READY","cancel keeps streaming model hot");
                Console.WriteLine("Qwen after cancel FIRST_AUDIO_MS "+firstMs);
            }
            worker.Stop();
        }
    }
    static void PanelTest(){
        void Shot(Control c,string name){
            // A temporary menu can close on focus loss while pumping unrelated messages.
            if(!(c is ListSurface))Application.DoEvents();
            using(var image=new Bitmap(c.Width,c.Height)){
                c.DrawToBitmap(image,new Rectangle(Point.Empty,c.Size));
                image.Save(tmp+name+".png");
            }
        }
        void OpenSheet(Sheet sheet){
            sheet.ShowInTaskbar=false;sheet.Opacity=0;sheet.Show();Application.DoEvents();
            Assert(!sheet.Region.IsVisible(0,0)&&sheet.Region.IsVisible(sheet.Width/2,10),"clipped corners "+sheet.Text);
            foreach(Control c in sheet.Controls)
                if(c.Visible&&sheet.Controls.Cast<Control>().Any(other=>other!=c&&other.Visible&&c.Bounds.IntersectsWith(other.Bounds)))
                    throw new Exception("overlap "+c.Text);
        }
        using(var editor=new ShortcutEditor(ShortcutKeys.Defaults())){
            OpenSheet(editor);
            Shot(editor,"shortcuts");
            var region=editor.Controls.OfType<SoftButton>().Single(b=>b.AccessibleName=="框选提问");
            void Press(Keys keys){
                var msg=Message.Create(region.Handle,0x100,(IntPtr)(int)(keys&Keys.KeyCode),IntPtr.Zero);
                var method=typeof(ShortcutEditor).GetMethod("ProcessCmdKey",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
                method.Invoke(editor,new object[]{msg,keys});
            }
            region.PerformClick();
            Press(Keys.Control|Keys.Alt|Keys.A);
            Assert(editor.Result[4]==ShortcutKeys.Defaults()[4],"duplicate blocked");
            var key=Keys.Control|Keys.Shift|Keys.F8;
            Assert(ShortcutKeys.Bind(editor.Handle,901,key),"simulate occupied key");
            Press(key);
            Assert(editor.Result[4]==ShortcutKeys.Defaults()[4],"occupied blocked");
            ShortcutKeys.UnregisterHotKey(editor.Handle,901);
            Press(key);
            Assert(editor.Result[4]==key,"record Ctrl+Shift+F8");
            var saved=new Config.Saved{shortcuts=editor.Result.Select(k=>(int)k).ToArray()};
            var json=new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(saved);
            Assert(Config.Restore(json).Shortcuts.SequenceEqual(editor.Result),"restore shortcut settings");
            editor.Controls.OfType<SoftButton>().Single(b=>b.Text=="恢复默认").PerformClick();
            Assert(editor.Result.SequenceEqual(ShortcutKeys.Defaults()),"reset shortcut settings");
        }
        var book=new UsageBook("");
        var profiles=Config.Defaults();
        var old=Config.Restore(@"{""selected"":1,""models"":["""","""","""",""original-model""],""secrets"":["""","""","""",""saved-secret""],""vision"":[true,true,true,false]}");
        Assert(old.Selected==0&&old.List[3].Model=="original-model"&&old.List[3].Secret=="saved-secret"&&!old.List[3].Vision&&old.List[7].Claude&&old.List[7].Vision,"legacy settings migration");
        bool Public(string value)=>!System.Text.RegularExpressions.Regex.IsMatch(value??"",
            @"(?i)qwen|千问sensevoice|deepseek|openai|gpt-|豆包|火山方舟|混元|tokenhub|serena|vivian|point-fast|point-35b|secret-model|secret-provider|https?://");
        void CheckLabels(Control panel){
            foreach(Control c in panel.Controls){
                if(!Public(c.Text)||!Public(c.AccessibleName))throw new Exception("Private control text: "+c.GetType().Name);
                if(c is ChoiceBox combo&&!combo.Items.All(Public))throw new Exception("Private option");
                if(c is UsageGrid table&&!table.Items.SelectMany(r=>r).All(Public))throw new Exception("Private grid");
                CheckLabels(c);
            }
        }
        Assert(Public(Desk.PublicError(new Exception("failure "+profiles[4].Model),profiles[4])),"suppress provider details in errors");
        foreach(var service in profiles.Where(x=>x.Available)){
            var p=new Profile(service.Index,service.Name,service.Base,service.Model){Secret="test-placeholder"};
            using(var prefs=new Settings(p,true)){
                OpenSheet(prefs);CheckLabels(prefs); Assert(!prefs.Controls.Cast<Control>().Any(c=>(c.Text??"").Contains("匿名统计")||(c.AccessibleName??"").Contains("匿名使用统计")),"public edition has no analytics controls");
                Assert(!prefs.Controls.OfType<TextBox>().Any()&&prefs.HoverEnabled,"no credentials in ordinary settings "+p.Alias);
                if(p.Index==4||p.Index==0)Shot(prefs,"preferences-"+p.Index);
                var image=prefs.Controls.OfType<Switch>().First();
                if(image.Enabled)image.Checked=false;
                prefs.Controls.OfType<Button>().Single(b=>b.Text=="取消").PerformClick();
                Assert(p.Vision&&p.Secret=="test-placeholder","cancel keeps profile");
            }
            using(var editor=new AccessEditor(p)){
                OpenSheet(editor);
                if(p.Managed){editor.Close();continue;}
                var fields=editor.Controls.OfType<TextBox>().ToArray();
                Assert(fields[2].Text==""&&fields[2].UseSystemPasswordChar&&fields[0].ReadOnly==!p.Local,"masked key and correct URL policy");
                fields[1].Text="secret-model";
                editor.Controls.OfType<Button>().Single(b=>b.Text=="确定").PerformClick();
                Assert(p.Secret=="test-placeholder"&&p.Model=="secret-model","blank key preserves stored credential");
                editor.Close();
            }
        }
        using(var d=new Desk(true)){
            d.Opacity=0;d.ShowInTaskbar=false;d.Show();Application.DoEvents();
            var cfg=(Config)typeof(Desk).GetField("cfg",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(d);
            cfg.Selected=4;d.ClientSize=new Size(610,824);
            var notice=(Label)typeof(Desk).GetField("notice",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(d);
            notice.Text="云端图文（可能计费）  ·  悬停仅本机预读  ·  录音本地";
            d.Controls.OfType<Ribbon>().Single().Frame("等待提问",-1,false,false);
            CheckLabels(d);
            int checks=0;
            var selector=d.Controls.OfType<SoftButton>().Single(x=>x.Text==cfg.Active.Alias);
            d.TestChoices=menu=>{
                var labels=menu.Items.Cast<ToolStripItem>().Select(i=>i.Text).ToArray();
                Assert(labels.Length==6&&labels[0].Contains("Qwen3-VL 4B")&&labels[5].Contains("Claude")&&!labels.Any(x=>x.Contains("35B")||x.Contains("自定")),"open local model names");
                Assert(new[]{0,4,3,5,6,7}.Select((id,i)=>labels[i].Contains(cfg.List[id].Alias)&&(id==0||labels[i].Contains(cfg.List[id].Model))).All(ok=>ok),"open configured models");
                Assert(labels.Count(t=>t.StartsWith("✓"))==1&&labels[1].StartsWith("✓")&&labels[1].Contains("DeepSeek"),"current model checked");
                Assert(labels.All(t=>!t.Contains("://")),"no endpoint in picker");
                menu.Opacity=0;menu.Show(d,Point.Empty);
                Surface.Clip(menu,14);var first=(Desk.LocalItem)menu.Items[0];
                Assert(first.Bounds.Left+first.FolderArea.Right<=menu.ClientSize.Width&&first.FolderArea.Left>TextRenderer.MeasureText(first.Text,first.Font).Width,"folder visible beside local name");
                using(var photo=new Bitmap(menu.Width,menu.Height)){
                    menu.DrawToBitmap(photo,menu.ClientRectangle);photo.Save(tmp+"channel-menu.png");
                }
                bool folder=false;d.TestFolder=()=>folder=true;
                ((Desk.LocalItem)menu.Items[0]).TestFolderClick();
                Assert(folder&&cfg.Selected==4&&Directory.Exists(Engine.VisionDirectory),"folder icon isolated from selection");
                menu.Close();
            };
            selector.PerformClick();
            Assert(selector.Text==cfg.Active.Alias&&Public(selector.Text),"closed model button only shows alias");
            cfg.List[4].Model="custom-version-123";
            d.TestChoices=menu=>Assert(menu.Items[1].Text.Contains("custom-version-123"),"live model override");
            selector.PerformClick();
            d.TestChoices=menu=>{checks++;Assert(menu.Items.Cast<ToolStripItem>().All(i=>Public(i.Text)),"public dropdown");};
            foreach(var b in d.Controls.OfType<SoftButton>().Where(x=>x!=selector&&x.Arrow&&!x.Text.StartsWith("结构")))b.PerformClick();
            Assert(checks==3,"other menus remain private");
            using(var bitmap=new Bitmap(d.Width,d.Height)){
                d.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));
                using(var client=bitmap.Clone(new Rectangle(d.PointToScreen(Point.Empty).X-d.Left,d.PointToScreen(Point.Empty).Y-d.Top,d.ClientSize.Width,d.ClientSize.Height),bitmap.PixelFormat))client.Save(tmp+"industrial-desk.png");
            }
            Func<int,int,bool> wheel=(delta,x)=>{
                var pt=selector.PointToScreen(new Point(x,10));
                var msg=Message.Create(d.Handle,0x020A,(IntPtr)(delta<<16),(IntPtr)((pt.Y<<16)|(pt.X&65535)));
                return d.PreFilterMessage(ref msg);
            };
            Assert(!wheel(120,-10)&&cfg.Selected==4,"wheel outside selector ignored");
            Assert(wheel(60,10)&&cfg.Selected==4&&wheel(60,10)&&cfg.Selected==0,"precision wheel to local");
            foreach(int id in new[]{4,3,5,6,7,0})
                Assert(wheel(-120,10)&&cfg.Selected==id&&selector.Text==cfg.Active.Alias,"wheel next "+id);
            Assert(wheel(120,10)&&cfg.Selected==7,"reverse wheel wrap");
        }
        using(var unknown=new UsagePanel(new UsageBook(""),false)){OpenSheet(unknown);CheckLabels(unknown);unknown.Close();}
        var oldBook=new UsageBook("");
        oldBook.Add(new CallRecord(profiles[4]){model="secret-model",provider="secret-provider"});
        using(var historical=new UsagePanel(oldBook,false)){
            OpenSheet(historical);CheckLabels(historical);
            historical.Controls.OfType<Button>().Single(b=>b.Text=="逐次记录").PerformClick();
            CheckLabels(historical);historical.Close();
        }
        for(int i=0;i<56;i++){
            var r=new CallRecord(profiles[3+i%4]){
                time=DateTime.Today.AddSeconds(3080+i*209+520*Math.Sin(i*.36)).ToString("HH:mm:ss"),
                status=i==17?"中断":i==31?"失败":"完成",ms=350+(i*377)%3011
            };
            if(r.status=="完成"){
                r.input=327+i*773%1044;r.output=51+i*32%117;r.total=r.input+r.output;
            }
            book.Add(r);
        }
        using(var sheet=new UsagePanel(book,false)){
            OpenSheet(sheet);
            var mode=sheet.Controls.OfType<ChoiceBox>().First();
            var period=sheet.Controls.OfType<ChoiceBox>().Last();
            var grid=sheet.Controls.OfType<UsageGrid>().Single();
            var cards=sheet.Controls.OfType<MetricCard>().ToArray();
            Assert(grid.Items.Count==4&&cards[0].Text=="56"&&cards[3].Text==book.Get(false,0).Sum(r=>r.total).Value.ToString("N0"),"filter totals and missing values");
            CheckLabels(sheet);Shot(sheet,"usage-summary");
            sheet.Controls.OfType<Button>().Single(b=>b.Text=="逐次记录").PerformClick();
            Assert(grid.Items.Count==56&&grid.Items[24][5]=="—","missing data in detail");
            grid.Navigate(Keys.End);grid.Navigate(Keys.PageUp);grid.Navigate(Keys.Home);
            CheckLabels(sheet);Shot(sheet,"usage-detail");
            var menu=period.Open();Assert(menu!=null&&menu.Visible,"period popup");
            Shot(menu,"period-options");
            menu.Navigate(Keys.Down);menu.Navigate(Keys.Enter);Application.DoEvents();
            Assert(period.SelectedIndex==1&&grid.Items.Count==56,"month selection");
            mode.SelectedIndex=1;
            Assert(grid.Items.Count==0&&cards[0].Text=="0"&&cards[1].Text=="—","empty local filter");
            Shot(sheet,"usage-empty");
            book.Add(new CallRecord(profiles[0]){day=DateTime.Today.AddMonths(-1).ToString("yyyy-MM-dd")});
            sheet.Render();Assert(grid.Items.Count==0,"month range");
            period.SelectedIndex=2;
            Assert(grid.Items.Count==1,"all-time filter");
            sheet.Close();
        }
        using(var voice=new Voice())
        using(var sheet=new TonePanel(voice,new VoiceChoice{speed=150,style=1})){
            OpenSheet(sheet);CheckLabels(sheet);Shot(sheet,"tones-studio");
            var choice=sheet.Controls.OfType<ChoiceBox>().Single();
            var menu=choice.Open();Assert(menu!=null&&menu.Visible,"voice popup");
            Shot(menu,"voice-options");
            menu.Navigate(Keys.End);menu.Navigate(Keys.Enter);Application.DoEvents();
            Assert(choice.SelectedIndex==8&&sheet.Controls.OfType<VoiceCard>().Last().Chosen,"last voice selectable");
            Assert(choice.Items.Count==9&&!sheet.Controls.OfType<Button>().Any(b=>b.Text.Contains("系统朗读")),"only natural voices");
            sheet.Controls.OfType<VoiceCard>().First().PerformClick();
            Assert(choice.SelectedIndex==0,"first voice selectable");
            var migrated=Config.Restore(@"{""tone"":{""speaker"":13,""speed"":150,""volume"":75}}");
            Assert(migrated.Tone.speaker==103&&migrated.Tone.speed==150&&migrated.Tone.volume==75,"legacy voice migration");
            var meter=sheet.Controls.OfType<PreviewMeter>().Single();
            foreach(int v in new[]{10,43,82,63,11,53,72,85,26,12,68,80,92,48})meter.Frame(v);
            CheckLabels(sheet);Shot(sheet,"tones-system");
            sheet.Controls.OfType<Button>().Single(b=>b.Text=="使用此声音").PerformClick();
            Assert(sheet.Result.speaker==103&&sheet.Result.pitch==0&&sheet.Result.speed==150&&sheet.Result.style==1,"keeps voice settings");
            sheet.Close();
        }
        using(var badge=new Badge()){
            badge.Opacity=0;badge.UpdateAt("正在听",Point.Empty,"本机收音",()=>75);
            Application.DoEvents();
            Assert(badge.Visible&&badge.Region!=null&&!badge.Region.IsVisible(0,0),"round badge");
            badge.Frame(90);badge.Hide();
            badge.UpdateAt("正在思考",Point.Empty,"准备讲解");badge.Frame(0);
            Shot(badge,"badge-wait");badge.Hide();
        }
    }
    static void ToneTest(){
        using(var voice=new Voice())
        using(var panel=new TonePanel(voice,new VoiceChoice())){
            panel.Opacity=0;panel.ShowInTaskbar=false;panel.Show();Application.DoEvents();
            var list=panel.Controls.OfType<ChoiceBox>().Single();
            Assert(list.Items.Count==9,"9 Qwen voices");
            using(var surface=new Bitmap(panel.Width,panel.Height)){
                panel.DrawToBitmap(surface,new Rectangle(0,0,panel.Width,panel.Height));surface.Save(tmp+"tones.png");
            }
            var buttons=panel.Controls.OfType<Button>().ToArray();
            Assert(TonePanel.QwenPicks.All(v=>buttons.Any(b=>b.Text.StartsWith(v.name))),"nine Qwen voice buttons");
            var rate=panel.Controls.OfType<StudioSlider>().Single(x=>x.Maximum==500);
            Assert(rate.Minimum==100,"1x to 5x range");
            rate.Value=500;
            buttons.First(b=>b.Text.StartsWith("成熟男声")).PerformClick();
            panel.Controls.OfType<Button>().Single(b=>b.Text=="使用此声音").PerformClick();
            Assert(panel.Result.speaker==105&&panel.Result.speed==500&&panel.Result.Valid(),"voice selection and retained 5x rate");
            panel.Close();
        }
        using(var worker=new ReaderVoice())
        using(var signaled=new AutoResetEvent(false)){
            byte[] audio=null;
            worker.TestSink=bytes=>{audio=bytes;signaled.Set();};
            worker.Start();
            Assert(SpinWait.SpinUntil(()=>worker.Ready,20000),"tts ready");
            worker.Queue("这条测试应当被取消。",new VoiceChoice{speaker=103});worker.Stop();
            foreach(var choice in TonePanel.QwenPicks){
                var w=Stopwatch.StartNew();
                Assert(worker.Queue(TonePanel.DemoLine,new VoiceChoice{speaker=choice.id,speed=choice.speed}),choice.name);
                Assert(signaled.WaitOne(12000)&&audio.Length>20000&&Encoding.ASCII.GetString(audio,0,4)=="RIFF","WAV "+w.ElapsedMilliseconds+" ms, "+audio.Length);
                File.WriteAllBytes(tmp+"voice-"+choice.id+".wav",audio);
            }
        }
    }
    static void MathTest(string[] args){
        string original=@"红箭头指向的是公式（2）里的核函数项 \(K_j^\delta(\mathbf{x}_k)\)。它计算邻近点 \(k\) 对当前点 \(j\) 的基础权重，使用的是公式（1）的三角核。公式（2）再把邻域内所有点 \(k\in \mathcal F\) 的贡献相加，得到点 \(j\) 周围的局部密度 \(\rho_j^\delta\)，用来做归一化。";
        string formula=@"\rho_j^\delta=\sum_{k\in\mathcal F}K_j^\delta(\mathbf{x}_k)";
        string demo=@"公式（2）是在估计点 \(j\) 附近有多密。红箭头指向单个点的权重，离中心越近，贡献越大。"+ "\n" + @"\["+formula+@"\]例如三个点的权重分别是 1、0.6 和 0.2，相加得到 1.8。";
        foreach(var src in new[]{original,demo,@"在点 $ j $ 处计算 $ K_j^{\delta}(\mathbf{x}_k) $ 的贡献。",@"核函数 K_j^δ(x_k) 和 ρ_j^δ。",@"先算 \(\frac{1}{2}+\sqrt{x^2}\)，再算 $x_1^3$。",@"\[\sum_{i=1}^{n} \! w_i \cdot x_i\]"}){
            string speech=MathText.Speak(src);Console.WriteLine(speech);
            var natural=MathText.Narrate(src);
            if(src==original||src==demo)Assert(!natural.Contains("上标")&&!natural.Contains("下标"),"simple spoken explanation");
            if(src==demo)Assert(MathText.FormulaOnly(src).Contains("求和"),"explicit formula reading");
            Assert(speech.IndexOfAny(@"\{}^_$".ToCharArray())<0,"no LaTeX syntax in speech");
            var parts=new Phrases();var result="";
            foreach(var ch in src)parts.Push(ch.ToString(),s=>result+=MathText.Speak(s));
            parts.Push("",s=>result+=MathText.Speak(s),true);
            Assert(speech.Replace(" ","").Replace("\n","")==result.Replace(" ","").Replace("\n",""),"speech intact across tokens");
            foreach(var p in MathText.Parts(src).Where(x=>x.Math))Assert(MathView.Formula(p.Text,p.Block)!=null,"formula "+p.Text);
        }
        using(var f=new Form{Opacity=0,ShowInTaskbar=false,ClientSize=new Size(438,245)})
        using(var math=new MathView{Dock=DockStyle.Fill}){
            f.Controls.Add(math);f.Show();Application.DoEvents();
            void Render(string text,string filename){
                math.Reset();
                for(int j=1;j<text.Length;j+=5)math.Render(text.Substring(0,j),false);
                math.Render(text,true);Application.DoEvents();math.Snapshot(tmp+filename+".png");
            }
            Render(original,"math-original");
            Render(demo,"math");
            if(args.Length>1){
                string result=Task.Run(async ()=>{
                    using(var model=new Engine())
                    using(var limit=new CancellationTokenSource(TimeSpan.FromSeconds(45))){
                        var target=await Reading.FromFile(args[1],true);
                        target.Scope="PDF · 鼠标附近";target.Text="当前应用：PDF 阅读器。";
                        string a="";
                        await model.Ask(Config.Defaults()[0],target,"我指的这个是什么意思？","",chunk=>a+=chunk,limit.Token);
                        return a;
                    }
                }).GetAwaiter().GetResult();
                Console.WriteLine("4B: "+result+"\nVoice: "+MathText.Narrate(result));Render(result,"math-model");
            }
            f.Close();
        }
        using(var tts=new SpeechSynthesizer()){
            tts.SelectVoice("Microsoft Huihui Desktop");tts.Rate=2;
            tts.SetOutputToWaveFile(tmp+"math.wav");tts.Speak(MathText.Narrate(demo));tts.SetOutputToNull();
            tts.SetOutputToWaveFile(tmp+"math-symbols.wav");tts.Speak(MathText.FormulaOnly(demo));tts.SetOutputToNull();
        }
        using(var d=new Desk(true)){
            d.Opacity=0;d.ShowInTaskbar=false;d.Show();
            var answer=d.Controls.OfType<RichTextBox>().Single();
            answer.Text=original;Application.DoEvents();
            d.Controls.OfType<MathView>().Single().Snapshot(tmp+"dark-formula.png");
            Assert(d.Controls.OfType<MathView>().Single().Visible && !answer.Visible,"formula overlay");
            Assert(d.Controls.OfType<Button>().Single(b=>b.Text=="读公式").Visible,"read button");
            answer.Text="普通回答";Application.DoEvents();
            Assert(answer.Visible&&!d.Controls.OfType<MathView>().Single().Visible,"return to plain answer");
            d.Close();
        }
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]static extern IntPtr WindowFromPoint(Point p);
    [System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool PostMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
    [System.Runtime.InteropServices.DllImport("user32.dll")]static extern IntPtr GetAncestor(IntPtr h,int type);
    [System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool IsIconic(IntPtr h);
    [System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool ShowWindowAsync(IntPtr h,int action);
    static async Task ProbeExplorer(IntPtr hwnd){
        bool minimized=IsIconic(hwnd);
        try{
            if(minimized){ShowWindowAsync(hwnd,9);await Task.Delay(650);}
            var tree=System.Windows.Automation.AutomationElement.FromHandle(hwnd);
            var all=tree.FindAll(System.Windows.Automation.TreeScope.Descendants,System.Windows.Automation.Condition.TrueCondition);
            foreach(System.Windows.Automation.AutomationElement el in all){
                var c=el.Current;
                if(c.Name!="test1.cv"&&!c.Name.Contains("Cavalry"))continue;
                var r=c.BoundingRectangle;
                if(r.IsEmpty)continue;
                var pt=new Point((int)(r.X+Math.Min(r.Width/2,42)),(int)(r.Y+r.Height/2));
                if(GetAncestor(WindowFromPoint(pt),2)!=hwnd)continue;
                var w=Stopwatch.StartNew();
                var m=await Reading.Capture(pt,true);
                Console.WriteLine($"{c.ControlType.ProgrammaticName} {c.Name} {r} -> {m.Scope} {w.ElapsedMilliseconds} ms, image={m.Jpeg!=null}");
                if(c.Name=="test1.cv")Assert(m.Text.Contains("cavalry.scenefile"),"real file");
                if(c.ControlType==System.Windows.Automation.ControlType.MenuItem && c.Name.Contains("Cavalry"))Assert(m.Scope=="地址栏 · Cavalry","real address");
                if(c.Name.StartsWith("刷新"))Assert(!m.Scope.StartsWith("地址栏"),"refresh is not a folder");
            }
        }finally{if(minimized)ShowWindowAsync(hwnd,7);}
    }
    static async Task ContextTest(string[] args){
        string file=args[1],folder=Path.GetDirectoryName(file);
        var book=new UsageBook("");
        using(var e=new Engine(usage:book))
        using(var cts=new CancellationTokenSource(TimeSpan.FromSeconds(80))){
            for(int i=0;i<2;i++){
                var hit=new ExplorerHit{Label=i==0?Path.GetFileName(file):Path.GetFileName(folder),Address=i==1,Item=i==0?Path.GetFileName(file):null};
                if(args.Length>4){
                    Reading.ResolveWindow(hit,new IntPtr(int.Parse(args[4])));
                    Assert(hit.Folder==folder && (i==1||hit.File==file),"Explorer COM "+hit.Folder+" "+hit.File);
                }else{hit.Folder=folder;hit.File=i==0?file:null;}
                byte[] data;
                using(var img=Image.FromFile(args[2+i]))using(var ms=new MemoryStream()){img.Save(ms,ImageFormat.Jpeg);data=ms.ToArray();}
                var m=await Reading.FromExplorer(hit,data,true);
                Console.WriteLine(m.Scope+"\n"+m.Text);
                string a="";
                await e.Ask(Config.Defaults()[0],m,"我指的这个是什么意思？","",s=>a+=s,cts.Token);
                Console.WriteLine(a);
                var row=book.Get(true,0)[0];
                Console.WriteLine($"usage {row.input} + {row.output} = {row.total}");
                Assert(row.total.HasValue && row.total>0,"real usage");
            }
        }
    }
    static void DeskTest(){
        var w=Stopwatch.StartNew();
        using(var d=new Desk(false,true)){
            d.Opacity=0;d.ShowInTaskbar=false;d.Show();
            var b=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            var state=(Label)typeof(Desk).GetField("state",b).GetValue(d);
            var answer=(RichTextBox)typeof(Desk).GetField("answer",b).GetValue(d);
            var delay=(Label)typeof(Desk).GetField("delay",b).GetValue(d);
            void Wait(string text){
                while(state.Text!=text && state.Text!="需要处理" && w.ElapsedMilliseconds<60000){Application.DoEvents();Thread.Sleep(10);}
                Console.WriteLine($"{w.ElapsedMilliseconds} {state.Text} {delay.Text} {answer.Text}");
                if(state.Text!=text)throw new Exception("desk test failed");
            }
            try{
                Wait("模型就绪");
                typeof(Desk).GetMethod("Open",b).Invoke(d,new object[]{Path.GetFullPath(tmp+"sample.jpg")});
                Wait("等你提问");
                typeof(Desk).GetMethod("Start",b).Invoke(d,new object[]{false,false,"箭头指向的数值是多少？"});
                Wait("可继续追问");
                Assert(answer.Text.Contains("5")||answer.Text.Contains("五"),"UI vision");
                typeof(Desk).GetMethod("Start",b).Invoke(d,new object[]{false,false,"乘以二是多少？"});
                Wait("可继续追问");
                Assert(answer.Text.Contains("10")||answer.Text.Contains("十"),"UI follow up");
                typeof(Desk).GetMethod("Start",b).Invoke(d,new object[]{false,false,"用数学公式写出5加5等于多少，使用LaTeX。"});
                Wait("可继续追问");
                Assert(answer.Text.Contains("10")||answer.Text.Contains("十"),"UI second math follow up");
            }finally{d.Close();}
        }
    }
    static byte[] Card(int offset=0){
        using(var b=new Bitmap(800,448))
        using(var g=Graphics.FromImage(b))
        using(var f=new Font("Microsoft YaHei UI",22)){
            g.Clear(Color.White);
            g.DrawString("Length    长度     12",f,Brushes.Black,155,105);
            g.DrawString("Width     宽度      "+(5+offset),f,Brushes.Black,155,208);
            Reading.Mark(g,new Point(339,228),800,448);
            using(var m=new MemoryStream()){b.Save(m,ImageFormat.Jpeg);return m.ToArray();}
        }
    }
    static async Task Bench(int i){
        using(var e=new Engine())
        using(var cts=new CancellationTokenSource(TimeSpan.FromMinutes(6))){
            var p=Config.Defaults()[i];var w=Stopwatch.StartNew();
            await e.Warm(p,cts.Token);
            Console.WriteLine("load "+w.ElapsedMilliseconds);
            for(int k=0;k<(i==0?6:2);k++){
                var m=k==1?new Material{Scope="示例.py",Text="for i in range(3): print(i)"}:new Material{Scope="示例 · 鼠标附近",Jpeg=Card(k)};
                string q=k==1?"为什么这里没有3？":"红箭头指向哪个参数，数值多少？";
                var phrases=new Phrases();long first=-1,line=-1; string full="";
                w.Restart();
                await e.Ask(p,m,q,"",s=>{
                    if(first<0)first=w.ElapsedMilliseconds;full+=s;
                    phrases.Push(s,a=>{if(line<0)line=w.ElapsedMilliseconds;});
                },cts.Token);
                Console.WriteLine($"#{k} first={first} sentence={line} total={w.ElapsedMilliseconds} {full}");
            }
        }
    }
    static async Task Run(){
        var data=Card();File.WriteAllBytes(tmp+"sample.jpg",data);
        var fake=new Fake();
        var pathUsage=Path.GetFullPath(tmp+"usage.jsonl");
        File.WriteAllText(pathUsage,"");
        var book=new UsageBook(pathUsage);
        using(var e=new Engine(new HttpClient(fake),book)){
            foreach(var p in Config.Defaults()){
                if(p.Managed||!p.Available)continue;
                p.Key="dummy-key";Assert(!p.Secret.Contains("dummy-key")&&p.Key=="dummy-key","key protected");
                var material=new Material{Jpeg=data};
                string answer="";
                await e.Ask(p,material,"问题","",s=>answer+=s,CancellationToken.None);
                Assert(answer=="测试完成。",p.Name+" stream "+fake.Uri);
                p.Vision=false;Assert(!Engine.Body(p,material,"q","").Contains("image_url"),"text only");
            }
        }
        var saved=new UsageBook(pathUsage);
        Assert(saved.Get(false,0).Length==5 && saved.Get(true,2).Length==0 && saved.Get(false,1).Sum(x=>x.total)==705,"separate persisted token counts");
        Assert(!File.ReadAllText(pathUsage).Contains("dummy-key")&&!File.ReadAllText(pathUsage).Contains("问题"),"no user content");
        var unknown=new CallRecord(Config.Defaults()[3]);Engine.Delta("{\"choices\":[],\"usage\":null}",unknown);
        Assert(unknown.total==null,"unknown usage stays missing");
        var fallback=await Reading.FromExplorer(new ExplorerHit(),data,true);
        Assert(fallback.Jpeg!=null,"no target keeps screenshot");
        var address=await Reading.FromExplorer(new ExplorerHit{Folder=Path.Combine(tmp,"Cavalry"),Label="Cavalry",Address=true,Selected="test1.cv"},data,false);
        Assert(address.Scope.Contains("地址栏")&&address.Text.Contains("仅作背景")&&address.Jpeg==null,"breadcrumb OCR");
        File.WriteAllText(tmp+"甲.txt","111");File.WriteAllText(tmp+"乙.txt","222");
        var path=Reading.ResolveFolder(tmp,"乙");
        Assert((await Reading.FromFile(path,true)).Text.EndsWith("222"),"read hovered file");
        File.WriteAllText(tmp+"乙.md","333");Assert(Reading.ResolveFolder(tmp,"乙")==null,"ambiguous file");File.Delete(tmp+"乙.md");
        using(var zip=new ZipArchive(File.Create(tmp+"sample.docx"),ZipArchiveMode.Create))
        using(var writer=new StreamWriter(zip.CreateEntry("word/document.xml").Open()))writer.Write("<a><p><t>测试文档</t></p></a>");
        Assert((await Reading.FromFile(tmp+"sample.docx",true)).Text.Contains("测试文档"),"docx");
        var ocr=await Reading.Ocr(data);Console.WriteLine(ocr);Assert(ocr.Length>1,"OCR");
        if(File.Exists(tmp+"sample.pdf"))Console.WriteLine((await Reading.FromFile(tmp+"sample.pdf",true)).Scope);
        using(var voice=new SpeechSynthesizer())
        using(var rec=Voice.Create()){
            voice.SelectVoice("Microsoft Huihui Desktop");
            voice.SetOutputToWaveFile(tmp+"test.wav");
            voice.Speak("这是什么意思");voice.SetOutputToNull();
            rec.SetInputToWaveFile(tmp+"test.wav");
            var r=rec.Recognize(TimeSpan.FromSeconds(5));
            Console.WriteLine("Speech result: "+r?.Text);Assert(r!=null,"recognize synthesized voice");
            foreach(var alt in r.Alternates)Console.WriteLine(alt.Text+" "+alt.Confidence);
        }
    }
}
}


