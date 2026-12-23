using System;
using System.Drawing;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.Windows;
using Autodesk.Windows;
using VTARCH.BlockStudio.Services;
using VTARCH.BlockStudio.UI;

[assembly: ExtensionApplication(typeof(VTARCH.BlockStudio.PluginEntry))]
[assembly: CommandClass(typeof(VTARCH.BlockStudio.PluginEntry))]

namespace VTARCH.BlockStudio
{
    public sealed class PluginEntry : IExtensionApplication
    {
        private static PaletteSet _palette;
        private static StudioControl _control;
        private static readonly Guid PaletteGuid = new Guid("7E4C87D0-16BE-42D7-D8FF-360E4BDE7123");
        private static Func<string> _pendingAction;
        private static Action<string> _pendingCallback;

        internal static void RunInCommandContext(Func<string> action, Action<string> onDone = null)
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null)
            {
                onDone?.Invoke("Chua co ban ve nao dang mo.");
                return;
            }
            _pendingAction = action;
            _pendingCallback = onDone;
            // Cancel any active command cleanly (\x03\x03) and run in proper AutoCAD Modal Command Context (prevents WPF PaletteSet deadlock!)
            doc.SendStringToExecute("\x03\x03_VT_EXEC ", true, false, false);
        }

        [CommandMethod("VT_EXEC", CommandFlags.Modal)]
        public static void ExecutePendingStudioAction()
        {
            var act = _pendingAction;
            var cb = _pendingCallback;
            _pendingAction = null;
            _pendingCallback = null;
            if (act == null) return;

            string msg;
            try
            {
                msg = act();
            }
            catch (System.Exception ex)
            {
                msg = "Loi: " + ex.Message;
            }

            if (cb != null)
            {
                try
                {
                    if (_control != null)
                        _control.Dispatcher.BeginInvoke(new Action(() => cb(msg)));
                    else
                        cb(msg);
                }
                catch { }
            }
        }

        public void Initialize()
        {
            if (ComponentManager.Ribbon != null)
                RibbonBuilder.EnsureRibbonTab();
            else
                ComponentManager.ItemInitialized += OnRibbonItemInitialized;

            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc != null)
                doc.Editor.WriteMessage("\n[VTARCH Block Studio v7.0 All-in-One] Da san sang (AI MCP 1-Click + SketchUp .rbz + Layout A3 + PDF dung ty le)! Go VTSTUDIO hoac VTMCP.\n");
        }

        private static void OnRibbonItemInitialized(object sender, RibbonItemEventArgs e)
        {
            if (ComponentManager.Ribbon != null)
            {
                ComponentManager.ItemInitialized -= OnRibbonItemInitialized;
                RibbonBuilder.EnsureRibbonTab();
            }
        }

        public void Terminate() { }

        [CommandMethod("VTSTUDIO")]
        [CommandMethod("VTSTUDIO42")]
        public static void OpenStudio()
        {
            RibbonBuilder.EnsureRibbonTab();
            if (_palette == null)
            {
                _palette = new PaletteSet("VTARCH Block Studio v7.0", PaletteGuid)
                {
                    Style = PaletteSetStyles.ShowAutoHideButton | PaletteSetStyles.ShowCloseButton | PaletteSetStyles.ShowPropertiesMenu,
                    MinimumSize = new Size(415, 620),
                    Size = new Size(460, 800),
                    DockEnabled = DockSides.Left | DockSides.Right | DockSides.None
                };
                _control = new StudioControl();
                _palette.AddVisual("Block Studio v3.1", _control);
            }
            _palette.Visible = true;
            _palette.KeepFocus = false;
            _control?.RefreshLibraryList();
        }

        [CommandMethod("VTRIBBON")]
        public static void BuildRibbonCmd() => RibbonBuilder.EnsureRibbonTab();

        [CommandMethod("VTCLEAN")]
        public static void CleanDrawingCmd()
        {
            string msg = CadBlockEngine.AutoCleanDrawing();
            Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage("\n[VTARCH] " + msg + "\n");
        }

        [CommandMethod("VTFLIPLR")]
        public static void FlipLrCmd()
        {
            string msg = CadBlockEngine.FlipSelectedBlocks(true);
            Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage("\n[VTARCH] " + msg + "\n");
        }

        [CommandMethod("VTFLIPIO")]
        public static void FlipIoCmd()
        {
            string msg = CadBlockEngine.FlipSelectedBlocks(false);
            Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage("\n[VTARCH] " + msg + "\n");
        }

        [CommandMethod("VTBASEPT")]
        public static void BasePtCmd()
        {
            string msg = CadBlockEngine.ChangeSelectedBlockBasePoint();
            Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage("\n[VTARCH] " + msg + "\n");
        }

        [CommandMethod("VTDIM3")]
        public static void Dim3Cmd()
        {
            string msg = CadBlockEngine.AutoDimMultiLayer();
            Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage("\n[VTARCH] " + msg + "\n");
        }

        [CommandMethod("VTROOM")]
        [CommandMethod("VTAREA_PT")]
        public static void RoomAreaCmd()
        {
            string msg = CadBlockEngine.PlaceRoomTagByPoints("PHÒNG", "KT- Ghi Chu");
            Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage("\n[VTARCH] " + msg + "\n");
        }

        [CommandMethod("VTAREA_PL")]
        public static void RoomAreaObjCmd()
        {
            string msg = CadBlockEngine.PlaceRoomTagByObject("PHÒNG", "KT- Ghi Chu");
            Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage("\n[VTARCH] " + msg + "\n");
        }

        [CommandMethod("VTPLOT")]
        public static void QuickPlotCmd()
        {
            string msg = PlotEngine.QuickExportPdfWindow(colorAccentMode: true, paper: "A3", customFolder: PlotEngine.LoadCustomOutputFolder(), askSave: PlotEngine.LoadAskEveryTime());
            Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage("\n[VTARCH] " + msg + "\n");
        }

        [CommandMethod("VTIMG")]
        public static void QuickImgCmd()
        {
            string msg = PlotEngine.QuickExportImageWindow(colorAccentMode: true, preset: "PNG_4K", customFolder: PlotEngine.LoadCustomOutputFolder(), askSave: PlotEngine.LoadAskEveryTime());
            Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage("\n[VTARCH] " + msg + "\n");
        }

        [CommandMethod("VTPLOTSET")]
        public static void NormalizePlotCmd()
        {
            string msg = PlotEngine.NormalizePlotLayers(colorAccentMode: true);
            Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage("\n[VTARCH] " + msg + "\n");
        }

        [CommandMethod("INPRO")]
        [CommandMethod("SETKTSEQ")]
        [CommandMethod("RESETPRO")]
        public static void OpenLayoutTabCmd()
        {
            OpenStudio();
            _control?.SelectPlotLayoutTab();
        }

        [CommandMethod("VTSCHED")]
        public static void ScheduleCmd()
        {
            string msg = CadBlockEngine.GenerateDoorSchedule(true, true, false);
            Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage("\n[VTARCH] " + msg + "\n");
        }

        [CommandMethod("VTLAYERS")]
        public static void SetupLayersCmd()
        {
            string msg = StandardEngine.SetupStandardLayers(themeIndex: 0, useCustomPreset: false);
            Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage("\n[VTARCH] " + msg + "\n");
        }

        [CommandMethod("VTSTYLE")]
        public static void SetupStylesCmd()
        {
            string msg = StandardEngine.SetupStandardStyles(activeScaleDenom: 100);
            Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage("\n[VTARCH] " + msg + "\n");
        }

        [CommandMethod("VTBYLAYER")]
        public static void ForceByLayerCmd()
        {
            string msg = StandardEngine.ForceAllEntitiesByLayerAndRemapJunk();
            Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage("\n[VTARCH] " + msg + "\n");
        }

        [CommandMethod("VTLAYON")]
        public static void AllLayersOnCmd()
        {
            string msg = StandardEngine.ToggleLayerGroup("ALL_ON");
            Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage("\n[VTARCH] " + msg + "\n");
        }

        [CommandMethod("VTLAYOUT")]
        public static void CreateLayoutCmd()
        {
            string msg = LayoutEngine.CreateLayoutFromModelWindow("KT-01", "MẶT BẰNG KIẾN TRÚC", "CÔNG TRÌNH NHÀ Ở", 100, "A3", true);
            Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage("\n[VTARCH] " + msg + "\n");
        }

        [CommandMethod("VTVPSCALE")]
        public static void SetViewportScaleCmd()
        {
            string msg = LayoutEngine.SetSelectedViewportScale(100);
            Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage("\n[VTARCH] " + msg + "\n");
        }

        [CommandMethod("VTVPLOCK")]
        public static void ToggleViewportLockCmd()
        {
            string msg = LayoutEngine.ToggleSelectedViewportLock();
            Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage("\n[VTARCH] " + msg + "\n");
        }

        [CommandMethod("VTSU")]
        public static void ExportSketchUpSingleCmd()
        {
            string msg = SketchUpEngine.ExportSingleFloorToSketchUp(
                includeFurniture: false, includeAxes: true, generateRuby3D: true, wallHeightMm: 3600,
                customFolder: PlotEngine.LoadCustomOutputFolder(), askSave: PlotEngine.LoadAskEveryTime());
            Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage("\n[VTARCH] " + msg + "\n");
        }

        [CommandMethod("VTSU_STACK")]
        public static void ExportSketchUpStackCmd()
        {
            string msg = SketchUpEngine.ExportMultiFloorStackToSketchUp(
                includeFurniture: false, includeAxes: true, generateRuby3D: true, defaultHeightMm: 3600,
                customFolder: PlotEngine.LoadCustomOutputFolder(), askSave: PlotEngine.LoadAskEveryTime());
            Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage("\n[VTARCH] " + msg + "\n");
        }

        [CommandMethod("VTMCP")]
        public static void ToggleMcpCmd()
        {
            var st = McpControlEngine.GetStatus();
            string msg = McpControlEngine.SetMcpState(!st.Enabled, st.ReadOnly);
            Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage("\n[VTARCH AI MCP] " + msg + "\n");
        }

        [CommandMethod("VTMCP_AGY")]
        public static void ConfigMcpAgyCmd()
        {
            string msg = McpControlEngine.ConfigureAiClient(isAntigravity: true);
            Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage("\n[VTARCH AI MCP] " + msg + "\n");
        }
    }
}
