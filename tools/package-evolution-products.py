"""Package the verified existing VST3 and EXE binaries without altering DSP."""
import hashlib, json, os, re, sys, zipfile
from pathlib import Path

root=Path(sys.argv[1])
out=Path(sys.argv[2])
tag=sys.argv[3]
out.mkdir(parents=True,exist_ok=False)
catalog=json.loads((root/"plugin-updates.json").read_text(encoding="utf-8-sig"))
assert catalog["schemaVersion"]==1
def asset(path):
    with path.open("rb") as f: digest=hashlib.file_digest(f,"sha256").hexdigest()
    return {"fileName":path.name,"sizeBytes":path.stat().st_size,"sha256":digest}
descriptors=[]
for p in catalog["packages"]:
    ident=p["id"]; version=p["version"]; data=p["download"]
    assert re.fullmatch(r"[a-z0-9][a-z0-9-]{0,63}",ident)
    assert re.fullmatch(r"[0-9]+(?:\.[0-9]+){1,3}",version)
    name=data["fileName"];assert re.fullmatch(r"[A-Za-z0-9][A-Za-z0-9_. -]*\.(vst3|exe)",name)
    src=root/"Payload"/name
    assert src.is_file() and not src.is_symlink()
    original=asset(src)
    assert original["sizeBytes"]==data["sizeBytes"] and original["sha256"]==data["sha256"],ident
    with src.open("rb") as f:
        assert f.read(2)==b"MZ"
        f.seek(60);offset=int.from_bytes(f.read(4),"little")
        assert 64<=offset<=1024*1024
        f.seek(offset);assert f.read(6)==b"PE\x00\x00\x64\x86"
    prefix=ident+"-"+version
    archive=out/(prefix+".zip")
    with zipfile.ZipFile(archive,"w",compression=zipfile.ZIP_DEFLATED,compresslevel=9) as z:
        info=zipfile.ZipInfo(name,(2020,1,1,0,0,0));info.compress_type=zipfile.ZIP_DEFLATED;info._compresslevel=9
        z.writestr(info,src.read_bytes())
    with zipfile.ZipFile(archive) as z: assert z.testzip() is None
    inv=out/(prefix+".files.json")
    inv.write_text(json.dumps([{"path":name,"sizeBytes":original["sizeBytes"],"sha256":original["sha256"]}],indent=2),encoding="utf-8")
    a=asset(archive)
    component={"id":"app","version":version,"format":"zip","archiveSizeBytes":a["sizeBytes"],"archiveSha256":a["sha256"],"uncompressedSizeBytes":original["sizeBytes"],"fileCount":1,"inventory":asset(inv),"parts":[a]}
    manifest={"schemaVersion":1,"channel":"test","productId":ident,"version":version,"architecture":"win-x64","minHubVersion":"0.8.56","components":[component],"totalDownloadBytes":a["sizeBytes"],"totalInstalledBytes":original["sizeBytes"]}
    mp=out/(prefix+".manifest.json")
    mp.write_text(json.dumps(manifest,indent=2),encoding="utf-8")
    m=asset(mp)
    descriptors.append({"productId":ident,"version":version,"tag":tag,"manifestFile":mp.name,"manifestSizeBytes":m["sizeBytes"],"manifestSha256":m["sha256"],"executable":name,"kind":"vst3" if name.endswith(".vst3") else "standalone","effectIds":p["effectIds"]})
    print("Verified",ident,version,original["sha256"],flush=True)
assert len(descriptors)==11 and sum(len(r["effectIds"]) for r in descriptors)==13
Path(os.environ["RUNNER_TEMP"],"evolution-product-descriptors.json").write_text(json.dumps(descriptors,indent=2),encoding="utf-8")
