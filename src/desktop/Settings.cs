using System;
using System.Drawing;
using System.Windows.Forms;

namespace PointTutor {
// The ordinary settings page never creates controls containing endpoint or
// model names. A separately opened editor keeps changes local until Save.
sealed class Settings:Sheet {
    readonly Switch hover,vision;
    readonly ChoiceBox language;
    internal bool SelectedEnglish=>language.SelectedIndex==0;
    readonly Profile draft;
    readonly Label route,hoverInfo,visionInfo;
    internal bool HoverEnabled=>hover.Checked;
    internal Keys[] Shortcuts {get;private set;}
    public Settings(Profile p,bool fastHover=false,Keys[] shortcuts=null):base(542,TelemetryClient.ShowChoice?613:551,Locale.T("偏好设置")){
        SuspendLayout();
        draft=new Profile(p.Index,p.Name,p.Base,p.Model){Secret=p.Secret,Vision=p.Vision};
        Caption(Locale.T("当前通道"),109,87,186,20,9,false,Surface.Graphite);
        Caption(p.Alias,108,108,223,32,15,true);
        route=Caption("",109,142,267,21,9,false,Night.Dim);
        ActionButton(Locale.T("接入详情"),389,105,110,37,()=>{
            using(var editor=new AccessEditor(draft)){
                if(editor.ShowDialog(this)==DialogResult.OK){vision.Checked=draft.Vision;Summary();}
            }
        },false,"\uE7B3");
        Caption(Locale.T("包含局部截图"),79,204,302,25,11,true);
        visionInfo=Caption("",79,232,375,22,9,false,Night.Dim);
        vision=Put(new Switch{AccessibleName=Locale.T("包含局部截图"),Checked=p.Vision,Enabled=!p.Managed},456,210,40,34);
        Caption(Locale.T("悬停预读"),79,285,300,25,11,true);
        hoverInfo=Caption("",79,313,375,22,9,false,Night.Dim);
        hover=Put(new Switch{AccessibleName=Locale.T("悬停预读"),Checked=fastHover},456,292,40,34);
        vision.CheckedChanged+=(s,e)=>{draft.Vision=vision.Checked;Summary();};
        hover.CheckedChanged+=(s,e)=>Summary();
        Shortcuts=(Keys[])(shortcuts??ShortcutKeys.Defaults()).Clone();
        var keyHint=Caption("",39,361,305,30,10,false,Surface.Graphite);
        void UpdateHint(){
            keyHint.Text=Locale.T("框选提问    ")+ShortcutKeys.Format(Shortcuts[4]);
        }
        UpdateHint();
        ActionButton(Locale.T("快捷键设置"),355,358,153,35,()=>{
            using(var editor=new ShortcutEditor(Shortcuts)){
                if(editor.ShowDialog(this)!=DialogResult.OK)return;
                Shortcuts=editor.Result;
                keyHint.Text=Locale.T("点击「保存设置」应用新快捷键");
            }
        },false,"\uE765");
        Caption(Locale.T("语言"),39,405,186,31,11,true);
        language=Put(new ChoiceBox{AccessibleName=Locale.T("语言"),Glyph="\uE774"},264,405,235,37);
        language.Items.AddRange(new[]{"English","简体中文"});language.SelectedIndex=Locale.English?0:1;
        Caption(Locale.T("选择后保存并重新启动软件。"),39,446,460,21,9,false,Night.Dim);
        var tel=TelemetryClient.Current;
        Switch stats=null;
        int footer=TelemetryClient.ShowChoice?548:486;
        if(TelemetryClient.ShowChoice){
            string T(string zh,string en)=>Locale.English?en:zh;
            stats=Put(new Switch{Name="GitHubStats",AccessibleName=T("匿名使用统计","Usage analytics"),Checked=tel?.Enabled==true,Enabled=tel!=null},456,491,40,34);
            Caption(T("匿名使用统计","Usage analytics"),39,491,151,34,10,true);
            ActionButton(T("隐私说明","Privacy"),195,490,106,36,()=>MessageBox.Show(this,
                (Locale.English?TelemetryClient.NoticeEn:TelemetryClient.Notice)+(tel==null?T("\n未连接服务，不会上报。","\nDisconnected. No reports are sent."):""),T("统计说明","Usage analytics"))).Quiet=true;
            var erase=ActionButton(T("删除数据","Delete data"),308,490,130,36,()=>{});
            erase.Enabled=tel!=null;
            erase.Click+=async (sender,args)=>{
                if(tel==null||MessageBox.Show(this,T("关闭统计并删除本次安装的统计数据？","Disable analytics and delete data for this installation?"),T("删除统计数据","Delete analytics"),MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                stats.Checked=false;stats.Enabled=erase.Enabled=false;
                var ok=await tel.Delete();
                if(IsDisposed)return;
                stats.Enabled=erase.Enabled=true;
                MessageBox.Show(this,ok?T("已删除本次安装的统计数据。","Data deleted."):T("统计已关闭，删除未完成，请重试。","Analytics off. Retry deletion later."));
            };
        }
        ActionButton(Locale.T("取消"),293,footer,83,42,Close).Quiet=true;
        ActionButton(Locale.T("保存设置"),386,footer,132,42,()=>{
            if(stats!=null&&tel!=null&&tel.Enabled!=stats.Checked)tel.SetConsent(stats.Checked);
            p.Model=draft.Model;p.Base=draft.Base;p.Secret=draft.Secret;p.Vision=draft.Vision;
            DialogResult=DialogResult.OK;
        },true,"\uE73E");
        Summary();ResumeLayout(true);
    }
    void Summary(){
        route.Text=draft.Managed?Locale.T("本机运行   ·   自动加载"):draft.Local?Locale.T("仅连接本机服务"):
            (string.IsNullOrEmpty(draft.Secret)?Locale.T("待填写密钥"):Locale.T("已设置密钥"))+Locale.T("   ·   调用可能计费");
        visionInfo.Text=draft.Managed?Locale.T("此通道仅在本机分析图片和文字。"):
            !vision.Checked?Locale.T("只提交提取出的文字和问题。"):draft.Local?Locale.T("在本机分析局部截图和文字。"):Locale.T("提问时将局部截图和问题发送到云端。");
        hoverInfo.Text=!vision.Checked?Locale.T("开启图片分析后生效，设置适用于全部通道。"):
            hover.Checked?Locale.T("悬停约 0.6 秒后在本机预读，画面保留约 4 秒。"):Locale.T("仅在提问时采集画面。开启后所有通道都可预读。");
    }
    internal override void PaintLayer(Graphics g,Rectangle clip){
        Card(g,24,73,494,103);
        Card(g,24,398,494,76);
        if(TelemetryClient.ShowChoice)Card(g,24,481,494,55);
        Hardware.Grille(g,Box(40,95,56,58),Px(8));
        Card(g,24,190,494,163);
        using(var pen=new Pen(Color.FromArgb(42,Color.Black)))g.DrawLine(pen,Box(43,271,0,0).Location,Box(499,271,0,0).Location);
        Night.Glyph(g,"\uEB9F",Box(38,202,32,29),13,Surface.Graphite);
        Night.Glyph(g,"\uE7C9",Box(38,283,32,29),13,Surface.Graphite);
    }
}

sealed class AccessEditor:Sheet {
    internal static void OpenModels(IWin32Window owner){
        try{
            string dir=Engine.VisionDirectory;
            if(System.IO.Directory.Exists(dir))System.Diagnostics.Process.Start("explorer.exe","\""+dir+"\"");
            else MessageBox.Show(owner,Locale.T("未找到本机模型目录。"));
        }catch(System.ComponentModel.Win32Exception){MessageBox.Show(owner,Locale.T("无法打开本机模型目录。"));}
    }
    internal AccessEditor(Profile p):base(542,p.Managed?322:493,Locale.T("接入详情")){
        SuspendLayout();
        Caption(p.DisplayName,25,76,474,33,14,true,Surface.Graphite);
        if(p.Managed){
            Caption(Locale.T("轻快通道使用项目内的 4B 视觉模型，启动时预加载。"),25,118,492,56,10,false,Night.Ink);
            Caption(Locale.T("只监听本机地址。切换通道或退出后会释放本助手启动的模型。"),25,184,492,49,9.5f,false,Night.Dim);
            ActionButton(Locale.T("打开模型目录"),24,256,151,42,()=>OpenModels(this),false,"\uE8B7");
            ActionButton(Locale.T("返回"),407,256,110,42,Close,true);
        }else{
            Caption(p.Local?Locale.T("服务地址"):Locale.T("服务地址   ·   只读"),25,124,480,22,9.5f,true,Sub);
            var url=Field(Locale.T("服务地址"),p.Base,25,152,492);
            url.ReadOnly=!p.Local;
            Caption(Locale.T("模型 ID 或接入点"),25,208,480,22,9.5f,true,Sub);
            var model=Field(Locale.T("模型 ID 或接入点"),p.Model,25,236,492);
            Caption(Locale.T("API Key   ·   由当前 Windows 账户加密保存"),25,293,484,22,9.5f,true,Sub);
            var key=Field("API Key","",25,321,492);
            key.UseSystemPasswordChar=true;
            bool clear=false;
            var hint=Caption("",25,367,366,34,9,false,Sub);
            SoftButton remove=null;
            void Hint(){
                hint.Text=key.TextLength>0?Locale.T("将使用新输入的密钥。"):clear?Locale.T("保存设置后将移除原密钥。"):p.Secret==""?Locale.T("尚未设置密钥。"):Locale.T("已设置密钥。留空即可保留。");
                remove.Visible=p.Secret!=""&&key.TextLength==0;
                remove.Text=clear?Locale.T("撤销清除"):Locale.T("清除密钥");
            }
            remove=ActionButton(Locale.T("清除密钥"),416,369,101,32,()=>{clear=!clear;Hint();});
            key.TextChanged+=(s,e)=>{if(key.TextLength>0)clear=false;Hint();};Hint();
            ActionButton(Locale.T("恢复预设"),24,427,118,42,()=>{
                var d=Config.Defaults()[p.Index];model.Text=d.Model;url.Text=d.Base;
            },false,"\uE72C");
            ActionButton(Locale.T("取消"),299,427,88,42,Close).Quiet=true;
            ActionButton(Locale.T("确定"),399,427,119,42,()=>{
                try{
                    if(string.IsNullOrWhiteSpace(model.Text))throw new Exception(Locale.T("请填写模型 ID。"));
                    var check=new Profile(p.Index,p.Name,url.Text.Trim(),model.Text.Trim());
                    check.Endpoint();
                    if(!string.IsNullOrWhiteSpace(key.Text))p.Key=key.Text;
                    else if(clear)p.Secret="";
                    p.Base=check.Base;p.Model=check.Model;DialogResult=DialogResult.OK;
                }catch(Exception ex){MessageBox.Show(this,ex.Message);}
            },true,"\uE73E");
        }
        ResumeLayout(true);
    }
}
}
