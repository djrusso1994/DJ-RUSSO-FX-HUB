from PIL import Image, ImageDraw
from pathlib import Path
# Scalable vector-style artwork, supersampled and exported as a multi-size Windows ICO.
size=1024
im=Image.new("RGBA",(size,size),(0,0,0,0))
d=ImageDraw.Draw(im)
d.rounded_rectangle((62,62,962,962),radius=210,fill="#101629",outline="#A36AFF",width=46)
d.rounded_rectangle((184,228,840,706),radius=80,fill="#1A2038",outline="#A36AFF",width=36)
d.line([(242,472),(345,472),(410,351),(490,596),(569,407),(634,472),(779,472)],fill="#7DEFFF",width=48,joint="curve")
d.line([(512,706),(512,805)],fill="#A36AFF",width=45)
d.rounded_rectangle((351,786,673,837),radius=24,fill="#A36AFF")
art=im.crop(im.getchannel("A").getbbox()).resize((952,952),Image.Resampling.LANCZOS)
im=Image.new("RGBA",(1024,1024),(0,0,0,0))
im.paste(art,(36,36))
im.save(Path(__file__).with_name("analyzer.ico"),format="ICO",sizes=[(16,16),(24,24),(32,32),(48,48),(64,64),(128,128),(256,256)])
