using System;
using System.IO;
using System.Linq;
using System.Reflection;

namespace RobloxManager
{
    /// Alles, was build.cmd in die EXE packt: die WebView2-Bibliothek und die Oberflaeche.
    public static class Embedded
    {
        const string LoaderName = "WebView2Loader.dll";

        /// Muss laufen, bevor eine Klasse mit WebView2 benutzt wird.
        public static void Register()
        {
            AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
            {
                byte[] dll = Read("lib/" + new AssemblyName(e.Name).Name + ".dll");
                return dll == null ? null : Assembly.Load(dll);
            };
        }

        /// null, wenn es die Datei nicht gibt
        public static byte[] Read(string name)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            {
                if (s == null) return null;
                using (MemoryStream m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); }
            }
        }

        /// Diese eine DLL kann Windows nicht aus dem Speicher laden. Sie wird im Datenordner abgelegt.
        public static string ExtractLoader(string dir)
        {
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, LoaderName);
            byte[] want = Read("lib/" + LoaderName);
            if (!File.Exists(path) || !File.ReadAllBytes(path).SequenceEqual(want)) File.WriteAllBytes(path, want);
            return dir;
        }
    }
}
