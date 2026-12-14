"""Package only the verified Windows x64 SYNTH X candidate."""
import hashlib, json, os, sys, zipfile
from pathlib import Path
src=Path(sys.argv[1]);out=Path(sys.argv[2]);tag=sys.argv[3]
name="DJ RUSSO SYNTH X.vst3";ident="synth-x";version="1.0.3";prefix=ident+"-"+version
assert src.name==name and src.is_file() and not src.is_symlink()
def asset(p):
    with p.open("rb") as f: digest=hashlib.file_digest(f,"sha256").hexdigest()
    return {"fileName":p.name,"sizeBytes":p.stat().st_size,"sha256":digest}
with src.open("rb") as f:
    assert f.read(2)==b"MZ"
    f.seek(60);offset=int.from_bytes(f.read(4),"little")
    assert 64<=offset<=1024*1024
    f.seek(offset);assert f.read(6)==b"PE\x00\x00\x64\x86"
original=asset(src)
verification=src.parent/"verified-sha256.txt"
assert verification.is_file() and not verification.is_symlink()
assert original["sha256"]==verification.read_text(encoding="utf-8-sig").strip().lower()
out.mkdir(parents=True,exist_ok=False)
archive=out/(prefix+".zip")
with zipfile.ZipFile(archive,"w",compression=zipfile.ZIP_DEFLATED,compresslevel=9) as z:
    info=zipfile.ZipInfo(name,(2020,1,1,0,0,0));info.compress_type=zipfile.ZIP_DEFLATED;info._compresslevel=9
    z.writestr(info,src.read_bytes())
with zipfile.ZipFile(archive) as z:assert z.testzip() is None
inv=out/(prefix+".files.json");inv.write_text(json.dumps([{"path":name,"sizeBytes":original["sizeBytes"],"sha256":original["sha256"]}],indent=2),encoding="utf-8")
a=asset(archive)
component={"id":"app","version":version,"format":"zip","archiveSizeBytes":a["sizeBytes"],"archiveSha256":a["sha256"],"uncompressedSizeBytes":original["sizeBytes"],"fileCount":1,"inventory":asset(inv),"parts":[a]}
manifest={"schemaVersion":1,"channel":"test","productId":ident,"version":version,"architecture":"win-x64","minHubVersion":"0.8.56","components":[component],"totalDownloadBytes":a["sizeBytes"],"totalInstalledBytes":original["sizeBytes"]}
mp=out/(prefix+".manifest.json");mp.write_text(json.dumps(manifest,indent=2),encoding="utf-8");m=asset(mp)
descriptor={"productId":ident,"version":version,"tag":tag,"manifestFile":mp.name,"manifestSizeBytes":m["sizeBytes"],"manifestSha256":m["sha256"],"executable":name,"kind":"vst3","effectIds":[ident]}
Path(os.environ["RUNNER_TEMP"],"synth-descriptor.json").write_text(json.dumps(descriptor),encoding="utf-8")
print("Verified SYNTH X binary:",original["sha256"])
