using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Autodesk.AutoCAD.DatabaseServices;
using Microsoft.Win32;
using VTARCH.BlockStudio.Models;
using VTARCH.BlockStudio.Services;

namespace VTARCH.BlockStudio.UI
{
    public partial class StudioControl : UserControl
    {
        private readonly ObservableCollection<DoorPreset> _presets = new ObservableCollection<DoorPreset>();
        private ObjectId _pickedRefId = ObjectId.Null;
        private bool _isLoaded;
        private bool _suppressUpdate;

        private static readonly Brush GoldStroke = new SolidColorBrush(Color.FromRgb(180, 160, 125));
        private static readonly Brush SoftStroke = new SolidColorBrush(Color.FromRgb(125, 133, 144));
        private static readonly Brush ArcStroke = new SolidColorBrush(Color.FromArgb(170, 180, 160, 125));
        private static readonly Brush AxisStroke = new SolidColorBrush(Color.FromArgb(95, 148, 163, 184));
        private static readonly Brush PivotBrush = new SolidColorBrush(Color.FromRgb(239, 68, 68));
        private static readonly Brush GridStroke = new SolidColorBrush(Color.FromArgb(24, 255, 255, 255));

        public StudioControl()
        {
            InitializeComponent();
            DoorPresetBox.ItemsSource = _presets;
            Loaded += (_, __) =>
            {
                _isLoaded = true;
                RefreshPresets();
                LoadPlotOutputUi();
                RefreshMcpStatusUi();
                RedrawPreview();
            };
        }

        public void RefreshLibraryList() { }

        private void RefreshPresets()
        {
            var list = PresetStore.Load();
            _presets.Clear();
            foreach (var p in list) _presets.Add(p);
        }

        private void SetStatus(string msg)
        {
            if (StatusText != null) StatusText.Text = msg;
        }

        private static double ParseDouble(string text, double fallback, double min, double max)
        {
            if (double.TryParse((text ?? "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double v))
                return Math.Max(min, Math.Min(max, v));
            return fallback;
        }

        // =====================================================================
        // READ / APPLY SPECS
        // =====================================================================
        private DoorSpec ReadDoorSpec()
        {
            double ang = 90.0;
            if (DoorAngleBox?.SelectedIndex == 1) ang = 60.0;
            else if (DoorAngleBox?.SelectedIndex == 2) ang = 45.0;
            else if (DoorAngleBox?.SelectedIndex == 3) ang = 30.0;

            return new DoorSpec
            {
                Kind = (DoorKind)Math.Max(0, DoorKindBox?.SelectedIndex ?? 0),
                Width = ParseDouble(DoorWidthBox?.Text, 900, 300, 6000),
                Height = ParseDouble(DoorHeightBox?.Text, 2200, 400, 4000),
                WallThickness = ParseDouble(DoorWallBox?.Text, 110, 40, 600),
                FrameWidth = ParseDouble(DoorFrameBox?.Text, 50, 20, 150),
                LeafThickness = ParseDouble(DoorLeafBox?.Text, 40, 16, 100),
                SwingAngleDeg = ang,
                Pivot = (DoorPivot)Math.Max(0, DoorPivotBox?.SelectedIndex ?? 0),
                FlipLeftRight = DoorFlipLR?.IsChecked == true,
                FlipInOut = DoorFlipIO?.IsChecked == true,
                CutMode = (WallCutMode)Math.Max(0, DoorCutModeBox?.SelectedIndex ?? 0),
                ShowHandle = DoorHandleChk?.IsChecked == true,
                ShowCasing = DoorCasingChk?.IsChecked == true,
                ShowThreshold = DoorThreshChk?.IsChecked == true,
                ShowGlassSlot = DoorGlassChk?.IsChecked == true,
                ShowDoorTag = DoorShowTagChk?.IsChecked == true,
                DoorTag = (DoorTagBox?.Text ?? "").Trim(),
                TargetLayer = string.IsNullOrWhiteSpace(DoorLayerBox?.Text) ? "KT-Cua" : DoorLayerBox.Text.Trim()
            };
        }

        private void ApplyDoorSpec(DoorSpec s)
        {
            if (s == null) return;
            _suppressUpdate = true;
            try
            {
                DoorKindBox.SelectedIndex = (int)s.Kind;
                DoorWidthBox.Text = Math.Round(s.Width).ToString(CultureInfo.InvariantCulture);
                DoorHeightBox.Text = Math.Round(s.Height).ToString(CultureInfo.InvariantCulture);
                DoorWallBox.Text = Math.Round(s.WallThickness).ToString(CultureInfo.InvariantCulture);
                DoorFrameBox.Text = Math.Round(s.FrameWidth).ToString(CultureInfo.InvariantCulture);
                DoorLeafBox.Text = Math.Round(s.LeafThickness).ToString(CultureInfo.InvariantCulture);
                DoorAngleBox.SelectedIndex = s.SwingAngleDeg <= 35 ? 3 : (s.SwingAngleDeg <= 50 ? 2 : (s.SwingAngleDeg <= 70 ? 1 : 0));
                DoorPivotBox.SelectedIndex = (int)s.Pivot;
                DoorFlipLR.IsChecked = s.FlipLeftRight;
                DoorFlipIO.IsChecked = s.FlipInOut;
                DoorCutModeBox.SelectedIndex = (int)s.CutMode;
                DoorHandleChk.IsChecked = s.ShowHandle;
                DoorCasingChk.IsChecked = s.ShowCasing;
                DoorThreshChk.IsChecked = s.ShowThreshold;
                DoorGlassChk.IsChecked = s.ShowGlassSlot;
                DoorShowTagChk.IsChecked = s.ShowDoorTag;
                DoorTagBox.Text = s.DoorTag ?? "";
                DoorLayerBox.Text = string.IsNullOrWhiteSpace(s.TargetLayer) ? "KT-Cua" : s.TargetLayer;
            }
            finally { _suppressUpdate = false; }
            RedrawPreview();
        }

        private KitchenSpec ReadKitchenSpec()
        {
            return new KitchenSpec
            {
                Kind = (KitchenKind)Math.Max(0, KitchenKindBox?.SelectedIndex ?? 0),
                Length1 = ParseDouble(KitLen1Box?.Text, 2400, 900, 8000),
                Length2 = ParseDouble(KitLen2Box?.Text, 1800, 900, 8000),
                Depth = ParseDouble(KitDepthBox?.Text, 600, 400, 1000),
                FlipL = KitFlipLChk?.IsChecked == true,
                HasSink = KitSinkChk?.IsChecked == true,
                HasCooktop = KitCookChk?.IsChecked == true,
                HasFridge = KitFridgeChk?.IsChecked == true,
                Burners = (KitBurnersBox?.SelectedIndex ?? 0) == 1 ? 3 : 2,
                SinkRatio = KitSinkSlider?.Value ?? 0.30,
                CooktopRatio = KitCookSlider?.Value ?? 0.70,
                TargetLayer = string.IsNullOrWhiteSpace(KitLayerBox?.Text) ? "KT - Noi That" : KitLayerBox.Text.Trim()
            };
        }

        private void ApplyKitchenSpec(KitchenSpec s)
        {
            if (s == null) return;
            _suppressUpdate = true;
            try
            {
                KitchenKindBox.SelectedIndex = (int)s.Kind;
                KitLen1Box.Text = Math.Round(s.Length1).ToString(CultureInfo.InvariantCulture);
                KitLen2Box.Text = Math.Round(s.Length2).ToString(CultureInfo.InvariantCulture);
                KitDepthBox.Text = Math.Round(s.Depth).ToString(CultureInfo.InvariantCulture);
                KitFlipLChk.IsChecked = s.FlipL;
                KitSinkChk.IsChecked = s.HasSink;
                KitCookChk.IsChecked = s.HasCooktop;
                KitFridgeChk.IsChecked = s.HasFridge;
                KitBurnersBox.SelectedIndex = s.Burners >= 3 ? 1 : 0;
                KitSinkSlider.Value = Math.Max(0.18, Math.Min(0.82, s.SinkRatio));
                KitCookSlider.Value = Math.Max(0.18, Math.Min(0.82, s.CooktopRatio));
                KitLayerBox.Text = string.IsNullOrWhiteSpace(s.TargetLayer) ? "KT - Noi That" : s.TargetLayer;
            }
            finally { _suppressUpdate = false; }
            RedrawPreview();
        }

        private FurnitureSpec ReadFurnitureSpec()
        {
            var kind = (FurnitureKind)Math.Max(0, FurnKindBox?.SelectedIndex ?? 0);
            int seats = kind == FurnitureKind.StairU
                ? ((FurnSeatsBox?.SelectedIndex ?? 1) switch { 0 => 17, 2 => 25, _ => 21 })
                : ((FurnSeatsBox?.SelectedIndex ?? 1) switch { 0 => 4, 2 => 8, _ => 6 });
            return new FurnitureSpec
            {
                Kind = kind,
                Width = ParseDouble(FurnWidthBox?.Text, 1800, 600, 8000),
                Depth = ParseDouble(FurnDepthBox?.Text, 2000, 400, 8000),
                Nightstands = Math.Max(0, FurnNightstandBox?.SelectedIndex ?? 2),
                SlidingDoor = FurnSlidingChk?.IsChecked == true,
                Seats = seats,
                FlipL = FurnFlipLChk?.IsChecked == true,
                TargetLayer = string.IsNullOrWhiteSpace(FurnLayerBox?.Text) ? "KT - Noi That" : FurnLayerBox.Text.Trim()
            };
        }

        private void ApplyFurnitureSpec(FurnitureSpec s)
        {
            if (s == null) return;
            _suppressUpdate = true;
            try
            {
                FurnKindBox.SelectedIndex = (int)s.Kind;
                FurnWidthBox.Text = Math.Round(s.Width).ToString(CultureInfo.InvariantCulture);
                FurnDepthBox.Text = Math.Round(s.Depth).ToString(CultureInfo.InvariantCulture);
                FurnNightstandBox.SelectedIndex = Math.Max(0, Math.Min(2, s.Nightstands));
                FurnSlidingChk.IsChecked = s.SlidingDoor;
                FurnSeatsBox.SelectedIndex = s.Seats >= 8 ? 2 : (s.Seats <= 4 ? 0 : 1);
                FurnFlipLChk.IsChecked = s.FlipL;
                FurnLayerBox.Text = string.IsNullOrWhiteSpace(s.TargetLayer) ? "KT - Noi That" : s.TargetLayer;
            }
            finally { _suppressUpdate = false; }
            RedrawPreview();
        }

        // =====================================================================
        // UI EVENTS
        // =====================================================================
        private void PreviewCanvas_SizeChanged(object sender, SizeChangedEventArgs e) => RedrawPreview();
        private void MainTabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (e.Source != MainTabs) return;
            // Hide top 2D preview on Layer & Print/Utility tabs so they get FULL height!
            bool hidePreview = MainTabs.SelectedIndex >= 4;
            if (PreviewPanel != null && PreviewRow != null)
            {
                PreviewPanel.Visibility = hidePreview ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
                PreviewRow.Height = hidePreview ? new GridLength(0) : new GridLength(190);
            }
            if (!hidePreview) RedrawPreview();
        }

        private void DoorPresetBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressUpdate) return;
            if (DoorPresetBox.SelectedItem is DoorPreset p)
            {
                ApplyDoorSpec(p.Spec);
                SetStatus("Đã nạp mẫu: " + p.Name);
            }
        }

        private void BtnSavePreset_Click(object sender, RoutedEventArgs e)
        {
            var s = ReadDoorSpec();
            string name = $"{s.KindDisplayName} ({Math.Round(s.Width)}×{Math.Round(s.Height)}, tường {Math.Round(s.WallThickness)})";
            if (!string.IsNullOrWhiteSpace(s.DoorTag)) name = $"[{s.DoorTag}] " + name;
            var preset = new DoorPreset { Name = name, Spec = s };
            _presets.Add(preset);
            PresetStore.Save(_presets);
            DoorPresetBox.SelectedItem = preset;
            SetStatus("Đã lưu mẫu Preset: " + name);
        }

        private void DoorParamChanged(object sender, RoutedEventArgs e) { if (!_suppressUpdate) RedrawPreview(); }
        private void DoorParamChanged(object sender, TextChangedEventArgs e) { if (!_suppressUpdate) RedrawPreview(); }
        private void DoorParamChanged(object sender, SelectionChangedEventArgs e) { if (!_suppressUpdate) RedrawPreview(); }

        private void KitchenParamChanged(object sender, RoutedEventArgs e)
        {
            if (KitLen2Box != null && KitchenKindBox != null) KitLen2Box.IsEnabled = KitchenKindBox.SelectedIndex == 1;
            if (!_suppressUpdate) RedrawPreview();
        }
        private void KitchenParamChanged(object sender, TextChangedEventArgs e) { if (!_suppressUpdate) RedrawPreview(); }
        private void KitchenParamChanged(object sender, SelectionChangedEventArgs e)
        {
            if (KitLen2Box != null && KitchenKindBox != null) KitLen2Box.IsEnabled = KitchenKindBox.SelectedIndex == 1;
            if (!_suppressUpdate) RedrawPreview();
        }
        private void KitchenSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (KitSinkPctText != null && KitSinkSlider != null) KitSinkPctText.Text = Math.Round(KitSinkSlider.Value * 100) + "%";
            if (KitCookPctText != null && KitCookSlider != null) KitCookPctText.Text = Math.Round(KitCookSlider.Value * 100) + "%";
            if (!_suppressUpdate) RedrawPreview();
        }

        private void BtnKitchenAutoCenter_Click(object sender, RoutedEventArgs e)
        {
            if (KitchenKindBox.SelectedIndex == 1) { KitSinkSlider.Value = 0.50; KitCookSlider.Value = 0.50; }
            else { KitSinkSlider.Value = 0.28; KitCookSlider.Value = 0.72; }
            SetStatus("Đã tự căn giữa Chậu rửa & Bếp nấu.");
        }

        private void FurnKindBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isLoaded || _suppressUpdate) return;
            _suppressUpdate = true;
            try
            {
                switch (FurnKindBox.SelectedIndex)
                {
                    case 0: FurnWidthBox.Text = "1800"; FurnDepthBox.Text = "2000"; break; // Bed
                    case 1: FurnWidthBox.Text = "2000"; FurnDepthBox.Text = "600"; break;  // Wardrobe
                    case 2: FurnWidthBox.Text = "1600"; FurnDepthBox.Text = "900"; break;  // Dining
                    case 3: FurnWidthBox.Text = "2200"; FurnDepthBox.Text = "850"; break;  // Sofa I
                    case 4: FurnWidthBox.Text = "2600"; FurnDepthBox.Text = "900"; break;  // Sofa L
                    case 5: FurnWidthBox.Text = "2400"; FurnDepthBox.Text = "1400"; break; // WC Set
                    case 6: FurnWidthBox.Text = "2400"; FurnDepthBox.Text = "4200"; FurnLayerBox.Text = "KT-Cua"; break; // Stair U
                    case 7: FurnWidthBox.Text = "1600"; FurnDepthBox.Text = "1600"; FurnLayerBox.Text = "KT-Cua"; break; // Elevator
                }
            }
            finally { _suppressUpdate = false; }
            RedrawPreview();
        }

        private void FurnParamChanged(object sender, RoutedEventArgs e) { if (!_suppressUpdate) RedrawPreview(); }
        private void FurnParamChanged(object sender, TextChangedEventArgs e) { if (!_suppressUpdate) RedrawPreview(); }
        private void FurnParamChanged(object sender, SelectionChangedEventArgs e) { if (!_suppressUpdate) RedrawPreview(); }

        // =====================================================================
        // CAD ACTIONS
        // =====================================================================
        private void BtnOffsetQuick_Click(object sender, RoutedEventArgs e)
        {
            if (sender is System.Windows.Controls.Button btn && btn.Content != null && DoorCornerOffsetBox != null)
                DoorCornerOffsetBox.Text = btn.Content.ToString();
        }

        private void RunCad(Func<string> action, Action after = null)
        {
            SetStatus("Đang chờ thao tác trên AutoCAD (bấm ESC để hủy)...");
            PluginEntry.RunInCommandContext(action, msg =>
            {
                SetStatus(msg);
                if (!CadBlockEngine.LastPlacedRefId.IsNull) _pickedRefId = CadBlockEngine.LastPlacedRefId;
                after?.Invoke();
            });
        }

        private void BtnPlaceDoorFromCorner_Click(object sender, RoutedEventArgs e)
        {
            bool cont = DoorContinuousChk?.IsChecked == true;
            bool autoInc = DoorAutoIncChk?.IsChecked == true;
            double offset = ParseDouble(DoorCornerOffsetBox?.Text, 100, 0, 5000);
            var spec = ReadDoorSpec();
            RunCad(() => CadBlockEngine.PlaceDoorFromCorner(spec, offset, cont, autoInc));
        }

        private void BtnPlaceDoor3Pt_Click(object sender, RoutedEventArgs e)
        {
            bool cont = DoorContinuousChk?.IsChecked == true;
            bool autoInc = DoorAutoIncChk?.IsChecked == true;
            bool useNativeDyn = DoorNativeDynamicChk?.IsChecked == true;
            var spec = ReadDoorSpec();
            RunCad(() => useNativeDyn
                ? CadBlockEngine.PlaceNativeDynamicDoor3Points(spec, cont)
                : CadBlockEngine.PlaceDoor3Points(spec, cont, autoInc));
        }

        private void BtnPlaceDoor1Pt_Click(object sender, RoutedEventArgs e)
        {
            var spec = ReadDoorSpec();
            RunCad(() => CadBlockEngine.PlaceDoor1Point(spec));
        }

        private void BtnShowAllTags_Click(object sender, RoutedEventArgs e) => RunCad(() => CadBlockEngine.ToggleAllDoorTags(true));
        private void BtnHideAllTags_Click(object sender, RoutedEventArgs e) => RunCad(() => CadBlockEngine.ToggleAllDoorTags(false));

        private void BtnPlaceKitchenPts_Click(object sender, RoutedEventArgs e)
        {
            var spec = ReadKitchenSpec();
            RunCad(() => CadBlockEngine.PlaceKitchenByPoints(spec));
        }
        private void BtnPlaceKitchen_Click(object sender, RoutedEventArgs e)
        {
            var spec = ReadKitchenSpec();
            RunCad(() => CadBlockEngine.PlaceKitchen1Point(spec));
        }

        private void BtnPlaceFurn2Pt_Click(object sender, RoutedEventArgs e)
        {
            var spec = ReadFurnitureSpec();
            RunCad(() => CadBlockEngine.PlaceFurnitureByPoints(spec));
        }
        private void BtnPlaceFurn1Pt_Click(object sender, RoutedEventArgs e)
        {
            var spec = ReadFurnitureSpec();
            RunCad(() => CadBlockEngine.PlaceFurniture1Point(spec));
        }

        // Symbols
        private void BtnRoomPickPoints_Click(object sender, RoutedEventArgs e)
        {
            string rn = RoomNameBox.Text;
            RunCad(() => CadBlockEngine.PlaceRoomTagByPoints(rn, "KT- Ghi Chu"));
        }
        private void BtnRoomPickObject_Click(object sender, RoutedEventArgs e)
        {
            string rn = RoomNameBox.Text;
            RunCad(() => CadBlockEngine.PlaceRoomTagByObject(rn, "KT- Ghi Chu"));
        }
        private void BtnRoomPickBox_Click(object sender, RoutedEventArgs e)
        {
            string rn = RoomNameBox.Text;
            bool includeDims = RoomIncludeDimsChk?.IsChecked == true;
            RunCad(() => CadBlockEngine.PlaceRoomTagAutoArea(rn, pickInsideBoundary: false, "KT- Ghi Chu", includeDims));
        }
        private void BtnPlaceElev_Click(object sender, RoutedEventArgs e)
        {
            string txt = ElevTextBox.Text;
            RunCad(() => CadBlockEngine.PlaceElevationMark(txt, "KT- Ghi Chu"));
        }
        private void BtnPlaceSection_Click(object sender, RoutedEventArgs e)
        {
            string lbl = SectionLabelBox.Text;
            RunCad(() => CadBlockEngine.PlaceSectionLine(lbl, "KT- Mat Cat"));
        }
        private void BtnAutoDim_Click(object sender, RoutedEventArgs e)
        {
            double sp = ParseDouble(DimSpacingBox?.Text, 550, 200, 2000);
            RunCad(() => CadBlockEngine.AutoDimMultiLayer(sp, "KT- Dim"));
        }

        private void BtnPickStudio_Click(object sender, RoutedEventArgs e)
        {
            PickedCadBlock picked = null;
            RunCad(() => CadBlockEngine.PickStudioBlockFromCad(out picked), () =>
            {
                if (picked != null)
                {
                    _pickedRefId = picked.RefId;
                    if (picked.Payload.StartsWith("DOOR|")) { MainTabs.SelectedIndex = 0; ApplyDoorSpec(DoorSpec.Deserialize(picked.Payload)); }
                    else if (picked.Payload.StartsWith("KITCHEN|")) { MainTabs.SelectedIndex = 1; ApplyKitchenSpec(KitchenSpec.Deserialize(picked.Payload)); }
                    else if (picked.Payload.StartsWith("FURN|")) { MainTabs.SelectedIndex = 2; ApplyFurnitureSpec(FurnitureSpec.Deserialize(picked.Payload)); }
                }
            });
        }

        private object CurrentTabSpec()
        {
            int tab = MainTabs?.SelectedIndex ?? 0;
            if (tab == 0) return ReadDoorSpec();
            if (tab == 1) return ReadKitchenSpec();
            if (tab == 2) return ReadFurnitureSpec();
            return null;
        }

        private void BtnUpdateOne_Click(object sender, RoutedEventArgs e)
        {
            var spec = CurrentTabSpec();
            if (spec != null) RunCad(() => CadBlockEngine.UpdateStudioBlock(_pickedRefId, spec, updateAllSameDef: false));
        }

        private void BtnUpdateAll_Click(object sender, RoutedEventArgs e)
        {
            var spec = CurrentTabSpec();
            if (spec != null) RunCad(() => CadBlockEngine.UpdateStudioBlock(_pickedRefId, spec, updateAllSameDef: true));
        }

        private void BtnChangeBasePoint_Click(object sender, RoutedEventArgs e) => RunCad(() => CadBlockEngine.ChangeSelectedBlockBasePoint());
        private void BtnCleanBlock_Click(object sender, RoutedEventArgs e) => RunCad(() => CadBlockEngine.CleanSelectedBlock(true));
        private void BtnAutoCleanDrawing_Click(object sender, RoutedEventArgs e) => RunCad(() => CadBlockEngine.AutoCleanDrawing());
        private void BtnNormalizePlot_Click(object sender, RoutedEventArgs e)
        {
            int themeIdx = PlotModeBox?.SelectedIndex ?? 0;
            bool colorAccent = themeIdx != 2;
            RunCad(() => PlotEngine.NormalizePlotLayers(colorAccent, themeIdx));
        }
        private const string DefaultDirHint = "(Mặc định: Cùng thư mục DWG)";
        private string _customOutputDir = "";
        private string _customTitleBlockDwg = "";

        private void LoadPlotOutputUi()
        {
            _suppressUpdate = true;
            try
            {
                _customOutputDir = PlotEngine.LoadCustomOutputFolder();
                _customTitleBlockDwg = PlotEngine.LoadCustomTitleBlockDwg();
                if (PlotOutputDirBox != null)
                    PlotOutputDirBox.Text = string.IsNullOrWhiteSpace(_customOutputDir) ? DefaultDirHint : _customOutputDir;
                if (PlotAskSaveChk != null)
                    PlotAskSaveChk.IsChecked = PlotEngine.LoadAskEveryTime();
                if (BtnBrowseTitleBlock != null && !string.IsNullOrWhiteSpace(_customTitleBlockDwg))
                    BtnBrowseTitleBlock.ToolTip = "File khung tên .dwg: " + _customTitleBlockDwg;
            }
            finally { _suppressUpdate = false; }
        }

        private void NewLayTemplateBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressUpdate) return;
            if (NewLayTemplateBox?.SelectedIndex == 3 && string.IsNullOrWhiteSpace(_customTitleBlockDwg))
                BtnBrowseTitleBlock_Click(sender, e);
        }

        private void BtnBrowseTitleBlock_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Title = "VTARCH — Chọn file Khung tên bản vẽ (.dwg)",
                Filter = "AutoCAD Drawing (*.dwg)|*.dwg",
                CheckFileExists = true
            };
            if (dlg.ShowDialog() == true && !string.IsNullOrWhiteSpace(dlg.FileName))
            {
                _customTitleBlockDwg = dlg.FileName;
                if (NewLayTemplateBox != null) NewLayTemplateBox.SelectedIndex = 3;
                if (BtnBrowseTitleBlock != null) BtnBrowseTitleBlock.ToolTip = "File khung tên .dwg: " + _customTitleBlockDwg;
                PlotEngine.SaveOutputSettings(_customOutputDir, PlotAskSaveChk?.IsChecked == true, _customTitleBlockDwg);
                SetStatus("Đã nạp khung tên .dwg: " + System.IO.Path.GetFileName(_customTitleBlockDwg));
            }
        }

        private void BtnBrowseOutputDir_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFolderDialog
            {
                Title = "VTARCH — Chọn thư mục lưu file PDF / Ảnh xuất ra",
                InitialDirectory = !string.IsNullOrWhiteSpace(_customOutputDir) && System.IO.Directory.Exists(_customOutputDir)
                    ? _customOutputDir
                    : Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
            };
            if (dlg.ShowDialog() == true && !string.IsNullOrWhiteSpace(dlg.FolderName))
            {
                _customOutputDir = dlg.FolderName;
                if (PlotOutputDirBox != null) PlotOutputDirBox.Text = _customOutputDir;
                PlotEngine.SaveOutputSettings(_customOutputDir, PlotAskSaveChk?.IsChecked == true);
                SetStatus("Đã đặt thư mục lưu: " + _customOutputDir);
            }
        }

        private void BtnOpenOutputDir_Click(object sender, RoutedEventArgs e)
        {
            var doc = Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument;
            string dir = PlotEngine.ResolveOutputDir(doc, _customOutputDir);
            try
            {
                if (System.IO.Directory.Exists(dir))
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dir) { UseShellExecute = true });
            }
            catch { }
        }

        private void BtnResetOutputDir_Click(object sender, RoutedEventArgs e)
        {
            _customOutputDir = "";
            if (PlotOutputDirBox != null) PlotOutputDirBox.Text = DefaultDirHint;
            PlotEngine.SaveOutputSettings("", PlotAskSaveChk?.IsChecked == true);
            SetStatus("Đã đặt lại nơi lưu mặc định (cùng thư mục file DWG).");
        }

        private void PlotAskSaveChk_Changed(object sender, RoutedEventArgs e)
        {
            if (_suppressUpdate) return;
            PlotEngine.SaveOutputSettings(_customOutputDir, PlotAskSaveChk?.IsChecked == true);
        }

        private void BtnQuickPlotPdf_Click(object sender, RoutedEventArgs e)
        {
            int themeIdx = PlotModeBox?.SelectedIndex ?? 0;
            bool colorAccent = themeIdx != 2;
            string paper = (PlotPaperBox?.SelectedIndex ?? 0) == 1 ? "A4" : "A3";
            int scaleDenom = 0;
            int.TryParse((PlotScaleBox?.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out scaleDenom);
            string outDir = _customOutputDir;
            bool askSave = PlotAskSaveChk?.IsChecked == true;
            RunCad(() => { PlotEngine.NormalizePlotLayers(colorAccent, themeIdx); return PlotEngine.QuickExportPdfWindow(colorAccent, paper, outDir, askSave, scaleDenom); });
        }

        private void BtnCreateLayoutFromModel_Click(object sender, RoutedEventArgs e)
        {
            string code = (NewLayCodeBox?.Text ?? "KT-01").Trim();
            string title = (NewLayTitleBox?.Text ?? "MẶT BẰNG KIẾN TRÚC").Trim();
            string project = (NewLayProjectBox?.Text ?? "CÔNG TRÌNH NHÀ Ở").Trim();
            string client = (NewLayClientBox?.Text ?? "CHỦ ĐẦU TƯ").Trim();
            int scaleDenom = 100;
            int.TryParse((NewLayScaleBox?.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out scaleDenom);
            if (scaleDenom <= 0) scaleDenom = 100;
            string paper = (NewLayPaperBox?.SelectedIndex ?? 0) == 1 ? "A4" : "A3";
            int templateMode = NewLayTemplateBox?.SelectedIndex ?? 0;
            string customDwg = _customTitleBlockDwg;
            int themeIdx = PlotModeBox?.SelectedIndex ?? 0;
            bool colorAccent = themeIdx != 2;

            RunCad(
                () => LayoutEngine.CreateLayoutFromModelWindow(code, title, project, scaleDenom, paper, colorAccent, templateMode, customDwg, client, themeIdx),
                () =>
                {
                    RefreshLayoutList();
                    // Auto-increment KT-01 -> KT-02 for fast sheet creation
                    if (NewLayCodeBox != null)
                    {
                        var m = System.Text.RegularExpressions.Regex.Match(code, @"^(.*?)(\d+)$");
                        if (m.Success && int.TryParse(m.Groups[2].Value, out int n))
                            NewLayCodeBox.Text = m.Groups[1].Value + (n + 1).ToString("D" + m.Groups[2].Value.Length);
                    }
                });
        }

        private void BtnSetViewportScale_Click(object sender, RoutedEventArgs e)
        {
            int scaleDenom = 100;
            int.TryParse((NewLayScaleBox?.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out scaleDenom);
            if (scaleDenom <= 0) scaleDenom = 100;
            RunCad(() => LayoutEngine.SetSelectedViewportScale(scaleDenom));
        }

        private void BtnToggleViewportLock_Click(object sender, RoutedEventArgs e)
        {
            RunCad(() => LayoutEngine.ToggleSelectedViewportLock());
        }

        private void BtnExportSketchUpSingle_Click(object sender, RoutedEventArgs e)
        {
            bool incFurn = SuIncludeFurnChk?.IsChecked == true;
            bool incAxes = SuIncludeAxesChk?.IsChecked != false;
            bool genRb = SuRuby3dChk?.IsChecked != false;
            double wallH = ParseDouble(SuWallHeightBox?.Text, 3600, 1000, 12000);
            string outDir = _customOutputDir;
            bool askSave = PlotAskSaveChk?.IsChecked == true;
            RunCad(() => SketchUpEngine.ExportSingleFloorToSketchUp(incFurn, incAxes, genRb, wallH, outDir, askSave));
        }

        private void BtnExportSketchUpStack_Click(object sender, RoutedEventArgs e)
        {
            bool incFurn = SuIncludeFurnChk?.IsChecked == true;
            bool incAxes = SuIncludeAxesChk?.IsChecked != false;
            bool genRb = SuRuby3dChk?.IsChecked != false;
            double wallH = ParseDouble(SuWallHeightBox?.Text, 3600, 1000, 12000);
            string outDir = _customOutputDir;
            bool askSave = PlotAskSaveChk?.IsChecked == true;
            RunCad(() => SketchUpEngine.ExportMultiFloorStackToSketchUp(incFurn, incAxes, genRb, wallH, outDir, askSave));
        }

        // =====================================================================
        // AI MCP 1-CLICK CONTROL (ANTIGRAVITY / CLAUDE DESKTOP)
        // =====================================================================
        private void RefreshMcpStatusUi()
        {
            if (McpStatusText == null) return;
            var st = McpControlEngine.GetStatus();
            _suppressUpdate = true;
            try
            {
                if (McpReadOnlyChk != null) McpReadOnlyChk.IsChecked = st.ReadOnly;
                if (st.Enabled)
                {
                    McpStatusText.Text = st.ReadOnly ? "● AI MCP: ĐANG BẬT (Chỉ đọc)" : "● AI MCP: ĐANG BẬT (Sẵn sàng vẽ)";
                    McpStatusText.Foreground = new SolidColorBrush(st.ReadOnly ? Color.FromRgb(245, 158, 11) : Color.FromRgb(16, 185, 129));
                }
                else
                {
                    McpStatusText.Text = "● AI MCP: ĐANG TẮT";
                    McpStatusText.Foreground = new SolidColorBrush(Color.FromRgb(239, 68, 68));
                }
            }
            finally { _suppressUpdate = false; }
        }

        private void BtnMcpEnable_Click(object sender, RoutedEventArgs e)
        {
            string msg = McpControlEngine.SetMcpState(true, McpReadOnlyChk?.IsChecked == true);
            RefreshMcpStatusUi();
            SetStatus(msg);
        }

        private void BtnMcpDisable_Click(object sender, RoutedEventArgs e)
        {
            string msg = McpControlEngine.SetMcpState(false, McpReadOnlyChk?.IsChecked == true);
            RefreshMcpStatusUi();
            SetStatus(msg);
        }

        private void BtnMcpRefresh_Click(object sender, RoutedEventArgs e)
        {
            RefreshMcpStatusUi();
            SetStatus("Đã làm mới trạng thái AI MCP.");
        }

        private void McpReadOnlyChk_Changed(object sender, RoutedEventArgs e)
        {
            if (_suppressUpdate) return;
            var st = McpControlEngine.GetStatus();
            if (st.Enabled)
            {
                string msg = McpControlEngine.SetMcpState(true, McpReadOnlyChk?.IsChecked == true);
                RefreshMcpStatusUi();
                SetStatus(msg);
            }
        }

        private void BtnMcpConfigAgy_Click(object sender, RoutedEventArgs e)
        {
            string msg = McpControlEngine.ConfigureAiClient(isAntigravity: true);
            RefreshMcpStatusUi();
            SetStatus(msg);
        }

        private void BtnMcpConfigClaude_Click(object sender, RoutedEventArgs e)
        {
            string msg = McpControlEngine.ConfigureAiClient(isAntigravity: false);
            RefreshMcpStatusUi();
            SetStatus(msg);
        }

        private void BtnQuickExportImage_Click(object sender, RoutedEventArgs e)
        {
            int themeIdx = PlotModeBox?.SelectedIndex ?? 0;
            bool colorAccent = themeIdx != 2;
            string preset = (ImagePresetBox?.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "PNG_4K";
            string outDir = _customOutputDir;
            bool askSave = PlotAskSaveChk?.IsChecked == true;
            RunCad(() => { PlotEngine.NormalizePlotLayers(colorAccent, themeIdx); return PlotEngine.QuickExportImageWindow(colorAccent, preset, outDir, askSave); });
        }

        private List<string> GetSelectedLayoutNames()
        {
            var list = new List<string>();
            if (LayoutListBox == null) return list;
            foreach (var item in LayoutListBox.SelectedItems)
                if (item != null) list.Add(item.ToString());
            return list;
        }

        public void SelectPlotLayoutTab()
        {
            if (MainTabs != null && MainTabs.Items.Count > 5)
                MainTabs.SelectedIndex = 5;
            RefreshLayoutList();
        }

        // =====================================================================
        // TAB 5: LAYER CHUAN, TEXT/DIMSTYLE & BYLAYER
        // =====================================================================
        private void BtnSetupVtarchLayers_Click(object sender, RoutedEventArgs e)
        {
            int themeIdx = LayerThemeBox?.SelectedIndex ?? 0;
            RunCad(() => StandardEngine.SetupStandardLayers(themeIdx, useCustomPreset: false));
        }

        private void BtnSaveMyLayers_Click(object sender, RoutedEventArgs e)
        {
            RunCad(() => StandardEngine.SaveCurrentDrawingLayers());
        }

        private void BtnApplyMyLayers_Click(object sender, RoutedEventArgs e)
        {
            int themeIdx = LayerThemeBox?.SelectedIndex ?? 0;
            if (!StandardEngine.HasCustomLayerPreset)
            {
                SetStatus("Chưa có bộ Layer riêng nào — hãy bấm 'Lưu Layer file này' trước!");
                return;
            }
            RunCad(() => StandardEngine.SetupStandardLayers(themeIdx, useCustomPreset: true));
        }

        private void BtnQuickSetLayer_Click(object sender, RoutedEventArgs e)
        {
            string lay = (sender as Button)?.Tag?.ToString();
            if (string.IsNullOrWhiteSpace(lay)) return;
            int themeIdx = LayerThemeBox?.SelectedIndex ?? 0;
            RunCad(() => StandardEngine.SetCurrentLayer(lay, themeIdx));
        }

        private void BtnToggleLayerGroup_Click(object sender, RoutedEventArgs e)
        {
            string group = (sender as Button)?.Tag?.ToString() ?? "ALL_ON";
            RunCad(() => StandardEngine.ToggleLayerGroup(group));
        }

        private void BtnSetupStyles_Click(object sender, RoutedEventArgs e)
        {
            int sc = 100;
            if (int.TryParse((DimScaleBox?.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out int parsed))
                sc = parsed;
            RunCad(() => StandardEngine.SetupStandardStyles(sc));
        }

        private void BtnForceByLayer_Click(object sender, RoutedEventArgs e)
        {
            RunCad(() => StandardEngine.ForceAllEntitiesByLayerAndRemapJunk());
        }

        private void RefreshLayoutList()
        {
            if (LayoutListBox == null) return;
            var lays = PlotEngine.GetOrderedLayouts();
            LayoutListBox.ItemsSource = lays;
            SetStatus($"Đã tải {lays.Count} Layout (đúng thứ tự Tab).");
        }

        private void BtnRefreshLayouts_Click(object sender, RoutedEventArgs e) => RefreshLayoutList();
        private void BtnSelectAllLayouts_Click(object sender, RoutedEventArgs e) => LayoutListBox?.SelectAll();
        private void BtnClearLayouts_Click(object sender, RoutedEventArgs e) => LayoutListBox?.UnselectAll();

        private void BtnPublishLayouts_Click(object sender, RoutedEventArgs e)
        {
            var lays = GetSelectedLayoutNames();
            if (lays.Count == 0) { SetStatus("Hãy chọn ít nhất 1 Layout trong danh sách (hoặc bấm Chọn hết)."); return; }
            string outDir = _customOutputDir;
            bool askSave = PlotAskSaveChk?.IsChecked == true;
            RunCad(() => PlotEngine.PublishLayoutsToSinglePdf(lays, outDir, askSave));
        }

        private void BtnRenumberLayouts_Click(object sender, RoutedEventArgs e)
        {
            var lays = GetSelectedLayoutNames();
            if (lays.Count == 0) { SetStatus("Hãy chọn các Layout cần đánh số."); return; }
            string prefix = LayoutPrefixBox?.Text ?? "KT-";
            int startNum = (int)ParseDouble(LayoutStartBox?.Text, 1, 1, 9999);
            bool pad = LayoutPadChk?.IsChecked == true;
            RunCad(() => PlotEngine.RenumberLayouts(lays, prefix, startNum, pad), () => RefreshLayoutList());
        }

        private void BtnResetLayouts_Click(object sender, RoutedEventArgs e)
        {
            var lays = GetSelectedLayoutNames();
            if (lays.Count == 0) { SetStatus("Hãy chọn các Layout cần Reset tên."); return; }
            RunCad(() => PlotEngine.ResetLayoutNames(lays), () => RefreshLayoutList());
        }
        private void BtnFlipLR_Click(object sender, RoutedEventArgs e) => RunCad(() => CadBlockEngine.FlipSelectedBlocks(true));
        private void BtnFlipIO_Click(object sender, RoutedEventArgs e) => RunCad(() => CadBlockEngine.FlipSelectedBlocks(false));

        private void BtnOpenBedit_Click(object sender, RoutedEventArgs e)
        {
            string picked = null;
            RunCad(() =>
            {
                string msg = CadBlockEngine.PickBlockNameFromCad(out picked);
                if (!string.IsNullOrWhiteSpace(picked)) { CadBlockEngine.OpenInBedit(picked); return "Đang mở BEDIT: " + picked; }
                return msg;
            });
        }

        private void BtnScheduleCad_Click(object sender, RoutedEventArgs e) => RunCad(() => CadBlockEngine.GenerateDoorSchedule(true, true, selectionOnly: false));
        private void BtnScheduleFloor_Click(object sender, RoutedEventArgs e) => RunCad(() => CadBlockEngine.GenerateDoorSchedule(true, true, selectionOnly: true));
        private void BtnScheduleCsv_Click(object sender, RoutedEventArgs e) => RunCad(() => CadBlockEngine.GenerateDoorSchedule(false, true, selectionOnly: false));

        // =====================================================================
        // LIVE 2D PREVIEW RENDERER
        // =====================================================================
        private void RedrawPreview()
        {
            if (!_isLoaded || PreviewCanvas == null) return;
            double cw = PreviewCanvas.ActualWidth, ch = PreviewCanvas.ActualHeight;
            if (cw < 20 || ch < 20) return;

            PreviewCanvas.Children.Clear();
            DrawSubtleGrid(cw, ch);

            var segs = new List<PreviewSegment>();
            int tab = MainTabs?.SelectedIndex ?? 0;

            if (tab == 0)
            {
                var spec = ReadDoorSpec();
                PreviewTitleText.Text = $"{spec.KindDisplayName.ToUpper()} • {Math.Round(spec.Width)}×{Math.Round(spec.WallThickness)} mm";
                BuildDoorPreview(spec, segs);
            }
            else if (tab == 1)
            {
                var spec = ReadKitchenSpec();
                PreviewTitleText.Text = spec.Kind == KitchenKind.LShape
                    ? $"BẾP CHỮ L • {Math.Round(spec.Length1)}×{Math.Round(spec.Length2)} mm"
                    : $"BẾP THẲNG • {Math.Round(spec.Length1)}×{Math.Round(spec.Depth)} mm";
                BuildKitchenPreview(spec, segs);
            }
            else if (tab == 2)
            {
                var spec = ReadFurnitureSpec();
                PreviewTitleText.Text = $"{spec.KindDisplayName.ToUpper()} • {Math.Round(spec.Width)}×{Math.Round(spec.Depth)} mm";
                BuildFurniturePreview(spec, segs);
            }
            else if (tab == 3)
            {
                PreviewTitleText.Text = "KÝ HIỆU KIẾN TRÚC (PHÒNG / CAO ĐỘ / MẶT CẮT)";
                BuildSymbolsPreview(segs);
            }
            else
            {
                PreviewTitleText.Text = "TIỆN ÍCH & THỐNG KÊ";
            }

            if (segs.Count == 0) return;

            double minX = 0, maxX = 0, minY = 0, maxY = 0;
            foreach (var s in segs)
            {
                if (s.X1 < minX) minX = s.X1; if (s.X1 > maxX) maxX = s.X1;
                if (s.X2 < minX) minX = s.X2; if (s.X2 > maxX) maxX = s.X2;
                if (s.Y1 < minY) minY = s.Y1; if (s.Y1 > maxY) maxY = s.Y1;
                if (s.Y2 < minY) minY = s.Y2; if (s.Y2 > maxY) maxY = s.Y2;
            }

            double bw = Math.Max(10, maxX - minX), bh = Math.Max(10, maxY - minY);
            double pad = 32.0;
            double scale = Math.Min((cw - pad * 2) / bw, (ch - pad * 2) / bh);
            double cxW = (minX + maxX) / 2.0, cyW = (minY + maxY) / 2.0;

            Func<double, double> tx = x => cw / 2.0 + (x - cxW) * scale;
            Func<double, double> ty = y => ch / 2.0 - (y - cyW) * scale;

            double ox = tx(0), oy = ty(0);
            PreviewCanvas.Children.Add(new System.Windows.Shapes.Line { X1 = 0, Y1 = oy, X2 = cw, Y2 = oy, Stroke = AxisStroke, StrokeThickness = 1, StrokeDashArray = new DoubleCollection { 4, 4 } });
            PreviewCanvas.Children.Add(new System.Windows.Shapes.Line { X1 = ox, Y1 = 0, X2 = ox, Y2 = ch, Stroke = AxisStroke, StrokeThickness = 1, StrokeDashArray = new DoubleCollection { 4, 4 } });

            foreach (var s in segs)
            {
                PreviewCanvas.Children.Add(new System.Windows.Shapes.Line
                {
                    X1 = tx(s.X1), Y1 = ty(s.Y1), X2 = tx(s.X2), Y2 = ty(s.Y2),
                    Stroke = s.IsDashed ? ArcStroke : GoldStroke,
                    StrokeThickness = s.IsDashed ? 1.0 : 1.35,
                    StrokeDashArray = s.IsDashed ? new DoubleCollection { 3, 2 } : null
                });
            }

            PreviewCanvas.Children.Add(new System.Windows.Shapes.Line { X1 = ox - 7, Y1 = oy, X2 = ox + 7, Y2 = oy, Stroke = PivotBrush, StrokeThickness = 1.5 });
            PreviewCanvas.Children.Add(new System.Windows.Shapes.Line { X1 = ox, Y1 = oy - 7, X2 = ox, Y2 = oy + 7, Stroke = PivotBrush, StrokeThickness = 1.5 });
            var dot = new System.Windows.Shapes.Ellipse { Width = 6, Height = 6, Fill = PivotBrush };
            Canvas.SetLeft(dot, ox - 3); Canvas.SetTop(dot, oy - 3);
            PreviewCanvas.Children.Add(dot);
        }

        private void DrawSubtleGrid(double cw, double ch)
        {
            for (double x = 24; x < cw; x += 24)
                PreviewCanvas.Children.Add(new System.Windows.Shapes.Line { X1 = x, Y1 = 0, X2 = x, Y2 = ch, Stroke = GridStroke, StrokeThickness = 1 });
            for (double y = 24; y < ch; y += 24)
                PreviewCanvas.Children.Add(new System.Windows.Shapes.Line { X1 = 0, Y1 = y, X2 = cw, Y2 = y, Stroke = GridStroke, StrokeThickness = 1 });
        }

        private static void AddRectSeg(List<PreviewSegment> segs, double x1, double y1, double x2, double y2)
        {
            segs.Add(new PreviewSegment { X1 = x1, Y1 = y1, X2 = x2, Y2 = y1 });
            segs.Add(new PreviewSegment { X1 = x2, Y1 = y1, X2 = x2, Y2 = y2 });
            segs.Add(new PreviewSegment { X1 = x2, Y1 = y2, X2 = x1, Y2 = y2 });
            segs.Add(new PreviewSegment { X1 = x1, Y1 = y2, X2 = x1, Y2 = y1 });
        }

        private static void AddCircleSeg(List<PreviewSegment> segs, double cx, double cy, double r, int steps = 16)
        {
            for (int i = 0; i < steps; i++)
            {
                double a1 = i * 2 * Math.PI / steps, a2 = (i + 1) * 2 * Math.PI / steps;
                segs.Add(new PreviewSegment
                {
                    X1 = cx + r * Math.Cos(a1), Y1 = cy + r * Math.Sin(a1),
                    X2 = cx + r * Math.Cos(a2), Y2 = cy + r * Math.Sin(a2)
                });
            }
        }

        private static void BuildSymbolsPreview(List<PreviewSegment> segs)
        {
            // Elevation mark preview at (0,0)
            segs.Add(new PreviewSegment { X1 = 0, Y1 = 0, X2 = -140, Y2 = 200 });
            segs.Add(new PreviewSegment { X1 = 0, Y1 = 0, X2 = 140, Y2 = 200 });
            segs.Add(new PreviewSegment { X1 = -140, Y1 = 200, X2 = 620, Y2 = 200 });
            // Section line preview below
            segs.Add(new PreviewSegment { X1 = -300, Y1 = -260, X2 = 700, Y2 = -260, IsDashed = true });
            segs.Add(new PreviewSegment { X1 = -300, Y1 = -260, X2 = -300, Y2 = -80 });
            segs.Add(new PreviewSegment { X1 = 700, Y1 = -260, X2 = 700, Y2 = -80 });
            AddCircleSeg(segs, -300, -390, 110, 16);
            AddCircleSeg(segs, 700, -390, 110, 16);
        }

        private static void BuildDoorPreview(DoorSpec s, List<PreviewSegment> segs)
        {
            double w = s.Width, wt = s.WallThickness, fw = Math.Min(s.FrameWidth, w * 0.18), lt = s.LeafThickness;
            double angRad = s.SwingAngleDeg * Math.PI / 180.0;
            double shiftX = s.Pivot == DoorPivot.Center ? -w / 2.0 : (s.Pivot == DoorPivot.RightJamb ? -w : 0.0);
            double sy = s.FlipInOut ? -1.0 : 1.0;

            Func<double, double> mx = x => (s.FlipLeftRight ? (w - x) : x) + shiftX;
            Func<double, double> my = y => y * sy;
            Action<double, double, double, double> rect = (x1, y1, x2, y2) => AddRectSeg(segs, mx(x1), my(y1), mx(x2), my(y2));
            Action<double, double, double, double, bool> ln = (x1, y1, x2, y2, d) => segs.Add(new PreviewSegment { X1 = mx(x1), Y1 = my(y1), X2 = mx(x2), Y2 = my(y2), IsDashed = d });

            if (s.Kind == DoorKind.Window2 || s.Kind == DoorKind.Window4)
            {
                rect(0, -wt, fw, 0); rect(w - fw, -wt, w, 0);
                ln(0, -wt, w, -wt, false); ln(0, 0, w, 0, false);
                int panels = s.Kind == DoorKind.Window4 ? 4 : 2;
                double pw = Math.Max(100, w - 2 * fw) / panels, ym = -wt / 2.0;
                for (int i = 0; i < panels; i++)
                {
                    double x0 = fw + i * pw, x1 = x0 + pw, off = (i % 2 == 0) ? 10 : -10;
                    rect(x0, ym + off - 12, x1, ym + off + 12);
                }
                return;
            }
            if (s.Kind == DoorKind.GlassPartition)
            {
                double cap = Math.Min(35, fw), ym = -wt / 2.0;
                rect(0, -wt * 0.7, cap, -wt * 0.3); rect(w - cap, -wt * 0.7, w, -wt * 0.3);
                ln(cap, ym - 8, w - cap, ym - 8, false); ln(cap, ym + 8, w - cap, ym + 8, false);
                int n = Math.Max(1, (int)Math.Round((w - 2 * cap) / 1000.0));
                for (int i = 1; i < n; i++) { double m = cap + (w - 2 * cap) * i / n; rect(m - 12, ym - 18, m + 12, ym + 18); }
                return;
            }
            if (s.Kind == DoorKind.RollingShutter)
            {
                double railW = Math.Max(50.0, Math.Min(fw, 100.0));
                double railH = Math.Min(70.0, wt * 0.7);
                double ym = -wt / 2.0;
                double boxTop = -wt + Math.Max(wt + 150.0, 350.0);
                ln(0, -wt, 0, 0, false); ln(w, -wt, w, 0, false);
                rect(0, ym - railH / 2.0, railW, ym + railH / 2.0);
                rect(w - railW, ym - railH / 2.0, w, ym + railH / 2.0);
                ln(railW, ym - 18, w - railW, ym - 18, false);
                ln(railW, ym, w - railW, ym, false);
                ln(railW, ym + 18, w - railW, ym + 18, false);
                ln(0, -wt, w, -wt, true); ln(w, -wt, w, boxTop, true);
                ln(w, boxTop, 0, boxTop, true); ln(0, boxTop, 0, -wt, true);
                ln(0, -wt, w, boxTop, true);
                return;
            }

            rect(0, -wt, fw, 0); rect(w - fw, -wt, w, 0);
            if (s.ShowCasing)
            {
                rect(-15, -wt - 12, fw + 10, -wt); rect(-15, 0, fw + 10, 12);
                rect(w - fw - 10, -wt - 12, w + 15, -wt); rect(w - fw - 10, 0, w + 15, 12);
            }
            if (s.ShowThreshold) { ln(fw, -wt, w - fw, -wt, false); ln(fw, 0, w - fw, 0, false); }

            double clear = Math.Max(150, w - 2 * fw);
            if (s.Kind == DoorKind.Single) DrawPreviewLeaf(segs, mx, my, fw, 0, clear, lt, angRad, false, s.ShowHandle, s.ShowGlassSlot);
            else if (s.Kind == DoorKind.Double)
            {
                DrawPreviewLeaf(segs, mx, my, fw, 0, clear / 2.0, lt, angRad, false, s.ShowHandle, s.ShowGlassSlot);
                DrawPreviewLeaf(segs, mx, my, w - fw, 0, clear / 2.0, lt, angRad, true, s.ShowHandle, s.ShowGlassSlot);
            }
            else if (s.Kind == DoorKind.Sliding1)
            {
                double railEnd = w + clear - 30.0;
                ln(fw, 4.0, railEnd, 4.0, true);
                ln(fw, 22.0, railEnd, 22.0, true);
                rect(fw - 10.0, 5.0, w - fw + 30.0, 5.0 + lt);
                if (s.ShowGlassSlot) ln(fw + 20.0, 5.0 + lt * 0.5, w - fw, 5.0 + lt * 0.5, true);
                double ay = 5.0 + lt + 65.0;
                double ax0 = fw + clear * 0.22, ax1 = fw + clear * 0.80;
                ln(ax0, ay, ax1, ay, false);
                ln(ax1, ay, ax1 - 75.0, ay + 30.0, false);
                ln(ax1, ay, ax1 - 75.0, ay - 30.0, false);
            }
            else
            {
                double pw = clear * 0.52, ym = -wt / 2.0;
                ln(fw, ym, w - fw, ym, true);
                rect(fw, ym + 2, fw + pw, ym + 2 + lt);
                rect(w - fw - pw, ym - 2 - lt, w - fw, ym - 2);
            }
        }

        private static void DrawPreviewLeaf(List<PreviewSegment> segs, Func<double, double> mx, Func<double, double> my,
            double hx, double hy, double len, double lt, double angRad, bool fromRight, bool handle, bool glass)
        {
            double ux = fromRight ? -Math.Cos(angRad) : Math.Cos(angRad), uy = Math.Sin(angRad);
            double nx = fromRight ? uy : -uy, ny = fromRight ? -ux : ux;
            double p0x = hx, p0y = hy, p1x = hx + ux * len, p1y = hy + uy * len;
            double p2x = p1x + nx * lt, p2y = p1y + ny * lt, p3x = p0x + nx * lt, p3y = p0y + ny * lt;
            Action<double, double, double, double, bool> ln = (x1, y1, x2, y2, d) => segs.Add(new PreviewSegment { X1 = mx(x1), Y1 = my(y1), X2 = mx(x2), Y2 = my(y2), IsDashed = d });
            ln(p0x, p0y, p1x, p1y, false); ln(p1x, p1y, p2x, p2y, false); ln(p2x, p2y, p3x, p3y, false); ln(p3x, p3y, p0x, p0y, false);
            if (glass) ln(hx + ux * len * 0.18 + nx * lt * 0.5, hy + uy * len * 0.18 + ny * lt * 0.5, hx + ux * len * 0.82 + nx * lt * 0.5, hy + uy * len * 0.82 + ny * lt * 0.5, true);
            if (handle)
            {
                double d = Math.Max(len - 75, len * 0.8);
                double ax = hx + ux * d + nx * lt, ay = hy + uy * d + ny * lt;
                double bx = ax + nx * 28, by = ay + ny * 28;
                ln(ax, ay, bx, by, false); ln(bx, by, bx - ux * 95, by - uy * 95, false);
            }
            double startA = fromRight ? Math.PI - angRad : 0.0;
            for (int i = 0; i < 16; i++)
            {
                double a1 = startA + angRad * i / 16.0, a2 = startA + angRad * (i + 1) / 16.0;
                ln(hx + len * Math.Cos(a1), hy + len * Math.Sin(a1), hx + len * Math.Cos(a2), hy + len * Math.Sin(a2), true);
            }
        }

        private static void BuildKitchenPreview(KitchenSpec s, List<PreviewSegment> segs)
        {
            double l1 = s.Length1, l2 = s.Length2, dep = s.Depth;
            Action<double, double, double, bool> sink = (cx, cy, sp, v) =>
            {
                double sw = Math.Min(720, sp * 0.65), sh = Math.Min(440, dep * 0.72);
                if (!v) { AddRectSeg(segs, cx - sw / 2, cy - sh / 2, cx + sw / 2, cy + sh / 2); AddCircleSeg(segs, cx, cy, 35, 10); }
                else { AddRectSeg(segs, cx - sh / 2, cy - sw / 2, cx + sh / 2, cy + sw / 2); AddCircleSeg(segs, cx, cy, 35, 10); }
            };
            Action<double, double, double, bool> cook = (cx, cy, sp, v) =>
            {
                double cw = Math.Min(s.Burners >= 3 ? 760 : 680, sp * 0.65), ch = Math.Min(420, dep * 0.70);
                if (!v) { AddRectSeg(segs, cx - cw / 2, cy - ch / 2, cx + cw / 2, cy + ch / 2); AddCircleSeg(segs, cx - cw * 0.24, cy, 95, 12); AddCircleSeg(segs, cx + cw * 0.24, cy, 95, 12); }
                else { AddRectSeg(segs, cx - ch / 2, cy - cw / 2, cx + ch / 2, cy + cw / 2); AddCircleSeg(segs, cx, cy - cw * 0.24, 95, 12); AddCircleSeg(segs, cx, cy + cw * 0.24, 95, 12); }
            };

            if (s.Kind == KitchenKind.Straight)
            {
                double sx0 = s.HasFridge ? 680 : 0;
                if (s.HasFridge) { AddRectSeg(segs, 0, 0, 650, dep); segs.Add(new PreviewSegment { X1 = 0, Y1 = 0, X2 = 650, Y2 = dep, IsDashed = true }); }
                double eff = Math.Max(800, l1 - sx0);
                AddRectSeg(segs, sx0, 0, sx0 + eff, dep);
                if (s.HasSink) sink(sx0 + eff * s.SinkRatio, dep / 2, eff * 0.45, false);
                if (s.HasCooktop) cook(sx0 + eff * s.CooktopRatio, dep / 2, eff * 0.45, false);
            }
            else
            {
                double sx = s.FlipL ? -1 : 1;
                segs.Add(new PreviewSegment { X1 = 0, Y1 = 0, X2 = sx * l1, Y2 = 0 });
                segs.Add(new PreviewSegment { X1 = sx * l1, Y1 = 0, X2 = sx * l1, Y2 = dep });
                segs.Add(new PreviewSegment { X1 = sx * l1, Y1 = dep, X2 = sx * dep, Y2 = dep });
                segs.Add(new PreviewSegment { X1 = sx * dep, Y1 = dep, X2 = sx * dep, Y2 = l2 });
                segs.Add(new PreviewSegment { X1 = sx * dep, Y1 = l2, X2 = 0, Y2 = l2 });
                segs.Add(new PreviewSegment { X1 = 0, Y1 = l2, X2 = 0, Y2 = 0 });
                double sp1 = Math.Max(400, l1 - dep), sp2 = Math.Max(400, l2 - dep);
                if (s.HasSink) sink(sx * (dep + sp1 * s.SinkRatio), dep / 2, sp1, false);
                if (s.HasCooktop) cook(sx * dep / 2, dep + sp2 * s.CooktopRatio, sp2, true);
                if (s.HasFridge) AddRectSeg(segs, Math.Min(0, sx * dep), l2 + 30, Math.Max(0, sx * dep), l2 + 680);
            }
        }

        private static void BuildFurniturePreview(FurnitureSpec s, List<PreviewSegment> segs)
        {
            double w = s.Width, d = s.Depth;
            if (s.Kind == FurnitureKind.Bed)
            {
                AddRectSeg(segs, 0, 0, w, d); AddRectSeg(segs, 0, 0, w, 90); AddRectSeg(segs, 40, 110, w - 40, d - 40);
                double pw = (w - 220) / 2.0;
                if (w >= 1350) { AddRectSeg(segs, 80, 160, 80 + pw, 520); AddRectSeg(segs, w - 80 - pw, 160, w - 80, 520); }
                else AddRectSeg(segs, 100, 160, w - 100, 520);
                segs.Add(new PreviewSegment { X1 = 40, Y1 = d * 0.42, X2 = w - 40, Y2 = d * 0.42, IsDashed = true });
                if (s.Nightstands >= 1) AddRectSeg(segs, w + 40, 0, w + 490, 420);
                if (s.Nightstands >= 2) AddRectSeg(segs, -490, 0, -40, 420);
            }
            else if (s.Kind == FurnitureKind.Wardrobe)
            {
                AddRectSeg(segs, 0, 0, w, d);
                segs.Add(new PreviewSegment { X1 = 30, Y1 = d * 0.48, X2 = w - 30, Y2 = d * 0.48, IsDashed = true });
                int bays = Math.Max(2, (int)Math.Round(w / 550.0));
                for (int i = 1; i < bays; i++) segs.Add(new PreviewSegment { X1 = w * i / bays, Y1 = 0, X2 = w * i / bays, Y2 = d - 25 });
                if (s.SlidingDoor) { AddRectSeg(segs, 0, d - 35, w * 0.52, d - 15); AddRectSeg(segs, w * 0.48, d - 15, w, d + 5); }
            }
            else if (s.Kind == FurnitureKind.DiningTable)
            {
                AddRectSeg(segs, 0, 0, w, d);
                int perSide = s.Seats >= 8 ? 3 : 2;
                bool ends = s.Seats >= 6;
                for (int i = 0; i < perSide; i++)
                {
                    double cx = w * (i + 0.5) / perSide;
                    AddRectSeg(segs, cx - 210, -420, cx + 210, -40);
                    AddRectSeg(segs, cx - 210, d + 40, cx + 210, d + 420);
                }
                if (ends)
                {
                    AddRectSeg(segs, -420, d / 2 - 210, -40, d / 2 + 210);
                    AddRectSeg(segs, w + 40, d / 2 - 210, w + 420, d / 2 + 210);
                }
            }
            else if (s.Kind == FurnitureKind.SofaI)
            {
                double arm = 140, back = 180;
                AddRectSeg(segs, 0, 0, w, d); AddRectSeg(segs, 0, 0, arm, d); AddRectSeg(segs, w - arm, 0, w, d);
                AddRectSeg(segs, arm, 0, w - arm, back);
                int c = Math.Max(2, (int)Math.Round((w - 2 * arm) / 680.0));
                for (int i = 1; i < c; i++) segs.Add(new PreviewSegment { X1 = arm + (w - 2 * arm) * i / c, Y1 = back, X2 = arm + (w - 2 * arm) * i / c, Y2 = d });
                if (s.SlidingDoor) { double tw = Math.Min(1200, w * 0.58); AddRectSeg(segs, (w - tw) / 2, d + 380, (w + tw) / 2, d + 980); }
            }
            else if (s.Kind == FurnitureKind.SofaL)
            {
                double arm = 140, back = 180, cw = Math.Min(950, w * 0.36), cl = Math.Max(d + 550, Math.Min(2100, d * 1.85));
                if (!s.FlipL)
                {
                    segs.Add(new PreviewSegment { X1 = 0, Y1 = 0, X2 = w, Y2 = 0 }); segs.Add(new PreviewSegment { X1 = w, Y1 = 0, X2 = w, Y2 = cl });
                    segs.Add(new PreviewSegment { X1 = w, Y1 = cl, X2 = w - cw, Y2 = cl }); segs.Add(new PreviewSegment { X1 = w - cw, Y1 = cl, X2 = w - cw, Y2 = d });
                    segs.Add(new PreviewSegment { X1 = w - cw, Y1 = d, X2 = 0, Y2 = d }); segs.Add(new PreviewSegment { X1 = 0, Y1 = d, X2 = 0, Y2 = 0 });
                    AddRectSeg(segs, arm, 0, w - arm, back);
                    if (s.SlidingDoor) { double tw = Math.Max(700, (w - cw) * 0.62); AddRectSeg(segs, (w - cw - tw) / 2, d + 350, (w - cw + tw) / 2, d + 950); }
                }
                else
                {
                    segs.Add(new PreviewSegment { X1 = 0, Y1 = 0, X2 = w, Y2 = 0 }); segs.Add(new PreviewSegment { X1 = w, Y1 = 0, X2 = w, Y2 = d });
                    segs.Add(new PreviewSegment { X1 = w, Y1 = d, X2 = cw, Y2 = d }); segs.Add(new PreviewSegment { X1 = cw, Y1 = d, X2 = cw, Y2 = cl });
                    segs.Add(new PreviewSegment { X1 = cw, Y1 = cl, X2 = 0, Y2 = cl }); segs.Add(new PreviewSegment { X1 = 0, Y1 = cl, X2 = 0, Y2 = 0 });
                    AddRectSeg(segs, arm, 0, w - arm, back);
                    if (s.SlidingDoor) { double tw = Math.Max(700, (w - cw) * 0.62); AddRectSeg(segs, cw + (w - cw - tw) / 2, d + 350, cw + (w - cw + tw) / 2, d + 950); }
                }
            }
            else if (s.Kind == FurnitureKind.WcSet)
            {
                double sx = s.FlipL ? -1.0 : 1.0, ox = s.FlipL ? w : 0.0;
                Func<double, double> mx = x => ox + sx * x;
                Action<double, double, double, double> rT = (x1, y1, x2, y2) =>
                    AddRectSeg(segs, Math.Min(mx(x1), mx(x2)), Math.Min(y1, y2), Math.Max(mx(x1), mx(x2)), Math.Max(y1, y2));
                double lavW = Math.Min(750, w * 0.30), shW = Math.Min(950, w * 0.38);
                rT(0, 0, lavW, 480); rT(lavW * 0.16, 70, lavW * 0.84, 420);
                double wcX = lavW + Math.Max(220, (w - lavW - shW) * 0.5);
                rT(wcX - 190, 20, wcX + 190, 200); rT(wcX - 175, 200, wcX + 175, 650); AddCircleSeg(segs, mx(wcX), 440, 120, 12);
                segs.Add(new PreviewSegment { X1 = mx(w - shW), Y1 = 0, X2 = mx(w - shW), Y2 = d });
                AddCircleSeg(segs, mx(w - shW * 0.5), d * 0.5, 45, 10);
            }
            else if (s.Kind == FurnitureKind.StairU)
            {
                double sx = s.FlipL ? -1.0 : 1.0, ox = s.FlipL ? w : 0.0;
                Func<double, double> mx = x => ox + sx * x;
                double gap = Math.Min(160.0, w * 0.08), fw = (w - gap) * 0.5;
                double land = Math.Min(fw, d * 0.30), run = Math.Max(600.0, d - land);
                int rpf = Math.Max(5, (Math.Max(13, s.Seats < 10 ? 21 : s.Seats) - 1) / 2);
                double tr = run / rpf;
                AddRectSeg(segs, 0, 0, w, d);
                segs.Add(new PreviewSegment { X1 = mx(fw), Y1 = 0, X2 = mx(fw), Y2 = run });
                segs.Add(new PreviewSegment { X1 = mx(w - fw), Y1 = 0, X2 = mx(w - fw), Y2 = run });
                segs.Add(new PreviewSegment { X1 = mx(fw), Y1 = run, X2 = mx(w - fw), Y2 = run });
                for (int i = 1; i <= rpf; i++)
                {
                    segs.Add(new PreviewSegment { X1 = mx(0), Y1 = i * tr, X2 = mx(fw), Y2 = i * tr });
                    segs.Add(new PreviewSegment { X1 = mx(w - fw), Y1 = i * tr, X2 = mx(w), Y2 = i * tr });
                }
                double x1 = mx(fw * 0.5), x2 = mx(w - fw * 0.5), yl = run + land * 0.5;
                AddCircleSeg(segs, x1, tr * 0.5, 60, 10);
                segs.Add(new PreviewSegment { X1 = x1, Y1 = tr * 0.5, X2 = x1, Y2 = yl, IsDashed = true });
                segs.Add(new PreviewSegment { X1 = x1, Y1 = yl, X2 = x2, Y2 = yl, IsDashed = true });
                segs.Add(new PreviewSegment { X1 = x2, Y1 = yl, X2 = x2, Y2 = tr * 0.5, IsDashed = true });
            }
            else if (s.Kind == FurnitureKind.Elevator)
            {
                double wt = 110.0, dw = Math.Min(w - 2 * wt - 100, Math.Max(650, w * 0.48));
                AddRectSeg(segs, 0, 0, w, d);
                AddRectSeg(segs, wt, wt, w - wt, d - wt);
                segs.Add(new PreviewSegment { X1 = wt, Y1 = wt, X2 = w - wt, Y2 = d - wt, IsDashed = true });
                segs.Add(new PreviewSegment { X1 = w - wt, Y1 = wt, X2 = wt, Y2 = d - wt, IsDashed = true });
                AddRectSeg(segs, (w - dw) * 0.5, 0, (w + dw) * 0.5, wt);
            }
        }
    }
}
