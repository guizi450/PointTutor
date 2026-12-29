using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PointTutor {
class TonePanel:Sheet {
    internal static readonly (int id,string name,string hint,int speed)[] QwenPicks={
        (103,Locale.T("温柔女声"),Locale.T("普通话 · 柔和"),100),
        (104,Locale.T("清亮女声"),Locale.T("普通话 · 明快"),100),
        (105,Locale.T("成熟男声"),Locale.T("普通话 · 沉稳"),100),
        (106,Locale.T("北京男声"),Locale.T("北京话 · 自然"),100),
        (107,Locale.T("四川男声"),Locale.T("四川话 · 轻松"),100),
        (108,Locale.T("英文男声"),Locale.T("英语 · 清晰"),100),
        (109,Locale.T("自然男声"),Locale.T("英语 · 舒展"),100),
        (110,Locale.T("日语女声"),Locale.T("日语 · 轻柔"),100),
        (111,Locale.T("韩语女声"),Locale.T("韩语 · 清亮"),100)
    };
    internal static readonly string DemoLine=Locale.T("你看，离中心越近，这个点的分量就越大。那把它们加起来呢？就能看出，这一带的点有多密了。");
    readonly int style;
    internal static string NameOf(int id){
        var v=QwenPicks[IndexOf(id)];
        return v.name+" · "+v.hint.Split('·')[0].Trim();
    }
    readonly Voice voice;
    readonly ChoiceBox choices;
    readonly VoiceCard[] buttons=new VoiceCard[9];
    readonly StudioSlider pace,volume;
    readonly TextBox sample;
    readonly Label status,speedHint;
    readonly Timer tick=new Timer{Interval=33};
    int frames;
    internal VoiceChoice Result;
    int Id=>QwenPicks[choices.SelectedIndex].id;
    static int IndexOf(int id)=>Math.Max(0,Array.FindIndex(QwenPicks,p=>p.id==id));
    VoiceChoice Current()=>new VoiceChoice{speaker=Id,speed=pace.Value,pitch=0,volume=volume.Value,latencyRevision=2,style=style};
    public TonePanel(Voice system,VoiceChoice current):base(554,652,Locale.T("讲解声音")){
        SuspendLayout();
        style=current.style;voice=system;
        status=Caption("",187,19,298,32,9,false,Night.Accent);status.TextAlign=ContentAlignment.MiddleRight;
        for(int i=0;i<9;i++){
            int index=i;
            buttons[i]=Put(new VoiceCard(i),23+i%3*172,70+i/3*66,164,58);
            buttons[i].Click+=(s,e)=>choices.SelectedIndex=index;
        }
        Caption(Locale.T("全部音色"),24,272,88,38,10,true);
        choices=Put(new ChoiceBox{AccessibleName=Locale.T("全部音色"),Glyph="\uE8D6"},116,272,415,38);
        foreach(var p in QwenPicks)choices.Items.Add(Locale.T("自然 · ")+p.name+" · "+p.hint);
        choices.SelectedIndex=IndexOf(current.speaker);
        pace=Slider(Locale.T("语速"),339,100,500,current.speed,100,v=>(v/100.0).ToString("0.00")+"×");
        volume=Slider(Locale.T("音量"),383,5,100,current.volume,100,v=>v+"%");
        speedHint=Caption("",41,434,470,22,9,false,Sub);
        choices.SelectedIndexChanged+=(s,e)=>{voice.Silence();Highlight();};
        pace.ValueChanged+=(s,e)=>RefreshStatus();
        Caption(Locale.T("试听文本"),24,483,110,24,10,true);
        var meter=Put(new PreviewMeter(),199,480,156,30);
        Caption(Locale.T("仅在本机合成"),383,483,147,24,8.8f,false,Sub).TextAlign=ContentAlignment.MiddleRight;
        sample=Put(new TextBox{Text=DemoLine,Multiline=true,MaxLength=120,Font=Face(10),AccessibleName=Locale.T("试听文本")},37,524,480,43);
        sample.BorderStyle=BorderStyle.None;sample.BackColor=Surface.Panel;
        sample.GotFocus+=(s,e)=>Invalidate();sample.LostFocus+=(s,e)=>Invalidate();
        ActionButton(Locale.T("试听"),23,589,105,42,()=>{
            voice.Silence();voice.Say(string.IsNullOrWhiteSpace(sample.Text)?DemoLine:sample.Text,Current());
        },false,"\uE768").ForeColor=Surface.Graphite;
        ActionButton(Locale.T("停止"),136,589,91,42,voice.Silence,false,"\uE71A");
        ActionButton(Locale.T("取消"),311,589,81,42,Close).Quiet=true;
        ActionButton(Locale.T("使用此声音"),399,589,132,42,()=>{
            Result=Current();DialogResult=DialogResult.OK;
        },true,"\uE73E");
        tick.Tick+=(s,e)=>{
            if(++frames%12==0)RefreshStatus();
            int raw=voice.Level;
            meter.Frame(raw);
            float level=Math.Min(1,raw/75f);
            foreach(var card in buttons){
                if(!card.Chosen)continue;
                float next=Math.Max(level,card.Energy*.78f);
                if(next<.015f)next=0;
                if(card.Energy!=next){card.Energy=next;card.Invalidate();}
            }
        };
        VisibleChanged+=(s,e)=>{tick.Enabled=Visible;if(!Visible)voice.Silence();};
        Disposed+=(s,e)=>tick.Dispose();
        Highlight();ResumeLayout(true);
    }
    internal override void PaintLayer(Graphics g,Rectangle clip){
        Card(g,24,322,506,144);
    }
    void RefreshStatus(){
        status.Text=voice.StatusFor(Id);
        speedHint.Text=pace.Value>180?Locale.T("高速朗读时自动调节缓冲，自然系列保持原音高。"):
            Locale.T("自然系列保持原音高，双击滑杆可复位。");
    }
    void Highlight(){
        var active=QwenPicks;
        for(int i=0;i<buttons.Length;i++){
            var card=buttons[i];
            card.Text=active[i].name+"\n"+active[i].hint;
            card.Chosen=active[i].id==Id;card.Energy=0;card.Invalidate();
        }
        RefreshStatus();
    }
    StudioSlider Slider(string title,int top,int min,int max,int value,int reset,Func<int,string> display){
        Caption(title,41,top,52,34,10,false,Night.Ink);
        var label=Caption("",438,top,75,34,10,true,Teal);
        label.TextAlign=ContentAlignment.MiddleRight;
        var bar=Put(new StudioSlider(min,max,value,reset,title==Locale.T("语速")?5:1,title==Locale.T("语速")?25:title==Locale.T("音高")?1:5){AccessibleName=title},97,top,337,34);
        void UpdateLabel(){
            label.Text=bar.Enabled?display(bar.Value):Locale.T("原音高");
            bar.AccessibleDescription=label.Text;label.ForeColor=bar.Enabled?Night.Accent:Night.Dim;
        }
        bar.ValueChanged+=(s,e)=>UpdateLabel();bar.EnabledChanged+=(s,e)=>UpdateLabel();UpdateLabel();
        return bar;
    }
}
}
