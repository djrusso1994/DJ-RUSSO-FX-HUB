"""Build the independent METER X test release; never alter the bundled HUB payload."""
import hashlib, json, os, sys, zipfile
from pathlib import Path
src=Path(sys.argv[1]); out=Path(sys.argv[2]); tag=sys.argv[3]
name="DJ RUSSO METER X.exe"; version="2.0.22"; ident="meter-x"; prefix=ident+"-"+version
assert src.name==name and src.is_file() and not src.is_symlink()
manual=src.parent/'Manual.html'
assert manual.is_file() and not manual.is_symlink()
import base64
assert ("data:image/x-icon;base64,"+base64.b64encode((Path(__file__).resolve().parents[1]/"Assets/hub.ico").read_bytes()).decode("ascii")) in manual.read_text(encoding="utf-8")
out.mkdir(parents=True,exist_ok=False)
def asset(p):
    with p.open("rb") as f: digest=hashlib.file_digest(f,"sha256").hexdigest()
    return {"fileName":p.name,"sizeBytes":p.stat().st_size,"sha256":digest}
with src.open("rb") as f:
    assert f.read(2)==b"MZ"
    f.seek(60); offset=int.from_bytes(f.read(4),"little")
    assert 64<=offset<=1024*1024
    f.seek(offset); assert f.read(6)==b"PE\x00\x00\x64\x86"
original=asset(src)
verification=src.parent/"verified-sha256.txt"
assert verification.is_file() and not verification.is_symlink()
expected=verification.read_text(encoding="utf-8").strip().lower()
assert len(expected)==64 and all(c in "0123456789abcdef" for c in expected)
assert original["sha256"]==expected, "Verified private build SHA-256 mismatch"
archive=out/(prefix+".zip")
with zipfile.ZipFile(archive,"w",compression=zipfile.ZIP_DEFLATED,compresslevel=9) as z:
    info=zipfile.ZipInfo(name,(2020,1,1,0,0,0));info.compress_type=zipfile.ZIP_DEFLATED;info._compresslevel=9
    z.writestr(info,src.read_bytes())
    info=zipfile.ZipInfo("Manual.html",(2020,1,1,0,0,0));info.compress_type=zipfile.ZIP_DEFLATED
    z.writestr(info,manual.read_bytes())
with zipfile.ZipFile(archive) as z: assert z.testzip() is None
files=[{"path":p.name,"sizeBytes":asset(p)["sizeBytes"],"sha256":asset(p)["sha256"]} for p in (src,manual)]
installed=sum(f["sizeBytes"] for f in files)
inv=out/(prefix+".files.json");inv.write_text(json.dumps(files,indent=2),encoding="utf-8")
a=asset(archive); component={"id":"app","version":version,"format":"zip","archiveSizeBytes":a["sizeBytes"],"archiveSha256":a["sha256"],"uncompressedSizeBytes":installed,"fileCount":2,"inventory":asset(inv),"parts":[a]}
manifest={"schemaVersion":1,"channel":"test","productId":ident,"version":version,"architecture":"win-x64","minHubVersion":"0.8.56","components":[component],"totalDownloadBytes":a["sizeBytes"],"totalInstalledBytes":installed}
mp=out/(prefix+".manifest.json");mp.write_text(json.dumps(manifest,indent=2),encoding="utf-8")
m=asset(mp)
descriptor={"productId":ident,"version":version,"tag":tag,"manifestFile":mp.name,"manifestSizeBytes":m["sizeBytes"],"manifestSha256":m["sha256"],"executable":name,"kind":"standalone","effectIds":[ident]}
Path(os.environ["RUNNER_TEMP"],"meter-descriptor.json").write_text(json.dumps(descriptor),encoding="utf-8")
print("Meter executable SHA-256:",original["sha256"])
