from PIL import Image, ImageChops
from pathlib import Path
p=Path(__file__).resolve().parent
a=Image.open(p.parent.parent/'Assets/vocal-remover-x.png').convert('RGBA')
# Crop empty transparent or near-black exterior; retain original artwork.
alpha=a.getchannel('A')
if alpha.getextrema()[0]<10:
    box=alpha.point(lambda x: 255 if x>20 else 0).getbbox()
else:
    rgb=a.convert('RGB')
    box=rgb.point(lambda x: 255 if x>55 else 0).getbbox()
if box: a=a.crop(box)
a.thumbnail((440,440),Image.Resampling.LANCZOS)
out=Image.new('RGBA',(512,512));out.alpha_composite(a,((512-a.width)//2,(512-a.height)//2))
(p/'Assets').mkdir(exist_ok=True)
out.save(p/'Assets/brand-cropped.png')
out.save(p/'Assets/vocal-remover-x.ico',sizes=[(16,16),(24,24),(32,32),(48,48),(64,64),(128,128),(256,256)])
