using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace PointTutor {
static class Surface {
    internal static readonly Color Panel=Night.Hex(0xf3f3f2),Line=Night.Hex(0x9b9c9c),Muted=Night.Hex(0x505255),
        Signal=Night.Hex(0xe95c00),Graphite=Night.Hex(0x363738),Warning=Night.Hex(0xab3700),Slate=Night.Hex(0x47494b);
    internal static void Clip(Control control,float radius){
        if(control.Width<2||control.Height<2)return;
        using(var path=Night.Round(new RectangleF(0,0,control.Width,control.Height),radius)){
            var old=control.Region;control.Region=new Region(path);old?.Dispose();
        }
    }
    internal static void Label(Graphics g,string text,Font f,Rectangle r,Color color,TextFormatFlags align=TextFormatFlags.Left){
        TextRenderer.DrawText(g,text,f,r,color,TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|
            TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|align);
    }
    internal static void Tint(Graphics g,RectangleF r,float radius,Color left,Color right,Color border,float angle=18f){
        using(var shape=Night.Round(r,radius))
        using(var fill=new LinearGradientBrush(r,left,right,angle))
        using(var outline=new Pen(border)){g.FillPath(fill,shape);g.DrawPath(outline,shape);}
    }
    internal static void Tick(Graphics g,float x,float y,float k,Color color){
        using(var pen=new Pen(color,1.65f*k){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})
            g.DrawLines(pen,new[]{new PointF(x-4*k,y),new PointF(x-k,y+3*k),new PointF(x+4*k,y-3*k)});
    }
    internal static void Dot(Graphics g,float x,float y,float radius,Color color){
        using(var b=new SolidBrush(color))g.FillEllipse(b,x-radius,y-radius,2*radius,2*radius);
    }
}
partial class Sheet:Pane {
    [DllImport("user32.dll")]static extern bool ReleaseCapture();
    [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp);
    protected int Px(int n)=>(int)Math.Round(n*DeviceDpi/96d);
    readonly string heading;
    protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ClassStyle|=0x20000;return cp;}}
    protected Sheet(int w,int h,string title):base(w,h,title+Locale.T(" · 指尖课堂")){
        heading=title;
        FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.CenterParent;
        DoubleBuffered=true;ResizeRedraw=true;ClientSize=new Size(w,h);
        var close=ActionButton("×",w-54,19,32,32,Close);
        close.TabStop=false;close.Font=Face(15);close.ForeColor=Night.Dim;close.AccessibleName=Locale.T("关闭");
        Load+=(s,e)=>{
            var area=Screen.FromControl(Owner??this).WorkingArea;
            if(Height>area.Height-18||Width>area.Width-18){
                AutoScroll=true;AutoScrollMinSize=new Size(Px(w),Px(h));
                ClientSize=new Size(Math.Min(area.Width-18,Px(w)+SystemInformation.VerticalScrollBarWidth),Math.Min(area.Height-18,Px(h)));
            }
            Surface.Clip(this,Px(24));
        };
        Resize+=(s,e)=>Surface.Clip(this,Px(24));
        Scroll+=(s,e)=>Invalidate();
    }
    protected SoftButton ActionButton(string text,int x,int y,int w,int h,Action act,bool primary=false,string glyph=""){
        var b=Put(new SoftButton{Text=text,IconText=glyph,Primary=primary,Font=Typefaces.Medium(10)},x,y,w,h);
        b.Click+=(s,e)=>act();return b;
    }
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);
        if(e.Button==MouseButtons.Left&&e.Y<=Px(66)){ReleaseCapture();SendMessage(Handle,0xa1,(IntPtr)2,IntPtr.Zero);}
    }
    protected override bool ProcessCmdKey(ref Message m,Keys key){
        if(key==Keys.Escape){Close();return true;}
        return base.ProcessCmdKey(ref m,key);
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var path=Night.Round(new RectangleF(.5f,.5f,ClientSize.Width-1,ClientSize.Height-1),Px(24)))
        using(var border=new Pen(Night.Hex(0x777878)))g.DrawPath(border,path);
        int x=AutoScrollPosition.X,y=AutoScrollPosition.Y;
        Brand.Draw(g,x+Px(35),y+Px(35),Px(23));
        using(var font=Face(15,true))Surface.Label(g,heading,font,new Rectangle(x+Px(57),y+Px(13),Px(157),Px(44)),Night.Ink);
    }
}

// A shared list viewport. Keyboard, wheel and thumb dragging use the same offset.
abstract class ListSurface:Control {
    protected int top,hover=-1,selected=-1;
    protected abstract int Count {get;}
    protected int row=34,head=6,inset=6;
    protected int Unit(int n)=>(int)Math.Round(n*DeviceDpi/96d);
    protected int RowHeight=>Unit(row);
    protected int Page=>Math.Max(1,(Height-Unit(head)-Unit(inset))/RowHeight);
    int grab=-1;
    protected ListSurface(){
        DoubleBuffered=true;ResizeRedraw=true;BackColor=Night.Base;TabStop=true;
        Font=Typefaces.Medium(9.5f);
    }
    protected void MoveTo(int index){
        if(Count==0)return;
        selected=Math.Min(Count-1,Math.Max(index,0));
        if(selected<top)top=selected;
        if(selected>=top+Page)top=selected-Page+1;
        Invalidate();
    }
    internal void ScrollTo(int index){
        top=Math.Max(0,Math.Min(index,Count-Page));hover=-1;OnHoverChanged();Invalidate();
    }
    protected override void OnSizeChanged(EventArgs e){base.OnSizeChanged(e);if(IsHandleCreated&&RowHeight>0)ScrollTo(top);}
    protected override void OnMouseWheel(MouseEventArgs e){
        ScrollTo(top-Math.Sign(e.Delta)*3);if(e is HandledMouseEventArgs a)a.Handled=true;base.OnMouseWheel(e);
    }
    Rectangle Thumb {
        get{
            if(Count<=Page)return Rectangle.Empty;
            int track=Height-Unit(head+inset),size=Math.Max(Unit(24),track*Page/Count);
            return new Rectangle(Width-Unit(9),Unit(head)+(track-size)*top/(Count-Page),Unit(4),size);
        }
    }
    protected void DrawThumb(Graphics g){
        var r=Thumb;if(!r.IsEmpty)Night.Plate(g,r,r.Width/2f,grab>=0?Surface.Signal:Night.Hex(0x717171),Color.Transparent);
    }
    int Hit(Point pt){
        int i=(pt.Y-Unit(head))/RowHeight;
        return pt.Y>=Unit(head)&&i<Page&&i+top<Count&&pt.X<Width-Unit(11)?i+top:-1;
    }
    protected override void OnMouseMove(MouseEventArgs e){
        if(grab>=0){
            int range=Math.Max(1,Height-Unit(head+inset)-Thumb.Height);
            ScrollTo((int)Math.Round((double)(Count-Page)*(e.Y-grab-Unit(head))/range));return;
        }
        int i=Hit(e.Location);
        if(i!=hover){hover=i;OnHoverChanged();Invalidate();}
    }
    protected virtual void OnHoverChanged(){}
    protected override void OnMouseLeave(EventArgs e){hover=-1;OnHoverChanged();Invalidate();base.OnMouseLeave(e);}
    protected override void OnMouseDown(MouseEventArgs e){
        if(e.Button!=MouseButtons.Left)return;
        Focus();
        if(Count>Page&&e.X>=Width-Unit(11)){
            if(e.Y>=Thumb.Top&&e.Y<=Thumb.Bottom){grab=e.Y-Thumb.Top;Capture=true;}
            else ScrollTo(top+(e.Y<Thumb.Top?-Page:Page));
            return;
        }
        int i=Hit(e.Location);if(i>=0)Pick(i);
    }
    protected override void OnMouseUp(MouseEventArgs e){grab=-1;Capture=false;Invalidate();}
    protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)grab=-1;base.OnMouseCaptureChanged(e);}
    protected virtual void Pick(int index){MoveTo(index);}
    internal bool Navigate(Keys key){
        switch(key){
            case Keys.Down:MoveTo(selected+1);break;
            case Keys.Up:MoveTo(selected-1);break;
            case Keys.Home:MoveTo(0);break;
            case Keys.End:MoveTo(Count-1);break;
            case Keys.PageUp:MoveTo(selected-Page);break;
            case Keys.PageDown:MoveTo(selected+Page);break;
            case Keys.Enter:if(selected>=0)Pick(selected);break;
            default:return false;
        }
        return true;
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key)=>Navigate(key)||base.ProcessCmdKey(ref msg,key);
}
sealed class ChoiceBox:Control {
    internal readonly List<string> Items=new List<string>();
    internal string Glyph="";
    int index=-1;
    bool hot;
    Popup popup;
    internal event EventHandler SelectedIndexChanged;
    internal int SelectedIndex{
        get=>index;
        set{
            if(value<0||value>=Items.Count)return;
            if(index==value){Text=Items[index];Invalidate();return;}
            index=value;Text=Items[index];Invalidate();SelectedIndexChanged?.Invoke(this,EventArgs.Empty);
        }
    }
    public ChoiceBox(){
        AccessibleRole=AccessibleRole.ComboBox;BackColor=Night.Base;Font=Typefaces.Medium(10);
        DoubleBuffered=true;ResizeRedraw=true;Cursor=Cursors.Hand;TabStop=true;
    }
    protected override void OnMouseEnter(EventArgs e){hot=true;Invalidate();}
    protected override void OnMouseLeave(EventArgs e){hot=false;Invalidate();}
    protected override void OnGotFocus(EventArgs e){Invalidate();base.OnGotFocus(e);}
    protected override void OnLostFocus(EventArgs e){Invalidate();base.OnLostFocus(e);}
    protected override void OnMouseClick(MouseEventArgs e){if(e.Button==MouseButtons.Left){Focus();Open();}base.OnMouseClick(e);}
    protected override void OnMouseWheel(MouseEventArgs e){
        if(Focused){SelectedIndex-=Math.Sign(e.Delta);if(e is HandledMouseEventArgs a)a.Handled=true;}
        base.OnMouseWheel(e);
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        if(key==Keys.Enter||key==Keys.Space||key==Keys.F4||key==(Keys.Alt|Keys.Down)){Open();return true;}
        if(key==Keys.Down||key==Keys.Up){SelectedIndex+=key==Keys.Down?1:-1;return true;}
        return base.ProcessCmdKey(ref msg,key);
    }
    protected override void Dispose(bool disposing){if(disposing)popup?.Dispose();base.Dispose(disposing);}
    internal ListSurface Open(){
        if(Items.Count==0||popup!=null)return null;
        var area=Screen.FromControl(this).WorkingArea;
        int step=(int)Math.Round(34*DeviceDpi/96f),pad=(int)Math.Round(6*DeviceDpi/96f);
        var pos=PointToScreen(Point.Empty);
        int low=area.Bottom-pos.Y-Height-pad,up=pos.Y-area.Top-pad;
        int h=Math.Min(Items.Count,Math.Max(1,Math.Min(10,(Math.Max(up,low)-2*pad)/step)))*step+2*pad;
        popup=new Popup(this,new Size(Width,h));
        popup.Closed+=(s,e)=>{
            var old=(Popup)s;
            popup=null;Invalidate();
            if(IsHandleCreated&&!IsDisposed)BeginInvoke((Action)old.Dispose);else old.Dispose();
        };
        popup.Show(new Point(pos.X,h<=low?pos.Y+Height+pad:pos.Y-h-pad));
        popup?.Start();Invalidate();return popup?.List;
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;Hardware.Under(g,this);
        float k=DeviceDpi/96f;int left=(int)(14*k);
        Hardware.Key(g,new RectangleF(1,1,Width-2,Height-2),8*k,popup!=null,hot||Focused&&ShowFocusCues);
        if(Glyph!=""){
            Night.Glyph(g,Glyph,new Rectangle(left,0,(int)(18*k),Height),10,Night.Accent);
            left+=(int)(26*k);
        }
        Surface.Label(g,Text,Font,new Rectangle(left,0,Width-left-(int)(32*k),Height),Night.Ink);
        float x=Width-18*k,y=Height/2f,d=popup==null?k:-k;
        using(var p=new Pen(Night.Accent,1.6f*k){LineJoin=LineJoin.Round})
            g.DrawLines(p,new[]{new PointF(x-4*k,y-2*d),new PointF(x,y+2*d),new PointF(x+4*k,y-2*d)});
    }
    sealed class Popup:ToolStripDropDown {
        readonly Options options;
        internal ListSurface List=>options;
        internal Popup(ChoiceBox source,Size size){
            AutoSize=false;Padding=Margin=Padding.Empty;Size=size;BackColor=Surface.Panel;
            var host=new ToolStripControlHost(options=new Options(source,this)){
                AutoSize=false,Size=size,Margin=Padding.Empty,Padding=Padding.Empty
            };
            Items.Add(host);
        }
        internal void Start(){Surface.Clip(this,12*DeviceDpi/96f);options.Start();}
        protected override bool ProcessCmdKey(ref Message m,Keys key){
            if(key==Keys.Escape){Close();return true;}
            return options.Navigate(key)||base.ProcessCmdKey(ref m,key);
        }
    }
    sealed class Options:ListSurface {
        readonly ChoiceBox source;
        readonly Popup popup;
        protected override int Count=>source.Items.Count;
        internal Options(ChoiceBox s,Popup p){
            source=s;popup=p;Cursor=Cursors.Hand;BackColor=Surface.Panel;
        }
        internal void Start(){MoveTo(source.SelectedIndex);ScrollTo(selected-Page/2);Focus();}
        protected override void Pick(int i){source.SelectedIndex=i;popup.Close();}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            g.Clear(Surface.Panel);
            Night.Plate(g,new RectangleF(.5f,.5f,Width-1,Height-1),Unit(12),Surface.Panel,Surface.Line);
            for(int i=top;i<Math.Min(Count,top+Page);i++){
                int y=Unit(head)+(i-top)*RowHeight;
                if(i==selected||i==hover)Night.Plate(g,new Rectangle(Unit(6),y,Width-Unit(18),RowHeight-2),Unit(8),i==selected?Night.Hex(0xffd5b5):Night.Field,Color.Transparent);
                Surface.Label(g,source.Items[i],Font,new Rectangle(Unit(15),y,Width-Unit(54),RowHeight-2),i==source.SelectedIndex?Surface.Graphite:Night.Ink);
                if(i==source.SelectedIndex)Surface.Tick(g,Width-Unit(27),y+RowHeight/2,DeviceDpi/96f,Night.Accent);
            }
            DrawThumb(g);
        }
    }
}
}
