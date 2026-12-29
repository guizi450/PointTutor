"""Download pinned llama.cpp CUDA and Qwen3-VL into this directory only."""
import concurrent.futures, hashlib, os, time, zipfile, urllib.request, pathlib, shutil
base = pathlib.Path(__file__).resolve().parents[2] / "runtime"
base.mkdir(exist_ok=True)
downloads=base/"downloads"
models=base/"models"/"vision"
llama=base/"llama"
for directory in (downloads,models,llama):directory.mkdir(parents=True,exist_ok=True)
def asset_dir(name):
    return models if name.endswith(".gguf") else downloads
hf = "https://modelscope.cn/models/Qwen/Qwen3-VL-4B-Instruct-GGUF/resolve/625828cbd3489786522366e19e22b6f12278e41a/"
gh = "https://github.com/ggml-org/llama.cpp/releases/download/b13733/"
assets = [
(hf,"Qwen3VL-4B-Instruct-Q4_K_M.gguf",2497281664,"66358cb18bb6b3b1b6675aa412c7a88ef01d228f481184d13668e5201c730a0a"),
(hf,"mmproj-Qwen3VL-4B-Instruct-Q8_0.gguf",453974304,"30ba2c7dd3127a4561b6cba9d13d0f711c91bdb38742e2f56d73c8cb596bd06d"),
(gh,"llama-b13733-bin-win-cuda-12.4-x64.zip",394055263,"8e4fd905b183558e0184f063cbb7b5bf9d63634a3bfdcb8460e2b24e31f32fa8"),
(gh,"cudart-llama-bin-win-cuda-12.4-x64.zip",391443627,"8c79a9b226de4b3cacfd1f83d24f962d0773be79f1e7b75c6af4ded7e32ae1d6")]
def valid(p,size,sha):
    if not p.exists() or p.stat().st_size!=size: return False
    with p.open('rb') as f: return hashlib.file_digest(f, 'sha256').hexdigest()==sha
def fetch(a):
    url,name,size,sha=a
    target=asset_dir(name)/name
    if valid(target,size,sha):return target
    tmp=asset_dir(name)/(name+".part")
    for attempt in range(6):
        try:
            n=tmp.stat().st_size if tmp.exists() else 0
            if n>=size:n=0
            req=urllib.request.Request(url+name,headers={'Range':f'bytes={n}-'} if n else {})
            with urllib.request.urlopen(req,timeout=50) as r:
                if r.status==200:n=0
                if r.status==206 and not r.headers.get('Content-Range','').startswith(f'bytes {n}-'): raise IOError("range mismatch")
                with tmp.open('ab' if n else 'wb') as f:
                    last=time.monotonic()
                    while block:=r.read(1024*1024):
                        f.write(block)
                        if time.monotonic()-last>10:
                            print(name,f'{100*f.tell()/size:.1f}%',flush=True)
                            last=time.monotonic()
            if not valid(tmp,size,sha):raise IOError("incomplete file or hash mismatch")
            tmp.replace(target)
            print("Verified",name,flush=True)
            return target
        except Exception as e:
            print(name,type(e).__name__,str(e)[:120],flush=True)
            time.sleep(2+attempt)
    raise RuntimeError("Download failed: "+name)
def fast(a):
    url,name,size,sha=a
    target=asset_dir(name)/name
    if valid(target,size,sha):return target
    tmp=asset_dir(name)/(name+".part")
    pos=tmp.stat().st_size if tmp.exists() else 0
    if pos>=size:pos=0
    step=16*1024*1024
    def chunk(i):
        end=min(i+step,size)-1
        p=asset_dir(name)/(name+f'.chunk{i}')
        for n in range(6):
            if p.exists() and p.stat().st_size==end-i+1:return p
            try:
                req=urllib.request.Request(url+name,headers={'Range':f'bytes={i}-{end}'})
                with urllib.request.urlopen(req,timeout=40) as r:
                    if r.status!=206 or r.headers.get('Content-Range')!=f'bytes {i}-{end}/{size}':raise IOError('range mismatch')
                    with p.open('wb') as f:shutil.copyfileobj(r,f)
                if p.stat().st_size==end-i+1:return p
            except Exception as e: print(name,i,str(e)[:80],flush=True)
            time.sleep(n+1)
        raise IOError('range download failed')
    with concurrent.futures.ThreadPoolExecutor(10) as pool, tmp.open('ab' if pos else 'wb') as f:
        for p in pool.map(chunk,range(pos,size,step)):
            with p.open('rb') as part:shutil.copyfileobj(part,f)
            p.unlink()
            print(name,f'{100*f.tell()/size:.1f}%',flush=True)
    if not valid(tmp,size,sha):raise IOError('checksum mismatch')
    tmp.replace(target)
    return target
if __name__=="__main__":
    shared=pathlib.Path(os.environ.get('POINTTUTOR_LLAMA_SERVER',str(llama/'llama-server.exe')))
    paths=[fast(a) for a in assets[:2]]
    if shared.is_file():
        print("Ready with",shared)
        raise SystemExit()
    paths.extend(fetch(a) for a in assets[2:])
    for p in paths[2:]:
        with zipfile.ZipFile(p) as z:
            for entry in z.infolist():
                name=pathlib.PurePosixPath(entry.filename).name
                if name.endswith('.dll') or name=='llama-server.exe' or 'LICENSE' in name.upper():
                    with z.open(entry) as src,(llama/name).open('wb') as dest:shutil.copyfileobj(src,dest)
    if not (llama/'llama-server.exe').is_file(): raise RuntimeError('No server')
    print('Ready.')
