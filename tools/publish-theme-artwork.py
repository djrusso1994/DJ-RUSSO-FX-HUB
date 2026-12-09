"""Index owner-supplied themes and 4K wallpapers without rebuilding the HUB."""
import hashlib
import io
import json
import re
from pathlib import Path
from PIL import Image, ImageOps

ROOT = Path(__file__).resolve().parents[1]
IN = ROOT / "content" / "themes"
OUT = ROOT / "content" / "theme-assets"
FEED = ROOT / "evolution-content.json"
ORIGINAL = ROOT / "Assets" / "DJ_RUSSO_Neon_Ghost_4K_Proposta.jpg"
HEX = re.compile(r"#[0-9a-fA-F]{6}\Z")
SAFE_ID = re.compile(r"[a-z0-9][a-z0-9-]{0,63}\Z")
SAFE_NAME = re.compile(r"[A-Za-z0-9][A-Za-z0-9 _-]{0,63}\Z")
Image.MAX_IMAGE_PIXELS = 40_000_000


def image(path, size, quality):
    with Image.open(path) as src:
        src.load()
        src = ImageOps.exif_transpose(src).convert("RGB")
        result = ImageOps.fit(src, size, method=Image.Resampling.LANCZOS)
        stream = io.BytesIO()
        result.save(stream, format="JPEG", quality=quality, optimize=True, progressive=False)
        return stream.getvalue()


def store(data, limit):
    if not 0 < len(data) <= limit:
        raise ValueError("Artwork exceeds HUB size limit")
    digest = hashlib.sha256(data).hexdigest()
    dest = OUT / (digest + ".jpg")
    if dest.exists() and dest.read_bytes() != data:
        raise ValueError("Existing artwork hash collision")
    if not dest.exists():
        dest.write_bytes(data)
    return {"sha256": digest, "sizeBytes": len(data)}


def choice(folder, stem):
    files = [p for p in folder.iterdir() if p.is_file() and p.stem.lower() == stem and p.suffix.lower() in {".jpg", ".jpeg", ".png", ".webp"}]
    if len(files) > 1:
        raise ValueError(f"{folder}: use only one {stem} image")
    return files[0] if files else None


def version(previous):
    parts = [int(x) for x in previous.split(".")]
    while len(parts) < 3:
        parts.append(0)
    parts[2] += 1
    return ".".join(map(str, parts))


def palette_from(data):
    with Image.open(io.BytesIO(data)) as im:
        im.thumbnail((64,64))
        rgb = im.quantize(colors=6).convert("RGB")
        colors = sorted(rgb.getcolors() or [], reverse=True)
        choices = [c for _,c in colors]
        accent = max(choices, key=lambda c: max(c)-min(c)) if choices else (100,140,200)
        secondary = max(choices, key=lambda c: sum(c)) if choices else (150,180,220)
        def he(c): return "#%02X%02X%02X" % c
        return ["#090C12","#191E28",he(accent),he(secondary),"#F4F4F4","#9BA6B5","#242B38"]


def main():
    feed = json.loads(FEED.read_text(encoding="utf-8-sig"))
    old = {t["id"]: t for t in feed["themes"]}
    OUT.mkdir(parents=True, exist_ok=True)
    sources = {}
    if ORIGINAL.exists():
        sources["neon-ghost"] = (ORIGINAL, None, {})
    if IN.exists():
        for folder in sorted(IN.iterdir()):
            if not folder.is_dir():
                continue
            if not SAFE_ID.fullmatch(folder.name):
                raise ValueError("Invalid theme folder: " + folder.name)
            wall = choice(folder, "wallpaper")
            if not wall:
                continue
            meta_path = folder / "theme.json"
            meta = json.loads(meta_path.read_text(encoding="utf-8-sig")) if meta_path.exists() else {}
            if set(meta) - {"name", "palette"}:
                raise ValueError(f"Unknown metadata fields: {folder.name}")
            sources[folder.name] = (wall, choice(folder,"preview"), meta)
    result = dict(old)
    for ident,(wall,preview,meta) in sources.items():
        prev = old.get(ident)
        full = image(wall,(3840,2160),94)
        thumb = image(preview or wall,(640,360),88)
        artwork = {"wallpaper":store(full,24*1024*1024),"preview":store(thumb,2*1024*1024)}
        name = "DJ RUSSO Neon Ghost" if ident=="neon-ghost" else (prev["name"] if prev else meta.get("name",ident.replace("-"," ").title()))
        if meta.get("name",name) != name or not SAFE_NAME.fullmatch(name):
            raise ValueError("Theme names are immutable after publication: "+ident)
        palette = (["#090C12","#191E28","#65548C","#719AB5","#F4F4F4","#9BA6B5","#364A60"] if ident=="neon-ghost"
                   else meta.get("palette",prev["palette"] if prev else palette_from(full)))
        if not isinstance(palette,list) or len(palette)!=7 or any(not isinstance(c,str) or not HEX.fullmatch(c) for c in palette):
            raise ValueError("Invalid seven-color palette: "+ident)
        candidate={"id":ident,"name":name,"version":prev["version"] if prev else "0.1.0","palette":palette,"artwork":artwork}
        if prev is not None and candidate != prev:
            candidate["version"]=version(prev["version"])
        result[ident]=candidate
    themes=sorted(result.values(),key=lambda t:(t["id"]!="neon-ghost",list(old).index(t["id"]) if t["id"] in old else 999,t["id"]))
    if len(themes)>100 or len({t["name"].casefold() for t in themes})!=len(themes):
        raise ValueError("Too many themes or duplicate name")
    if themes != feed["themes"]:
        feed["themes"]=themes
        notes = feed.setdefault("releaseNotes", [])
        existing_ids = {n["id"] for n in notes}
        from datetime import date
        for t in themes:
            if old.get(t["id"]) == t:
                continue
            note_id = "art-" + t["id"][:40] + "-" + t["version"].replace(".", "-")
            if note_id in existing_ids:
                continue
            lines = [
                "Updated the independently downloadable 4K artwork and preview.",
                "Aggiornati il wallpaper 4K e l'anteprima scaricabili indipendentemente.",
                "Actualizados el fondo 4K y la vista previa descargables de forma independiente.",
                "Fond 4K et aperçu téléchargeables séparément mis à jour.",
                "Unabhängig herunterladbarer 4K-Hintergrund und Vorschau aktualisiert."
            ]
            if t["id"] not in old:
                lines = ["New theme and 4K wallpaper in the remote catalog.","Nuovo tema e wallpaper 4K nel catalogo remoto.","Nuevo tema y fondo 4K en el catálogo remoto.","Nouveau thème et fond 4K dans le catalogue distant.","Neues Theme und 4K-Hintergrund im Online-Katalog."]
            notes.append({"id":note_id,"productId":t["id"],"version":t["version"],"date":date.today().isoformat(),"title":[t["name"]]*5,"sections":[{"kind":"new" if t["id"] not in old else "improved","lines":[lines]}],"status":"preview"})
            existing_ids.add(note_id)
        if len(notes)>150:
            raise ValueError("Release notes limit reached; archive historical entries explicitly.")
        feed["revision"]+=1
        data=json.dumps(feed,ensure_ascii=False,indent=2)+"\n"
        if len(data.encode("utf-8"))>262144:
            raise ValueError("Catalog exceeds HUB size limit")
        FEED.write_text(data,encoding="utf-8")
        print("Updated catalog revision",feed["revision"],"with",len(themes),"themes")
    else:
        print("No changes to catalog")


if __name__=="__main__":
    main()
