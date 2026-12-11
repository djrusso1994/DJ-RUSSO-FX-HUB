"""Generate Windows icon frames from the original high-resolution approved HUB artwork.
No stretching, new plate, or redesign; only remove unused transparent margins.
"""
from pathlib import Path
from PIL import Image, ImageOps
p = Path("Assets/hub.ico")
im = Image.open("Assets/hub.png").convert("RGBA")
alpha = im.getchannel("A")
# Ignore near-invisible glow when finding the optical perimeter; retain a small safety margin.
box = alpha.point(lambda a: 255 if a >= 38 else 0).getbbox()
if not box:
    raise RuntimeError("HUB artwork is empty")
pad = max(1, round(max(box[2]-box[0], box[3]-box[1])*.008))
box = (max(0,box[0]-pad),max(0,box[1]-pad),min(im.width,box[2]+pad),min(im.height,box[3]+pad))
art = im.crop(box)
# Fill practically all the available width/height without altering proportions.
canvas = Image.new("RGBA", (256,256))
fit = ImageOps.contain(art, (254,254), Image.Resampling.LANCZOS)
canvas.alpha_composite(fit, ((256-fit.width)//2,(256-fit.height)//2))
sizes = [16,20,24,32,40,48,64,96,128,256]
canvas.save(p,format="ICO",sizes=[(n,n) for n in sizes])
with Image.open(p) as check:
    assert set(check.ico.sizes()) == {(n,n) for n in sizes}
    for n in sizes:
        frame = check.ico.getimage((n,n)).convert("RGBA")
        bounds = frame.getchannel("A").point(lambda a:255 if a>=25 else 0).getbbox()
        assert bounds and max(bounds[2]-bounds[0],bounds[3]-bounds[1]) >= n*.85, f"Insufficient icon occupancy: {n}"
        print(f"HUB icon {n}px: {bounds}")
