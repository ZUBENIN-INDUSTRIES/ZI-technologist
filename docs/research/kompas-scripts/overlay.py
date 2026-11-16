"""Лист -> PNG тем же вызовом, что KompasBridge.ExportPng, и прямоугольники надписей размеров поверх. ✔
python overlay.py [путь.cdw] [dpi] [multipage] -> overlay-<dpi>.png рядом со скриптом.
multipage: 0 — как сейчас в KompasBridge (при нескольких листах КОМПАС пишет имя(1).png, имя(2).png — мост их не найдёт),
2 — все листы одной картинкой (ksMultiPageOn2), формула та же."""
import os, sys
from dims import *
from PIL import Image, ImageDraw

MM_PER_INCH = 25.4


def export_png(doc, png, dpi, multipage=0):
    d1 = cast(doc, api7.IKompasDocument1)
    rp = cast(d1.GetInterface(10130), api7.IRasterConvertParameters)   # ksObjectRasterConvertParameters
    rp.RasterFormat, rp.ColorBPP, rp.ColorType = 3, 24, 3               # PNG, 24 бит, цвет объектов
    rp.Resolution, rp.Scale, rp.GreyScale, rp.OnlyThinLine, rp.MultiPageOutput = dpi, 1.0, False, False, multipage
    if os.path.exists(png): os.remove(png)
    return d1.SaveAsToRasterFormat(png, rp)


def gabarit(doc):
    """Габарит документа, мм листа: (x1, y1, x2, y2). Обычно (0, 0, ширина, высота листа); объекты за краем листа
    и дополнительные листы его расширяют — и картинка экспорта расширяется так же."""
    ok, x1, y1, x2, y2 = cast(doc, api7.IKompasDocument1).GetDocumentGabarit()
    return x1, y1, x2, y2


class SheetMap:
    """мм листа (Y вверх) <-> пиксели PNG (Y вниз). PNG = габарит документа + поле ≈0,5 мм с каждой стороны;
    поле берём из фактического размера картинки, поэтому формула не зависит от dpi."""
    def __init__(self, gab, img_w, img_h, dpi):
        self.k = dpi / MM_PER_INCH
        self.gx, self.gy, self.h = gab[0], gab[1], img_h
        self.ox = (img_w - (gab[2] - gab[0]) * self.k) / 2
        self.oy = (img_h - (gab[3] - gab[1]) * self.k) / 2

    def px(self, x, y):
        return self.ox + (x - self.gx) * self.k, self.h - self.oy - (y - self.gy) * self.k

    def mm(self, px, py):
        return self.gx + (px - self.ox) / self.k, self.gy + (self.h - self.oy - py) / self.k

    def rect(self, r, pad=0.0):
        x1, y1 = self.px(r[0] - pad, r[3] + pad); x2, y2 = self.px(r[2] + pad, r[1] - pad)
        return x1, y1, x2, y2


def hit(rows, x, y, pad=1.0):
    """Размер под точкой (мм листа): из всех надписей, в чей габарит (с запасом pad) попала точка, — наименьшая по площади."""
    c = [r for r in rows if r["rect"] and r["rect"][0] - pad <= x <= r["rect"][2] + pad and r["rect"][1] - pad <= y <= r["rect"][3] + pad]
    return min(c, key=lambda r: (r["rect"][2] - r["rect"][0]) * (r["rect"][3] - r["rect"][1])) if c else None


if __name__ == "__main__":
    app, _ = connect()
    path = os.path.abspath(sys.argv[1]) if len(sys.argv) > 1 else app.ActiveDocument.PathName
    dpi = int(sys.argv[2]) if len(sys.argv) > 2 else 200
    mp = int(sys.argv[3]) if len(sys.argv) > 3 else 0
    doc, ours = open_doc(path, app)
    here = os.path.dirname(os.path.abspath(__file__))
    png = os.path.join(here, f"sheet-{dpi}.png")
    print("export", export_png(doc, png, dpi, mp))
    rows = read_dimensions(doc)
    gab = gabarit(doc)
    if ours: doc.Close(0)
    im = Image.open(png).convert("RGB")
    m = SheetMap(gab, *im.size, dpi)
    print("png", im.size, "габарит мм", gab, "поле px", round(m.ox, 2), round(m.oy, 2))
    dr = ImageDraw.Draw(im)
    for r in rows:
        if r["box"]: dr.rectangle(m.rect(r["box"]), outline=(120, 170, 255), width=1)
        if r["rect"]: dr.rectangle(m.rect(r["rect"], pad=0.5), outline=(230, 30, 30), width=2)
    # самопроверка щелчка: центр каждой надписи -> пиксель -> мм -> hit
    bad = [display(r) for r in rows if r["rect"] and hit(rows, *m.mm(*m.px((r["rect"][0] + r["rect"][2]) / 2,
           (r["rect"][1] + r["rect"][3]) / 2))) is not r]
    print("щелчок в центр надписи находит свой размер:", len(rows) - len(bad), "из", len(rows), "мимо:", bad)
    out = os.path.join(here, f"overlay-{dpi}.png"); im.save(out); os.remove(png); print(os.path.basename(out))
