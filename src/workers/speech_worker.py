"""Keep one CPU recognizer resident. Open audio only during a listen request."""
from pathlib import Path
import sys, threading, time, wave, os
from concurrent.futures import ThreadPoolExecutor
root=Path(__file__).resolve().parents[2]/'runtime'
sys.path.insert(0,str(root/'py'))
import numpy as np
import sherpa_onnx
sys.stdout.reconfigure(encoding='utf-8',line_buffering=True)
speech=root/'models'/'asr'
rec=sherpa_onnx.OfflineRecognizer.from_sense_voice(
    model=str(speech/'model.int8.onnx'),tokens=str(speech/'tokens.txt'),
    num_threads=min(12,os.cpu_count() or 4),language='auto',use_itn=True,provider="cpu")
def transcribe(samples,sr):
    stream=rec.create_stream()
    stream.accept_waveform(sr,samples)
    rec.decode_stream(stream)
    return stream.result.text.strip().replace('\n',' ')
if len(sys.argv)>1:
    with wave.open(sys.argv[1],'rb') as f:
        data=np.frombuffer(f.readframes(f.getnframes()),dtype=np.int16).astype(np.float32)/32768.
        for i in range(3):
            start=time.perf_counter()
            print(transcribe(data,f.getframerate()),round((time.perf_counter()-start)*1000),'ms')
    sys.exit()
import sounddevice as sd
decoder=ThreadPoolExecutor(max_workers=1,thread_name_prefix="speech")
def capture(key,stop,cancel,commands=False):
    rate=16000
    try:sd.check_input_settings(channels=1,dtype='float32',samplerate=rate)
    except Exception:rate=int(sd.query_devices(kind='input')['default_samplerate'])
    block=int(rate*.03)
    frames=[]
    noise=.0015
    loud=quiet=0
    started=False
    draft=None
    last_voice=None
    with sd.InputStream(samplerate=rate,channels=1,dtype='float32',blocksize=block,latency='low') as mic:
        for i in range(6000 if commands else 800):
            if stop.is_set():break
            frame=mic.read(block)[0][:,0].copy()
            frames.append(frame)
            # While waiting for a lesson command retain only 360 ms of pre-roll.
            if commands and not started and len(frames)>12:del frames[:-12]
            rms=float(np.sqrt(np.mean(frame*frame)))
            # Publish the envelope of this block only while the mic is open.
            print(f"{key} !level {min(100, int(100*np.sqrt(max(0.,rms-.001)*10)))}")
            if rms>max(.0045,noise*3.0):
                last_voice=time.perf_counter()
                loud+=1
                quiet=0
                if loud>=3:started=True
            else:
                quiet+=1
                if not started:
                    loud=0
                    noise=.91*noise+.09*rms
            # Start decoding during the existing silence window. Never submit a
            # draft to the tutor until the endpoint is confirmed. Even softer
            # trailing speech invalidates it and the complete audio is decoded.
            if draft is not None and rms>max(.0025,noise*1.8):
                draft.cancel()
                draft=None
            if started and quiet==5 and not cancel.is_set():
                draft=decoder.submit(transcribe,np.concatenate(frames),rate)
            if commands:
                if (started and quiet>=12) or len(frames)>240:break
            elif (started and quiet>=14) or (not started and i>215):break
    if cancel.is_set():
        if draft is not None:draft.cancel()
        return ''
    if not frames or not started and not stop.is_set():return ''
    result=''
    if draft is not None:
        try:result=draft.result()
        except Exception:pass
    if not result and not cancel.is_set():
        result=decoder.submit(transcribe,np.concatenate(frames),rate).result()
    if last_voice is not None:print(f"{key} !elapsed {round((time.perf_counter()-last_voice)*1000)}")
    return result
def handle(key,stop,cancel,commands):
    try:
        result=capture(key,stop,cancel,commands)
        print(key+' '+(result or ('!idle' if commands else '')))
    except Exception:print(key+' !audio')
print('READY')
last=None
stop=None
for line in sys.stdin:
    cmd=line.strip()
    if cmd in ('STOP','CANCEL'):
        if cmd=='CANCEL' and stop:cancel.set()
        if stop:stop.set()
    elif cmd.isdecimal() or (cmd.startswith('WAIT ') and cmd[5:].isdecimal()):
        if last and last.is_alive():
            cancel.set()
            stop.set()
            last.join(2)
        stop=threading.Event()
        cancel=threading.Event()
        last=threading.Thread(target=handle,args=(cmd.split()[-1],stop,cancel,cmd.startswith('WAIT ')),daemon=True)
        last.start()
if stop:cancel.set();stop.set()
