"""Offline timing test, never opens a speaker or microphone."""
import os,sys,subprocess,time,base64,json,statistics
from pathlib import Path
root=Path(__file__).resolve().parents[1]
def bench(worker):
    start=time.perf_counter()
    p=subprocess.Popen([sys.executable,'-B','-u',str(worker)],cwd=root,stdin=subprocess.PIPE,
        stdout=subprocess.PIPE,creationflags=subprocess.CREATE_NO_WINDOW)
    def send(**args):
        p.stdin.write(json.dumps(dict(args,epoch=1)).encode()+b'\n');p.stdin.flush()
    try:
        send(warm=True)
        while True:
            line=p.stdout.readline().strip()
            assert line and line!=b'QWEN FALLBACK',line
            if line==b'QWEN READY':break
        print(worker,'cold',round((time.perf_counter()-start)*1000),'ms',flush=True)
        firsts={}
        for rate in [150,200,200,200,200,200,150,150,300,500]:
            phrase="这个公式算的是周围的点有多密。"
            a=time.perf_counter()
            send(text=base64.b64encode(phrase.encode()).decode(),sid=103,pitch=0,volume=88,speed=rate,style=0)
            first=None;audio=0;gap=0;chunks=0
            while True:
                line=p.stdout.readline().strip()
                if line==b'READY':continue
                if line==b'1 END -':break
                assert line.startswith(b'1 -1 '),line[:40]
                chunks+=1
                t=(time.perf_counter()-a)*1000
                if first is None:first=t
                gap=max(gap,t-first-audio)
                audio+=(len(base64.b64decode(line.split()[2]))-44)/48
            firsts.setdefault(rate,[]).append(first)
            print(rate,'first',round(first),'chunks',chunks,'duration',round(audio),'missing lead',round(gap),flush=True)
        print('median first ms',{r:round(statistics.median(x)) for r,x in firsts.items()},flush=True)
    finally:
        p.stdin.close()
        try:p.wait(5)
        except subprocess.TimeoutExpired:p.kill();p.wait()
if __name__=='__main__':bench(root/'src/workers/tts_worker.py')
