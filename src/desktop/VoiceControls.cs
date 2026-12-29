using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PointTutor {
sealed class StudioSlider:Control {
    internal int Minimum {get;}
    internal int Maximum {get;}
    readonly int step,page,reset;
    int value;
    bool hot,drag;
    internal event EventHandler ValueChanged;
    internal int Value{
        get=>value;
        set{
            int next=Math.Max(Minimum,Math.Min(Maximum,value));
            if(this.value==next)return;
            this.value=next;Invalidate();ValueChanged?.Invoke(this,EventArgs.Empty);
        }
    }
    internal StudioSlider(int min,int max,int initial,int normal,int small,int large){
        Minimum=min;Maximum=max;step=small;page=large;reset=normal;Value=initial;
        DoubleBuffered=true;ResizeRedraw=true;BackColor=Night.Base;Cursor=Cursors.Hand;
        AccessibleRole=AccessibleRole.Slider;TabStop=true;
    }
    float Pad=>DeviceDpi/96f*11;
    void Seek(int x)=>Value=Minimum+(int)Math.Round((Maximum-Minimum)*(x-Pad)/Math.Max(1,Width-2*Pad));
    protected override void OnMouseDown(MouseEventArgs e){
        if(e.Button!=MouseButtons.Left)return;
        Focus();Capture=drag=true;
        if(e.Clicks>1)Value=reset;else Seek(e.X);
        Invalidate();
    }
    protected override void OnMouseMove(MouseEventArgs e){if(drag)Seek(e.X);}
    protected override void OnMouseUp(MouseEventArgs e){drag=Capture=false;Invalidate();}
    protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)drag=false;base.OnMouseCaptureChanged(e);}
    protected override void OnMouseEnter(EventArgs e){hot=true;Invalidate();}
    protected override void OnMouseLeave(EventArgs e){hot=false;Invalidate();}
    protected override void OnMouseWheel(MouseEventArgs e){Value+=Math.Sign(e.Delta)*step;if(e is HandledMouseEventArgs a)a.Handled=true;}
    protected override void OnGotFocus(EventArgs e){Invalidate();base.OnGotFocus(e);}
    protected override void OnLostFocus(EventArgs e){Invalidate();base.OnLostFocus(e);}
    protected override bool ProcessCmdKey(ref Message m,Keys key){
        switch(key){
            case Keys.Right:case Keys.Up:Value+=step;break;
            case Keys.Left:case Keys.Down:Value-=step;break;
            case Keys.Home:Value=Minimum;break;
            case Keys.End:Value=Maximum;break;
            case Keys.PageUp:Value+=page;break;
            case Keys.PageDown:Value-=page;break;
            default:return base.ProcessCmdKey(ref m,key);
        }
        return true;
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;Hardware.Under(g,this);g.SmoothingMode=SmoothingMode.AntiAlias;
        float k=DeviceDpi/96f,y=Height*.5f,span=Width-2*Pad,x=Pad+span*(Value-Minimum)/(Maximum-Minimum);
        bool active=Enabled&&(drag||hot||Focused);
        using(var track=new Pen(Enabled?Night.Hex(0x787878):Night.Hex(0xa9aaaa),5*k){StartCap=LineCap.Round,EndCap=LineCap.Round})
            g.DrawLine(track,Pad,y,Width-Pad,y);
        if(Enabled&&x>Pad){
            using(var b=new LinearGradientBrush(new PointF(Pad,y),new PointF(x,y),Night.Hex(0x292929),Night.Hex(0x454545)))
            using(var p=new Pen(b,5*k){StartCap=LineCap.Round,EndCap=LineCap.Round})g.DrawLine(p,Pad,y,x,y);
        }
        if(Maximum==3)for(int i=0;i<=6;i++)Surface.Dot(g,Pad+span*i/6,y,1.4f*k,Enabled?Surface.Graphite:Night.Hex(0x696969));
        if(active)Surface.Dot(g,x,y,11*k,Color.FromArgb(65,Surface.Signal));
        Surface.Dot(g,x,y,(active?7.6f:6.7f)*k,Enabled?Surface.Signal:Night.Hex(0x9b9b9b));
        Surface.Dot(g,x,y,(active?5.5f:4.7f)*k,Enabled?Color.White:Night.Dim);
    }
}

sealed class VoiceCard:Button {
    static readonly Color[] tones={Surface.Signal,Surface.Warning,Surface.Slate,Night.Green,Surface.Slate,Surface.Signal,Surface.Warning,Surface.Signal,Night.Green};
    readonly int index;
    bool hot,down;
    internal bool Chosen;
    internal float Energy;
    internal VoiceCard(int i){
        index=i;
        FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;UseVisualStyleBackColor=false;
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.Opaque|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        BackColor=Night.Base;Font=Typefaces.Medium(10.5f);Cursor=Cursors.Hand;
    }
    protected override void OnMouseEnter(EventArgs e){hot=true;Invalidate();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){hot=down=false;Invalidate();base.OnMouseLeave(e);}
    protected override void OnMouseDown(MouseEventArgs e){down=true;Invalidate();base.OnMouseDown(e);}
    protected override void OnMouseUp(MouseEventArgs e){down=false;Invalidate();base.OnMouseUp(e);}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;Hardware.Under(g,this);
        float k=DeviceDpi/96f;
        var tone=tones[index];
        var r=new RectangleF(1,1,Width-2,Height-2);
        if(Chosen)Surface.Tint(g,r,9*k,Night.Hex(0x303132),Hardware.Display,Color.Black);
        else Hardware.Key(g,r,9*k,down,hot||Focused&&ShowFocusCues);
        if(Chosen)Surface.Tick(g,Width-15*k,17*k,k,Hardware.Orange);
        float y=Height/2f;
        Surface.Dot(g,23*k,y,15*k,Color.FromArgb(26,tone));
        using(var pen=new Pen(Chosen?Hardware.Orange:Night.Dim,2*k){StartCap=LineCap.Round,EndCap=LineCap.Round}){
            for(int i=-2;i<=2;i++){
                float x=(23+i*3.6f)*k;
                float half=(float)((3-Math.Abs(i))*(1.65+.78*Math.Sin(2*index+2.3*i))+.35);
                if(Chosen&&Energy>0)half=half*.65f+Energy*(6-Math.Abs(i));
                g.DrawLine(pen,x,y-half*k,x,y+half*k);
            }
        }
        var lines=Text.Split('\n');
        int left=(int)(46*k);
        Surface.Label(g,lines[0],Font,new Rectangle(left,(int)(y-21*k),Width-left-(int)(9*k),(int)(22*k)),Chosen?Color.White:Night.Ink);
        if(lines.Length>1)using(var hint=Pane.Face(8.4f))
            Surface.Label(g,lines[1],hint,new Rectangle(left,(int)(y+1*k),Width-left-(int)(4*k),(int)(19*k)),Chosen?Color.Silver:Surface.Muted);
    }
}
}
