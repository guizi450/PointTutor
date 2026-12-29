using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PointTutor {
static class Night {
    public static readonly Color Base=Hex(0xdadbdc),Card=Hex(0xf4f4f2),Field=Hex(0xefefed),
        Edge=Hex(0x9c9d9d),Ink=Hex(0x191a1b),Dim=Hex(0x494b4d),Accent=Hex(0x9a3800),Green=Hex(0x254a36);
    public static Color Hex(int rgb)=>Color.FromArgb(255,Color.FromArgb(rgb));
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int key,ref int val,int size);
    public static void Title(Form form){
        try{int v=0;if(DwmSetWindowAttribute(form.Handle,20,ref v,4)!=0)DwmSetWindowAttribute(form.Handle,19,ref v,4);
        v=ColorTranslator.ToWin32(Base);DwmSetWindowAttribute(form.Handle,35,ref v,4);}catch(EntryPointNotFoundException){}
    }
    public static GraphicsPath Round(RectangleF r,float radius){
        var p=new GraphicsPath();
        float d=Math.Min(2*radius,Math.Min(r.Width,r.Height));
        p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);
        p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);
        p.CloseFigure();return p;
    }
    public static void Plate(Graphics g,RectangleF r,float radius,Color fill,Color line){
        using(var p=Round(r,radius))using(var b=new SolidBrush(fill))using(var pen=new Pen(line)){
            g.FillPath(b,p);g.DrawPath(pen,p);
        }
    }
    public static void Glyph(Graphics g,string s,Rectangle r,float pt,Color c){
        using(var f=new Font("Segoe MDL2 Assets",pt))
            TextRenderer.DrawText(g,s,f,r,c,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.NoPadding);
    }
}
sealed class SoftButton:Button {
    internal string IconText="",Prefix="";
    internal bool Arrow,Primary,Quiet;
    internal VoicePulse Pulse;
    bool hot,down;
    public SoftButton(){
        FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.Opaque|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        BackColor=Night.Base;ForeColor=Night.Ink;Cursor=Cursors.Hand;UseVisualStyleBackColor=false;
    }
    protected override void OnMouseEnter(EventArgs e){hot=true;Invalidate();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){hot=down=false;Invalidate();base.OnMouseLeave(e);}
    protected override void OnMouseDown(MouseEventArgs e){down=true;Invalidate();base.OnMouseDown(e);}
    protected override void OnMouseUp(MouseEventArgs e){down=false;Invalidate();base.OnMouseUp(e);}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        // ButtonBase skips the background pass for flat buttons. A reused
        // buffered surface may still contain another button's text and corners.
        Hardware.Under(g,this);
        float k=DeviceDpi/96f;
        var rect=new RectangleF(1,1,Width-2,Height-2);
        bool transport=Parent is Desk&&(Primary||Text==Locale.T("重听")||Text==Locale.T("停止"));
        if(Quiet&&Primary){
            Hardware.Key(g,rect,8*k,true,hot||Focused&&ShowFocusCues);
            Surface.Dot(g,20*k,Height/2f,4*k,Hardware.Orange);
        }else if(!Quiet||hot||down||Focused&&ShowFocusCues)
            Hardware.Key(g,rect,Math.Min(8*k,Height*.26f),down,hot||Focused&&ShowFocusCues,Primary&&!transport);
        if(down)g.TranslateTransform(0,k);
        Color c=Enabled?ForeColor:Color.Gray;
        int margin=(int)(k*5),icon=IconText==""?0:(int)(k*22),pre=Prefix==""?0:(int)(k*34);
        int room=Width-2*margin-pre-(Arrow?(int)(16*k):0)-icon;
        const TextFormatFlags flags=TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix;
        if(Pulse!=null){
            Pulse.Draw(g,Width*.31f,Height*.5f,Math.Min(k,Width/235f),.78f,true);
            TextRenderer.DrawText(g,Locale.T("结束收音"),Font,new Rectangle(Width*59/100,0,Width*38/100,Height),c,flags|TextFormatFlags.HorizontalCenter);
            return;
        }
        int tw=Math.Min(room,TextRenderer.MeasureText(g,Text,Font,new Size(3000,Height),TextFormatFlags.SingleLine|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix).Width);
        int x=(Width-tw-icon-pre-(Arrow?(int)(15*k):0))/2;
        if(transport&&icon>0){
            float y=Height/2f,mid=x+8*k;
            Hardware.Well(g,mid,y,Math.Min(14*k,Height*.36f));
            if(Primary)Surface.Dot(g,mid,y,8*k,Hardware.Orange);
            else if(Text==Locale.T("停止"))g.FillRectangle(Brushes.DimGray,mid-5*k,y-5*k,10*k,10*k);
            else g.FillPolygon(Brushes.DimGray,new[]{new PointF(mid-3*k,y-6*k),new PointF(mid+6*k,y),new PointF(mid-3*k,y+6*k)});
            x+=icon+3;
        }
        else if(icon>0){Night.Glyph(g,IconText,new Rectangle(x-(int)(2*k),0,icon,Height),Font.Size+1,c);x+=icon;}
        if(pre>0){
            using(var f=Pane.Face(9))TextRenderer.DrawText(g,Prefix,f,new Rectangle(x,0,pre,Height),Night.Dim,flags);
            x+=pre;
        }
        TextRenderer.DrawText(g,Text,Font,new Rectangle(x,0,tw+2,Height),c,flags);
        if(Arrow){
            float a=x+tw+9*k,y=Height/2f;
            using(var p=new Pen(Night.Dim,1.5f*k))g.DrawLines(p,new[]{new PointF(a-4*k,y-2*k),new PointF(a,y+2*k),new PointF(a+4*k,y-2*k)});
        }
    }
}
sealed class Switch:CheckBox {
    public Switch(){Cursor=Cursors.Hand;DoubleBuffered=true;BackColor=Night.Base;SetStyle(ControlStyles.Opaque|ControlStyles.ResizeRedraw,true);}
    protected override void OnPaint(PaintEventArgs e){
        float k=DeviceDpi/96f;var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        Hardware.Under(g,this);
        var c=!Enabled?Night.Hex(0x999999):Checked?Night.Hex(0xf2680d):Night.Hex(0x626364);
        Night.Plate(g,new RectangleF(Width-36*k,Height/2f-10*k,35*k,20*k),10*k,c,c);
        g.FillEllipse(Brushes.White,Width-(Checked?19:33)*k,Height/2f-8*k,16*k,16*k);
        if(Text.Length>0)TextRenderer.DrawText(g,Text,Font,new Rectangle(0,0,Width-(int)(44*k),Height),Focused?Night.Accent:Night.Ink,TextFormatFlags.VerticalCenter|TextFormatFlags.Right|TextFormatFlags.NoPadding);
    }
}
sealed class Tile:Panel {
    public Tile(){DoubleBuffered=true;ResizeRedraw=true;BackColor=Night.Base;}
    internal void Draw(Graphics g){
        g.SmoothingMode=SmoothingMode.AntiAlias;Hardware.Under(g,this);
        Hardware.Frost(g,new RectangleF(1,1,Width-2,Height-2),18*DeviceDpi/96f);
    }
    protected override void OnPaintBackground(PaintEventArgs e){Draw(e.Graphics);}
}
sealed class MaterialPreview:PictureBox {
    public MaterialPreview(){SizeMode=PictureBoxSizeMode.Zoom;DoubleBuffered=true;ResizeRedraw=true;}
    protected override void OnPaintBackground(PaintEventArgs e){
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;Hardware.Under(g,this);
        if(Width<3||Height<3)return;
        if(Image==null){
            float k=DeviceDpi/96f,d=Math.Min(Width-4,Math.Min(Height-4,58*k));
            Hardware.Well(g,Width/2f,Height/2f,d*.46f);
        }else Night.Plate(g,new RectangleF(1,1,Width-2,Height-2),DeviceDpi/9f,Night.Field,Color.Transparent);
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;
        if(Image==null||Width<3||Height<3){base.OnPaint(e);return;}
        var state=g.Save();
        float scale=Math.Min(Width/(float)Image.Width,Height/(float)Image.Height);
        float w=Image.Width*scale,h=Image.Height*scale;
        using(var path=Night.Round(new RectangleF((Width-w)*.5f,(Height-h)*.5f,w,h),DeviceDpi/10f)){
            g.SetClip(path,System.Drawing.Drawing2D.CombineMode.Intersect);base.OnPaint(e);
        }
        g.Restore(state);
    }
}
sealed class Welcome:Control {
    public Welcome(){ResizeRedraw=true;DoubleBuffered=true;BackColor=Night.Card;}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        float k=DeviceDpi/96f,h=Height/k;
        int y=Height/2;
        if(h>120){
            int offset=(int)(Math.Min(65,Math.Max(36,h*.22))*k);
            float radius=Math.Min(48,h*.145f)*k;
            float cx=Width*.5f,cy=y-offset;
            Hardware.Well(g,cx,cy,radius);
            using(var ticks=new Pen(Color.Gray,k)){
                for(int i=0;i<32;i++){
                    double t=Math.PI*i/16;
                    float dx=(float)Math.Cos(t),dy=(float)Math.Sin(t);
                    float start=radius+3*k,end=start+(i%4==0?4:2)*k;
                    g.DrawLine(ticks,cx+dx*start,cy+dy*start,cx+dx*end,cy+dy*end);
                }
            }
            Night.Glyph(g,"\uE7C9",new Rectangle((int)(cx-radius),(int)(cy-radius),(int)(radius*2),(int)(radius*2)),Math.Min(25,radius/k*.73f),Night.Ink);
            y+=offset- (int)(5*k);
        }
        const TextFormatFlags align=TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter;
        using(var font=Pane.Face(h<85?10.5f:12,true))
            TextRenderer.DrawText(g,Locale.T("想了解屏幕上的哪一处？"),font,new Rectangle(0,y-(int)(25*k),Width,(int)(27*k)),Night.Ink,align);
        using(var font=Pane.Face(9.5f))
            TextRenderer.DrawText(g,Text,font,new Rectangle(0,y+(int)(3*k),Width,(int)(24*k)),Night.Dim,align);
    }
}
sealed class Ribbon:Panel {
    double phase,energy;
    string caption=Locale.T("准备就绪");
    bool listening,speaking,working;
    public Ribbon(){DoubleBuffered=true;ResizeRedraw=true;BackColor=Night.Base;AccessibleRole=AccessibleRole.Graphic;}
    public void Frame(string title,int level,bool input,bool busy){
        string next=input?Locale.T("正在听"):level>=0?Locale.T("正在朗读"):title;
        if(next!=caption){caption=next;AccessibleName=caption;}
        listening=input;speaking=level>=0;working=busy;
        double target=Math.Max(0,level)/100d;
        energy+=(target-energy)*(target>energy?.65:.2);
        phase+=speaking||input?.11+energy*.12:busy?.09:.034;
        Invalidate();
    }
    static readonly string alphabet="ABCDEFGHIJKLMNOPQRSTUVWXYZ";
    static readonly string[] dots={
        "0E11111F111111","1E11111E11111E","0F10101010100F","1E11111111111E","1F10101E10101F","1F10101E101010",
        "0F10101711110F","1111111F111111","1F04040404041F","0702020212120C","11121418141211","1010101010101F",
        "111B1515111111","11191513111111","0E11111111110E","1E11111E101010","0E11111115120D","1E11111E141211",
        "0F10100E01011E","1F040404040404","1111111111110E","11111111110A04","1111111515150A","11110A040A1111","11110A04040404","1F01020408101F"
    };
    static void TextDots(Graphics g,string text,float x,float y,float step){
        foreach(char c in text){
            string mask=dots[alphabet.IndexOf(c)];
            for(int row=0;row<7;row++){
                int bits=Convert.ToInt32(mask.Substring(row*2,2),16);
                for(int col=0;col<5;col++)if((bits&(16>>col))!=0)
                    g.FillEllipse(Brushes.White,x+col*step,y+row*step,step*.73f,step*.73f);
            }
            x+=step*6;
        }
    }
    protected override void OnPaint(PaintEventArgs e){
        if(Width<30||Height<30)return;
        var g=e.Graphics;float k=DeviceDpi/96f;
        g.SmoothingMode=SmoothingMode.AntiAlias;Hardware.Under(g,this);
        int grille=Height>135*k?(int)Math.Min(58*k,Height*.30):0;
        int h=Height-grille;
        float radius=Math.Min(28*k,h*.21f);
        Night.Plate(g,new RectangleF(1,1,Width-2,h-2),radius,Night.Hex(0x454646),Color.White);
        Surface.Tint(g,new RectangleF(4,4,Width-8,h-8),radius-2,Night.Hex(0x1b1c1d),Night.Hex(0x08090a),Color.Black,61f);
        float left=24*k,cy=h*.5f;
        string status=listening?"LISTEN":speaking?"SPEAK":working?"THINK":caption==Locale.T("已停止")?"STOP":caption.Contains(Locale.T("需要"))||caption.Contains(Locale.T("密钥"))||caption.Contains(Locale.T("失败"))?"CHECK":caption.StartsWith(Locale.T("正在"))?"WAIT":"READY";
        float step=Math.Min(Width*.34f/(status.Length*6),Math.Min(h*.045f,6*k));
        if(h>108*k){
            Surface.Dot(g,left+3*k,20*k,3*k,Hardware.Orange);
            using(var f=Typefaces.Medium(7.7f))Surface.Label(g,"PT   /   01     +     AUDIO",f,new Rectangle((int)(left+13*k),(int)(10*k),Width/2,(int)(20*k)),Color.Silver);
        }
        TextDots(g,status,left,cy-step*3.6f-(h>108*k?0:8*k),step);
        using(var f=Pane.Face(10,true))Surface.Label(g,caption,f,new Rectangle((int)left,(int)(cy+step*3.5f+(h>108*k?5:-4)*k),(int)(Width*.42),(int)(24*k)),Color.White);
        float start=Width*.46f,end=Width-left,pitch=Math.Max(5*k,(end-start)/65);
        int cols=(int)((end-start)/pitch),rows=Math.Max(3,Math.Min(18,(int)((cy-12*k)/pitch)));
        using(var off=new SolidBrush(Color.FromArgb(23,255,255,255)))
        using(var light=new SolidBrush(Hardware.Orange)){
            for(int i=0;i<cols;i++){
                double x=(i+.5)/cols;
                double v=.27+.36*Math.Pow(Math.Sin(x*11-phase),2)+.35*Math.Pow(Math.Cos(phase*1.65+x*23),2);
                int power=(int)Math.Round(rows*Math.Sin(x*Math.PI)*v*(.26+energy*.88+(working?.16:0)));
                for(int j=-rows;j<=rows;j++){
                    float d=pitch*.57f;
                    var brush=Math.Abs(j)>power?off:Math.Abs(j)>rows*.61?light:Brushes.White;
                    g.FillEllipse(brush,start+pitch*i,cy+j*pitch-d/2,d,d);
                }
            }
        }
        if(grille>0){
            float sep=grille>48*k?9*k:8*k;
            Hardware.Grille(g,new RectangleF(9*k,h+5*k,Width-18*k,grille-9*k),sep);
        }
    }
}
}
