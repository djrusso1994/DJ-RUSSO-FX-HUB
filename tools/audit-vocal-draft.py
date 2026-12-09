"""Read-only inventory of exact private Vocal candidate. No release or binaries uploaded."""
import email.parser
import hashlib
import json
import pathlib
import re
import shutil
import subprocess
import sys
import zipfile

ROOT = pathlib.Path(sys.argv[1])
OUT = pathlib.Path(sys.argv[2])
OUT.mkdir(parents=True, exist_ok=True)
PIN = "2a66adacd61ab5de768d0abb55affac182ead3ac99fc06328f7be15b9f568f7a"
def digest(p):
    with p.open("rb") as f:
        return hashlib.file_digest(f, "sha256").hexdigest()
def check(p, sha, size):
    if p.stat().st_size != size or digest(p) != sha:
        raise ValueError(f"Asset mismatch: {p.name}")
manifest_path = ROOT / "vocal-remover-x-test-manifest.json"
check(manifest_path, PIN, 4856)
manifest = json.loads(manifest_path.read_text(encoding="utf-8-sig"))
report = {"status": "REVIEW ONLY - not publication clearance", "manifestSHA256": PIN, "components": []}
for comp in manifest["components"]:
    name = comp["id"]
    inventory = comp["inventory"]
    ip = ROOT / inventory["fileName"]
    check(ip, inventory["sha256"], inventory["sizeBytes"])
    shutil.copyfile(ip, OUT / ip.name)
    parts = comp["parts"]
    for part in parts:
        check(ROOT / part["fileName"], part["sha256"], part["sizeBytes"])
    archive = ROOT / parts[0]["fileName"]
    temporary = len(parts) != 1
    if temporary:
        archive = ROOT / (name + ".audit.zip")
        with archive.open("wb") as w:
            for part in parts:
                with (ROOT / part["fileName"]).open("rb") as r:
                    shutil.copyfileobj(r, w, 1024*1024)
    check(archive, comp["archiveSha256"], comp["archiveSizeBytes"])
    result = {"id":name,"archiveSHA256":comp["archiveSha256"],"pythonPackages":[],"nativeBinaries":[],"licenseDocuments":[],"modelFiles":[],"ffmpeg":[]}
    with zipfile.ZipFile(archive) as z:
        members = [x for x in z.infolist() if not x.is_dir()]
        if len(members) != comp["fileCount"] or sum(x.file_size for x in members) != comp["uncompressedSizeBytes"]:
            raise ValueError(f"Unexpected member count/size: {name}")
        for item in members:
            path = pathlib.PurePosixPath(item.filename)
            if path.is_absolute() or ".." in path.parts or "\\" in item.filename or ":" in item.filename:
                raise ValueError("Unsafe member path")
            low = path.name.lower()
            if low == "metadata" and path.parent.name.endswith(".dist-info"):
                meta = email.parser.BytesParser().parsebytes(z.read(item))
                result["pythonPackages"].append({"name":meta.get("Name"),"version":meta.get("Version"),"license":meta.get("License"),"licenseExpression":meta.get("License-Expression"),"licenseFiles":meta.get_all("License-File",[]),"path":item.filename})
            if low.endswith((".dll",".pyd",".exe")):
                result["nativeBinaries"].append({"path":item.filename,"bytes":item.file_size})
            if low.endswith((".onnx",".th",".ckpt",".tflite",".pb",".pt")):
                result["modelFiles"].append({"path":item.filename,"bytes":item.file_size})
            if re.match(r"^(licen[cs]e|copying|notice|third.party|copyright|eula)",low) and item.file_size<8*1024*1024 and not low.endswith((".py",".dll",".exe",".pyd")):
                data=z.read(item)
                key=hashlib.sha256(data).hexdigest()
                # Collect only human-readable notices. No executable/model content in artifact.
                try:
                    decoded=data.decode("utf-8-sig")
                    if "\x00" not in decoded:
                        dest=OUT/"notices"/(key+".txt")
                        dest.parent.mkdir(exist_ok=True)
                        dest.write_text(decoded,encoding="utf-8")
                        result["licenseDocuments"].append({"path":item.filename,"sha256":key})
                except UnicodeError:
                    pass
            if low.startswith("ffmpeg") and low.endswith(".exe"):
                exe=ROOT/"audit-ffmpeg.exe"
                with z.open(item) as r,exe.open("wb") as w:
                    shutil.copyfileobj(r,w)
                version=subprocess.run([str(exe.resolve()),"-version"],capture_output=True,text=True,timeout=30,check=True)
                license_info=subprocess.run([str(exe.resolve()),"-L"],capture_output=True,text=True,timeout=30,check=True)
                result["ffmpeg"].append({"path":item.filename,"sha256":digest(exe),"version":version.stdout,"license":license_info.stdout})
                exe.unlink()
    if temporary:
        archive.unlink()
    report["components"].append(result)
(OUT/"exact-binary-review.json").write_text(json.dumps(report,indent=2,ensure_ascii=False),encoding="utf-8")
shutil.copyfile(manifest_path,OUT/manifest_path.name)
print("Exact archive checks passed. License review remains required; no release action.")
