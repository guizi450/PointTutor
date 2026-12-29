using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PointTutor {
static class Brand {
    static readonly int[] colors={0x272829,0x272829,0xff620b,0x272829,0x272829};
    static readonly int[] lengths={14,24,32,20,12};
    static Icon icon;
    internal static Icon Icon {
        get{
            if(icon==null){
                using(var data=typeof(Brand).Assembly.GetManifestResourceStream("PointTutor.ico"))
                    icon=new Icon(data,SystemInformation.IconSize);
            }
            return icon;
        }
    }
    internal static void Draw(Graphics g,float x,float y,float height){
        float k=height/32f;
        for(int i=0;i<colors.Length;i++){
            float center=x+(i-2)*6*k,half=(lengths[i]-4)*k*.5f;
            using(var p=new Pen(Night.Hex(colors[i]),4*k){StartCap=LineCap.Round,EndCap=LineCap.Round})
                g.DrawLine(p,center,y-half,center,y+half);
        }
    }
    internal static Bitmap Tile(int size){
        var bmp=new Bitmap(size,size);
        using(var g=Graphics.FromImage(bmp)){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            using(var shape=Night.Round(new RectangleF(0,0,size,size),size*.23f))
            using(var ground=new SolidBrush(Night.Base))g.FillPath(ground,shape);
            Draw(g,size*.5f,size*.5f,size<=20?size*.84f:size*.76f);
        }
        return bmp;
    }
}
}
