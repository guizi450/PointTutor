import sys,numpy as np
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"src"/"workers"))
from tempo_audio import Tempo,stretch
sr=24000
t=np.arange(3*sr)/sr
source=(np.sin(2*np.pi*440*t)*14000).astype("<i2")
for speed in [100,105,150,180,200,300,500]:
    x=Tempo(speed);out=[]
    for i in range(0,len(source),3840):out.append(x.feed(source[i:i+3840].tobytes()))
    out.append(x.feed(final=True));result=np.frombuffer(b"".join(out),dtype="<i2")
    target=round(len(source)/(speed/100.))
    assert abs(len(result)-target)<=1,(speed,len(result),target)
    core=result[500:-500] if len(result)>2000 else result
    freq=np.argmax(np.abs(np.fft.rfft(core*np.hanning(len(core)))))*sr/len(core)
    assert abs(freq-440)<25,(speed,freq)
    if speed==100:assert np.array_equal(result,source)
    print("rate",speed/100,"samples",len(result),"pitch Hz",round(freq,1))
