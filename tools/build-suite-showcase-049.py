from pathlib import Path
from zipfile import ZipFile
from hashlib import sha256
from PIL import Image, ImageDraw, ImageFont, ImageOps, ImageSequence
from io import BytesIO

root = Path(__file__).resolve().parents[1]
screens = root / "screenshots"
archive = screens / "pitch-x-gallery-v0.8.49.zip"
expected = {
    "pitch-x-analysis.png": "5ea977df3c1de7e0cc82ffc0955ecc03b09e1964cd11bb8b335a3302f0a31776",
    "pitch-x-main.png": "00e12c39c31486b984162b785d21b27ed9312636b29519f26a9a0f1b8e37591c",
    "pitch-x-comparison.png": "387de0e9333a37c8fb2375185b02a44df640c9d5e27fbd2563f1bb19b80a9893",
    "pitch-x-graph.png": "fbf04686d2ff7bc9c5c2d1cac94cb3f26053134cc940063a0bb976c882f2f12d",
    "pitch-x-formant.png": "baac35d473690d9ac0a902ff314212709bb747ea30df4babbc4562cf469b6a95",
    "pitch-x-presets.png": "4affe49c2cc7dd0c9841869604a25ddd309c46e8d873456e6cc3510fbe854096",
    "pitch-x-settings.png": "da8cb9678807de2b3917f0735bf96747abe0d156c4944cdeb06385d83555828e",
}
# Validate every original screenshot before writing anything.
with ZipFile(archive) as z:
    assert len(z.infolist()) == len(expected) and set(z.namelist()) == set(expected)
    data = {}
    for name, digest in expected.items():
        assert z.getinfo(name).file_size < 2000000
        raw = z.read(name)
        assert sha256(raw).hexdigest() == digest, name
        with Image.open(BytesIO(raw)) as im:
            assert im.format == "PNG"
            im.verify()
        data[name] = raw
for name, raw in data.items():
    (screens / name).write_bytes(raw)
source = screens / "suite-showcase-v0.8.47-11slides.gif"
target = screens / "suite-showcase-v0.8.49-12slides.gif"
with Image.open(source) as old:
    assert old.size == (1120,760) and old.n_frames == 11
    frames = [f.convert("RGB").copy() for f in ImageSequence.Iterator(old)]
    durations = [f.info.get("duration",1900) for f in ImageSequence.Iterator(old)]
bg = frames[0].getpixel((0,0))
accent, muted, rail = (111,231,245), (185,181,207), (62,48,101)
fontpath = "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf"
font = ImageFont.truetype(fontpath,13)
title = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf",25)
sub = ImageFont.truetype(fontpath,15)
canvas = Image.new("RGB",(1120,760),bg)
with Image.open(screens / "pitch-x-main.png") as new:
    slide = ImageOps.contain(new.convert("RGB"),(1056,605),Image.Resampling.LANCZOS)
canvas.paste(slide,((1120-slide.width)//2,90+(605-slide.height)//2))
draw = ImageDraw.Draw(canvas)
draw.text((32,28),"PITCH X  v1.4.7",font=title,fill=accent)
draw.text((32,62),"REAL-TIME VOCAL PITCH CORRECTION",font=sub,fill=muted)
frames.append(canvas)
start = (1120-(11*22+17))//2
for i, frame in enumerate(frames):
    d=ImageDraw.Draw(frame)
    d.rectangle((0,721,1119,759),fill=bg)
    d.text((32,737),"NEON GHOST · FX HUB",font=font,fill=muted,anchor="lm")
    d.text((1088,737),f"{i+1:02d} / 12",font=font,fill=accent,anchor="rm")
    for j in range(12):
        x=start+j*22
        d.rounded_rectangle((x,733,x+17,737),radius=2,fill=accent if i==j else rail)
pal=[f.quantize(colors=256,method=Image.Quantize.MEDIANCUT,dither=Image.Dither.FLOYDSTEINBERG) for f in frames]
pal[0].save(target,save_all=True,append_images=pal[1:],duration=durations+[3000],loop=0,disposal=2,optimize=False)
with Image.open(target) as check:
    assert check.size==(1120,760) and check.n_frames==12
    for i, frame in enumerate(ImageSequence.Iterator(check)):
        rgb=frame.convert("RGB")
        for j in range(12):
            actual=rgb.getpixel((start+j*22+8,735))
            wanted,other=(accent,rail) if i==j else (rail,accent)
            distance=lambda a,b:sum(abs(x-y) for x,y in zip(a,b))
            assert distance(actual,wanted)<distance(actual,other),(i,j,actual)

readme=root/"README.md"
text=readme.read_text(encoding="utf-8")
text=text.replace("screenshots/suite-showcase-v0.8.47-11slides.gif","screenshots/suite-showcase-v0.8.49-12slides.gif")
text=text.replace("DJ RUSSO FX suite — eleven real interface slides including TRANSIENT X","DJ RUSSO FX suite — twelve real interface slides including PITCH X")
old_caption="Audio tools showcase · Eleven real interface slides · Original suite presentation from v0.8.47, including STEREO X v1.2.0, AUTO MASTER X v1.4.0 and TRANSIENT X v1.2.2 (HUB capture from v0.8.43)"
new_caption="Audio tools showcase · Twelve real interface slides · PITCH X v1.4.7 joins the original eleven-slide suite presentation (earlier HUB capture from v0.8.43)"
assert old_caption in text
text=text.replace(old_caption,new_caption)
a=text.index("### PITCH X v1.4.7 — Vocal Pitch Correction")
b=text.index("## Official Remix Packs & Bonus Content",a)
section=text[a:b]
marker="*The image above is the official logo. The existing animated showcase contains earlier plugin interface captures.*"
assert marker in section
gallery="""<p align="center"><a href="screenshots/pitch-x-main.png"><img src="screenshots/pitch-x-main.png" width="960" alt="PITCH X v1.4.7 — automatic vocal correction applied in FL Studio" /></a></p>

| Real-time vocal analysis | Before / after correction |
|:---:|:---:|
| [![Vocal analysis](screenshots/pitch-x-analysis.png)](screenshots/pitch-x-analysis.png) | [![Correction results](screenshots/pitch-x-comparison.png)](screenshots/pitch-x-comparison.png) |
| **Graph Editor — manual pitch editing** | **Formant — experimental spectral envelope** |
| [![Graph Editor](screenshots/pitch-x-graph.png)](screenshots/pitch-x-graph.png) | [![Formant controls](screenshots/pitch-x-formant.png)](screenshots/pitch-x-formant.png) |
| **100 factory presets** | **Neon Ghost settings** |
| [![Preset browser](screenshots/pitch-x-presets.png)](screenshots/pitch-x-presets.png) | [![Settings](screenshots/pitch-x-settings.png)](screenshots/pitch-x-settings.png) |

Actual PITCH X v1.4.7 screenshots captured by the developer in FL Studio. Click any image to enlarge it."""
section=section.replace(marker,gallery)
text=text[:a]+section+text[b:]
assert "suite-showcase-v0.8.49-12slides.gif" in text
readme.write_text(text,encoding="utf-8")
print("Verified seven original screenshots and twelve showcase slides.")
