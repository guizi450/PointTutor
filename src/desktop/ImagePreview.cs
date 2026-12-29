using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace PointTutor {
sealed class ImagePreview:Form{
    readonly Panel viewport=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=Night.Base};
    readonly PictureBox picture=new PictureBox{SizeMode=PictureBoxSizeMode.StretchImage,BackColor=Color.White};
    readonly Label scaleLabel=new Label{AutoSize=false,Width=90,Height=34,TextAlign=ContentAlignment.MiddleCenter};
    readonly Bitmap original,located;
    readonly Button toggle;
    double scale=1;
    bool marked;
    internal double ZoomFactor=>scale;
    static Bitmap Decode(byte[] data){
        if(data==null)return null;
        using(var ms=new MemoryStream(data))using(var i=Image.FromStream(ms))return new Bitmap(i);
    }
    internal ImagePreview(Material material){
        original=Decode(material.PreviewImage??material.Jpeg);
        if(original==null)throw new InvalidOperationException(Locale.T("没有图片"));
        located=material.PreviewImage!=null&&material.Jpeg!=null&&!string.IsNullOrWhiteSpace(material.TargetHint)&&material.ImageMime=="image/png"?Decode(material.Jpeg):null;
        Icon=Brand.Icon;HandleCreated+=(s,e)=>Night.Title(this);ForeColor=Night.Ink;
        Text=Locale.T("原图预览 · ")+material.Scope;Font=Pane.Face(10);
        StartPosition=FormStartPosition.CenterParent;MinimumSize=new Size(624,360);
        Width=Math.Max(700,Math.Min(1250,original.Width+85));Height=Math.Max(450,Math.Min(900,original.Height+110));
        var toolbar=new FlowLayoutPanel{Dock=DockStyle.Top,Height=58,Padding=new Padding(12,9,12,9),WrapContents=false,BackColor=Night.Card};
        Button Add(string name,int width,Action action){var b=new SoftButton{Text=name,Width=width,Height=34,Font=Typefaces.Medium(9.5f),ForeColor=Night.Ink};b.Click+=(s,e)=>action();toolbar.Controls.Add(b);return b;}
        Add(Locale.T("缩小 −"),80,()=>Zoom(scale/1.25));
        toolbar.Controls.Add(scaleLabel);
        Add(Locale.T("放大 +"),80,()=>Zoom(scale*1.25));
        Add("100%",76,()=>Zoom(1));
        Add(Locale.T("适应窗口"),100,Fit);
        toggle=Add(Locale.T("显示定位"),108,()=>{
            marked=!marked;picture.Image=marked?located:original;
            toggle.Text=marked?Locale.T("隐藏定位"):Locale.T("显示定位");Zoom(scale);
        });toggle.Enabled=located!=null;
        viewport.Controls.Add(picture);Controls.Add(viewport);Controls.Add(toolbar);
        picture.Image=original;picture.Cursor=Cursors.SizeAll;
        Point origin=Point.Empty,scroll=Point.Empty;bool drag=false;
        picture.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left){drag=true;origin=Cursor.Position;scroll=new Point(-viewport.AutoScrollPosition.X,-viewport.AutoScrollPosition.Y);picture.Capture=true;}};
        picture.MouseMove+=(s,e)=>{if(drag){Point now=Cursor.Position;viewport.AutoScrollPosition=new Point(Math.Max(0,scroll.X+origin.X-now.X),Math.Max(0,scroll.Y+origin.Y-now.Y));}};
        picture.MouseUp+=(s,e)=>{drag=false;picture.Capture=false;};
        MouseWheel+=(s,e)=>Zoom(scale*Math.Pow(1.15,e.Delta/120.0));
        viewport.Resize+=(s,e)=>Center();
        Shown+=(s,e)=>Fit();KeyPreview=true;
        KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape)Close();else if(e.KeyCode==Keys.Add||e.KeyCode==Keys.Oemplus)Zoom(scale*1.25);else if(e.KeyCode==Keys.Subtract||e.KeyCode==Keys.OemMinus)Zoom(scale/1.25);};
        FormClosed+=(s,e)=>{picture.Image=null;original.Dispose();located?.Dispose();};
    }
    void Center(){
        if(picture.Image==null)return;
        int x=picture.Width<viewport.ClientSize.Width?(viewport.ClientSize.Width-picture.Width)/2:0;
        int y=picture.Height<viewport.ClientSize.Height?(viewport.ClientSize.Height-picture.Height)/2:0;
        picture.Location=new Point(x+viewport.AutoScrollPosition.X,y+viewport.AutoScrollPosition.Y);
        viewport.AutoScrollMinSize=new Size(picture.Width,picture.Height);
    }
    internal void Zoom(double factor){
        scale=Math.Max(.1,Math.Min(8,factor));
        if(picture.Image==null)return;
        picture.Size=new Size(Math.Max(1,(int)Math.Round(picture.Image.Width*scale)),Math.Max(1,(int)Math.Round(picture.Image.Height*scale)));
        viewport.AutoScrollPosition=Point.Empty;Center();scaleLabel.Text=Math.Round(scale*100)+"%";
    }
    internal void Fit(){
        if(picture.Image!=null)Zoom(Math.Min((viewport.ClientSize.Width-16)/(double)picture.Image.Width,(viewport.ClientSize.Height-16)/(double)picture.Image.Height));
    }
}
}
