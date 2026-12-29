"""Offline Qwen3-TTS child; one loaded model, one sentence at a time."""
import os, sys, json, base64, queue, threading, contextlib
from pathlib import Path

out=sys.stdout
print("Qwen child boot",file=sys.stderr,flush=True)
def send(line):
    print(line,file=out,flush=True)
jobs=queue.Queue()
def receive():
    for line in sys.stdin:
        jobs.put(line)
    # Parent disappearance must not leave CUDA memory allocated.
    os._exit(0)

os.environ.update(HF_HUB_OFFLINE="1",TRANSFORMERS_OFFLINE="1",HF_HUB_DISABLE_TELEMETRY="1")
weights=Path(os.environ.get("POINTTUTOR_QWEN_TTS_DIR",str(Path(__file__).resolve().parents[2]/"runtime"/"models"/"qwen-tts")))
with contextlib.redirect_stdout(sys.stderr):
    print("Importing CUDA engine",file=sys.stderr,flush=True)
    import numpy as np
    import torch
    from qwen_tts import Qwen3TTSModel
    print("CUDA engine imported",file=sys.stderr,flush=True)
    assert torch.cuda.is_available(),"CUDA unavailable"
    model=Qwen3TTSModel.from_pretrained(str(weights),device_map="cuda:0",dtype=torch.bfloat16,attn_implementation="sdpa",local_files_only=True)
threading.Thread(target=receive,daemon=True).start()
send("READY")
voices={103:"Serena",104:"Vivian",105:"Uncle_Fu",106:"Dylan",107:"Eric",108:"Ryan",109:"Aiden",110:"Ono_Anna",111:"Sohee"}
while True:
    line=jobs.get()
    try:
        job=json.loads(line)
        text=job["text"]
        speed=job.get("speed",100)
        style="用自然、亲切、耐心的中文老师语气讲解，重点词自然重读，按语义停顿，不刻意播音。"
        if speed<95: style+="稍慢一些。"
        elif speed>108: style+="稍快一些但保持清晰。"
        with contextlib.redirect_stdout(sys.stderr),torch.inference_mode():
            wavs,sr=model.generate_custom_voice(text=text,language="Auto",speaker=voices[job["sid"]],instruct=style)
        audio=np.asarray(wavs[0],dtype=np.float32).reshape(-1)
        if not len(audio) or not np.isfinite(audio).all():raise ValueError("invalid output")
        if sr!=24000:
            src=np.arange(len(audio));audio=np.interp(np.arange(0,len(audio),sr/24000),src,audio)
        audio=np.clip(audio*job.get("volume",88)/100.,-1,1)
        send("PCM "+base64.b64encode((audio*32767).astype("<i2").tobytes()).decode("ascii"))
    except Exception as e:
        print(repr(e),file=sys.stderr,flush=True)
        send("ERROR")
