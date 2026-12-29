using System;
using System.Linq;
using System.Speech.Synthesis;
using System.Speech.Recognition;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
namespace PointTutor {
sealed class Voice:IDisposable {
    readonly LocalSpeech fast=new LocalSpeech();
    readonly ReaderVoice neural=new ReaderVoice();
    internal VoiceChoice Tone=new VoiceChoice();
    volatile int windowsInput,viseme;
    internal int Level=>fast.Listening?fast.Level:active!=null?windowsInput:
        speaker?.State==SynthesizerState.Speaking?viseme:neural.Level;
    internal string OutputStatus=>StatusFor(Tone.speaker);
    internal string StatusFor(int id){
        if(id==-1||neural.Unavailable)return Locale.T("正在使用系统朗读");
        switch(neural.QwenStatus){
            case "READY":return Locale.T("自然朗读已就绪");
            case "LOADING":return Locale.T("正在准备声音…");
            case "FALLBACK":return Locale.T("已回退至系统朗读");
            default:return Locale.T("首次试听将加载声音");
        }
    }
    internal void WarmNatural()=>neural.Warm(Tone);
    internal long SpeechEndTicks=>fast.Ready?fast.SpeechEndTicks:0;
    internal void BeginAnswer()=>neural.BeginAnswer(Tone);
    internal void Seal(string answer)=>neural.Seal(answer);
    internal void Forget()=>neural.Forget();
    internal void ReadLesson(string text){
        if(Tone.speaker>=103&&neural.QwenStatus!="READY"&&speaker!=null){
            Silence();
            neural.Warm(Tone);
            if(SpeakWindows(MathText.Narrate(text),Tone))return;
        }
        Repeat(text);
    }
    internal bool Repeat(string answer){
        Silence();
        if(neural.Replay(answer,Tone))return true;
        BeginAnswer();
        if(Say(MathText.Narrate(answer)))Seal(answer);
        return false;
    }
    SpeechSynthesizer speaker;
    SpeechRecognitionEngine recognizer;
    TaskCompletionSource<string> active;
    string err;
    public Voice(){
        try{
            speaker=new SpeechSynthesizer();
            speaker.VisemeReached+=(_,e)=>viseme=e.Viseme==0?0:25+e.Viseme*3;
            var v=speaker.GetInstalledVoices().FirstOrDefault(x=>x.Enabled && x.VoiceInfo.Culture.TwoLetterISOLanguageName==(Locale.English?"en":"zh"));
            if(v!=null)speaker.SelectVoice(v.VoiceInfo.Name);
            speaker.Rate=2;
            speaker.SetOutputToDefaultAudioDevice();
        }catch{speaker=null;}
    }
    internal static SpeechRecognitionEngine Create(){
        var installed=SpeechRecognitionEngine.InstalledRecognizers();
        var info=installed.FirstOrDefault(x=>x.Culture.Name==(Locale.English?"en-US":"zh-CN"))??installed.FirstOrDefault(x=>x.Culture.TwoLetterISOLanguageName==(Locale.English?"en":"zh"))??installed.FirstOrDefault();
        if(info==null)throw new Exception(Locale.T("未找到 Windows 简体中文语音识别器。"));
        var rec=new SpeechRecognitionEngine(info);
        rec.LoadGrammar(new DictationGrammar{Weight=0.6f});
        var choices=info.Culture.TwoLetterISOLanguageName=="en"?new Choices("What does this mean","What is this","How do I use this","What does this parameter do","Give me an example","Why","Translate this","Explain this code","Explain more simply"):new Choices("这是什么意思","这里是什么意思","这个是什么","这个怎么用","这个参数有什么用","这个调大会怎样","再举个例子","为什么","翻译一下","解释一下这段代码","讲简单一点");
        var g=new GrammarBuilder {Culture=info.Culture};g.Append(choices);
        rec.LoadGrammar(new Grammar(g){Priority=10,Weight=1f});
        rec.InitialSilenceTimeout=TimeSpan.FromSeconds(6);
        rec.EndSilenceTimeout=TimeSpan.FromMilliseconds(350);
        rec.EndSilenceTimeoutAmbiguous=TimeSpan.FromMilliseconds(600);
        return rec;
    }
    public void Init(){
        neural.Failure=s=>SpeakWindows(s,Tone);
        neural.Start();
        neural.Warm(Tone);
        fast.Start();
        try{recognizer=Create();recognizer.RecognizeCompleted+=Done;recognizer.AudioLevelUpdated+=(_,e)=>windowsInput=e.AudioLevel;}
        catch(Exception e){err=e.Message;}
    }
    void Done(object sender,RecognizeCompletedEventArgs e){
        try{recognizer.SetInputToNull();}catch{}
        var promise=Interlocked.Exchange(ref active,null);
        if(promise==null)return;
        if(e.Cancelled)promise.TrySetCanceled();
        else if(e.Error!=null)promise.TrySetException(e.Error);
        else if(string.IsNullOrWhiteSpace(e.Result?.Text))promise.TrySetException(new Exception(Locale.T("没有听清。目标已保留，可以键入问题或再次提问。")));
        else promise.TrySetResult(e.Result.Text);
    }
    public bool Listening=>active!=null||fast.Listening;
    internal bool Playing=>neural.Playing||speaker?.State==SynthesizerState.Speaking;
    public Task<string> Listen(bool commands=false){
        if(fast.Ready)return fast.Listen(commands);
        if(recognizer==null)throw new Exception(err??Locale.T("语音组件还在加载，请稍后再试。"));
        if(active!=null)throw new Exception(Locale.T("正在关闭上一次收音，请再按一次。"));
        var task=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        windowsInput=0;active=task;
        try{
            recognizer.SetInputToDefaultAudioDevice();
            recognizer.RecognizeAsync(RecognizeMode.Single);
        }catch(Exception e){
            active=null;
            try{recognizer.SetInputToNull();}catch{}
            throw new Exception(Locale.T("麦克风不可用，请检查默认输入和权限。")+e.Message);
        }
        return task.Task;
    }
    public void Finish(){fast.Stop(false);if(active!=null)try{recognizer.RecognizeAsyncStop();}catch{}}
    public void Cancel(){
        fast.Stop(true);
        if(active!=null)try{recognizer.RecognizeAsyncCancel();}catch{}
        Silence();
    }
    public void Silence(){neural.Stop();try{speaker?.SpeakAsyncCancelAll();}catch{}}
    public bool Say(string s,VoiceChoice choice=null){
        string t=s.Trim();
        if(t=="")return true;
        var tone=choice??Tone;
        return neural.Queue(t,tone,choice!=null)||SpeakWindows(t,tone);
    }
    bool SpeakWindows(string t,VoiceChoice tone){
        if(speaker==null)return false;
        try{
            speaker.Rate=Math.Min(10,Math.Max(-10,(int)Math.Round((tone.speed-100)/9.0)));
            speaker.Volume=tone.volume;speaker.SpeakAsync(t);return true;
        }catch{return false;}
    }
    public void Dispose(){Cancel();neural.Dispose();fast.Dispose();recognizer?.Dispose();speaker?.Dispose();}
}
class Phrases {
    string pending="";
    readonly bool fast;
    bool first=true;
    readonly bool flowing;
    public Phrases(bool fast=true,bool flowing=false){this.fast=fast;this.flowing=flowing;}
    public void Push(string chunk,Action<string> voice,bool last=false){
        foreach(char ch in chunk){
            pending+=ch;
            // Give the voice model both halves of a short question and answer.
            bool join=flowing&&!first&&pending.Length<22&&"？?".IndexOf(ch)>=0;
            int limit=Locale.English?(first?45:fast?130:180):(first?(flowing?12:10):fast?40:65);
            if(!join&&(("。！？!?\n；".IndexOf(ch)>=0||(Locale.English&&ch==' '&&pending.Length>=8&&pending[pending.Length-2]=='.')) || pending.Length>=limit && "，,：".IndexOf(ch)>=0) && !MathText.Incomplete(pending)){
                if(first&&!string.IsNullOrWhiteSpace(MathText.Speak(pending,true)))first=false;
                voice(pending);pending="";
            }
        }
        if(last && pending.Length>0){voice(pending);pending="";}
    }
}
}
