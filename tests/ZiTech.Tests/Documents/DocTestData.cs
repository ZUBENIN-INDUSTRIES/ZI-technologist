using System.IO.Compression;
using ZiTech.Core.Model;
using ZiTech.Core.Text;
using ZiTech.Documents;
using ZiTech.Storage;

namespace ZiTech.Tests.Documents;

/// <summary>Общие данные тестов карт.</summary>
internal static class DocTestData
{
    /// <summary>ТП: <paramref name="ops"/> операций по <paramref name="steps"/> переходов, у каждого перехода один инструмент, у операции — один эскиз.</summary>
    public static (TechProcess P, ZitAssets A) Process(int ops, int steps, bool sketches = true)
    {
        var p = TechProcess.CreateNew();
        p.Info.DocumentDesignation = "АБВГ.10001.00001 ТП";
        p.Info.ProductName = "Фланец";
        p.Info.ProductDesignation = "АБВГ.711111.001";
        p.Approvals.Default[0].Name = "Иванов И. И.";
        p.Approvals.Default[0].Date = new DateOnly(2026, 10, 24);
        p.Source.Materials.Add(new MaterialRow { Name = "Сталь", Grade = "45", Standard = "ГОСТ 1050-2013", Hardness = "180 НВ", Unit = "кг" });
        var a = new ZitAssets();
        var png = Png(40, 20);
        for (var i = 0; i < ops; i++)
        {
            var op = new Operation
            {
                Number = ((i + 1) * 5).ToString("000"),
                Name = "Токарная",
                Equipment = { new Equipment { Name = "Станок токарный", Model = "16К20" } },
                Workers = { new Worker { ProfessionCode = "19149", Profession = "Токарь", Grade = "3" } },
            };
            for (var k = 0; k < steps; k++)
                op.Children.Add(new Step
                {
                    Number = (k + 1).ToString(),
                    Text = new RichText($"Точить поверхность {k + 1}"),
                    Tooling = { new Tooling { Kind = ToolingKind.CuttingTool, Name = "Резец проходной" } },
                });
            if (sketches) op.Sketches.Add(new Sketch { Title = "Эскиз 1", FileName = a.Add(png, ".png") });
            p.Children.Add(op);
        }
        return (p, a);
    }

    public static DocContext Context(ZitAssets? a = null)
    {
        var ctx = DocContext.Create(null);
        if (a != null) ctx.Asset = a.Get;
        return ctx;
    }

    public static CardDef Card(TechProcess p, string formId) => p.Cards.Cards.First(c => c.FormId == formId);

    /// <summary>Настоящий PNG (белый прямоугольник) — для КЭ и PDF.</summary>
    public static byte[] Png(int w, int h)
    {
        var raw = new byte[h * (w * 3 + 1)];
        for (var i = 0; i < raw.Length; i++) raw[i] = (byte)(i % (w * 3 + 1) == 0 ? 0 : 255);
        using var z = new MemoryStream();
        using (var zs = new ZLibStream(z, CompressionLevel.Optimal, true)) zs.Write(raw);
        using var ms = new MemoryStream();
        ms.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        var ihdr = new byte[13];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(ihdr, w);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4), h);
        ihdr[8] = 8; ihdr[9] = 2;
        Chunk(ms, "IHDR", ihdr);
        Chunk(ms, "IDAT", z.ToArray());
        Chunk(ms, "IEND", []);
        return ms.ToArray();
    }

    private static void Chunk(Stream s, string type, byte[] data)
    {
        var len = new byte[4];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(len, data.Length);
        s.Write(len);
        var td = System.Text.Encoding.ASCII.GetBytes(type).Concat(data).ToArray();
        s.Write(td);
        var crc = new byte[4];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(crc, Crc(td));
        s.Write(crc);
    }

    private static uint Crc(byte[] b)
    {
        var c = 0xFFFFFFFFu;
        foreach (var x in b)
        {
            c ^= x;
            for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
        }
        return c ^ 0xFFFFFFFFu;
    }
}
