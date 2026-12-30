using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Diagnostics;
namespace PointTutor {
internal sealed class TelemetryClient {
    internal const string Version="1.3.7";
    // Set only at build time after the HTTPS route has passed validation.
#if GITHUB_LIVE
    internal const string Origin=GitHubBuild.Endpoint;
#else
    internal const string Origin="";
#endif
#if GITHUB_BUILD
    internal static readonly bool ShowChoice=true;
#else
    internal static readonly bool ShowChoice=false;
#endif
    internal static TelemetryClient Current;
    internal static readonly string Notice="分享匿名使用数据，帮助我们提升讲解速度和稳定性。关闭不影响教学。\n\n仅发送 GitHub 渠道、随机安装和会话编号、事件编号、版本、时间、功能类别、耗时与错误分类。不会发送截图、文件内容、问答、声音、按键、姓名或硬件标识。\n\n原始事件保留 30 天，按日汇总约 4 个月，安装记录在停用 365 天后过期。接入服务可能记录网络地址。在设置中可停止并清空待传队列，或删除云端统计。";
    internal const string NoticeEn="Optional GitHub analytics collects random installation, session and event IDs, edition, version, time, feature counts, durations and error categories. No screen captures, recordings, files, questions, answers or hardware IDs. Raw events expire in 30 days, summaries in 122 days, and installations after 365 inactive days. Service logs may include IP addresses. Disable or delete your data in Settings.";
    internal static void Launch(){
        if(string.IsNullOrEmpty(Origin))return;
        try{
            var dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PointTutor.OpenSource","github-stats");
            var client=new TelemetryClient(dir,Origin);
            client.ApplyInstallChoice();Current=client;
            AppDomain.CurrentDomain.UnhandledException+=(s,e)=>{try{Current.Record("app_error","crash");Current.Save();}catch{}};
        }catch{Current=null;}
    }
    internal void ApplyInstallChoice(){
        string file=Path.Combine(Path.GetDirectoryName(path),"install.choice");
        bool allow=false;
        try{
            if(!Decided && Configured && File.Exists(file))
                allow=File.ReadAllText(file)=="yes|"+origin;
            if(File.Exists(file))File.Delete(file);
        }catch{allow=false;}
        if(!Decided)SetConsent(allow);
        else if(Enabled)Start();
    }
    readonly object gate=new object(),disk=new object();
    readonly string path,session=Guid.NewGuid().ToString("D"),origin;
    readonly JavaScriptSerializer json=new JavaScriptSerializer();
    readonly HttpClient http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){Timeout=TimeSpan.FromSeconds(6)};
    readonly List<Dictionary<string,object>> queue=new List<Dictionary<string,object>>();
    readonly Stopwatch elapsed=new Stopwatch();
    string token,previous="";
    internal string Id{get;private set;}
    internal bool Enabled{get;private set;}
    internal bool Decided{get;private set;}
    internal int Count{get{lock(gate)return queue.Count;}}
    internal bool Configured=>origin!="";
    internal Func<string,string,string,CancellationToken,Task<bool>> Transport;
    System.Threading.Timer heartbeat,flush;
    CancellationTokenSource generation=new CancellationTokenSource();
    bool sending;
    int failures,pending;
    long next;
    internal static long Now=>DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    static string Uuid()=>Guid.NewGuid().ToString("D");
    void Reset(){
        Id=Uuid();previous="";
        var bytes=new byte[32];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(bytes);
        token=BitConverter.ToString(bytes).Replace("-","").ToLowerInvariant();
    }
    internal TelemetryClient(string dir,string url){
        origin=Uri.TryCreate(url,UriKind.Absolute,out var u)&&u.Scheme=="https"&&u.Query==""&&u.UserInfo==""&&u.Fragment==""?url.TrimEnd('/'):"";
        Transport=Post;
        Directory.CreateDirectory(dir);path=Path.Combine(dir,"state.dat");
        if(File.Exists(path)){
            var bytes=ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser);
            var data=json.Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(bytes));
            Id=(string)data["id"];token=(string)data["token"];previous=(string)data["version"];
            Enabled=(bool)data["enabled"];Decided=(bool)data["decided"]&&data.ContainsKey("origin")&&(string)data["origin"]==origin;
            if(!Decided){Enabled=false;Reset();}
            if(Enabled)queue.AddRange(json.Deserialize<List<Dictionary<string,object>>>(json.Serialize(data["queue"])).Take(384));
        }else{Reset();Save();}
    }
    internal bool Save(){
        try{
            lock(disk){
                string body;
                lock(gate)body=json.Serialize(new Dictionary<string,object>{{"origin",origin},{"id",Id},{"token",token},{"enabled",Enabled},{"decided",Decided},{"version",previous},{"queue",queue}});
                File.WriteAllBytes(path+".tmp",ProtectedData.Protect(Encoding.UTF8.GetBytes(body),null,DataProtectionScope.CurrentUser));
                if(File.Exists(path))File.Replace(path+".tmp",path,null);else File.Move(path+".tmp",path);
            }
            return true;
        }catch{return false;}
    }
    internal void SetConsent(bool allow){
        lock(gate){
            Decided=true;
            if(!allow||!Configured){
                Enabled=false;generation.Cancel();heartbeat?.Dispose();flush?.Dispose();queue.Clear();elapsed.Reset();
            }else if(!Enabled){Enabled=true;generation=new CancellationTokenSource();next=0;failures=0;}
            else return;
        }
        if(allow)Start();
        if(!Save()&&!allow){try{File.Delete(path);}catch{}}
    }
    internal void Start(){
        if(!Enabled||elapsed.IsRunning)return;
        elapsed.Restart();
        if(!Configured)return;
        if(previous=="")Record("app_first_launch");
        else if(previous!=Version)Record("app_update");
        previous=Version;Record("app_start");
        heartbeat=new System.Threading.Timer(_=>Beat(),null,300000,300000);
        flush=new System.Threading.Timer(async _=>await Send(),null,2000,30000);
    }
    internal void Beat()=>Record("app_heartbeat");
    internal void Record(string kind,string value=null,int number=0){
        try{
            lock(gate){
                if(!Enabled||!Configured)return;
                var e=new Dictionary<string,object>{{"channel","github"},{"event_id",Uuid()},{"install_id",Id},{"session_id",session},{"app_version",Version},{"timestamp",Now},{"event_type",kind}};
                switch(kind){
                case "feature_used":if(!new[]{"pointer","file","voice","text","followup","formula","replay","coach","region"}.Contains(value))return;e["feature"]=value;break;
                case "teaching_failed":if(!new[]{"timeout","network","processing"}.Contains(value))return;e["reason"]=value;break;
                case "app_error":if(!new[]{"runtime","ui","crash"}.Contains(value))return;e["reason"]=value;break;
                case "teaching_completed":e["ms"]=Math.Max(0,Math.Min(number,600000));break;
                case "app_exit":e["seconds"]=Math.Max(0,Math.Min(number,604800));break;
                case "app_first_launch":case "app_start":case "app_update":case "app_heartbeat":break;
                default:return;
                }
                if(queue.Count>=384)queue.RemoveAt(0);
                queue.Add(e);
            }
            if(Interlocked.Exchange(ref pending,1)==0)Task.Run(async ()=>{await Task.Delay(100);Interlocked.Exchange(ref pending,0);Save();});
        }catch{}
    }
    async Task<bool> Post(string route,string body,string secret,CancellationToken ct){
        using(var req=new HttpRequestMessage(HttpMethod.Post,origin+route)){
            req.Headers.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Instance",secret);
            req.Content=new StringContent(body,Encoding.UTF8,"application/json");
            using(var res=await http.SendAsync(req,ct).ConfigureAwait(false)){
                if(!res.IsSuccessStatusCode)return false;
                var data=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(await res.Content.ReadAsStringAsync().ConfigureAwait(false));
                return route.EndsWith("delete")?data.ContainsKey("deleted")&&true.Equals(data["deleted"]):data.ContainsKey("accepted");
            }
        }
    }
    internal async Task Send(){
        CancellationToken ct;string body,secret;Dictionary<string,object>[] batch;
        lock(gate){
            if(sending||!Enabled||!Configured||Now<next)return;
            queue.RemoveAll(e=>Convert.ToInt64(e["timestamp"])<Now-6L*86400000);
            if(queue.Count==0)return;
            batch=queue.Take(12).ToArray();ct=generation.Token;secret=token;
            body=json.Serialize(new Dictionary<string,object>{{"events",batch}});sending=true;
        }
        bool ok=false;
        try{ct.ThrowIfCancellationRequested();ok=await Transport("/api/events",body,secret,ct).ConfigureAwait(false);}catch{}
        lock(gate){
            sending=false;if(ct.IsCancellationRequested)return;
            if(ok){foreach(var e in batch)queue.Remove(e);failures=0;}else failures=Math.Min(6,failures+1);
            next=Now+(ok?10000:Math.Min(900000,15000*(1<<failures)));
        }
        Save();
    }
    internal async Task<bool> Delete(){
        SetConsent(false);
        try{
            if(Configured){
                using(var limit=new CancellationTokenSource(15000)){
                    var body="{\"install_id\":\""+Id+"\"}";
                    if(!await Transport("/api/privacy/delete",body,token,limit.Token).ConfigureAwait(false))return false;
                }
            }
            lock(gate)Reset();return Save();
        }catch{return false;}
    }
    internal void End(){
        heartbeat?.Dispose();flush?.Dispose();
        if(!Enabled)return;
        Record("app_exit",null,(int)elapsed.Elapsed.TotalSeconds);Save();
        if(Configured)try{Task.Run(Send).Wait(700);}catch{}
    }
}
}
