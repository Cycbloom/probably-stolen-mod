using System;

namespace DumpingGroundMap
{
    /// <summary>Let either optional controller position the expanded ground without a DLL dependency.</summary>
    internal static class GroundLayoutBridge
    {
        internal const string ScaleId = "local.container.window.scale";
        internal const string ScaleKey = "scale_scavenging_ground";
        private const string ResizeId = "eotn_container_window_resize";
        private const string DragKey = "view.shop_panel_drag";
        private static bool scaleWarned, resizeWarned;
        private static string previous;

        internal static bool ControlsGround
        {
            get
            {
                string controller = Enabled(ScaleId, ScaleKey, ref scaleWarned) ? ScaleId
                    : Enabled(ResizeId, DragKey, ref resizeWarned) ? ResizeId : null;
                if (controller != previous)
                {
                    ModLogger.Info(Prefix(controller ?? previous) + "Ground layout "
                        + (controller == null ? "returned to Scrapyard Expansion"
                           : controller == ScaleId ? "delegated to Container Window Scale"
                           : "delegated to Container Window Resize"));
                    previous = controller;
                }
                return controller != null;
            }
        }

        private static string Prefix(string id)
        {
            return id == ScaleId ? "[compat:container-window-scale] " : "[compat:container-window-resize] ";
        }

        private static bool Enabled(string id, string key, ref bool warned)
        {
            // Recheck live settings on Show/Validate, including late registration.
            try
            {
                if (!ModHelper.IsModRunning(id)) return false;
                ModConfig config = ModHelper.GetConfig(id);
                ConfigEntry<bool> option = config == null ? null : config.Get(key) as ConfigEntry<bool>;
                if (option != null) return option.Value;
                if (!warned) ModLogger.Warning(Prefix(id) + key + " not registered; yielding layout");
            }
            catch (Exception ex)
            {
                if (!warned) ModLogger.Warning(Prefix(id) + key + " unavailable; yielding layout: " + ex.Message);
            }
            warned = true;
            return true;
        }

        internal static void Reset()
        {
            previous = null;
            scaleWarned = resizeWarned = false;
        }
    }
}
