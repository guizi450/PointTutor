using System;
using System.IO;
using System.Drawing;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.InteropServices;

namespace PointTutor {
// TextRenderer and native edit controls use GDI, Font uses GDI+ and MathView
// uses WPF. Keep all three on the same files without installing system fonts.
static class Typefaces {
    static readonly string Folder=Environment.GetEnvironmentVariable("POINTTUTOR_FONT_DIR")??Path.Combine(ProjectPaths.Runtime,"fonts");
    const uint Private=0x10;
    [DllImport("gdi32.dll",CharSet=CharSet.Unicode)]
    static extern int AddFontResourceEx(string file,uint flags,IntPtr reserved);
    static readonly PrivateFontCollection fonts=new PrivateFontCollection();
    static readonly FontFamily regular=Load("R"),medium=Load("M"),bold=Load("B");
    static FontFamily Load(string suffix){
        string path=Path.Combine(Folder,"OPPOSans-"+suffix+".ttf");
        try{
            if(!File.Exists(path)||AddFontResourceEx(path,Private,IntPtr.Zero)==0)return null;
            fonts.AddFontFile(path);
            return fonts.Families.FirstOrDefault(f=>f.Name=="OPPOSans "+suffix);
        }catch(ArgumentException){return null;}
         catch(IOException){return null;}
         catch(UnauthorizedAccessException){return null;}
    }
    internal static Font Text(float size,bool strong=false){
        var family=strong?bold??medium??regular:regular;
        return family!=null?new Font(family,size,FontStyle.Regular,GraphicsUnit.Point):
            new Font("Microsoft YaHei UI",size,strong?FontStyle.Bold:FontStyle.Regular);
    }
    internal static Font Medium(float size)=>medium!=null?new Font(medium,size,FontStyle.Regular,GraphicsUnit.Point):Text(size);
    internal static System.Windows.Media.FontFamily Document(){
        if(regular==null)return new System.Windows.Media.FontFamily("Microsoft YaHei UI");
        // All weights in this package report 400. A folder lookup picks B first.
        return new System.Windows.Media.FontFamily(new Uri(Folder+@"\"),"./OPPOSans-R.ttf#OPPOSans, Microsoft YaHei UI");
    }
}
}
