"""Тестовый чертёж «вал ступенчатый» с размерами всех видов -> tests/fixtures/kompas/shaft-dims.cdw.
Запуск: python make_shaft.py  (КОМПАС-3D запущен; SKILL — папка scripts скилла kompas-api)."""
import os, sys
SKILL = os.environ.get("KOMPAS_SKILL", r"C:\my files\github\skill-in-using-claude-with-kompas\kompas-api\scripts")
sys.path.insert(0, SKILL)
from draw2d import *

OUT = os.path.abspath(os.path.join(os.path.dirname(__file__), r"..\..\..\tests\fixtures\kompas\shaft-dims.cdw"))
close_if_open(OUT)
doc, view, D = new_drawing(fmt=const.ksFormatA3, scale=1.0, x=70, y=190, name="Главный вид")
sym = D.sym


def text(d, sign=0, tol=None, dev=None, show_dev=True, prefix=None, suffix=None):
    t = cast(d, api7.IDimensionText)
    if sign: t.Sign = sign
    # порядок важен: InitDeviations стирает квалитет; а квалитет сам пересчитывает отклонения по ГОСТ 25347
    if dev and not tol: t.InitDeviations(*dev)
    if tol: t.Tolerance = tol
    t.ToleranceOn = bool(tol)
    t.DeviationOn = bool(dev) and show_dev
    if prefix: t.Prefix.Str = prefix
    if suffix: t.Suffix.Str = suffix
    return t


def lin(x1, y1, x2, y2, x3, y3, vertical=False, **kw):
    d = sym.LineDimensions.Add()
    d.X1, d.Y1, d.X2, d.Y2, d.X3, d.Y3 = x1, y1, x2, y2, x3, y3
    d.Orientation = const.ksLinDVertical if vertical else const.ksLinDHorizontal
    text(d, **kw); d.Update(); return d


# --- контур вала: Ø20×30, Ø30×40 (галтель R3), Ø40×50, Ø25×30; фаски 2×45° ---
up = [(0, 8), (2, 10), (30, 10), (30, 15), (67, 15)]
up2 = [(70, 18), (70, 20), (120, 20), (120, 12.5), (148, 12.5), (150, 10.5), (150, 0)]
for s in (1, -1):
    D.poly([(x, s * y) for x, y in up], closed=False)
    segs = D.poly([(x, s * y) for x, y in up2], closed=False)
    if s > 0: top = segs
    a = D.dc.Arcs.Add(); a.Xc, a.Yc, a.Radius = 67, s * 18, 3
    a.Angle1, a.Angle2 = (270, 360) if s > 0 else (0, 90); a.Direction = False; a.Style = N; a.Update()
D.seg(0, 8, 0, -8)
for x, y in ((2, 10), (30, 10), (70, 18), (120, 12.5), (148, 12.5)):
    D.seg(x, y, x, -y)
D.axis(-5, 0, 155, 0)

# линейные
lin(0, -10, 30, -10, 15, -35, dev=(0.1, -0.05))                 # 30 +0,1/-0,05
lin(30, -15, 70, -20, 50, -35, tol="h7", dev=(0, -0.025), show_dev=False)   # 40h7
lin(70, -20, 120, -20, 95, -35, dev=(0.2, -0.2))                # 50 ±0,2
lin(0, -8, 150, -10.5, 75, -48)                                  # 150
lin(148, -12.5, 150, -10.5, 149, -30, suffix="×45°")                          # 2×45°
# диаметры на главном виде (линейные со знаком Ø)
lin(15, 10, 15, -10, -12, 0, vertical=True, sign=1, tol="h6", dev=(0, -0.013))      # Ø20h6(-0,013)
lin(50, 15, 50, -15, -24, 0, vertical=True, sign=1, tol="k6", dev=(0.015, 0.002), show_dev=False)  # Ø30k6
lin(120, 20, 120, -20, 184, 0, vertical=True, sign=1, dev=(-0.025, -0.050))        # Ø40 -0,025/-0,050
lin(148, -12.5, 148, 12.5, 176, 0, vertical=True, sign=1)                           # Ø25
# радиальный R3
r = sym.RadialDimensions.Add(); r.Xc, r.Yc, r.Radius, r.Angle = 67, 18, 3, 315
r.DimensionType = False; text(r); r.Update()
# угловой 45° на правой фаске
a = sym.AngleDimensions.Add(const.ksDrADimension)
a.BaseObject1, a.BaseObject2 = top[3], top[4]      # образующая Ø25 и фаска: угол считает КОМПАС
a.DimensionType = const.ksADMinAngle
a.X3, a.Y3 = 166, 6
a.Update()

# --- вид слева (тот же вид 1:1): окружности и диаметральные размеры ---
cx = 250
D.circle(cx, 0, 20); D.circle(cx, 0, 6)
D.axis(cx - 25, 0, cx + 25, 0); D.axis(cx, -25, cx, 25)
d = sym.DiametralDimensions.Add(); d.Xc, d.Yc, d.Radius, d.Angle = cx, 0, 6, 45
d.DimensionType = True; text(d, tol="H7", dev=(0.018, 0), show_dev=True); d.Update()   # Ø12H7(+0,018)
d = sym.DiametralDimensions.Add(); d.Xc, d.Yc, d.Radius, d.Angle = cx, 0, 20, 135
d.DimensionType = True; text(d, dev=(-0.025, -0.05)); d.Update()

# --- вид 2: выносной элемент 2:1 (канавка) ---
views = cast(doc, api7.IKompasDocument2D).ViewsAndLayersManager.Views
v2 = views.Add(const.vt_Normal); v2.X, v2.Y, v2.Scale, v2.Name = 90, 80, 2.0, "А (2:1)"; v2.Current = True; v2.Update()
D2 = Draw2D(v2); sym = D2.sym
D2.poly([(0, 15), (10, 15), (10, 13.5), (13, 13.5), (13, 15), (25, 15)], closed=False)
D2.wave(0, 15, 0, 5); D2.wave(25, 15, 25, 5)
lin(10, 13.5, 13, 13.5, 11.5, 22, dev=(0.14, 0))                # 3 +0,14
lin(13, 15, 25, 15, 19, 22)                                      # 12
lin(13, 13.5, 13, 15, 32, 14, vertical=True, dev=(0.1, -0.1))   # 1,5 ±0,1

# --- вид 3: повёрнутый на 30°, 1:1 ---
v3 = views.Add(const.vt_Normal); v3.X, v3.Y, v3.Scale, v3.Angle, v3.Name = 290, 95, 1.0, 30.0, "Б повёрнуто"
v3.Current = True; v3.Update()
D3 = Draw2D(v3); sym = D3.sym
D3.poly([(0, 0), (40, 0), (40, 16), (0, 16)])
lin(0, 16, 40, 16, 20, 28, tol="js9", dev=(0.031, -0.031), show_dev=False)   # 40js9
lin(40, 0, 40, 16, 52, 8, vertical=True, tol="H12", dev=(0.18, 0))           # 16H12(+0,18)

view.Current = True; view.Update()
doc.SaveAs(OUT)
doc.DocumentFrames.Item(0).ZoomPrevNextOrAll(const.ksZoomAll)
print("saved", OUT)
