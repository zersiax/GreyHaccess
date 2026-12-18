using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using TMPro;
using UnityEngine;

namespace GreyHaccess
{
    /// <summary>
    /// Handles accessibility for the Mapa (network map) window.
    /// Announces map state, node scans, saved IPs, and provides
    /// keyboard navigation for saved computers list.
    /// </summary>
    public static class MapHandler
    {
        #region Fields

        private static Mapa _map;

        internal static void FocusWindow(Mapa window)
        {
            if (_map != window) _savedPcIndex = -1;
            _map = window;
        }
        private static int _savedPcIndex = -1;
        /// <summary>Cached reflection for Mapa.showingSavedPcs (private bool).</summary>
        private static FieldInfo _showingSavedPcsField;

        /// <summary>Cached reflection for ViewSavedComputers.itemPcs (private List&lt;ItemSavedPc&gt;).</summary>
        private static FieldInfo _itemPcsField;

        #endregion

        #region Registration

        /// <summary>
        /// Registers Harmony patches for map accessibility.
        /// </summary>
        public static void Register(HarmonyLib.Harmony harmony)
        {
            try
            {
                // Cache reflection fields
                _showingSavedPcsField = AccessTools.Field(typeof(Mapa), "showingSavedPcs");
                _itemPcsField = AccessTools.Field(typeof(ViewSavedComputers), "itemPcs");

                // ResumeScanIp — announce scanned node
                var scanIpMethod = AccessTools.Method(typeof(Mapa), "ResumeScanIp",
                    new Type[] { typeof(string), typeof(Vector2) });
                if (scanIpMethod != null)
                {
                    harmony.Patch(scanIpMethod,
                        postfix: new HarmonyMethod(typeof(MapHandler), nameof(ResumeScanIp_Postfix)));
                    MelonLogger.Msg("Patched Mapa.ResumeScanIp");
                }

                // OnViewSavedComputers — announce panel toggle
                var viewSavedMethod = AccessTools.Method(typeof(Mapa), "OnViewSavedComputers");
                if (viewSavedMethod != null)
                {
                    harmony.Patch(viewSavedMethod,
                        postfix: new HarmonyMethod(typeof(MapHandler), nameof(OnViewSavedComputers_Postfix)));
                    MelonLogger.Msg("Patched Mapa.OnViewSavedComputers");
                }

                // CloseSavedComputers — announce panel closed
                var closeSavedMethod = AccessTools.Method(typeof(Mapa), "CloseSavedComputers");
                if (closeSavedMethod != null)
                {
                    harmony.Patch(closeSavedMethod,
                        prefix: new HarmonyMethod(typeof(MapHandler), nameof(BeforeCloseSavedComputers)));
                    MelonLogger.Msg("Patched Mapa.CloseSavedComputers");
                }

                // OnConfigureNetworks — announce add computer
                var configNetMethod = AccessTools.Method(typeof(Mapa), "OnConfigureNetworks");
                if (configNetMethod != null)
                {
                    harmony.Patch(configNetMethod,
                        postfix: new HarmonyMethod(typeof(MapHandler), nameof(OnConfigureNetworks_Postfix)));
                    MelonLogger.Msg("Patched Mapa.OnConfigureNetworks");
                }

                // ResumeConnectionWindow — announce map loaded with connection data
                var resumeConnMethod = AccessTools.Method(typeof(Mapa), "ResumeConnectionWindow",
                    new Type[] { typeof(string) });
                if (resumeConnMethod != null)
                {
                    harmony.Patch(resumeConnMethod,
                        postfix: new HarmonyMethod(typeof(MapHandler), nameof(ResumeConnectionWindow_Postfix)));
                    MelonLogger.Msg("Patched Mapa.ResumeConnectionWindow");
                }

                MelonLogger.Msg("MapHandler patches registered");
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"MapHandler.Register failed: {ex.Message}");
            }
        }

        #endregion

        #region Patch Callbacks

        /// <summary>
        /// Announces when an IP scan result appears on the map.
        /// </summary>
        private static void ResumeScanIp_Postfix(string ipAddress)
        {
            try
            {
                DebugLogger.Log(LogCategory.Handler, "Map", $"Scanned: {ipAddress}");
                ScreenReader.Say(Loc.Get("map_node_scanned", ipAddress));
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Map", $"ResumeScanIp_Postfix error: {ex.Message}");
            }
        }

        /// <summary>
        /// Announces saved computers panel state after toggle.
        /// </summary>
        private static void OnViewSavedComputers_Postfix(Mapa __instance)
        {
            try
            {
                _map = __instance;
                bool showing = GetShowingSavedPcs();
                if (showing)
                {
                    _savedPcIndex = -1;
                    var items = GetSavedPcItems();
                    int count = items?.Count ?? 0;
                    ScreenReader.Say(Loc.Get("map_saved_opened", count));
                }
                else
                {
                    ScreenReader.Say(Loc.Get("map_saved_closed"));
                }
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Map", $"OnViewSavedComputers_Postfix error: {ex.Message}");
            }
        }

        /// <summary>
        /// Announces saved computers panel closed.
        /// </summary>
        private static void BeforeCloseSavedComputers(Mapa __instance, bool ___showingSavedPcs)
        {
            // Start hides the panel and the toggle clears this flag before
            // calling Close. Only a direct close needs its own announcement.
            if (!___showingSavedPcs) return;
            _map = __instance;
            ScreenReader.Say(Loc.Get("map_saved_closed"));
        }

        /// <summary>
        /// Announces add computer mode.
        /// </summary>
        private static void OnConfigureNetworks_Postfix(Mapa __instance)
        {
            try
            {
                _map = __instance;
                ScreenReader.Say(Loc.Get("map_add_computer"));
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Map", $"OnConfigureNetworks_Postfix error: {ex.Message}");
            }
        }

        /// <summary>
        /// Announces map loaded with saved IP count.
        /// </summary>
        private static void ResumeConnectionWindow_Postfix(Mapa __instance)
        {
            try
            {
                _map = __instance;
                int ipCount = __instance.visitedIps?.options?.Count ?? 0;
                DebugLogger.Log(LogCategory.Handler, "Map", $"Map loaded, {ipCount} history entries");
                ScreenReader.Say(Loc.Get("map_loaded", ipCount));
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Map", $"ResumeConnectionWindow_Postfix error: {ex.Message}");
            }
        }

        #endregion

        #region Update

        /// <summary>
        /// Called from Main.OnUpdate(). Handles map navigation keys.
        /// </summary>
        public static void Update()
        {
            if (_map == null || !_map.isActiveAndEnabled || Main.ControlHeld || Main.AltHeld) return;

            try
            {
                if (!_map.IsFocused()) return;
            }
            catch
            {
                _map = null;
                return;
            }

            bool inputFocused = IsAnyInputFocused();

            // Check if saved computers panel is showing
            if (GetShowingSavedPcs())
            {
                if (!inputFocused) UpdateSavedComputers();
                return;
            }

            // Main map view
            if (!inputFocused)
            {
                UpdateMapView();
            }
        }

        #endregion

        #region Map View Navigation

        /// <summary>
        /// Handles map view keys: IP navigation, scanning, centering.
        /// </summary>
        private static void UpdateMapView()
        {
            // Up/Down: navigate saved IPs in dropdown
            if (Input.GetKeyDown(KeyCode.UpArrow))
            {
                _map.OnPrevNodo();
                AnnounceSavedIp();
            }
            else if (Input.GetKeyDown(KeyCode.DownArrow))
            {
                _map.OnNextNodo();
                AnnounceSavedIp();
            }

            // Enter: scan the current IP
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                DebugLogger.LogInput("Enter", "Scan IP");
                _map.ScanIP();
            }

            // S: toggle saved computers panel
            if (Input.GetKeyDown(KeyCode.S))
            {
                DebugLogger.LogInput("S", "Toggle saved computers");
                _map.OnViewSavedComputers();
            }

            // N: add new computer
            if (Input.GetKeyDown(KeyCode.N))
            {
                DebugLogger.LogInput("N", "Add computer");
                _map.OnConfigureNetworks();
            }

            // C: center on player
            if (Input.GetKeyDown(KeyCode.C))
            {
                DebugLogger.LogInput("C", "Center on player");
                _map.OnCenterPlayer();
                ScreenReader.Say(Loc.Get("map_centered"));
            }

            // B: start bounce connections
            if (Input.GetKeyDown(KeyCode.B))
            {
                DebugLogger.LogInput("B", "Bounce connections");
                _map.OnStartBounceConnections(false);
            }

            // F2: read current state
            if (Input.GetKeyDown(KeyCode.F2))
            {
                AnnounceMapState();
            }
        }

        /// <summary>
        /// Announces the currently selected saved IP from the dropdown.
        /// </summary>
        private static void AnnounceSavedIp()
        {
            var options = _map.visitedIps?.options;
            if (options == null || options.Count == 0)
            {
                ScreenReader.Say(Loc.Get("map_no_saved_ips"));
                return;
            }

            // Prev/Next update the address field. The dropdown resets after every selection.
            string ip = (_map.visorNodo?.text ?? "").CensorAddress();
            int index = options.FindIndex(option => option.text == ip);
            int count = options.Count;
            if (index < 0)
            {
                AnnounceMapState();
                return;
            }

            string announcement = Loc.Get("map_saved_ip", ip, index + 1, count);
            DebugLogger.Log(LogCategory.Handler, "Map", $"Saved IP {index + 1}/{count}: {ip}");
            ScreenReader.Say(announcement);
        }

        /// <summary>
        /// Announces current map state via F2.
        /// </summary>
        private static void AnnounceMapState()
        {
            string visor = _map.visorNodo?.inputType == TMP_InputField.InputType.Password
                ? Loc.Get("hidden_value") : _map.visorNodo?.text ?? "";
            int ipCount = _map.visitedIps?.options?.Count ?? 0;

            string announcement = Loc.Get("map_state", visor, ipCount);
            DebugLogger.LogInput("F2", $"Map state: visor={visor}, {ipCount} saved IPs");
            ScreenReader.Say(announcement);
        }

        #endregion

        #region Saved Computers Navigation

        /// <summary>
        /// Handles Up/Down/Enter/Delete for saved computers list.
        /// </summary>
        private static void UpdateSavedComputers()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                _map.CloseSavedComputers();
                return;
            }

            var items = GetSavedPcItems();
            if (items == null || items.Count == 0) return;
            int count = items.Count;

            // Up: previous saved PC
            if (Input.GetKeyDown(KeyCode.UpArrow))
            {
                _savedPcIndex = Math.Max(0, _savedPcIndex - 1);
                AnnounceSavedPc(items, _savedPcIndex, count);
            }
            // Down: next saved PC
            else if (Input.GetKeyDown(KeyCode.DownArrow))
            {
                if (_savedPcIndex < 0)
                    _savedPcIndex = 0;
                else
                    _savedPcIndex = Math.Min(count - 1, _savedPcIndex + 1);
                AnnounceSavedPc(items, _savedPcIndex, count);
            }
            // Enter: connect to selected PC
            else if ((Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                && _savedPcIndex >= 0 && _savedPcIndex < count)
            {
                DebugLogger.LogInput("Enter", "Connect to saved PC");
                items[_savedPcIndex].OnConnect();
            }
            // Delete: delete selected PC
            else if (Input.GetKeyDown(KeyCode.Delete)
                && _savedPcIndex >= 0 && _savedPcIndex < count)
            {
                DebugLogger.LogInput("Delete", "Delete saved PC");
                items[_savedPcIndex].OnDeleteItem();
                ScreenReader.Say(Loc.Get("map_pc_deleted"));
            }
            // E: edit selected PC
            else if (Input.GetKeyDown(KeyCode.E)
                && _savedPcIndex >= 0 && _savedPcIndex < count)
            {
                DebugLogger.LogInput("E", "Edit saved PC");
                items[_savedPcIndex].OnEditItem();
                ScreenReader.Say(Loc.Get("map_pc_editing"));
            }
        }

        /// <summary>
        /// Announces a saved PC entry: user, IP, position.
        /// </summary>
        private static void AnnounceSavedPc(List<ItemSavedPc> items, int index, int count)
        {
            if (index < 0 || index >= count) return;

            var item = items[index];
            string user = item.user?.text ?? "";
            string ip = item.ipAddress?.text ?? "";

            string announcement = Loc.Get("map_saved_pc", user, ip, index + 1, count);
            DebugLogger.Log(LogCategory.Handler, "Map", $"Saved PC {index + 1}/{count}: {user}@{ip}");
            ScreenReader.Say(announcement);
        }

        #endregion

        #region Helpers

        /// <summary>
        /// Gets the showingSavedPcs state via reflection.
        /// </summary>
        private static bool GetShowingSavedPcs()
        {
            if (_map == null || _showingSavedPcsField == null) return false;
            try
            {
                return (bool)_showingSavedPcsField.GetValue(_map);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Gets the saved PC items list via reflection on ViewSavedComputers.
        /// </summary>
        private static List<ItemSavedPc> GetSavedPcItems()
        {
            if (_map?.savedComputers == null || _itemPcsField == null) return null;
            try
            {
                return _itemPcsField.GetValue(_map.savedComputers) as List<ItemSavedPc>;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Checks if any TMP_InputField is currently focused.
        /// </summary>
        private static bool IsAnyInputFocused()
        {
            var selected = UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject;
            if (selected == null) return false;
            var input = selected.GetComponent<TMP_InputField>();
            return input != null && input.isFocused;
        }

        #endregion
    }
}
