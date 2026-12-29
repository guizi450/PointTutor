using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PointTutor {
static class ShortcutKeys {
    // Keep the saved slot of the old practice key, owned only by the goal dialog.
    internal const int GoalIndex=5;
    internal static readonly string[] Names={Locale.T("指向提问"),Locale.T("直接讲解"),Locale.T("继续追问"),Locale.T("停止"),Locale.T("框选提问"),Locale.T("陪练 · 说出目标")};
    internal static readonly int[] Order={0,4,1,2,GoalIndex,3};
    internal static readonly int[] GlobalOrder=Order.Where(i=>i!=GoalIndex).ToArray();
    internal static Keys[] Defaults(){
        const Keys combo=Keys.Control|Keys.Alt;
        return new[]{combo|Keys.A,combo|Keys.E,combo|Keys.S,combo|Keys.D,combo|Keys.R,Keys.Alt|Keys.F};
    }

    internal static bool Allowed(Keys combination){
        var key=combination&Keys.KeyCode;
        var mods=combination&Keys.Modifiers;
        if((mods&~(Keys.Control|Keys.Alt|Keys.Shift))!=0)return false;
        if(key>=Keys.F1&&key<=Keys.F11)return true;
        return (mods&(Keys.Control|Keys.Alt))!=0&&
            ((key>=Keys.A&&key<=Keys.Z)||(key>=Keys.D0&&key<=Keys.D9));
    }
    internal static Keys[] Read(int[] values){
        if(values?.Length==7)values=values.Where((_,i)=>i!=5).ToArray();
        if(values==null||(values.Length!=5&&values.Length!=Names.Length))return Defaults();
        var keys=values.Select(value=>(Keys)value).ToArray();
        if(!keys.All(Allowed)||keys.Distinct().Count()!=keys.Length)return Defaults();
        if(keys.Length==Names.Length)return keys;
        var result=Defaults();
        keys.CopyTo(result,0);
        for(int i=keys.Length;i<result.Length;i++)
            if(result.Take(i).Contains(result[i]))
                result[i]=Enumerable.Range((int)Keys.A,26).Select(v=>Keys.Alt|Keys.Control|(Keys)v)
                    .First(k=>!result.Contains(k));
        return result;
    }
    internal static string Format(Keys combination){
        var key=combination&Keys.KeyCode;
        return ((combination&Keys.Control)!=0?"Ctrl+":"")+
               ((combination&Keys.Alt)!=0?"Alt+":"")+
               ((combination&Keys.Shift)!=0?"Shift+":"")+
               (key>=Keys.D0&&key<=Keys.D9?(key-Keys.D0).ToString():key.ToString());
    }
    [DllImport("user32.dll",SetLastError=true)]
    static extern bool RegisterHotKey(IntPtr window,int id,uint modifiers,uint key);
    [DllImport("user32.dll")]
    internal static extern bool UnregisterHotKey(IntPtr window,int id);
    internal static bool Bind(IntPtr window,int id,Keys key){
        uint mods=0x4000;
        if((key&Keys.Control)!=0)mods|=2;
        if((key&Keys.Alt)!=0)mods|=1;
        if((key&Keys.Shift)!=0)mods|=4;
        return RegisterHotKey(window,id,mods,(uint)(key&Keys.KeyCode));
    }
}

sealed class ShortcutEditor:Sheet {
    internal readonly Keys[] Result;
    readonly SoftButton[] fields=new SoftButton[ShortcutKeys.Names.Length];
    readonly Label hint;
    int editing=-1;
    static readonly string Tip=Locale.T("点击要修改的快捷键，再按新组合。按 Esc 取消录入。");
    internal ShortcutEditor(Keys[] current):base(504,491,Locale.T("快捷键设置")){
        Result=(Keys[])current.Clone();
        hint=Caption(Tip,24,69,456,44,10,false,Night.Dim);
        int top=114;
        foreach(int index in ShortcutKeys.Order){
            Caption(ShortcutKeys.Names[index],46,top,145,42,11,true);
            fields[index]=ActionButton("",204,top,250,40,()=>Record(index));
            fields[index].AccessibleName=ShortcutKeys.Names[index];
            top+=49;
        }
        ActionButton(Locale.T("恢复默认"),24,427,120,42,()=>{
            ShortcutKeys.Defaults().CopyTo(Result,0);
            Record(-1);
        });
        ActionButton(Locale.T("取消"),255,427,86,42,Close).Quiet=true;
        ActionButton(Locale.T("确定"),354,427,126,42,Confirm,true);
        Record(-1);
    }
    void Record(int index){
        editing=index;
        for(int i=0;i<fields.Length;i++){
            fields[i].Text=i==index?Locale.T("请按新快捷键…"):ShortcutKeys.Format(Result[i]);
            fields[i].Primary=i==index;
            fields[i].Invalidate();
        }
        hint.ForeColor=Night.Dim;
        hint.Text=index<0?Tip:Locale.T("使用 Ctrl 或 Alt 搭配字母、数字，可加 Shift。也可使用 F1 至 F11。");
    }
    void Warn(string message){
        hint.ForeColor=Surface.Warning;
        hint.Text=message;
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        if(editing<0)return base.ProcessCmdKey(ref msg,key);
        var code=key&Keys.KeyCode;
        if(code==Keys.Escape){Record(-1);return true;}
        if(code==Keys.ControlKey||code==Keys.Menu||code==Keys.ShiftKey)return true;
        if(!ShortcutKeys.Allowed(key)){
            Warn(Locale.T("请使用 Ctrl 或 Alt 搭配字母、数字，或按 F1 至 F11。"));
            return true;
        }
        int other=Array.IndexOf(Result,key);
        if(other>=0&&other!=editing){
            Warn(Locale.T("该组合已用于「")+ShortcutKeys.Names[other]+Locale.T("」，请换一个。"));
            return true;
        }
        if(!Available(key))return true;
        Result[editing]=key;
        Record(-1);
        return true;
    }
    bool Available(Keys key){
        if(!ShortcutKeys.Bind(Handle,301,key)){
            Warn(ShortcutKeys.Format(key)+Locale.T(" 已被系统或其他应用占用，请换一个。"));
            return false;
        }
        ShortcutKeys.UnregisterHotKey(Handle,301);
        return true;
    }
    void Confirm(){
        foreach(int i in ShortcutKeys.Order){
            if(Available(Result[i]))continue;
            fields[i].Focus();
            return;
        }
        DialogResult=DialogResult.OK;
    }
    internal override void PaintLayer(Graphics g,Rectangle clip){
        Card(g,24,105,456,307);
    }
}

partial class Desk {
    readonly Keys[] registered=new Keys[ShortcutKeys.GlobalOrder.Length];
    bool shortcutsStarted;
    void ReleaseShortcuts(){
        for(int i=0;i<registered.Length;i++){
            if(registered[i]!=Keys.None&&IsHandleCreated)
                ShortcutKeys.UnregisterHotKey(Handle,101+i);
            registered[i]=Keys.None;
        }
    }
    void RegisterShortcuts(){
        if(!shortcutsStarted||shutting||!IsHandleCreated||dialog)return;
        for(int i=0;i<registered.Length;i++){
            var key=cfg.Shortcuts[i];
            if(registered[i]==key)continue;
            if(registered[i]!=Keys.None){
                ShortcutKeys.UnregisterHotKey(Handle,101+i);
                registered[i]=Keys.None;
            }
            if(ShortcutKeys.Bind(Handle,101+i,key)){
                registered[i]=key;
                continue;
            }
            if(i!=4||key!=(Keys.Control|Keys.Alt|Keys.R))continue;
            var backup=Keys.Control|Keys.Alt|Keys.X;
            if(Array.IndexOf(cfg.Shortcuts,backup)<0&&ShortcutKeys.Bind(Handle,105,backup))
                registered[i]=backup;
        }
        RefreshShortcuts();
    }
    void RefreshShortcuts(){
        var active=cfg.Shortcuts.Take(registered.Length).ToArray();
        var warnings=new System.Collections.Generic.List<string>();
        if(shortcutsStarted){
            for(int i=0;i<active.Length;i++){
                if(registered[i]==active[i])continue;
                warnings.Add(ShortcutKeys.Format(active[i])+Locale.T(" 被占用"));
                if(registered[i]!=Keys.None)active[i]=registered[i];
            }
        }
        string[] captions={Locale.T("指向"),Locale.T("讲解"),Locale.T("追问"),Locale.T("停止"),Locale.T("框选")};
        previewTip.SetToolTip(practiceButton,Locale.T("点击打开陪练，再按 ")+ShortcutKeys.Format(cfg.Shortcuts[ShortcutKeys.GoalIndex])+Locale.T(" 说出目标"));
        var full=string.Join("    ",ShortcutKeys.GlobalOrder.Select(i=>ShortcutKeys.Format(active[i])+" "+captions[i]));
        bool common=active.All(k=>(k&Keys.Modifiers)==(active[0]&Keys.Modifiers));
        string compact=full;
        if(common){
            var first=ShortcutKeys.Format(active[0]);
            compact=(first.Contains("+")?first.Substring(0,first.LastIndexOf('+'))+"    ":"")+
                string.Join("    ",ShortcutKeys.GlobalOrder.Select(i=>ShortcutKeys.Format(active[i]&Keys.KeyCode)+" "+captions[i]));
        }
        if(warnings.Count>0){
            compact=string.Join("、",warnings)+(registered[4]!=Keys.None&&registered[4]!=cfg.Shortcuts[4]?
                Locale.T("，框选用 ")+ShortcutKeys.Format(registered[4]):Locale.T("，点击修改快捷键"));
        }else if(TextRenderer.MeasureText(compact,shortcuts.Font).Width>Math.Max(380,shortcuts.Width)){
            compact=ShortcutKeys.Format(active[0])+Locale.T(" 指向    ")+ShortcutKeys.Format(active[4])+Locale.T(" 框选    ·    全部快捷键");
        }
        shortcuts.Text=compact;
        shortcuts.ForeColor=warnings.Count>0?Surface.Warning:Night.Dim;
        previewTip.SetToolTip(shortcuts,full+Locale.T("\n点击打开偏好设置"));
        previewTip.SetToolTip(selectArea,ShortcutKeys.Format(active[4])+Locale.T(" 框选提问，按住 Shift 松开可打字"));
        if(target==null)sourceHint.Text=ShortcutKeys.Format(active[0])+Locale.T("  指向提问");
        if(registered[4]!=Keys.None&&registered[4]!=cfg.Shortcuts[4])
            empty.Text=Locale.T("框选请按 ")+ShortcutKeys.Format(registered[4])+Locale.T("，可在设置中更改");
        else if(shortcutsStarted&&registered[4]==Keys.None)
            empty.Text=Locale.T("框选快捷键被占用，请在设置中更改");
        else empty.Text=Locale.T("移动鼠标，按 ")+ShortcutKeys.Format(active[0])+Locale.T(" 说出问题");
        empty.Invalidate();
    }
    void RunShortcut(int id){
        if(dialog||shutting||IsDisposed)return;
        if(session!=null){
            if(id==104)Stop();
            if(id==103)session.Interrupt();
            return;
        }
        switch(id){
            case 101: Start(true,true);break;
            case 102: Start(true,false);break;
            case 103: Start(false,true);break;
            case 104: Stop();break;
            case 105: SelectArea();break;
        }
    }
}
}
