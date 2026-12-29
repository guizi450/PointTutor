using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using System.Windows.Forms.Integration;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WpfMath;
using WpfMath.Parsers;
using W=System.Windows;
using UI=System.Windows.Controls;
namespace PointTutor {
sealed class MathView : ElementHost {
    readonly UI.RichTextBox box;
    readonly Dictionary<string,BitmapSource> cache=new Dictionary<string,BitmapSource>();
    readonly bool dark;
    public MathView(bool dark=false){
        this.dark=dark;
        box=new UI.RichTextBox{
            IsReadOnly=true,IsReadOnlyCaretVisible=false,IsUndoEnabled=false,AcceptsReturn=false,
            BorderThickness=new W.Thickness(0),Padding=new W.Thickness(0),
            Background=dark?new SolidColorBrush(Color.FromRgb(Night.Card.R,Night.Card.G,Night.Card.B)):Brushes.White,
            Foreground=new SolidColorBrush(dark?Color.FromRgb(25,26,27):Color.FromRgb(21,43,51)),
            FontFamily=Typefaces.Document(),FontSize=15.4,
            VerticalScrollBarVisibility=UI.ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=UI.ScrollBarVisibility.Disabled
        };
        box.Document.PagePadding=new W.Thickness(0,2,1,2);
        Child=box;
    }
    BitmapSource OnTheme(BitmapSource src){
        if(!dark||src==null)return src;
        var b=new FormatConvertedBitmap(src,PixelFormats.Bgra32,null,0);
        int stride=b.PixelWidth*4;
        var pixels=new byte[b.PixelHeight*stride];b.CopyPixels(pixels,stride,0);
        for(int i=0;i<pixels.Length;i+=4){
            pixels[i+3]=(byte)(pixels[i+3]*(255-pixels[i+1])/255);
            pixels[i]=28;pixels[i+1]=27;pixels[i+2]=26;
        }
        var result=BitmapSource.Create(b.PixelWidth,b.PixelHeight,96,96,PixelFormats.Bgra32,null,pixels,stride);
        result.Freeze();return result;
    }
    internal static BitmapSource Formula(string tex,bool display){
        if(string.IsNullOrWhiteSpace(tex)||tex.Length>600)return null;
        if(Regex.IsMatch(tex,@"\\(?:input|include|includegraphics|url|href|color|def|newcommand|rule|hspace|vspace|kern|raisebox|scalebox|resizebox|unicode)\b"))return null;
        int depth=0;
        foreach(char ch in tex){
            if(ch=='{'&&++depth>24)return null;
            if(ch=='}'&&--depth<0)return null;
        }
        if(depth!=0)return null;
        const string greek="αβγδεζηθικλμνξοπρστυφχψωΓΔΘΛΞΠΣΦΨΩ";
        string[] names="alpha beta gamma delta epsilon zeta eta theta iota kappa lambda mu nu xi o pi rho sigma tau upsilon phi chi psi omega Gamma Delta Theta Lambda Xi Pi Sigma Phi Psi Omega".Split(' ');
        tex=Regex.Replace(tex,"["+greek+"]",m=>m.Value=="ο"?"o":@"\"+names[greek.IndexOf(m.Value[0])]+" ");
        tex=tex.Replace("∈",@"\in ").Replace("∑",@"\sum ").Replace("≤",@"\leq ").Replace("≥",@"\geq ").Replace("×",@"\times ").Replace("−","-");
        tex=Regex.Replace(tex,@"\\(mathcal|mathbf|mathrm|mathbb)\s+([a-zA-Z])",@"\$1{$2}");
        tex=tex.Replace(@"\dfrac",@"\frac").Replace(@"\tfrac",@"\frac").Replace(@"\displaystyle","").Replace(@"\boldsymbol",@"\mathbf").Replace(@"\mathbf",@"\mathrm").Replace(@"\!", "").Replace(@"\,", " ").Replace(@"\;", " ");
        try{
            var formula=WpfTeXFormulaParser.Instance.Parse(tex);
            var png=formula.RenderToPng(display?42:36,2,3,"Cambria Math");
            using(var stream=new MemoryStream(png)){
                var b=new BitmapImage();b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;b.StreamSource=stream;b.EndInit();b.Freeze();
                return b;
            }
        }catch{return null;}
    }
    internal void Render(string text,bool final){
        double offset=box.VerticalOffset;
        var p=new Paragraph{Margin=new W.Thickness(0),LineHeight=23};
        int count=0;bool afterBlock=false;
        foreach(var part in MathText.Parts(text,!final)){
            if(!part.Math){
                string raw=afterBlock?part.Text.TrimStart():part.Text;
                if(raw.Length!=0){p.Inlines.Add(new Run(raw));afterBlock=false;}
                continue;
            }
            if(part.Open&&!final){p.Inlines.Add(new Run("…"){Foreground=Brushes.Gray});continue;}
            string tex=part.Text.Trim();
            if(tex=="")continue;
            bool block=part.Block||tex.Contains(@"\sum")||tex.Contains(@"\frac");
            var key=(block?"B":"I")+tex;
            if(!cache.TryGetValue(key,out var img)&&count++<64)cache[key]=img=OnTheme(Formula(tex,block));
            if(img==null){
                p.Inlines.Add(new Run(MathText.FormulaWords(tex)){Foreground=dark?Brushes.SaddleBrown:Brushes.Teal});continue;
            }
            double maxWidth=Math.Max(100,Width*96.0/DeviceDpi-38);
            double w=Math.Min(img.PixelWidth/2.0,maxWidth);
            if(block && !afterBlock && p.Inlines.Count!=0)p.Inlines.Add(new LineBreak());
            var image=new UI.Image{Source=img,Width=w,Height=w*img.PixelHeight/img.PixelWidth,
                Margin=new W.Thickness(3,block?4:1,3,block?4:1),Stretch=Stretch.Uniform};
            RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
            p.Inlines.Add(new InlineUIContainer(image){BaselineAlignment=W.BaselineAlignment.Center});
            afterBlock=block;
            if(block)p.Inlines.Add(new LineBreak());
        }
        box.Document.Blocks.Clear();box.Document.Blocks.Add(p);
        if(offset>0)box.ScrollToVerticalOffset(offset);
    }
    internal void Reset(){cache.Clear();box.Document.Blocks.Clear();box.ScrollToHome();}
    internal void Snapshot(string path){
        box.UpdateLayout();
        var b=new RenderTargetBitmap((int)box.ActualWidth,(int)box.ActualHeight,96,96,PixelFormats.Pbgra32);
        b.Render(box);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(b));
        using(var f=File.Create(path))encoder.Save(f);
    }
}
}



