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
    /// Company Admin (AdminCompany): the owned companies, their internet speed, admin restore and the rshell settings.
    /// The company network is read by <see cref="ScanLanHandler"/>, whose device menus also offer Open rshell here.
    /// </summary>
    internal static class CompanyAdminHandler
    {
        private static readonly HashSet<AdminCompany> _listed = new HashSet<AdminCompany>();

        /// <summary>Registers the hooks for the company list and the admin restore result.</summary>
        internal static void Register(HarmonyLib.Harmony harmony)
        {
            try
            {
                harmony.Patch(AccessTools.DeclaredMethod(typeof(AdminCompany), "ResumeConnectionWindow", new[] { typeof(string) }),
                    postfix: new HarmonyMethod(typeof(CompanyAdminHandler), nameof(Listed)));
                harmony.Patch(AccessTools.DeclaredMethod(typeof(AdminCompany), nameof(AdminCompany.ResumeAdminRestore)),
                    postfix: new HarmonyMethod(typeof(CompanyAdminHandler), nameof(RestoreChanged)));
            }
            catch (Exception ex) { MelonLogger.Error($"CompanyAdminHandler.Register failed: {ex.Message}"); }
        }

        #region Reading

        private static string Option(TMP_Dropdown list) =>
            list.value >= 0 && list.value < list.options.Count ? PanelControls.Clean(list.options[list.value].text) : "";

        // The title or label the game shows next to a control, found by its name in the shipped window.
        private static string Caption(Selectable item, string name)
        {
            var label = item.transform.parent != null ? item.transform.parent.Find(name) : null;
            string text = label != null ? WindowControls.Visible(label.GetComponent<TMP_Text>()) : "";
            return text.Length > 0 ? text : null;
        }

        private static Slider Switch(AdminCompany window) => window.adminRestoreToggle != null ? window.adminRestoreToggle.slider : null;

        private static string SwitchText(AdminCompany window)
        {
            var toggle = window.adminRestoreToggle;
            string name = Caption(toggle.slider, "title (1)") ?? Loc.Get("lan_restore");
            return Loc.Get("lan_switch", name, WindowControls.Visible(toggle.labelSwitch));
        }

        /// <summary>What the window shows as a whole: the company list, a network being loaded, or the map.</summary>
        internal static string Intro(AdminCompany window, int count, bool ready)
        {
            string company = Option(window.companyDropdown);
            if (ready) return Loc.Get("lan_company_ready", company, count);
            if (!_listed.Contains(window)) return Loc.Get("lan_company_listing");
            if (!window.companyDropdown.interactable && !window.loadingPanel.activeInHierarchy)
                return Loc.Get("lan_company_title", company);
            return Loc.Get("lan_company_loading", company);
        }

        /// <summary>The company, its internet speed, admin restore and the rshell server.</summary>
        internal static string Summary(AdminCompany window)
        {
            var parts = new List<string>
            {
                PanelControls.Describe(window.companyDropdown, item => Label(window, item)),
                PanelControls.Describe(window.netspeedDropdown, item => Label(window, item))
            };
            if (Switch(window) != null) parts.Add(SwitchText(window));
            parts.Add(PanelControls.Describe(window.serverRshellIP, item => Label(window, item)));
            parts.Add(PanelControls.Describe(window.serverRshellPort, item => Label(window, item)));
            return string.Join(". ", parts.ToArray());
        }

        /// <summary>Names each control by the label or title the game shows next to it.</summary>
        internal static string Label(AdminCompany window, Selectable item)
        {
            if (item == window.companyDropdown) return Caption(item, "labelOwnedCompany");
            if (item == window.netspeedDropdown) return Caption(item, "title (1)");
            if (item == window.serverRshellIP) return Caption(item, "labelrshellIP");
            if (item == window.serverRshellPort) return Caption(item, "labelPort");
            if (item == Switch(window)) return SwitchText(window);
            return null;
        }

        #endregion

        #region Keys

        /// <summary>
        /// The admin restore switch is drawn as a slider. Enter, Space and the arrows flip it as a click does,
        /// and Tab announces it as a switch. Returns true when the key was handled.
        /// </summary>
        internal static bool Intercept(AdminCompany window, Selectable selected, Transform root,
            Predicate<Transform> include, Func<Selectable, string> label)
        {
            var slider = Switch(window);
            if (slider == null) return false;
            if (Input.GetKeyDown(KeyCode.F5) && Main.ShiftHeld)
            {
                var all = PanelControls.Collect(root, include);
                ScreenReader.Say(all.Count == 0 ? Loc.Get("panel_none") : string.Join(". ",
                    all.ConvertAll(item => item == slider ? SwitchText(window) : PanelControls.Describe(item, label)).ToArray()));
                return true;
            }
            // Up and Down also move between the controls while no network is shown.
            bool moving = Input.GetKeyDown(KeyCode.Tab) ||
                (WindowControls.Step && !ScanLanHandler.Ready(window) && !(selected is TMP_InputField));
            if (moving)
            {
                var controls = PanelControls.Collect(root, include);
                int next = WindowControls.Move(WindowControls.Selection(controls), controls.Count);
                if (next < 0 || controls[next] != slider) return false;
                PanelControls.Reset();
                WindowControls.Select(slider);
                ScreenReader.Say(Loc.Get("dialog_control", SwitchText(window), next + 1, controls.Count));
                return true;
            }
            if (selected != slider) return false;
            if (WindowControls.Activate || WindowControls.Horizontal != 0)
            {
                if (!WindowControls.Available(slider))
                {
                    ScreenReader.Say(SwitchText(window));
                    return true;
                }
                // The game's click handler flips the switch and asks the server.
                window.adminRestoreToggle.OnPointerClick(new PointerEventData(EventSystem.current));
                ScreenReader.Say(SwitchText(window));
                return true;
            }
            if (Input.GetKeyDown(KeyCode.F2))
            {
                ScreenReader.Say(SwitchText(window));
                return true;
            }
            return false;
        }

        /// <summary>Reports what a control did after the shared control reader pressed it.</summary>
        internal static void AfterActivate(AdminCompany window, Selectable selected)
        {
            if (selected == window.companyDropdown && window.loadingPanel.activeInHierarchy)
                ScreenReader.SayQueued(Loc.Get("lan_company_loading", Option(window.companyDropdown)));
        }

        #endregion

        #region Results

        private static void Listed(AdminCompany __instance)
        {
            _listed.RemoveWhere(window => window == null); // closed windows
            _listed.Add(__instance);
            if (ScanLanHandler.Current(__instance)) ScanLanHandler.Announce(__instance);
        }

        // The server confirms the switch, or the game shows why it refused.
        private static void RestoreChanged(AdminCompany __instance, string output)
        {
            if (string.IsNullOrEmpty(output) && ScanLanHandler.Current(__instance) && Switch(__instance) != null)
                ScreenReader.Say(SwitchText(__instance));
        }

        #endregion
    }
}
