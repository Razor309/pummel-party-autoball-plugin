using System;
using System.IO;
using System.Runtime.InteropServices;

/// Usage: MonoHost <GameDir> <program.exe> [arguments]
static class MonoHost
{
    const string Lib = "mono";
    [DllImport(Lib)] static extern void mono_set_assemblies_path([MarshalAs(UnmanagedType.LPUTF8Str)] string path);
    [DllImport(Lib)] static extern void mono_set_dirs([MarshalAs(UnmanagedType.LPUTF8Str)] string lib, [MarshalAs(UnmanagedType.LPUTF8Str)] string etc);
    [DllImport(Lib)] static extern IntPtr mono_jit_init_version([MarshalAs(UnmanagedType.LPUTF8Str)] string name, [MarshalAs(UnmanagedType.LPUTF8Str)] string version);
    [DllImport(Lib)] static extern IntPtr mono_domain_assembly_open(IntPtr domain, [MarshalAs(UnmanagedType.LPUTF8Str)] string path);
    [DllImport(Lib)] static extern int mono_jit_exec(IntPtr domain, IntPtr assembly, int argc, IntPtr[] argv);

    static int Main(string[] a)
    {
        string mono = Path.Combine(a[0], "MonoBleedingEdge"), managed = Path.Combine(a[0], "PummelParty_Data", "Managed");
        NativeLibrary.SetDllImportResolver(typeof(MonoHost).Assembly, (_, _, _) => NativeLibrary.Load(Path.Combine(mono, "EmbedRuntime", "mono-2.0-bdwgc.dll")));
        mono_set_dirs(managed, Path.Combine(mono, "etc"));
        mono_set_assemblies_path(managed);
        IntPtr domain = mono_jit_init_version("check", "v4.0.30319");
        IntPtr exe = mono_domain_assembly_open(domain, a[1]);
        if (exe == IntPtr.Zero) { Console.WriteLine("Programm nicht ladbar: " + a[1]); return 2; }
        var argv = new IntPtr[a.Length - 1];
        for (int i = 1; i < a.Length; i++) argv[i - 1] = Marshal.StringToCoTaskMemUTF8(a[i]);
        return mono_jit_exec(domain, exe, argv.Length, argv);
    }
}
