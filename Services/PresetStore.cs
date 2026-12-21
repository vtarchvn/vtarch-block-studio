using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using VTARCH.BlockStudio.Models;

namespace VTARCH.BlockStudio.Services
{
    public static class PresetStore
    {
        public static string StorePath
        {
            get
            {
                string dir = Path.GetDirectoryName(LibraryStore.StorePath) ?? "";
                return Path.Combine(dir, "VTARCH_Presets.txt");
            }
        }

        public static List<DoorPreset> Load()
        {
            var list = new List<DoorPreset>();
            try
            {
                if (File.Exists(StorePath))
                {
                    foreach (var raw in File.ReadAllLines(StorePath, Encoding.UTF8))
                    {
                        string line = raw.Trim();
                        if (line.Length == 0 || line.StartsWith("#")) continue;
                        int eq = line.IndexOf('=');
                        if (eq <= 0) continue;
                        string name = line.Substring(0, eq).Trim();
                        var spec = DoorSpec.Deserialize(line.Substring(eq + 1).Trim());
                        if (spec != null) list.Add(new DoorPreset { Name = name, Spec = spec });
                    }
                }
            }
            catch { }
            if (list.Count == 0 || !list.Any(p => p.Name.StartsWith("Cửa căn hộ")) ||
                list.First(p => p.Name.StartsWith("Cửa căn hộ")).Spec.CutMode == WallCutMode.SplitWall)
            {
                var defs = DefaultPresets();
                Save(defs);
                return defs;
            }
            if (!list.Any(p => p.Spec.Kind == DoorKind.RollingShutter))
            {
                foreach (var rp in DefaultPresets().Where(p => p.Spec.Kind == DoorKind.RollingShutter))
                    list.Add(rp);
                Save(list);
            }
            return list;
        }

        public static void Save(IEnumerable<DoorPreset> presets)
        {
            try
            {
                string dir = Path.GetDirectoryName(StorePath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                var lines = presets.Select(p => p.Name.Replace("=", "-") + "=" + p.Spec.Serialize()).ToArray();
                File.WriteAllLines(StorePath, lines, new UTF8Encoding(false));
            }
            catch { }
        }

        public static List<DoorPreset> DefaultPresets() => new List<DoorPreset>
        {
            new DoorPreset
            {
                Name = "Cửa căn hộ 1 cánh (950×2200, tường 150)",
                Spec = new DoorSpec { Kind = DoorKind.Single, Width = 950, Height = 2200, WallThickness = 150, FrameWidth = 50, LeafThickness = 45, DoorTag = "D1", CutMode = WallCutMode.Wipeout, ShowHandle = true, ShowCasing = true }
            },
            new DoorPreset
            {
                Name = "Cửa phòng ngủ 1 cánh (900×2200, tường 110)",
                Spec = new DoorSpec { Kind = DoorKind.Single, Width = 900, Height = 2200, WallThickness = 110, FrameWidth = 45, LeafThickness = 40, DoorTag = "D2", CutMode = WallCutMode.Wipeout, ShowHandle = true, ShowCasing = true }
            },
            new DoorPreset
            {
                Name = "Cửa nhà vệ sinh / WC (750×2200, tường 110)",
                Spec = new DoorSpec { Kind = DoorKind.Single, Width = 750, Height = 2200, WallThickness = 110, FrameWidth = 45, LeafThickness = 38, DoorTag = "D3", CutMode = WallCutMode.Wipeout, ShowHandle = true, ShowCasing = true, ShowThreshold = true }
            },
            new DoorPreset
            {
                Name = "Cửa lùa 1 cánh vách kính phòng ngủ (1000×2400, vách 50)",
                Spec = new DoorSpec { Kind = DoorKind.Sliding1, Width = 1000, Height = 2400, WallThickness = 50, FrameWidth = 35, LeafThickness = 35, DoorTag = "DL1", CutMode = WallCutMode.Wipeout, ShowCasing = false, ShowGlassSlot = true, ShowHandle = true }
            },
            new DoorPreset
            {
                Name = "Cửa lùa 1 cánh nhà vệ sinh / WC (800×2200, tường 110)",
                Spec = new DoorSpec { Kind = DoorKind.Sliding1, Width = 800, Height = 2200, WallThickness = 110, FrameWidth = 40, LeafThickness = 35, DoorTag = "DL2", CutMode = WallCutMode.Wipeout, ShowCasing = true, ShowGlassSlot = false, ShowHandle = true }
            },
            new DoorPreset
            {
                Name = "Cửa chính / Sảnh 2 cánh (1600×2400, tường 200)",
                Spec = new DoorSpec { Kind = DoorKind.Double, Width = 1600, Height = 2400, WallThickness = 200, FrameWidth = 55, LeafThickness = 45, DoorTag = "D0", CutMode = WallCutMode.Wipeout, ShowHandle = true, ShowCasing = true, ShowGlassSlot = true }
            },
            new DoorPreset
            {
                Name = "Cửa ban công lùa 2 cánh (1800×2400, tường 200)",
                Spec = new DoorSpec { Kind = DoorKind.Sliding, Width = 1800, Height = 2400, WallThickness = 200, FrameWidth = 50, LeafThickness = 40, DoorTag = "DL3", CutMode = WallCutMode.Wipeout, ShowCasing = true, ShowGlassSlot = true }
            },
            new DoorPreset
            {
                Name = "Cửa thoát hiểm chống cháy (1000×2200, tường 150)",
                Spec = new DoorSpec { Kind = DoorKind.Single, Width = 1000, Height = 2200, WallThickness = 150, FrameWidth = 50, LeafThickness = 45, DoorTag = "DTH", CutMode = WallCutMode.Wipeout, ShowHandle = true, ShowCasing = true, ShowThreshold = true }
            },
            new DoorPreset
            {
                Name = "Cửa sổ 2 cánh (1400×1400, tường 200)",
                Spec = new DoorSpec { Kind = DoorKind.Window2, Width = 1400, Height = 1400, WallThickness = 200, DoorTag = "W1", CutMode = WallCutMode.Wipeout, ShowCasing = false }
            },
            new DoorPreset
            {
                Name = "Cửa sổ 4 cánh (2400×1400, tường 200)",
                Spec = new DoorSpec { Kind = DoorKind.Window4, Width = 2400, Height = 1400, WallThickness = 200, DoorTag = "W2", CutMode = WallCutMode.Wipeout, ShowCasing = false }
            },
            new DoorPreset
            {
                Name = "Vách kính cố định (2000×2600, vách 50)",
                Spec = new DoorSpec { Kind = DoorKind.GlassPartition, Width = 2000, Height = 2600, WallThickness = 50, DoorTag = "VK1", CutMode = WallCutMode.Wipeout, ShowCasing = false }
            },
            new DoorPreset
            {
                Name = "Cửa cuốn Gara lớn (4000×2800, tường 200)",
                Spec = new DoorSpec { Kind = DoorKind.RollingShutter, Width = 4000, Height = 2800, WallThickness = 200, FrameWidth = 75, LeafThickness = 36, DoorTag = "CC1", CutMode = WallCutMode.Wipeout, ShowCasing = false, ShowHandle = false }
            },
            new DoorPreset
            {
                Name = "Cửa cuốn Gara vừa (2400×2600, tường 200)",
                Spec = new DoorSpec { Kind = DoorKind.RollingShutter, Width = 2400, Height = 2600, WallThickness = 200, FrameWidth = 75, LeafThickness = 36, DoorTag = "CC2", CutMode = WallCutMode.Wipeout, ShowCasing = false, ShowHandle = false }
            }
        };
    }
}
