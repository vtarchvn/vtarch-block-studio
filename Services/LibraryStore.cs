using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using VTARCH.BlockStudio.Models;

namespace VTARCH.BlockStudio.Services
{
    public static class LibraryStore
    {
        public static string StorePath
        {
            get
            {
                string dllDir = Path.GetDirectoryName(typeof(LibraryStore).Assembly.Location) ?? "";
                // Look for VTARCH_Blocks.txt in parent workspace folder first, then beside DLL
                DirectoryInfo dir = new DirectoryInfo(dllDir);
                for (int i = 0; i < 4 && dir != null; i++)
                {
                    string candidate = Path.Combine(dir.FullName, "VTARCH_Blocks.txt");
                    if (File.Exists(candidate)) return candidate;
                    dir = dir.Parent;
                }
                return Path.Combine(dllDir, "VTARCH_Blocks.txt");
            }
        }

        public static List<LibraryItem> Load()
        {
            var list = new List<LibraryItem>();
            try
            {
                string path = StorePath;
                if (!File.Exists(path)) return DefaultItems();
                foreach (var raw in File.ReadAllLines(path, Encoding.UTF8))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int pipe = line.IndexOf('|');
                    if (pipe > 0)
                    {
                        list.Add(new LibraryItem
                        {
                            NameOrPath = line.Substring(0, pipe).Trim(),
                            DefaultLayer = line.Substring(pipe + 1).Trim()
                        });
                    }
                    else
                    {
                        list.Add(new LibraryItem { NameOrPath = line, DefaultLayer = "KT - Noi That" });
                    }
                }
            }
            catch { }
            return list.Count > 0 ? list : DefaultItems();
        }

        public static void Save(IEnumerable<LibraryItem> items)
        {
            try
            {
                string path = StorePath;
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                var lines = items.Select(x => x.NameOrPath + "|" + x.DefaultLayer).ToArray();
                File.WriteAllLines(path, lines, new UTF8Encoding(false));
            }
            catch { }
        }

        private static List<LibraryItem> DefaultItems() => new List<LibraryItem>
        {
            new LibraryItem { NameOrPath = "Cua di 1 canh", DefaultLayer = "KT-Cua" },
            new LibraryItem { NameOrPath = "Cua di 2 canh", DefaultLayer = "KT-Cua" },
            new LibraryItem { NameOrPath = "Giuong 2", DefaultLayer = "KT - Noi That" },
            new LibraryItem { NameOrPath = "TuQA", DefaultLayer = "KT - Noi That" },
            new LibraryItem { NameOrPath = "TuTV", DefaultLayer = "KT - Noi That" },
            new LibraryItem { NameOrPath = "Ban an", DefaultLayer = "KT - Noi That" },
            new LibraryItem { NameOrPath = "Buon rua mat", DefaultLayer = "KT - Noi That" },
            new LibraryItem { NameOrPath = "TF0995", DefaultLayer = "KT - Noi That" },
            new LibraryItem { NameOrPath = "TU_BEP_GOC", DefaultLayer = "KT - Noi That" },
            new LibraryItem { NameOrPath = "Cay3", DefaultLayer = "KT- Cay" }
        };
    }
}
