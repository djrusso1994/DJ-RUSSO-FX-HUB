"""Create the application-only delivery manifest and immutable lock."""
import argparse, hashlib, json, pathlib, re, shutil, urllib.request, zipfile
def sha(p):
    with p.open("rb") as f:return hashlib.file_digest(f,"sha256").hexdigest()
def asset(p):return {"fileName":p.name,"sizeBytes":p.stat().st_size,"sha256":sha(p)}
def main():
    a=argparse.ArgumentParser()
    for n in ("validated","bootstrap-report","app","out"):a.add_argument("--"+n,required=True,type=pathlib.Path)
    o=a.parse_args();out=o.out;out.mkdir(parents=True,exist_ok=True)
    original=o.validated
    if sha(original)!="508561a8deca0e73bdee1bea00986edfbb0c8c32c8ea7c5c77f2278cfcb8edbc":raise ValueError("Original validation lock mismatch")
    lock=json.loads(original.read_text(encoding="utf-8"))
    report=json.loads(o.bootstrap_report.read_text(encoding="utf-8"))
    boot=[]
    for item in report["install"]:
        info=item["download_info"];url=info["url"];h=info["archive_info"]["hashes"]["sha256"]
        if not url.startswith("https://files.pythonhosted.org/") or not url.endswith(".whl") or not re.fullmatch("[0-9a-f]{64}",h):raise ValueError("Invalid bootstrap wheel")
        boot.append({"name":item["metadata"]["name"],"version":item["metadata"]["version"],"url":url,"sha256":h})
    assert {"pip","setuptools","wheel","gdown"} <= {x["name"].lower() for x in boot}
    lock["bootstrap"]=boot
    url="https://codeload.github.com/starrytong/SCNet/zip/"+lock["scnet"]["commit"]
    p=out/"scnet-source.tmp.zip"
    urllib.request.urlretrieve(url,p)
    with zipfile.ZipFile(p) as z:
        assert "SCNet-"+lock["scnet"]["commit"]+"/scnet/SCNet.py" in z.namelist()
    lock["scnet"]["source"]={"url":url,"sha256":sha(p)}
    # Client filename must be a ZIP name even though codeload's URL ends in the commit.
    p.unlink()
    lock["status"]="pinned-upstream"
    l=out/"vocal-runtime-lock.json";l.write_text(json.dumps(lock,indent=2),encoding="utf-8")
    app=out/"vocal-application.zip"
    for n in ("DJRussoVocalRemoverX.exe","run_scnet.py","midi_ai.py","THIRD-PARTY-NOTICES.md"):assert (o.app/n).is_file(),n
    with zipfile.ZipFile(app,"w",compression=zipfile.ZIP_DEFLATED,compresslevel=5) as z:
        for p in sorted(o.app.rglob("*")):
            if p.is_file():z.write(p,p.relative_to(o.app).as_posix())
    d={"schemaVersion":1,"productId":"vocal-remover-x","version":"0.1.42","architecture":"win-x64","app":asset(app),"lock":asset(l)}
    (out/"vocal-delivery.json").write_text(json.dumps(d,indent=2),encoding="utf-8")
if __name__=="__main__":main()
