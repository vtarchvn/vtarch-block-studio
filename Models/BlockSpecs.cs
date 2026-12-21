using System;
using System.Globalization;

namespace VTARCH.BlockStudio.Models
{
    public enum DoorKind
    {
        Single = 0,
        Double = 1,
        Sliding = 2,
        Window2 = 3,
        Window4 = 4,
        GlassPartition = 5,
        Sliding1 = 6,
        RollingShutter = 7
    }

    public enum DoorPivot { LeftJamb = 0, Center = 1, RightJamb = 2 }
    public enum WallCutMode { Wipeout = 0, SplitWall = 1, None = 2 }

    public sealed class DoorSpec
    {
        public DoorKind Kind { get; set; } = DoorKind.Single;
        public double Width { get; set; } = 900.0;
        public double Height { get; set; } = 2200.0;
        public double WallThickness { get; set; } = 110.0;
        public double FrameWidth { get; set; } = 50.0;
        public double LeafThickness { get; set; } = 40.0;
        public double SwingAngleDeg { get; set; } = 90.0;
        public DoorPivot Pivot { get; set; } = DoorPivot.LeftJamb;
        public bool FlipLeftRight { get; set; } = false;
        public bool FlipInOut { get; set; } = false;
        public WallCutMode CutMode { get; set; } = WallCutMode.Wipeout;
        public bool ShowHandle { get; set; } = true;
        public bool ShowCasing { get; set; } = true;
        public bool ShowThreshold { get; set; } = false;
        public bool ShowGlassSlot { get; set; } = false;
        public bool ShowDoorTag { get; set; } = false; // Default OFF for clean architectural floor plans
        public string DoorTag { get; set; } = "D1";
        public string TargetLayer { get; set; } = "KT-Cua";

        public string KindDisplayName => Kind switch
        {
            DoorKind.Single => "Cửa đi 1 cánh",
            DoorKind.Double => "Cửa đi 2 cánh",
            DoorKind.Sliding => "Cửa lùa 2 cánh",
            DoorKind.Window2 => "Cửa sổ 2 cánh",
            DoorKind.Window4 => "Cửa sổ 4 cánh",
            DoorKind.GlassPartition => "Vách kính cố định",
            DoorKind.Sliding1 => "Cửa lùa 1 cánh",
            DoorKind.RollingShutter => "Cửa cuốn",
            _ => "Cửa"
        };

        public string Serialize()
        {
            var inv = CultureInfo.InvariantCulture;
            return string.Join("|",
                "DOOR",
                (int)Kind,
                Width.ToString("0.#", inv),
                Height.ToString("0.#", inv),
                WallThickness.ToString("0.#", inv),
                FrameWidth.ToString("0.#", inv),
                LeafThickness.ToString("0.#", inv),
                SwingAngleDeg.ToString("0.#", inv),
                (int)Pivot,
                FlipLeftRight ? "1" : "0",
                FlipInOut ? "1" : "0",
                ((int)CutMode).ToString(),
                ShowHandle ? "1" : "0",
                ShowCasing ? "1" : "0",
                ShowThreshold ? "1" : "0",
                ShowGlassSlot ? "1" : "0",
                (DoorTag ?? "").Replace("|", ""),
                (TargetLayer ?? "KT-Cua").Replace("|", ""),
                ShowDoorTag ? "1" : "0");
        }

        public static DoorSpec Deserialize(string data)
        {
            if (string.IsNullOrWhiteSpace(data)) return null;
            var p = data.Split('|');
            if (p.Length < 18 || p[0] != "DOOR") return null;
            var inv = CultureInfo.InvariantCulture;
            double D(string s, double fb) => double.TryParse(s, NumberStyles.Float, inv, out double v) ? v : fb;
            int I(string s, int fb) => int.TryParse(s, out int v) ? v : fb;
            return new DoorSpec
            {
                Kind = (DoorKind)I(p[1], 0),
                Width = D(p[2], 900),
                Height = D(p[3], 2200),
                WallThickness = D(p[4], 110),
                FrameWidth = D(p[5], 50),
                LeafThickness = D(p[6], 40),
                SwingAngleDeg = D(p[7], 90),
                Pivot = (DoorPivot)I(p[8], 0),
                FlipLeftRight = p[9] == "1",
                FlipInOut = p[10] == "1",
                CutMode = (WallCutMode)Math.Max(0, Math.Min(2, I(p[11], 0))),
                ShowHandle = p[12] == "1",
                ShowCasing = p[13] == "1",
                ShowThreshold = p[14] == "1",
                ShowGlassSlot = p[15] == "1",
                DoorTag = p[16],
                TargetLayer = string.IsNullOrWhiteSpace(p[17]) ? "KT-Cua" : p[17],
                ShowDoorTag = p.Length >= 19 ? p[18] == "1" : false
            };
        }
    }

    public sealed class DoorPreset
    {
        public string Name { get; set; } = "";
        public DoorSpec Spec { get; set; } = new DoorSpec();
        public override string ToString() => Name;
    }

    public enum KitchenKind { Straight = 0, LShape = 1 }

    public sealed class KitchenSpec
    {
        public KitchenKind Kind { get; set; } = KitchenKind.Straight;
        public double Length1 { get; set; } = 2400.0;
        public double Length2 { get; set; } = 1800.0;
        public double Depth { get; set; } = 600.0;
        public bool FlipL { get; set; } = false;
        public bool HasSink { get; set; } = true;
        public bool HasCooktop { get; set; } = true;
        public bool HasFridge { get; set; } = false;
        public int Burners { get; set; } = 2;
        public double SinkRatio { get; set; } = 0.30;
        public double CooktopRatio { get; set; } = 0.70;
        public string TargetLayer { get; set; } = "KT - Noi That";

        public string Serialize()
        {
            var inv = CultureInfo.InvariantCulture;
            return string.Join("|",
                "KITCHEN",
                (int)Kind,
                Length1.ToString("0.#", inv),
                Length2.ToString("0.#", inv),
                Depth.ToString("0.#", inv),
                FlipL ? "1" : "0",
                HasSink ? "1" : "0",
                HasCooktop ? "1" : "0",
                HasFridge ? "1" : "0",
                Burners,
                SinkRatio.ToString("0.###", inv),
                CooktopRatio.ToString("0.###", inv),
                (TargetLayer ?? "KT - Noi That").Replace("|", ""));
        }

        public static KitchenSpec Deserialize(string data)
        {
            if (string.IsNullOrWhiteSpace(data)) return null;
            var p = data.Split('|');
            if (p.Length < 13 || p[0] != "KITCHEN") return null;
            var inv = CultureInfo.InvariantCulture;
            double D(string s, double fb) => double.TryParse(s, NumberStyles.Float, inv, out double v) ? v : fb;
            int I(string s, int fb) => int.TryParse(s, out int v) ? v : fb;
            return new KitchenSpec
            {
                Kind = (KitchenKind)I(p[1], 0),
                Length1 = D(p[2], 2400),
                Length2 = D(p[3], 1800),
                Depth = D(p[4], 600),
                FlipL = p[5] == "1",
                HasSink = p[6] == "1",
                HasCooktop = p[7] == "1",
                HasFridge = p[8] == "1",
                Burners = I(p[9], 2),
                SinkRatio = D(p[10], 0.30),
                CooktopRatio = D(p[11], 0.70),
                TargetLayer = string.IsNullOrWhiteSpace(p[12]) ? "KT - Noi That" : p[12]
            };
        }
    }

    public enum FurnitureKind
    {
        Bed = 0,
        Wardrobe = 1,
        DiningTable = 2,
        SofaI = 3,
        SofaL = 4,
        WcSet = 5,
        StairU = 6,
        Elevator = 7
    }

    public sealed class FurnitureSpec
    {
        public FurnitureKind Kind { get; set; } = FurnitureKind.Bed;
        public double Width { get; set; } = 1800.0;     // Bed W / Wardrobe L / Table L / Sofa L / WC L / Stair W / Elev W
        public double Depth { get; set; } = 2000.0;     // Bed L / Wardrobe D / Table W / Sofa D / WC D / Stair L / Elev D
        public int Nightstands { get; set; } = 2;       // Bed: 0, 1, or 2
        public bool SlidingDoor { get; set; } = false;  // Wardrobe: sliding; Sofa: coffee table; StairU: show step numbers
        public int Seats { get; set; } = 6;             // DiningTable: 4/6/8; StairU: steps (e.g. 21); Elevator: door width (700)
        public bool FlipL { get; set; } = false;        // SofaL / WC / StairU (flip Up side Left/Right)
        public string TargetLayer { get; set; } = "KT - Noi That";

        public string KindDisplayName => Kind switch
        {
            FurnitureKind.Bed => "Giuong ngu",
            FurnitureKind.Wardrobe => "Tu quan ao",
            FurnitureKind.DiningTable => "Ban an",
            FurnitureKind.SofaI => "Sofa bang (I)",
            FurnitureKind.SofaL => "Sofa goc (L)",
            FurnitureKind.WcSet => "Bo thiet bi WC",
            FurnitureKind.StairU => "Cau thang 2 ve (chu U)",
            FurnitureKind.Elevator => "Thang may",
            _ => "Noi that"
        };

        public string Serialize()
        {
            var inv = CultureInfo.InvariantCulture;
            return string.Join("|",
                "FURN",
                (int)Kind,
                Width.ToString("0.#", inv),
                Depth.ToString("0.#", inv),
                Nightstands,
                SlidingDoor ? "1" : "0",
                Seats,
                (TargetLayer ?? "KT - Noi That").Replace("|", ""),
                FlipL ? "1" : "0");
        }

        public static FurnitureSpec Deserialize(string data)
        {
            if (string.IsNullOrWhiteSpace(data)) return null;
            var p = data.Split('|');
            if (p.Length < 8 || p[0] != "FURN") return null;
            var inv = CultureInfo.InvariantCulture;
            double D(string s, double fb) => double.TryParse(s, NumberStyles.Float, inv, out double v) ? v : fb;
            int I(string s, int fb) => int.TryParse(s, out int v) ? v : fb;
            return new FurnitureSpec
            {
                Kind = (FurnitureKind)I(p[1], 0),
                Width = D(p[2], 1800),
                Depth = D(p[3], 2000),
                Nightstands = I(p[4], 2),
                SlidingDoor = p[5] == "1",
                Seats = I(p[6], 6),
                TargetLayer = string.IsNullOrWhiteSpace(p[7]) ? "KT - Noi That" : p[7],
                FlipL = p.Length >= 9 && p[8] == "1"
            };
        }
    }

    public sealed class LibraryItem
    {
        public string NameOrPath { get; set; } = "";
        public string DefaultLayer { get; set; } = "KT - Noi That";

        public string DisplayName
        {
            get
            {
                if (string.IsNullOrEmpty(NameOrPath)) return "";
                return NameOrPath.Contains("\\") || NameOrPath.Contains("/")
                    ? System.IO.Path.GetFileNameWithoutExtension(NameOrPath) + " (DWG)"
                    : NameOrPath;
            }
        }

        public override string ToString() => DisplayName + "  [" + DefaultLayer + "]";
    }
}
