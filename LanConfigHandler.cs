using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using HarmonyLib;
using MelonLoader;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GreyHaccess
{
    /// <summary>
    /// LAN Configuration (ConfigLanUI) and its device address window (ConfigLanIP).
    /// The map itself is read by <see cref="ScanLanHandler"/>. This class adds the device changes,
    /// the cart, the bank and invoice panels, and a second Enter before anything is charged
    /// without a question from the game.
    /// </summary>
    internal static class LanConfigHandler
    {
        private static readonly Regex Spaces = new Regex(@"\s{2,}", RegexOptions.Compiled);
        private static AccessTools.FieldRef<ConfigLanUI, bool> _configMode;
        private static AccessTools.FieldRef<ConfigLanUI, NetworkLan> _original;
        private static readonly HashSet<ConfigLanUI> _listed = new HashSet<ConfigLanUI>();

        // The list of changes for one device, opened with Enter in configuration mode.
        private static readonly List<KeyValuePair<string, Action>> _actions = new List<KeyValuePair<string, Action>>();
        private static ConfigLanUI _actionsWindow;
        private static SimpleDevice _actionsDevice;
        private static int _action;

        // A paid action that waits for a second Enter.
        private static Selectable _armed;
        private static string _armedText;

        private struct Removal
        {
            internal ConfigLanUI Window;
            internal object Item, Parent;
            internal NetworkLan.Device.PlayerModif Before;
        }

        /// <summary>Registers the hooks that report device changes and the list of rented networks.</summary>
        internal static void Register(HarmonyLib.Harmony harmony)
        {
            try
            {
                _configMode = AccessTools.FieldRefAccess<ConfigLanUI, bool>("visibleLanConfig");
                _original = AccessTools.FieldRefAccess<ConfigLanUI, NetworkLan>("origNetwork");
                harmony.Patch(AccessTools.DeclaredMethod(typeof(ConfigLanUI), "ResumeConnectionWindow", new[] { typeof(string) }),
                    postfix: new HarmonyMethod(typeof(LanConfigHandler), nameof(Listed)));
                var before = new HarmonyMethod(typeof(LanConfigHandler), nameof(BeforeAdd));
                var after = new HarmonyMethod(typeof(LanConfigHandler), nameof(AfterAdd));
                foreach (string name in new[] { nameof(ConfigLanUI.AddRouter), nameof(ConfigLanUI.AddSwitch),
                    nameof(ConfigLanUI.AddHub), nameof(ConfigLanUI.AddComputer) })
                    harmony.Patch(AccessTools.DeclaredMethod(typeof(ConfigLanUI), name), prefix: before, postfix: after);
                harmony.Patch(AccessTools.DeclaredMethod(typeof(SimpleDevice), nameof(SimpleDevice.OnRemoveDevice)),
                    prefix: new HarmonyMethod(typeof(LanConfigHandler), nameof(BeforeRemove)),
                    postfix: new HarmonyMethod(typeof(LanConfigHandler), nameof(AfterRemove)));
                harmony.Patch(AccessTools.DeclaredMethod(typeof(ConfigLanUI), nameof(ConfigLanUI.ResumeApplyLocalIP)),
                    prefix: new HarmonyMethod(typeof(LanConfigHandler), nameof(BeforeAddress)),
                    postfix: new HarmonyMethod(typeof(LanConfigHandler), nameof(AfterAddress)));
            }
            catch (Exception ex) { MelonLogger.Error($"LanConfigHandler.Register failed: {ex.Message}"); }
        }

        /// <summary>Closes the change list and cancels a pending confirmation, for example when another window gets focus.</summary>
        internal static void Reset()
        {
            _actionsWindow = null;
            _armed = null;
        }

        /// <summary>True while devices show their add and remove buttons instead of their menus.</summary>
        internal static bool ConfigMode(ConfigLanUI window) => _configMode != null && _configMode(window);

        private static bool Shown(GameObject item) => item != null && item.activeInHierarchy;

        private static NetworkLan.Device.PlayerModif Modif(object item) =>
            item is LanPcInfo computer ? computer.playerModif : ((NetworkLan.Device)item).playerModif;

        #region Reading

        private static string NetworkName(ConfigLanUI window)
        {
            var list = window.serverList;
            return list.value >= 0 && list.value < list.options.Count ? PanelControls.Clean(list.options[list.value].text) : "";
        }

        /// <summary>The bank balance, invoice or cart, whichever the game shows below the map.</summary>
        internal static string Info(ConfigLanUI window)
        {
            if (!Shown(window.panelInfo) || window.panelText == null) return "";
            var lines = new List<string>();
            foreach (string line in ScreenReader.PlainText((window.panelText.text ?? "").CensorAddress()).Split('\n'))
            {
                string text = Spaces.Replace(line, " ").Trim();
                if (text.Length > 0 && text.Trim('-').Length > 0) lines.Add(text);
            }
            return string.Join(". ", lines.ToArray());
        }

        /// <summary>What the window shows as a whole: the network list, a network being loaded, or the map.</summary>
        internal static string Intro(ConfigLanUI window, int count, bool ready)
        {
            if (ready)
                return Loc.Get("lan_config_ready", NetworkName(window), count,
                    Loc.Get(ConfigMode(window) ? "lan_mode_hint_on" : "lan_mode_hint_off"));
            if (ScanLanHandler.Network(window) != null || Shown(window.panelLoading)) return Loc.Get("lan_config_loading");
            if (!_listed.Contains(window)) return Loc.Get("lan_config_listing");
            string message = WindowControls.Visible(window.msgNetwork).TrimEnd('.');
            if (!window.serverList.interactable) return Loc.Get("lan_config_title", message);
            return Loc.Get("lan_config_title", message) + " " + PanelControls.Describe(window.serverList, item => Label(window, item));
        }

        /// <summary>The network, its root password, speed, administrator and the panel below the map.</summary>
        internal static string Summary(ConfigLanUI window)
        {
            if (ScanLanHandler.Network(window) == null) return "";
            var parts = new List<string> { Loc.Get("lan_network", NetworkName(window)) };
            if (Shown(window.homeIconViewport))
            {
                string home = ScanLanHandler.Tip(window.homeIconViewport.GetComponentInChildren<Tooltip>());
                if (!string.IsNullOrEmpty(home)) parts.Add(home);
            }
            if (Shown(window.tmpRootPasswd.gameObject))
                parts.Add(Loc.Get("lan_password", Shown(window.panelCensor) ? Loc.Get("hidden_value") : WindowControls.Visible(window.tmpRootPasswd)));
            if (Shown(window.panelSpeed))
            {
                string speed = PanelControls.Describe(window.netSpeedDropDown, item => Label(window, item));
                parts.Add(Shown(window.objBtnApplyNet) ? speed + ". " + Loc.Get("lan_speed_pending") : speed);
            }
            if (Shown(window.adminIconViewport))
            {
                string admin = ScanLanHandler.Tip(window.adminIconViewport.GetComponentInChildren<Tooltip>());
                if (!string.IsNullOrEmpty(admin)) parts.Add(admin);
            }
            parts.Add(ModeText(window));
            string info = Info(window);
            if (info.Length > 0) parts.Add(info);
            return string.Join(". ", parts.ToArray());
        }

        // The button that switches between configuration mode and the ordinary device menus.
        private static string ModeText(ConfigLanUI window) =>
            Loc.Get(ConfigMode(window) ? "settings_on" : "settings_off", ScanLanHandler.Tip(window.btnConfigLan) ?? Loc.Get("lan_mode"));

        /// <summary>Adds what the map shows about a pending change: a removal, or an address still to set.</summary>
        internal static void AddState(ScanLanHandler.Node node, List<string> parts)
        {
            if (Modif(node.Item) == NetworkLan.Device.PlayerModif.REMOVE) parts.Add(Loc.Get("lan_marked"));
            if (Shown(node.View.objLanIp) && !(node.Device != null && node.Device.IsHub())) parts.Add(Loc.Get("lan_no_address"));
        }

        /// <summary>Names the window's buttons by their tooltips, as the game shows them under the mouse.</summary>
        internal static string Label(ConfigLanUI window, Selectable item)
        {
            if (item == window.serverList) return Loc.Get("lan_network_list");
            if (item == window.btnConfigLan) return ModeText(window);
            if (window.panelSpeed != null && item.transform.IsChildOf(window.panelSpeed.transform))
            {
                string speed = ScanLanHandler.Tip(window.panelSpeed.GetComponentInChildren<Tooltip>()) ?? Loc.Get("lan_speed");
                return item == window.netSpeedDropDown ? speed : Loc.Get("lan_group", speed, ScanLanHandler.Tip(item) ?? "");
            }
            if (item is Button button && WindowControls.Invokes(button, nameof(ConfigLanUI.OnFireAdmin)))
                return Loc.Get("lan_fire", ScanLanHandler.Tip(item) ?? "");
            return ScanLanHandler.Tip(item);
        }

        #endregion

        #region Change list

        /// <summary>Lists the changes the game offers for a device in configuration mode: its add, address and remove buttons.</summary>
        internal static void OpenActions(ConfigLanUI window, ScanLanHandler.Node node, string name)
        {
            _actions.Clear();
            var view = node.View;
            if (Shown(view.buttonConfigAdd))
            {
                var add = view.buttonConfigAdd.GetComponent<InteractConfigScanLan>();
                if (add != null) _actions.Add(new KeyValuePair<string, Action>(Loc.Get("lan_action_add"), () => AddMenu(window, view, add)));
            }
            var address = view.objLanIp != null ? view.objLanIp.GetComponent<Button>() : null;
            if (address != null && Shown(view.objLanIp) && !(node.Device != null && node.Device.IsHub()))
                _actions.Add(new KeyValuePair<string, Action>(Loc.Get("lan_action_address"), () =>
                {
                    window.SetSelectedDevice(view);
                    address.onClick.Invoke();
                }));
            var remove = view.buttonConfigRemove != null ? view.buttonConfigRemove.GetComponent<Button>() : null;
            if (remove != null && Shown(view.buttonConfigRemove))
                _actions.Add(new KeyValuePair<string, Action>(Loc.Get(Modif(node.Item) == NetworkLan.Device.PlayerModif.REMOVE
                    ? "lan_action_restore" : "lan_action_remove"), () => remove.onClick.Invoke()));
            if (_actions.Count == 0)
            {
                ScreenReader.Say(Loc.Get("lan_no_actions", name));
                return;
            }
            _actionsWindow = window;
            _actionsDevice = view;
            _action = 0;
            ScreenReader.Say(Loc.Get("lan_actions", name) + " " + Option());
        }

        private static string Option() => Loc.Get("dialog_control", _actions[_action].Key, _action + 1, _actions.Count);

        private static void AddMenu(ConfigLanUI window, SimpleDevice view, InteractConfigScanLan add)
        {
            window.SetSelectedDevice(view);
            // The game's own menu: Add Router, Add Switch, Add Hub and Add Computer.
            add.OnPointerClick(new PointerEventData(EventSystem.current));
        }

        /// <summary>Handles keys while a device's change list is open. Returns false when the list is closed.</summary>
        internal static bool UpdateActions(ScanLanUI window)
        {
            if (_actionsWindow == null) return false;
            // A redraw replaces the device's buttons, so the list no longer applies.
            if (window != _actionsWindow || _actions.Count == 0 || _actionsDevice == null)
            {
                _actionsWindow = null;
                return false;
            }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                _actionsWindow = null;
                ScreenReader.Say(Loc.Get("context_menu_closed"));
            }
            else if (WindowControls.Step)
            {
                _action = WindowControls.Move(_action, _actions.Count);
                ScreenReader.Say(Option());
            }
            else if (WindowControls.Activate)
            {
                var run = _actions[_action];
                _actionsWindow = null;
                try
                {
                    // The device's own button handler, as a click on it.
                    run.Value();
                }
                catch (Exception ex)
                {
                    DebugLogger.Log(LogCategory.Handler, "LanConfig", $"{run.Key} failed: {ex.Message}");
                    ScreenReader.Say(Loc.Get("lan_action_failed"));
                }
            }
            else if (Input.GetKeyDown(KeyCode.Tab))
            {
                // Tab leaves the list for the window's buttons.
                _actionsWindow = null;
                return false;
            }
            else ScreenReader.Say(Option());
            return true;
        }

        #endregion

        #region Buttons

        private static bool Is(Selectable item, GameObject target) => item != null && target != null && item.gameObject == target;

        // What Apply changes costs, computed as the game does when it saves the network.
        private static string ApplyText(ConfigLanUI window)
        {
            var network = ScanLanHandler.Network(window);
            int charge = network == null ? 0 : ConfigLanUI.CalculaPrecio(network) -
                ConfigLanUI.CalculaPrecio(network, NetworkLan.Device.PlayerModif.REMOVE);
            if (charge > 0) return Loc.Get("lan_apply_charge", charge);
            return charge < 0 ? Loc.Get("lan_apply_refund", -charge) : Loc.Get("lan_apply_free");
        }

        private static string PaymentText(ConfigLanUI window)
        {
            var network = _original != null ? _original(window) : null;
            int price = network == null ? 0 : ConfigLanUI.CalculaPrecio(network, NetworkLan.Device.PlayerModif.NONE);
            return Loc.Get("lan_payment_confirm", price);
        }

        /// <summary>
        /// Keys the window needs before the shared control reader: Apply changes and Restore Payment take money
        /// without a question from the game, so they wait for a second Enter on the same button.
        /// </summary>
        internal static bool Intercept(ConfigLanUI window, Selectable selected)
        {
            if (_armed != null)
            {
                if (WindowControls.Activate && selected == _armed && WindowControls.Available(selected))
                {
                    string text = selected == window.btnApply ? ApplyText(window) : PaymentText(window);
                    if (text != _armedText)
                    {
                        // The price changed since the first press. Ask again.
                        _armedText = text;
                        ScreenReader.Say(text);
                        return true;
                    }
                    _armed = null;
                    ((Button)selected).onClick.Invoke();
                    ScreenReader.Say(Loc.Get(selected == window.btnApply ? "lan_applying" : "lan_paying"));
                    return true;
                }
                _armed = null;
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    ScreenReader.Say(Loc.Get("lan_cancelled"));
                    return true;
                }
                return false;
            }
            if (!WindowControls.Activate || selected == null || !WindowControls.Available(selected)) return false;
            if (selected == window.btnApply) _armedText = ApplyText(window);
            else if (selected == window.restorePaymentBtn) _armedText = PaymentText(window);
            else return false;
            _armed = selected;
            ScreenReader.Say(_armedText);
            return true;
        }

        /// <summary>Reports what a button did after the shared control reader pressed it.</summary>
        internal static void AfterActivate(ConfigLanUI window, Selectable selected)
        {
            if (selected == window.btnConfigLan) ScreenReader.Say(Label(window, selected));
            else if (selected == window.btnBank || selected == window.btnBill || selected == window.btnCart) ScreenReader.Say(Info(window));
            else if (selected == window.btnRestore) ScreenReader.Say(Loc.Get("lan_discarded", Info(window)));
            else if (Is(selected, window.objBtnCancelNet))
                ScreenReader.Say(Loc.Get("lan_speed_kept", PanelControls.Describe(window.netSpeedDropDown, item => Label(window, item))));
            else if (selected == window.netSpeedDropDown && Shown(window.objBtnApplyNet)) ScreenReader.SayQueued(Loc.Get("lan_speed_pending"));
            else if (selected is Button button)
            {
                if (WindowControls.Invokes(button, nameof(ConfigLanUI.OnConnectServer))) ScreenReader.Say(Loc.Get("lan_connecting"));
                else if (WindowControls.Invokes(button, "OnCopyInfo")) ScreenReader.Say(Loc.Get("scan_copied"));
            }
        }

        #endregion

        #region Results

        // The server sends the rented networks. Choosing one is the first step, so the list gets the cursor.
        private static void Listed(ConfigLanUI __instance)
        {
            _listed.RemoveWhere(window => window == null); // closed windows
            _listed.Add(__instance);
            if (!ScanLanHandler.Current(__instance)) return;
            var events = EventSystem.current;
            if (events != null && events.currentSelectedGameObject == null && __instance.serverList.interactable)
                WindowControls.Select(__instance.serverList);
            ScanLanHandler.Announce(__instance);
        }

        private static List<object> Children(NetworkLan.Device device)
        {
            var items = new List<object>();
            items.AddRange(device.GetLanPcInfos());
            items.AddRange(device.GetDevices());
            return items;
        }

        // Drawing the map again forgets the chosen device, so keep it from before the change.
        private static void BeforeAdd(ConfigLanUI __instance, out KeyValuePair<NetworkLan.Device, List<object>> __state)
        {
            var chosen = ScanLanHandler.Chosen(__instance);
            var device = chosen != null ? chosen.GetDevice() : null;
            __state = new KeyValuePair<NetworkLan.Device, List<object>>(device, device != null ? Children(device) : null);
        }

        // The game refuses with its own message when the limit or the balance is reached.
        private static void AfterAdd(ConfigLanUI __instance, KeyValuePair<NetworkLan.Device, List<object>> __state)
        {
            if (__state.Key == null) return;
            var added = Children(__state.Key).Find(item => !__state.Value.Exists(old => ReferenceEquals(old, item)));
            if (added != null) ScanLanHandler.Report(__instance, Loc.Get("lan_added", ScanLanHandler.Kind(added), Info(__instance)), added);
        }

        private static void BeforeRemove(SimpleDevice __instance, out Removal __state)
        {
            __state = default;
            var window = __instance.GetComponentInParent<ConfigLanUI>();
            if (window == null) return;
            var nodes = ScanLanHandler.Devices(window);
            int index = nodes.FindIndex(node => node.View == __instance);
            if (index < 0) return;
            __state = new Removal
            {
                Window = window,
                Item = nodes[index].Item,
                Parent = nodes[index].Parent >= 0 ? nodes[nodes[index].Parent].Item : null,
                Before = Modif(nodes[index].Item)
            };
        }

        private static void AfterRemove(Removal __state)
        {
            if (__state.Window == null) return;
            // A new device leaves the network at once. An existing one is only marked until the changes are applied.
            bool gone = __state.Before == NetworkLan.Device.PlayerModif.ADD;
            string key = gone ? "lan_removed_new"
                : Modif(__state.Item) == NetworkLan.Device.PlayerModif.REMOVE ? "lan_marked_now" : "lan_unmarked";
            ScanLanHandler.Report(__state.Window, Loc.Get(key, Info(__state.Window)), gone ? __state.Parent : __state.Item);
        }

        private static void BeforeAddress(ConfigLanUI __instance, out object __state)
        {
            var chosen = ScanLanHandler.Chosen(__instance);
            __state = chosen != null ? ScanLanHandler.Data(chosen) : null;
        }

        private static void AfterAddress(ConfigLanUI __instance, string configIp, bool __result, object __state)
        {
            if (!__result) return; // The game shows why.
            if (__state != null) ScanLanHandler.FocusOn(__instance, __state);
            ScreenReader.Say(Loc.Get("lan_address_set", PanelControls.Clean(configIp ?? "")));
        }

        #endregion

        #region Address window

        /// <summary>The device address window: the local address, the gateway for computers, Apply and Cancel.</summary>
        internal static void Address(ConfigLanIP window, bool opening, bool key)
        {
            var root = PanelControls.Content(window);
            if (opening && !key)
            {
                // Typing goes straight into the address, as after a click on it.
                WindowControls.Select(window.inputIp);
                ScreenReader.SayQueued(Loc.Get("lan_address_intro", PanelControls.Text(root), PanelControls.Describe(window.inputIp, AddressLabel)));
                return;
            }
            PanelControls.Update(root, opening, key, AddressLabel);
        }

        // Each field has its label inside it, next to the text the player types.
        private static string AddressLabel(Selectable item)
        {
            if (!(item is TMP_InputField field)) return null;
            foreach (var text in field.GetComponentsInChildren<TMP_Text>())
                if (text != field.textComponent && text != field.placeholder) return WindowControls.Visible(text);
            return null;
        }

        #endregion
    }
}
