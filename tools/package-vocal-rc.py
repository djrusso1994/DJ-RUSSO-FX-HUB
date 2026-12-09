"""Build test-only modular packages from frozen, downloaded Actions artifacts."""
import argparse, hashlib, json, os, shutil, tempfile, time, zipfile
from pathlib import Path

CHUNK = 1024 * 1024
PART_BYTES = 1750 * CHUNK

def digest(path):
    h = hashlib.sha256()
    with path.open("rb") as src:
        for block in iter(lambda: src.read(CHUNK), b""):
            h.update(block)
    return h.hexdigest()

def members(root, include):
    files = []
    for name in include:
        item = root / name
        if not item.exists():
            raise FileNotFoundError(item)
        if item.is_symlink():
            raise ValueError(f"Symlink not supported: {item}")
        children = [item] if item.is_file() else list(item.rglob("*"))
        for child in children:
            if child.is_symlink():
                raise ValueError(f"Symlink not supported: {child}")
            if child.is_file():
                files.append(child)
    return sorted(files, key=lambda p:p.relative_to(root).as_posix().casefold())

def package(root, include, component, version, source, out, paths_seen):
    files = members(root, include)
    if not files:
        raise ValueError(f"Empty component: {component}")
    entries = []
    work = out / (component + ".zip.tmp")
    started = time.monotonic()
    with zipfile.ZipFile(work, "w", compression=zipfile.ZIP_DEFLATED,
                         compresslevel=9, allowZip64=True) as z:
        for path in files:
            name = path.relative_to(root).as_posix()
            if any(part in ("", ".", "..") or ":" in part or "\\" in part for part in name.split("/")):
                raise ValueError(f"Unsafe path: {name}")
            key = name.casefold()
            if key in paths_seen:
                raise ValueError(f"Duplicate Windows path: {name}")
            paths_seen.add(key)
            h = hashlib.sha256()
            count = 0
            info = zipfile.ZipInfo(name)
            info.compress_type = zipfile.ZIP_DEFLATED
            info._compresslevel = 9
            info.file_size = path.stat().st_size
            with path.open("rb") as src, z.open(info, "w", force_zip64=True) as dest:
                for block in iter(lambda: src.read(CHUNK), b""):
                    h.update(block)
                    dest.write(block)
                    count += len(block)
            if count != info.file_size:
                raise IOError(f"Source changed while packaging: {name}")
            entries.append({"path": name, "sizeBytes": count, "sha256": h.hexdigest()})
    compression_seconds = time.monotonic() - started
    started = time.monotonic()
    with zipfile.ZipFile(work) as z:
        if z.testzip() is not None:
            raise IOError(f"ZIP CRC check failed: {component}")
    verify_seconds = time.monotonic() - started
    archive_bytes = work.stat().st_size
    archive_hash = digest(work)
    parts = []
    if archive_bytes <= PART_BYTES:
        target = out / (component + ".zip")
        work.rename(target)
        parts.append({"fileName": target.name, "sizeBytes": archive_bytes, "sha256": archive_hash})
    else:
        with work.open("rb") as src:
            number = 1
            while src.tell() < archive_bytes:
                target = out / f"{component}.zip.part{number:03}"
                remaining = PART_BYTES
                h = hashlib.sha256()
                count = 0
                with target.open("xb") as dest:
                    while remaining:
                        block = src.read(min(CHUNK, remaining))
                        if not block:
                            break
                        dest.write(block)
                        h.update(block)
                        count += len(block)
                        remaining -= len(block)
                parts.append({"fileName": target.name, "sizeBytes": count, "sha256": h.hexdigest()})
                number += 1
        joined = hashlib.sha256()
        for part in parts:
            with (out / part["fileName"]).open("rb") as src:
                for block in iter(lambda: src.read(CHUNK), b""):
                    joined.update(block)
        if joined.hexdigest() != archive_hash:
            raise IOError(f"Split archive failed verification: {component}")
        work.unlink()
    inventory = out / f"{component}.files.json"
    inventory.write_text(json.dumps(entries, indent=2), encoding="utf-8")
    result = {
        "id": component, "version": version, "sourceArtifactId": source,
        "format": "zip", "compressionLevel": 9,
        "archiveSizeBytes": archive_bytes, "archiveSha256": archive_hash,
        "uncompressedSizeBytes": sum(e["sizeBytes"] for e in entries),
        "fileCount": len(entries),
        "inventory": {"fileName": inventory.name, "sizeBytes": inventory.stat().st_size,
                      "sha256": digest(inventory)},
        "parts": parts,
        "compressionSeconds": round(compression_seconds, 2),
        "crcVerificationSeconds": round(verify_seconds, 2)
    }
    print(component, result["uncompressedSizeBytes"], archive_bytes, len(parts), flush=True)
    return result

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--universal", type=Path, required=True)
    parser.add_argument("--midi", type=Path, required=True)
    parser.add_argument("--app", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    args.out.mkdir(parents=True, exist_ok=False)
    required = [(args.universal, "engine/python.exe"), (args.universal, "model-cache"),
                (args.midi, "midi-engine/READY.txt"), (args.midi, "export-tools/ffmpeg.exe"),
                (args.app, "DJRussoVocalRemoverX.exe"), (args.app, "run_demucs.py"),
                (args.app, "midi_ai.py")]
    for root, name in required:
        if not (root / name).exists():
            raise FileNotFoundError(root / name)
    if not list((args.universal / "model-cache").rglob("*.th")):
        raise ValueError("Model cache has no .th weights")
    app_items = [p.name for p in args.app.iterdir()]
    if any(p in app_items for p in ("engine", "model-cache", "midi-engine", "export-tools")):
        raise ValueError("Expected app-only update")
    plan = [
        (args.app, app_items, "app", "0.1.41", 16287476515),
        (args.universal, ["engine"], "ai-engine", "test2.2", 16054208377),
        (args.universal, ["model-cache"], "ai-models", "test2.2", 16054208377),
        (args.midi, ["midi-engine"], "midi-engine", "test2.17", 16081529230),
        (args.midi, ["export-tools"], "export-tools", "test2.17", 16081529230),
    ]
    seen = set()
    components = [package(root, files, key, version, source, args.out, seen)
                  for root, files, key, version, source in plan]
    manifest = {"schemaVersion": 1, "channel": "test", "productId": "vocal-remover-x",
                "version": "0.1.41", "build": "TEST 2.37",
                "sourceCommit": "8be17a442982be17253f0f20fd34994af2abe297",
                "minHubVersion": "0.8.50", "architecture": "win-x64",
                "components": components,
                "totalDownloadBytes": sum(c["archiveSizeBytes"] for c in components),
                "totalInstalledBytes": sum(c["uncompressedSizeBytes"] for c in components),
                "distribution": "test artifacts only; no public asset URLs"}
    (args.out / "vocal-remover-x-test-manifest.json").write_text(json.dumps(manifest, indent=2), encoding="utf-8")
    print(json.dumps({k: manifest[k] for k in ("totalDownloadBytes","totalInstalledBytes")}), flush=True)

if __name__ == "__main__":
    main()
