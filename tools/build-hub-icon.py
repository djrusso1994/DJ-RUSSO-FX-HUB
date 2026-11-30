from PIL import Image, ImageOps
im = Image.open("Assets/hub.png").convert("RGBA")
box = im.getchannel("A").point(lambda x: 255 if x >= 35 else 0).getbbox()
if box: im = im.crop(box)
art = ImageOps.contain(im, (248, 248), Image.Resampling.LANCZOS)
canvas = Image.new("RGBA", (256, 256))
canvas.alpha_composite(art, ((256-art.width)//2, (256-art.height)//2))
canvas.save("Assets/hub.ico", sizes=[(16,16),(24,24),(32,32),(48,48),(64,64),(128,128),(256,256)])
with Image.open("Assets/hub.ico") as check:
    assert (256,256) in check.ico.sizes() and (16,16) in check.ico.sizes()
