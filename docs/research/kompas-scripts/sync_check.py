"""Обновление ссылок на размеры: сохранённые ссылки (Id + отпечаток) против текущего состояния чертежа. ✔
python sync_check.py — проверка на копии fixture: правка номинала/квалитета, удаление, пересоздание размера."""
import os, shutil, tempfile, time
from dims import *

TOL = 0.01   # мм, допуск совпадения геометрии привязки


def make_link(r):
    """Что хранить в .zit на каждую ссылку."""
    return dict(id=r["id"], view=r["view"], kind=r["kind"], anchor=[round(a, 4) for a in r["anchor"]],
                sign=r["sign"], nominal=r["nominal"], tolerance=r["tolerance"],
                upper=r["upper"], lower=r["lower"], deviation_on=r["deviation_on"], text=display(r))


def same_anchor(a, b):
    return len(a) == len(b) and all(abs(x - y) <= TOL for x, y in zip(a, b))


def sync(links, rows):
    """-> [(link, состояние, текущий размер | None)]; состояние: ok | changed | relinked | lost."""
    by_id = {r["id"]: r for r in rows}
    used = set(l["id"] for l in links if l["id"] in by_id)
    out = []
    for l in links:
        r = by_id.get(l["id"])
        if r is not None and r["kind"] != l["kind"]: r = None            # Id занят объектом другого типа — не наш
        state = "ok"
        if r is None:                                                    # запасной путь: вид + тип + геометрия привязки
            cand = [c for c in rows if c["id"] not in used and c["view"] == l["view"] and c["kind"] == l["kind"]
                    and same_anchor(c["anchor"], l["anchor"])]
            if len(cand) != 1: out.append((l, "lost", None)); continue
            r = cand[0]; used.add(r["id"]); state = "relinked"
        if display(r) != l["text"] and state == "ok": state = "changed"
        out.append((l, state, r))
    return out


if __name__ == "__main__":
    SRC = os.path.abspath(os.path.join(os.path.dirname(__file__), r"..\..\..\tests\fixtures\kompas\shaft-dims.cdw"))
    W = os.path.join(tempfile.gettempdir(), "zt-kompas-research", "sync-work.cdw")
    os.makedirs(os.path.dirname(W), exist_ok=True); shutil.copy(SRC, W)
    app, _ = connect(); app.HideMessage = 2
    doc = app.Documents.Open(W, False, True); links = [make_link(r) for r in read_dimensions(doc, False)]; doc.Close(0)

    doc = app.Documents.Open(W, False, False)
    d21 = cast(doc, api7.IKompasDocument2D1)
    views = cast(doc, api7.IKompasDocument2D).ViewsAndLayersManager.Views        # до GetObjectById!
    o = d21.GetObjectById(8589934629)                                             # Ø30k6 -> Ø32h8 (геометрия + квалитет)
    ld = cast(o, api7.ILineDimension); ld.Y1, ld.Y2 = 16, -16
    cast(o, api7.IDimensionText).Tolerance = "h8"; o.Update()
    o = d21.GetObjectById(8589934625)                                             # 50±0,2 -> 50 +0,3/-0,1 (только отклонения)
    cast(o, api7.IDimensionText).InitDeviations(0.3, -0.1); o.Update()
    d21.GetObjectById(8589934626).Delete()                                        # 150 удалён
    o = d21.GetObjectById(8589934623)                                             # 30 +0,1/-0,05 удалён и поставлен заново
    old = cast(o, api7.ILineDimension); p = (old.X1, old.Y1, old.X2, old.Y2, old.X3, old.Y3, old.Orientation); o.Delete()
    n = cast(cast(views.ViewByNumber(1), api7.IView), api7.ISymbols2DContainer).LineDimensions.Add()
    n.X1, n.Y1, n.X2, n.Y2, n.X3, n.Y3, n.Orientation = p
    cast(n, api7.IDimensionText).InitDeviations(0.2, 0); n.Update()
    doc.Save(); doc.Close(0)

    t0 = time.time(); doc = app.Documents.Open(W, False, True); t1 = time.time()
    rows = read_dimensions(doc, False); t2 = time.time(); doc.Close(0); t3 = time.time()
    for l, state, r in sync(links, rows):
        if state != "ok": print(f'  {state:<8} {l["text"]:<18} -> {display(r) if r else "—"}   (Id {l["id"]} -> {r["id"] if r else None})')
    print("без изменений:", sum(1 for x in sync(links, rows) if x[1] == "ok"), "из", len(links))
    print(f"цикл таймера: открыть скрыто {t1 - t0:.2f} c + прочитать {len(rows)} размеров {t2 - t1:.2f} c + закрыть {t3 - t2:.2f} c")
