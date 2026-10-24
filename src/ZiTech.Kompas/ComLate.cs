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
    public static unsafe object? CallAs(object obj, Guid iid, string name, bool propertyGet, params object?[] args)
    {
        var unk = Marshal.GetIUnknownForObject(obj);
        IntPtr itf = IntPtr.Zero;
        try
        {
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(unk, ref iid, out itf));
            var vtbl = *(IntPtr**)itf;
            var getIds = (delegate* unmanaged[Stdcall]<IntPtr, Guid*, IntPtr*, uint, uint, int*, int>)vtbl[5];
            var invoke = (delegate* unmanaged[Stdcall]<IntPtr, int, Guid*, uint, ushort, DispParams*, IntPtr, ExcepInfo*, uint*, int>)vtbl[6];

            var nullIid = Guid.Empty;
            var namePtr = Marshal.StringToCoTaskMemUni(name);
            int dispId;
            try { Marshal.ThrowExceptionForHR(getIds(itf, &nullIid, &namePtr, 1, 0, &dispId)); }
            finally { Marshal.FreeCoTaskMem(namePtr); }

            var argv = Marshal.AllocCoTaskMem(VariantSize * Math.Max(1, args.Length));
            var result = Marshal.AllocCoTaskMem(VariantSize);
            try
            {
                // Аргументы IDispatch — в обратном порядке
                for (var i = 0; i < args.Length; i++)
                    Marshal.GetNativeVariantForObject(args[args.Length - 1 - i], argv + i * VariantSize);
                new Span<byte>((void*)result, VariantSize).Clear();
                var dp = new DispParams { Args = argv, ArgCount = args.Length };
                var ex = new ExcepInfo();
                uint argErr = 0;
                var hr = invoke(itf, dispId, &nullIid, 0, propertyGet ? DispatchPropertyGet : DispatchMethod, &dp, result, &ex, &argErr);
                if (hr < 0)
                {
                    var text = ex.Description != IntPtr.Zero ? Marshal.PtrToStringBSTR(ex.Description) : null;
                    throw new COMException(text ?? $"{name}: ошибка 0x{hr:X8}", hr);
                }
                return Marshal.GetObjectForNativeVariant(result);
            }
            finally
            {
                for (var i = 0; i < args.Length; i++) VariantClear(argv + i * VariantSize);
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

    [DllImport("oleaut32.dll")]
    private static extern int VariantClear(IntPtr pvarg);
}
