import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"src"/"workers"))
import tts_worker as t
import time,numpy as np

def pitch(samples):
    samples=np.asarray(samples)
    vals=[]
    for i in range(0,len(samples)-1100,360):
        x=samples[i:i+1100].astype('float64')
        if np.std(x)<.025:continue
        x-=np.mean(x)
        corr=np.correlate(x,x,mode='full')[1099:]
        l=64+np.argmax(corr[64:315])
        if corr[l]>corr[0]*.45:vals.append(24000/l)
    return list(map(round,np.percentile(vals,[20,50,80]))) if vals else []
def show(m,sid):
    st=time.perf_counter()
    a=m.generate("你看，这个公式很简单。",sid=sid,speed=1.05)
    print(sid,round(time.perf_counter()-st,2),round(len(a.samples)/24000,2),pitch(a.samples),flush=True)
if len(sys.argv)>1:
    model=t.load_model(3)
    for i in range(int(sys.argv[1]),103,int(sys.argv[2])):show(model,i)
else:
    for threads in (8,4,2):
        m=t.load_model(threads)
        show(m,3);show(m,58)
