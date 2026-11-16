"""Проверка устойчивости IDrawingObject1.Id: повторное открытие, сохранение, правка, удаление/добавление. ✔
Работает на копии fixture во временной папке."""
import os, shutil, tempfile, time
from dims import *

SRC = os.path.abspath(os.path.join(os.path.dirname(__file__), r"..\..\..\tests\fixtures\kompas\shaft-dims.cdw"))
W = os.path.join(tempfile.gettempdir(), "zt-kompas-research", "ids-work.cdw")
os.makedirs(os.path.dirname(W), exist_ok=True); shutil.copy(SRC, W)
app, _ = connect()
app.HideMessage = 2            # ksHideMessageNo — на вопросы отвечать «Нет»


def snap(path, visible=False, ro=True):
    t = time.time(); doc = app.Documents.Open(path, visible, ro); t1 = time.time()
    rows = read_dimensions(doc, with_rect=False); t2 = time.time()
    doc.Close(0)
    print(f"   open {t1 - t:.2f}c read {t2 - t1:.2f}c close {time.time() - t2:.2f}c")
    return {r["id"]: display(r) for r in rows}


a = snap(W); b = snap(W)
print("1. закрыть/открыть: Id те же:", a == b, len(a))

doc = app.Documents.Open(W, False, False)
d21 = cast(doc, api7.IKompasDocument2D1)
_ = cast(doc, api7.IKompasDocument2D).ViewsAndLayersManager.Views    # иначе GetObjectById -> None
ID_EDIT, ID_DEL = 8589934624, 8589934626           # 40h7 и 150
o = d21.GetObjectById(ID_EDIT); print("GetObjectById ->", o.DrawingObjectType, o.Reference)
ld = cast(o, api7.ILineDimension); ld.X2 = 72          # геометрия: 40 -> 42
t = cast(o, api7.IDimensionText); t.Tolerance = "h9"; print("update", o.Update())
print("delete 150:", d21.GetObjectById(ID_DEL).Delete(), "после удаления GetObjectById:", d21.GetObjectById(ID_DEL))
v = cast(cast(doc, api7.IKompasDocument2D).ViewsAndLayersManager.Views.ViewByNumber(1), api7.IView)
n = cast(v, api7.ISymbols2DContainer).LineDimensions.Add()
n.X1, n.Y1, n.X2, n.Y2, n.X3, n.Y3 = 0, -8, 120, -20, 60, -55; n.Update()
new_id = cast(n, api7.IDrawingObject1).Id
print("новый размер Id", new_id, "занял Id удалённого:", new_id == ID_DEL)
doc.Save(); doc.Close(0)
c = snap(W)
print("2. после правки+удаления+добавления+сохранения:")
for k in sorted(set(a) | set(c)):
    if a.get(k) != c.get(k): print("   ", k, a.get(k), "->", c.get(k))
print("   остальные Id без изменений:", all(a[k] == c[k] for k in a if k in c and k != ID_EDIT))
