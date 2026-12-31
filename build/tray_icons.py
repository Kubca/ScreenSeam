from pathlib import Path
from PIL import Image, ImageDraw

SIZES = [16, 20, 24, 28, 32, 40, 48, 64]
OUT = Path(__file__).resolve().parent.parent / "src/ScreenSeam/Icons"


def draw(size: int, ink: int, working: bool) -> Image.Image:
    k = 16
    big = Image.new("L", (size * k, size * k), 0)
    pen = ImageDraw.Draw(big)
    line = max(1, round(size / 13))

    def pane(x0, y0, x1, y1):
        box = [round(v * size / 16) for v in (x0, y0, x1, y1)]
        pen.rounded_rectangle([v * k for v in box[:2]] + [v * k - 1 for v in box[2:]],
                              radius=round(size * k / 9), outline=255, width=line * k)

    pane(0, 2, 9, 14)
    pane(10, 4, 16, 12)
    if working:
        y = size // 2
        half = line / 2
        pen.rectangle([round(size * 6 / 16) * k, round((y - half) * k), round(size * 13 / 16) * k - 1, round((y + half) * k) - 1], fill=255)
    alpha = big.resize((size, size), Image.LANCZOS)
    if not working:
        alpha = alpha.point(lambda v: v * 45 // 100)
    icon = Image.new("RGBA", (size, size), (ink, ink, ink, 0))
    icon.putalpha(alpha)
    return icon


OUT.mkdir(parents=True, exist_ok=True)
for name, ink in (("white", 255), ("black", 20)):
    for suffix, working in (("", True), ("-off", False)):
        icons = [draw(s, ink, working) for s in SIZES]
        icons[-1].save(OUT / f"tray-{name}{suffix}.ico", sizes=[(s, s) for s in SIZES], append_images=icons[:-1])
