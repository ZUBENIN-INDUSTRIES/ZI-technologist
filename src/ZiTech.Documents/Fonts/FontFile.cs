using System.Buffers.Binary;
using System.Text;

namespace ZiTech.Documents;

/// <summary>
/// Минимальное чтение файла TrueType: имя семейства, начертание (head.macStyle) и набор символов (cmap).
/// Нужно, чтобы найти шрифт в C:\Windows\Fonts по имени и подменять отсутствующие в нём символы.
/// </summary>
internal sealed class FontFile
{
    public string Path { get; }
    /// <summary>Имена семейства из таблицы name (все языки).</summary>
    public IReadOnlyList<string> Families { get; }
    public bool Bold { get; }
    public bool Italic { get; }

    private HashSet<int>? _chars;

    private FontFile(string path, IReadOnlyList<string> families, bool bold, bool italic)
    {
        Path = path;
        Families = families;
        Bold = bold;
        Italic = italic;
    }

    /// <summary>Прочитать заголовок файла; не TrueType или испорчен — null.</summary>
    public static FontFile? TryRead(string path)
    {
        try
        {
            using var fs = File.OpenRead(path);
            var tables = ReadTables(fs);
            if (tables == null) return null;
            var families = new List<string>();
            if (tables.TryGetValue("name", out var name)) families = ReadFamilies(ReadBlock(fs, name));
            bool bold = false, italic = false;
            if (tables.TryGetValue("head", out var head))
            {
                var h = ReadBlock(fs, head);
                if (h.Length >= 46)
                {
                    var macStyle = BinaryPrimitives.ReadUInt16BigEndian(h.AsSpan(44));
                    bold = (macStyle & 1) != 0;
                    italic = (macStyle & 2) != 0;
                }
            }
            return families.Count == 0 ? null : new FontFile(path, families, bold, italic);
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
        catch (ArgumentException) { return null; }
        catch (IndexOutOfRangeException) { return null; }
    }

    /// <summary>Есть ли в шрифте глиф для символа (кодовой точки).</summary>
    public bool Has(int codePoint)
    {
        _chars ??= LoadChars();
        return _chars.Contains(codePoint);
    }

    private HashSet<int> LoadChars()
    {
        var map = new Dictionary<int, int>();
        LoadCmap(map);
        var set = new HashSet<int>(map.Keys);
        DropCodePageAliases(map, set);
        return set;
    }

    /// <summary>
    /// Старые русифицированные шрифты (GOST type A/B из КОМПАС) построены в раскладке cp1251: глиф буквы «Ч»
    /// отображён и на U+0427, и на U+00D7 «×», «Ш» — на U+0428 и U+00D8 «Ø» и т. д. Такой знак Latin-1
    /// (0x80–0xFF), чей глиф совпадает с глифом буквы или «№» вне Latin-1, на самом деле в шрифте отсутствует.
    /// </summary>
    private static void DropCodePageAliases(Dictionary<int, int> map, HashSet<int> set)
    {
        var owners = new Dictionary<int, int>();
        foreach (var (c, glyph) in map)
            if (c is > 0xFF and <= 0xFFFF && (c == 0x2116 || char.IsLetter((char)c))) owners.TryAdd(glyph, c);
        foreach (var (c, glyph) in map)
            if (c is >= 0x80 and <= 0xFF && owners.ContainsKey(glyph)) set.Remove(c);
    }

    /// <summary>Таблица cmap: кодовая точка → номер глифа.</summary>
    private void LoadCmap(Dictionary<int, int> set)
    {
        try
        {
            using var fs = File.OpenRead(Path);
            var tables = ReadTables(fs);
            if (tables == null || !tables.TryGetValue("cmap", out var cmapRec)) return;
            var cmap = ReadBlock(fs, cmapRec);
            var n = BinaryPrimitives.ReadUInt16BigEndian(cmap.AsSpan(2));
            int best = -1, bestRank = -1;
            for (var i = 0; i < n; i++)
            {
                var rec = 4 + i * 8;
                var platform = BinaryPrimitives.ReadUInt16BigEndian(cmap.AsSpan(rec));
                var encoding = BinaryPrimitives.ReadUInt16BigEndian(cmap.AsSpan(rec + 2));
                var offset = (int)BinaryPrimitives.ReadUInt32BigEndian(cmap.AsSpan(rec + 4));
                var rank = (platform, encoding) switch
                {
                    (3, 10) => 4,
                    (0, 4) or (0, 6) => 3,
                    (3, 1) => 2,
                    (0, _) => 1,
                    (3, 0) => 0,
                    _ => -1,
                };
                if (rank > bestRank) { bestRank = rank; best = offset; }
            }
            if (best < 0) return;
            var format = BinaryPrimitives.ReadUInt16BigEndian(cmap.AsSpan(best));
            if (format == 4) ReadFormat4(cmap.AsSpan(best), set, bestRank == 0);
            else if (format == 12) ReadFormat12(cmap.AsSpan(best), set);
        }
        catch (IOException) { }
        catch (ArgumentException) { }
        catch (IndexOutOfRangeException) { }
    }

    private static void ReadFormat4(ReadOnlySpan<byte> t, Dictionary<int, int> set, bool symbol)
    {
        var segX2 = BinaryPrimitives.ReadUInt16BigEndian(t[6..]);
        var seg = segX2 / 2;
        int ends = 14, starts = ends + segX2 + 2, deltas = starts + segX2, ranges = deltas + segX2;
        for (var i = 0; i < seg; i++)
        {
            int end = BinaryPrimitives.ReadUInt16BigEndian(t[(ends + i * 2)..]);
            int start = BinaryPrimitives.ReadUInt16BigEndian(t[(starts + i * 2)..]);
            var delta = BinaryPrimitives.ReadInt16BigEndian(t[(deltas + i * 2)..]);
            int rangeOffset = BinaryPrimitives.ReadUInt16BigEndian(t[(ranges + i * 2)..]);
            for (var c = start; c <= end && c != 0xFFFF; c++)
            {
                int glyph;
                if (rangeOffset == 0) glyph = (c + delta) & 0xFFFF;
                else
                {
                    var at = ranges + i * 2 + rangeOffset + (c - start) * 2;
                    if (at + 1 >= t.Length) continue;
                    glyph = BinaryPrimitives.ReadUInt16BigEndian(t[at..]);
                    if (glyph != 0) glyph = (glyph + delta) & 0xFFFF;
                }
                if (glyph == 0) continue;
                set[c] = glyph;
                // Символьные шрифты (3,0) кладут знаки в U+F0xx — доступны и по младшему байту.
                if (symbol && c >= 0xF000 && c <= 0xF0FF) set.TryAdd(c - 0xF000, glyph);
            }
        }
    }

    private static void ReadFormat12(ReadOnlySpan<byte> t, Dictionary<int, int> set)
    {
        var groups = (int)BinaryPrimitives.ReadUInt32BigEndian(t[12..]);
        for (var i = 0; i < groups; i++)
        {
            var g = 16 + i * 12;
            var start = (int)BinaryPrimitives.ReadUInt32BigEndian(t[g..]);
            var end = (int)BinaryPrimitives.ReadUInt32BigEndian(t[(g + 4)..]);
            var glyph = BinaryPrimitives.ReadUInt32BigEndian(t[(g + 8)..]);
            for (var c = start; c <= end && c < 0x30000; c++)
                if (glyph + (uint)(c - start) != 0) set[c] = (int)(glyph + (uint)(c - start));
        }
    }

    private readonly record struct TableRec(int Offset, int Length);

    private static Dictionary<string, TableRec>? ReadTables(FileStream fs)
    {
        var head = new byte[12];
        if (fs.Read(head, 0, 12) != 12) return null;
        var version = BinaryPrimitives.ReadUInt32BigEndian(head);
        // 0x00010000 — TrueType, 'true' — Apple; коллекции (ttcf) и CFF (OTTO) не читаем.
        if (version != 0x00010000 && version != 0x74727565) return null;
        var n = BinaryPrimitives.ReadUInt16BigEndian(head.AsSpan(4));
        var dir = new byte[n * 16];
        if (fs.Read(dir, 0, dir.Length) != dir.Length) return null;
        var result = new Dictionary<string, TableRec>();
        for (var i = 0; i < n; i++)
        {
            var tag = Encoding.ASCII.GetString(dir, i * 16, 4);
            var offset = (int)BinaryPrimitives.ReadUInt32BigEndian(dir.AsSpan(i * 16 + 8));
            var length = (int)BinaryPrimitives.ReadUInt32BigEndian(dir.AsSpan(i * 16 + 12));
            result[tag] = new TableRec(offset, length);
        }
        return result;
    }

    private static byte[] ReadBlock(FileStream fs, TableRec rec)
    {
        var buf = new byte[rec.Length];
        fs.Seek(rec.Offset, SeekOrigin.Begin);
        var read = 0;
        while (read < buf.Length)
        {
            var r = fs.Read(buf, read, buf.Length - read);
            if (r <= 0) break;
            read += r;
        }
        return buf;
    }

    private static List<string> ReadFamilies(byte[] t)
    {
        var result = new List<string>();
        var count = BinaryPrimitives.ReadUInt16BigEndian(t.AsSpan(2));
        var strings = BinaryPrimitives.ReadUInt16BigEndian(t.AsSpan(4));
        for (var i = 0; i < count; i++)
        {
            var r = 6 + i * 12;
            var platform = BinaryPrimitives.ReadUInt16BigEndian(t.AsSpan(r));
            var nameId = BinaryPrimitives.ReadUInt16BigEndian(t.AsSpan(r + 6));
            var len = BinaryPrimitives.ReadUInt16BigEndian(t.AsSpan(r + 8));
            var off = BinaryPrimitives.ReadUInt16BigEndian(t.AsSpan(r + 10));
            if (nameId != 1 && nameId != 16) continue;
            if (strings + off + len > t.Length) continue;
            var s = platform switch
            {
                3 or 0 => Encoding.BigEndianUnicode.GetString(t, strings + off, len),
                1 => Encoding.Latin1.GetString(t, strings + off, len),
                _ => null,
            };
            if (!string.IsNullOrWhiteSpace(s) && !result.Contains(s, StringComparer.OrdinalIgnoreCase)) result.Add(s.Trim());
        }
        return result;
    }
}
