using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PointTutor {
// The badge samples the same microphone meter as Desk. Each sample travels
// out from the middle, so pauses and changes of volume remain visible.
sealed class Badge:Form {
    protected override bool ShowWithoutActivation=>true;
    protected override CreateParams CreateParams {get{var cp=base.CreateParams;cp.ExStyle|=0x08000080;return cp;}}
    readonly Timer clock=new Timer{Interval=30};
    readonly Font heading=Pane.Face(11,true),detail=Pane.Face(8.3f);
    readonly VoicePulse pulse=new VoicePulse();
    string caption="",service="";
    Func<int> input;
    public Badge(){
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;
        AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;ResizeRedraw=true;
        BackColor=Night.Base;ForeColor=Color.White;TopMost=true;
        clock.Tick+=(s,e)=>Frame(input?.Invoke()??0);
        VisibleChanged+=(s,e)=>{clock.Enabled=Visible;if(!Visible)input=null;};
    }
    internal void Prepare(string title,string subtitle,Func<int> meter){
        caption=title;service=subtitle;input=meter;pulse.Reset();
        Size=new Size(Px(280),Px(64));
        Surface.Clip(this,Height/2f);
        Invalidate();
    }
    int Px(int n)=>(int)Math.Round(n*DeviceDpi/96d);
    public void UpdateAt(string title,Point pt,string subtitle,Func<int> meter=null){
        var area=Screen.FromPoint(pt).WorkingArea;
        Location=area.Location;
        Prepare(title,subtitle,meter);
        Location=new Point(area.Left+(area.Width-Width)/2,pt.Y>area.Bottom-Height-Px(50)?area.Top+Px(16):area.Bottom-Height-Px(20));
        if(!Visible)Show();
    }
    internal void Frame(int level){
        pulse.Frame(level);
        Invalidate();
    }
    protected override void Dispose(bool disposing){
        if(disposing){clock.Dispose();heading.Dispose();detail.Dispose();}
        base.Dispose(disposing);
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Night.Base);
        float k=DeviceDpi/96f,y=Height/2f;
        bool listening=input!=null;
        float energy=listening?pulse.Energy:.22f;
        var rect=new RectangleF(.7f,.7f,Width-1.4f,Height-1.4f);
        Surface.Tint(g,rect,Height/2f,Night.Hex(0x242526),Night.Hex(0x090909),Night.Hex(0xacadae));
        Surface.Dot(g,33*k,y,(21+5*energy)*k,Color.FromArgb((int)(42+55*energy),Surface.Signal));
        Surface.Tint(g,new RectangleF(15*k,y-18*k,36*k,36*k),18*k,Night.Hex(0xff7300),Night.Hex(0xe44c00),Surface.Signal);
        if(listening)Night.Glyph(g,"\uE720",new Rectangle(Px(15),0,Px(36),Height),14,Color.White);
        else Brand.Draw(g,33*k,y,21*k);
        Surface.Label(g,caption,heading,new Rectangle(Px(63),Px(10),Px(78),Px(24)),Color.White);
        Surface.Dot(g,66*k,43*k,2.6f*k,Hardware.Orange);
        Surface.Label(g,service,detail,new Rectangle(Px(73),Px(33),Px(75),Px(19)),Color.Silver);
        pulse.Draw(g,205*k,y,k,1,listening);
    }
}
sealed class VoicePulse {
    readonly float[] history=new float[14];
    float phase;
    internal float Energy=>history[0];
    internal void Reset(){phase=0;Array.Clear(history,0,history.Length);}
    internal void Frame(int level){
        phase=(phase+.17f)%6.283185f;
        Array.Copy(history,0,history,1,history.Length-1);
        float sample=Math.Max(0,Math.Min(1,level/85f));
        history[0]=sample>history[0]?sample*.85f+history[0]*.15f:Math.Max(sample,history[0]*.72f);
    }
    internal void Draw(Graphics g,float cx,float y,float k,float height,bool listening){
        // Rounded bars are quiet dots at rest. The waiting animation is
        // deliberately separate from the audio-driven listening state.
        using(var gradient=new LinearGradientBrush(new PointF(cx-57*k,0),new PointF(cx+58*k,0),Surface.Signal,Night.Green)){
            gradient.InterpolationColors=new ColorBlend{
                Colors=height<1?new[]{Night.Ink,Night.Dim,Hardware.Orange,Night.Dim,Night.Ink}:new[]{Color.White,Color.White,Hardware.Orange,Color.White,Color.White},
                Positions=new[]{0f,.28f,.48f,.73f,1f}
            };
            using(var bar=new Pen(gradient,2.7f*k){StartCap=LineCap.Round,EndCap=LineCap.Round})
            using(var glow=new Pen(Color.FromArgb(17,Surface.Signal),5.8f*k){StartCap=LineCap.Round,EndCap=LineCap.Round}){
                for(int i=-13;i<=13;i++){
                    int n=Math.Abs(i);
                    float x=cx+4.3f*i*k;
                    float arch=1-n*.057f;
                    float h=listening?history[n]*(float)(.73+.27*Math.Cos(i*2.35+phase*1.8))*18:
                        (float)(.5+1.6*(1+Math.Cos(i*.65-phase*2)));
                    float half=.12f*k+h*arch*k*height;
                    if(h>2)g.DrawLine(glow,x,y-half,x,y+half);
                    g.DrawLine(bar,x,y-half,x,y+half);
                }
            }
        }
    }
}
sealed class PreviewMeter:Control {
    readonly VoicePulse pulse=new VoicePulse();
    int tail;
    internal PreviewMeter(){DoubleBuffered=true;BackColor=Night.Base;TabStop=false;AccessibleRole=AccessibleRole.Graphic;}
    internal void Frame(int level){
        if(level>0)tail=22;
        else if(tail==0)return;
        else if(--tail==0)pulse.Reset();
        pulse.Frame(level);Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;Hardware.Under(g,this);g.SmoothingMode=SmoothingMode.AntiAlias;
        if(tail>0)pulse.Draw(g,Width/2f,Height/2f,DeviceDpi/96f,.57f,true);
    }
}
}
