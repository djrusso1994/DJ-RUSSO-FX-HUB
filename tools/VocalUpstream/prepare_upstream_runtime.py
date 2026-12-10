"""Build and validate a local Windows SCNet runtime from upstream only.

This is a candidate for the new HUB install path, not a public release.
No runtime archives are uploaded by CI. The original model hashes are pinned
against the reviewed draft inventory, never against a freshly computed model.
"""
import argparse, hashlib, json, os, pathlib, re, shutil, subprocess, sys, tempfile, urllib.request, zipfile

HERE = pathlib.Path(__file__).resolve().parent
SCNET = "5d95bf96b19c3eede63248d171efeca8e3abb948"
PYTHON = "https://www.python.org/ftp/python/3.11.9/python-3.11.9-embed-amd64.zip"
FFMPEG = "https://github.com/GyanD/codexffmpeg/releases/download/7.1/ffmpeg-7.1-essentials_build.zip"
FFMPEG_EXE_HASH = "2ce797a0f88d7f067180338fb227f7b1928ea727bd9a4d7a1d022f7c52af71a3"
INVENTORY_HASH = "62f522b391db7572409c9c9ec907d7bfecc0778cb7cd7122cf95157f9a75b19e"
MODEL_IDS = {"scnet-large.th":"1s7QvQwn8ag9oVstGDBQ6KZvacJkvyK7t", "config.yaml":"1qxK7SZx6-Gsp1s3wCrj98X7--UcI4O3K"}

def run(*cmd, **kw):
    subprocess.run([str(x) for x in cmd], check=True, **kw)

def digest(path):
    with open(path, "rb") as f:
        return hashlib.file_digest(f, "sha256").hexdigest()

def download(url, dest):
    if not url.startswith("https://"):
        raise ValueError("HTTPS required")
    print("VX:PHASE:download " + dest.name, flush=True)
    with urllib.request.urlopen(urllib.request.Request(url, headers={"User-Agent":"DJRussoFX-UpstreamValidation/1"}), timeout=120) as src, dest.open("wb") as out:
        shutil.copyfileobj(src, out, 1024*1024)
    return digest(dest)

def pip_install(target, report, *args, index="https://pypi.org/simple"):
    print("VX:PHASE:install " + target.parent.parent.name, flush=True)
    run(sys.executable, "-m", "pip", "--isolated", "install", "--disable-pip-version-check", "--no-input", "--no-deps", "--no-compile", "--ignore-installed", "--index-url", index, "--target", target, "--report", report, *args)

def safe_extract(z, dest):
    # Both archives are obtained from explicitly selected upstream URLs.
    # Reject traversal and symlinks before extracting.
    for info in z.infolist():
        name = info.filename.replace("\\", "/")
        if name.startswith("/") or ":" in name or ".." in name.split("/") or ((info.external_attr >> 16) & 0o170000) == 0o120000:
            raise ValueError("Unsafe ZIP entry: " + name)
    z.extractall(dest)

def runtime(root, archive):
    root.mkdir()
    with zipfile.ZipFile(archive) as z:
        safe_extract(z, root)
    site = root/"Lib"/"site-packages"
    site.mkdir(parents=True)
    (root/"python311._pth").write_text("python311.zip\n.\nLib/site-packages\nimport site\n", encoding="ascii")
    return site

def capture_upstream_report(report):
    data = json.loads(report.read_text(encoding="utf-8"))
    results = []
    for item in data["install"]:
        info = item["download_info"]
        url = info["url"]
        if not (url.startswith("https://files.pythonhosted.org/") or url.startswith("https://download.pytorch.org/") or url.startswith("https://download-r2.pytorch.org/")):
            raise ValueError("Unexpected wheel source: " + url)
        h = info.get("archive_info", {}).get("hashes", {}).get("sha256")
        if not h or not re.fullmatch(r"[a-fA-F0-9]{64}", h):
            raise ValueError("No SHA-256 for " + url)
        results.append({"name":item["metadata"]["name"], "version":item["metadata"]["version"], "url":url, "sha256":h})
    return results

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--stage", required=True, type=pathlib.Path)
    parser.add_argument("--model-inventory", required=True, type=pathlib.Path)
    parser.add_argument("--report", required=True, type=pathlib.Path)
    args = parser.parse_args()
    stage, report = args.stage.resolve(), args.report.resolve()
    if stage.exists():
        raise ValueError("Stage must be a new directory; existing installations are never overwritten.")
    if sys.platform != "win32" or sys.version_info[:2] != (3,11):
        raise ValueError("Windows x64 Python 3.11 build host required")
    if digest(args.model_inventory) != INVENTORY_HASH:
        raise ValueError("Model inventory differs from pinned review")
    inv = json.loads(args.model_inventory.read_text(encoding="utf-8-sig"))
    entries = inv if isinstance(inv,list) else inv.get("files",inv.get("entries"))
    if not isinstance(entries,list):
        raise ValueError("Unexpected inventory structure")
    expected = {}
    for name in MODEL_IDS:
        candidates = [x for x in entries if x["path"].replace("\\","/") == "model-cache/scnet-large/"+name]
        if len(candidates)!=1 or not re.fullmatch(r"[a-fA-F0-9]{64}", candidates[0]["sha256"]):
            raise ValueError("Model hash missing: "+name)
        expected[name] = candidates[0]["sha256"].lower()
    report.mkdir(parents=True,exist_ok=True)
    stage.mkdir(parents=True)
    try:
        with tempfile.TemporaryDirectory(prefix="vocal-upstream-") as tmp:
            tmp=pathlib.Path(tmp)
            pythonzip=tmp/"python.zip"
            pythonsha=download(PYTHON,pythonzip)
            ai=runtime(stage/"engine",pythonzip)
            midi=runtime(stage/"midi-engine",pythonzip)
            pip_install(ai,report/"ai-pypi.json","-r",HERE/"ai-requirements.txt")
            pip_install(ai,report/"ai-torch.json","torch==2.8.0+cu128",index="https://download.pytorch.org/whl/cu128")
            pip_install(midi,report/"midi-pypi.json","-r",HERE/"midi-requirements.txt")
            # The official code and model are fetched directly, never mirrored by us.
            source=stage/"engine"/"scnet-source"
            checkout=tmp/"scnet-checkout"
            run("git","init",checkout)
            run("git","-C",checkout,"fetch","--depth=1","https://github.com/starrytong/SCNet.git",SCNET)
            if subprocess.check_output(["git","-C",str(checkout),"rev-parse","FETCH_HEAD"],text=True).strip()!=SCNET:
                raise ValueError("SCNet source commit mismatch")
            archive=tmp/"scnet-source.zip"
            run("git","-C",checkout,"archive","--format=zip","--output="+str(archive),SCNET)
            source.mkdir()
            with zipfile.ZipFile(archive) as z:
                safe_extract(z,source)
            # Windows Git objects may be read-only. Clean only our temporary checkout.
            def remove_readonly(func,path,exc):
                import stat
                os.chmod(path,stat.S_IWRITE|stat.S_IREAD)
                func(path)
            shutil.rmtree(checkout,onerror=remove_readonly)
            model=stage/"model-cache"/"scnet-large"
            model.mkdir(parents=True)
            import gdown
            for name, file_id in MODEL_IDS.items():
                target=model/name
                if not gdown.download(id=file_id,output=str(target),quiet=False):
                    raise RuntimeError("Upstream model download failed: "+name)
                if digest(target)!=expected[name]:
                    raise ValueError("Upstream model is not the reviewed checkpoint/configuration: "+name)
            shutil.copyfile(source/"LICENSE",model/"LICENSE")
            (model/"identity.json").write_text(json.dumps({"sourceCommit":SCNET,"sha256":expected},indent=2),encoding="utf-8")
            # Use the exact same export FFmpeg executable as the private test.
            ffzip=tmp/"ffmpeg.zip"
            ffsha=download(FFMPEG,ffzip)
            ffdir=stage/"export-tools"
            ffdir.mkdir()
            with zipfile.ZipFile(ffzip) as z:
                matches=[x for x in z.namelist() if x.endswith("/bin/ffmpeg.exe")]
                if len(matches)!=1:
                    raise ValueError("Unexpected FFmpeg archive")
                with z.open(matches[0]) as src,(ffdir/"ffmpeg.exe").open("wb") as out:
                    shutil.copyfileobj(src,out)
                for n in z.namelist():
                    if n.rsplit("/",1)[-1].lower() in {"license","license.txt","copying","copying.txt","readme.txt"}:
                        with z.open(n) as src,(ffdir/n.rsplit("/",1)[-1]).open("wb") as out: shutil.copyfileobj(src,out)
            if digest(ffdir/"ffmpeg.exe")!=FFMPEG_EXE_HASH:
                raise ValueError("Upstream FFmpeg binary differs from reviewed export tool")
            run(ffdir/"ffmpeg.exe","-version")
            # Test actual embedded Python, not build host packages.
            run(stage/"engine"/"python.exe","-c","import torch,numpy,soundfile,yaml,imageio_ffmpeg; assert torch.__version__=='2.8.0+cu128'; assert torch.version.cuda=='12.8'; print(torch.__version__,torch.version.cuda, imageio_ffmpeg.get_ffmpeg_exe())")
            run(stage/"midi-engine"/"python.exe","-c","import numpy,onnxruntime,librosa,pretty_midi; from basic_pitch import FilenameSuffix,build_icassp_2022_model_path; assert build_icassp_2022_model_path(FilenameSuffix.onnx).is_file(); from basic_pitch.inference import predict")
            (stage/"midi-engine"/"READY.txt").write_text("MIDI AI 1.0.2 / ONNX / Windows x64\n",encoding="ascii")
            lock={"schemaVersion":1,"status":"validation-only","architecture":"win-x64","python":{"url":PYTHON,"sha256":pythonsha},"ffmpeg":{"url":FFMPEG,"sha256":ffsha,"executableSha256":FFMPEG_EXE_HASH},"scnet":{"commit":SCNET,"modelIds":MODEL_IDS,"modelSha256":expected},"ai":capture_upstream_report(report/"ai-pypi.json")+capture_upstream_report(report/"ai-torch.json"),"midi":capture_upstream_report(report/"midi-pypi.json")}
            (report/"upstream-lock-candidate.json").write_text(json.dumps(lock,indent=2),encoding="utf-8")
            print("VX:PHASE:complete",flush=True)
    except BaseException:
        print("Upstream preparation failed; deleting only newly created staging folder.",flush=True)
        shutil.rmtree(stage,ignore_errors=True)
        raise

if __name__=="__main__":
    main()
