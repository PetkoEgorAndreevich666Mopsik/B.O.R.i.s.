"""Draw the monochrome workbench sprites. Run with Python 3 and Pillow 12.2."""

from pathlib import Path

from PIL import Image, ImageDraw


OUTPUT = Path(__file__).resolve().parents[2] / "Assets/_Project/UI/ToolIcons"
SCALE = 8


def draw_icon(name):
    # Work around (50, 50) with extra space for the diagonal tools.
    mask = Image.new("L", (160 * SCALE,) * 2)
    pen = ImageDraw.Draw(mask)

    def point(x, y):
        return ((30 + x) * SCALE, (30 + y) * SCALE)

    def box(x, y, right, bottom, radius, ink=255):
        pen.rounded_rectangle((point(x, y), point(right, bottom)), radius * SCALE, ink)

    def polygon(*vertices, ink=255):
        pen.polygon([point(x, y) for x, y in vertices], ink)

    angle = 0
    if name == "Hand":
        # An open glove. Clear channels between the fingers survive at 24 px.
        for x, y in ((28, 16), (46, 5), (64, 11), (82, 24)):
            box(x, y, x + 13, 61, 6)
        box(28, 44, 95, 78, 15)
        polygon((38, 62), (17, 42), (6, 51), (31, 75), (44, 78))
        box(5, 40, 20, 54, 7)
        box(38, 83, 84, 95, 3)
    elif name == "Brush":
        angle = 36
        box(40, -5, 60, 42, 10)
        box(46, 2, 54, 10, 4, 0)
        polygon((40, 25), (60, 25), (65, 32), (77, 36), (77, 48),
                (23, 48), (23, 36), (35, 32))
        box(23, 53, 77, 62, 2)
        polygon((23, 67), (77, 67), (78, 86), (65, 88), (61, 73),
                (59, 88), (42, 88), (39, 77), (35, 87), (20, 84))
    elif name == "Tweezers":
        angle = 42
        # Leave the jaws open so the tapered tips stay distinct at HUD scale.
        box(38, -7, 62, 12, 9)
        box(46, -2, 54, 6, 4, 0)
        for side in (-1, 1):
            polygon(*[(50 + side * x, y) for x, y in
                      ((0, 9), (12, 3), (22, 64), (18, 77), (9, 101),
                       (5, 101), (10, 67), (3, 16))])
            for y in (35, 44, 53):
                x = 50 + side * (12 + (y - 35) // 6)
                box(x - 4, y, x + 4, y + 4, 1, 0)
    elif name == "Screwdriver":
        angle = 45
        box(32, -5, 68, 44, 11)
        for x in (40, 54):
            box(x, 4, x + 6, 33, 3, 0)
        box(31, 49, 69, 57, 3)
        polygon((45, 57), (55, 57), (55, 88), (60, 96), (58, 106),
                (42, 106), (40, 96), (45, 88))
    elif name == "SolderingIron":
        angle = 45
        pen.line([point(50, 5), point(50, -4), point(46, -8), point(44, -8)],
                 255, 7 * SCALE, joint="curve")
        box(37, 2, 63, 46, 7)
        box(44, 10, 56, 16, 3, 0)
        box(29, 50, 71, 58, 3)
        box(42, 58, 58, 71, 1)
        box(42, 75, 58, 84, 1)
        polygon((45, 84), (55, 84), (55, 97), (45, 111))
        # Two heat marks sit just above the tip.
        for y in (71, 82):
            box(24, y, 36, y + 6, 3)
    else:
        raise ValueError(name)

    mask = mask.rotate(-angle).crop((*point(0, 0), *point(100, 100)))
    sprite = Image.new("RGBA", (100, 100), "white")
    sprite.putalpha(mask.resize(sprite.size, Image.Resampling.BOX))
    return sprite


if __name__ == "__main__":
    for tool in ("Hand", "Brush", "Screwdriver", "SolderingIron"):
        draw_icon(tool).save(OUTPUT / (tool + ".png"))
    # The additional tool slot is created when its parcel has been unpacked.
    draw_icon("Tweezers").save(OUTPUT.parents[1] / "Resources/TweezersIcon.png")
