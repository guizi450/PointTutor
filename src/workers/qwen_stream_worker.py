"""Resident CUDA-graph Qwen3-TTS; emits PCM as generated, no network."""
import os, sys, json, base64, queue, threading, contextlib
from pathlib import Path
out=sys.stdout
def send(line):print(line,file=out,flush=True)
os.environ.update(HF_HUB_OFFLINE="1",TRANSFORMERS_OFFLINE="1",HF_HUB_DISABLE_TELEMETRY="1")
weights=Path(os.environ.get("POINTTUTOR_QWEN_TTS_DIR",str(Path(__file__).resolve().parents[2]/"runtime"/"models"/"qwen-tts")))
with contextlib.redirect_stdout(sys.stderr):
    import numpy as np
    import torch
    from faster_qwen3_tts import FasterQwen3TTS
    assert torch.cuda.is_available()
    model=FasterQwen3TTS.from_pretrained(str(weights),device="cuda",dtype=torch.bfloat16,attn_implementation="sdpa",backend="torch",local_files_only=True,max_seq_len=1024)
    model.warmup(prefill_len=100)
    # Warm the audio decoder too, so the first user sentence is not the cold one.
    english=os.environ.get("POINTTUTOR_UI_LANGUAGE")=="en"
    for _ in model.generate_custom_voice_streaming(text="Hello, let us begin." if english else "你好，我们开始吧。",language="English" if english else "Chinese",speaker="Ryan" if english else "Serena",chunk_size=2):pass
jobs=queue.Queue()
cancelled=-1
def receive():
    global cancelled
    for line in sys.stdin:
        try:
            msg=json.loads(line)
            if "cancel" in msg:cancelled=msg["cancel"]
            else:jobs.put(msg)
        except Exception:pass
    os._exit(0)
threading.Thread(target=receive,daemon=True).start()
send("READY")
voices={103:"Serena",104:"Vivian",105:"Uncle_Fu",106:"Dylan",107:"Eric",108:"Ryan",109:"Aiden",110:"Ono_Anna",111:"Sohee"}
def direction(job):
    text=job['text'].rstrip()
    style=job.get("style",0)
    if style==3:return ""
    if os.environ.get("POINTTUTOR_UI_LANGUAGE")=="en":
        mood=("Speak conversationally and clearly, as if sitting beside a learner.",
              "Speak brightly, with curiosity and natural emphasis.",
              "Speak patiently, allowing a little time for concepts and numbers.")[style]
        return mood+(" Let your voice rise naturally at the question." if text.endswith("?") else " Use natural pauses and a relaxed cadence.")
    mood=(
        "像坐在朋友旁边，指着屏幕轻松聊天。声音松弛、有温度，熟悉的部分自然带过，关键的词略重一点。",
        "像发现了一个有意思的小窍门，带着笑意，轻快、有好奇心地分享。重点有明显的轻重变化。",
        "像给学生一对一辅导，声音温和沉稳，讲到概念和数字时放慢一点，留时间让人跟上。",
    )[style]
    if text.endswith(("，",",","：",":")):
        return mood+"这句话还没说完，稍作停顿，语气连到下半句。"
    if text.endswith(("？","?")):
        return mood+"像真的在等对方回答，问得自然一点。"
    if "？" in text:return mood+"提问时带点好奇，停一拍，再轻松地给出答案。"
    return mood+"顺着意思连起来说，句尾自然放轻。"
while True:
    job=jobs.get()
    seq=job["epoch"]
    try:
        if seq==cancelled:send("END");continue
        style=direction(job)
        with contextlib.redirect_stdout(sys.stderr),torch.inference_mode():
            stream=model.generate_custom_voice_streaming(text=job["text"],language="Auto",speaker=voices[job["sid"]],instruct=style,chunk_size=2)
            try:
                for audio,sr,_ in stream:
                    if seq==cancelled:break
                    samples=np.asarray(audio,dtype=np.float32).reshape(-1)
                    if not len(samples):continue
                    if sr!=24000:raise ValueError("unexpected sample rate")
                    if not np.isfinite(samples).all():raise ValueError("invalid audio")
                    pcm=(np.clip(samples*job.get("volume",88)/100.,-1,1)*32767).astype("<i2").tobytes()
                    send("PCM "+base64.b64encode(pcm).decode("ascii"))
            finally:stream.close()
        send("END")
    except Exception as e:
        print(repr(e),file=sys.stderr,flush=True);send("ERROR")
