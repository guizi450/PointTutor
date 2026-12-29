using System;
using System.Drawing;
using System.Windows.Forms;

namespace PointTutor {
sealed class CoachGoal:Sheet {
    readonly TextBox goalInput;
    readonly Label status,heading;
    readonly ILessonAudio input;
    readonly SoftButton dictate;
    readonly Timer pulseClock=new Timer{Interval=33};
    const int GoalHotkey=306;
    readonly Keys shortcut;
    bool listening,bound,finishing;
    internal IntPtr Target {get;private set;}
    internal string Goal=>goalInput.Text.Trim();
    internal CoachGoal(bool local,string initial,ILessonAudio voice,Keys key)
        :base(518,352,Locale.T("实时陪练")){
        input=voice;shortcut=key;
        heading=Caption(Locale.T("这次想学什么？"),26,72,460,28,12,true);
        goalInput=Field(Locale.T("练习目标"),initial,25,109,468,69,true);
        goalInput.MaxLength=350;
        status=Caption(Locale.T("例如：在 Houdini 里创建一个球体，教我给它上色。"),26,182,465,28,10,false,Surface.Muted);
        Caption(Locale.T("框选后讲第一步。点「做好了」时，重新截取同一区域。"),26,211,468,41,10,false,Night.Dim);
        Caption(local?Locale.T("画面在本机处理。请避开密码等隐私信息，结束后清空记录。"):
            Locale.T("选区、软件名和问答发往云端，可能计费。请避开隐私。"),26,251,468,36,9.5f,false,local?Night.Dim:Surface.Warning);
        dictate=ActionButton(Locale.T("说出目标"),24,292,245,40,Dictate,false,"\uE720");
        pulseClock.Tick+=(s,e)=>{dictate.Pulse?.Frame(input.Level);dictate.Invalidate();};
        ActionButton(Locale.T("取消"),275,292,65,40,Close).Quiet=true;
        ActionButton(Locale.T("框选并开始"),349,292,144,40,Confirm,true,"\uE722");
        Shown+=(s,e)=>{
            bound=ShortcutKeys.Bind(Handle,GoalHotkey,shortcut);
            UpdateButton();
            if(!bound)status.Text=ShortcutKeys.Format(shortcut)+Locale.T(" 已被占用，请点击「说出目标」或在设置中换键。");
            goalInput.Focus();goalInput.SelectAll();
        };
        FormClosing+=(s,e)=>ReleaseInput();
    }
    protected override void Dispose(bool disposing){
        if(disposing)pulseClock.Dispose();
        base.Dispose(disposing);
    }
    void ReleaseInput(){
        pulseClock.Stop();
        if(bound&&IsHandleCreated)ShortcutKeys.UnregisterHotKey(Handle,GoalHotkey);
        bound=false;
        if(listening){listening=false;input.Cancel();}
    }
    protected override void OnHandleDestroyed(EventArgs e){
        ReleaseInput();
        base.OnHandleDestroyed(e);
    }
    protected override void WndProc(ref Message msg){
        if(msg.Msg==0x0312&&msg.WParam.ToInt32()==GoalHotkey){
            if(bound&&Visible&&!Disposing)Dictate();
            return;
        }
        base.WndProc(ref msg);
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        if(key==Keys.Enter&&goalInput.Focused){Confirm();return true;}
        return base.ProcessCmdKey(ref msg,key);
    }
    void Confirm(){
        if(listening){Dictate();return;}
        if(Goal.Length==0){status.Text=Locale.T("请先输入或说出目标。");goalInput.Focus();return;}
        DialogResult=DialogResult.OK;
    }
    void UpdateButton(){
        pulseClock.Enabled=listening&&!finishing;
        dictate.Pulse=pulseClock.Enabled?new VoicePulse():null;
        dictate.Text=(listening?Locale.T("结束收音"):Locale.T("说出目标"))+(bound?"    "+ShortcutKeys.Format(shortcut):"");
    }
    async void Dictate(){
        if(input==null||finishing)return;
        if(listening){
            finishing=true;
            status.Text=Locale.T("正在识别…");
            UpdateButton();dictate.Text=Locale.T("正在识别…");input.Finish();return;
        }
        // A user can switch to the target app before pressing the goal key.
        Target=Reading.ActiveTarget();
        heading.Text=(Target==IntPtr.Zero?"":Reading.TargetApp(Target)+"   /   ")+Locale.T("这次想学什么？");
        if(Target!=IntPtr.Zero)Activate();
        listening=true;
        UpdateButton();
        status.Text=Locale.T("正在听，说完稍停一下，或")+(bound?Locale.T("再按 ")+ShortcutKeys.Format(shortcut):Locale.T("点击「结束收音」"))+"。";
        try{
            string words=await input.Listen(false);
            if(!listening||IsDisposed||!Visible)return;
            if(string.IsNullOrWhiteSpace(words)){status.Text=Locale.T("没听清，请重试或直接输入。");return;}
            goalInput.Text=words;
            goalInput.Focus();goalInput.SelectionStart=goalInput.TextLength;
            status.Text=Locale.T("按 Enter 框选目标区域，Shift + Enter 换行。");
        }
        catch(Exception){if(listening&&!IsDisposed&&Visible)status.Text=Locale.T("没听清，请重试或直接输入。");}
        finally{
            // Closing cancels recognition. Its continuation must not recreate controls during teardown.
            if(listening){
                finishing=listening=false;
                if(!Disposing&&!IsDisposed&&Visible)UpdateButton();
            }
        }
    }
}

sealed class LessonNotes:Sheet {
    internal LessonNotes(string notes):base(528,468,Locale.T("本轮记录")){
        var log=Field(Locale.T("步骤与追问"),notes,23,74,482,308,true);
        log.ReadOnly=true;log.ScrollBars=ScrollBars.Vertical;
        Caption(Locale.T("完成由你确认，结束陪练后清空。"),24,400,318,41,10,false,Night.Dim);
        ActionButton(Locale.T("返回"),376,400,128,41,Close,true);
        Shown+=(s,e)=>{log.SelectionStart=log.TextLength;log.ScrollToCaret();};
    }
}

sealed class CoachBar:Form {
    internal readonly Label Info,Header,Status;
    internal readonly SoftButton Pause,Ask,Next,Look,Replay,Back,Notes,End;
    internal bool IsFolded=>!Info.Visible;
    readonly SoftButton fold;
    readonly Timer meterClock=new Timer{Interval=45};
    internal Func<int> Meter;
    protected override void Dispose(bool disposing){
        if(disposing)meterClock.Dispose();
        base.Dispose(disposing);
    }
    protected override void OnPaintBackground(PaintEventArgs e){
        Hardware.Ground(e.Graphics,this);
        if(Info!=null&&Info.Visible){
            e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Night.Plate(e.Graphics,new RectangleF(U(12),U(54),U(538),U(61)),U(11),Hardware.Display,Surface.Line);
        }
    }
    protected override bool ShowWithoutActivation=>true;
    protected override CreateParams CreateParams{
        get{var cp=base.CreateParams;cp.ExStyle|=0x08000080;return cp;}
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x21){m.Result=(IntPtr)3;return;}
        base.WndProc(ref m);
    }
    int U(int n)=>(int)Math.Round(n*DeviceDpi/96.0);
    internal CoachBar(Rectangle work){
        AutoScaleMode=AutoScaleMode.None;
        FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;
        ShowInTaskbar=false;TopMost=true;DoubleBuffered=true;BackColor=Night.Base;
        Size=new Size(U(562),U(176));
        Location=new Point(work.Left+(work.Width-Width)/2,work.Bottom-Height-U(22));
        Label Title(int x,int y,int w,int h,float size,bool bold,Color color){
            var l=new Label{Font=Pane.Face(size,bold),ForeColor=color,AutoEllipsis=true,BackColor=Color.Transparent,
                UseMnemonic=false,TextAlign=ContentAlignment.MiddleLeft,Cursor=Cursors.SizeAll};
            l.SetBounds(U(x),U(y),U(w),U(h));Controls.Add(l);
            Point anchor=Point.Empty;
            l.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left){anchor=PointToClient(Cursor.Position);l.Capture=true;}};
            l.MouseMove+=(s,e)=>{
                if(!l.Capture||e.Button!=MouseButtons.Left)return;
                var p=Cursor.Position;var screen=Screen.FromPoint(p).WorkingArea;
                Location=new Point(Math.Max(screen.Left,Math.Min(screen.Right-Width,p.X-anchor.X)),
                                   Math.Max(screen.Top,Math.Min(screen.Bottom-Height,p.Y-anchor.Y)));
            };
            l.MouseUp+=(s,e)=>l.Capture=false;
            return l;
        }
        SoftButton Key(string text,int x,int y,int w,int h,bool primary=false,string icon=""){
            var b=new SoftButton{Text=text,Font=Pane.Face(9.5f,true),Primary=primary,IconText=icon};
            b.SetBounds(U(x),U(y),U(w),U(h));Controls.Add(b);return b;
        }
        Header=Title(16,6,151,23,10.5f,true,Surface.Warning);
        var meter=new PreviewMeter();
        meter.SetBounds(U(170),U(6),U(120),U(23));
        Controls.Add(meter);
        meterClock.Tick+=(s,e)=>meter.Frame(Meter?.Invoke()??0);
        VisibleChanged+=(s,e)=>meterClock.Enabled=Visible;
        Status=Title(16,29,278,23,9f,false,Night.Dim);
        Notes=Key(Locale.T("记录"),297,11,58,33);
        fold=Key(Locale.T("收起"),362,11,58,33);
        Pause=Key(Locale.T("暂停"),427,11,58,33);
        End=Key(Locale.T("结束"),492,11,55,33);
        Info=Title(24,57,514,54,10.5f,false,Color.White);
        Info.BackColor=Hardware.Display;
        Back=Key(Locale.T("上一步"),15,124,91,38);
        Replay=Key(Locale.T("重讲"),114,124,77,38);
        Look=Key(Locale.T("重新框选"),199,124,125,38,false,"\uE722");
        Ask=Key(Locale.T("提问"),332,124,98,38,false,"\uE720");
        Next=Key(Locale.T("做好了"),438,124,109,38,true,"\uE73E");
        fold.Click+=(s,e)=>Fold(!IsFolded);
        Surface.Clip(this,U(15));
    }
    internal void Fold(bool compact){
        int bottom=Bottom;
        var work=Screen.FromControl(this).WorkingArea;
        Height=U(compact?56:176);
        Top=Math.Min(work.Bottom-Height,Math.Max(work.Top,bottom>work.Top+work.Height/2?bottom-Height:Top));
        foreach(var item in new Control[]{Info,Back,Replay,Look,Ask,Next})item.Visible=!compact;
        fold.Text=compact?Locale.T("展开"):Locale.T("收起");
        Surface.Clip(this,U(15));
        Invalidate();
    }
}
}
