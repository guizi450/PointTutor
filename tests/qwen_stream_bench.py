from pathlib import Path
import os,time
os.environ.update(HF_HUB_OFFLINE="1",TRANSFORMERS_OFFLINE="1",HF_HUB_DISABLE_TELEMETRY="1")
import torch
import numpy as np
from faster_qwen3_tts import FasterQwen3TTS
assert torch.cuda.is_available()
start=time.perf_counter()
model=FasterQwen3TTS.from_pretrained(os.environ.get("POINTTUTOR_QWEN_TTS_DIR",str(Path(__file__).resolve().parents[1]/"runtime"/"models"/"qwen-tts")),device="cuda",dtype=torch.bfloat16,attn_implementation="sdpa",backend="torch",local_files_only=True,max_seq_len=1024)
print("MODEL_LOAD_MS",round((time.perf_counter()-start)*1000),flush=True)
start=time.perf_counter()
model.warmup(prefill_len=100)
print("GRAPH_WARMUP_MS",round((time.perf_counter()-start)*1000),flush=True)
for chunk,text in [(4,"我们先来看看这个节点。"),(2,"你看，导数就是用来描述变化有多快的。"),(4,"你看，导数就是用来描述变化有多快的。"),(8,"你看，导数就是用来描述变化有多快的。")]:
    st=time.perf_counter();parts=[];first=None;voiced=None;recent=st;gaps=[]
    for audio,sr,stats in model.generate_custom_voice_streaming(text=text,language="Chinese",speaker="Serena",instruct="用自然、亲切、清晰的中文老师语气讲解。",chunk_size=chunk):
        t=time.perf_counter();sound=np.asarray(audio,dtype=np.float32).reshape(-1)
        if not len(sound):continue
        if first is None:first=t
        else:gaps.append((t-recent)*1000)
        if voiced is None and np.max(np.abs(sound))>.015:voiced=t
        recent=t
        parts.append(sound)
    total=time.perf_counter()-st;wav=np.concatenate(parts);dur=len(wav)/sr
    print("BENCH",chunk,"first_ms",round((first-st)*1000),"voiced_ms",round(((voiced or first)-st)*1000),"total_ms",round(total*1000),"duration_s",round(dur,2),"rtf",round(total/dur,2),"max_gap_ms",round(max(gaps,default=0)),flush=True)
    import wave
    dest=Path(__file__).resolve().parent/"tmp"/f"fast-qwen-{chunk}.wav"
    with wave.open(str(dest),"wb") as f:
        f.setnchannels(1);f.setsampwidth(2);f.setframerate(sr);f.writeframes((np.clip(wav,-1,1)*32767).astype("<i2").tobytes())

