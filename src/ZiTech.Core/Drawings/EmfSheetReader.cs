using System.Buffers.Binary;
using System.Text;

namespace ZiTech.Core.Drawings;

/// <summary>
/// Разбор EMF, которым КОМПАС сохраняет лист (<c>SaveAsToRasterFormat</c>, формат 17), в <see cref="SheetVector"/>.
/// КОМПАС пишет только простое: перья (<c>CREATEPEN</c>), отрезки (<c>MOVETOEX</c>/<c>LINETO</c> — дуги и штрихи уже
/// разбиты), заливки областей (<c>FILLRGN</c> — стрелки и подложки надписей) и знаки текста (<c>EXTTEXTOUTW</c>
/// под мировым преобразованием). Ломаные и многоугольники (<c>POLYLINE</c>, <c>POLYGON</c> и 16-битные) тоже читаются.
/// Координаты EMF — пиксели экспорта: <c>px = поле + (x − gx1)·k</c>, <c>py = поле + (gy2 − y)·k</c>,
/// <c>k = dpi / 25,4</c>, поле = <c>round(0,5 мм · k)</c> (проверено на 100…1200 dpi).
/// </summary>
public static class EmfSheetReader
{
    private const double MmPerInch = 25.4;
    /// <summary>Поле вокруг габарита документа в экспорте КОМПАС, мм.</summary>
    public const double MarginMm = 0.5;

    /// <summary>Это EMF (запись заголовка и подпись « EMF»).</summary>
    public static bool IsEmf(ReadOnlySpan<byte> data) =>
        data.Length >= 88 && U32(data, 0) == 1 && U32(data, 40) == 0x464D4520;

    /// <summary>Поле в пикселях экспорта при разрешении <paramref name="dpi"/>.</summary>
    public static double MarginPx(double dpi) => Math.Round(MarginMm * dpi / MmPerInch);

    /// <summary>
    /// Разобрать EMF листа. <paramref name="gabarit"/> и <paramref name="dpi"/> — те, с которыми лист экспортирован.
    /// Не EMF или повреждён — <see cref="InvalidDataException"/>.
    /// </summary>
    public static SheetVector Read(byte[] data, RectMm gabarit, double dpi)
    {
        if (dpi <= 0) throw new ArgumentOutOfRangeException(nameof(dpi));
        if (!IsEmf(data)) throw new InvalidDataException("Это не EMF.");
        return new Reader(data, gabarit, dpi).Run();
    }

    private static uint U32(ReadOnlySpan<byte> d, int at) => BinaryPrimitives.ReadUInt32LittleEndian(d[at..]);
    private static int I32(ReadOnlySpan<byte> d, int at) => BinaryPrimitives.ReadInt32LittleEndian(d[at..]);
    private static short I16(ReadOnlySpan<byte> d, int at) => BinaryPrimitives.ReadInt16LittleEndian(d[at..]);
    private static float F32(ReadOnlySpan<byte> d, int at) => BinaryPrimitives.ReadSingleLittleEndian(d[at..]);

    /// <summary>Преобразование GDI: <c>x' = x·M11 + y·M21 + Dx</c>, <c>y' = x·M12 + y·M22 + Dy</c>.</summary>
    private readonly record struct Xform(double M11, double M12, double M21, double M22, double Dx, double Dy)
    {
        public static readonly Xform Identity = new(1, 0, 0, 1, 0, 0);
        public bool IsIdentity => M11 == 1 && M12 == 0 && M21 == 0 && M22 == 1 && Dx == 0 && Dy == 0;
        public (double X, double Y) Apply(double x, double y) => (x * M11 + y * M21 + Dx, x * M12 + y * M22 + Dy);
        /// <summary>Сначала <paramref name="a"/>, потом <paramref name="b"/>.</summary>
        public static Xform Multiply(Xform a, Xform b) => new(
            a.M11 * b.M11 + a.M12 * b.M21, a.M11 * b.M12 + a.M12 * b.M22,
            a.M21 * b.M11 + a.M22 * b.M21, a.M21 * b.M12 + a.M22 * b.M22,
            a.Dx * b.M11 + a.Dy * b.M21 + b.Dx, a.Dx * b.M12 + a.Dy * b.M22 + b.Dy);
    }

    private readonly record struct Pen(double WidthPx, int Rgb, bool Visible);
    private readonly record struct Brush(int Rgb, bool Visible);

    private sealed class State
    {
        public Xform World = Xform.Identity;
        public Pen Pen = new(1, 0, true);
        public Brush Brush = new(0xFFFFFF, true);
        public VectorFont? Font;
        public int TextRgb;
        public uint TextAlign;
        public State Clone() => (State)MemberwiseClone();
    }

    private sealed class Reader(byte[] data, RectMm gabarit, double dpi)
    {
        private const uint StockFlag = 0x80000000;
        private const uint TaBaseline = 24;

        private readonly double _k = dpi / MmPerInch;
        private readonly double _margin = MarginPx(dpi);
        private readonly double _gx = Math.Min(gabarit.X1, gabarit.X2);
        private readonly double _gyTop = Math.Max(gabarit.Y1, gabarit.Y2);
        private readonly List<VectorItem> _items = [];
        private readonly Dictionary<uint, object> _objects = [];
        private readonly Stack<State> _saved = new();
        private readonly List<double> _path = [];
        private State _s = new();
        private (double X, double Y) _cur;
        private Pen _pathPen;

        public SheetVector Run()
        {
            var pos = 0;
            var ended = false;
            while (!ended && pos + 8 <= data.Length)
            {
                var type = U32(data, pos);
                var size = (long)U32(data, pos + 4);
                if (size < 8 || size % 4 != 0 || pos + size > data.Length)
                    throw new InvalidDataException("EMF повреждён: неверная длина записи.");
                Record(type, data.AsSpan(pos, (int)size));
                ended = type == 14;         // EMR_EOF
                pos += (int)size;
            }
            if (!ended) throw new InvalidDataException("EMF повреждён: файл обрывается.");
            Flush();
            return new SheetVector(gabarit, MarginMm, _items);
        }

        private double X(double px) => _gx + (px - _margin) / _k;
        private double Y(double py) => _gyTop - (py - _margin) / _k;

        private (double X, double Y) Device(double lx, double ly) => _s.World.IsIdentity ? (lx, ly) : _s.World.Apply(lx, ly);

        private void Flush()
        {
            if (_path.Count >= 4 && _pathPen.Visible)
                _items.Add(new VectorLine([.. _path], Math.Max(1, _pathPen.WidthPx) / _k, _pathPen.Rgb));
            _path.Clear();
        }

        private void MoveTo(double lx, double ly)
        {
            Flush();
            _cur = Device(lx, ly);
        }

        private void LineTo(double lx, double ly)
        {
            if (_path.Count == 0)
            {
                _pathPen = _s.Pen;
                _path.Add(X(_cur.X));
                _path.Add(Y(_cur.Y));
            }
            _cur = Device(lx, ly);
            _path.Add(X(_cur.X));
            _path.Add(Y(_cur.Y));
        }

        private void Record(uint type, ReadOnlySpan<byte> r)
        {
            switch (type)
            {
                case 27 when r.Length >= 16: MoveTo(I32(r, 8), I32(r, 12)); break;                 // MOVETOEX
                case 54 when r.Length >= 16: LineTo(I32(r, 8), I32(r, 12)); break;                 // LINETO
                case 4 or 87: Poly(r, wide: type == 4, closed: false, fill: false, to: false); break;   // POLYLINE(16)
                case 6 or 89: Poly(r, wide: type == 6, closed: false, fill: false, to: true); break;    // POLYLINETO(16)
                case 3 or 86: Poly(r, wide: type == 3, closed: true, fill: true, to: false); break;     // POLYGON(16)
                case 7 or 90: PolyPoly(r, wide: type == 7, polygon: false); break;                 // POLYPOLYLINE(16)
                case 8 or 91: PolyPoly(r, wide: type == 8, polygon: true); break;                  // POLYPOLYGON(16)
                case 61: ClosePath(); break;                                                       // CLOSEFIGURE
                case 71: FillRgn(r); break;
                case 84: TextOut(r); break;
                case 35 when r.Length >= 32: Flush(); _s.World = ReadXform(r, 8); break;            // SETWORLDTRANSFORM
                case 36 when r.Length >= 36:                                                       // MODIFYWORLDTRANSFORM
                    Flush();
                    var x = ReadXform(r, 8);
                    _s.World = U32(r, 32) switch
                    {
                        1 => Xform.Identity,
                        2 => Xform.Multiply(x, _s.World),
                        3 => Xform.Multiply(_s.World, x),
                        4 => x,
                        _ => _s.World,
                    };
                    break;
                case 33: _saved.Push(_s.Clone()); break;                                           // SAVEDC
                case 34: Flush(); if (_saved.Count > 0) _s = _saved.Pop(); break;                  // RESTOREDC
                case 22 when r.Length >= 12: _s.TextAlign = U32(r, 8); break;
                case 24 when r.Length >= 12: _s.TextRgb = Rgb(U32(r, 8)); break;
                case 38 when r.Length >= 28:                                                       // CREATEPEN
                    _objects[U32(r, 8)] = new Pen(I32(r, 16), Rgb(U32(r, 24)), (U32(r, 12) & 0xF) != 5);
                    break;
                case 95 when r.Length >= 44:                                                       // EXTCREATEPEN
                    _objects[U32(r, 8)] = new Pen(U32(r, 32), Rgb(U32(r, 40)), (U32(r, 28) & 0xF) != 5);
                    break;
                case 39 when r.Length >= 24:                                                       // CREATEBRUSHINDIRECT
                    _objects[U32(r, 8)] = new Brush(Rgb(U32(r, 16)), U32(r, 12) != 1);
                    break;
                case 82 when r.Length >= 104: _objects[U32(r, 8)] = ReadFont(r); break;            // EXTCREATEFONTINDIRECTW
                case 37 when r.Length >= 12: Select(U32(r, 8)); break;
                case 40 when r.Length >= 12: _objects.Remove(U32(r, 8)); break;
            }
        }

        private static int Rgb(uint colorRef) =>
            (int)(((colorRef & 0xFF) << 16) | (colorRef & 0xFF00) | ((colorRef >> 16) & 0xFF));

        private static Xform ReadXform(ReadOnlySpan<byte> r, int at) =>
            new(F32(r, at), F32(r, at + 4), F32(r, at + 8), F32(r, at + 12), F32(r, at + 16), F32(r, at + 20));

        private void Select(uint handle)
        {
            if ((handle & StockFlag) != 0)
            {
                switch (handle & 0xFF)
                {
                    case 0: _s.Brush = new Brush(0xFFFFFF, true); break;
                    case 1: _s.Brush = new Brush(0xC0C0C0, true); break;
                    case 2: _s.Brush = new Brush(0x808080, true); break;
                    case 3: _s.Brush = new Brush(0x404040, true); break;
                    case 4: _s.Brush = new Brush(0, true); break;
                    case 5: _s.Brush = new Brush(0, false); break;
                    case 6: Flush(); _s.Pen = new Pen(1, 0xFFFFFF, true); break;
                    case 7: Flush(); _s.Pen = new Pen(1, 0, true); break;
                    case 8: Flush(); _s.Pen = new Pen(1, 0, false); break;
                    case >= 10 and <= 17: _s.Font = null; break;
                }
                return;
            }
            if (!_objects.TryGetValue(handle, out var o)) return;
            switch (o)
            {
                case Pen p: if (p != _s.Pen) Flush(); _s.Pen = p; break;
                case Brush b: _s.Brush = b; break;
                case VectorFont f: _s.Font = f; break;
            }
        }

        private VectorFont ReadFont(ReadOnlySpan<byte> r)
        {
            // LOGFONTW с 12-го байта записи: высота, ширина, наклон строки, наклон знака, вес, курсив…, имя (32 знака UTF-16)
            var height = I32(r, 12);
            var width = I32(r, 16);
            var weight = I32(r, 28);
            var italic = r[32] != 0;
            var face = Encoding.Unicode.GetString(r.Slice(40, 64));
            var end = face.IndexOf('\0');
            if (end >= 0) face = face[..end];
            return new VectorFont(face, height / _k, Math.Abs(width) / _k, italic, weight, I32(r, 20) / 10.0);
        }

        private void ClosePath()
        {
            if (_path.Count < 4) return;
            _path.Add(_path[0]);
            _path.Add(_path[1]);
        }

        private void Poly(ReadOnlySpan<byte> r, bool wide, bool closed, bool fill, bool to)
        {
            if (r.Length < 28) return;
            var n = (int)Math.Min(U32(r, 24), int.MaxValue);
            var step = wide ? 8 : 4;
            if (n <= 0 || 28L + (long)n * step > r.Length) return;
            ReadPoints(r, 28, n, wide, out var pts, out var last);
            if (to)
            {
                if (_path.Count == 0) { _pathPen = _s.Pen; _path.Add(X(_cur.X)); _path.Add(Y(_cur.Y)); }
                _path.AddRange(pts);
                _cur = last;
                return;
            }
            Flush();
            Emit(pts, closed, fill);
        }

        private void PolyPoly(ReadOnlySpan<byte> r, bool wide, bool polygon)
        {
            if (r.Length < 32) return;
            var polys = (int)Math.Min(U32(r, 24), 1 << 20);
            var total = (int)Math.Min(U32(r, 28), int.MaxValue);
            var step = wide ? 8 : 4;
            var at = 32 + polys * 4;
            if (polys <= 0 || at + (long)total * step > r.Length) return;
            Flush();
            for (var i = 0; i < polys; i++)
            {
                var n = (int)Math.Min(U32(r, 32 + i * 4), int.MaxValue);
                if (n <= 0 || at + (long)n * step > r.Length) return;
                ReadPoints(r, at, n, wide, out var pts, out _);
                Emit(pts, polygon, polygon);
                at += n * step;
            }
        }

        private void ReadPoints(ReadOnlySpan<byte> r, int at, int n, bool wide, out double[] pts, out (double X, double Y) last)
        {
            pts = new double[n * 2];
            last = default;
            for (var i = 0; i < n; i++)
            {
                var (lx, ly) = wide ? (I32(r, at + i * 8), I32(r, at + i * 8 + 4)) : (I16(r, at + i * 4), I16(r, at + i * 4 + 2));
                last = Device(lx, ly);
                pts[i * 2] = X(last.X);
                pts[i * 2 + 1] = Y(last.Y);
            }
        }

        private void Emit(double[] pts, bool closed, bool fill)
        {
            if (pts.Length < 4) return;
            if (fill && _s.Brush.Visible && pts.Length >= 6) _items.Add(new VectorFill([], pts, _s.Brush.Rgb));
            if (!_s.Pen.Visible) return;
            if (closed) pts = [.. pts, pts[0], pts[1]];
            _items.Add(new VectorLine(pts, Math.Max(1, _s.Pen.WidthPx) / _k, _s.Pen.Rgb));
        }

        private void FillRgn(ReadOnlySpan<byte> r)
        {
            // Bounds(16) cbRgnData ihBrush, затем RGNDATAHEADER(32): dwSize, iType, nCount, nRgnSize, rcBound — и прямоугольники
            if (r.Length < 64) return;
            Flush();
            var size = U32(r, 24);
            var brush = U32(r, 28);
            var count = (int)Math.Min(U32(r, 40), int.MaxValue);
            if (count <= 0 || size < 32 || 64L + (long)count * 16 > r.Length) return;
            var b = (brush & StockFlag) != 0
                ? (brush & 0xFF) switch { 0 => new Brush(0xFFFFFF, true), 4 => new Brush(0, true), 5 => new Brush(0, false), _ => new Brush(0x808080, true) }
                : _objects.TryGetValue(brush, out var o) && o is Brush found ? found : new Brush(0, true);
            if (!b.Visible) return;
            var rects = new double[count * 4];
            for (var i = 0; i < count; i++)
            {
                var at = 64 + i * 16;
                var (x1, y1) = Device(I32(r, at), I32(r, at + 4));
                var (x2, y2) = Device(I32(r, at + 8), I32(r, at + 12));
                rects[i * 4] = X(x1);
                rects[i * 4 + 1] = Y(y1);
                rects[i * 4 + 2] = X(x2);
                rects[i * 4 + 3] = Y(y2);
            }
            _items.Add(new VectorFill(rects, [], b.Rgb));
        }

        private void TextOut(ReadOnlySpan<byte> r)
        {
            // Bounds(16) iGraphicsMode exScale eyScale, затем EMRTEXT: Reference(8) nChars offString Options Rectangle(16) offDx
            if (r.Length < 76 || _s.Font is not { } font) return;
            Flush();
            var n = (int)Math.Min(U32(r, 44), 1 << 16);
            var off = (int)Math.Min(U32(r, 48), int.MaxValue);
            if (n <= 0 || off < 76 || (long)off + n * 2 > r.Length) return;
            var text = Encoding.Unicode.GetString(r.Slice(off, n * 2));
            if (string.IsNullOrWhiteSpace(text)) return;
            var (dx, dy) = Device(I32(r, 36), I32(r, 40));
            var w = _s.World;
            _items.Add(new VectorText(text, X(dx), Y(dy), w.M11, w.M12, w.M21, w.M22, font,
                (_s.TextAlign & TaBaseline) == TaBaseline, _s.TextRgb));
        }
    }
}
