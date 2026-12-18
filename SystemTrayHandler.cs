using System;
using System.Collections.Generic;
using HarmonyLib;
using MelonLoader;
using TMPro;
using UnityEngine;

namespace GreyHaccess
{
    /// <summary>
    /// Handles accessibility for the system tray (top bar widgets) and
    /// sub-panels like the WiFi network list and connection dialog.
    /// F8 enters tray mode; Left/Right navigate items; Enter activates;
    /// Escape exits. When a panel is open, Up/Down navigate its contents.
    /// </summary>
    public static partial class SystemTrayHandler
    {
        #region Types

        /// <summary>
        /// Represents a navigable system tray item.
        /// </summary>
        private class TrayItem
        {
            public string Name;
            public Action Activate;
            public Func<string> GetStatus;
        }

        #endregion

        #region Fields

        private static bool _trayMode;
        private static int _trayIndex;
        private static List<TrayItem> _trayItems;

        /// <summary>
        /// True when system tray navigation is active.
        /// Other handlers should check this to avoid processing input.
        /// </summary>
        public static bool IsTrayMode => _trayMode;

        /// <summary>
        /// True when focus announcements should be suppressed
        /// (e.g. during WiFi dialog transition).
        /// </summary>
        public static bool SuppressFocusAnnouncements;

        // WiFi network list navigation
        private static bool _wifiPanelOpen;
        private static int _networkIndex = -1;
        private static List<NetworkItem> _networkItems = new List<NetworkItem>();

        #endregion

        #region Registration

        /// <summary>
        /// Registers Harmony patches for system tray accessibility.
        /// </summary>
        public static void Register(HarmonyLib.Harmony harmony)
        {
            try
            {
                harmony.Patch(AccessTools.Method(typeof(ClipboardUI), nameof(ClipboardUI.AddCopyText)),
                    prefix: new HarmonyMethod(typeof(SystemTrayHandler), nameof(BeforeClipboardChange)));
            }
            catch (Exception ex) { MelonLogger.Error($"Clipboard hooks failed: {ex.Message}"); }
            try
            {
                // Patch NetworksUI.ResumeWifiSearch — announce network list populated
                var resumeWifiMethod = AccessTools.Method(typeof(NetworksUI), "ResumeWifiSearch");
                if (resumeWifiMethod != null)
                {
                    harmony.Patch(resumeWifiMethod,
                        postfix: new HarmonyMethod(typeof(SystemTrayHandler), nameof(ResumeWifiSearch_Postfix)));
                    MelonLogger.Msg("Patched NetworksUI.ResumeWifiSearch");
                }

                // Patch NetworksUI.OnHideNetworks — announce panel closed
                var hideNetsMethod = AccessTools.Method(typeof(NetworksUI), "OnHideNetworks");
                if (hideNetsMethod != null)
                {
                    harmony.Patch(hideNetsMethod,
                        postfix: new HarmonyMethod(typeof(SystemTrayHandler), nameof(OnHideNetworks_Postfix)));
                    MelonLogger.Msg("Patched NetworksUI.OnHideNetworks");
                }

                // Patch NetworksUI.EnableWifiRemote — announce WiFi connected
                var enableWifiMethod = AccessTools.Method(typeof(NetworksUI), "EnableWifiRemote");
                if (enableWifiMethod != null)
                {
                    harmony.Patch(enableWifiMethod,
                        postfix: new HarmonyMethod(typeof(SystemTrayHandler), nameof(EnableWifiRemote_Postfix)));
                    MelonLogger.Msg("Patched NetworksUI.EnableWifiRemote");
                }

                // Patch NetworksUI.EnableEthernetClientRpc — announce Ethernet result
                var enableEthMethod = AccessTools.Method(typeof(NetworksUI), "EnableEthernetClientRpc",
                    new Type[] { typeof(string), typeof(string), typeof(bool) });
                if (enableEthMethod != null)
                {
                    harmony.Patch(enableEthMethod,
                        postfix: new HarmonyMethod(typeof(SystemTrayHandler), nameof(EnableEthernetClientRpc_Postfix)));
                    MelonLogger.Msg("Patched NetworksUI.EnableEthernetClientRpc");
                }

                // Patch NetConnDialog.SetInfoNet — announce WiFi password dialog
                var setInfoNetMethod = AccessTools.Method(typeof(NetConnDialog), "SetInfoNet",
                    new Type[] { typeof(string), typeof(string) });
                if (setInfoNetMethod != null)
                {
                    harmony.Patch(setInfoNetMethod,
                        postfix: new HarmonyMethod(typeof(SystemTrayHandler), nameof(SetInfoNet_Postfix)));
                    MelonLogger.Msg("Patched NetConnDialog.SetInfoNet");
                }

                // Patch NetworksUI.ShowMessage — announce status messages
                var showMsgMethod = AccessTools.Method(typeof(NetworksUI), "ShowMessage",
                    new Type[] { typeof(string) });
                if (showMsgMethod != null)
                {
                    harmony.Patch(showMsgMethod,
                        postfix: new HarmonyMethod(typeof(SystemTrayHandler), nameof(ShowMessage_Postfix)));
                    MelonLogger.Msg("Patched NetworksUI.ShowMessage");
                }

                MelonLogger.Msg("SystemTrayHandler patches registered");
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"SystemTrayHandler.Register failed: {ex.Message}");
            }
        }

        #endregion

        #region Patch Callbacks

        /// <summary>
        /// Announces WiFi search results and populates network item list.
        /// </summary>
        private static void ResumeWifiSearch_Postfix(NetworksUI __instance)
        {
            try
            {
                // The answer can arrive after the player has already closed the panel.
                if (!__instance.gameObject.activeInHierarchy) return;
                _wifiPanelOpen = true;
                _networkIndex = -1;
                RefreshNetworkItems();

                // ShowMessage reports an empty list. Opening the panel can also start a
                // tutorial page, so wait for it instead of cutting it off.
                if (_networkItems.Count > 0)
                    ScreenReader.SayQueued(Loc.Get("tray_wifi_networks_found", _networkItems.Count));
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "SystemTray", $"ResumeWifiSearch_Postfix error: {ex.Message}");
            }
        }

        /// <summary>
        /// Announces WiFi connection dialog and focuses the password field.
        /// </summary>
        private static void SetInfoNet_Postfix(NetConnDialog __instance, string essid)
        {
            try
            {
                // Exit tray mode since we're now in a dialog
                _trayMode = false;
                _wifiPanelOpen = false;

                // Clear suppression now that we're announcing our own message
                SuppressFocusAnnouncements = false;

                // Silence any queued speech, then announce clearly
                ScreenReader.Stop();
                string announcement = Loc.Get("tray_wifi_password", essid);
                ScreenReader.Say(announcement);

                // Focus the password input field so typing works
                if (__instance.password != null)
                {
                    __instance.password.Select();
                    __instance.password.ActivateInputField();
                }
            }
            catch (Exception ex)
            {
                SuppressFocusAnnouncements = false;
                DebugLogger.Log(LogCategory.Handler, "SystemTray", $"SetInfoNet_Postfix error: {ex.Message}");
            }
        }

        /// <summary>
        /// Announces WiFi panel closed.
        /// </summary>
        private static void OnHideNetworks_Postfix()
        {
            try
            {
                _wifiPanelOpen = false;
                _networkIndex = -1;
                _networkItems.Clear();
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "SystemTray", $"OnHideNetworks_Postfix error: {ex.Message}");
            }
        }

        /// <summary>
        /// Announces WiFi connected and returns focus to desktop.
        /// </summary>
        private static void EnableWifiRemote_Postfix()
        {
            try
            {
                ScreenReader.Say(Loc.Get("tray_wifi_connected"));

                // Return focus to desktop so user can continue
                if (DesktopFinder.Singleton != null)
                    DesktopFinder.Singleton.SetFocus();
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "SystemTray", $"EnableWifiRemote_Postfix error: {ex.Message}");
            }
        }

        /// <summary>
        /// Announces Ethernet connection result.
        /// </summary>
        private static void EnableEthernetClientRpc_Postfix(string output, bool success)
        {
            try
            {
                if (success)
                {
                    ScreenReader.Say(Loc.Get("tray_ethernet_connected"));
                    if (DesktopFinder.Singleton != null)
                        DesktopFinder.Singleton.SetFocus();
                }
                else
                {
                    ScreenReader.Say(Loc.Get("tray_ethernet_failed", output));
                }
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "SystemTray", $"EnableEthernetClientRpc_Postfix error: {ex.Message}");
            }
        }

        /// <summary>
        /// Announces network status messages (searching, disabling, etc.).
        /// </summary>
        private static void ShowMessage_Postfix(string message)
        {
            try
            {
                ScreenReader.SayQueued(message);
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "SystemTray", $"ShowMessage_Postfix error: {ex.Message}");
            }
        }

        #endregion

        #region Update

        /// <summary>
        /// Called from Main.OnUpdate(). Handles F8 tray mode and sub-panel navigation.
        /// </summary>
        public static void Update()
        {
            if (DesktopFinder.Singleton == null || !DesktopFinder.Singleton.isActiveAndEnabled)
            {
                _trayMode = false;
                _wifiPanelOpen = false;
                return;
            }
            // F8: toggle tray mode (global, only when desktop exists)
            if (Input.GetKeyDown(KeyCode.F8))
            {
                if (_trayMode)
                {
                    ExitTrayMode();
                }
                else
                {
                    EnterTrayMode();
                }
                return;
            }

            if (!_trayMode) return;

            if (UpdatePanel()) return;

            // If a WiFi panel is open, handle network list navigation
            if (_wifiPanelOpen && NetworksUI.Singleton != null &&
                NetworksUI.Singleton.gameObject.activeSelf)
            {
                UpdateWifiPanel();
                return;
            }

            // Tray navigation
            if (Input.GetKeyDown(KeyCode.LeftArrow))
            {
                NavigateTray(-1);
            }
            else if (Input.GetKeyDown(KeyCode.RightArrow))
            {
                NavigateTray(1);
            }
            else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                ActivateTrayItem();
            }
            else if (Input.GetKeyDown(KeyCode.Escape))
            {
                ExitTrayMode();
            }
            else if (Input.GetKeyDown(KeyCode.F2))
            {
                AnnounceTrayItem();
            }
        }

        #endregion

        #region Tray Mode

        /// <summary>Opens the system tray on the Network item.</summary>
        internal static void GoToNetwork() => EnterTrayMode(Loc.Get("tray_name_network"));

        /// <summary>
        /// Enters system tray navigation mode, on the named item if it is available.
        /// </summary>
        private static void EnterTrayMode(string name = null)
        {
            if (DesktopFinder.Singleton == null) return;

            BuildTrayItems();
            if (_trayItems.Count == 0)
            {
                ScreenReader.Say(Loc.Get("tray_empty"));
                return;
            }

            _trayMode = true;
            _trayIndex = name == null ? 0 : Math.Max(0, _trayItems.FindIndex(item => item.Name == name));
            DebugLogger.LogInput("F8", "Enter tray mode");
            AnnounceTrayItem(true);
        }

        /// <summary>
        /// Exits system tray navigation mode.
        /// </summary>
        private static void ExitTrayMode()
        {
            _trayMode = false;
            _trayIndex = 0;
            _wifiPanelOpen = false;
            _networkIndex = -1;
            _networkItems.Clear();

            ClosePanel();
            // Close any open tray panels
            CloseAllTrayPanels();

            DebugLogger.LogInput("F8/Escape", "Exit tray mode");
            ScreenReader.Say(Loc.Get("tray_exited"));
        }

        /// <summary>
        /// Navigates Left/Right through tray items.
        /// </summary>
        private static void NavigateTray(int direction)
        {
            if (_trayItems == null || _trayItems.Count == 0) return;

            _trayIndex = (_trayIndex + direction + _trayItems.Count) % _trayItems.Count;
            AnnounceTrayItem();
        }

        /// <summary>
        /// Announces the current tray item.
        /// </summary>
        private static void AnnounceTrayItem(bool opening = false)
        {
            if (_trayItems == null || _trayIndex < 0 || _trayIndex >= _trayItems.Count) return;

            var item = _trayItems[_trayIndex];
            string status = "";
            try
            {
                if (item.GetStatus != null)
                    status = item.GetStatus();
            }
            catch { }

            string announcement;
            if (!string.IsNullOrEmpty(status))
                announcement = Loc.Get("tray_item_status", item.Name, status, _trayIndex + 1, _trayItems.Count);
            else
                announcement = Loc.Get("tray_item", item.Name, _trayIndex + 1, _trayItems.Count);

            DebugLogger.Log(LogCategory.Handler, "SystemTray", $"Tray: {item.Name}, {_trayIndex + 1}/{_trayItems.Count}");
            ScreenReader.Say(opening ? Loc.Get("tray_entered") + " " + announcement : announcement);
        }

        /// <summary>
        /// Activates (clicks) the current tray item.
        /// </summary>
        private static void ActivateTrayItem()
        {
            if (_trayItems == null || _trayIndex < 0 || _trayIndex >= _trayItems.Count) return;

            var item = _trayItems[_trayIndex];
            DebugLogger.LogInput("Enter", $"Activate tray: {item.Name}");

            try
            {
                item.Activate?.Invoke();
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "SystemTray", $"Activate error: {ex.Message}");
            }
        }

        /// <summary>
        /// Builds the list of available tray items from scene singletons.
        /// </summary>
        private static void BuildTrayItems()
        {
            _trayItems = new List<TrayItem>();

            // Main Menu
            if (MenuInicio.Singleton != null)
            {
                _trayItems.Add(new TrayItem
                {
                    Name = Loc.Get("tray_name_menu"),
                    Activate = () =>
                    {
                        _trayMode = false;
                        MenuInicio.Singleton.OnClickOpenMenu();
                    },
                    GetStatus = null
                });
            }

            // Network / WiFi
            if (NetworksUI.Singleton != null)
            {
                _trayItems.Add(new TrayItem
                {
                    Name = Loc.Get("tray_name_network"),
                    Activate = () =>
                    {
                        // The icon's click runs both. The second one completes the tutorial step.
                        NetworksUI.Singleton.OnShowNetworks();
                        NetworksUI.Singleton.OnCheckTutorial();
                        _wifiPanelOpen = true;
                    },
                    GetStatus = GetNetworkStatus
                });
            }

            // RAM
            var ramWidget = Array.Find(UnityEngine.Object.FindObjectsOfType<RamWidget>(), widget => !(widget is CpuWidget));
            if (ramWidget != null)
            {
                _trayItems.Add(new TrayItem
                {
                    Name = Loc.Get("tray_name_ram"),
                    Activate = () => OpenActivity(ramWidget),
                    GetStatus = () =>
                    {
                        string used = ramWidget.detailsUsedRam?.text ?? "";
                        string free = ramWidget.detailsFreeRam?.text ?? "";
                        return Loc.Get("tray_ram_status", used, free);
                    }
                });
            }

            // CPU
            var cpuWidget = UnityEngine.Object.FindObjectOfType<CpuWidget>();
            if (cpuWidget != null)
            {
                _trayItems.Add(new TrayItem
                {
                    Name = Loc.Get("tray_name_cpu"),
                    Activate = () => OpenActivity(cpuWidget),
                    GetStatus = () =>
                    {
                        string used = cpuWidget.detailsUsedRam?.text ?? "";
                        return Loc.Get("tray_cpu_status", used);
                    }
                });
            }

            // Music Player
            if (MusicPlayerUI.Singleton != null)
            {
                _trayItems.Add(new TrayItem
                {
                    Name = Loc.Get("tray_name_music"),
                    Activate = OpenPlayer,
                    GetStatus = () =>
                    {
                        string track = MusicPlayerUI.Singleton.trackLabel?.text ?? "";
                        return string.IsNullOrEmpty(track) ? "" : track;
                    }
                });
            }

            // Clipboard
            // ClipboardUI.Awake hides the panel until the user opens it.
            var clipboard = Clipboard.Singleton != null ? Clipboard.Singleton.clipboardUI :
                DesktopFinder.Singleton.GetComponentInChildren<ClipboardUI>(true);
            if (clipboard != null)
            {
                _trayItems.Add(new TrayItem
                {
                    Name = Loc.Get("tray_name_clipboard"),
                    Activate = () => OpenClipboard(clipboard),
                    GetStatus = null
                });
            }

            // Clock
            var clock = UnityEngine.Object.FindObjectOfType<FechaHora>();
            if (clock != null)
            {
                _trayItems.Add(new TrayItem
                {
                    Name = Loc.Get("tray_name_clock"),
                    Activate = null,
                    GetStatus = () =>
                    {
                        var text = clock.GetComponent<TMP_Text>();
                        return text != null ? text.text : "";
                    }
                });
            }
        }

        /// <summary>
        /// Gets the current network connection status as a readable string.
        /// </summary>
        private static string GetNetworkStatus()
        {
            if (NetworksUI.Singleton == null) return "";

            var iconSprite = NetworksUI.Singleton.iconWifi?.sprite;
            if (iconSprite == null) return "";

            if (iconSprite == NetworksUI.Singleton.activeWifi)
                return Loc.Get("tray_net_wifi");
            if (iconSprite == NetworksUI.Singleton.activeEthernet)
                return Loc.Get("tray_net_ethernet");
            if (iconSprite == NetworksUI.Singleton.searchingWifi)
                return Loc.Get("tray_net_searching");
            if (iconSprite == NetworksUI.Singleton.disabledNetwork)
                return Loc.Get("tray_net_disabled");

            return "";
        }

        /// <summary>
        /// Closes any open tray panels.
        /// </summary>
        private static void CloseAllTrayPanels()
        {
            try
            {
                if (NetworksUI.Singleton != null && NetworksUI.Singleton.gameObject.activeSelf)
                    NetworksUI.Singleton.OnHideNetworks();

                if (MenuInicio.Singleton != null && MenuInicio.Singleton.gameObject.activeSelf)
                    MenuInicio.Singleton.OnHideMainMenu();

                var music = MusicPlayerUI.Singleton;
                if (music != null && music.panelMusicPlayer != null && music.panelMusicPlayer.activeInHierarchy)
                    music.OnShowPlayerMusic(); // toggles off
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "SystemTray", $"CloseAllTrayPanels error: {ex.Message}");
            }
        }

        #endregion

        #region WiFi Panel Navigation

        /// <summary>
        /// Handles Up/Down/Enter/Escape for the WiFi network list.
        /// </summary>
        private static void UpdateWifiPanel()
        {
            // Escape: close WiFi panel, return to tray navigation
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                NetworksUI.Singleton.OnHideNetworks();
                ScreenReader.Say(Loc.Get("tray_wifi_closed"));
                return;
            }

            // Up: previous network
            if (Input.GetKeyDown(KeyCode.UpArrow))
            {
                RefreshNetworkItems();
                if (_networkItems.Count == 0) return;

                _networkIndex = Math.Max(0, _networkIndex - 1);
                AnnounceNetwork();
            }
            // Down: next network
            else if (Input.GetKeyDown(KeyCode.DownArrow))
            {
                RefreshNetworkItems();
                if (_networkItems.Count == 0) return;

                if (_networkIndex < 0)
                    _networkIndex = 0;
                else
                    _networkIndex = Math.Min(_networkItems.Count - 1, _networkIndex + 1);
                AnnounceNetwork();
            }
            // Enter: select network (opens password dialog)
            else if ((Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                && _networkIndex >= 0 && _networkIndex < _networkItems.Count)
            {
                DebugLogger.LogInput("Enter", "Select WiFi network");
                // Suppress generic focus/dialog announcements during transition
                SuppressFocusAnnouncements = true;
                _networkItems[_networkIndex].OnSelectNetwork();
                // SetInfoNet_Postfix handles announcement and clears the flag
            }
            // F2: re-read current network
            else if (Input.GetKeyDown(KeyCode.F2))
            {
                if (_networkIndex >= 0 && _networkIndex < _networkItems.Count)
                    AnnounceNetwork();
                else
                    ScreenReader.Say(Loc.Get("tray_wifi_no_selection"));
            }
        }

        /// <summary>
        /// Refreshes the list of NetworkItem components from the WiFi panel.
        /// </summary>
        private static void RefreshNetworkItems()
        {
            _networkItems.Clear();
            if (NetworksUI.Singleton == null) return;

            var content = NetworksUI.Singleton.contentScrollNet;
            if (content == null) return;

            foreach (Transform child in content)
            {
                if (!child.gameObject.activeInHierarchy) continue;
                var netItem = child.GetComponent<NetworkItem>();
                if (netItem != null)
                    _networkItems.Add(netItem);
            }
        }

        /// <summary>
        /// Announces the current WiFi network in the list.
        /// </summary>
        private static void AnnounceNetwork()
        {
            if (_networkIndex < 0 || _networkIndex >= _networkItems.Count) return;

            var item = _networkItems[_networkIndex];
            var transform = item.transform;

            string essid = "";
            string signal = "";

            try
            {
                var essidText = transform.Find("essid")?.GetComponent<TMP_Text>();
                if (essidText != null) essid = essidText.text;

                var signalText = transform.Find("porcentaje")?.GetComponent<TMP_Text>();
                if (signalText != null) signal = signalText.text;
            }
            catch { }

            string announcement = Loc.Get("tray_wifi_network", essid, signal, _networkIndex + 1, _networkItems.Count);
            DebugLogger.Log(LogCategory.Handler, "SystemTray", $"WiFi: {essid} {signal}, {_networkIndex + 1}/{_networkItems.Count}");
            ScreenReader.Say(announcement);
        }

        #endregion
    }
}
