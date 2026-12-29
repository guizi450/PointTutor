"""Stateful, pitch-preserving PCM time-scale modification (WSOLA).
Input/output: signed 16-bit 24 kHz mono PCM; 1x is bit-identical.
The playback lead for fast speech is estimated independently of WSOLA.
"""
import time
import numpy as np

class AdaptiveLead:
    """Measure generated seconds per second, allowing for CUDA load and jitter."""
    def __init__(self, speed, text):
        self.ratio=speed/100.
        self.open=speed<=180
        self.duration=max(.45,sum(.23 if ord(c)>127 else .087 for c in text))
        self.waiting=bytearray()
        self.last=None
        self.rtf=None
        self.raw=0.

    def feed(self, pcm, source_bytes, final=False, now=None):
        if self.open:return pcm
        now=time.perf_counter() if now is None else now
        self.waiting.extend(pcm)
        seconds=source_bytes/48000.
        self.raw+=seconds
        ready=final
        if self.last is not None and seconds:
            gap=now-self.last
            cost=gap/seconds
            self.rtf=cost if self.rtf is None else .62*self.rtf+.38*cost
            # Hold enough to cover the predicted deficit for the *rest* of
            # this sentence. A slow producer needs more lead at 3–5x.
            deficit=max(0.,1.08*self.rtf-1./self.ratio)
            remaining=max(seconds,self.duration-self.raw)
            need=max(.095,seconds*self.rtf+.035)+deficit*remaining
            ready=ready or len(self.waiting)/48000.>=need
        self.last=now
        if not ready:return b''
        self.open=True
        result=bytes(self.waiting)
        self.waiting.clear()
        return result

class Tempo:
    HOP=480
    WINDOW=960
    SEEK=144
    def __init__(self,speed):
        self.ratio=max(1.,min(5.,speed/100.))
        self.buffer=np.empty(0,np.float32)
        self.base=self.received=self.produced=0
        self.nominal=0.
        self.tail=None
        self.fade=np.linspace(0,1,self.HOP,dtype=np.float32)
        self.finished=False
    def feed(self,pcm=b"",final=False):
        if self.finished:return b""
        if self.ratio==1:
            if final:self.finished=True
            return pcm
        incoming=np.frombuffer(pcm,dtype="<i2").astype(np.float32)
        if len(incoming):
            self.buffer=np.concatenate((self.buffer,incoming));self.received+=len(incoming)
        target=int(round(self.received/self.ratio))
        if final:self.buffer=np.pad(self.buffer,(0,self.WINDOW+self.SEEK))
        out=[]
        while self.produced<target:
            left=target-self.produced
            if not final and left<self.HOP:break
            if self.tail is None:
                if len(self.buffer)<self.WINDOW:break
                frame=self.buffer[:self.WINDOW]
                block=frame[:self.HOP]
                self.tail=frame[self.HOP:].copy()
                self.nominal=self.HOP*self.ratio
            else:
                center=int(round(self.nominal))
                lo=max(self.base,center-self.SEEK)
                hi=min(center+self.SEEK,self.base+len(self.buffer)-self.WINDOW)
                if not final and hi<center+self.SEEK:break
                if hi<lo:break
                a,b=lo-self.base,hi-self.base
                seg=self.buffer[a:b+self.HOP]
                ref=self.tail
                if np.dot(ref,ref)>1.:
                    corr=np.correlate(seg,ref,mode="valid")
                    power=np.r_[0.,np.cumsum(seg.astype(np.float64)**2)]
                    norms=np.sqrt(np.maximum(power[self.HOP:]-power[:-self.HOP],1.))
                    score=corr/norms
                    # Gentle preference for nominal step instead of long-term drift.
                    score-=.02*np.max(np.abs(score),initial=0)*np.abs(np.arange(lo,hi+1)-center)/self.SEEK
                    pos=a+int(np.argmax(score))
                else:pos=max(a,min(b,center-self.base))
                frame=self.buffer[pos:pos+self.WINDOW]
                block=ref*(1-self.fade)+frame[:self.HOP]*self.fade
                self.tail=frame[self.HOP:].copy()
                self.nominal+=self.HOP*self.ratio
            count=min(left,self.HOP)
            out.append(block[:count].copy());self.produced+=count
            keep=max(self.base,min(self.received,int(round(self.nominal))-self.SEEK))
            cut=keep-self.base
            if cut>0:self.buffer=self.buffer[cut:].copy();self.base=keep
        if final:self.finished=True
        if not out:return b""
        return np.clip(np.concatenate(out),-32768,32767).astype("<i2").tobytes()

def stretch(pcm,speed):
    return Tempo(speed).feed(pcm,final=True)
