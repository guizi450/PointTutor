using System;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
namespace PointTutor {
class ExplanationPreset {
    public string name="";
    public string prompt=""; public int original=-1;
    public ExplanationPreset Copy()=>new ExplanationPreset{name=name,prompt=prompt,original=original};
}
class ExplanationChoice {
    public int mode;
    public string custom="";
    public ExplanationPreset[] presets;
    internal static readonly string[] Names={"自动讲解","是什么 + 什么作用","原理讲解","操作方法","自定义结构"};
    internal static readonly string[] ShortNames={"自动","定义与作用","原理","操作","自定义"};
    internal static readonly string[] Prompts={
        "",
        "只讲两点：第一句说它是什么，第二句说它有什么作用。两三句简明口语就结束。除非学生明确追问，不讲原理、操作步骤、例子、背景、总结，也不要念小标题。",
        "先说它是什么，再说它为什么有效、内部如何运作，必要时用一个具体例子讲清楚。避免无关扩展。",
        "先给出目标，再按实际操作顺序讲关键步骤及注意事项。优先给出可执行的做法，不展开无关理论。",
        ""
    };
    internal static ExplanationPreset[] Defaults()=>Names.Select((n,i)=>new ExplanationPreset{name=Locale.T(n),prompt=Locale.T(Prompts[i]),original=i}).ToArray();
    static string Clip(string text,int max){text=(text??"").Trim();return text.Length>max?text.Substring(0,max):text;}
    internal ExplanationChoice Normalized(){
        string legacy=Clip(custom,1200);
        var entries=presets?.Where(p=>p!=null).Take(80).Select((p,i)=>new ExplanationPreset{
            name=Clip(p.name,40).Length>0?Clip(p.name,40):Locale.T("结构 ")+(i+1),
            prompt=Clip(p.prompt,1200),original=p.original>=0&&p.original<Names.Length?p.original:-1
        }).ToArray();
        bool migration=entries==null||entries.Length==0;
        if(!migration)foreach(var entry in entries)if(entry.original>=0){
            entry.name=Locale.Builtin(entry.name,Names[entry.original]);
            entry.prompt=Locale.Builtin(entry.prompt,Prompts[entry.original]);
        }
        if(migration){entries=Defaults();entries[4].prompt=legacy;}
        int selected=mode>=0&&mode<entries.Length?mode:0;
        if(migration&&selected==4&&legacy.Length==0)selected=0;
        return new ExplanationChoice{mode=selected,custom=legacy,presets=entries};
    }
    internal string Name {get{var c=Normalized();return c.presets[c.mode].name;}}
    internal string ShortName {
        get{
            var c=Normalized();string n=c.presets[c.mode].name;
            int original=c.presets[c.mode].original; if(original>=0&&n==Locale.T(Names[original]))return Locale.T(ShortNames[original]);
            return n.Length>(Locale.English?14:6)?n.Substring(0,Locale.English?14:6)+"…":n;
        }
    }
    internal string Instruction {get{var c=Normalized();return c.presets[c.mode].prompt;}}
}
class StructurePanel:Sheet {
    internal ExplanationChoice Result {get;private set;}
    internal readonly ChoiceBox Modes;
    internal readonly TextBox NameEdit,Custom;
    internal readonly Button Apply,AddPreset,DeletePreset,ResetPreset;
    readonly List<ExplanationPreset> drafts;
    int current=-1;
    bool updating;
    public StructurePanel(ExplanationChoice choice):base(542,532,Locale.T("讲解结构")){
        SuspendLayout();
        choice=(choice??new ExplanationChoice()).Normalized();
        drafts=choice.presets.Select(p=>p.Copy()).ToList();
        Modes=Put(new ChoiceBox{AccessibleName=Locale.T("讲解预设"),Glyph="\uE8FD"},24,77,299,40);
        AddPreset=ActionButton(Locale.T("新建"),332,77,90,40,Add,false,"\uE710");
        DeletePreset=ActionButton(Locale.T("删除"),430,77,88,40,Delete,false,"\uE74D");
        DeletePreset.ForeColor=Surface.Warning;
        Caption(Locale.T("预设名称"),26,140,404,23,10,true);
        NameEdit=Field(Locale.T("预设名称"),"",25,171,492);NameEdit.MaxLength=40;
        Caption(Locale.T("讲解要求"),26,230,261,23,10,true);
        var count=Caption("",385,230,129,23,9,false,Sub);count.TextAlign=ContentAlignment.MiddleRight;
        Custom=Field(Locale.T("讲解要求"),"",25,262,492,145,true);Custom.MaxLength=1200;
        Custom.TextChanged+=(s,e)=>count.Text=Custom.Text.Length+" / 1200";
        Caption(Locale.T("可指定顺序、字数或语气。留空时由助手自行组织讲解。"),26,414,490,25,9,false,Sub);
        ResetPreset=ActionButton(Locale.T("恢复默认"),24,465,118,43,Reset,false,"\uE72C");
        ActionButton(Locale.T("取消"),290,465,87,43,()=>DialogResult=DialogResult.Cancel).Quiet=true;
        Apply=ActionButton(Locale.T("保存并使用"),383,465,135,43,()=>{
            CaptureDraft();
            if(drafts.Any(p=>string.IsNullOrWhiteSpace(p.name))){MessageBox.Show(this,Locale.T("请为每个预设填写名称。"));return;}
            Result=new ExplanationChoice{mode=current,presets=drafts.ToArray()}.Normalized();
            DialogResult=DialogResult.OK;
        },true);
        Modes.SelectedIndexChanged+=(s,e)=>{if(!updating&&Modes.SelectedIndex>=0){CaptureDraft();Select(Modes.SelectedIndex);}};
        NameEdit.TextChanged+=(s,e)=>{
            if(updating||current<0)return;
            drafts[current].name=NameEdit.Text;
            updating=true;
            Modes.Items[current]=string.IsNullOrWhiteSpace(NameEdit.Text)?Locale.T("（未命名）"):NameEdit.Text;
            Modes.Text=Modes.Items[current];Modes.Invalidate();
            updating=false;
        };
        RefreshList(choice.mode);ResumeLayout(true);
    }
    void CaptureDraft(){
        if(current<0||current>=drafts.Count)return;
        drafts[current].name=NameEdit.Text;
        drafts[current].prompt=Custom.Text;
    }
    void Select(int index){
        current=index;
        updating=true;
        NameEdit.Text=drafts[index].name;
        Custom.Text=drafts[index].prompt;
        DeletePreset.Enabled=drafts.Count>1;
        ResetPreset.Enabled=drafts[index].original>=0;
        updating=false;
    }
    void RefreshList(int index){
        updating=true;
        Modes.Items.Clear();
        foreach(var p in drafts)Modes.Items.Add(string.IsNullOrWhiteSpace(p.name)?Locale.T("（未命名）"):p.name);
        Modes.SelectedIndex=index;
        updating=false;
        Select(index);
    }
    void Add(){
        CaptureDraft();
        if(drafts.Count>=80){MessageBox.Show(this,Locale.T("最多保存 80 个预设。"));return;}
        drafts.Add(new ExplanationPreset{name=Locale.T("我的结构 ")+(drafts.Count+1)});
        RefreshList(drafts.Count-1);
        NameEdit.Focus();NameEdit.SelectAll();
    }
    void Delete(){
        if(drafts.Count<=1)return;
        CaptureDraft();
        if(MessageBox.Show(this,Locale.T("删除预设「")+drafts[current].name+"」？",Locale.T("删除讲解结构"),MessageBoxButtons.OKCancel,MessageBoxIcon.Question)!=DialogResult.OK)return;
        drafts.RemoveAt(current);
        RefreshList(Math.Min(current,drafts.Count-1));
    }
    void Reset(){
        if(current<0||drafts[current].original<0)return;
        drafts[current]=ExplanationChoice.Defaults()[drafts[current].original];
        RefreshList(current);
    }
}
}