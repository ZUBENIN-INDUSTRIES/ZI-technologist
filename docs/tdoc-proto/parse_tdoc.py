"""Прототип парсера файлов .tdoc (Timeline 2013, САПР ТП по ЕСТД).

Только анализ формата данных (без декомпиляции Timeline).
Зависимость: olefile (pip install --user olefile).

Использование:
    python parse_tdoc.py file.tdoc [-o out.json] [--extract DIR] [--raw]
    python parse_tdoc.py DIR --outdir OUTDIR      # все *.tdoc в DIR рекурсивно

Структура результата (JSON):
    file, version, schema{classes,truncated_at}, attachments[], warnings[],
    tp      — удобное представление ТП (шапка, операции, переходы, оснащение ...),
    tree    — полное дерево объектов (class, id, attrs, children).
"""
import sys, os, re, struct, uuid, json, glob, datetime, argparse, hashlib

try:
    import olefile
except ImportError:  # user-site при запуске python -I
    sys.path.append(os.path.join(os.environ.get('APPDATA', ''), 'Python',
                                 'Python%d%d' % sys.version_info[:2], 'site-packages'))
    import olefile

# ---------------------------------------------------------------- примитивы

class Reader:
    def __init__(self, d, p=0):
        self.d, self.p = d, p

    def u8(self):
        v = self.d[self.p]; self.p += 1; return v

    def u16(self):
        v = struct.unpack_from('<H', self.d, self.p)[0]; self.p += 2; return v

    def i32(self):
        v = struct.unpack_from('<i', self.d, self.p)[0]; self.p += 4; return v

    def f64(self):
        v = struct.unpack_from('<d', self.d, self.p)[0]; self.p += 8; return v

    def guid(self):
        # Порядок байт как у System.Guid(byte[]) / bytes_le
        v = str(uuid.UUID(bytes_le=bytes(self.d[self.p:self.p + 16]))); self.p += 16; return v

    def s8(self):
        """Строка ANSI cp1251: int32 длина в байтах + байты, без терминатора."""
        n = self.i32()
        if not 0 <= n <= len(self.d) - self.p:
            raise ValueError('bad s8 length %d at 0x%x' % (n, self.p - 4))
        v = bytes(self.d[self.p:self.p + n]).decode('cp1251', 'replace'); self.p += n; return v

    def s16(self):
        """Строка UTF-16LE: int32 длина в БАЙТАХ, включая терминатор 00 00."""
        n = self.i32()
        if not 0 <= n <= len(self.d) - self.p:
            raise ValueError('bad s16 length %d at 0x%x' % (n, self.p - 4))
        v = bytes(self.d[self.p:self.p + n]).decode('utf-16-le').rstrip('\x00'); self.p += n; return v


# ---------------------------------------------------------------- META/CLASSES

TYPE_NAMES = {   # GUID типа атрибута -> условное имя (определено по использованию)
    'ebccc6fd-008c-4ee3-bc11-e9ab273bbacf': 'string',
    '6be180ac-f754-4af7-8204-4aaacfc9563a': 'integer',
    'afd19918-c660-49ca-9106-b1fff2aa472b': 'measure',     # double + ЕИ
    '9e71bfc7-b9fd-4452-94b0-caea92a457a4': 'date',
    '5412c8ae-f1f9-4f53-9100-ed20554f0425': 'boolean',
    '2d9ab7fd-9ff1-4f15-baf5-5f394f7cb7b5': 'text',        # многострочный текст со спецсимволами
    '098f3c81-4bdb-4f22-a9e0-0c872c456cf5': 'file',        # ссылка на вложение ATTACH
    '3b5b2c58-8bdd-4a59-9697-5fbd81322161': 'object_list', # список GUID объектов
    '51042db0-61a3-4479-9871-c8606046faf9': 'size_struct', # VT_STREAM (66), не расшифрован
}

# Классы, чьё описание не попало в META/CLASSES (поток обрезан Timeline на 131070 байт)
EXTRA_CLASSES = {
    'cfc1649b-1731-f710-9898-7a74f6fd1e92': 'root',
}

_IDENT = re.compile(rb'[A-Za-z_0-9][A-Za-z0-9_]*$')


def _ident_end(d, p):
    if p + 4 > len(d):
        return None
    n = struct.unpack_from('<i', d, p)[0]
    if 1 <= n <= 64 and _IDENT.match(d[p + 4:p + 4 + n]):
        return p + 4 + n
    return None


def _member_start(d, p):
    if p + 2 > len(d):
        return False
    k = struct.unpack_from('<H', d, p)[0]
    if k == 1:
        return _ident_end(d, p + 2) is not None
    if k == 0:
        q = _ident_end(d, p + 18)
        if q is None or q + 9 > len(d) or d[q] > 1:
            return False
        gl = struct.unpack_from('<i', d, q + 1)[0]
        if not 0 <= gl <= 300 or q + 9 + gl > len(d):
            return False
        return 0 <= struct.unpack_from('<i', d, q + 5 + gl)[0] <= 10
    return False


def _class_start(d, p):
    q = _ident_end(d, p)
    if q is None or q + 5 > len(d) or d[q] != 0:
        return False
    n = struct.unpack_from('<i', d, q + 1)[0]
    if not 0 <= n <= 200 or any(b < 0x20 for b in d[q + 5:q + 5 + n]):
        return False
    p2 = q + 5 + n + 16 + 8 + 16
    if p2 + 6 > len(d):
        return False
    cnt = struct.unpack_from('<i', d, p2)[0]
    return 0 <= cnt <= 500 and (cnt == 0 or struct.unpack_from('<H', d, p2 + 4)[0] in (0, 1))


def _class_end(d, p):
    if p + 4 > len(d):
        return False
    n = struct.unpack_from('<i', d, p)[0]
    if not 0 <= n <= 100:
        return False
    q = p + 4
    for _ in range(n):
        q = _ident_end(d, q)
        if q is None:
            return False
    return _class_start(d, q)


def _resync(d, p, last):
    """Хвост атрибута зависит от типа (ЕИ, точность, свойства) — ищем начало следующего элемента."""
    for q in range(p, min(p + 4000, len(d) - 4)):
        if (_class_end(d, q) if last else _member_start(d, q)):
            return q
    raise ValueError('resync failed at 0x%x' % p)


def parse_classes(d):
    r = Reader(d)
    res = {'name': r.s16(), 'guid': r.guid(), 'groups': {}, 'classes': [], 'truncated_at': None}
    for _ in range(r.i32()):
        n = r.s16(); t = r.s16()
        res['groups'][n] = {'title': t, 'classes': [r.s16() for _ in range(r.i32())]}
    nc = r.i32()
    res['class_count'] = nc
    for ci in range(nc):
        c = None
        try:
            c = {'name': r.s8(), 'flag': r.u8(), 'title': r.s8(), 'guid': r.guid(),
                 'flags1': r.i32(), 'flags2': r.i32(), 'parent': r.guid(), 'members': []}
            nm = r.i32()
            for mi in range(nm):
                last = mi == nm - 1
                k = r.u16()
                if k == 1:                       # унаследованный член: только имя
                    c['members'].append({'inherited': r.s8()}); continue
                if k != 0:
                    raise ValueError('member kind %d' % k)
                m = {'guid': r.guid(), 'name': r.s8(), 'a': r.u8(), 'group': r.s8(), 'kind': r.i32()}
                if m['kind'] == 1:               # метод (VBScript)
                    m['code'] = r.s8()
                else:                            # 0 = атрибут, 2 = вычисляемый (getter)
                    m['aux'] = r.s8()            # диапазон "min\r\nmax\r\nшаг", список значений или имя getter
                    if m['kind'] == 0:
                        m['b'] = r.u8()
                    m['title'] = r.s8(); m['semantic'] = r.s8(); m['type'] = r.guid()
                    m['type_name'] = TYPE_NAMES.get(m['type'], m['type'])
                p0 = r.p; r.p = _resync(d, r.p, last); m['tail_len'] = r.p - p0
                c['members'].append(m)
            c['children'] = [r.s8() for _ in range(r.i32())]   # допустимые дочерние классы
            res['classes'].append(c)
        except (ValueError, IndexError, struct.error):
            res['truncated_at'] = ci
            if c and c.get('guid'):            # частично прочитанный класс: члены до обрыва годятся
                c['truncated'] = True
                c['children'] = []
                res['classes'].append(c)
            break
    return res


def build_names(schema):
    cls, attrs = dict(EXTRA_CLASSES), {}
    for c in schema['classes']:
        cls[c['guid']] = c['name']
        for m in c['members']:
            if 'guid' in m:
                attrs[m['guid']] = {'class': c['name'], 'name': m['name'], 'title': m.get('title'),
                                    'type': m.get('type_name'), 'kind': m.get('kind')}
    return cls, attrs


# ---------------------------------------------------------------- значения

OLE_EPOCH = datetime.datetime(1899, 12, 30)
EMPTY_DATE = -109205.0          # 1601-01-01 — «пустая» дата Timeline
SPECIAL = {'61': '⌀', '59': '±'}   # #61 = ⌀, #59 = ± (подтверждено по PDF); прочие коды — не известны


def decode_special(s):
    """Спецсимволы Timeline: '#' + 2 цифры = символ шрифта SDISymbols."""
    return re.sub(r'#(\d\d)', lambda m: SPECIAL.get(m.group(1), m.group(0)), s)


def ole_date(x):
    if x == EMPTY_DATE or x == 0:
        return None
    try:
        return (OLE_EPOCH + datetime.timedelta(days=x)).date().isoformat()
    except OverflowError:
        return None


def decode_value(vt, b, tname):
    """b — байты значения после поля VT (u16)."""
    if vt == 8:      # VT_BSTR, но в cp1251 с int32 длиной
        n = struct.unpack_from('<i', b)[0]
        return bytes(b[4:4 + n]).decode('cp1251', 'replace')
    if vt == 3:      # VT_I4
        return struct.unpack_from('<i', b)[0]
    if vt == 11:     # VT_BOOL (0xFFFF = true)
        return struct.unpack_from('<h', b)[0] != 0
    if vt == 5:      # VT_R8
        x = struct.unpack_from('<d', b)[0]
        return ole_date(x) if tname == 'date' else x
    if vt == 7:      # VT_DATE
        return ole_date(struct.unpack_from('<d', b)[0])
    if vt == 0 and tname == 'object_list':   # u16 0, int32 n, n*GUID
        n = struct.unpack_from('<i', b, 2)[0]
        return [str(uuid.UUID(bytes_le=bytes(b[6 + 16 * i:22 + 16 * i]))) for i in range(n)]
    if vt == 9:      # 'file' — значение пустое, смысл в поле ref
        return None
    return {'vt': vt, 'raw': bytes(b).hex()}


# ---------------------------------------------------------------- DATA/OBJECTS

def parse_objects(d, cls_names, attr_names, warnings):
    r = Reader(d)
    nobj = r.i32(); npair = r.i32()
    pairs = [(r.guid(), r.guid()) for _ in range(npair)]   # (дочерний, родитель) в порядке отображения
    objs, order = {}, []
    while r.p < len(d):
        cg = r.guid(); size = r.i32(); end = r.p + size
        oid = r.guid(); owner = r.s8()
        attrs, attr_meta = {}, {}
        for _ in range(r.i32()):
            ag = r.guid(); asz = r.i32(); aend = r.p + asz
            tg = r.guid(); aown = r.s8(); ref = r.s8()
            z1 = r.i32(); z2 = r.i32(); m2 = r.i32(); vt = r.u16()
            if (z1, z2, m2) != (0, 0, -2):
                warnings.append('attr %s: unusual header %d %d %d' % (ag, z1, z2, m2))
            meta = attr_names.get(ag)
            tname = TYPE_NAMES.get(tg, tg)
            key = meta['name'] if meta else ag
            v = decode_value(vt, d[r.p:aend], tname)
            if tname == 'file':
                v = {'file': ref}
            elif ref:
                v = {'ref': ref, 'value': v}
            attrs[key] = v
            attr_meta[key] = {'type': tname, 'title': meta['title'] if meta else None}
            r.p = aend
        if r.p != end:
            warnings.append('object %s: %d trailing bytes' % (oid, end - r.p))
        r.p = end
        objs[oid] = {'class': cls_names.get(cg, cg), 'class_guid': cg, 'id': oid,
                     'attrs': attrs, '_meta': attr_meta, 'children': []}
        order.append(oid)
    if len(objs) != nobj:
        warnings.append('object count %d != header %d' % (len(objs), nobj))
    child_ids = set()
    for c, p in pairs:
        if p in objs and c in objs:
            objs[p]['children'].append(c); child_ids.add(c)
        else:
            warnings.append('dangling pair %s -> %s' % (c, p))
    roots = [o for o in order if o not in child_ids]
    return objs, roots


# ---------------------------------------------------------------- прочие потоки

def parse_version(d):
    r = Reader(d)
    return {'format': r.i32(), 'x': r.i32(), 'y': r.u16(), 'id': r.s16()}


def parse_attachment(d):
    r = Reader(d)
    name = r.s16(); size = r.i32()
    data = bytes(d[r.p:r.p + size])
    fmt = ('jpeg' if data[:3] == b'\xff\xd8\xff' else 'png' if data[:8] == b'\x89PNG\r\n\x1a\n'
           else 'bmp' if data[:2] == b'BM' else 'emf' if data[40:44] == b' EMF' else 'unknown')
    return name, data, fmt


def fix_mojibake(s):
    """Часть имён файлов сохранена как UTF-8, прочитанный в cp1251 ('Р¤СЂР°...')."""
    try:
        t = s.encode('cp1251').decode('utf-8')
        return t if t != s else None
    except (UnicodeEncodeError, UnicodeDecodeError):
        return None


# ---------------------------------------------------------------- удобный вид ТП

def _clean(a, decode=True):
    out = {}
    for k, v in a.items():
        if v in ('', None, [], 0, 0.0, False) and k not in ('count',):
            continue
        if isinstance(v, str) and decode:
            v = decode_special(v)
        out[k] = v
    return out


def build_tp(objs, roots, attachments_by_name):
    tp = {}
    techs = [o for o in objs.values() if o['class'] in ('technology', 'single_technology')]
    if not techs:
        return tp
    t = techs[0]
    tp['header'] = _clean(t['attrs'])
    tp['class'] = t['class']
    tp['reports'], tp['operations'], tp['workpieces'], tp['other'] = [], [], [], []
    for cid in t['children']:
        c = objs[cid]
        if c['class'] == 'report':
            tp['reports'].append(dict(_clean(c['attrs'], False), id=cid))
        elif c['class'] == 'operation':
            op = {'id': cid, 'attrs': _clean(c['attrs']), 'hardware': [], 'workers': [], 'steps': [],
                  'tooling': [], 'materials': [], 'sketches': [], 'other': []}
            ur = c['attrs'].get('unused_reports') or []
            op['unused_reports'] = [objs[g]['attrs'].get('name', g) if g in objs else g for g in ur]
            op['attrs'].pop('unused_reports', None)
            for sid in c['children']:
                s = objs[sid]
                cl = s['class']
                if cl == 'hardware':
                    op['hardware'].append(_clean(s['attrs']))
                elif cl == 'worker':
                    op['workers'].append(_clean(s['attrs']))
                elif cl == 'step':
                    st = {'attrs': _clean(s['attrs']), 'tooling': [], 'other': []}
                    for x in s['children']:
                        xo = objs[x]
                        if xo['class'] in ('tool', 'adapter', 'protect_tool', 'material'):
                            st['tooling'].append(dict(_clean(xo['attrs']), _class=xo['class']))
                        else:
                            st['other'].append({'class': xo['class'], 'attrs': _clean(xo['attrs'])})
                    op['steps'].append(st)
                elif cl in ('tool', 'adapter', 'protect_tool'):
                    op['tooling'].append(dict(_clean(s['attrs']), _class=cl))
                elif cl == 'material':
                    op['materials'].append(_clean(s['attrs']))
                elif cl in ('sketch', 'document', 'drawing'):
                    f = (s['attrs'].get('file') or {}).get('file')
                    op['sketches'].append({'caption': s['attrs'].get('caption'), 'file': f,
                                           'attachment': attachments_by_name.get(f)})
                else:
                    op['other'].append({'class': cl, 'attrs': _clean(s['attrs'])})
            tp['operations'].append(op)
        elif c['class'] == 'workpiece':
            tp['workpieces'].append(_clean(c['attrs']))
        else:
            tp['other'].append({'class': c['class'], 'attrs': _clean(c['attrs'])})
    return tp


def to_tree(objs, oid, raw):
    o = objs[oid]
    n = {'class': o['class'], 'id': oid,
         'attrs': o['attrs'] if raw else _clean(o['attrs'], False)}
    if o['class'] not in [v for v in EXTRA_CLASSES.values()] and o['class'] == o['class_guid']:
        n['unknown_class'] = True
    n['children'] = [to_tree(objs, c, raw) for c in o['children']]
    return n


def check_order(objs, warnings):
    for o in objs.values():
        nums = [objs[c]['attrs'].get('numstep') for c in o['children'] if objs[c]['class'] == 'step']
        if nums and all(isinstance(x, str) and x.isdigit() for x in nums):
            if [int(x) for x in nums] != sorted(int(x) for x in nums):
                warnings.append('steps of %s not in numstep order: %s' % (o['id'], nums))
        idx = [objs[c]['attrs'].get('indexoper') for c in o['children'] if objs[c]['class'] == 'operation']
        if idx and all(isinstance(x, str) and x.isdigit() for x in idx):
            if [int(x) for x in idx] != sorted(int(x) for x in idx):
                warnings.append('operations of %s not in indexoper order: %s' % (o['id'], idx))


# ---------------------------------------------------------------- главный вход

def parse_tdoc(path, extract_dir=None, raw=False):
    ole = olefile.OleFileIO(path)
    warnings = []
    streams = {'/'.join(e): ole.get_size('/'.join(e)) for e in ole.listdir()}
    res = {'file': os.path.abspath(path), 'streams': streams}
    res['version'] = parse_version(ole.openstream('META/VERSION').read())
    schema = parse_classes(ole.openstream('META/CLASSES').read())
    if schema['truncated_at'] is not None:
        warnings.append('META/CLASSES truncated: %d of %d classes parsed' %
                        (schema['truncated_at'], schema['class_count']))
    cls_names, attr_names = build_names(schema)
    res['schema'] = {'classes': len(schema['classes']), 'declared': schema['class_count'],
                     'truncated_at': schema['truncated_at']}
    # вложения
    atts, by_name = [], {}
    for e in ole.listdir():
        if e[0] == 'ATTACH':
            name, data, fmt = parse_attachment(ole.openstream(e).read())
            a = {'stream': '/'.join(e), 'name': name, 'size': len(data), 'format': fmt,
                 'sha1': hashlib.sha1(data).hexdigest()}
            fx = fix_mojibake(name)
            if fx:
                a['name_fixed'] = fx
            if extract_dir:
                os.makedirs(extract_dir, exist_ok=True)
                safe = re.sub(r'[\\/:*?"<>|]', '_', fx or name)
                with open(os.path.join(extract_dir, e[1] + '_' + safe), 'wb') as f:
                    f.write(data)
            atts.append(a); by_name[name] = a['stream']
    res['attachments'] = atts
    objs, roots = parse_objects(ole.openstream('DATA/OBJECTS').read(), cls_names, attr_names, warnings)
    check_order(objs, warnings)
    for o in objs.values():
        if o['class'] == 'sketch':
            f = (o['attrs'].get('file') or {}).get('file')
            if f and f not in by_name:
                warnings.append('sketch file not found in ATTACH: %s' % f)
    res['tp'] = build_tp(objs, roots, by_name)
    res['tree'] = [to_tree(objs, r_, raw) for r_ in roots]
    res['warnings'] = warnings
    ole.close()
    return res


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('path')
    ap.add_argument('-o', '--out')
    ap.add_argument('--outdir')
    ap.add_argument('--extract')
    ap.add_argument('--raw', action='store_true', help='не убирать пустые атрибуты в tree')
    a = ap.parse_args()
    sys.stdout.reconfigure(encoding='utf-8')
    if os.path.isdir(a.path):
        files = sorted(glob.glob(os.path.join(a.path, '**', '*.tdoc'), recursive=True))
        for f in files:
            rel = os.path.relpath(f, a.path).replace(os.sep, '__')
            res = parse_tdoc(f, raw=a.raw)
            out = os.path.join(a.outdir or '.', rel[:-5] + '.json')
            with open(out, 'w', encoding='utf-8') as w:
                json.dump(res, w, ensure_ascii=False, indent=1)
            tp = res['tp']
            print('%-28s objs-ok ops=%2d steps=%3d att=%d warn=%d -> %s' % (
                rel, len(tp.get('operations', [])),
                sum(len(o['steps']) for o in tp.get('operations', [])),
                len(res['attachments']), len(res['warnings']), out))
            for w_ in res['warnings']:
                print('    !', w_)
    else:
        res = parse_tdoc(a.path, a.extract, a.raw)
        s = json.dumps(res, ensure_ascii=False, indent=1)
        if a.out:
            open(a.out, 'w', encoding='utf-8').write(s)
        else:
            print(s)


if __name__ == '__main__':
    main()
