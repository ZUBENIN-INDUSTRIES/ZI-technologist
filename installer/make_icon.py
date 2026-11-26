"""Рисует иконку ZI-technologist (installer/ZI-technologist.ico и превью ZI-technologist-256.png).
Запуск: python installer/make_icon.py  (нужен Pillow и шрифт Segoe UI Bold из Windows).
Сине-серая плитка с аббревиатурой ZIT и ступенчатым валом с осевой линией под ней."""
import os
from PIL import Image, ImageDraw, ImageFilter, ImageFont

S = 1024
OUT = os.path.dirname(os.path.abspath(__file__))
FONT = os.path.join(os.environ.get("WINDIR", r"C:\Windows"), "Fonts", "segoeuib.ttf")

TOP = (0x5B, 0x6F, 0x8A)      # сине-серый, светлее
BOTTOM = (0x26, 0x31, 0x40)   # сине-серый, тёмный
TEXT = (0xEE, 0xF2, 0xF7)
ACCENT = (0x9F, 0xC0, 0xE8)   # светло-голубой вал


def lerp(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(len(a)))


def build(size=S):
    k = size / S
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))

    # Плитка: вертикальный градиент, скругление, тонкая светлая кромка сверху
    grad = Image.new("RGB", (size, size))
    d = ImageDraw.Draw(grad)
    for y in range(size):
        d.line([(0, y), (size, y)], fill=lerp(TOP, BOTTOM, y / size))
    pad, radius = int(40 * k), int(210 * k)
    mask = Image.new("L", (size, size), 0)
    ImageDraw.Draw(mask).rounded_rectangle((pad, pad, size - pad, size - pad), radius=radius, fill=255)
    img.paste(grad, (0, 0), mask)
    edge = Image.new("L", (size, size), 0)
    ImageDraw.Draw(edge).rounded_rectangle((pad, pad, size - pad, size - pad), radius=radius, outline=90, width=max(1, int(6 * k)))
    img = Image.alpha_composite(img, Image.merge("RGBA", [Image.new("L", (size, size), 255)] * 3 + [edge]))

    # ZIT
    font = ImageFont.truetype(FONT, int(380 * k))
    draw = ImageDraw.Draw(img)
    text = "ZIT"
    l, t, r, b = draw.textbbox((0, 0), text, font=font)
    x = (size - (r - l)) / 2 - l
    y = size * 0.46 - (b - t) / 2 - t
    shadow = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    ImageDraw.Draw(shadow).text((x, y + 10 * k), text, font=font, fill=(10, 16, 24, 150))
    img = Image.alpha_composite(img, shadow.filter(ImageFilter.GaussianBlur(12 * k)))
    ImageDraw.Draw(img).text((x, y), text, font=font, fill=TEXT)

    # Под буквами — ступенчатый вал (типовая деталь техпроцесса) с осевой штрихпунктирной линией, как на чертеже
    draw = ImageDraw.Draw(img)
    axis_y = size * 0.75
    x0, x1 = size * 0.25, size * 0.75
    steps = [(0.00, 0.15, 36), (0.15, 0.38, 56), (0.38, 0.73, 76), (0.73, 0.87, 56), (0.87, 1.00, 36)]  # доли длины, полувысота
    for a, b, hh in steps:
        xa, xb = x0 + (x1 - x0) * a, x0 + (x1 - x0) * b
        draw.rectangle((xa, axis_y - hh * k, xb, axis_y + hh * k), fill=ACCENT)
    # Фаски на торцах
    c = 16 * k
    for xe, sgn in ((x0, 1), (x1, -1)):
        for sy in (-1, 1):
            yy = axis_y + sy * 36 * k
            draw.polygon([(xe, yy), (xe + sgn * c, yy), (xe, yy - sy * c)], fill=BOTTOM)
    # Ось: штрихпунктир цветом плитки по валу и акцентом за его торцами
    t = max(1, int(9 * k))
    xa, xb = size * 0.17, size * 0.83
    pattern = [(70, True), (22, False), (12, True), (22, False)]
    x, i = xa, 0
    while x < xb:
        ln, on = pattern[i % 4]
        xe = min(xb, x + ln * k)
        if on:
            for seg_a, seg_b, col in ((x, min(xe, x0), ACCENT), (max(x, x0), min(xe, x1), BOTTOM), (max(x, x1), xe, ACCENT)):
                if seg_b > seg_a:
                    draw.rectangle((seg_a, axis_y - t / 2, seg_b, axis_y + t / 2), fill=col)
        x, i = xe, i + 1
    return img


def main():
    os.makedirs(OUT, exist_ok=True)
    big = build()
    preview = big.resize((256, 256), Image.LANCZOS)
    preview.save(os.path.join(OUT, "ZI-technologist-256.png"))
    # Маленькие размеры рисуем отдельно — так буквы чётче, чем при уменьшении большой картинки
    frames = [build(s) if s >= 64 else big.resize((s, s), Image.LANCZOS) for s in (16, 20, 24, 32, 40, 48, 64, 96, 128, 256)]
    frames[-1].save(os.path.join(OUT, "ZI-technologist.ico"), sizes=[f.size for f in frames], append_images=frames[:-1])
    print("ok", OUT)


if __name__ == "__main__":
    main()
