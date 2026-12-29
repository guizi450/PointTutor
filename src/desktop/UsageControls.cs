using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PointTutor {
sealed class MetricCard:Control {
    static readonly string[] names={Locale.T("请求次数"),Locale.T("输入 Token"),Locale.T("输出 Token"),Locale.T("总 Token")};
    static readonly string[] icons={"\uE9D2","\uE896","\uE898","\uE945"};
    readonly int index;
    long[] series;
    bool hot;
    internal MetricCard(int i){
        index=i;AccessibleName=names[i];Font=Pane.Face(17,true);BackColor=Night.Base;
        DoubleBuffered=true;ResizeRedraw=true;TabStop=false;
    }
    internal void UpdateData(string value,long[] bins){
        Text=value;series=bins;Invalidate();
    }
    protected override void OnMouseEnter(EventArgs e){hot=true;Invalidate();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){hot=false;Invalidate();base.OnMouseLeave(e);}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;Hardware.Under(g,this);
        float k=DeviceDpi/96f;int pad=(int)(16*k);
        var r=new RectangleF(1,1,Width-2,Height-2);
        bool sum=index==3;
        Color color=sum?Hardware.Orange:Color.Gainsboro;
        Surface.Tint(g,r,12*k,Night.Hex(0x292a2a),Hardware.Display,hot?Hardware.Orange:Color.Black);
        Surface.Dot(g,Width-26*k,25*k,13*k,Color.FromArgb(27,color));
        Night.Glyph(g,icons[index],new Rectangle(Width-(int)(39*k),(int)(12*k),(int)(26*k),(int)(26*k)),10,color);
        using(var f=Typefaces.Medium(9.5f))Surface.Label(g,names[index],f,new Rectangle(pad,(int)(10*k),Width-4*pad,(int)(29*k)),Color.Silver);
        var bounds=new Rectangle(pad,(int)(38*k),Width-2*pad,(int)(35*k));
        int tw=TextRenderer.MeasureText(g,Text,Font,new Size(2000,Height),TextFormatFlags.NoPadding).Width;
        using(var value=Pane.Face(Math.Max(9,Math.Min(17,16.8f*bounds.Width/Math.Max(1,tw))),true))
            Surface.Label(g,Text,value,bounds,sum?Hardware.Orange:Color.White);
        if(series==null||series.Max()==0)return;
        float peak=series.Max(),bottom=Height-11*k;
        var points=series.Select((v,i)=>new PointF(pad+(Width-2*pad)*i/(float)(series.Length-1),bottom-k*(1+16*v/peak))).ToArray();
        using(var path=new GraphicsPath()){
            path.AddLines(points);
            using(var line=new Pen(color,1.65f*k){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})g.DrawPath(line,path);
            path.AddLine(points[points.Length-1].X,bottom+3*k,pad,bottom+3*k);path.CloseFigure();
            using(var fill=new LinearGradientBrush(new PointF(0,bottom-18*k),new PointF(0,bottom+3*k),Color.FromArgb(69,color),Color.Transparent))
                g.FillPath(fill,path);
        }
    }
}
sealed class UsageGrid:ListSurface {
    static readonly string[] summary={Locale.T("服务通道"),Locale.T("使用方案"),Locale.T("请求"),Locale.T("输入"),Locale.T("输出"),Locale.T("合计"),Locale.T("未返回")};
    static readonly string[] individual={Locale.T("日期与时间"),Locale.T("通道与方案"),Locale.T("状态"),Locale.T("输入"),Locale.T("输出"),Locale.T("合计"),Locale.T("耗时 ms")};
    static readonly int[] summaryWidths={145,188,57,91,87,95,74};
    static readonly int[] recordWidths={160,168,62,88,83,88,88};
    readonly ToolTip tip=new ToolTip{InitialDelay=350,AutoPopDelay=12000};
    internal readonly List<string[]> Items=new List<string[]>();
    readonly List<string> hints=new List<string>();
    protected override int Count=>Items.Count;
    bool detail;
    internal UsageGrid(){
        row=36;head=41;inset=8;Font=Pane.Face(9.5f);AccessibleName=Locale.T("用量记录");AccessibleRole=AccessibleRole.Table;
    }
    internal void Reset(bool perCall,bool keepPosition){
        Items.Clear();hints.Clear();detail=perCall;selected=hover=-1;tip.RemoveAll();
        if(!keepPosition)top=0;
    }
    internal void Add(string[] cells,string info){
        Items.Add(cells);
        string[] headings=detail?individual:summary;
        hints.Add(info+"\n"+string.Join("   ",Enumerable.Range(2,cells.Length-2).Select(i=>headings[i]+" "+cells[i])));
    }
    internal void RefreshRows(){ScrollTo(top);AccessibleDescription=Count+Locale.T(" 条记录");}
    protected override void OnHoverChanged(){tip.SetToolTip(this,hover<0?null:hints[hover]);}
    protected override void Dispose(bool disposing){if(disposing)tip.Dispose();base.Dispose(disposing);}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;Hardware.Under(g,this);g.SmoothingMode=SmoothingMode.AntiAlias;
        var frame=new RectangleF(1,1,Width-2,Height-2);
        Night.Plate(g,frame,Unit(12),Night.Card,Night.Edge);
        using(var shape=Night.Round(frame,Unit(17))){
            var state=g.Save();g.SetClip(shape);
            using(var b=new SolidBrush(Color.FromArgb(46,52,52,52)))g.FillRectangle(b,1,1,Width-2,Unit(head)-3);
            g.Restore(state);
        }
        using(var f=Typefaces.Medium(9))Cells(g,detail?individual:summary,f,0,Unit(head)-2,true);
        if(Count==0){
            Night.Glyph(g,"\uE9D2",new Rectangle(0,Height/2-Unit(18),Width,Unit(40)),20,Surface.Signal);
            Surface.Label(g,Locale.T("所选范围内暂无请求"),Font,new Rectangle(0,Height/2+Unit(26),Width,Unit(28)),Night.Dim,TextFormatFlags.HorizontalCenter);
        }
        for(int i=top;i<Math.Min(Count,top+Page);i++){
            int y=Unit(head)+(i-top)*RowHeight;
            if(i==selected||i==hover)
                Night.Plate(g,new Rectangle(Unit(6),y+1,Width-Unit(18),RowHeight-2),Unit(9),
                    i==selected?Night.Hex(0xffd7b9):Night.Field,Color.Transparent);
            else if(i>top)using(var pen=new Pen(Color.FromArgb(26,Color.Black)))g.DrawLine(pen,Unit(17),y,Width-Unit(18),y);
            Cells(g,Items[i],Font,y,RowHeight,false);
        }
        DrawThumb(g);
    }
    void Cells(Graphics g,string[] data,Font font,int y,int height,bool heading){
        var widths=detail?recordWidths:summaryWidths;
        int x=Unit(17),total=widths.Sum();
        for(int col=0;col<data.Length;col++){
            bool numeric=col>=3||(!detail&&col==2);
            int w=(int)Math.Round(widths[col]*(Width-Unit(30))/(float)total);
            var color=heading?Surface.Muted:col==5?Surface.Graphite:Night.Ink;
            if(detail&&col==2&&!heading)color=data[col]==Locale.T("完成")?Night.Green:data[col]==Locale.T("失败")?Surface.Warning:Surface.Slate;
            Surface.Label(g,data[col]??"—",font,new Rectangle(x,y,w-Unit(9),height),color,numeric?TextFormatFlags.Right:TextFormatFlags.Left);
            x+=w;
        }
    }
}
}
