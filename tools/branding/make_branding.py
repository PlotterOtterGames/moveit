"""Generate the box's branding from unity/MoveItGames/Assets/Resources/brand.json (name, colors) and logo.py (the logo).

Outputs
    brand/logo/*.svg, *.png                           logo, mark and icon masters (vector + 2048 px), committed
    unity/MoveItGames/Assets/Branding/icon.png        app icon (512x512)
    unity/MoveItGames/Assets/Branding/tv_banner.png   Android TV banner (320x180)
    unity/MoveItGames/Assets/Branding/logo.png        logo for in-game screens (transparent, for dark backgrounds)
    unity/MoveItGames/Assets/Branding/mark.png        the jumping figure alone (transparent)
    tools/branding/out/bootanimation.zip              Android boot animation: the logo's ball bounces in the dark until the
                                                      box has booted, then jumps out at the top (the app goes on from there)
    tools/branding/out/logo.bmp                       first boot screen (bootloader logo) for the ODM / Rockchip image: that ball
    tools/branding/out/boot-preview.gif               the boot animation as a GIF, for reviews

Run with the motion service's Python (Pillow is already installed there):
    motion-service-py/.venv/Scripts/python tools/branding/make_branding.py [--size 1920x1080]
"""

import argparse
import io
import json
import math
import zipfile
from pathlib import Path

from PIL import Image, ImageDraw

import logo

ROOT = Path(__file__).resolve().parents[2]
BRAND_JSON = ROOT / "unity/MoveItGames/Assets/Resources/brand.json"
OUT = Path(__file__).resolve().parent / "out"
BRAND_DIR = ROOT / "brand/logo"
UNITY_BRANDING = ROOT / "unity/MoveItGames/Assets/Branding"

def rgb(hex_color):
    h = hex_color.lstrip("#")
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))


def mix(a, b, t):
    """Blend color a toward b by t (0..1)."""
    return tuple(round(x + (y - x) * t) for x, y in zip(a, b))


def colors_on_dark(brand):
    return {"letters": brand["text"], "figure": brand["primary"], "head": brand["secondary"]}


def colors_on_light(brand):
    return {"letters": brand["background"], "figure": brand["secondary"], "head": brand["grape"]}


# ---------------------------------------------------------------------------------------------------- boot animation
# (2026-12-25) While Android starts there is only the logo's coral ball, bouncing in the dark; as the app is there it lands and lies still.
# The app's window shows the same still picture while the app loads (window_picture), and its own first film (HomeIntro) begins with it: the ball ducks, jumps out at the top and falls in again on the
# letters. The bootloader's still picture is the ball at rest too: one unbroken film from the switch to the home screen, and never an empty one.

BOUNCE = 0.86          # seconds from floor to floor
FPS = 30


def ball_frame(brand, size, up, flat=0.0):
    """up: how high over the floor (in balls), flat: pressed so much (- drawn out)."""
    w, h = size
    ss = 4
    bg, ball = rgb(brand["background"]), rgb(brand["secondary"])
    r = h * 0.040
    x, floor = w / 2, h * 0.60
    rx, ry = r * (1 + 0.55 * flat), r * (1 - flat)
    y = floor - ry - up * 2 * r
    x0, y0, x1, y1 = (int(x - 4 * r), 0, int(x + 4 * r), int(floor + 2 * r))
    big = Image.new("RGB", ((x1 - x0) * ss, (y1 - y0) * ss), bg)
    d = ImageDraw.Draw(big)
    near = 1 / (1 + 0.55 * max(0.0, up))
    sw, sh = r * 1.15 * near, r * 0.17 * near
    q = lambda a, b, c, e: tuple(v * ss for v in (a - x0, b - y0, c - x0, e - y0))
    d.ellipse(q(x - sw, floor + r * 0.22 - sh, x + sw, floor + r * 0.22 + sh), fill=mix(bg, (0, 0, 0), 0.42 * near))
    d.ellipse(q(x - rx, y - ry, x + rx, y + ry), fill=ball)
    img = Image.new("RGB", size, bg)
    img.paste(big.resize((x1 - x0, y1 - y0), Image.LANCZOS), (x0, y0))
    return img


def boot_frames(brand, size):
    """It leaves the floor (once), bounces (till Android is ready), lands and lies still (once)."""
    high = 4.2
    n = round(BOUNCE * FPS)
    press = lambda t: 0.30 * math.exp(-t / 0.035)      # t: seconds from the floor

    def at(i):
        t = i / n
        up = 4 * t * (1 - t) * high
        s = i / FPS
        flat = press(s) + press(BOUNCE - s) * 0.5 - 0.10 * abs(1 - 2 * t) ** 2 * (1 if 0.06 < t < 0.94 else 0)
        return ball_frame(brand, size, up, flat)
    rest = [ball_frame(brand, size, 0)] * 8
    crouch = [ball_frame(brand, size, 0, 0.32 * math.sin(math.pi / 2 * (k + 1) / 7)) for k in range(7)]
    loop = [at(i) for i in range(n)]
    out = []
    for k in range(12):                                 # one small hop more, then it lies there as it does in the app's window
        t = k / FPS
        hop = 0.30
        up = 4 * (t / hop) * (1 - t / hop) * 0.55 if t < hop else 0.0
        out.append(ball_frame(brand, size, up, press(t) + (0.30 * math.exp(-(t - hop) / 0.03) * 0.4 if t >= hop else 0.0)))
    out += [ball_frame(brand, size, 0)] * 2
    return rest + crouch, loop, out


def window_picture(brand):
    """The app's window until its first own picture: the ball at rest (the motion plugin's res, TunduTheme), and the same for the view Unity lays over it while it loads (BoxBuild.SetStartPicture)."""
    path = ROOT / "unity/MoveItGames/Assets/Plugins/Android/MoveItMotion.androidlib/src/main/res/drawable-nodpi/tundu_rest.png"
    path.parent.mkdir(parents=True, exist_ok=True)
    still = ball_frame(brand, (1920, 1080), 0)
    still.quantize(64).save(path, optimize=True)
    still.save(UNITY_BRANDING / "boot_rest.png", optimize=True)
    return path


def bootanimation(intro, loop, last, size, fps=FPS):
    """Android bootanimation.zip: part0 plays once, part1 loops until boot completes, part2 plays to its end then ("c"). Must be STORED."""
    path = OUT / "bootanimation.zip"
    with zipfile.ZipFile(path, "w", compression=zipfile.ZIP_STORED) as z:
        z.writestr("desc.txt", f"{size[0]} {size[1]} {fps}\nc 1 0 part0\np 0 0 part1\nc 1 0 part2\n")
        for part, frames in (("part0", intro), ("part1", loop), ("part2", last)):
            for i, img in enumerate(frames):
                buf = io.BytesIO()
                img.save(buf, "PNG", optimize=True)
                z.writestr(f"{part}/{i:05d}.png", buf.getvalue())
    return path


def preview_gif(intro, loop, last, path, width=640):
    frames = [f.resize((width, round(f.height * width / f.width)), Image.LANCZOS) for f in intro + loop * 3 + last]
    frames[0].save(path, save_all=True, append_images=frames[1:], duration=33, loop=0, optimize=True)


# ---------------------------------------------------------------------------------------------------- icon, banner

def icon_image(brand, size=512):
    """Sunny rounded square with the jumping figure and its shadow."""
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)
    draw.rounded_rectangle((0, 0, size - 1, size - 1), radius=int(size * 0.22), fill=rgb(brand["primary"]))
    els, box = logo.figure_only()
    fig = logo.render(els, box, {"figure": brand["background"], "head": brand["secondary"]}, size * 0.56)
    x, y = (size - fig.width) // 2, int(size * 0.13)
    sw, sy = fig.width * 0.55, y + fig.height + size * 0.075
    shadow = Image.new("RGBA", img.size, (0, 0, 0, 0))
    ImageDraw.Draw(shadow).ellipse((size / 2 - sw / 2, sy - size * 0.025, size / 2 + sw / 2, sy + size * 0.025),
                                   fill=(*rgb(brand["background"]), 70))
    img.alpha_composite(shadow)
    img.alpha_composite(fig, (x, y))
    return img


def icon_svg(brand):
    els, box = logo.figure_only()
    x0, y0, x1, y1 = box
    side = (y1 - y0) / 0.56
    cx = (x0 + x1) / 2
    top = y1 + side * 0.13          # icon top edge in logo units (y up)
    left = cx - side / 2
    shadow_y = y0 - side * 0.075
    H = top
    body = logo.svg(els, box, {"figure": brand["background"], "head": brand["secondary"]})
    inner = body[body.index(">") + 1: body.rindex("</svg>")]
    # re-anchor: logo.svg flips y with its own H; shift so both agree on our H
    shift = H - (y1 + 0.6)
    return (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="{left:.3f} 0 {side:.3f} {side:.3f}" width="1024" '
            f'height="1024">\n<rect x="{left:.3f}" y="0" width="{side:.3f}" height="{side:.3f}" rx="{side * 0.22:.3f}" '
            f'fill="{brand["primary"]}"/>\n'
            f'<ellipse cx="{cx:.3f}" cy="{H - shadow_y:.3f}" rx="{(x1 - x0) * 0.55 / 2:.3f}" ry="{side * 0.025:.3f}" '
            f'fill="{brand["background"]}" fill-opacity="0.27"/>\n'
            f'<g transform="translate(0 {shift:.3f})">{inner}</g>\n</svg>\n')


def banner(brand, size=(320, 180)):
    img = Image.new("RGBA", size, (*rgb(brand["background"]), 255))
    els, box = logo.wordmark()
    mark = logo.render(els, box, colors_on_dark(brand), size[1] * 0.42)
    img.alpha_composite(mark, ((size[0] - mark.width) // 2, (size[1] - mark.height) // 2))
    return img.convert("RGB")


# ---------------------------------------------------------------------------------------------------- main

def export_logo_files(brand):
    BRAND_DIR.mkdir(parents=True, exist_ok=True)
    els, box = logo.wordmark()
    fig, fig_box = logo.figure_only()
    variants = {
        "tundu-logo-on-dark": colors_on_dark(brand),
        "tundu-logo-on-light": colors_on_light(brand),
        "tundu-logo-white": {"letters": "#FFFFFF", "figure": "#FFFFFF", "head": "#FFFFFF"},
        "tundu-logo-night": {r: brand["background"] for r in ("letters", "figure", "head")},
    }
    written = []
    for name, colors in variants.items():
        (BRAND_DIR / f"{name}.svg").write_text(logo.svg(els, box, colors), encoding="utf-8")
        logo.render(els, box, colors, 2048 * (box[3] - box[1]) / (box[2] - box[0]), pad=0.6).save(BRAND_DIR / f"{name}.png")
        written.append(name)
    mark_colors = {"figure": brand["primary"], "head": brand["secondary"]}
    (BRAND_DIR / "tundu-mark.svg").write_text(logo.svg(fig, fig_box, mark_colors), encoding="utf-8")
    logo.render(fig, fig_box, mark_colors, 1024, pad=0.3).save(BRAND_DIR / "tundu-mark.png")
    (BRAND_DIR / "tundu-icon.svg").write_text(icon_svg(brand), encoding="utf-8")
    icon_image(brand, 1024).save(BRAND_DIR / "tundu-icon.png")
    return written + ["tundu-mark", "tundu-icon"]


def main():
    p = argparse.ArgumentParser(description="Generate logo files, boot animation, boot logo, icon and TV banner")
    p.add_argument("--size", default="1280x720", help="boot animation / logo resolution, e.g. 1920x1080")
    args = p.parse_args()
    size = tuple(int(v) for v in args.size.lower().split("x"))

    brand = json.loads(BRAND_JSON.read_text(encoding="utf-8"))
    OUT.mkdir(parents=True, exist_ok=True)
    UNITY_BRANDING.mkdir(parents=True, exist_ok=True)

    files = export_logo_files(brand)
    intro, loop, last = boot_frames(brand, size)
    zip_path = bootanimation(intro, loop, last, size)
    preview_gif(intro, loop, last, OUT / "boot-preview.gif")
    window_picture(brand)
    intro[0].save(OUT / "logo.bmp")  # 24-bit BMP, what Rockchip's bootloader logo expects: the ball at rest, where the animation begins
    loop[len(loop) // 3].save(OUT / "preview.png")
    icon_image(brand).save(UNITY_BRANDING / "icon.png")
    banner(brand).save(UNITY_BRANDING / "tv_banner.png")
    els, box = logo.wordmark()
    logo.render(els, box, colors_on_dark(brand), 1600 * (box[3] - box[1]) / (box[2] - box[0])).save(UNITY_BRANDING / "logo.png")
    fig, fig_box = logo.figure_only()
    logo.render(fig, fig_box, {"figure": brand["primary"], "head": brand["secondary"]}, 512).save(UNITY_BRANDING / "mark.png")

    print(f"Brand: {brand['name']}  ({brand['primary']} on {brand['background']})")
    print(f"  {BRAND_DIR}: {', '.join(files)} (.svg + .png)")
    print(f"  {zip_path}  ({zip_path.stat().st_size / 1024:.0f} KB), boot-preview.gif, logo.bmp")
    print(f"  {UNITY_BRANDING}: icon.png, tv_banner.png, logo.png, mark.png")


if __name__ == "__main__":
    main()
