using System;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace PointTutor {
class Program {
    [DllImport("user32.dll")]static extern bool SetProcessDpiAwarenessContext(IntPtr awareness);
    internal static void Setup(){
        SetProcessDpiAwarenessContext((IntPtr)(-4));
        ServicePointManager.Expect100Continue=false;
        ServicePointManager.DefaultConnectionLimit=16;
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
    }
    [STAThread]static void Main(string[] args){
        if(args.Length==1&&args[0].StartsWith("--verify-install=")){
            bool expected=args[0].EndsWith("en",StringComparison.Ordinal);
            try{
                if(Locale.DefaultEnglish!=expected||!File.Exists(Path.Combine(ProjectPaths.Workers,"tts_worker.py")))throw new Exception("Installation files or language");
                Locale.ForTest(expected);Setup();
                using(var guide=new ModelGuide(expected)){
                    guide.CreateControl();
                    var cards=guide.Controls.OfType<Panel>().Single().Controls.OfType<Panel>().ToArray();
                    if(cards.Length!=3||guide.Text.StartsWith("PointTutor")!=expected)throw new Exception("Guide language");
                    foreach(string folder in new[]{"vision","asr","qwen-tts"}){
                        var path=Path.Combine(ProjectPaths.Runtime,"models",folder);
                        if(!Directory.Exists(path)||!cards.Any(c=>c.Controls.OfType<TextBox>().Single().Text==path&&c.Controls.OfType<LinkLabel>().Count()>=2))throw new Exception("Guide paths");
                    }
                }
                using(var prefs=new Settings(Config.Defaults()[3])){
                    if(prefs.SelectedEnglish!=expected||!prefs.Controls.OfType<ChoiceBox>().Any(c=>c.Items.Contains("English")&&c.Items.Contains("简体中文")))throw new Exception("Language setting");
                    if(prefs.Controls.Cast<Control>().Any(c=>c.Name=="GitHubStats")!=TelemetryClient.ShowChoice)throw new Exception("Edition mismatch");
                }
                Environment.ExitCode=0;
            }catch{Environment.ExitCode=1;}
            return;
        }
        Setup();
        if(args.Length==1&&(args[0]=="--model-guide"||args[0]=="--model-guide=zh"||args[0]=="--model-guide=en")){
            bool en=args[0]=="--model-guide"?Locale.English:args[0]=="--model-guide=en";
            using(var guide=new ModelGuide(en)){
                guide.ShowDialog();
                if(!guide.Launch)return;
            }
        }
        using(var mutex=new Mutex(true,@"Local\PointTutor.OpenSource.Desktop",out bool first)){
            if(!first){MessageBox.Show(Locale.T("指尖课堂已在运行。请在主窗口底部查看快捷键。"));return;}
            TelemetryClient.Launch();
            try{Application.Run(new Desk());}finally{TelemetryClient.Current?.End();}
        }
        if(Locale.RestartRequested)try{Process.Start(new ProcessStartInfo(Application.ExecutablePath){UseShellExecute=true});}catch{}
    }
}
partial class Desk:Pane,IMessageFilter {
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr param,string text);
    readonly Config cfg;
    readonly Engine engine;
    readonly UsageBook usage;
    UsagePanel usagePanel;
    readonly Voice voice;
    readonly Badge badge=new Badge();
    readonly SoftButton models;
    readonly Label state,scope,delay,notice;
    readonly TextBox question;
    readonly RichTextBox answer;
    MathView math;
    bool streaming;
    long waitingSince,firstText=-1,submitted=-1,playbackMs=-1;
    void ReportLatency(){
        delay.Text=Locale.T("首字 ")+firstText+" ms"+(playbackMs>=0?Locale.T("  ·  起播约 ")+playbackMs+" ms":submitted>=0?Locale.T("  ·  提交朗读 ")+submitted+" ms":"");
    }
    void ObserveAudio(int level){
        if(waitingSince<=0)return;
        long ms=(Stopwatch.GetTimestamp()-waitingSince)*1000/Stopwatch.Frequency;
        if(level>0){waitingSince=0;playbackMs=ms;ReportLatency();}
        else if(ms>60000)waitingSince=0;
    }
    readonly PictureBox preview;
    ImagePreview previewWindow;
    readonly ToolTip previewTip=new ToolTip();
    readonly Button mic,readFormula,structure;
    readonly CheckBox speak;
    CancellationTokenSource action=new CancellationTokenSource(),warm=new CancellationTokenSource();
    Material target;
    string history="";
    bool shutting,busy,dialog;
    static readonly string help=Locale.T("把鼠标移到想了解的地方，使用指向提问快捷键。\n\n也可以直接打开一份材料，听我讲给你。");
    public Desk(bool demo=false,bool check=false):base(570,780,Locale.T("指尖课堂   ·   AI 教学助手")){
        SuspendLayout();cfg=demo||check?new Config():Config.Read();
        usage=new UsageBook(demo||check?"":null);
        engine=new Engine(usage:usage);
        if(check)cfg.Speak=false;
        if(!demo)voice=new Voice{Tone=cfg.Tone};
        testing=demo||check;
        AutoScaleMode=AutoScaleMode.None;
        FormBorderStyle=FormBorderStyle.Sizable;MaximizeBox=true;DoubleBuffered=true;ResizeRedraw=true;
        BackColor=Night.Base;ForeColor=Night.Ink;
        heading=Caption(Locale.T("指尖课堂"),0,0,128,38,15,true,Night.Ink);
        state=Caption(Locale.T("准备就绪"),0,0,0,0);state.Visible=false;
        models=Chip(cfg.Active.Alias,ModelMenu,arrow:true);
        previewTip.SetToolTip(models,Locale.T("滚轮上下切换模型，点击查看列表。切换会清空当前问答。"));
        models.MouseLeave+=(s,e)=>wheelDelta=0;
        Shown+=(s,e)=>Application.AddMessageFilter(this);
        Disposed+=(s,e)=>Application.RemoveMessageFilter(this);
        usageButton=Chip(Locale.T("用量"),()=>{
            if(usagePanel==null||usagePanel.IsDisposed){usagePanel=new UsagePanel(usage,cfg.Active.Local);usagePanel.Show(this);}
            else {usagePanel.WindowState=FormWindowState.Normal;usagePanel.Activate();}
        },"\uE9D2",quiet:true);
        settingsButton=Chip(Locale.T("设置"),Configure,"\uE713",quiet:true);
        notice=Caption(Locale.T("本机处理 · 录音本地"),0,0,100,22,9,false,Night.Dim);
        notice.TextAlign=ContentAlignment.MiddleLeft;
        notice.AutoEllipsis=true;
        practiceButton=Chip(Locale.T("实时陪练"),Coach,"\uE768");
        ribbon=Put(new Ribbon(),0,0,1,1);
        voices=Chip("",VoiceMenu,arrow:true);voices.Prefix=Locale.T("音色");
        moods=Chip("",MoodMenu,arrow:true);moods.Prefix=Locale.T("语气");
        rates=Chip("",RateMenu,arrow:true);
        tryVoice=Chip(Locale.T("试听"),()=>{if(!busy&&voice!=null){waitingSince=0;voice.Silence();voice.Say(TonePanel.DemoLine);}},"\uE768");
        tryVoice.ForeColor=Night.Accent;
        more=Chip(Locale.T("调音"),ConfigureTone,"\uE9E9",quiet:true);
        previewTip.SetToolTip(more,Locale.T("全部音色、语速、音量与自定义试听"));
        SyncTone();
        source=Put(new Tile(),0,0,1,1);
        preview=Put(new MaterialPreview(),0,0,80,52,source);
        preview.Click+=(s,e)=>ShowPicturePreview();
        previewTip.SetToolTip(preview,Locale.T("点击查看原图，可滚轮缩放、拖动"));
        preview.Paint+=(s,e)=>{if(preview.Image==null)Night.Glyph(e.Graphics,target==null?"\uE7C9":"\uE8A5",preview.ClientRectangle,19,Night.Accent);};
        scope=Caption(Locale.T("拖入文件或指向屏幕"),0,0,200,24,10,true,Night.Ink,source);
        sourceHint=Caption(ShortcutKeys.Format(cfg.Shortcuts[0])+Locale.T("  指向提问"),0,0,200,22,9,false,Night.Dim,source);
        selectArea=Chip(Locale.T("框选"),SelectArea,"\uE7C9",host:source);
        clearFile=Chip(Locale.T("清空"),Clear,quiet:true,host:source);clearFile.ForeColor=Night.Dim;
        answerHeading=Caption(Locale.T("讲解"),0,0,58,30,12,true,Night.Ink);
        expand=Chip(Locale.T("展开讲解"),ExpandAnswer,"\uE740",quiet:true);
        readFormula=Chip(Locale.T("读公式"),()=>{
            var words=MathText.FormulaOnly(answer.Text);
            if(words!=""&&voice!=null){waitingSince=0;TelemetryClient.Current?.Record("feature_used","formula");voice.Silence();voice.Say(words);}
        });
        readFormula.Visible=false;
        structure=Chip(Locale.T("结构：")+cfg.Explanation.ShortName,ConfigureStructure,arrow:true);
        previewTip.SetToolTip(structure,Locale.T("讲解结构预设 · ")+cfg.Explanation.Name);
        delay=Caption("",0,0,200,24,8.5f,false,Night.Dim);delay.TextAlign=ContentAlignment.MiddleRight;
        answer=Put(new RichTextBox{ReadOnly=true,BackColor=Night.Card,ForeColor=Night.Ink,BorderStyle=BorderStyle.None,DetectUrls=false,Font=Face(11.5f),Text=help,ScrollBars=RichTextBoxScrollBars.Vertical},0,0,100,100);
        answer.TextChanged+=(s,e)=>RenderAnswer();
        empty=Put(new Welcome{AccessibleName=help,Cursor=Cursors.IBeam},0,0,100,100);
        empty.Click+=(s,e)=>question.Focus();
        question=Put(new TextBox{Font=Face(11),MaxLength=1000,BorderStyle=BorderStyle.None,BackColor=Night.Field,ForeColor=Night.Ink,AccessibleName=Locale.T("输入问题")},0,0,200,28);
        question.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Typed();}};
        question.GotFocus+=(s,e)=>Invalidate();question.LostFocus+=(s,e)=>Invalidate();
        send=Chip(Locale.T("发送"),Typed,"\uE724");send.ForeColor=Night.Ink;
        mic=Chip(Locale.T("语音提问"),()=>Start(false,true),"\uE720",primary:true);
        replay=Chip(Locale.T("重听"),()=>{if(!streaming&&answer.Text!=help&&answer.Text!=""&&voice!=null){waitingSince=0;TelemetryClient.Current?.Record("feature_used","replay");voice.Repeat(answer.Text);}},"\uE72C");
        halt=Chip(Locale.T("停止"),Stop,"\uE71A");
        speak=Put(new Switch{Text=Locale.T("自动朗读"),Checked=cfg.Speak,Font=Face(9.5f)},0,0,110,40);
        speak.CheckedChanged+=(s,e)=>{cfg.Speak=speak.Checked;if(!cfg.Speak){waitingSince=0;voice?.Silence();}Save();};
        shortcuts=Caption("",0,0,440,24,9,false,Night.Dim);
        shortcuts.TextAlign=ContentAlignment.MiddleCenter;
        previewTip.SetToolTip(delay,Locale.T("首字和提交朗读从发起模型请求计时。起播从说完话或按键计到设备首次播放非静音音频，约有一帧误差。"));
        StartStudio();
        question.HandleCreated+=(s,e)=>SendMessage(question.Handle,0x1501,(IntPtr)1,Locale.T("输入问题，或直接语音提问"));
        AllowDrop=true;
        DragEnter+=(s,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
        DragDrop+=(s,e)=>{var a=(string[])e.Data.GetData(DataFormats.FileDrop);if(a?.Length>0)Open(a[0]);};
        dwell.Tick+=HoverTick;
        Disposed+=(s,e)=>{dwell.Dispose();CancelHover();};
        shortcuts.Cursor=Cursors.Hand;
        shortcuts.Click+=(s,e)=>Configure();
        RefreshShortcuts();
        if(!demo){
            HandleDestroyed+=(s,e)=>ReleaseShortcuts();
            HandleCreated+=(s,e)=>RegisterShortcuts();
            Activated+=(s,e)=>{
                if(shortcutsStarted&&!shutting&&!dialog)RegisterShortcuts();
            };
            Shown+=(s,e)=>{
                shortcutsStarted=true;
                RegisterShortcuts();
                Ready();
                voice.Init();
            };
            FormClosing+=(s,e)=>{
                shutting=true;session?.Cancel();ReleaseShortcuts();dwell.Stop();CancelHover();
                warm.Cancel();action.Cancel();engine.Dispose();badge.Dispose();voice.Dispose();preview.Image?.Dispose();
            };
        }
        ResumeLayout(true);
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x0312){
            int id=m.WParam.ToInt32();
            if(id==104&&coachingGoal!=null){coachingGoal.Close();return;}
            if(!dialog&&!shutting&&IsHandleCreated&&id>=101&&id<101+registered.Length)
                BeginInvoke(new Action(()=>RunShortcut(id)));
            return;
        }
        base.WndProc(ref m);
    }
    void RenderAnswer(){
        var s=answer.Text;
        empty.Visible=s==help;
        readFormula.Visible=!streaming&&MathText.HasMath(s)&&MathText.FormulaOnly(s).Length>0;
        if(!MathText.HasMath(s)){
            if(math!=null&&math.Visible){math.Visible=false;math.Reset();answer.Visible=true;}
            answer.Visible=s!=help;
            return;
        }
        if(math==null){
            math=Put(new MathView(true),answer.Left,answer.Top,answer.Width,answer.Height);
            math.BringToFront();
        }
        answer.Visible=false;math.Visible=true;math.Render(s,!streaming);
    }
    void ExpandAnswer(){
        var window=new Form{Text=Locale.T("完整讲解 · 指尖课堂"),StartPosition=FormStartPosition.CenterParent,
            ClientSize=new Size(700,430),MinimumSize=new Size(420,280),BackColor=Night.Card,Padding=new Padding(18),Icon=Icon};
        var reader=new MathView(true){Dock=DockStyle.Fill};window.Controls.Add(reader);
        EventHandler update=(s,e)=>{if(!reader.IsDisposed)reader.Render(answer.Text,!streaming);};
        window.Shown+=(s,e)=>Night.Title(window);window.Shown+=update;window.ResizeEnd+=update;answer.TextChanged+=update;
        window.FormClosed+=(s,e)=>answer.TextChanged-=update;
        window.Show(this);
    }
    void Save(){if(testing)return;try{cfg.Save();}catch{state.Text=Locale.T("设置保存失败");}}
    void ConfigureStructure(){
        dialog=true;
        try{
            using(var panel=new StructurePanel(cfg.Explanation)){
                if(panel.ShowDialog(this)==DialogResult.OK){
                    cfg.Explanation=panel.Result;
                    structure.Text=Locale.T("结构：")+cfg.Explanation.ShortName;
                    previewTip.SetToolTip(structure,Locale.T("讲解结构预设 · ")+cfg.Explanation.Name);
                    Save();
                }
            }
        }finally{dialog=false;}
    }
    void ConfigureTone(){
        Stop();dialog=true;
        try{
            using(var panel=new TonePanel(voice,cfg.Tone)){
                if(panel.ShowDialog(this)==DialogResult.OK){
                    voice.Tone=cfg.Tone=panel.Result;
                    SyncTone();voice.WarmNatural();
                    Save();state.Text=Locale.T("当前声音 · ")+TonePanel.NameOf(cfg.Tone.speaker);
                }else state.Text=Locale.T("等待提问");
            }
        }finally{dialog=false;}
    }
    void Configure(){
        Stop();dialog=true;ReleaseShortcuts();
        var p=cfg.Active;
        string model=p.Model,url=p.Base;bool vision=p.Vision;
        try{
            using(var win=new Settings(p,cfg.Hover,cfg.Shortcuts)){
                if(win.ShowDialog(this)==DialogResult.OK){
                    cfg.Shortcuts=win.Shortcuts;
                    cfg.Hover=win.HoverEnabled;Save();
                    if(win.SelectedEnglish!=Locale.English){
                        if(Locale.SaveLanguage(win.SelectedEnglish)){Close();return;}
                        MessageBox.Show(this,Locale.T("语言保存失败，请重试。"));
                    }
                    if(model!=p.Model||url!=p.Base||vision!=p.Vision)Clear();
                    Ready();
                }
            }
        }finally{dialog=false;if(!shutting)RegisterShortcuts();}
    }
    // Native speech/COM callbacks can leave a plain SynchronizationContext on
    // the owner thread. Async UI continuations must return to the form's STA.
    void BindUI(){
        if(InvokeRequired)throw new InvalidOperationException("UI work requires the window thread");
        if(!(SynchronizationContext.Current is WindowsFormsSynchronizationContext))
            SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
    }
    async void Ready(){
        BindUI();
        warm.Cancel();warm=new CancellationTokenSource();var ct=warm.Token;
        var p=cfg.Active;
        CancelHover();
        dwell.Enabled=!testing&&cfg.Hover&&p.Vision;
        notice.Text=(p.Local?Locale.T("本机处理"):p.Vision?Locale.T("云端图文（可能计费）"):Locale.T("云端文字（可能计费）"))+
            (dwell.Enabled?Locale.T(" · 悬停预读"):Locale.T(" · 录音本地"));
        previewTip.SetToolTip(notice,dwell.Enabled&&p.Local?Locale.T("悬停时在本机预处理，不上传录音或截图。"):p.Local?Locale.T("仅在提问时本机采集，不上传录音或截图。"):Locale.T("提问时将问题、相关对话和")+(p.Vision?Locale.T("局部截图、文件片段及上下文"):Locale.T("提取文字及上下文"))+Locale.T("发到当前云端通道，可能产生费用。录音留在本机，可在设置中关闭图片发送。"));
        state.Text=p.Managed?Locale.T("正在准备讲解…"):!p.Local&&p.Key==""?Locale.T("请在设置中填写密钥"):Locale.T("等待提问");
        if(!p.Managed||testing)return;
        try{
            await engine.Warm(p,ct);
            if(!ct.IsCancellationRequested&&!busy)state.Text=Locale.T("准备就绪");
        }catch(Exception e){if(!ct.IsCancellationRequested&&!busy)Fail(e);}
    }
    internal void SetTarget(Material m){
        if(previewWindow!=null&&!previewWindow.IsDisposed)previewWindow.Close();
        target=m;history="";
        preview.Image?.Dispose();preview.Image=null;
        var previewBytes=m?.PreviewImage??m?.Jpeg;
        if(previewBytes!=null)using(var ms=new MemoryStream(previewBytes))using(var img=Image.FromStream(ms))preview.Image=new Bitmap(img);
        preview.Cursor=previewBytes!=null?Cursors.Hand:Cursors.Default;
        previewTip.SetToolTip(preview,previewBytes!=null?Locale.T("点击查看原图 · 滚轮缩放 · 左键拖动"):Locale.T("未采集图片"));
        scope.Text=m?.Scope??Locale.T("拖入文件或指向屏幕");
        previewTip.SetToolTip(scope,scope.Text);
        sourceHint.Text=m==null?ShortcutKeys.Format(cfg.Shortcuts[0])+Locale.T("  指向提问"):previewBytes==null?Locale.T("已载入材料"):Locale.T("点击缩略图查看原图");
        preview.Invalidate();
    }
    internal void ShowPicturePreview(){
        if(target==null||(target.PreviewImage??target.Jpeg)==null)return;
        if(previewWindow==null||previewWindow.IsDisposed){previewWindow=new ImagePreview(target);previewWindow.Show(this);}
        else{previewWindow.WindowState=FormWindowState.Normal;previewWindow.Activate();}
    }
    void Stop(){
        session?.Cancel();
        if(streaming){streaming=false;RenderAnswer();}
        CancelHover();waitingSince=0;action.Cancel();voice?.Cancel();badge.Hide();mic.Text=Locale.T("语音提问");busy=false;state.Text=Locale.T("已停止");
    }
    void Clear(){Stop();voice?.Forget();SetTarget(null);question.Clear();answer.Text=help;delay.Text="";state.Text=Locale.T("等待提问");}
    CancellationToken Begin(){
        Stop();voice?.Forget();action=new CancellationTokenSource();busy=true;
        firstText=submitted=playbackMs=-1;delay.Text="";return action.Token;
    }
    async void Open(string path){
        BindUI();
        var ct=Begin();SetTarget(null);state.Text=Locale.T("正在读取…");var vision=cfg.Active.Vision;
        try{
            var m=await Task.Run(()=>Reading.FromFile(path,vision),ct);
            if(ct.IsCancellationRequested)return;
            TelemetryClient.Current?.Record("feature_used","file");
            SetTarget(m);answer.Text=Locale.T("材料已就绪。点击「语音提问」，或在下方输入问题。");question.Clear();state.Text=Locale.T("等你提问");busy=false;
        }catch(Exception e){if(!ct.IsCancellationRequested)Fail(e);}
    }
    internal static string PublicError(Exception error,Profile profile){
        if(error is System.Net.Http.HttpRequestException)return Locale.T("服务连接失败，请检查本机服务或网络。");
        var message=error.Message;
        if((!string.IsNullOrEmpty(profile.Model)&&message.IndexOf(profile.Model,StringComparison.OrdinalIgnoreCase)>=0)
            ||System.Text.RegularExpressions.Regex.IsMatch(message,@"(?i)https?://|anthropic|claude|deepseek|openai|火山方舟|豆包|tokenhub|混元|千问|qwen|sensevoice|gpt-|bearer |sk-"))
            return Locale.T("当前通道暂时不可用，请在设置中检查接入详情。");
        return message;
    }
    void Fail(Exception e){
        if(shutting)return;
        if(testing)Console.WriteLine(e.GetType().Name+" "+e.Message+" "+e.StackTrace);
        action.Cancel();waitingSince=0;voice?.Cancel();
        streaming=false;
        badge.Hide();mic.Text=Locale.T("语音提问");busy=false;state.Text=Locale.T("需要处理");
        if(voice.Listening)voice.Cancel();
        answer.Text=PublicError(e,cfg.Active);
        if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
    }
    void Typed(){
        if(question.Text.Trim().Length>0)Start(false,false,question.Text.Trim());
        else if(target!=null)Start(false,false);
        else question.Focus();
    }
    static readonly char[] speechBreaks="。！？!?，,：；\n".ToCharArray();
    async void Start(bool capture,bool record,string typed=null,Bitmap region=null){
        BindUI();
        if(record && voice.Listening && region==null){voice.Finish();return;}
        var p=cfg.Active;
        if(!p.Local&&p.Key==""){region?.Dispose();Configure();return;}
        long pressed=Stopwatch.GetTimestamp();
        var pos=Cursor.Position;
        var cached=capture&&cfg.Hover?candidate:null;
        var ct=Begin();
        try{
            if(capture){SetTarget(null);question.Clear();}
            state.Text=record?Locale.T("正在听"):Locale.T("定位中…");
            if(record)mic.Text=Locale.T("结束收音");
            Task<Material> grab;
            if(region!=null)grab=Task.Run(()=>Reading.Region(region,p.Vision));
            else if(capture)grab=Task.Run(()=>Reading.Capture(pos,p.Vision,cached),ct);
            else grab=Task.FromResult(target);
            var input=record?voice.Listen():Task.FromResult(typed??Locale.T("我指的这个是什么意思？"));
            // Prepare the reusable image prefix during dictation. No network
            // traffic until the question and the screen target are confirmed.
            Material m=await grab;
            if(ct.IsCancellationRequested)return;
            if(capture)SetTarget(m);
            if(record&&!input.IsCompleted){
                badge.UpdateAt(Locale.T("正在听"),pos,Locale.T("本机收音"),()=>voice.Listening?voice.Level:0);
                if(p.Vision&&m?.Jpeg!=null)_=Task.Run(()=>m.ImagePrefix(p.Claude),ct);
            }
            string q=await input;
            if(ct.IsCancellationRequested)return;
            badge.Hide();mic.Text=Locale.T("语音提问");question.Text=q;
            long from=record?(voice.SpeechEndTicks>0?voice.SpeechEndTicks:Stopwatch.GetTimestamp()):pressed;
            TelemetryClient.Current?.Record("feature_used",record?"voice":typed!=null?"text":capture?"pointer":"followup");
            if(region!=null)TelemetryClient.Current?.Record("feature_used","region");
            else if(record)TelemetryClient.Current?.Record("feature_used",capture?"pointer":"followup");
            var watch=Stopwatch.StartNew();
            if(cfg.Speak)voice.BeginAnswer();
            state.Text=Locale.T("正在思考…");answer.Clear();streaming=true;
            if(WindowState==FormWindowState.Minimized)badge.UpdateAt(Locale.T("正在思考"),pos,Locale.T("准备讲解"));
            var phrases=new Phrases(cfg.Tone.speaker<103,cfg.Tone.speaker>=103&&cfg.Tone.style!=3);bool silent=false;
            Action<string> enqueue=s=>{
                if(!cfg.Speak||string.IsNullOrWhiteSpace(s))return;
                if(!voice.Say(s))silent=true;
                else if(submitted<0){submitted=watch.ElapsedMilliseconds;waitingSince=from;ReportLatency();}
            };
            Action<string> speakText=s=>enqueue(MathText.Speak(s,true));
            string hist=history;
            var explanation=cfg.Explanation.Normalized();
            var source=m??new Material{Scope=Locale.T("普通问答，没有提供截图或文件。")};
            var chunks=new System.Collections.Concurrent.ConcurrentQueue<string>();
            var full=new System.Text.StringBuilder();
            bool painting=false;
            void Drain(){
                if(painting||ct.IsCancellationRequested||shutting||chunks.IsEmpty)return;
                painting=true;
                try{
                    if(firstText<0){
                        firstText=watch.ElapsedMilliseconds;state.Text=Locale.T("正在讲解");badge.Hide();
                        ReportLatency();
                    }
                    while(chunks.TryDequeue(out var chunk)){
                        full.Append(chunk);phrases.Push(chunk,speakText);
                    }
                    answer.Text=MathText.DisplayOrder(full.ToString());
                    if(answer.Visible){answer.SelectionStart=answer.TextLength;answer.ScrollToCaret();}
                }finally{painting=false;}
            }
            int posted=0;bool initial=true;
            void Emit(string part){
                if(ct.IsCancellationRequested)return;
                chunks.Enqueue(part);
                // Wake the UI on first token and phrase boundaries, coalescing
                // intermediate tokens in the normal display refresh below.
                if((initial||part.IndexOfAny(speechBreaks)>=0)&&Interlocked.Exchange(ref posted,1)==0){
                    initial=false;
                    try{BeginInvoke((Action)(()=>{Interlocked.Exchange(ref posted,0);Drain();}));}
                    catch(InvalidOperationException)when(ct.IsCancellationRequested){}
                }
            }
            using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct))
            using(var timer=new System.Windows.Forms.Timer{Interval=20}){
                timer.Tick+=(s,e)=>Drain();timer.Start();
                timeout.CancelAfter(TimeSpan.FromMinutes(3));
                await Task.Run(()=>engine.Ask(p,source,q,hist,Emit,timeout.Token,explanation),ct);
                timer.Stop();
                // The WPF host can pump posted work while being constructed.
                while(painting&&!ct.IsCancellationRequested)await Task.Delay(1);
                Drain();
            }
            if(ct.IsCancellationRequested)return;
            streaming=false;RenderAnswer();
            phrases.Push("",speakText,true);badge.Hide();
            if(submitted<0&&cfg.Speak&&MathText.HasMath(answer.Text))enqueue(MathText.FormulaOnly(answer.Text));
            history=Locale.T("上次提问：")+Reading.Cut(q,350)+Locale.T("\n上次讲解：")+Reading.Cut(answer.Text,900);
            if(cfg.Speak&&!silent&&submitted>=0)voice.Seal(answer.Text);
            ReportLatency();
            TelemetryClient.Current?.Record("teaching_completed",null,(int)Math.Min(600000,watch.ElapsedMilliseconds));
            state.Text=silent?Locale.T("朗读不可用，请检查声音"):Locale.T("可继续追问");busy=false;
        }catch(Exception e){if(!ct.IsCancellationRequested){
            TelemetryClient.Current?.Record("teaching_failed",e is OperationCanceledException?"timeout":e is System.Net.Http.HttpRequestException?"network":"processing");
            Fail(e is OperationCanceledException?new Exception(Locale.T("回答超时，请重试。")):e);
        }}
    }
}
}
