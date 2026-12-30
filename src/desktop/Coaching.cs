using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;

using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Forms;

namespace PointTutor {
static partial class Reading {
    static readonly int coachProcess=Process.GetCurrentProcess().Id;
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h,out WinRect r);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h,ref Point p);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    internal static IntPtr ActiveTarget(){
        var h=GetForegroundWindow();
        return ClientArea(h,out _)?h:IntPtr.Zero;
    }
    internal static string TargetApp(IntPtr h){
        GetWindowThreadProcessId(h,out int pid);
        try{
            using(var p=Process.GetProcessById(pid)){
                var name=p.ProcessName;
                switch(name.ToLowerInvariant()){
                    case "explorer":return Locale.T("文件资源管理器");
                    case "chrome":return "Google Chrome";
                    case "msedge":return "Microsoft Edge";
                    case "code":return "Visual Studio Code";
                    case "houdinifx":case "houdinicore":case "houdini":return "Houdini";
                    case "cavalry":return "Cavalry";
                    case "afterfx":return "After Effects";
                    case "blender":return "Blender";
                    case "photoshop":return "Photoshop";
                    case "wps":return Locale.T("WPS 文字");
                    case "et":return Locale.T("WPS 表格");
                    case "wpp":return Locale.T("WPS 演示");
                    case "winword":return "Word";
                    case "powerpnt":return "PowerPoint";
                    default:return Cut(name,48);
                }
            }
        }
        catch{return Locale.T("当前窗口");}
    }
    internal static bool ClientArea(IntPtr h,out Rectangle area){
        area=Rectangle.Empty;
        var origin=Point.Empty;
        if(!WindowArea(h,out var bounds)||!GetClientRect(h,out var r)||!ClientToScreen(h,ref origin))return false;
        var name=new StringBuilder(128);GetClassName(h,name,128);
        switch(name.ToString()){
            case "Progman":case "WorkerW":case "Shell_TrayWnd":case "Shell_SecondaryTrayWnd":return false;
        }
        area=Rectangle.Intersect(new Rectangle(origin,new Size(r.R,r.B)),bounds);
        area.Intersect(Screen.FromHandle(h).WorkingArea);
        return area.Width>=90&&area.Height>=60;
    }
    internal static IntPtr RootAt(Point pt)=>GetAncestor(WindowFromPoint(pt),2);
    internal static bool WindowArea(IntPtr root,out Rectangle bounds){
        bounds=Rectangle.Empty;
        if(root==IntPtr.Zero||IsIconic(root)||!IsWindowVisible(root)||!GetWindowRect(root,out var rect))return false;
        GetWindowThreadProcessId(root,out int pid);
        if(pid==0||pid==coachProcess)return false;
        bounds=Rectangle.FromLTRB(rect.L,rect.T,rect.R,rect.B);
        return true;
    }
    internal static byte[] LessonJpeg(Bitmap frame){
        // Keep tiny checkboxes legible through the vision encoder's patch grid.
        if(Math.Max(frame.Width,frame.Height)>=720)return ImageBytes(frame,1440);
        using(var larger=new Bitmap(frame,frame.Width*2,frame.Height*2))
            return ImageBytes(larger,1440);
    }
    internal static int ProcessAt(Point point){
        GetWindowThreadProcessId(RootAt(point),out int pid);
        return pid;
    }
}

// The selection stays in screen coordinates. Never expand to the foreground window.
sealed class LessonRegion {
    internal readonly Rectangle Area;
    internal readonly string App;
    readonly int[] owners=new int[9];
    byte[] selected;
    internal bool HasSelection=>selected!=null;
    internal LessonRegion(Rectangle area){
        Area=area;
        App=Reading.TargetApp(Reading.RootAt(Sample(4)));
        for(int i=0;i<owners.Length;i++)owners[i]=Reading.ProcessAt(Sample(i));
    }
    Point Sample(int i)=>new Point(Area.Left+Area.Width*(1+4*(i%3))/10,Area.Top+Area.Height*(1+4*(i/3))/10);
    void Check(){
        if(!SystemInformation.VirtualScreen.Contains(Area))throw new LookFailed(Locale.T("屏幕布局已变，请重新框选。"));
        for(int i=0;i<owners.Length;i++)
            if(owners[i]!=Reading.ProcessAt(Sample(i)))
                throw new LookFailed(Locale.T("选区被遮挡或换了软件，请移开遮挡或重新框选。"));
    }
    bool PasswordFocused(){
        try{
            var focus=AutomationElement.FocusedElement;
            if(focus==null||!focus.Current.IsPassword)return false;
            var r=focus.Current.BoundingRectangle;
            return r.IsEmpty||Area.IntersectsWith(new Rectangle((int)r.X,(int)r.Y,(int)r.Width,(int)r.Height));
        }catch{return false;}
    }
    internal async Task<Material> Frame(CancellationToken ct){
        var jpeg=selected;selected=null;
        var guard=Task.Run(()=>PasswordFocused(),ct);
        if(await Task.WhenAny(guard,Task.Delay(500,ct))==guard&&await guard)
            throw new LookFailed(Locale.T("框内正在输入密码，请移开焦点或重新框选。"));
        ct.ThrowIfCancellationRequested();
        if(jpeg==null){
            Check();
            using(var frame=new Bitmap(Area.Width,Area.Height,PixelFormat.Format24bppRgb)){
                using(var g=Graphics.FromImage(frame))g.CopyFromScreen(Area.Location,Point.Empty,Area.Size);
                Check();
                jpeg=await Task.Run(()=>Reading.LessonJpeg(frame),ct);
            }
        }
        ct.ThrowIfCancellationRequested();
        return new Material{Coaching=true,CoachApp=App,Jpeg=jpeg};
    }
    internal static async Task<LessonRegion> Pick(bool local,CancellationToken ct){
        await Task.Delay(130,ct);
        Rectangle area;
        Bitmap image;
        using(var picker=new RegionPicker(Locale.T("拖动框选陪练区域    ·    松开")+(local?Locale.T("在本机分析"):Locale.T("发送选区到云端"))+Locale.T("    ·    Esc 取消")))
        using(ct.Register(()=>picker.Close())){
            if(picker.ShowDialog()!=DialogResult.OK)return null;
            area=picker.ScreenArea;
            image=picker.Crop();
        }
        using(image){
            var region=new LessonRegion(area);
            region.selected=await Task.Run(()=>Reading.LessonJpeg(image),ct);
            return region;
        }
    }
}

sealed class LookFailed:Exception {
    internal LookFailed(string why):base(why){}
}

interface ILessonAudio {
    int Level {get;}
    Task<string> Listen(bool commands);
    void Speak(string text);
    bool Playing {get;}
    void Finish();
    void Cancel();
}

sealed class LessonAudio:ILessonAudio {
    public int Level=>voice.Level;
    readonly Voice voice;
    internal LessonAudio(Voice device){voice=device;}
    public Task<string> Listen(bool commands)=>voice.Listen(commands);
    public void Speak(string text)=>voice.ReadLesson(text);
    public bool Playing=>voice.Playing;
    public void Finish()=>voice.Finish();
    public void Cancel()=>voice.Cancel();
}

sealed class CoachSession:IDisposable {
    readonly CoachBar bar;
    LessonRegion region;
    string app=>region.App;
    readonly ILessonAudio audio;
    readonly Profile profile;
    readonly Engine engine;
    internal readonly Lesson Lesson;
    readonly TaskCompletionSource<bool> closed=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
    CancellationTokenSource operation;
    bool paused,ended,busy,asking,modal;
    string last="";
    string reference;
    LessonNotes notes;
    internal CoachSession(LessonRegion selection,string goal,Profile channel,Engine model,ILessonAudio mic){
        profile=channel;engine=model;audio=mic;region=selection;
        Lesson=new Lesson(goal);
        bar=new CoachBar(Screen.FromRectangle(region.Area).WorkingArea);
        PlaceBar();
        bar.Meter=()=>audio?.Level??0;
        bar.End.Click+=(s,e)=>Cancel();
        bar.FormClosing+=(s,e)=>{e.Cancel=true;Cancel();};
        bar.Next.Click+=(s,e)=>Act(LessonAction.Next);
        bar.Ask.Click+=(s,e)=>Interrupt();
        bar.Pause.Click+=(s,e)=>Act(LessonAction.Pause);
        bar.Back.Click+=(s,e)=>Act(LessonAction.Back);
        bar.Look.Click+=(s,e)=>Act(LessonAction.Look);
        bar.Replay.Click+=(s,e)=>Act(LessonAction.Replay);
        bar.Notes.Click+=(s,e)=>ShowNotes();
    }
    void PlaceBar(){
        var work=Screen.FromRectangle(region.Area).WorkingArea;
        int x=work.Left+(work.Width-bar.Width)/2;
        bar.Location=new Point(x,Math.Max(work.Top,work.Bottom-bar.Height-22));
        if(bar.Bounds.IntersectsWith(region.Area)&&region.Area.Top>work.Top+bar.Height+22)
            bar.Location=new Point(x,work.Top+16);
    }
    internal Task Run(){
        bar.Info.Text=Locale.T("正在查看选区，稍后讲第一步…");
        bar.Show();
        Execute(LessonAction.Next);
        return closed.Task;
    }
    void Reset(){
        operation?.Cancel();operation=null;
        audio?.Cancel();
        asking=busy=false;
    }
    internal void Cancel(){
        if(ended)return;
        ended=true;Reset();
        notes?.Close();
        bar.Hide();
        Lesson.Clear();last="";
        closed.TrySetResult(true);
    }
    public void Dispose(){Cancel();bar.Dispose();}
    void Status(string message,bool activeMic=false){
        var label=Lesson.Finished?Locale.T("完成 ")+Lesson.Confirmed+Locale.T(" 步"):Locale.T("第 ")+Math.Max(1,Lesson.Active?Lesson.Count:Lesson.Confirmed+1)+Locale.T(" 步");
        bar.Header.Text=(app==""?Locale.T("实时陪练"):app)+"   /   "+label;
        bar.Status.Text=message;
        bar.Status.ForeColor=activeMic?Night.Green:Night.Dim;
        bar.Pause.Text=paused?Locale.T("继续"):Locale.T("暂停");
        bar.Ask.Text=asking?Locale.T("说完"):Locale.T("提问");
        bar.Next.Text=Lesson.Finished?Locale.T("结束"):Lesson.Active?Locale.T("做好了"):busy?Locale.T("准备中"):Locale.T("重试");
        bool idle=!busy&&!paused;
        bar.Ask.Enabled=audio!=null&&(asking||idle&&Lesson.Active);
        bar.Next.Enabled=idle;
        bar.Replay.Enabled=idle&&Lesson.Count>0;
        bar.Back.Enabled=idle&&Lesson.CanBack;
        bar.Look.Enabled=idle&&!Lesson.Finished;
        bar.Notes.Enabled=!busy&&Lesson.Count>0;
        bar.Pause.Enabled=!Lesson.Finished;
    }
    void ShowNotes(){
        if(ended||modal||busy)return;
        bool resume=!paused&&Lesson.Active;
        Reset();modal=true;
        try{
            using(notes=new LessonNotes(Lesson.Notes()))notes.ShowDialog(bar);
        }finally{
            notes=null;modal=false;
            if(!ended&&resume)Status(Locale.T("点「做好了」重新查看选区"));
        }
    }
    internal void Interrupt(){
        if(ended||modal||paused||audio==null)return;
        if(asking)audio.Finish();
        else if(!busy&&Lesson.Active)Act(LessonAction.Ask);
    }
    internal void Act(LessonAction action){
        if(ended||modal)return;
        if(action==LessonAction.End||action==LessonAction.Next&&Lesson.Finished){Cancel();return;}
        if(action==LessonAction.Pause){
            if(Lesson.Finished)return;
            Reset();paused=!paused;
            if(paused)Status(Locale.T("已暂停 · 麦克风已关闭"));
            else if(Lesson.Active)Execute(LessonAction.Replay);
            else Status(Locale.T("已恢复，点「重试」继续"));
            return;
        }
        if(busy||paused)return;
        if(action==LessonAction.Back&&!Lesson.CanBack)return;
        if(action!=LessonAction.Next&&action!=LessonAction.Look&&action!=LessonAction.Back&&action!=LessonAction.Replay&&!Lesson.Active)return;
        Execute(action);
    }
    async void Execute(LessonAction action){
        Reset();
        using(var scope=new CancellationTokenSource()){
            operation=scope;
            var ct=scope.Token;
            try{
                await Turn(action,ct);
            }catch(Exception ex){
                if(ended||ct.IsCancellationRequested)return;
                busy=asking=false;
                audio?.Cancel();
                string why=ex is LookFailed?ex.Message:ex is OperationCanceledException?Locale.T("本次响应超时。"):
                    ex is InvalidOperationException?Locale.T("没有收到清晰的单步指导。"):Locale.T("请检查连接和模型是否支持图片。");
                bar.Info.Text=why+(Lesson.Active?Locale.T(" 本步保留，可重讲或重新框选。"):Locale.T(" 点「重试」或重新框选。"));
                Status(Locale.T("未推进 · 进度已保留"));
                bar.Fold(false);
            }finally{
                if(operation==scope)operation=null;
            }
        }
    }
    async Task<string> Request(string question,bool reselect,CancellationToken ct){
        busy=true;
        Status(question==""?Locale.T("正在核对选区…"):Locale.T("正在回答，不会跳步…"));
        var material=new Material{Coaching=true,CoachApp=app};
        if(question==""){
            bool hide=reselect||!region.HasSelection;
            if(hide)bar.Hide();
            try{
                if(reselect){
                    var next=await LessonRegion.Pick(profile.Local,ct);
                    ct.ThrowIfCancellationRequested();
                    if(next==null){
                        busy=false;Status(Locale.T("已取消 · 保留原选区"));return "";
                    }
                    region=next;reference=null;PlaceBar();
                }else if(hide)await Task.Delay(110,ct);
                material=await region.Frame(ct);
            }finally{if(!ended&&hide)bar.Show();}
            ct.ThrowIfCancellationRequested();
            Status(Locale.T("正在分析选区 · 只讲一步"));
        }
        string target=Lesson.Goal;
        if(reference==null)reference=profile.Managed?await Task.Run(()=>CoachReference.For(app,target),ct):"";
        ct.ThrowIfCancellationRequested();
        string history=reference+Lesson.Context(question,reselect);
        var output=new StringBuilder();
        using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct)){
            timeout.CancelAfter(TimeSpan.FromSeconds(45));
            await Task.Run(()=>engine.Ask(profile,material,target,history,p=>output.Append(p),timeout.Token),timeout.Token);
            timeout.Token.ThrowIfCancellationRequested();
        }
        busy=false;
        return Lesson.Apply(output.ToString(),question,reselect);
    }
    async Task Speak(string words,CancellationToken ct){
        last=words;
        bar.Info.Text=words;
        Status(audio!=null?Locale.T("正在讲解 · 可随时提问"):Locale.T("请按步骤操作"));
        if(audio==null)return;
        audio.Speak(words);
        var watch=Stopwatch.StartNew();
        // Wait for both the synthesizer and hardware playback. A silence between chunks is not the end.
        await Task.Delay(180,ct);
        while(audio.Playing){
            if(watch.Elapsed.TotalSeconds>90){audio.Cancel();break;}
            await Task.Delay(60,ct);
        }
        await Task.Delay(300,ct);
    }
    async Task Turn(LessonAction action,CancellationToken ct){
        ct.ThrowIfCancellationRequested();
        string speech;
        switch(action){
            case LessonAction.Next:case LessonAction.Look:
                speech=await Request("",action==LessonAction.Look,ct);break;
            case LessonAction.Replay:
                speech=Lesson.Finished?last:Lesson.Current;break;
            case LessonAction.Back:
                Lesson.Back();speech=Lesson.Current;break;
            case LessonAction.Ask:
                if(audio==null)return;
                busy=asking=true;
                Status(Locale.T("请说问题 · 正在收音"),true);
                string words;
                try{
                    await Task.Delay(180,ct);
                    words=Reading.Cut((await audio.Listen(false)).Trim(),320);
                }catch(Exception) when(!ct.IsCancellationRequested){words="";}
                ct.ThrowIfCancellationRequested();
                asking=busy=false;
                if(words.Length==0){Status(Locale.T("没听清，请再点「提问」"));return;}
                speech=await Request(words,false,ct);break;
            default:return;
        }
        ct.ThrowIfCancellationRequested();
        if(speech=="")return;
        await Speak(speech,ct);
        ct.ThrowIfCancellationRequested();
        Status(Lesson.Finished?Locale.T("目标已完成 · 可查看记录"):Lesson.Adjusting?Locale.T("仍在这一步 · 调整后点「做好了」"):Locale.T("点「做好了」重新查看选区"));
    }
}

partial class Desk {
    SoftButton practiceButton;
    CoachSession session;
    CoachGoal coachingGoal;
    async void Coach(){
        if(dialog||shutting||session!=null)return;
        BindUI();
        var profile=cfg.Active;
        if(!profile.Local&&profile.Key==""){Configure();return;}
        if(!profile.Vision){
            MessageBox.Show(this,Locale.T("陪练需要看选区截图。请在偏好设置中开启「包含局部截图」，并选择支持图片的模型。"),Locale.T("实时陪练"));
            return;
        }
        var token=Begin();
        dialog=true;
        try{
            string goal;
            IntPtr root;
            ILessonAudio audio=voice==null?null:new LessonAudio(voice);
            using(var setup=new CoachGoal(profile.Local,question.Text.Trim(),audio,cfg.Shortcuts[ShortcutKeys.GoalIndex])){
                coachingGoal=setup;
                try{if(setup.ShowDialog(this)!=DialogResult.OK)return;}
                finally{coachingGoal=null;}
                goal=setup.Goal;root=setup.Target;
            }
            Hide();
            if(root!=IntPtr.Zero)Reading.SetForegroundWindow(root);
            var selection=await LessonRegion.Pick(profile.Local,token);
            if(shutting||token.IsCancellationRequested||selection==null)return;
            session=new CoachSession(selection,goal,profile,engine,audio);
            dialog=false;
            TelemetryClient.Current?.Record("feature_used","coach");
            await session.Run();
        }catch(Exception ex){if(!shutting)answer.Text=PublicError(ex,profile);}
        finally{
            session?.Dispose();session=null;
            if(!shutting)voice?.Forget();
            dialog=false;
            if(!shutting){
                busy=false;state.Text=Locale.T("等待提问");
                if(!Visible)Show();
            }
        }
    }
}
}
