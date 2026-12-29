using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.InteropServices;
namespace PointTutor {
partial class Pane:Form {
    protected static Color Ink=Night.Ink,Sub=Night.Dim,Teal=Night.Hex(0x7257d6),Mint=Night.Hex(0x302945),Fog=Night.Field;
    internal static Font Face(float size=10,bool bold=false)=>Typefaces.Text(size,bold);
    protected Pane(int w,int h,string title){
        AutoScaleDimensions=new SizeF(96,96); AutoScaleMode=AutoScaleMode.Dpi;
        Font=Face();Text=title;Icon=Brand.Icon;BackColor=Night.Base;ForeColor=Ink;HandleCreated+=(s,e)=>Night.Title(this);
        ClientSize=new Size(w,h);StartPosition=FormStartPosition.CenterScreen;
        FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
    }
    protected T Put<T>(T c,int x,int y,int w,int h,Control host=null) where T:Control{
        if(!(this is Desk)&&(c is TextBoxBase||c is ComboBox||c is ListView)){c.BackColor=Night.Field;c.ForeColor=Night.Ink;}
        if(c is ComboBox box)box.FlatStyle=FlatStyle.Flat;
        if(!(this is Desk)&&c is TextBox edit)edit.BorderStyle=BorderStyle.FixedSingle;
        c.Bounds=new Rectangle(x,y,w,h); (host??this).Controls.Add(c);return c;
    }
    protected Label Caption(string s,int x,int y,int w,int h,float size=10,bool bold=false,Color? color=null,Control host=null)=>
        Put(new Label {Text=s,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,Font=Face(size,bold),ForeColor=color==Teal?Night.Accent:color??Ink,BackColor=Color.Transparent},x,y,w,h,host);
    protected Button Btn(string s,int x,int y,int w,int h,Action action,bool primary=false,Control host=null){
        var b=Put(new Button {Text=s,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,Font=Face(9.5f,true),ForeColor=primary?Color.White:Night.Accent,BackColor=primary?Teal:Mint},x,y,w,h,host);
        b.FlatAppearance.BorderSize=0;b.Click+=(_,e)=>action();return b;
    }
}
}
