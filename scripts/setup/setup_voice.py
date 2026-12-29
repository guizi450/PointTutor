from setup_local import fast, base, shutil
import sys, subprocess, tarfile
if not (base/'py'/'sherpa_onnx').exists():
    subprocess.run([sys.executable,'-m','pip','install','--only-binary=:all:','--target',str(base/'py'),'sherpa-onnx==2.0.4','sounddevice==0.5.6','numpy'],check=True)
name='sherpa-onnx-sense-voice-zh-en-ja-ko-yue-int8-2025-09-09.tar.bz2'
path=fast(('https://github.com/k2-fsa/sherpa-onnx/releases/download/asr-models/',name,165783878,'7305f7905bfcf77fa0b39388a313f3da35c68d971661a65475b56fb2162c8e63'))
d=base/'models'/'asr'
d.mkdir(parents=True,exist_ok=True)
with tarfile.open(path) as f:
    for m in f:
        filename=m.name.split('/')[-1]
        if m.isfile() and (filename.endswith('.onnx') or filename in ('tokens.txt','LICENSE')):
            if filename.endswith('.onnx'): filename='model.int8.onnx'
            with f.extractfile(m) as src, (d/filename).open('wb') as dst: shutil.copyfileobj(src,dst)
print('ASR ready')
