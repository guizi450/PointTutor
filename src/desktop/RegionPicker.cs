using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PointTutor {
sealed class RegionPicker : Form {
    readonly Bitmap desktop;
    Point anchor;
    Rectangle selection;
    bool dragging;
    internal bool TextMode { get; private set; }
    [DllImport("dwmapi.dll")] static extern int DwmFlush();

    readonly string hint;
    readonly bool pickWindow;
    internal Rectangle ScreenArea=>new Rectangle(Left+selection.X,Top+selection.Y,selection.Width,selection.Height);
    internal RegionPicker(string instruction=null,bool window=false){
        pickWindow=window;
        hint=instruction??Locale.T("拖动框选，松开语音提问    ·    Shift 松开打字    ·    Esc 或右键取消");
        FormBorderStyle=FormBorderStyle.None;
        StartPosition=FormStartPosition.Manual;
        AutoScaleMode=AutoScaleMode.None;
        ShowInTaskbar=false;
        TopMost=true;
        DoubleBuffered=true;
        Cursor=window?Cursors.Hand:Cursors.Cross;
        Bounds=SystemInformation.VirtualScreen;
        desktop=new Bitmap(Width,Height,PixelFormat.Format32bppRgb);
        try{
            DwmFlush();
            using(var graphics=Graphics.FromImage(desktop))
                graphics.CopyFromScreen(Location,Point.Empty,Size);
        }catch{desktop.Dispose();throw;}
    }
    protected override void Dispose(bool disposing){
        if(disposing)desktop?.Dispose();
        base.Dispose(disposing);
    }
    protected override void OnShown(EventArgs e){
        base.OnShown(e);
        Activate();
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        if((key&Keys.KeyCode)!=Keys.Escape)return base.ProcessCmdKey(ref msg,key);
        DialogResult=DialogResult.Cancel;
        return true;
    }
    protected override void OnMouseDown(MouseEventArgs e){
        if(e.Button==MouseButtons.Right){DialogResult=DialogResult.Cancel;return;}
        if(e.Button!=MouseButtons.Left)return;
        anchor=e.Location;
        dragging=Capture=true;
        selection=Rectangle.Empty;
        Invalidate();
    }
    void UpdateSelection(Point end){
        selection=Rectangle.Intersect(new Rectangle(Point.Empty,desktop.Size),
            Rectangle.FromLTRB(Math.Min(anchor.X,end.X),Math.Min(anchor.Y,end.Y),
                               Math.Max(anchor.X,end.X),Math.Max(anchor.Y,end.Y)));
        Invalidate();
    }
    protected override void OnMouseMove(MouseEventArgs e){
        if(dragging)UpdateSelection(e.Location);
    }
    protected override void OnMouseUp(MouseEventArgs e){
        if(!dragging||e.Button!=MouseButtons.Left)return;
        if(pickWindow){
            dragging=Capture=false;
            selection=new Rectangle(e.Location,new Size(1,1));
            DialogResult=DialogResult.OK;
            return;
        }
        UpdateSelection(e.Location);
        dragging=Capture=false;
        if(selection.Width<6||selection.Height<6){selection=Rectangle.Empty;Invalidate();return;}
        TextMode=(ModifierKeys&Keys.Shift)!=0;
        DialogResult=DialogResult.OK;
    }
    internal Bitmap Crop()=>desktop.Clone(selection,PixelFormat.Format32bppRgb);
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;
        g.DrawImageUnscaled(desktop,0,0);
        using(var shade=new SolidBrush(Color.FromArgb(105,7,11,18)))g.FillRectangle(shade,ClientRectangle);
        if(selection.Width>0&&selection.Height>0){
            g.DrawImage(desktop,selection,selection,GraphicsUnit.Pixel);
            using(var pen=new Pen(Color.FromArgb(255,120,32),2))g.DrawRectangle(pen,selection);
            return;
        }
        var screen=RectangleToClient(Screen.FromPoint(Cursor.Position).WorkingArea);
        var size=TextRenderer.MeasureText(hint,SystemFonts.MessageBoxFont);
        var box=new Rectangle(screen.Left+(screen.Width-size.Width)/2-16,screen.Top+28,size.Width+32,size.Height+22);
        g.FillRectangle(Brushes.Black,box);
        TextRenderer.DrawText(g,hint,SystemFonts.MessageBoxFont,box,Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
    }
}
static partial class Reading {
    internal static async Task<Material> Region(Bitmap crop,bool vision){
        using(crop){
            var data=ImageBytes(crop,1600);
            var material=await Picture(Locale.T("屏幕框选"),data,vision);
            material.PreviewImage=data;
            material.TargetHint="学生框选了整个区域。结合区域内的图文和公式回答，优先说明整体含义与各部分的关系。";
            return material;
        }
    }
}
partial class Desk {
    SoftButton selectArea;
    async void SelectArea(){
        if(dialog||shutting)return;
        Stop();
        dialog=true;
        Bitmap crop=null;
        bool textMode=false;
        try{
            Hide();
            using(var picker=new RegionPicker()){
                if(picker.ShowDialog()!=DialogResult.OK)return;
                crop=picker.Crop();
                textMode=picker.TextMode;
            }
        }catch(Exception e){Fail(e);return;}
        finally{
            dialog=false;
            if(!shutting)Show();
        }
        if(!textMode){Start(true,true,region:crop);return;}
        var ct=Begin();
        state.Text=Locale.T("正在读取框选内容");
        bool vision=cfg.Active.Vision;
        try{
            var material=await Task.Run(()=>Reading.Region(crop,vision));
            if(ct.IsCancellationRequested)return;
            SetTarget(material);
            busy=false;
            state.Text=Locale.T("等你提问");
            answer.Text=Locale.T("已框选。输入问题，或点击「语音提问」。");
            WindowState=FormWindowState.Normal;
            Activate();
            question.Clear();
            question.Focus();
        }catch(Exception e){if(!ct.IsCancellationRequested)Fail(e);}
    }
}
}
