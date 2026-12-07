from PIL import Image, ImageDraw
from pathlib import Path
p=Path(__file__).resolve().parent
a=Image.open(p.parent.parent/'Assets/vocal-remover-x.png').convert('RGBA')
w,h=a.size
(p/'Assets').mkdir(exist_ok=True)
# Preserve source pixels; extract the original central headphones and official lettering.
a.crop((int(w*.20),int(h*.045),int(w*.78),int(h*.455))).save(p/'Assets/brand-symbol.png')
a.crop((int(w*.045),int(h*.445),int(w*.96),int(h*.70))).save(p/'Assets/brand-wordmark.png')
symbol=a.crop((int(w*.20),int(h*.045),int(w*.78),int(h*.455)))
symbol.thumbnail((460,460),Image.Resampling.LANCZOS)
out=Image.new('RGBA',(512,512),(10,12,27,255))
out.alpha_composite(symbol,((512-symbol.width)//2,(512-symbol.height)//2))
out.save(p/'Assets/vocal-remover-x.ico',sizes=[(16,16),(24,24),(32,32),(48,48),(64,64),(128,128),(256,256)])
