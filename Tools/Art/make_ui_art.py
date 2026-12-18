"""Original toy parking lot skins, pictograms and seamless paving."""
from pathlib import Path
from random import Random

from PIL import Image, ImageDraw

OUT = Path(__file__).resolve().parents[2] / "Assets/_Project/Resources/Visuals/UI"
S = 3


def canvas():
    return Image.new("RGBA", (128 * S, 128 * S))


def rounded(draw, box, radius, color):
    draw.rounded_rectangle(tuple(v * S for v in box), radius * S, fill=color)


def save(image, name):
    image.resize((128, 128), Image.Resampling.LANCZOS).save(OUT / f"{name}.png")


def skin(name, radius, edge, shade, face, light, pressed=False):
    image = canvas()
    draw = ImageDraw.Draw(image)
    top = 5 if pressed else 1
    rounded(draw, (1, top, 127, 127), radius, edge)
    rounded(draw, (3, top + 2, 125, 123), radius - 2, shade)
    rounded(draw, (4, top + 2, 124, 117 + top), radius - 3, light)
    rounded(draw, (5, top + 6, 123, 116 + top), radius - 4, face)
    save(image, name)


def banners():
    pill = Image.new("RGBA", (172*S, 57*S))
    d = ImageDraw.Draw(pill)
    rounded(d, (0, 0, 171, 56), 28, "#223e50")
    rounded(d, (2, 1, 169, 52), 26, "#81b2ba")
    rounded(d, (3, 4, 168, 51), 24, "#396372")
    pill.resize((172, 57), Image.Resampling.LANCZOS).save(OUT / "pill.png")

    ribbon = Image.new("RGBA", (388*S, 54*S))
    d = ImageDraw.Draw(ribbon)
    for flip in (False, True):
        def points(coords):
            return [((387-x if flip else x)*S, y*S) for x, y in coords]
        d.polygon(points([(0, 14), (29, 14), (29, 52), (0, 52), (7, 33)]), fill="#c47c48")
        d.polygon(points([(13, 40), (29, 40), (29, 52), (13, 45)]), fill="#915538")
    rounded(d, (12, 1, 375, 45), 6, "#975c3c")
    rounded(d, (13, 1, 374, 42), 5, "#ffe09e")
    rounded(d, (14, 4, 373, 41), 4, "#f4b35d")
    ribbon.resize((388, 54), Image.Resampling.LANCZOS).save(OUT / "ribbon.png")


def glyph(name):
    image = canvas()
    d = ImageDraw.Draw(image)

    def line(points, width=12):
        pts = [(x*S, y*S) for x, y in points]
        d.line(pts, fill="white", width=width*S, joint="curve")
        for x, y in points:
            r = width / 2
            d.ellipse(((x-r)*S, (y-r)*S, (x+r)*S, (y+r)*S), fill="white")

    def polygon(points):
        d.polygon([(x*S, y*S) for x, y in points], fill="white")

    def arc(box, start, end, width):
        d.arc(tuple(v*S for v in box), start, end, fill="white", width=width*S)

    if name == "undo":
        line([(29, 48), (71, 48), (88, 53), (98, 66), (99, 79), (92, 91), (75, 96)])
        line([(48, 28), (27, 48), (48, 68)])
    elif name == "shuffle":
        line([(19, 40), (39, 40), (80, 88), (105, 88)], 11)
        line([(19, 88), (38, 88), (50, 74)], 11)
        line([(69, 52), (80, 40), (105, 40)], 11)
        for y in (40, 88):
            line([(94, y-12), (106, y), (94, y+12)], 10)
    elif name == "slot":
        line([(20, 68), (25, 93), (103, 93), (108, 68)])
        line([(64, 26), (64, 74)])
        line([(40, 50), (88, 50)])
    elif name == "magnet":
        arc((26, 29, 102, 108), 0, 180, 19)
        for x in (26, 83):
            rounded(d, (x, 48, x+19, 71), 2, "white")
            rounded(d, (x, 23, x+19, 41), 3, "white")
    elif name == "restart":
        arc((26, 25, 103, 103), 205, 515, 13)
        line([(21, 34), (23, 58), (46, 53)], 10)
    else:
        polygon([(18, 50), (38, 50), (62, 29), (62, 99), (38, 78), (18, 78)])
        if name == "speaker_on":
            arc((44, 37, 86, 91), -53, 53, 8)
            arc((38, 20, 104, 108), -49, 49, 9)
        else:
            line([(78, 50), (103, 78)], 8)
            line([(103, 50), (78, 78)], 8)
    save(image, name)


def paving(name, base):
    rng = Random(231)
    def shade(delta):
        return tuple(c + delta for c in base)

    # Repeat each edge stone across the seam, including its bevel and flecks.
    image = Image.new("RGB", (256, 256), shade(-13))
    d = ImageDraw.Draw(image)
    for row in range(8):
        widths = [64 + rng.randint(-12, 12) for _ in range(3)]
        widths.append(256 - sum(widths))
        x = -(row % 2) * 32
        for w in widths:
            tone = rng.randrange(-4, 5)
            nick = rng.randint(3, 8)
            flecks = [(rng.randint(9, w-8), rng.randint(7, 24)) for _ in range(4)]
            for left in (x, x + 256):
                y = row * 32
                points = [(3, 2), (w-6, 1), (w-2, 5), (w-2, 25),
                          (w-nick, 30), (6, 30), (1, 25), (1, 7)]
                pts = [(left+a, y+b) for a, b in points]
                d.polygon(pts, fill=shade(tone))
                d.line(pts[0:3], fill=shade(tone+6), width=1)
                d.line(pts[3:6], fill=shade(tone-5), width=2)
                for a, b in flecks:
                    d.line((left+a, y+b, left+a+2, y+b), fill=shade(tone+3))
            x += w
    image.save(OUT / f"{name}.png")


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    for name in ("button", "button_down"):
        skin(name, 26, "#193e50", "#236570", "#328795", "#80c9c6", name.endswith("down"))
    skin("round_button", 63, "#263e54", "#36536a", "#446880", "#85a5af")
    banners()
    skin("panel", 23, "#223d50", "#3d596a", "#354f62", "#7593a0")
    skin("badge", 63, "#23414c", "#c49745", "#ffdc87", "#fff0c2")
    for icon in ("undo", "shuffle", "slot", "magnet", "restart", "speaker_on", "speaker_off"):
        glyph(icon)
    paving("ground", (75, 94, 107))
    paving("road", (162, 161, 150))
