using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Windows.Forms;

namespace RobloxManager
{
    /// Gibt den Fenstern eine eigene Kennung, einen Namen und ein Logo fuer das Rechtsklick-Menue der Taskleiste.
    /// Ohne das merkt sich Windows beides pro Dateipfad und zeigt nach einem Update weiter das alte Logo.
    public static class Taskbar
    {
        public const string Id = "RobloxAccountManager.App", Name = "Roblox Account Manager";
        static string iconFile = "";

        [StructLayout(LayoutKind.Sequential)]
        struct Key { public Guid Set; public int Id; }

        [StructLayout(LayoutKind.Sequential)]
        struct Value { public ushort Type, R1, R2, R3; public IntPtr Text, Rest; }

        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPropertyStore
        {
            void GetCount(out uint count);
            void GetAt(uint index, out Key key);
            void GetValue(ref Key key, out Value value);
            void SetValue(ref Key key, ref Value value);
            void Commit();
        }

        [DllImport("shell32.dll")]
        static extern int SHGetPropertyStoreForWindow(IntPtr hwnd, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IPropertyStore store);
        [DllImport("ole32.dll")]
        static extern int PropVariantClear(ref Value value);

        static Key KeyOf(int id) { return new Key { Set = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), Id = id }; }

        static IPropertyStore Open(Form f)
        {
            Guid iid = typeof(IPropertyStore).GUID;
            IPropertyStore s;
            return SHGetPropertyStoreForWindow(f.Handle, ref iid, out s) == 0 ? s : null;
        }

        static void Write(IPropertyStore s, int id, string text)
        {
            Key k = KeyOf(id);
            Value v = new Value();
            if (text != null) { v.Type = 31; v.Text = Marshal.StringToCoTaskMemUni(text); }
            try { s.SetValue(ref k, ref v); }
            finally { PropVariantClear(ref v); }
        }

        /// Der Name der Datei haengt vom Inhalt ab, sonst wuerde Windows auch hier das alte Bild behalten.
        public static void SaveIcon(string dir, byte[] ico)
        {
            try
            {
                string hash;
                using (SHA256 sha = SHA256.Create()) hash = BitConverter.ToString(sha.ComputeHash(ico), 0, 4).Replace("-", "").ToLowerInvariant();
                string file = Path.Combine(dir, "logo-" + hash + ".ico");
                if (!File.Exists(file)) File.WriteAllBytes(file, ico);
                iconFile = file;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public static void Mark(Form f)
        {
            if (iconFile == "") return;
            IPropertyStore s = Open(f);
            if (s == null) return;
            try
            {
                Write(s, 5, Id);
                Write(s, 2, "\"" + Application.ExecutablePath + "\"");
                Write(s, 4, Name);
                Write(s, 3, iconFile + ",0");
                s.Commit();
            }
            catch (COMException) { } // dann zeigt Windows eben seinen eigenen Eintrag
            finally { Marshal.ReleaseComObject(s); }
        }

        /// Windows verlangt, dass die Angaben vor dem Schliessen wieder weg sind.
        public static void Clear(Form f)
        {
            IPropertyStore s = Open(f);
            if (s == null) return;
            try { foreach (int id in new[] { 2, 3, 4, 5 }) Write(s, id, null); }
            catch (COMException) { }
            finally { Marshal.ReleaseComObject(s); }
        }

        /// Fuer den Selbsttest
        public static string Read(Form f, int id)
        {
            IPropertyStore s = Open(f);
            Key k = KeyOf(id);
            Value v;
            s.GetValue(ref k, out v);
            string text = v.Type == 31 ? Marshal.PtrToStringUni(v.Text) : "";
            PropVariantClear(ref v);
            Marshal.ReleaseComObject(s);
            return text;
        }
    }
}
