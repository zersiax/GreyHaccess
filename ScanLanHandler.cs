using System;
using System.Collections.Generic;
using HarmonyLib;
using MelonLoader;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GreyHaccess
{
    /// <summary>
    /// Reads the LAN map in ScanLan, LAN Configuration and Company Admin, and opens each device's native menu.
    /// Reads IP addresses and subnets only while their layers are shown, as on screen.
    /// <see cref="LanConfigHandler"/> and <see cref="CompanyAdminHandler"/> add the controls of the other two windows.
    /// </summary>
    internal static class ScanLanHandler
    {
        /// <summary>One device on the map, in the order the game draws it.</summary>
        internal struct Node
        {
            internal SimpleDevice View;
            internal NetworkLan.Device Device;
            internal LanPcInfo Computer;
            internal int Parent;

            /// <summary>The game's data for this device. Unlike the view, it survives a redraw of the map.</summary>
            internal object Item => (object)Device ?? Computer;
        }

        private static AccessTools.FieldRef<ScanLanUI, NetworkLan> _network;
        private static AccessTools.FieldRef<ScanLanUI, SimpleDevice> _chosen;
        private static AccessTools.FieldRef<ScanLanUI, bool> _loaded, _subnets, _ips;
        private static AccessTools.FieldRef<SimpleDevice, LanPcInfo> _computer;
        private static ScanLanUI _window, _announce;
        // A dropdown whose next choice is being previewed: Escape cancels the preview instead of leaving the control.
        private static Selectable _preview;
        // The reviewed device, and the one an edit asks to review once the map is drawn again.
        private static object _item, _focus;
        // The result of a change made from a game menu, said once the window is back on top.
        private static string _report;
        private static bool _ready, _pending;

        /// <summary>Registers the result hooks for the map and for the windows built on it.</summary>
        internal static void Register(HarmonyLib.Harmony harmony)
        {
            try
            {
                _network = AccessTools.FieldRefAccess<ScanLanUI, NetworkLan>("networkLan");
                _chosen = AccessTools.FieldRefAccess<ScanLanUI, SimpleDevice>("selectedDevice");
                _loaded = AccessTools.FieldRefAccess<ScanLanUI, bool>("programLoaded");
                _subnets = AccessTools.FieldRefAccess<ScanLanUI, bool>("subnetsEnabled");
                _ips = AccessTools.FieldRefAccess<ScanLanUI, bool>("ipsVisibles");
                _computer = AccessTools.FieldRefAccess<SimpleDevice, LanPcInfo>("lanPcInfo");
                void After(string name, string callback, Type[] signature = null) => harmony.Patch(
                    AccessTools.Method(typeof(ScanLanUI), name, signature),
                    postfix: new HarmonyMethod(typeof(ScanLanHandler), callback));
                After(nameof(ScanLanUI.ShowLanInfo), nameof(AfterDetails));
                After(nameof(ScanLanUI.ShowGatewayLines), nameof(AfterGateway));
                After(nameof(ScanLanUI.ShowSubnet), nameof(AfterSubnet));
                After(nameof(ScanLanUI.ShowInfoPanel), nameof(AfterCopy));
                After("ShowMessage", nameof(AfterMessage), new[] { typeof(string), typeof(bool) });
            }
            catch (Exception ex) { MelonLogger.Error($"ScanLanHandler.Register failed: {ex.Message}"); }
            LanConfigHandler.Register(harmony);
            CompanyAdminHandler.Register(harmony);
        }

        /// <summary>ScanLan, LAN Configuration and Company Admin all show this map.</summary>
        internal static bool Supports(Ventana window) => window is ScanLanUI && _network != null;

        /// <summary>The network the window shows, or null before the server sends one.</summary>
        internal static NetworkLan Network(ScanLanUI window) => _network(window);

        /// <summary>The device the game treats as clicked.</summary>
        internal static SimpleDevice Chosen(ScanLanUI window) => _chosen(window);

        /// <summary>True once the game has drawn the whole map.</summary>
        internal static bool Ready(ScanLanUI window) => _loaded(window) && _network(window)?.routerDevice != null &&
            !window.loadingPanel.activeInHierarchy;

        /// <summary>True when this window has the keyboard.</summary>
        internal static bool Current(ScanLanUI window) => Supports(window) && DesktopHandler.FocusedWindow() == window;

        /// <summary>The game's data for a drawn device: its computer, or its router, switch or hub.</summary>
        internal static object Data(SimpleDevice view) => (object)_computer(view) ?? view.GetDevice();

        /// <summary>Reviews this device once the map has been drawn again, for example after an edit.</summary>
        internal static void FocusOn(ScanLanUI window, object item)
        {
            if (window != _window) return;
            _focus = item;
            AppWindowHandler.CheckSoon();
        }

        /// <summary>
        /// Says the result of a change once the window is on top again, and reviews the changed device after the redraw.
        /// A game menu still covers the window while its option runs.
        /// </summary>
        internal static void Report(ScanLanUI window, string text, object item)
        {
            if (window != _window) return;
            _report = text;
            if (item != null) _focus = item;
            AppWindowHandler.CheckSoon();
        }

        /// <summary>Reads the window's state on the next update, for example when the server sends a list.</summary>
        internal static void Announce(ScanLanUI window)
        {
            _announce = window;
            AppWindowHandler.CheckSoon();
        }

        #region Devices

        /// <summary>The devices in the same order in which the game draws the map: a device, its computers, then the devices behind it.</summary>
        internal static List<Node> Devices(ScanLanUI window)
        {
            var nodes = new List<Node>();
            if (Ready(window)) Add(nodes, _network(window).routerDevice, -1);
            return nodes;
        }

        private static void Add(List<Node> nodes, NetworkLan.Device device, int parent)
        {
            var view = device.deviceObj != null ? device.deviceObj.GetComponentInChildren<SimpleDevice>() : null;
            if (view == null) return;
            int index = nodes.Count;
            nodes.Add(new Node { View = view, Device = device, Parent = parent });
            foreach (var computer in device.GetLanPcInfos())
                if (computer.simpleDevice != null)
                    nodes.Add(new Node { View = computer.simpleDevice, Computer = computer, Parent = index });
            foreach (var next in device.GetDevices()) Add(nodes, next, index);
        }

        /// <summary>The kind of device, as the game names it in its details.</summary>
        internal static string Kind(object item)
        {
            if (item is NetworkLan.Device device)
                return Loc.Get(device.IsHub() ? "scan_hub" : device.IsSwitch() ? "scan_switch" : "scan_router");
            var computer = (LanPcInfo)item;
            switch (computer.typeDevice)
            {
                case NetworkLan.TypeDevice.CAMERA: return Loc.Get("scan_camera");
                case NetworkLan.TypeDevice.FRIDGE: return Loc.Get("scan_fridge");
                case NetworkLan.TypeDevice.MICROWAVE: return Loc.Get("scan_microwave");
                case NetworkLan.TypeDevice.SMARTPHONE: return Loc.Get("scan_phone");
                default: return Loc.Get(computer.puertos != null && computer.puertos.allPorts.Count > 0 ? "scan_server" : "scan_computer");
            }
        }

        /// <summary>The kind of device and its address, while addresses are shown.</summary>
        internal static string Name(Node node)
        {
            string ip = WindowControls.Visible(node.View.ipText);
            return ip.Length > 0 ? Kind(node.Item) + " " + ip : Kind(node.Item);
        }

        private static string Subnet(Node node)
        {
            string ip = node.View.ipText != null ? node.View.ipText.text : null;
            // A hub has no address, so the game gives it no subnet color.
            if (string.IsNullOrEmpty(ip) || (node.Device != null && node.Device.IsHub())) return "";
            int end = ip.LastIndexOf('.');
            return end > 0 ? ip.Substring(0, end) : ip;
        }

        private static string Describe(ScanLanUI window, List<Node> nodes, int index)
        {
            var node = nodes[index];
            var parts = new List<string> { Name(node) };
            if (node.View.panelStatus != null)
                foreach (var icon in node.View.panelStatus.GetComponentsInChildren<Tooltip>())
                    if (!string.IsNullOrEmpty(icon.texto)) parts.Add(PanelControls.Clean(icon.texto));
            if (window is ConfigLanUI) LanConfigHandler.AddState(node, parts);
            string subnet = _subnets(window) ? Subnet(node) : "";
            if (subnet.Length > 0)
            {
                // The colors tell subnets apart without showing their addresses.
                var groups = new List<string>();
                foreach (var item in nodes)
                {
                    string group = Subnet(item);
                    if (group.Length > 0 && !groups.Contains(group)) groups.Add(group);
                }
                parts.Add(Loc.Get("scan_subnet", groups.IndexOf(subnet) + 1, groups.Count));
            }
            parts.Add(node.Parent < 0 ? Loc.Get(_network(window).disabledNetwork ? "scan_internet_off" : "scan_internet")
                : Loc.Get("scan_parent", Name(nodes[node.Parent])));
            return Loc.Get("dialog_control", string.Join(", ", parts.ToArray()), index + 1, nodes.Count);
        }

        // What the window shows as a whole: the map, or what to do before there is one.
        private static string Intro(ScanLanUI window, List<Node> nodes)
        {
            bool ready = Ready(window);
            if (window is ConfigLanUI config) return LanConfigHandler.Intro(config, nodes.Count, ready);
            if (window is AdminCompany company) return CompanyAdminHandler.Intro(company, nodes.Count, ready);
            return ready ? Loc.Get("scan_ready", nodes.Count) : Loc.Get(window.IsConnected() ? "scan_wait" : "scan_failed");
        }

        private static string Status(ScanLanUI window, List<Node> nodes)
        {
            int index = nodes.FindIndex(node => node.Item == _item);
            return index >= 0 ? Describe(window, nodes, index) : Intro(window, nodes);
        }

        #endregion

        #region Keys

        /// <summary>Announces changes to the map and handles keys while one of the three windows has focus.</summary>
        internal static void Update(ScanLanUI window, bool opening, bool key)
        {
            if (window != _window)
            {
                _window = window;
                _item = _focus = null;
                _report = null;
                _pending = false;
                LanConfigHandler.Reset();
            }
            if (_report != null)
            {
                ScreenReader.Say(_report);
                _report = null;
            }
            if (key && LanConfigHandler.UpdateActions(window)) return;

            bool ready = Ready(window);
            var nodes = Devices(window);
            if (ready && _focus != null)
            {
                if (nodes.Exists(node => node.Item == _focus)) _item = _focus;
                _focus = null;
            }
            if (ready && _item != null && !nodes.Exists(node => node.Item == _item)) _item = null;
            bool drawn = ready && !_ready;
            _ready = ready;
            if (opening || _announce == window)
            {
                _announce = null;
                _pending = true;
            }
            if (!key)
            {
                // An edit redraws the whole map. Wait for it, then read the device again.
                if (_pending && (ready || (_item == null && _focus == null)))
                {
                    _pending = false;
                    ScreenReader.SayQueued(Status(window, nodes));
                }
                // A new scan has already been announced when the player asked for it.
                else if (drawn && _item == null) ScreenReader.SayQueued(Intro(window, nodes));
                return;
            }
            _pending = false;

            // LAN Configuration and Company Admin have controls before a network is shown.
            bool controls = window.GetType() != typeof(ScanLanUI);
            if (!ready && !controls)
            {
                ScreenReader.Say(Intro(window, nodes));
                return;
            }

            int index = nodes.FindIndex(node => node.Item == _item);
            var events = EventSystem.current;
            var selected = events != null && events.currentSelectedGameObject != null
                ? events.currentSelectedGameObject.GetComponent<Selectable>() : null;
            bool control = selected != null && DesktopHandler.Owner(selected) == window;
            // Arrows, Home and End move the caret while a text field has the cursor.
            bool typing = control && selected is TMP_InputField;
            bool previewing = control && _preview == selected;
            if (!previewing) _preview = null;

            // Paid actions wait for a second Enter, and the admin restore switch is not a real slider.
            if (window is ConfigLanUI config && LanConfigHandler.Intercept(config, control ? selected : null)) return;
            if (window is AdminCompany company &&
                CompanyAdminHandler.Intercept(company, control ? selected : null, PanelControls.Content(window), Include, Label)) return;

            if (Input.GetKeyDown(KeyCode.Escape) && previewing)
            {
                // Back to the dropdown's current choice.
                _preview = null;
                PanelControls.Update(PanelControls.Content(window), false, true, Label, Include);
            }
            else if (Input.GetKeyDown(KeyCode.Escape))
            {
                // What a click on the empty part of the map does.
                window.ClearMessages();
                if (control) events.SetSelectedGameObject(null);
                ScreenReader.Say(index >= 0 ? Describe(window, nodes, index) : Intro(window, nodes));
            }
            else if (ready && !typing && WindowControls.Step)
            {
                Go(window, nodes, WindowControls.Move(index, nodes.Count));
            }
            else if (ready && !control && WindowControls.Horizontal != 0)
            {
                if (index < 0) { Go(window, nodes, 0); return; }
                int target = WindowControls.Horizontal < 0 ? nodes[index].Parent : nodes.FindIndex(node => node.Parent == index);
                if (target < 0) ScreenReader.Say(Loc.Get(WindowControls.Horizontal < 0 ? "scan_top" : "scan_end"));
                else Go(window, nodes, target);
            }
            else if (Input.GetKeyDown(KeyCode.F5) && !Main.ShiftHeld)
                ScreenReader.Say(Overview(window, nodes));
            else if (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.F5) || control || (!ready && WindowControls.Step))
            {
                PanelControls.Update(PanelControls.Content(window), false, true, Label, Include);
                if (control && WindowControls.Horizontal != 0 && selected is TMP_Dropdown) _preview = selected;
                if (WindowControls.Activate) _preview = null;
                if (!WindowControls.Activate || selected == null) return;
                if (selected == window.btnIps) ScreenReader.Say(Layer(window, true));
                else if (selected == window.btnSubnets) ScreenReader.Say(Layer(window, false));
                else if (selected == window.btnReload) ScreenReader.Say(Loc.Get("scan_wait"));
                else if (window is ConfigLanUI lan) LanConfigHandler.AfterActivate(lan, selected);
                else if (window is AdminCompany admin) CompanyAdminHandler.AfterActivate(admin, selected);
            }
            else if (WindowControls.Activate) OpenMenu(window);
            else ScreenReader.Say(Status(window, nodes));
        }

        private static void Go(ScanLanUI window, List<Node> nodes, int index)
        {
            var events = EventSystem.current;
            if (events != null) events.SetSelectedGameObject(null);
            _item = nodes[index].Item;
            ScreenReader.Say(Describe(window, nodes, index));
        }

        /// <summary>Clicks the current device: opens its menu, or makes it the destination of a ping.
        /// In configuration mode, lists the changes the game offers for it instead.</summary>
        internal static void OpenMenu(ScanLanUI window)
        {
            var nodes = Devices(window);
            if (!Ready(window)) { ScreenReader.Say(Intro(window, nodes)); return; }
            int index = nodes.FindIndex(node => node.Item == _item);
            if (index < 0) { ScreenReader.Say(Loc.Get("scan_choose")); return; }
            var device = nodes[index].View;
            if (window is ConfigLanUI config && LanConfigHandler.ConfigMode(config))
            {
                LanConfigHandler.OpenActions(config, nodes[index], Name(nodes[index]));
                return;
            }
            if (device.itemInteract == null || !device.IsInteractable())
            {
                // A hub has no address, so it can't answer a ping.
                ScreenReader.Say(Loc.Get("scan_unavailable"));
                return;
            }
            // A press also selects the device. The window already has focus.
            if (device.outline != null) device.outline.enabled = true;
            window.SetSelectedDevice(device);
            device.itemInteract.OnPointerClick(new PointerEventData(EventSystem.current));
        }

        private static string Overview(ScanLanUI window, List<Node> nodes)
        {
            string summary = window is ConfigLanUI config ? LanConfigHandler.Summary(config)
                : window is AdminCompany company ? CompanyAdminHandler.Summary(company) : "";
            if (!Ready(window)) return summary.Length > 0 ? Intro(window, nodes) + " " + summary : Intro(window, nodes);
            var lines = new List<string>();
            for (int i = 0; i < nodes.Count; i++)
            {
                if (nodes[i].Device == null) continue;
                var attached = new List<string>();
                foreach (var node in nodes)
                    if (node.Parent == i) attached.Add(Name(node));
                lines.Add(attached.Count == 0 ? Name(nodes[i]) : Loc.Get("scan_attached", Name(nodes[i]), string.Join(", ", attached.ToArray())));
            }
            string map = Loc.Get("scan_ready", nodes.Count) + " " + string.Join(". ", lines.ToArray());
            return summary.Length > 0 ? summary.TrimEnd('.') + ". " + map : map;
        }

        // The details message also has a title and an empty line, which are buttons without a value.
        // Each device's own buttons are reached from the device, not with Tab.
        private static bool Include(Transform item)
        {
            if (item.GetComponentInParent<SimpleDevice>() != null) return false;
            var row = item.GetComponentInParent<ItemMessageScanLan>();
            return row == null || (row.textItem != null && row.textItem.text.IndexOf(':') >= 0);
        }

        private static string Label(Selectable item)
        {
            var window = item.GetComponentInParent<ScanLanUI>();
            if (window == null) return null;
            if (item == window.btnReload) return Loc.Get("scan_reload");
            if (item == window.btnIps) return Layer(window, true);
            if (item == window.btnSubnets) return Layer(window, false);
            if (window is ConfigLanUI config) return LanConfigHandler.Label(config, item);
            if (window is AdminCompany company) return CompanyAdminHandler.Label(company, item);
            return null;
        }

        private static string Layer(ScanLanUI window, bool addresses) => Loc.Get(
            addresses ? _ips(window) ? "scan_ips_on" : "scan_ips_off" : _subnets(window) ? "scan_subnets_on" : "scan_subnets_off");

        /// <summary>The text of a game tooltip, as the game would show it under the mouse.</summary>
        internal static string Tip(Component item)
        {
            var tip = item != null ? item.GetComponent<Tooltip>() : null;
            if (tip == null) return null;
            if (!string.IsNullOrEmpty(tip.textID))
            {
                try
                {
                    string text = TranslationManager.GetText(tip.textID);
                    if (!string.IsNullOrEmpty(text)) return PanelControls.Clean(text);
                }
                catch (Exception ex)
                {
                    DebugLogger.Log(LogCategory.Handler, "ScanLan", $"Tooltip {tip.textID} unavailable: {ex.Message}");
                }
            }
            return string.IsNullOrEmpty(tip.texto) ? null : PanelControls.Clean(tip.texto.Replace("\\n", "\n"));
        }

        #endregion

        #region Results

        private static void AfterMessage(ScanLanUI __instance, string message, bool show)
        {
            if (show && Current(__instance)) ScreenReader.Say(PanelControls.Clean(message));
        }

        private static void AfterDetails(ScanLanUI __instance)
        {
            var device = _chosen != null ? _chosen(__instance) : null;
            if (device == null || !Current(__instance)) return;
            var lines = new List<string>();
            foreach (string line in device.GetInfo().Split('\n'))
            {
                string text = PanelControls.Clean(line);
                if (text.Length > 0) lines.Add(text);
            }
            ScreenReader.Say(Loc.Get("scan_details", string.Join(". ", lines.ToArray())));
        }

        // The game draws a line from the computer to its gateway. Say which devices the line passes.
        private static void AfterGateway(ScanLanUI __instance)
        {
            if (!Current(__instance)) return;
            var nodes = Devices(__instance);
            var device = _chosen(__instance);
            int index = nodes.FindIndex(node => node.View == device);
            string gateway = index < 0 ? "" : device.GetGateway();
            if (string.IsNullOrEmpty(gateway))
            {
                ScreenReader.Say(Loc.Get("scan_no_gateway"));
                return;
            }
            var path = new List<string>();
            int target = nodes.FindIndex(node => node.View.ipText != null && node.View.ipText.text == gateway);
            for (int i = nodes[index].Parent; i >= 0; i = nodes[i].Parent)
            {
                path.Add(Name(nodes[i]));
                if (i == target) break;
            }
            string end = target < 0 ? PanelControls.Clean(gateway) : Name(nodes[target]);
            if (target >= 0 && path.Count > 0 && path[path.Count - 1] == end) path.RemoveAt(path.Count - 1);
            ScreenReader.Say(path.Count == 0 || target < 0 ? Loc.Get("scan_gateway", end)
                : Loc.Get("scan_gateway_path", end, string.Join(", ", path.ToArray())));
        }

        private static void AfterSubnet(ScanLanUI __instance)
        {
            if (!Current(__instance)) return;
            var nodes = Devices(__instance);
            var device = _chosen(__instance);
            int index = nodes.FindIndex(node => node.View == device);
            string subnet = index < 0 ? "" : Subnet(nodes[index]);
            var others = new List<string>();
            for (int i = 0; i < nodes.Count && subnet.Length > 0; i++)
                if (i != index && Subnet(nodes[i]) == subnet) others.Add(Name(nodes[i]));
            ScreenReader.Say(others.Count == 0 ? Loc.Get("scan_subnet_alone")
                : Loc.Get("scan_subnet_members", others.Count, string.Join(", ", others.ToArray())));
        }

        private static void AfterCopy(ScanLanUI __instance)
        {
            if (Current(__instance)) ScreenReader.Say(Loc.Get("scan_copied"));
        }

        #endregion
    }
}
