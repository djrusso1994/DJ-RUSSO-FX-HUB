"""Local installation of pinned Vocal runtime; no Git, external Python or login."""
import argparse, hashlib, importlib, json, os, pathlib, re, shutil, subprocess, sys, time, urllib.parse, urllib.request, zipfile

def emit(phase, component, done=0, total=0, speed=0):
    print("VXPROGRESS "+json.dumps({"phase":phase,"component":component,"bytes":done,"total":total,"bytesPerSecond":speed}),flush=True)

def sha(path):
    with open(path,"rb") as f: return hashlib.file_digest(f,"sha256").hexdigest()

def allowed(url):
    u=urllib.parse.urlsplit(url)
    return u.scheme=="https" and u.hostname in {"www.python.org","files.pythonhosted.org","download.pytorch.org","download-r2.pytorch.org","github.com","codeload.github.com"} and not u.username and not u.password

def cached(asset, cache, label):
    url,h=asset["url"],asset["sha256"].lower()
    if not allowed(url) or not re.fullmatch("[0-9a-f]{64}",h): raise ValueError("Invalid upstream identity: "+label)
    name=urllib.parse.unquote(urllib.parse.urlsplit(url).path.rsplit("/",1)[-1])
    if not re.fullmatch(r"[A-Za-z0-9_.+\-]+",name) or name in {".",".."}: raise ValueError("Invalid upstream filename")
    folder=cache/h;folder.mkdir(parents=True,exist_ok=True)
    file=folder/name
    if file.is_file() and sha(file)==h:
        emit("reuse",label,file.stat().st_size,file.stat().st_size)
        return file
    if file.exists(): file.unlink()
    part=folder/(name+".partial")
    start=time.monotonic();last=0;done=0
    try:
        req=urllib.request.Request(url,headers={"User-Agent":"DJRussoFX/0.9"})
        with urllib.request.urlopen(req,timeout=90) as src,part.open("wb") as out:
            total=int(src.headers.get("Content-Length",0))
            while True:
                data=src.read(1024*1024)
                if not data: break
                out.write(data);done+=len(data)
                if time.monotonic()-last>=0.25:
                    last=time.monotonic()
                    emit("download",label,done,total,done/max(0.1,last-start))
            if total and done!=total: raise IOError("Incomplete download: "+label)
        if sha(part)!=h: raise ValueError("SHA-256 mismatch: "+label)
        part.replace(file);emit("download",label,done,done)
        return file
    finally:
        if part.exists(): part.unlink()

def safe_extract(z,dest,prefix=""):
    dest=dest.resolve()
    seen=set()
    for entry in z.infolist():
        n=entry.filename.replace("\\","/")
        if n.startswith("/") or ":" in n or ".." in n.split("/") or ((entry.external_attr>>16)&0o170000)==0o120000:
            raise ValueError("Unsafe ZIP path: "+n)
        if prefix:
            if not n.startswith(prefix): raise ValueError("Unexpected ZIP root")
            n=n[len(prefix):]
        if not n:continue
        target=dest.joinpath(*n.split("/"))
        if not target.resolve().is_relative_to(dest):raise ValueError("ZIP path escapes destination")
        if entry.is_dir():target.mkdir(parents=True,exist_ok=True);continue
        if n.casefold() in seen: raise ValueError("Duplicate ZIP path")
        seen.add(n.casefold())
        target.parent.mkdir(parents=True,exist_ok=True)
        with z.open(entry) as src,target.open("xb") as out: shutil.copyfileobj(src,out,1024*1024)

def runtime(root, archive):
    root.mkdir()
    with zipfile.ZipFile(archive) as z:safe_extract(z,root)
    site=root/"Lib"/"site-packages";site.mkdir(parents=True)
    (root/"python311._pth").write_text("python311.zip\n.\nLib/site-packages\nimport site\n",encoding="ascii")
    return site

def run(*cmd, env=None):
    p=subprocess.run([str(x) for x in cmd],env=env,check=False,stdout=subprocess.PIPE,stderr=subprocess.STDOUT,text=True,encoding="utf-8",errors="replace")
    if p.returncode:raise RuntimeError("Installer subprocess failed: "+str(cmd[0])+" "+str(cmd[1])+"\n"+p.stdout[-5000:])

def unpack_wheel(path, site_dir):
    """Install verified wheel payloads into explicit embedded-Python paths.
    Do not rely on pip --target's staging scheme under the embeddable runtime.
    CLI entry-point wrappers are unnecessary for our embedded imports.
    """
    prefix=site_dir.parent.parent
    seen=set()
    with zipfile.ZipFile(path) as z:
        for entry in z.infolist():
            name=entry.filename.replace("\\","/")
            if name.startswith("/") or ":" in name or ".." in name.split("/") or ((entry.external_attr>>16)&0o170000)==0o120000:
                raise ValueError("Unsafe wheel entry: "+name)
            parts=name.split("/")
            dest=site_dir
            if len(parts)>=2 and parts[0].endswith(".data"):
                scheme=parts[1]
                if scheme in ("purelib","platlib"):dest=site_dir
                elif scheme=="data":dest=prefix
                elif scheme=="scripts":dest=prefix/"Scripts"
                elif scheme=="headers":dest=prefix/"Include"/parts[0][:-5]
                elif entry.is_dir() and len(parts)<=2:continue
                else:raise ValueError("Unsupported wheel data scheme: "+name)
                parts=parts[2:]
            elif len(parts)==1 and parts[0].endswith(".data") and entry.is_dir():continue
            if not parts or not any(parts):continue
            target=dest.joinpath(*parts)
            if not target.resolve().is_relative_to(prefix.resolve()):raise ValueError("Wheel escapes runtime")
            if entry.is_dir():target.mkdir(parents=True,exist_ok=True);continue
            key=str(target).casefold()
            if key in seen:raise ValueError("Duplicate wheel entry: "+name)
            seen.add(key)
            target.parent.mkdir(parents=True,exist_ok=True)
            if target.exists():
                # Namespace packages can share an identical file, never silently replace it.
                with z.open(entry) as src,target.open("rb") as old:
                    while True:
                        block=src.read(1024*1024);existing=old.read(1024*1024)
                        if block!=existing:raise ValueError("Conflicting wheel file: "+str(target))
                        if not block:break
            else:
                with z.open(entry) as src,target.open("xb") as out:shutil.copyfileobj(src,out,1024*1024)

def build_source_wheel(file, wheel_dir):
    # These pinned source archives are pure Python. Build them in an offline
    # subprocess. Setuptools 69.5.1 supports stdlib distutils on Python 3.11.
    # Limit the override to the pip build process and its build backend.
    if not file.name.endswith(".tar.gz"):raise ValueError("Unexpected dependency archive: "+file.name)
    wheel_dir.mkdir(parents=True,exist_ok=False)
    env=dict(os.environ,SETUPTOOLS_USE_DISTUTILS="stdlib")
    run(sys.executable,"-m","pip","--isolated","wheel","--disable-pip-version-check","--no-input","--no-deps","--no-index","--no-build-isolation","--wheel-dir",wheel_dir,file,env=env)
    wheels=list(wheel_dir.glob("*.whl"))
    if len(wheels)!=1:raise RuntimeError("Expected one locally built wheel for "+file.name)
    return wheels[0]

def pip_install(target, files):
    for file in files:
        if file.suffix.lower()!=".whl":raise ValueError("Expected wheel: "+file.name)
        unpack_wheel(file,target)
    importlib.invalidate_caches()

def main():
    a=argparse.ArgumentParser()
    for name in ("lock","stage","cache","python-zip"):a.add_argument("--"+name,required=True,type=pathlib.Path)
    o=a.parse_args();lock=json.loads(o.lock.read_text(encoding="utf-8-sig"))
    stage=o.stage.resolve();cache=o.cache.resolve()
    if lock["schemaVersion"]!=1 or lock["architecture"]!="win-x64" or sys.platform!="win32" or sys.version_info[:2]!=(3,11):raise ValueError("Unsupported runtime")
    if sha(o.python_zip)!=lock["python"]["sha256"]:raise ValueError("Python archive identity mismatch")
    if len(lock["ai"])!=15 or len(lock["midi"])!=44:raise ValueError("Unexpected runtime dependency count")
    boot=pathlib.Path(sys.executable).parent/"Lib"/"site-packages"
    boot.mkdir(parents=True,exist_ok=True)
    bootstrap=lock["bootstrap"]
    pip_asset=next(x for x in bootstrap if x["name"].lower()=="pip")
    pip_file=cached(pip_asset,cache,"Installer")
    extras=[cached(x,cache,"Installer / "+x["name"]) for x in bootstrap if x is not pip_asset]
    emit("extract","Installer")
    if any(p.suffix.lower()!=".whl" for p in [pip_file,*extras]):raise ValueError("Installer requires wheels")
    for p in [pip_file,*extras]:unpack_wheel(p,boot)
    import site
    site.addsitedir(str(boot))
    if str(boot) not in sys.path:sys.path.insert(0,str(boot))
    importlib.invalidate_caches()
    # Import setuptools before anything that might import pip. Its Python 3.11
    # distutils shim intentionally disables itself when pip is imported first.
    # Check pip in a different interpreter; don't combine their import probes.
    import setuptools, wheel, gdown
    run(sys.executable,"-c","import setuptools,wheel,gdown; assert gdown.__version__=='5.2.0'")
    run(sys.executable,"-m","pip","--version",env=dict(os.environ,SETUPTOOLS_USE_DISTUTILS="stdlib"))
    emit("verify","Installer",1,1)
    # Validate the two offline source builds before downloading the large AI wheel.
    built={}
    for item in lock["ai"]+lock["midi"]:
        if urllib.parse.urlsplit(item["url"]).path.endswith(".whl"):continue
        key=item["sha256"]
        if key in built:continue
        source_file=cached(item,cache,"Installer / "+item["name"])
        emit("extract","Installer / "+item["name"])
        built[key]=build_source_wheel(source_file,pathlib.Path(sys.executable).parent/"built-wheels"/key)
        emit("verify","Installer / "+item["name"],1,1)
    ai=runtime(stage/"engine",o.python_zip)
    midi=runtime(stage/"midi-engine",o.python_zip)
    for name,target,items in (("AI engine",ai,lock["ai"]),("MIDI engine",midi,lock["midi"])):
        files=[built[x["sha256"]] if x["sha256"] in built else cached(x,cache,name+" / "+x["name"]) for x in items]
        emit("extract",name)
        pip_install(target,files)
        if name=="AI engine":
            run(stage/"engine"/"python.exe","-c","import torch,numpy,soundfile,yaml,imageio_ffmpeg; assert torch.__version__=='2.8.0+cu128'; assert torch.version.cuda=='12.8'")
        else:
            run(stage/"midi-engine"/"python.exe","-c","import numpy,onnxruntime,librosa,pretty_midi; from basic_pitch import FilenameSuffix,build_icassp_2022_model_path; assert build_icassp_2022_model_path(FilenameSuffix.onnx).is_file(); from basic_pitch.inference import predict")
        emit("verify",name,1,1)
    scnet=lock["scnet"]
    source=stage/"engine"/"scnet-source";source.mkdir()
    code=cached(scnet["source"],cache,"SCNet")
    with zipfile.ZipFile(code) as z:
        prefix="SCNet-"+scnet["commit"]+"/"
        safe_extract(z,source,prefix)
    model=stage/"model-cache"/"scnet-large";model.mkdir(parents=True)
    import gdown
    for name,file_id in scnet["modelIds"].items():
        if name not in ("scnet-large.th","config.yaml") or not re.fullmatch(r"[A-Za-z0-9_-]+",file_id):raise ValueError("Invalid model")
        h=scnet["modelSha256"][name]
        if not re.fullmatch("[0-9a-f]{64}",h):raise ValueError("Invalid model hash")
        folder=cache/h;folder.mkdir(parents=True,exist_ok=True);file=folder/name
        if not file.is_file() or sha(file)!=h:
            emit("download","SCNet / "+name)
            part=folder/(name+".partial")
            if part.exists():part.unlink()
            if not gdown.download(id=file_id,output=str(part),quiet=True):raise IOError("Model download failed")
            if sha(part)!=h:part.unlink();raise ValueError("Model SHA-256 mismatch")
            part.replace(file)
        shutil.copyfile(file,model/name)
        emit("reuse","SCNet / "+name,file.stat().st_size,file.stat().st_size)
    shutil.copyfile(source/"LICENSE",model/"LICENSE")
    (model/"identity.json").write_text(json.dumps({"sourceCommit":scnet["commit"],"sha256":scnet["modelSha256"]},indent=2),encoding="utf-8")
    ffzip=cached(lock["ffmpeg"],cache,"FFmpeg")
    ffdir=stage/"export-tools";ffdir.mkdir()
    with zipfile.ZipFile(ffzip) as z:
        matches=[n for n in z.namelist() if n.endswith("/bin/ffmpeg.exe")]
        if len(matches)!=1:raise ValueError("Unexpected FFmpeg archive")
        with z.open(matches[0]) as src,(ffdir/"ffmpeg.exe").open("xb") as out:shutil.copyfileobj(src,out,1024*1024)
        for n in z.namelist():
            if n.rsplit("/",1)[-1].lower() in {"license","license.txt","copying","copying.txt","readme.txt"}:
                with z.open(n) as src,(ffdir/n.rsplit("/",1)[-1]).open("wb") as out:shutil.copyfileobj(src,out)
    if sha(ffdir/"ffmpeg.exe")!=lock["ffmpeg"]["executableSha256"]:raise ValueError("FFmpeg executable mismatch")
    emit("verify","AI / MIDI / Export")
    run(stage/"engine"/"python.exe","-c","import torch,numpy,soundfile,yaml,imageio_ffmpeg; assert torch.__version__=='2.8.0+cu128'; assert torch.version.cuda=='12.8'")
    run(stage/"midi-engine"/"python.exe","-c","import numpy,onnxruntime,librosa,pretty_midi; from basic_pitch import FilenameSuffix,build_icassp_2022_model_path; assert build_icassp_2022_model_path(FilenameSuffix.onnx).is_file(); from basic_pitch.inference import predict")
    run(ffdir/"ffmpeg.exe","-version")
    (stage/"midi-engine"/"READY.txt").write_text("MIDI AI 1.0.2 / ONNX / Windows x64\n",encoding="ascii")
    emit("verify","AI / MIDI / Export",1,1)

if __name__=="__main__":main()
