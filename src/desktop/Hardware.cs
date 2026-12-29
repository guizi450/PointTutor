using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PointTutor {
// A shared grain tile keeps the brushed metal continuous across child windows.
static class Hardware {
    internal static readonly Color Orange=Night.Hex(0xff620b),Display=Night.Hex(0x101112);
    static readonly Bitmap stock=Metal();
    static Bitmap Metal(){
        var b=new Bitmap(288,288);
        var rng=new Random(75);
        for(int y=0;y<b.Height;y++){
            int grain=rng.Next(-2,3);
            for(int x=0;x<b.Width;x++){
                int n=220+grain+rng.Next(-8,9);
                b.SetPixel(x,y,Color.FromArgb(n,n+1,n+2));
            }
        }
        return b;
    }
    internal static void Ground(Graphics g,Control c){
        if(c.Width<1||c.Height<1)return;
        using(var t=new TextureBrush(stock))g.FillRectangle(t,c.ClientRectangle);
        using(var sheen=new LinearGradientBrush(c.ClientRectangle,Color.FromArgb(70,Color.White),Color.FromArgb(17,Color.Black),66f))
            g.FillRectangle(sheen,c.ClientRectangle);
    }
    internal static void Grille(Graphics g,RectangleF r,float step){
        int cols=(int)(r.Width/step),rows=(int)(r.Height/step);
        using(var black=new SolidBrush(Night.Hex(0x343536)))
        using(var rim=new SolidBrush(Color.FromArgb(210,Color.White))){
            for(int j=0;j<rows;j++)for(int i=0;i<cols;i++){
                float d=step*.43f,x=r.X+(r.Width-(cols-1)*step-d)/2+i*step,y=r.Y+(r.Height-(rows-1)*step-d)/2+j*step;
                g.FillEllipse(rim,x,y+d*.31f,d,d);
                g.FillEllipse(black,x,y,d,d);
            }
        }
    }
    internal static void Key(Graphics g,RectangleF r,float radius,bool pressed=false,bool hot=false,bool orange=false){
        if(r.Width<3||r.Height<3)return;
        var top=orange?Night.Hex(0xff8d39):hot?Color.White:Night.Hex(0xf6f6f5);
        var bottom=orange?Night.Hex(0xf95a00):Night.Hex(0xcacbcb);
        Night.Plate(g,r,radius,Night.Hex(0x818283),Night.Hex(0x878889));
        r.Height-=pressed?1:2;r.Y+=pressed?1:0;
        Surface.Tint(g,r,radius,pressed?bottom:top,pressed?top:bottom,hot?Night.Ink:Night.Hex(0x98999a),90f);
    }
    internal static void Well(Graphics g,float x,float y,float radius){
        Surface.Tint(g,new RectangleF(x-radius,y-radius,2*radius,2*radius),radius,Night.Hex(0xbcbdbd),Color.White,Color.FromArgb(32,Color.Black),55f);
    }
    internal static void Under(Graphics g,Control c){
        var state=g.Save();
        g.TranslateTransform(-c.Left,-c.Top);
        if(c.Parent is Pane pane){
            Ground(g,pane);
            pane.PaintLayer(g,c.Bounds);
        }else if(c.Parent is Tile tile)tile.Draw(g);
        else g.Clear(c.Parent?.BackColor??Night.Base);
        g.Restore(state);
    }
    internal static void Frost(Graphics g,RectangleF r,float radius){
        Surface.Tint(g,r,Math.Min(radius,11),Color.FromArgb(84,Color.White),Color.FromArgb(22,Color.White),Night.Hex(0xa6a7a8),85f);
    }
}

partial class Pane {
    internal virtual void PaintLayer(Graphics g,Rectangle clip){}
    protected override void OnPaintBackground(PaintEventArgs e){
        Hardware.Ground(e.Graphics,this);
        e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
        PaintLayer(e.Graphics,e.ClipRectangle);
    }
}
partial class Sheet {
    protected Rectangle Box(int x,int y,int w,int h)=>new Rectangle(Px(x)+AutoScrollPosition.X,Px(y)+AutoScrollPosition.Y,Px(w),Px(h));
    protected void Card(Graphics g,int x,int y,int w,int h,int radius=19)=>Hardware.Frost(g,Box(x,y,w,h),Px(radius));
    protected TextBox Field(string title,string value,int x,int y,int w,int h=42,bool multi=false){
        var field=Put(new TextBox{Text=value,Font=Face(10.5f),AccessibleName=title,Multiline=multi,AcceptsReturn=multi,AutoSize=false},
            x+13,y+10,w-26,h-20);
        field.BorderStyle=BorderStyle.None;field.BackColor=Night.Hex(0xf6f6f4);
        field.GotFocus+=(s,e)=>Invalidate();field.LostFocus+=(s,e)=>Invalidate();
        return field;
    }
    protected override void OnPaintBackground(PaintEventArgs e){
        base.OnPaintBackground(e);
        foreach(Control c in Controls)if(c is TextBox field&&field.Visible){
            var r=field.Bounds;r.Inflate(Px(13),Px(10));
            Night.Plate(e.Graphics,r,Px(13),field.BackColor,field.Focused?Night.Accent:Night.Hex(0x9b9d9e));
        }
    }
}
}
