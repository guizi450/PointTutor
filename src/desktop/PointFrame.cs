using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace PointTutor {
// The source pixels are copied without drawing over them. Position guides live outside.
sealed class PointFrame {
    internal const int Margin=14;
    internal byte[] Clean,Located,Focus;
    internal string Hint;
    internal static byte[] Png(Bitmap bitmap){
        using(var mem=new MemoryStream()){bitmap.Save(mem,ImageFormat.Png);return mem.ToArray();}
    }
    internal static PointFrame Create(Bitmap original,Point pos){
        int w=original.Width,h=original.Height;
        int x=Math.Max(0,Math.Min(w-1,pos.X)),y=Math.Max(0,Math.Min(h-1,pos.Y));
        int m=Margin,px=x+m,py=y+m;
        byte[] clean=Png(original),located;
        using(var framed=new Bitmap(w+2*m,h+2*m,PixelFormat.Format24bppRgb))
        using(var g=Graphics.FromImage(framed)){
            g.Clear(Color.White);
            // Four short axes exactly aligned with the pointer; no mark enters the screenshot.
            using(var pen=new Pen(Color.FromArgb(205,30,45),2)){
                g.DrawLine(pen,px,1,px,m-3);g.DrawLine(pen,px,m+h+2,px,h+2*m-2);
                g.DrawLine(pen,1,py,m-3,py);g.DrawLine(pen,m+w+2,py,w+2*m-2,py);
            }
            // Draw the original last, guaranteeing no annotation or antialiasing covers it.
            g.DrawImageUnscaled(original,m,m);
            located=Png(framed);
        }
        int fw=Math.Min(600,w),fh=Math.Min(84,h);
        int fx=Math.Max(0,Math.Min(w-fw,x-fw/2)),fy=Math.Max(0,Math.Min(h-fh,y-fh/2));
        byte[] focus;
        using(var detail=new Bitmap(fw,fh,PixelFormat.Format24bppRgb))using(var g=Graphics.FromImage(detail)){
            g.DrawImage(original,new Rectangle(0,0,fw,fh),new Rectangle(fx,fy,fw,fh),GraphicsUnit.Pixel);
            focus=Png(detail);
        }
        return new PointFrame{Clean=clean,Located=located,Focus=focus,
            Hint=$"鼠标精确位置：原截图左上角为 (0,0)，截图 {w}×{h} 像素，目标 (x={x}, y={y})。上传的图在四周加了 {m} 像素空白边框，因此上传图像坐标 (x={px}, y={py})；四边红色短刻度在空白边框，横纵对齐的交点即鼠标目标，正文没有任何覆盖标记。若附两张图，第一张是从原图裁出的目标区域，{fw}×{fh} 像素，鼠标在第一张图的 (x={x-fx}, y={y-fy})，优先识别第一张这个点附近的对象。第二张才是完整上下文。"};
    }
    internal Material Attach(Material material,bool vision){
        material.PreviewImage=Clean;
        material.TargetHint=Hint;
        if(vision){material.Jpeg=Located;material.FocusImage=Focus;material.ImageMime="image/png";}
        return material;
    }
}
}
