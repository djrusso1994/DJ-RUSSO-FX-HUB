"""Build the SCNet candidate's five modular archives; never publish them."""
import argparse, importlib.util, json, hashlib
from pathlib import Path

spec = importlib.util.spec_from_file_location("package_helpers", Path(__file__).with_name("package-vocal-rc.py"))
helpers = importlib.util.module_from_spec(spec)
spec.loader.exec_module(helpers)

def main():
    parser = argparse.ArgumentParser()
    for name in ("app", "runtime", "midi", "out"):
        parser.add_argument("--"+name, type=Path, required=True)
    args = parser.parse_args()
    args.out.mkdir(parents=True, exist_ok=False)
    required = [(args.app, "DJRussoVocalRemoverX.exe"), (args.app, "run_scnet.py"),
        (args.app, "THIRD-PARTY-NOTICES.md"), (args.app, "midi_ai.py"),
        (args.runtime, "engine/python.exe"), (args.runtime, "engine/scnet-source/scnet/SCNet.py"),
        (args.runtime, "model-cache/scnet-large/scnet-large.th"),
        (args.runtime, "model-cache/scnet-large/config.yaml"),
        (args.runtime, "model-cache/scnet-large/identity.json"),
        (args.midi, "midi-engine/READY.txt"), (args.midi, "export-tools/ffmpeg.exe")]
    for root, name in required:
        if not (root/name).is_file():
            raise FileNotFoundError(root/name)
    if helpers.digest(args.runtime/"model-cache/scnet-large/scnet-large.th") != "719e5abb8ed920305dad546ac3cd6fb0b1e9c3092d14ce21827bfc0423af3070":
        raise ValueError("Unexpected SCNet checkpoint")
    if helpers.digest(args.runtime/"model-cache/scnet-large/config.yaml") != "629a4901184bf1d3a75b0b13904f35974785aa042cad3c010fd576248cdce3f0":
        raise ValueError("Unexpected SCNet configuration")
    app_items = [p.name for p in args.app.iterdir()]
    if any(n in app_items for n in ("engine","model-cache","midi-engine","export-tools","run_demucs.py")):
        raise ValueError("Unexpected app contents")
    for root in (args.app,args.runtime):
        for p in root.rglob("*"):
            if p.is_file() and ("demucs" in p.name.casefold() or any("demucs" in x.casefold() for x in p.relative_to(root).parts)):
                raise ValueError("Legacy Demucs content: "+str(p))
    plan=[(args.app,app_items,"app","0.1.42",0),
          (args.runtime,["engine"],"ai-engine","scnet-1.0",0),
          (args.runtime,["model-cache"],"ai-models","scnet-large-1.0",0),
          (args.midi,["midi-engine"],"midi-engine","test2.17",16081529230),
          (args.midi,["export-tools"],"export-tools","test2.17",16081529230)]
    seen=set()
    components=[helpers.package(root, files, key, version, source, args.out, seen)
                for root, files, key, version, source in plan]
    manifest={"schemaVersion":1,"channel":"test","productId":"vocal-remover-x",
        "version":"0.1.42","build":"TEST 3.1 SCNET","sourceCommit":"fa254bc1a2d11f3d789c80b6f3bfc1e586f9b0cf",
        "minHubVersion":"0.9.0","architecture":"win-x64","components":components,
        "totalDownloadBytes":sum(c["archiveSizeBytes"] for c in components),
        "totalInstalledBytes":sum(c["uncompressedSizeBytes"] for c in components),
        "distribution":"candidate validation only; public release blocked pending dependency and training-data review"}
    (args.out/"vocal-remover-x-test-manifest.json").write_text(json.dumps(manifest,indent=2),encoding="utf-8")
    print(json.dumps({k:manifest[k] for k in ("totalDownloadBytes","totalInstalledBytes")}),flush=True)

if __name__=="__main__":
    main()
