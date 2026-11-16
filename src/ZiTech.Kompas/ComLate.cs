using System.Reflection;
using System.Runtime.InteropServices;

namespace ZiTech.Kompas;

/// <summary>
/// Позднее связывание COM через IDispatch — без interop-сборок КОМПАС (их нельзя распространять).
/// Для методов вторичных интерфейсов (например <c>IKompasDocument1.SaveAsToRasterFormat</c>), которых нет
/// в основном IDispatch объекта, есть <see cref="CallAs"/>: QueryInterface + IDispatch этого интерфейса.
/// </summary>
internal static class ComLate
{
    public static object? Get(object obj, string name, params object?[] args) =>
        obj.GetType().InvokeMember(name, BindingFlags.GetProperty, null, obj, args);

    public static void Set(object obj, string name, object? value) =>
        obj.GetType().InvokeMember(name, BindingFlags.SetProperty, null, obj, [value]);

    public static object? Call(object obj, string name, params object?[] args) =>
        obj.GetType().InvokeMember(name, BindingFlags.InvokeMethod, null, obj, args);

    public static string Str(object? v) => v?.ToString() ?? "";

    public static void Release(object? o)
    {
        if (o is not null && Marshal.IsComObject(o))
            try { Marshal.ReleaseComObject(o); } catch { /* уже освобождён */ }
    }

    // ── Running Object Table ──

    [DllImport("ole32.dll", CharSet = CharSet.Unicode)]
    private static extern int CLSIDFromProgID(string progId, out Guid clsid);

    [DllImport("oleaut32.dll")]
    private static extern int GetActiveObject(ref Guid rclsid, IntPtr reserved,
        [MarshalAs(UnmanagedType.IUnknown)] out object? ppunk);

    /// <summary>Запущенный COM-сервер по ProgID (замена <c>Marshal.GetActiveObject</c>, которого нет в .NET 8).</summary>
    public static object? GetActive(string progId)
    {
        if (CLSIDFromProgID(progId, out var clsid) < 0) return null;
        return GetActiveObject(ref clsid, IntPtr.Zero, out var o) >= 0 ? o : null;
    }

    // ── IDispatch вторичного интерфейса ──

    private const ushort DispatchMethod = 1, DispatchPropertyGet = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct DispParams
    {
        public IntPtr Args;
        public IntPtr NamedArgs;
        public int ArgCount;
        public int NamedArgCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ExcepInfo
    {
        public ushort Code, Reserved;
        public IntPtr Source, Description, HelpFile;
        public uint HelpContext;
        public IntPtr Reserved2, Deferred;
        public int Scode;
    }

    private const int VariantSize = 24; // VARIANT на x64

    /// <summary>Вызвать метод (<paramref name="propertyGet"/> — прочитать свойство) через IDispatch интерфейса <paramref name="iid"/>.</summary>
    public static object? CallAs(object obj, Guid iid, string name, bool propertyGet, params object?[] args) =>
        Invoke(obj, iid, name, propertyGet, args, null);

    /// <summary>
    /// Вызвать метод интерфейса <paramref name="iid"/>, у которого после <paramref name="args"/> идут
    /// <paramref name="outs"/>.Length выходных параметров типа double (<c>GetObjectsGabarit</c>, <c>GetDocumentGabarit</c>…).
    /// </summary>
    public static object? CallAsOut(object obj, Guid iid, string name, double[] outs, params object?[] args) =>
        Invoke(obj, iid, name, false, args, outs);

    // DISPID постоянен для интерфейса — кэш экономит по вызову КОМПАС (межпроцессному) на каждое свойство
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(Guid, string), int> DispIds = new();

    private const ushort VtR8ByRef = 0x4005; // VT_BYREF | VT_R8

    private static unsafe object? Invoke(object obj, Guid iid, string name, bool propertyGet, object?[] args, double[]? outs)
    {
        var unk = Marshal.GetIUnknownForObject(obj);
        IntPtr itf = IntPtr.Zero;
        var outCount = outs?.Length ?? 0;
        var total = args.Length + outCount;
        try
        {
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(unk, ref iid, out itf));
            var vtbl = *(IntPtr**)itf;
            var getIds = (delegate* unmanaged[Stdcall]<IntPtr, Guid*, IntPtr*, uint, uint, int*, int>)vtbl[5];
            var invoke = (delegate* unmanaged[Stdcall]<IntPtr, int, Guid*, uint, ushort, DispParams*, IntPtr, ExcepInfo*, uint*, int>)vtbl[6];

            var nullIid = Guid.Empty;
            if (!DispIds.TryGetValue((iid, name), out var dispId))
            {
                var namePtr = Marshal.StringToCoTaskMemUni(name);
                try { Marshal.ThrowExceptionForHR(getIds(itf, &nullIid, &namePtr, 1, 0, &dispId)); }
                finally { Marshal.FreeCoTaskMem(namePtr); }
                DispIds[(iid, name)] = dispId;
            }

            var argv = Marshal.AllocCoTaskMem(VariantSize * Math.Max(1, total));
            var result = Marshal.AllocCoTaskMem(VariantSize);
            double* outBuf = stackalloc double[Math.Max(1, outCount)];
            try
            {
                // Аргументы IDispatch — в обратном порядке: выходные (последние) идут первыми
                for (var i = 0; i < outCount; i++)
                {
                    var v = argv + i * VariantSize;
                    new Span<byte>((void*)v, VariantSize).Clear();
                    outBuf[outCount - 1 - i] = 0;
                    *(ushort*)v = VtR8ByRef;
                    *(double**)(v + 8) = &outBuf[outCount - 1 - i];
                }
                for (var i = 0; i < args.Length; i++)
                    Marshal.GetNativeVariantForObject(args[args.Length - 1 - i], argv + (outCount + i) * VariantSize);
                new Span<byte>((void*)result, VariantSize).Clear();
                var dp = new DispParams { Args = argv, ArgCount = total };
                var ex = new ExcepInfo();
                uint argErr = 0;
                var hr = invoke(itf, dispId, &nullIid, 0, propertyGet ? DispatchPropertyGet : DispatchMethod, &dp, result, &ex, &argErr);
                if (hr < 0)
                {
                    var text = ex.Description != IntPtr.Zero ? Marshal.PtrToStringBSTR(ex.Description) : null;
                    throw new COMException(text ?? $"{name}: ошибка 0x{hr:X8}", hr);
                }
                for (var i = 0; i < outCount; i++) outs![i] = outBuf[i];
                return Marshal.GetObjectForNativeVariant(result);
            }
            finally
            {
                // VT_BYREF не владеет памятью — чистим только входные
                for (var i = 0; i < args.Length; i++) VariantClear(argv + (outCount + i) * VariantSize);
                VariantClear(result);
                Marshal.FreeCoTaskMem(argv);
                Marshal.FreeCoTaskMem(result);
            }
        }
        finally
        {
            if (itf != IntPtr.Zero) Marshal.Release(itf);
            Marshal.Release(unk);
        }
    }

    /// <summary>Массив из COM: null, один объект или SAFEARRAY → список.</summary>
    public static List<object> Items(object? v) => v switch
    {
        null => [],
        string s => [s],
        Array a => a.Cast<object?>().Where(x => x is not null).Select(x => x!).ToList(),
        _ => [v],
    };

    [DllImport("oleaut32.dll")]
    private static extern int VariantClear(IntPtr pvarg);
}
