from pathlib import Path
from PIL import Image
p=Path("Assets/hub.ico")
with Image.open(p) as icon:
    size=max(icon.ico.sizes(),key=lambda s:s[0]*s[1])
    im=icon.ico.getimage(size).convert("RGBA")
bbox=im.getchannel("A").getbbox()
if not bbox:
    raise RuntimeError("HUB icon is empty")
art=im.crop(bbox)
art.thumbnail((236,236),Image.Resampling.LANCZOS)
if max(art.size)<236:
    scale=236/max(art.size)
    art=art.resize(tuple(max(1,round(n*scale)) for n in art.size),Image.Resampling.LANCZOS)
out=Image.new("RGBA",(256,256))
out.paste(art,((256-art.width)//2,(256-art.height)//2))
out.save(p,format="ICO",sizes=[(16,16),(24,24),(32,32),(48,48),(64,64),(128,128),(256,256)])
