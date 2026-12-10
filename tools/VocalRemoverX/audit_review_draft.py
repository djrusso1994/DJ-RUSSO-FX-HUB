"""Read-only inventory of the exact SCNet review draft. Never publishes a release."""
import hashlib, json, os, pathlib, re, shutil, subprocess, sys, traceback, zipfile
from email.parser import BytesParser
from email.policy import default

REPO = "djrusso1994/DJ-RUSSO-FX-HUB"
RELEASE_ID = 475659564
ASSETS = [
  {
    "name": "ai-engine.files.json",
    "id": 856738532,
    "size": 4163723,
    "sha256": "30ef8c3269c3d3f9b051b753e51dd1e655583bf0fad6c31145abbcfe1b9071be"
  },
  {
    "name": "ai-engine.zip.part001",
    "id": 856738864,
    "size": 1835008000,
    "sha256": "5da0783c0fcf2683d24296a529c230577317ef97d5646cfa797ce573ab925c97"
  },
  {
    "name": "ai-engine.zip.part002",
    "id": 856741924,
    "size": 1728622092,
    "sha256": "cb21ab012c4672b9d31010ff3eea4844b7b73b9d5a9d0e47a033eb41311b9a09"
  },
  {
    "name": "ai-models.files.json",
    "id": 856745489,
    "size": 684,
    "sha256": "62f522b391db7572409c9c9ec907d7bfecc0778cb7cd7122cf95157f9a75b19e"
  },
  {
    "name": "ai-models.zip",
    "id": 856745554,
    "size": 156833824,
    "sha256": "2e1cceed1690c162ca1d6961310fb6170b99bfbbd947938986fd423f473715e0"
  },
  {
    "name": "app.files.json",
    "id": 856746041,
    "size": 1546,
    "sha256": "1f3d5e8b9f95a73fa60cc6729f277c98f1986314b0b881528921cdc9547e449b"
  },
  {
    "name": "app.zip",
    "id": 856746192,
    "size": 68593527,
    "sha256": "71a25bbc486e16305eaeffc68b64c2ce7242693e432a9c688048bf19a039e92c"
  },
  {
    "name": "export-tools.files.json",
    "id": 856746483,
    "size": 164,
    "sha256": "03747f8b57c73f198c37ad78a84c3e8e885366133b5cc6d47680805fa1154032"
  },
  {
    "name": "export-tools.zip",
    "id": 856746544,
    "size": 31108559,
    "sha256": "daa189b6d237e94556274d6bb846f8cc0319c4f7aaebc27a7b3b7f58d6a2dd2b"
  },
  {
    "name": "midi-engine.files.json",
    "id": 856746735,
    "size": 2765468,
    "sha256": "423fe4ad57f64461c8b7225eac2ee9f96d8a3f8b5af40a1aeaddc00ce7f98437"
  },
  {
    "name": "midi-engine.zip",
    "id": 856746819,
    "size": 227509076,
    "sha256": "e39edab97244d21027c07fb98a8d1dc9ac4755b8180bfbfe42587237eb4be4f2"
  },
  {
    "name": "vocal-remover-x-test-manifest.json",
    "id": 856747398,
    "size": 4856,
    "sha256": "2a66adacd61ab5de768d0abb55affac182ead3ac99fc06328f7be15b9f568f7a"
  }
]
ROOT = pathlib.Path(os.environ["RUNNER_TEMP"]) / "vocal-license-review"
REPORT = pathlib.Path("vocal-license-audit")
REPORT.mkdir(exist_ok=True)
ROOT.mkdir(exist_ok=True)
(REPORT / "STATUS.txt").write_text("Audit started; no redistribution approval.\n", encoding="utf-8")

def on_failure(kind, value, tb):
    details = "".join(traceback.format_exception(kind, value, tb))
    (REPORT / "STATUS.txt").write_text("Audit failed; no redistribution approval.\n" + details, encoding="utf-8")
    sys.__excepthook__(kind, value, tb)

sys.excepthook = on_failure

def sha(path):
    with path.open("rb") as f:
        return hashlib.file_digest(f, "sha256").hexdigest()

def gh(*args, **kwargs):
    try:
        return subprocess.run(["gh", "api", "--method", "GET", *args], check=True, **kwargs)
    except subprocess.CalledProcessError as exc:
        # Metadata calls capture stderr; preserve the actual HTTP error.
        if exc.stderr:
            detail = exc.stderr.decode("utf-8", errors="replace") if isinstance(exc.stderr, bytes) else str(exc.stderr)
            # Do not expose credentials or signed asset redirects.
            detail = re.sub(r"https?://\S+", "[URL redacted]", detail)
            raise RuntimeError(f"GitHub API GET failed: {detail.strip()[:1200]}") from None
        raise RuntimeError(f"GitHub API GET failed (exit {exc.returncode}); see step log") from None

def save_json(name, data):
    (REPORT / name).write_text(json.dumps(data, ensure_ascii=False, indent=2), encoding="utf-8")

release = json.loads(gh(f"repos/{REPO}/releases/{RELEASE_ID}", capture_output=True).stdout)
assert release["draft"] and release["tag_name"] == "vocal-remover-x-scnet-v0.1.42-review"
actual = {x["name"]: x for x in release["assets"]}
assert set(actual) == {x["name"] for x in ASSETS}, "Draft asset set changed"
for a in ASSETS:
    remote = actual[a["name"]]
    assert remote["id"] == a["id"] and remote["size"] == a["size"] and remote["digest"] == "sha256:" + a["sha256"]
    dest = ROOT / a["name"]
    print("Inspecting pinned asset:", a["name"], flush=True)
    (REPORT / "STATUS.txt").write_text("Inspecting " + a["name"] + "; audit incomplete.\n", encoding="utf-8")
    with dest.open("wb") as stream:
        gh(f"repos/{REPO}/releases/assets/{a['id']}", "-H", "Accept: application/octet-stream", stdout=stream)
    assert dest.stat().st_size == a["size"] and sha(dest) == a["sha256"], f"Asset digest mismatch: {a['name']}"
save_json("verified-assets.json", ASSETS)

manifest = json.loads((ROOT / "vocal-remover-x-test-manifest.json").read_text(encoding="utf-8-sig"))
save_json("manifest.json", manifest)
parts = sorted(ROOT.glob("ai-engine.zip.part*"))
with (ROOT / "ai-engine.zip").open("wb") as combined:
    for part in parts:
        with part.open("rb") as stream:
            shutil.copyfileobj(stream, combined, 1024 * 1024)
        part.unlink()

findings = []
all_metadata = []
for archive in sorted(ROOT.glob("*.zip")):
    with zipfile.ZipFile(archive) as z:
        entries = [x for x in z.infolist() if not x.is_dir()]
        names = [x.filename for x in entries]
        licenses = []
        native = []
        metadata = []
        for e in entries:
            name = e.filename
            filename = pathlib.PurePosixPath(name).name
            if re.search(r"(^|[._-])(licen[cs]e|copying|notice|copyright|third[ _-]?party|eula)([._-]|$)", filename, re.I) or "/licenses/" in name.lower():
                if e.file_size <= 4 * 1024 * 1024:
                    data = z.read(e)
                    licenses.append({"path": name, "bytes": len(data), "sha256": hashlib.sha256(data).hexdigest()})
            if filename.lower().endswith((".dll",".pyd",".exe")):
                native.append({"path": name, "bytes": e.file_size})
            if name.lower().endswith(".dist-info/metadata") and e.file_size <= 4 * 1024 * 1024:
                msg = BytesParser(policy=default).parsebytes(z.read(e))
                folder = name.rsplit("/", 1)[0]
                rec = {"component": archive.stem, "name": msg.get("Name"), "version": msg.get("Version"), "license": str(msg.get("License") or "")[:500], "license_expression": msg.get("License-Expression"), "license_classifiers": [c for c in msg.get_all("Classifier", []) if c.startswith("License ::")], "declared_license_files": msg.get_all("License-File", []), "notice_paths": [n for n in names if n.startswith(folder + "/") and ("/licenses/" in n.lower() or re.search(r"licen[cs]e|copying|notice|copyright", pathlib.PurePosixPath(n).name, re.I))]}
                metadata.append(rec)
        all_metadata += metadata
        info = {"component": archive.stem, "file_count": len(entries), "archive_sha256": sha(archive), "license_notice_inventory": licenses, "native_binaries": native}
        findings.append(info)
        print(f"{archive.name}: {len(entries)} files, {len(metadata)} Python distributions, {len(licenses)} notice/license files, {len(native)} native binaries", flush=True)
        for e in entries:
            if archive.stem == "export-tools" and pathlib.PurePosixPath(e.filename).name.lower() == "ffmpeg.exe":
                dest = ROOT / "ffmpeg-inspect.exe"
                with z.open(e) as stream, dest.open("wb") as out:
                    shutil.copyfileobj(stream, out)
                result = subprocess.run([str(dest), "-version"], capture_output=True, text=True, timeout=30, errors="replace")
                build = subprocess.run([str(dest), "-buildconf"], capture_output=True, text=True, timeout=30, errors="replace")
                (REPORT / "ffmpeg-build.txt").write_text(f"SHA256 {sha(dest)}\nVersion exit: {result.returncode}\n{result.stdout}\n{result.stderr}\nBuildconf exit: {build.returncode}\n{build.stdout}\n{build.stderr}", encoding="utf-8")
                assert result.returncode == build.returncode == 0
save_json("component-inventory.json", findings)
save_json("python-distributions.json", all_metadata)
missing = [f"{x['component']}: {x['name']} {x['version']}" for x in all_metadata if not x["notice_paths"]]
cuda = [x["path"] for f in findings for x in f["native_binaries"] if re.search(r"cuda|cudnn|cublas|cufft|curand|cusolver|cusparse|nvrtc|nvjit|npp|nvtx|nvtool", pathlib.PurePosixPath(x["path"]).name, re.I)]
summary = ["# Vocal Remover X exact-artifact review", "", "All 12 draft assets downloaded and SHA-256 verified.", "", f"Python distributions: {len(all_metadata)}", f"Distributions without a notice in their own dist-info: {len(missing)}", f"Possible CUDA/NVIDIA native files: {len(cuda)}", "", "This report is evidence for manual compliance review, NOT a redistribution approval.", "", "## Distributions needing notice-path review", *["- " + x for x in missing], "", "## CUDA file names", *["- " + x for x in cuda], "", "Review FFmpeg build flags, corresponding source and notices, CUDA version-specific redistribution terms, model provenance and bundled app notices before publishing."]
(REPORT / "SUMMARY.md").write_text("\n".join(summary) + "\n", encoding="utf-8")
(REPORT / "STATUS.txt").write_text("Inventory complete; manual license review required.\n", encoding="utf-8")
with open(os.environ["GITHUB_STEP_SUMMARY"], "a", encoding="utf-8") as out:
    out.write("\n".join(summary) + "\n")
