using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Drawing;
namespace PointTutor {
class CallRecord {
    public string day,time,provider,model,status;
    public bool local;
    public long? input,output,total;
    public long ms;
    public CallRecord(){}
    public CallRecord(Profile p){
        var now=DateTime.Now;day=now.ToString("yyyy-MM-dd");time=now.ToString("HH:mm:ss");
        local=p.Local;model=p.Model;provider=p.Name;status="失败";
    }
    internal void Capture(Dictionary<string,object> usage){
        long? Read(params string[] keys){
            foreach(var key in keys){
                if(usage.TryGetValue(key,out var v)&&long.TryParse(v?.ToString(),out var value)&&value>=0)return value;
            }
            return null;
        }
        input=Read("prompt_tokens","input_tokens","PromptTokens")??input;
        output=Read("completion_tokens","output_tokens","CompletionTokens")??output;
        total=Read("total_tokens","TotalTokens")??(input+output)??total;
    }
}
class UsageBook {
    static readonly string dir=Locale.UserDirectory;
    readonly string path;
    readonly object gate=new object();
    readonly List<CallRecord> rows=new List<CallRecord>();
    internal volatile bool SaveFailed;
    internal UsageBook(string file=null){
        path=file??Path.Combine(dir,"usage.jsonl");
        if(path==""||!File.Exists(path))return;
        try{
            var js=new JavaScriptSerializer();
            foreach(var line in File.ReadLines(path,Encoding.UTF8)){
                try{var row=js.Deserialize<CallRecord>(line);if(row?.day!=null && row.provider!=null)rows.Add(row);}catch{}
            }
        }catch{SaveFailed=true;}
    }
    internal void Add(CallRecord row){
        lock(gate){
            rows.Add(row);
            if(path=="")return;
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.AppendAllText(path,new JavaScriptSerializer().Serialize(row)+Environment.NewLine,new UTF8Encoding(false));
            }catch{SaveFailed=true;}
        }
    }
    internal CallRecord[] Get(bool local,int period){
        string start=period==0?DateTime.Today.ToString("yyyy-MM-dd"):period==1?DateTime.Today.ToString("yyyy-MM-01"):"";
        lock(gate)return rows.Where(r=>r.local==local&&string.CompareOrdinal(r.day,start)>=0).Reverse().ToArray();
    }
}
class UsagePanel:Sheet {
    readonly UsageBook book;
    readonly ChoiceBox mode,period;
    readonly MetricCard[] stats=new MetricCard[4];
    readonly Label[] meta=new Label[4];
    readonly Label warning;
    readonly UsageGrid list;
    readonly SoftButton view;
    readonly ToolTip tip=new ToolTip();
    bool detail;
    readonly Timer timer=new Timer{Interval=1500};
    int count=-1;
    static string Number(long? n)=>n.HasValue?n.Value.ToString("N0"):"—";
    public UsagePanel(UsageBook source,bool local):base(820,572,Locale.T("用量统计")){
        SuspendLayout();book=source;
        var minimize=ActionButton("−",726,19,32,32,()=>WindowState=FormWindowState.Minimized);
        minimize.TabStop=false;minimize.Font=Face(13);minimize.ForeColor=Night.Dim;minimize.AccessibleName=Locale.T("最小化");
        mode=Put(new ChoiceBox{Glyph="\uE753",AccessibleName=Locale.T("服务类型")},403,16,156,38);
        mode.Items.AddRange(new[]{Locale.T("云端 API"),Locale.T("本地模型")});mode.SelectedIndex=local?1:0;
        period=Put(new ChoiceBox{Glyph="\uE787",AccessibleName=Locale.T("统计时段")},569,16,144,38);
        period.Items.AddRange(new[]{Locale.T("今天"),Locale.T("本月"),Locale.T("全部时间")});period.SelectedIndex=0;
        for(int i=0;i<4;i++){
            stats[i]=Put(new MetricCard(i),23+i*196,74,186,106);
            meta[i]=Caption("",39+i*119,190,103,38,9.5f,false,Night.Ink);
        }
        warning=Caption("",516,190,146,38,9,false,Surface.Warning);
        view=ActionButton(Locale.T("逐次记录"),663,191,134,36,()=>{detail=!detail;Render();},false,"\uE8FD");
        view.ForeColor=Surface.Graphite;
        list=Put(new UsageGrid(),23,237,774,266);
        Caption(Locale.T("仅统计本助手的请求。用量以接口回传为准，未返回的部分显示为「—」，不计入合计。"),24,514,775,21,8.8f,false,Sub);
        Caption(Locale.T("不含账户余额或其他应用的调用，实际费用以服务商账单为准。"),24,536,775,21,8.8f,false,Sub);
        mode.SelectedIndexChanged+=(s,e)=>Render();period.SelectedIndexChanged+=(s,e)=>Render();
        timer.Tick+=(s,e)=>{if(WindowState!=FormWindowState.Minimized&&Rows().Length!=count)Render(true);};
        VisibleChanged+=(s,e)=>timer.Enabled=Visible;
        Disposed+=(s,e)=>{timer.Dispose();tip.Dispose();};
        Render();ResumeLayout(true);
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        Color[] shades={Night.Green,Surface.Warning,Surface.Slate,Night.Dim};
        for(int i=0;i<4;i++)if(meta[i]!=null)
            Surface.Dot(e.Graphics,meta[i].Left-Px(10),meta[i].Top+meta[i].Height/2f,3.2f*DeviceDpi/96f,shades[i]);
    }
    CallRecord[] Rows()=>book.Get(mode.SelectedIndex==1,period.SelectedIndex);
    static string Total(IEnumerable<CallRecord> set,Func<CallRecord,long?> read){
        var values=set.Select(read).Where(v=>v.HasValue).ToArray();
        return values.Length==0?"—":Number(values.Sum(v=>v.Value));
    }
    internal void Render(bool keepPosition=false){
        var rows=Rows();count=rows.Length;
        mode.Glyph=mode.SelectedIndex==0?"\uE753":"\uE7F8";
        mode.Invalidate();
        var values=new[]{Number(count),Total(rows,r=>r.input),Total(rows,r=>r.output),Total(rows,r=>r.total)};
        // Equal time buckets across the recorded interval, independently scaled per metric.
        const int n=20;
        var bins=Enumerable.Range(0,4).Select(i=>new long[n]).ToArray();
        var ticks=rows.Select(r=>DateTime.TryParseExact(r.day+" "+r.time,"yyyy-MM-dd HH:mm:ss",
            System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out var t)?t.Ticks:0).ToArray();
        long start=ticks.Where(t=>t>0).DefaultIfEmpty().Min(),end=ticks.DefaultIfEmpty().Max();
        for(int i=0;i<rows.Length&&end>start;i++){
            if(ticks[i]==0)continue;
            int j=Math.Min(n-1,(int)((ticks[i]-start)/(double)(end-start)*n));
            bins[0][j]++;bins[1][j]+=rows[i].input??0;bins[2][j]+=rows[i].output??0;bins[3][j]+=rows[i].total??0;
        }
        for(int i=0;i<4;i++){
            stats[i].UpdateData(values[i],bins[i]);
            tip.SetToolTip(stats[i],stats[i].AccessibleName+"  "+values[i]+(bins[i].Max()>0?Locale.T("\n从首条到末条请求，按时间等分为 20 段统计。"):""));
        }
        view.Text=detail?Locale.T("按通道汇总"):Locale.T("逐次记录");view.IconText=detail?"\uE9D2":"\uE8FD";
        meta[0].Text=Locale.T("完成  ")+Number(rows.Count(r=>r.status=="完成"));
        meta[1].Text=Locale.T("失败  ")+Number(rows.Count(r=>r.status=="失败"));
        meta[2].Text=Locale.T("中断  ")+Number(rows.Count(r=>r.status=="中断"));
        meta[3].Text=Locale.T("未返回总量  ")+Number(rows.Count(r=>!r.total.HasValue));
        warning.Text=book.SaveFailed?Locale.T("用量文件读写失败"):"";
        list.Reset(detail,keepPosition);
        // Number variants in first-use order across all periods. Never display a raw fallback.
        var services=Config.Defaults().ToDictionary(p=>p.Name,p=>p.Alias);
        var variants=new Dictionary<string,Dictionary<string,int>>();
        foreach(var r in book.Get(mode.SelectedIndex==1,2).Reverse()){
            if(!services.ContainsKey(r.provider))services[r.provider]=Locale.T("历史 · ")+(services.Count-6).ToString("00");
            if(!variants.TryGetValue(r.provider,out var ids))variants[r.provider]=ids=new Dictionary<string,int>();
            if(!ids.ContainsKey(r.model??""))ids[r.model??""]=ids.Count+1;
        }
        string Plan(string provider,string model)=>Locale.T("方案 ")+variants[provider][model??""].ToString("00");
        if(detail){
            foreach(var r in rows){
                string caption=services[r.provider]+"  /  "+Plan(r.provider,r.model);
                list.Add(new[]{r.day+" "+r.time,caption,Locale.T(r.status),Number(r.input),Number(r.output),Number(r.total),Number(r.ms)},caption);
            }
        }else{
            foreach(var group in rows.GroupBy(r=>new{r.provider,r.model})){
                string channel=services[group.Key.provider],plan=Plan(group.Key.provider,group.Key.model);
                list.Add(new[]{channel,plan,Number(group.Count()),Total(group,r=>r.input),Total(group,r=>r.output),Total(group,r=>r.total),Number(group.Count(r=>!r.total.HasValue))},channel+"  /  "+plan);
            }
        }
        list.RefreshRows();
    }
}
}
