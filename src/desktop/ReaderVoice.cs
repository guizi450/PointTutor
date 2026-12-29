using System;
using System.Text;
using System.IO;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace PointTutor {
class VoiceChoice {
    public int speaker=103,speed=100,pitch=0,volume=88,latencyRevision=0;
    public int style=0;
    public VoiceChoice Copy()=>(VoiceChoice)MemberwiseClone();
    internal bool Same(VoiceChoice b)=>b!=null&&speaker==b.speaker&&style==b.style&&pitch==b.pitch&&speed==b.speed&&volume==b.volume;
    public bool Valid()=> (speaker==-1 || speaker>=103&&speaker<=111) && speed>=100&&speed<=500 && pitch>=-3&&pitch<=3 && volume>=5&&volume<=100;
}
sealed class ReaderVoice:IDisposable {
    readonly object gate=new object();
    Process worker;
    int epoch;
    bool disposed;
    readonly PcmOutput pcm=new PcmOutput();
    // A FIFO seal from the worker is a barrier after every phrase of an
    // answer. Until it arrives, no partial answer is eligible for replay.
    MemoryStream writing;
    VoiceChoice recordingTone,cachedTone;
    string pendingText,cachedText;
    byte[] cached;
    void DropDraft(){writing?.Dispose();writing=null;pendingText=null;recordingTone=null;}
    internal void Forget(){
        lock(gate){DropDraft();cached=null;cachedTone=null;cachedText=null;}
    }
    internal void BeginAnswer(VoiceChoice tone){
        lock(gate){
            Forget();
            if(!disposed&&!Unavailable&&tone.speaker>=103){
                writing=new MemoryStream();recordingTone=tone.Copy();
            }
        }
    }
    internal void Seal(string answer){
        lock(gate){
            if(writing==null||disposed||Unavailable||worker==null)return;
            pendingText=answer;
            try{worker.StandardInput.WriteLine("{\"epoch\":"+epoch+",\"seal\":true}");}
            catch{DropDraft();}
        }
    }
    void Commit(){
        if(writing!=null&&writing.Length>44&&pendingText!=null){
            cached=writing.ToArray();
            BitConverter.GetBytes(cached.Length-8).CopyTo(cached,4);
            BitConverter.GetBytes(cached.Length-44).CopyTo(cached,40);
            cachedText=pendingText;cachedTone=recordingTone;
        }
        DropDraft();
    }
    internal bool HasReplay {get{lock(gate)return cached!=null;}}
    internal bool Playing {get{lock(gate)return (writing!=null&&!Unavailable)||pcm.Playing;}}
    internal bool Replay(string answer,VoiceChoice tone){
        lock(gate){
            if(disposed||cached==null||cachedText!=answer||!cachedTone.Same(tone))return false;
            try{
                if(TestSink!=null)TestSink(cached);else pcm.Queue(cached);
                return true;
            }catch{pcm.Stop();return false;}
        }
    }
    internal int Level {get{lock(gate)return pcm.Level();}}
    public volatile bool Ready,Unavailable;
    internal volatile string QwenStatus="IDLE";
    internal Action<string> Failure;
    internal Action<byte[]> TestSink {get;set;}
    internal Action TestStreamDone {get;set;}
    internal void Start(){
        string home=ProjectPaths.Root;
        var python=ProjectPaths.Python;if(string.IsNullOrWhiteSpace(python)){Unavailable=true;return;}
        var psi=new ProcessStartInfo(python,"-u \""+Path.Combine(ProjectPaths.Workers,"tts_worker.py")+"\""){
            WorkingDirectory=home,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true
        };
        psi.EnvironmentVariables["POINTTUTOR_UI_LANGUAGE"]=Locale.English?"en":"zh";
        try{
            worker=new Process{StartInfo=psi,EnableRaisingEvents=true};
            worker.Exited+=(s,e)=>{Unavailable=true;Ready=false;};
            worker.Start();
            worker.BeginErrorReadLine();
            Task.Run(async ()=>{
                try{
                    var read=worker.StandardOutput;
                    string line;
                    while((line=await read.ReadLineAsync().ConfigureAwait(false))!=null){
                        if(line=="READY"){Ready=true;continue;}
                        if(line.StartsWith("QWEN ")){QwenStatus=line.Substring(5);continue;}
                        string[] fields=line.Split(new[]{' '},3);
                        if(fields.Length!=3||!int.TryParse(fields[0],out int n))continue;
                        lock(gate){
                            if(disposed||epoch!=n)continue;
                            if(fields[1]=="SEALED"){Commit();continue;}
                            if(fields[1]=="UNCACHED"){DropDraft();continue;}
                            if(fields[1]=="ERROR"){
                                DropDraft();
                                Failure?.Invoke(Encoding.UTF8.GetString(Convert.FromBase64String(fields[2])));
                                continue;
                            }
                            if(fields[1]=="END"){TestStreamDone?.Invoke();continue;}
                            var wave=Convert.FromBase64String(fields[2]);
                            var pause=int.Parse(fields[1]);
                            if(pause>0){
                                Array.Resize(ref wave,wave.Length+pause*48);
                                BitConverter.GetBytes(wave.Length-8).CopyTo(wave,4);
                                BitConverter.GetBytes(wave.Length-44).CopyTo(wave,40);
                            }
                            if(writing!=null){
                                if(writing.Length+wave.Length>12*1024*1024)DropDraft();
                                else{
                                    int skip=writing.Length==0?0:44;
                                    writing.Write(wave,skip,wave.Length-skip);
                                }
                            }
                            if(TestSink!=null)TestSink(wave);
                            else try{pcm.Queue(wave);}catch{DropDraft();Unavailable=true;pcm.Stop();}
                        }
                    }
                }catch{Unavailable=true;}
            });
        }catch{Unavailable=true;}
    }
    internal void Warm(VoiceChoice tone){
        if(tone.speaker<103)return;
        lock(gate){
            if(disposed||Unavailable||worker==null)return;
            try{worker.StandardInput.WriteLine(new JavaScriptSerializer().Serialize(new {epoch,warm=true}));}
            catch{Unavailable=true;}
        }
    }
    internal bool Queue(string text,VoiceChoice tone,bool preview=false){
        lock(gate){
            if(writing!=null&&(!recordingTone.Same(tone)||preview))DropDraft();
            if(disposed||Unavailable||worker==null||tone.speaker<103)return false;
            try{
                string encoded=Convert.ToBase64String(Encoding.UTF8.GetBytes(text));
                var payload=new {epoch,text=encoded,sid=tone.speaker,tone.speed,tone.pitch,tone.volume,tone.style,preview};
                worker.StandardInput.WriteLine(new JavaScriptSerializer().Serialize(payload));
                return true;
            }catch{Unavailable=true;return false;}
        }
    }
    public void Stop(){
        lock(gate){
            if(disposed)return;
            epoch++;DropDraft();
            pcm.Stop();
            if(worker!=null&&!Unavailable)try{worker.StandardInput.WriteLine("{\"epoch\":"+epoch+"}");}catch{Unavailable=true;}
        }
    }
    public void Dispose(){
        Stop();lock(gate){disposed=true;Forget();}
        try{worker?.StandardInput.Close();if(worker!=null&&!worker.HasExited&&!worker.WaitForExit(300))worker.Kill();}catch{}
        worker?.Dispose();pcm.Dispose();
    }
}
}
