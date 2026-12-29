"""Qwen speech streaming and interruptible playback for PointTutor."""
from pathlib import Path
import sys, os, time, re, json, base64, threading, queue, subprocess
base=Path(__file__).resolve().parents[2]/'runtime'
sys.path.insert(0,str(base/'py'))
from tempo_audio import Tempo,AdaptiveLead

def pieces(text,limit=110):
    english=os.environ.get('POINTTUTOR_UI_LANGUAGE')=='en'
    text=re.sub(r'https?://\S+','link' if english else '链接',text)
    text=re.sub(r'(\d+(?:\.\d+)?)\s*%',r'\1 percent' if english else r'百分之\1',text)
    if not english:text=re.sub(r'(?<=\d)\.(\d+)',lambda m:'点'+m[1].translate(str.maketrans('0123456789','零一二三四五六七八九')),text)
    text=text.replace('`','').replace('\n','. ' if english else '。').strip()
    while text:
        n=min(len(text),limit)
        if n<len(text):
            split=max(text.rfind(c,10,n) for c in '。！？；，、：,.!?:; ')
            if split>=10:n=split+1
        part,text=text[:n].strip(),text[n:].strip()
        if part and re.search(r'[\w\u4e00-\u9fff]',part):yield part

class QwenClient:
    """Lazy persistent process, isolated dependencies and explicit fallback status."""
    def __init__(self):
        self.proc=None
        self.lines=None
        self.retry_after=0
    def close(self):
        proc,self.proc=self.proc,None
        if proc is not None:
            if proc.poll() is None:
                proc.terminate()
                try:proc.wait(4)
                except subprocess.TimeoutExpired:proc.kill();proc.wait()
            if proc.stdin:proc.stdin.close()
            if proc.stdout:proc.stdout.close()
    def receive(self,timeout,valid):
        end=time.monotonic()+timeout
        while time.monotonic()<end:
            if not valid():raise InterruptedError()
            try:
                line=self.lines.get(timeout=.2)
                if line is None:raise RuntimeError("Qwen process exited")
                return line
            except queue.Empty:pass
        raise TimeoutError("Qwen synthesis timed out")
    def ensure(self,valid,notify):
        if self.proc is not None and self.proc.poll() is None:return
        if time.monotonic()<self.retry_after:raise RuntimeError("Qwen retry cooldown")
        self.close()
        home=base.parent
        python=home/".qwen-fast-env"/"Scripts"/"python.exe"
        if not python.is_file():raise FileNotFoundError("Qwen environment unavailable")
        notify("LOADING")
        logdir=home/"artifacts"/"logs"
        logdir.mkdir(parents=True,exist_ok=True)
        with open(logdir/"qwen-stream.log","ab") as log:
            self.proc=subprocess.Popen([str(python),"-u",str(home/"src"/"workers"/"qwen_stream_worker.py")],cwd=str(home),
                stdin=subprocess.PIPE,stdout=subprocess.PIPE,stderr=log,text=True,encoding="utf8",bufsize=1,
                env={**os.environ,"PYTHONUTF8":"1","HF_HUB_OFFLINE":"1","TRANSFORMERS_OFFLINE":"1"},
                creationflags=subprocess.CREATE_NO_WINDOW)
        proc=self.proc
        lines=self.lines=queue.Queue()
        def read():
            try:
                for line in proc.stdout:lines.put(line.rstrip("\r\n"))
            finally:lines.put(None)
        threading.Thread(target=read,daemon=True).start()
        if self.receive(240,valid)!="READY":raise RuntimeError("Qwen init failed")
        notify("READY")
    def stream(self,cmd,part,valid,notify):
        self.ensure(valid,notify)
        if not valid():return
        self.proc.stdin.write(json.dumps({**cmd,"text":part},ensure_ascii=False)+"\n")
        self.proc.stdin.flush()
        cancel_sent=False
        deadline=time.monotonic()+120
        # Drain the old request after cancellation but keep captured CUDA graphs.
        while True:
            if not valid() and not cancel_sent:
                self.proc.stdin.write(json.dumps({"cancel":cmd["epoch"]})+"\n")
                self.proc.stdin.flush()
                cancel_sent=True
            try:
                reply=self.receive(1,lambda:True)
            except TimeoutError:
                # If child is hung, a bounded request watchdog below will reset it.
                if time.monotonic()>deadline:raise TimeoutError("Qwen streaming timeout")
                continue
            if reply=="END":return
            if not reply.startswith("PCM "):raise RuntimeError("Qwen stream failed")
            if valid():
                pcm=base64.b64decode(reply[4:])
                if pcm:yield pcm
    def failed(self):
        self.close()
        self.retry_after=time.monotonic()+20

def run():
    import io,wave
    jobs=queue.Queue()
    current=0
    natural_requested=False
    qwen=QwenClient()
    def notify(status):print("QWEN "+status,flush=True)
    def receive():
        nonlocal current,natural_requested
        for line in sys.stdin.buffer:
            cmd=json.loads(line)
            current=cmd['epoch']
            if cmd.get('warm'):natural_requested=True
            elif 'text' in cmd and not cmd.get('preview'):natural_requested=cmd.get('sid') in range(103,112)
            if 'text' in cmd or cmd.get('warm') or cmd.get('seal'):jobs.put(cmd)
        current=-1
        jobs.put(None)
    threading.Thread(target=receive,daemon=True).start()
    print("READY",flush=True)
    try:
        while (cmd:=jobs.get()) is not None:
            seq=cmd['epoch']
            valid=lambda: seq==current
            if not valid():continue
            if cmd.get('seal'):
                print(seq,"SEALED","-",flush=True)
                continue
            if cmd.get("warm"):
                try:qwen.ensure(lambda: current!=-1 and natural_requested,notify)
                except InterruptedError:qwen.close();notify("IDLE")
                except Exception:qwen.failed();notify("FALLBACK")
                continue
            try:
                if cmd["sid"] not in range(103,112):raise ValueError("Unknown voice")
                started=False
                for part in pieces(base64.b64decode(cmd["text"]).decode(),160):
                    if not valid():break
                    def emit(data,gap):
                        buf=io.BytesIO()
                        with wave.open(buf,"wb") as f:
                            f.setnchannels(1); f.setsampwidth(2); f.setframerate(24000)
                            f.writeframes(data)
                        print(seq,gap,base64.b64encode(buf.getvalue()).decode(),flush=True)
                    sent=False
                    tempo=Tempo(cmd["speed"])
                    lead=AdaptiveLead(cmd["speed"],part)
                    try:
                        for pcm in qwen.stream(cmd,part,valid,notify):
                            if valid():
                                sped=lead.feed(tempo.feed(pcm),len(pcm))
                                if sped:emit(sped,-1);sent=True;started=True
                        if valid():
                            tail=lead.feed(tempo.feed(final=True),0,final=True)
                            if tail:emit(tail,-1);sent=True;started=True
                        if valid() and sent:
                            # Single continuous audio stream, no pause per frame.
                            print(seq,"END","-",flush=True)
                    except InterruptedError:
                        if qwen.proc is not None:qwen.close()
                        notify("IDLE");break
                    except Exception:
                        qwen.failed();notify("FALLBACK")
                        print(seq,"UNCACHED","-",flush=True)
                        # Do not repeat the sentence if partial audio already played.
                        if sent:
                            if valid():print(seq,"END","-",flush=True)
                            continue
                        if valid() and not started:raise
                        break
            except Exception:
                print(seq,"ERROR",cmd["text"],flush=True)
    finally:
        qwen.close()

if __name__=="__main__":run()
