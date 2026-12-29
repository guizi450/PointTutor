"""Synthetic audio only. No input or output device is opened."""
from pathlib import Path
import sys,threading,time,types,io,contextlib,runpy
root=Path(__file__).resolve().parents[1]
sys.path[:0]=[str(root/'src/workers'),str(root/'runtime/py')]
import numpy as np
from tts_worker import QwenClient
class Source:
    def __init__(self,**kwargs): self.at=0
    def __enter__(self):return self
    def __exit__(self,*args):pass
    def read(self,n):
        x=signal[self.at:self.at+n]
        self.at+=n
        return np.pad(x,(0,n-len(x)))[:,None],False
sys.modules['sounddevice']=types.SimpleNamespace(InputStream=Source,check_input_settings=lambda **k:None)
sys.argv=sys.argv[:1]
sys.stdin=io.StringIO('')
speech=runpy.run_path(str(root/'src/workers/speech_worker.py'))
client=QwenClient()
try:
    for i,text in enumerate(["做好了","我做好了","还没做好","没找到","重讲","上一步","暂停"]):
        data=b''.join(client.stream(dict(epoch=i+1,sid=103,speed=100,pitch=0,volume=88,style=0,preview=False),text,lambda:True,lambda s:None))
        wave=np.frombuffer(data,dtype='<i2').astype(np.float32)/32768
        samples=np.interp(np.arange(0,len(wave),1.5),np.arange(len(wave)),wave).astype(np.float32)
        signal=np.pad(samples,(160000,24000))
        with contextlib.redirect_stdout(io.StringIO()):
            result=speech['capture']('1',threading.Event(),threading.Event(),True)
        print(text,'->',result,flush=True)
        assert len(result)>0
finally:
    client.close()
    speech['decoder'].shutdown()
