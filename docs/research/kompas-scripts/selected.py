"""(Б) Размеры, выделенные пользователем в активном документе КОМПАС. ✔
python selected.py          — напечатать выделенные размеры активного чертежа
python selected.py --demo   — сам выделит два размера (проверка без пользователя), затем снимет выделение"""
import sys
from dims import *


def selected_dimensions(doc):
    """[(id, IDrawingObject)] — только размеры из выделенного; SelectedObjects: None | один объект | кортеж."""
    d21 = cast(doc, api7.IKompasDocument2D1)
    out = []
    for o in arr(d21.SelectionManager.SelectedObjects):
        o = api7.IDrawingObject(o)                      # элементы приходят как голый IDispatch
        if o.DrawingObjectType in DIM_TYPES:
            out.append((cast(o, api7.IDrawingObject1).Id, o))
    return out


if __name__ == "__main__":
    app, _ = connect()
    doc = app.ActiveDocument
    if doc is None or doc.DocumentType != 1: sys.exit("активный документ — не чертёж")
    d21 = cast(doc, api7.IKompasDocument2D1)
    if "--demo" in sys.argv:
        v = cast(cast(doc, api7.IKompasDocument2D).ViewsAndLayersManager.Views.ViewByNumber(1), api7.IView)
        sym = cast(v, api7.ISymbols2DContainer)
        sm = d21.SelectionManager
        print("select", sm.Select(sym.LineDimensions.LineDimension(1)), sm.Select(sym.DiametralDimensions.DiametralDimension(0)),
              sm.Select(cast(v, api7.IDrawingContainer).LineSegments.LineSegment(0)))
    rows = {r["id"]: r for r in read_dimensions(doc)}
    sel = selected_dimensions(doc)
    print("документ:", os.path.basename(doc.PathName), "выделено размеров:", len(sel))
    for i, o in sel:
        r = rows[i]; print("  ", i, "вид", r["view"], r["kind"], display(r), "rect", tuple(round(x, 1) for x in r["rect"]))
    if "--demo" in sys.argv:
        input_ = None
        import subprocess
        here = os.path.dirname(os.path.abspath(__file__))
        subprocess.run(["powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", os.path.join(SKILL, "kompas_shot.ps1"),
                        "-Out", os.path.join(here, "shot-selected.png")], capture_output=True)
        print("unselect", d21.SelectionManager.UnselectAll(), "changed", doc.Changed)
