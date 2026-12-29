using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
namespace PointTutor {
class Profile {
    public string Name, Base, Model, Secret="";
    public bool Vision=true;
    public int Index;
    // Presentation names never enter the API request or the persisted usage log.
    internal string Alias=>Index==0?Locale.T("本地 · 轻快"):Index==1?Locale.T("本地 · 进阶"):Index==2?Locale.T("本地 · 自定"):Locale.T("云端 · ")+(Index-2).ToString("00");
    // Indices 1 and 2 stay reserved for old settings and usage records.
    internal bool Available=>Index!=1&&Index!=2;
    internal bool Claude=>Index==7;
    public bool Managed => Index==0;
    public bool Local => Index<3;
    public string Key {
        get {
            if(Secret=="")return "";
            try{return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(Secret),null,DataProtectionScope.CurrentUser));}
            catch{return "";}
        }
        set { Secret=string.IsNullOrWhiteSpace(value)?"":Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value.Trim()),null,DataProtectionScope.CurrentUser)); }
    }
    public Profile(int i,string name,string host,string model){Index=i;Name=name;Base=host;Model=model;}
    internal string DisplayName=>Locale.T(Name);
    public override string ToString()=>DisplayName;
    public string Endpoint(){
        if(!Available||Managed)throw new InvalidOperationException();
        var u=new Uri(Base.Trim().TrimEnd('/')+(Claude?"/messages":"/chat/completions"));
        if(Local && (!(IPAddress.TryParse(u.Host.Trim('[',']'),out var ip) && IPAddress.IsLoopback(ip) || u.Host=="localhost") || (u.Scheme!="http" && u.Scheme!="https")))throw new Exception(Locale.T("本机服务地址只支持 localhost 或 127.0.0.1。"));
        if(!Local && Base!=Config.Defaults()[Index].Base)throw new Exception(Locale.T("云端地址与官方接口不符。"));
        return u.AbsoluteUri;
    }
}
class Config {
    static readonly string dir=Locale.UserDirectory;
    static readonly string path=Path.Combine(dir,"settings.json");
    public int Selected;
    public bool Speak=true,Hover;
    internal System.Windows.Forms.Keys[] Shortcuts=ShortcutKeys.Defaults();
    public VoiceChoice Tone=new VoiceChoice{speaker=Locale.English?108:103};
    public ExplanationChoice Explanation=new ExplanationChoice();
    public Profile[] List=Defaults();
    public Profile Active=>List[Selected];
    public static Profile[] Defaults()=>new[]{
        new Profile(0,"本地  ·  千问 4B 快速","","point-fast"),
        new Profile(1,"本地  ·  千问 35B","","point-35b"),
        new Profile(2,"本地  ·  自定义服务","http://127.0.0.1:8080/v1","local-model"),
        new Profile(3,"OpenAI  ·  GPT","https://api.openai.com/v1","gpt-5.4-mini"),
        new Profile(4,"DeepSeek","https://api.deepseek.com","deepseek-flash"),
        new Profile(5,"豆包  ·  火山方舟","https://ark.cn-beijing.volces.com/api/v3","doubao-seed-2-2-turbo-261215"),
        new Profile(6,"混元  ·  TokenHub","https://tokenhub.tencentmaas.com/v1","hy4"),
        new Profile(7,"Claude  ·  Anthropic","https://api.anthropic.com/v1","claude-haiku-4-5")
    };
    public class Saved {public int[] shortcuts;public int selected;public bool speak,hover;public string[] models,secrets;public bool[] vision;public string local;public VoiceChoice tone;public ExplanationChoice explanation;}
    public void Save(){
        var data=new Saved {shortcuts=Shortcuts.Select(k=>(int)k).ToArray(),selected=Selected,speak=Speak,hover=Hover,tone=Tone,explanation=Explanation.Normalized(),models=List.Select(x=>x.Model).ToArray(),secrets=List.Select(x=>x.Secret).ToArray(),vision=List.Select(x=>x.Vision).ToArray(),local=List[2].Base};
        Directory.CreateDirectory(dir);
        File.WriteAllText(path,new JavaScriptSerializer().Serialize(data),Encoding.UTF8);
    }
    public static Config Read(){
        try{return Restore(File.ReadAllText(path));}catch(IOException){return new Config();}catch(UnauthorizedAccessException){return new Config();}
    }
    internal static Config Restore(string json){
        var c=new Config();
        try{
            var data=new JavaScriptSerializer().Deserialize<Saved>(json);
            c.Shortcuts=ShortcutKeys.Read(data.shortcuts);
            for(int i=2;i<c.List.Length;i++){
                if(i<(data.models?.Length??0)&&!string.IsNullOrWhiteSpace(data.models[i]))c.List[i].Model=data.models[i];
                if(i<(data.secrets?.Length??0))c.List[i].Secret=data.secrets[i]??"";
                if(i<(data.vision?.Length??0))c.List[i].Vision=data.vision[i];
            }
            c.List[2].Base=data.local??c.List[2].Base;c.Speak=data.speak;c.Hover=data.hover;
            c.Explanation=(data.explanation??new ExplanationChoice()).Normalized();
            if(data.tone!=null&&data.tone.speaker<103){
                data.tone.speaker=103;data.tone.pitch=0;
            }
            if(data.tone?.Valid()==true){
                c.Tone=data.tone;
                c.Tone.latencyRevision=2;
                if(c.Tone.style<0||c.Tone.style>3)c.Tone.style=0;
            }
            if(data.selected>=0 && data.selected<c.List.Length&&c.List[data.selected].Available)c.Selected=data.selected;
        }catch{return new Config();}
        return c;
    }
}
}
