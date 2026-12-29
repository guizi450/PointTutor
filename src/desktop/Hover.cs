using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Forms;
namespace PointTutor {
// At most one opt-in, short-lived foreground sample. No file parsing, model
// requests, microphone or settings writes on this path.
sealed class HoverSample {
    internal IntPtr Window;
    internal Rectangle Area;
    internal Point CursorAt;
    internal PointFrame Frame;
    internal string Line;
    internal long Created=Stopwatch.GetTimestamp();
    byte[] pixels;
    internal bool Expired=>Stopwatch.GetTimestamp()-Created>=4*Stopwatch.Frequency;
    [DllImport("msvcrt.dll",CallingConvention=CallingConvention.Cdecl)]
    static extern int memcmp(IntPtr a,byte[] b,UIntPtr length);
    internal bool Check(Bitmap b,bool store=false){
        if(b.Size!=Area.Size)return false;
        var map=b.LockBits(new Rectangle(Point.Empty,b.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        try{
            if(map.Stride!=4*b.Width)return false;
            int length=map.Stride*b.Height;
            if(store){pixels=new byte[length];Marshal.Copy(map.Scan0,pixels,0,length);return true;}
            return pixels?.Length==length&&memcmp(map.Scan0,pixels,(UIntPtr)length)==0;
        }finally{b.UnlockBits(map);}
    }
    internal bool Matches(IntPtr root,Rectangle bounds,Point pos,Bitmap now)=>
        !Expired&&root==Window&&bounds==Area&&pos==CursorAt&&Check(now);
}
static partial class Reading {
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    static Rectangle Crop(IntPtr root,Point pos){
        var screen=Screen.FromPoint(pos).Bounds;
        var bounds=screen;
        if(GetWindowRect(root,out var rect)){
            var clip=Rectangle.Intersect(screen,Rectangle.FromLTRB(rect.L,rect.T,rect.R,rect.B));
            if(clip.Contains(pos)&&clip.Width>90&&clip.Height>65)bounds=clip;
        }
        int w=Math.Min(800,bounds.Width),h=Math.Min(448,bounds.Height);
        int x=Math.Min(bounds.Right-w,Math.Max(bounds.Left,pos.X-w/2)),y=Math.Min(bounds.Bottom-h,Math.Max(bounds.Top,pos.Y-h/2));
        return new Rectangle(x,y,w,h);
    }
    static bool CanPrepare(Point pos,IntPtr root){
        if(root==IntPtr.Zero||GetForegroundWindow()!=root||GetAncestor(WindowFromPoint(pos),2)!=root)return false;
        GetWindowThreadProcessId(root,out int pid);
        if(pid==0||pid==Process.GetCurrentProcess().Id)return false;
        var el=AutomationElement.FromPoint(new System.Windows.Point(pos.X,pos.Y));
        for(int i=0;i<10&&el!=null;i++,el=TreeWalker.ControlViewWalker.GetParent(el)){
            if(el.Current.IsPassword)return false;
            if(el.Current.NativeWindowHandle==root.ToInt32()||el.Current.ControlType==ControlType.Window)return true;
        }
        return false;
    }
    internal static async Task<HoverSample> Prepare(Point pos,CancellationToken token){
        var root=GetForegroundWindow();
        if(token.IsCancellationRequested||!CanPrepare(pos,root))return null;
        var area=Crop(root,pos);
        var local=new Point(pos.X-area.X,pos.Y-area.Y);
        var sample=new HoverSample{Window=root,CursorAt=pos,Area=area};
        using(var b=new Bitmap(area.Width,area.Height)){
            if(token.IsCancellationRequested||root!=GetForegroundWindow()||Cursor.Position!=pos)return null;
            using(var g=Graphics.FromImage(b))g.CopyFromScreen(area.Location,Point.Empty,area.Size);
            if(!sample.Check(b,true)||token.IsCancellationRequested)return null;
            sample.Frame=PointFrame.Create(b,local);
        }
        if(token.IsCancellationRequested)return null;
        sample.Line=await OcrNearPoint(sample.Frame.Clean,local).ConfigureAwait(false);
        return token.IsCancellationRequested||sample.Expired?null:sample;
    }
}
partial class Desk {
    readonly System.Windows.Forms.Timer dwell=new System.Windows.Forms.Timer{Interval=150};
    HoverSample candidate;
    CancellationTokenSource preparing;
    Point lastPosition;
    int ticks;
    bool processing;
    void CancelHover(){
        candidate=null;
        preparing?.Cancel();preparing?.Dispose();preparing=null;
        ticks=0;lastPosition=Cursor.Position;
    }
    async void HoverTick(object sender,EventArgs args){
        if(shutting||!cfg.Hover||!cfg.Active.Vision||dialog||busy||Cursor.Position!=lastPosition){
            CancelHover();return;
        }
        if(candidate?.Expired==true)candidate=null;
        if(processing||ticks>=4)return;
        if(++ticks!=4)return;
        BindUI();processing=true;
        preparing=new CancellationTokenSource(TimeSpan.FromMilliseconds(1400));
        var token=preparing.Token;var pos=lastPosition;
        try{
            var sample=await Task.Run(()=>Reading.Prepare(pos,token),token);
            if(!token.IsCancellationRequested&&!shutting&&pos==Cursor.Position&&cfg.Hover&&!busy&&!dialog)
                candidate=sample;
        }catch(Exception){ /* Optional work must never interfere with a real request. */ }
        finally{processing=false;}
    }
}
}
