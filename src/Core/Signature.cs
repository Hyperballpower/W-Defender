using System.Runtime.InteropServices;

namespace Windows11Defender.Core;

// Prüft eingebettete Authenticode-Signaturen (keine Katalogsignaturen).
public static class Signature
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct FileData { public uint Size; public string Path; public IntPtr Handle, Subject; }

    [StructLayout(LayoutKind.Sequential)]
    struct TrustData
    {
        public uint Size; public IntPtr Policy, Sip; public uint Ui, Revocation, Union; public IntPtr File;
        public uint Action; public IntPtr State, Url; public uint Flags, Context; public IntPtr Settings;
    }

    [DllImport("wintrust.dll")]
    static extern int WinVerifyTrust(IntPtr window, ref Guid action, ref TrustData data);

    public static (string Text, bool Tampered) Check(string path)
    {
        var file = new FileData { Size = (uint)Marshal.SizeOf<FileData>(), Path = path };
        var pointer = Marshal.AllocHGlobal(Marshal.SizeOf<FileData>());
        try
        {
            Marshal.StructureToPtr(file, pointer, false);
            var data = new TrustData { Size = (uint)Marshal.SizeOf<TrustData>(), Ui = 2, Union = 1, File = pointer, Flags = 0x1000 };
            var action = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
            var code = unchecked((uint)WinVerifyTrust(new IntPtr(-1), ref action, ref data));
            return code switch
            {
                0 => ("Signatur gültig", false),
                0x800B0100 => ("Keine eingebettete Signatur", false),
                0x80096010 => ("Signatur ungültig: Datei wurde nach dem Signieren verändert", true),
                _ => ($"Signatur nicht bestätigt (0x{code:X8})", false)
            };
        }
        finally
        {
            Marshal.DestroyStructure<FileData>(pointer);
            Marshal.FreeHGlobal(pointer);
        }
    }
}
