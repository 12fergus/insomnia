"""Generates the moon icons used by Insomnia (app icon + tray active/inactive)."""
import sys
from PIL import Image, ImageDraw

SIZES = [16, 20, 24, 32, 40, 48, 64, 128, 256]
S = 1024  # supersampled canvas


def crescent(color, background=None, stars=False):
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    if background:
        d.rounded_rectangle([0, 0, S - 1, S - 1], radius=int(S * 0.22), fill=background)
        pad = int(S * 0.17)
    else:
        pad = int(S * 0.04)
    moon = Image.new("L", (S, S), 0)
    md = ImageDraw.Draw(moon)
    md.ellipse([pad, pad, S - pad, S - pad], fill=255)
    off = int((S - 2 * pad) * 0.34)
    md.ellipse([pad + off, pad - int(off * 0.55), S - pad + off, S - pad - int(off * 0.55)], fill=0)
    img.paste(Image.new("RGBA", (S, S), color), (0, 0), moon)
    if stars:
        for cx, cy, r in [(0.72, 0.30, 0.045), (0.80, 0.52, 0.028), (0.62, 0.18, 0.022)]:
            x, y, rr = cx * S, cy * S, r * S
            d.polygon([(x, y - rr * 2.2), (x + rr * 0.6, y - rr * 0.6), (x + rr * 2.2, y),
                       (x + rr * 0.6, y + rr * 0.6), (x, y + rr * 2.2), (x - rr * 0.6, y + rr * 0.6),
                       (x - rr * 2.2, y), (x - rr * 0.6, y - rr * 0.6)], fill=color)
    return img


def save(img, path):
    img.save(path, format="ICO", sizes=[(s, s) for s in SIZES])


out = sys.argv[1]
save(crescent((244, 232, 190, 255), background=(30, 36, 64, 255), stars=True), f"{out}/insomnia.ico")
save(crescent((34, 197, 94, 255)), f"{out}/tray-active.ico")
save(crescent((156, 163, 175, 255)), f"{out}/tray-inactive.ico")
crescent((244, 232, 190, 255), background=(30, 36, 64, 255), stars=True).resize((256, 256), Image.LANCZOS).save(f"{out}/insomnia-256.png")
