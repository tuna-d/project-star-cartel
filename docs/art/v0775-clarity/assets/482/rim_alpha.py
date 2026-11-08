import sys, numpy as np
from PIL import Image, ImageFilter
src, dst = sys.argv[1], sys.argv[2]
im = Image.open(src).convert("RGB")
rgb = np.asarray(im).astype(np.float32) / 255
h, w, _ = rgb.shape
space = np.array([0, 7, 23], np.float32) / 255  # the picture's own space colour
lifted = np.clip(rgb - space, 0, 1)
maxc = lifted.max(axis=2)
# Stars are tiny points: a grey opening removes them but keeps the broad aurora and rim glow.
opened = np.asarray(Image.fromarray((maxc*255).astype(np.uint8)).filter(ImageFilter.MinFilter(7)).filter(ImageFilter.MaxFilter(7))).astype(np.float32)/255
floor = 0.02
glow = np.clip((opened - floor) / (1 - floor), 0, 1)
# The rim line: per column, the brightest row; fit a parabola to it.
lum = rgb @ np.array([0.3, 0.59, 0.11], np.float32)
xs = np.arange(0, w, 16)
ys = np.array([np.argmax(lum[150:h-60, x]) + 150 for x in xs])
c = np.polyfit(xs, ys, 2)
for _ in range(3):
    res = ys - np.polyval(c, xs); keep = np.abs(res) < 3*res.std()+1
    c = np.polyfit(xs[keep], ys[keep], 2)
curve = np.polyval(c, np.arange(w))
print("rim rows: centre %.0f, edges %.0f / %.0f" % (curve[w//2], curve[0], curve[-1]))
yy = np.arange(h)[:, None]
planet = np.clip((yy - (curve[None, :] - 2)) / 6, 0, 1)   # opaque from just above the rim line down
alpha = np.maximum(glow, planet)
alpha = np.maximum(alpha, np.minimum(maxc, 1) * planet)  # no-op guard
# Colour that rebuilds the original over black: rgb = colour * alpha.
safe = np.maximum(alpha, 1e-4)[..., None]
colour = np.clip(np.where(planet[..., None] >= 1, rgb, lifted) / safe, 0, 1)
colour[alpha < 1e-3] = 0
out = np.dstack([colour, alpha])
Image.fromarray((out*255+0.5).astype(np.uint8), "RGBA").save(dst, optimize=True)
# Previews over the game's background colour.
bg = np.array([0x0A, 0x0E, 0x1A], np.float32)/255
comp = colour*alpha[..., None] + bg*(1-alpha[..., None])
Image.fromarray((comp*255).astype(np.uint8)).resize((2048, 512)).save(dst.replace(".png", "-preview.png"))
Image.fromarray((alpha*255).astype(np.uint8)).resize((2048, 512)).save(dst.replace(".png", "-alpha.png"))
