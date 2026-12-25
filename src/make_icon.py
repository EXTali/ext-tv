# شعار EXT TV: نجمة بابل الثمانية وبوسطها زر التشغيل
import math, sys
from PIL import Image, ImageDraw
def star(n, r, q, c): return [(c + (r if i % 2 == 0 else q) * math.cos(math.pi * i / n - math.pi / 2), c + (r if i % 2 == 0 else q) * math.sin(math.pi * i / n - math.pi / 2)) for i in range(2 * n)]
def grad(z, a, b):
    g = Image.new("RGB", (1, z)); [g.putpixel((0, y), tuple(int(p + (q - p) * y / z) for p, q in zip(a, b))) for y in range(z)]; return g.resize((z, z))
def make(z):
    s = z * 4; c = s / 2; im = Image.new("RGBA", (s, s), (0, 0, 0, 0)); m = Image.new("L", (s, s), 0); d = ImageDraw.Draw(m); d.polygon(star(8, s * .49, s * .32, c), fill=255); im.paste(grad(s, (255, 230, 168), (214, 148, 38)), (0, 0), m)
    m = Image.new("L", (s, s), 0); ImageDraw.Draw(m).ellipse([c - s * .27] * 2 + [c + s * .27] * 2, fill=255); im.paste(grad(s, (36, 98, 226), (8, 34, 96)), (0, 0), m)
    ImageDraw.Draw(im).polygon([(c - s * .08, c - s * .135), (c + s * .155, c), (c - s * .08, c + s * .135)], fill=(255, 246, 227, 255)); return im.resize((z, z), Image.LANCZOS)
make(256).save(sys.argv[1], sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)]); make(512).save(sys.argv[2])
