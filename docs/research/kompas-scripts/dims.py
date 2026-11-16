"""Чтение размеров чертежа КОМПАС (.cdw) с габаритом надписи на листе. ✔ КОМПАС-3D v23 Study.

    from dims import *
    doc, ours = open_doc(path)            # открытый у пользователя — берём его, иначе открываем скрыто, только чтение
    rows = read_dimensions(doc)           # список dict (см. read_dimensions)
    if ours: doc.Close(0)

Запуск как скрипт: python dims.py [путь.cdw]  — печатает таблицу размеров (без пути — активный документ).
"""
import os, sys, time, json, math
SKILL = os.environ.get("KOMPAS_SKILL", r"C:\my files\github\skill-in-using-claude-with-kompas\kompas-api\scripts")
sys.path.insert(0, SKILL)
from kompas import *

# коллекция ISymbols2DContainer, свойство-элемент, интерфейс, код типа (DrawingObjectTypeEnum), имя
KINDS = [
    ("LineDimensions", "LineDimension", "ILineDimension", 9, "linear"),
    ("AngleDimensions", "AngleDimension", "IAngleDimension", 10, "angle"),
    ("DiametralDimensions", "DiametralDimension", "IDiametralDimension", 13, "diametral"),
    ("RadialDimensions", "RadialDimension", "IRadialDimension", 14, "radial"),
    ("BreakRadialDimensions", "BreakRadialDimension", "IBreakRadialDimension", 15, "radial-break"),
    ("BreakLineDimensions", "BreakLineDimension", "IBreakLineDimension", 38, "linear-break"),
    ("HeightDimensions", "HeightDimension", "IHeightDimension", 40, "height"),
    ("ArcDimensions", "ArcDimension", "IArcDimension", 43, "arc"),
]
DIM_TYPES = {k[3]: k[4] for k in KINDS}
SIGNS = {0: "", 1: "Ø", 2: "□", 3: "R", 4: "M"}


def open_doc(path, app=None):
    """(doc, ours): документ, уже открытый в КОМПАС, либо открытый скрыто и только для чтения (ours=True — закрыть самим)."""
    app = app or connect()[0]
    for i in range(app.Documents.Count):
        d = app.Documents.Item(i)
        if d.PathName and os.path.normcase(d.PathName) == os.path.normcase(path):
            return d, False
    return app.Documents.Open(path, False, True), True     # Visible=False, ReadOnly=True


def arr(v):
    if v is None: return []
    return list(v) if isinstance(v, (list, tuple)) else [v]


def view_to_sheet(view, x, y):
    """Точка вида (мм детали) -> мм листа: поворот на Angle, масштаб Scale, сдвиг в точку привязки вида."""
    a = math.radians(view["angle"]); c, s = math.cos(a), math.sin(a)
    return (view["x"] + view["scale"] * (x * c - y * s), view["y"] + view["scale"] * (x * s + y * c))


def text_parts(d21, dim):
    """Куски надписи размера: [(строка, (x1,y1,x2,y2) в мм листа, угол в виде)]. Документ не меняется (Changed=False):
    DecomposeObject даёт временную группу, её сразу удаляем."""
    g = d21.DecomposeObject(dim, 0, 0.5, -1)     # ksDOLSegmentsArcsTextsPoints, стрелка 0.5, ksAllParam
    if g is None: return []
    out = []
    try:
        for o in arr(g.Objects(4)):             # 4 = ksDrDrawText
            o = api7.IDrawingObject(o)
            ok, x1, y1, x2, y2 = d21.GetObjectsGabarit(o)      # габарит — всегда в мм листа
            if ok: out.append((cast(o, api7.IText).Str, (x1, y1, x2, y2), cast(o, api7.IDrawingText).Angle))
    finally:
        g.Clear(True); g.Delete()
    return out


def read_dimensions(doc, with_rect=True):
    """Все размеры всех видов. Поля: id (int64, устойчивый), view (номер), kind, nominal, nominal_text, sign,
    tolerance (квалитет или ''), tolerance_on, deviation_on, upper, lower, prefix, suffix, under, text (как на чертеже),
    anchor (точки привязки в виде), rect (габарит надписи, мм листа), box (габарит всего размера, мм листа), view_info."""
    d2 = cast(doc, api7.IKompasDocument2D); d21 = cast(doc, api7.IKompasDocument2D1)
    views = d2.ViewsAndLayersManager.Views
    rows = []
    for vi in range(views.Count):
        v = cast(views.View(vi), api7.IView)
        info = dict(number=v.Number, name=v.Name, x=v.X, y=v.Y, scale=v.Scale, angle=v.Angle)
        sym = cast(v, api7.ISymbols2DContainer)
        for coll, item, iface, code, kind in KINDS:
            c = getattr(sym, coll)
            for i in range(c.Count):
                d = getattr(c, item)(i)
                t = cast(d, api7.IDimensionText)
                r = dict(id=cast(d, api7.IDrawingObject1).Id, view=v.Number, kind=kind, view_info=info,
                         nominal=t.NominalValue, nominal_text=t.NominalText.Str, sign=SIGNS.get(t.Sign, "?"),
                         tolerance=t.Tolerance if t.ToleranceOn else "", tolerance_on=t.ToleranceOn,
                         deviation_on=t.DeviationOn, upper=t.HighDeviationValue, lower=t.LowDeviationValue,
                         prefix=t.Prefix.Str, suffix=t.Suffix.Str, under=t.TextUnder.Str, auto=t.AutoNominalValue)
                r["anchor"] = anchor(d, kind)
                ok, x1, y1, x2, y2 = d21.GetObjectsGabarit(d); r["box"] = (x1, y1, x2, y2) if ok else None
                if with_rect:
                    parts = text_parts(d21, d)
                    r["text"] = " ".join(p[0] for p in parts).replace("\uf0c7", "Ø")
                    r["rect"] = union([p[1] for p in parts])
                    r["text_angle"] = parts[0][2] + v.Angle if parts else 0.0
                rows.append(r)
    return rows


def anchor(d, kind):
    """Геометрия привязки в координатах вида — для запасного сопоставления, когда Id потерян."""
    if kind == "linear":
        d = cast(d, api7.ILineDimension); return [d.X1, d.Y1, d.X2, d.Y2, float(d.Orientation)]
    if kind == "angle":
        d = cast(d, api7.IAngleDimension); return [d.Xc, d.Yc, d.Angle1, d.Angle2]
    if kind == "diametral":
        d = cast(d, api7.IDiametralDimension); return [d.Xc, d.Yc, d.Radius]
    if kind == "radial":
        d = cast(d, api7.IRadialDimension); return [d.Xc, d.Yc, d.Radius]
    ok, x, y = cast(d, api7.IDimension2D).GetDimensionPoint(1, 0)       # ksDimensionBasePoint
    return [x, y] if ok else []


def union(rects):
    if not rects: return None
    return (min(r[0] for r in rects), min(r[1] for r in rects), max(r[2] for r in rects), max(r[3] for r in rects))


def display(r):
    """Строка-ссылка для текста перехода: Ø30k6, 30 +0,1/-0,05, 50±0,2."""
    f = lambda x: ("%+.4f" % x).rstrip("0").rstrip(".").replace(".", ",")
    s = r["prefix"] + r["sign"] + r["nominal_text"].replace("@1~", "°")
    if r["tolerance"]: s += r["tolerance"]
    if r["deviation_on"] and (r["upper"] or r["lower"]):
        if r["upper"] == -r["lower"]: dev = "±" + f(r["upper"])[1:]
        else: dev = "/".join(f(x) for x in (r["upper"], r["lower"]) if x)
        s += "(" + dev + ")" if r["tolerance"] else (dev if dev[0] == "±" else " " + dev)
    return s + r["suffix"]


def find_by_id(doc, obj_id):
    """Размер по сохранённому Id (или None, если удалён)."""
    _ = cast(doc, api7.IKompasDocument2D).ViewsAndLayersManager.Views   # ловушка: без этого в только что открытом
    o = cast(doc, api7.IKompasDocument2D1).GetObjectById(obj_id)        # документе GetObjectById возвращает None
    return o if o is not None and o.DrawingObjectType in DIM_TYPES else None


if __name__ == "__main__":
    app, _ = connect()
    t0 = time.time()
    if len(sys.argv) > 1: doc, ours = open_doc(os.path.abspath(sys.argv[1]), app)
    else: doc, ours = app.ActiveDocument, False
    t1 = time.time(); rows = read_dimensions(doc); t2 = time.time()
    for r in rows:
        print(f'{r["id"]:>12} v{r["view"]} {r["kind"]:<9} {display(r):<22} | на чертеже: {r["text"]:<22} '
              f'rect={tuple(round(x, 1) for x in r["rect"]) if r["rect"] else None}')
    print(f"открытие {t1 - t0:.2f} c, чтение {len(rows)} размеров {t2 - t1:.2f} c, наш={ours}")
    if ours: doc.Close(0)
