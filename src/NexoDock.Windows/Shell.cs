using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using Microsoft.Win32;
using NexoDock.Core.Services;

namespace NexoDock.Platform;

[StructLayout(LayoutKind.Sequential, Pack = 4)] public struct PROPERTYKEY(Guid f, uint p) { public Guid Fmt = f; public uint Pid = p; }
[StructLayout(LayoutKind.Sequential)] public struct PROPVARIANT { public ushort vt, r1, r2, r3; public nint p, p2; }

[ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IPropertyStore
{
    [PreserveSig] int GetCount(out uint n); [PreserveSig] int GetAt(uint i, out PROPERTYKEY k);
    [PreserveSig] int GetValue(ref PROPERTYKEY k, out PROPVARIANT v); [PreserveSig] int SetValue(ref PROPERTYKEY k, ref PROPVARIANT v); [PreserveSig] int Commit();
}
[ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IShellItem
{
    [PreserveSig] int BindToHandler(nint bc, ref Guid bhid, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object o);
    [PreserveSig] int GetParent(out IShellItem p); [PreserveSig] int GetDisplayName(uint sigdn, out nint s);
    [PreserveSig] int GetAttributes(uint mask, out uint a); [PreserveSig] int Compare(IShellItem o, uint h, out int r);
}
[ComImport, Guid("70629033-E363-4A28-A567-0DB78006E6D7"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IEnumShellItems { [PreserveSig] int Next(uint n, out IShellItem i, out uint got); }
[ComImport, Guid("7E9FB0D3-919F-4307-AB2E-9B1860310C93"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IShellItem2
{
    [PreserveSig] int BindToHandler(nint bc, ref Guid bhid, ref Guid iid, out nint o); [PreserveSig] int GetParent(out nint p); [PreserveSig] int GetDisplayName(uint s, out nint n);
    [PreserveSig] int GetAttributes(uint m, out uint a); [PreserveSig] int Compare(nint o, uint h, out int r);
    [PreserveSig] int GetPropertyStore(int f, ref Guid iid, out nint o); [PreserveSig] int GetPropertyStoreWithCreateObject(int f, nint u, ref Guid iid, out nint o);
    [PreserveSig] int GetPropertyStoreForKeys(nint k, uint n, int f, ref Guid iid, out nint o); [PreserveSig] int GetPropertyDescriptionList(ref PROPERTYKEY k, ref Guid iid, out nint o);
    [PreserveSig] int Update(nint bc); [PreserveSig] int GetProperty(ref PROPERTYKEY k, out PROPVARIANT v); [PreserveSig] int GetCLSID(ref PROPERTYKEY k, out Guid g);
    [PreserveSig] int GetFileTime(ref PROPERTYKEY k, out long t); [PreserveSig] int GetInt32(ref PROPERTYKEY k, out int i); [PreserveSig] int GetString(ref PROPERTYKEY k, out nint s);
}
[ComImport, Guid("BCC18B79-BA16-442F-80C4-8A59C30C463B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IShellItemImageFactory { [PreserveSig] int GetImage(POINT size, int flags, out nint hbm); }
[ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IShellLinkW
{
    [PreserveSig] int GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder f, int n, nint fd, uint fl); [PreserveSig] int GetIDList(out nint p); [PreserveSig] int SetIDList(nint p);
    [PreserveSig] int GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); [PreserveSig] int SetDescription([MarshalAs(UnmanagedType.LPWStr)] string s);
    [PreserveSig] int GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); [PreserveSig] int SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string s);
    [PreserveSig] int GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); [PreserveSig] int SetArguments([MarshalAs(UnmanagedType.LPWStr)] string s);
    [PreserveSig] int GetHotkey(out short k); [PreserveSig] int SetHotkey(short k); [PreserveSig] int GetShowCmd(out int c); [PreserveSig] int SetShowCmd(int c);
    [PreserveSig] int GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n, out int i); [PreserveSig] int SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string s, int i);
}
[ComImport, Guid("00021401-0000-0000-C000-000000000046")] class ShellLinkObject;

public static class ShellProps
{
    [DllImport("shell32")] private static extern int SHGetPropertyStoreForWindow(nint h, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IPropertyStore s);
    [DllImport("ole32")] private static extern int PropVariantClear(ref PROPVARIANT v);
    [DllImport("shell32", CharSet = CharSet.Unicode)] internal static extern int SHCreateItemFromParsingName(string p, nint bc, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object o);
    [DllImport("shell32")] internal static extern int SHCreateItemFromIDList(nint pidl, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object o);
    [DllImport("shell32")] internal static extern nint ILCombine(nint a, nint b);
    [DllImport("shell32")] internal static extern void ILFree(nint p);
    private static bool _unavailable;

    public static string WindowAumid(nint h)
    {
        if (_unavailable) return "";
        try
        {
            var iid = typeof(IPropertyStore).GUID;
            if (SHGetPropertyStoreForWindow(h, ref iid, out var ps) != 0 || ps is null) return "";
            var key = new PROPERTYKEY(new("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), 5);
            var s = ps.GetValue(ref key, out var v) == 0 && v.vt == 31 ? Marshal.PtrToStringUni(v.p) ?? "" : "";
            PropVariantClear(ref v);
            Marshal.ReleaseComObject(ps);
            return s;
        }
        catch (Exception e) when (e is EntryPointNotFoundException or COMException or InvalidCastException) { _unavailable = e is EntryPointNotFoundException; return ""; }
    }

    internal static string Str(IShellItem i, uint sigdn)
    {
        if (i.GetDisplayName(sigdn, out var p) != 0 || p == 0) return "";
        try { return Marshal.PtrToStringUni(p) ?? ""; } finally { Marshal.FreeCoTaskMem(p); }
    }

    /// <summary>Aplicativos arrastados do menu Iniciar chegam como lista de itens do shell, sem caminho de arquivo.</summary>
    public static List<(string Name, string Parsing)> FromShellIdList(MemoryStream ms)
    {
        var l = new List<(string, string)>();
        var h = GCHandle.Alloc(ms.ToArray(), GCHandleType.Pinned);
        try
        {
            nint b = h.AddrOfPinnedObject(); int n = Marshal.ReadInt32(b);
            if (n is < 1 or > 200 || ms.Length < 4 * (n + 2)) return l;
            nint folder = b + Marshal.ReadInt32(b, 4);
            for (int i = 1; i <= n; i++)
            {
                nint full = ILCombine(folder, b + Marshal.ReadInt32(b, 4 + 4 * i));
                var iid = typeof(IShellItem).GUID;
                if (full != 0 && SHCreateItemFromIDList(full, ref iid, out var o) == 0 && o is IShellItem si) l.Add((Str(si, 0), Str(si, 0x80018001)));
                if (full != 0) ILFree(full);
            }
        }
        finally { h.Free(); }
        return l;
    }
}

public sealed record LinkInfo(string Target, string Arguments, string WorkingDirectory, string Icon);

public static class ShellLink
{
    public static LinkInfo? Read(string lnk)
    {
        try
        {
            var o = (IShellLinkW)new ShellLinkObject();
            try
            {
                ((IPersistFile)o).Load(lnk, 0);
                var p = new StringBuilder(1024); var a = new StringBuilder(4096); var w = new StringBuilder(1024); var ic = new StringBuilder(1024);
                o.GetPath(p, 1024, 0, 0); o.GetArguments(a, 4096); o.GetWorkingDirectory(w, 1024); o.GetIconLocation(ic, 1024, out var idx);
                return new(p.ToString(), a.ToString(), w.ToString(), ic.Length > 0 ? $"{Environment.ExpandEnvironmentVariables(ic.ToString())},{idx}" : "");
            }
            finally { Marshal.ReleaseComObject(o); }
        }
        catch (Exception e) when (e is COMException or IOException or UnauthorizedAccessException or InvalidCastException) { return null; }
    }

    public static void Create(string lnk, string target, string args, string description, string icon)
    {
        var o = (IShellLinkW)new ShellLinkObject();
        o.SetPath_(target); o.SetArguments(args); o.SetDescription(description); o.SetIconLocation(icon, 0); o.SetWorkingDirectory(Path.GetDirectoryName(target)!);
        ((IPersistFile)o).Save(lnk, true);
        Marshal.ReleaseComObject(o);
    }

    private static void SetPath_(this IShellLinkW o, string path)
    {
        // SetPath é o último método da vtable (depois de SetRelativePath e Resolve); usa-se a interface completa.
        Marshal.ThrowExceptionForHR(((IShellLinkFull)o).SetPath(path));
    }

    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLinkFull
    {
        void a1(); void a2(); void a3(); void a4(); void a5(); void a6(); void a7(); void a8(); void a9(); void b1(); void b2(); void b3(); void b4(); void b5(); void b6(); void b7(); void b8();
        [PreserveSig] int SetPath([MarshalAs(UnmanagedType.LPWStr)] string f);
    }
}

public static class AppCatalog
{
    [DllImport("shell32")] private static extern int SHGetKnownFolderItem(ref Guid id, int f, nint t, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object o);

    /// <summary>Lista de aplicativos instalados. Usa a pasta virtual AppsFolder (inclui a Microsoft Store) e, se falhar, os atalhos do menu Iniciar.</summary>
    public static List<AppEntry> Load()
    {
        var l = new List<AppEntry>();
        try { FromAppsFolder(l); } catch (Exception e) { Log.Warn("AppsFolder indisponível: " + e.Message); }
        if (l.Count < 5) { l.Clear(); FromStartMenu(l); }
        return l.GroupBy(a => a.Id, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).OrderBy(a => a.Key, StringComparer.CurrentCulture).ToList();
    }

    private static void FromAppsFolder(List<AppEntry> l)
    {
        var id = new Guid("1E87508D-89C2-42F0-8A7E-645A0F50CA58"); var iid = typeof(IShellItem).GUID;
        if (SHGetKnownFolderItem(ref id, 0, 0, ref iid, out var o) != 0 || o is not IShellItem folder) return;
        var bhid = new Guid("94F60519-2850-4924-AA5A-D15E84868039"); var eid = typeof(IEnumShellItems).GUID;
        if (folder.BindToHandler(0, ref bhid, ref eid, out var en) != 0 || en is not IEnumShellItems items) return;
        var link = new PROPERTYKEY(new("B9B4B3FC-2B51-4A42-B5D8-324146AFCF25"), 2);
        while (items.Next(1, out var it, out var got) == 0 && got == 1)
        {
            string name = ShellProps.Str(it, 0), aumid = ShellProps.Str(it, 0x80018001), target = "";
            if (it is IShellItem2 i2 && i2.GetString(ref link, out var p) == 0 && p != 0) { target = Marshal.PtrToStringUni(p) ?? ""; Marshal.FreeCoTaskMem(p); }
            Marshal.ReleaseComObject(it);
            if (name.Length == 0 || aumid.Length == 0 || IsNoise(name, target)) continue;
            l.Add(new(aumid, name, target, aumid) { Category = AppCategorizer.Categorize(name, "", target) });
        }
    }

    private static void FromStartMenu(List<AppEntry> l)
    {
        foreach (var root in new[] { Environment.SpecialFolder.CommonPrograms, Environment.SpecialFolder.Programs }.Select(Environment.GetFolderPath).Where(Directory.Exists))
            foreach (var f in Directory.EnumerateFiles(root, "*.lnk", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }))
            {
                var name = Path.GetFileNameWithoutExtension(f); var target = ShellLink.Read(f)?.Target ?? "";
                if (IsNoise(name, target)) continue;
                var folder = Path.GetDirectoryName(Path.GetRelativePath(root, f)) ?? "";
                l.Add(new(f, name, f, "", folder) { Category = AppCategorizer.Categorize(name, folder, target) });
            }
    }

    private static bool IsNoise(string name, string target)
    {
        var n = TextSearch.Fold(name);
        return n.StartsWith("uninstall", StringComparison.Ordinal) || n.StartsWith("desinstalar", StringComparison.Ordinal) || n is "readme" or "leiame"
            || target.EndsWith(".url", StringComparison.OrdinalIgnoreCase) || target.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) || target.StartsWith("http", StringComparison.OrdinalIgnoreCase);
    }
}

public static class RecycleBin
{
    public static (long Items, long Bytes) Query()
    {
        var i = new Native.RECYCLEINFO { cbSize = Marshal.SizeOf<Native.RECYCLEINFO>() };
        return Native.SHQueryRecycleBin(null, ref i) == 0 ? (i.Items, i.Size) : (0, 0);
    }
    /// <summary>A confirmação e o progresso são os do próprio Windows.</summary>
    public static void Empty(nint owner) => Native.SHEmptyRecycleBin(owner, null, 0);
    public static bool Send(IEnumerable<string> files)
    {
        var op = new Native.SHFILEOPSTRUCT { wFunc = 3, pFrom = string.Join('\0', files) + "\0\0", fFlags = 0x40 }; // FOF_ALLOWUNDO
        return Native.SHFileOperation(ref op) == 0 && op.fAnyOperationsAborted == 0;
    }
}

/// <summary>Inicialização com o Windows pela chave Run do usuário. Não exige administrador.</summary>
public static class Autostart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run", Name = "NexoDock";
    public static bool IsEnabled()
    {
        using var k = Registry.CurrentUser.OpenSubKey(RunKey);
        if (k?.GetValue(Name) is null) return false;
        using var a = Registry.CurrentUser.OpenSubKey(Approved); // desativado pelo Gerenciador de Tarefas
        return a?.GetValue(Name) is not byte[] { Length: > 0 } b || (b[0] & 1) == 0;
    }
    public static void Set(bool on, string exe)
    {
        using var k = Registry.CurrentUser.CreateSubKey(RunKey);
        if (on)
        {
            k.SetValue(Name, $"\"{exe}\" --inicio-automatico");
            using var a = Registry.CurrentUser.OpenSubKey(Approved, true);
            a?.DeleteValue(Name, false);
        }
        else k.DeleteValue(Name, false);
    }
}

public static class SystemTheme
{
    public static bool IsLight()
    {
        using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return k?.GetValue("AppsUseLightTheme") is int v && v != 0;
    }
    /// <summary>"Mostrar animações no Windows" (Acessibilidade → Efeitos visuais).</summary>
    public static bool AnimationsEnabled() { int v = 1; return !Native.SystemParametersInfo(0x1042, 0, ref v, 0) || v != 0; }
}

public static class PowerActions
{
    public static void Lock() => Native.LockWorkStation();
    public static void Sleep() => Task.Run(() => Native.SetSuspendState(false, false, false));
    public static void Restart() => Run("/r /t 0");
    public static void Shutdown() => Run("/s /t 0");
    public static void SignOut() => Run("/l");
    private static void Run(string a) => Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "shutdown.exe"), a) { UseShellExecute = false, CreateNoWindow = true });
}
