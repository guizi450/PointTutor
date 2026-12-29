"""Replay local fixtures rather than accessing the user's microphone."""
import sys,io,contextlib,threading,types,wave,time,runpy
from pathlib import Path
root=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(root/"runtime"/"py"))
import numpy as np
class Mic:
    def __init__(self,**kwargs): self.i=0
    def __enter__(self): self.t=time.perf_counter();return self
    def __exit__(self,*args): pass
    def read(self,n):
        part=samples[self.i:self.i+n]
        self.i+=n
        if realtime: time.sleep(max(0,self.t+self.i/16000-time.perf_counter()))
        return np.pad(part,(0,n-len(part)))[:,None],False
sys.modules['sounddevice']=types.SimpleNamespace(InputStream=Mic,check_input_settings=lambda **kw:None)
sys.stdin=io.StringIO()
w=runpy.run_path(str(root/'src/workers/speech_worker.py'))
def capture():
    out=io.StringIO()
    with contextlib.redirect_stdout(out):
        result=w["capture"]("0",threading.Event(),threading.Event())
    elapsed=int(out.getvalue().split("!elapsed ")[-1].strip())
    return result,elapsed
with wave.open(str(root/'tests/tmp/voice-style0.wav'),'rb') as f:
    data=np.frombuffer(f.readframes(f.getnframes()),np.int16).astype(np.float32)/32768.
    samples=np.interp(np.arange(len(data)*16000//f.getframerate())*f.getframerate()/16000,np.arange(len(data)),data).astype('float32')
# Remove artificially long TTS gaps to produce one contiguous utterance.
blocks=samples[:len(samples)//480*480].reshape(-1,480)
samples=np.concatenate([b for b in blocks if np.max(abs(b))>.013])
samples=np.r_[samples,np.zeros(480*14,np.float32)]
expected=w["transcribe"](samples,16000)
t=time.perf_counter();w["transcribe"](samples,16000)
full=round(1000*(time.perf_counter()-t))
realtime=True
got,elapsed=capture()
print("Full decode after endpoint",full,"ms; overlapped endpoint+decode",elapsed,"ms; result",got)
assert got and got==expected,(expected,got)
called=[]
def recognize(samples,sr):
    called.append(len(samples))
    return round(float(np.max(abs(samples))),2)
w['capture'].__globals__['transcribe']=recognize
realtime=False
tone=(.06*np.sin(2*np.pi*np.arange(9600)*180/16000)).astype('float32')
for pause in [210,390,450]:
    samples=np.concatenate([tone,np.zeros(16*pause,np.float32),tone*2])
    peak,_=capture()
    assert (peak>.08)==(pause<420),(pause,peak)
    print("Pause",pause,"ms, got second part:",peak>.08)
w["decoder"].shutdown()
