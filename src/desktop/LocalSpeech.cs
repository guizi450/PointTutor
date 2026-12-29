using System;
using System.IO;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;
namespace PointTutor {
sealed class LocalSpeech:IDisposable {
    readonly object gate=new object();
    Process process;
    TaskCompletionSource<string> current;
    int id;
    public volatile bool Ready;
    public volatile int Level;
    public long SpeechEndTicks;
    public bool Listening{get{lock(gate)return current!=null;}}
    public void Start(){
        if(!File.Exists(Path.Combine(Engine.Runtime,"models","asr","model.int8.onnx")))return;
        var home=ProjectPaths.Root;
        string py=ProjectPaths.Python;
        if(string.IsNullOrWhiteSpace(py)||!File.Exists(py))return;
        var si=new ProcessStartInfo(py,"-u \""+Path.Combine(ProjectPaths.Workers,"speech_worker.py")+"\""){
            CreateNoWindow=true,UseShellExecute=false,WorkingDirectory=home,RedirectStandardInput=true,RedirectStandardError=true,RedirectStandardOutput=true,StandardOutputEncoding=Encoding.UTF8
        };
        try{
            process=new Process{StartInfo=si,EnableRaisingEvents=true};
            process.OutputDataReceived+=(_,e)=>{lock(gate){
                if(e.Data==null)return;
                if(e.Data=="READY"){Ready=true;return;}
                var prefix=id+" ";
                if(current==null||!e.Data.StartsWith(prefix))return;
                var text=e.Data.Substring(prefix.Length).Trim();
                if(text.StartsWith("!elapsed ")){
                    if(int.TryParse(text.Substring(9),out int elapsed))
                        SpeechEndTicks=Stopwatch.GetTimestamp()-elapsed*Stopwatch.Frequency/1000;
                    return;
                }
                if(text.StartsWith("!level ")){
                    if(int.TryParse(text.Substring(7),out var level))Level=level;
                    return;
                }
                if(text=="!idle")current.TrySetResult("");
                else if(text=="!audio")current.TrySetException(new Exception(Locale.T("无法录音，检查麦克风和 Windows 权限。")));
                else if(text=="")current.TrySetException(new Exception(Locale.T("没听清，请靠近麦克风，或在下方输入问题。")));
                else current.TrySetResult(text);
                current=null;
            }};
            process.Exited+=(_,e)=>{lock(gate){
                Ready=false;current?.TrySetException(new Exception(Locale.T("本机语音服务已退出，将使用 Windows 识别。")));current=null;
            }};
            process.Start();process.BeginOutputReadLine();process.BeginErrorReadLine();
        }catch{Ready=false;}
    }
    public Task<string> Listen(bool commands=false){
        lock(gate){
            if(current!=null)throw new InvalidOperationException(Locale.T("正在录音。"));
            var tcs=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            Level=0;SpeechEndTicks=0;current=tcs;
            try{process.StandardInput.WriteLine((commands?"WAIT ":"")+(++id));}
            catch{current=null;Ready=false;throw;}
            return tcs.Task;
        }
    }
    public void Stop(bool cancel){
        lock(gate){
            if(current==null)return;
            try{process.StandardInput.WriteLine(cancel?"CANCEL":"STOP");}catch{}
            if(cancel){current.TrySetCanceled();current=null;}
        }
    }
    public void Dispose(){
        Stop(true);
        try{process?.StandardInput.Close();if(process!=null&&!process.HasExited&&!process.WaitForExit(350))process.Kill();}catch{}
        process?.Dispose();
    }
}
}
