using System;
using System.Collections.Generic;
using HarmonyLib;
using MelonLoader;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GreyHaccess
{
    /// <summary>Keyboard access to the Main Menu and its asynchronously populated Programs panel.</summary>
    internal static class StartMenuHandler
    {
        private static readonly List<Button> _buttons = new List<Button>();
        private static bool _programs;
        private static int _index;
        private static int _openedFrame;

        internal static bool IsOpen => MenuInicio.Singleton != null && MenuInicio.Singleton.isActiveAndEnabled;

        internal static void Register(HarmonyLib.Harmony harmony)
        {
            try
            {
                harmony.Patch(AccessTools.Method(typeof(MenuInicio), nameof(MenuInicio.OnClickOpenMenu)),
                    postfix: new HarmonyMethod(typeof(StartMenuHandler), nameof(Opened)));
                harmony.Patch(AccessTools.Method(typeof(MenuInicio), nameof(MenuInicio.ResumePanelShow)),
                    postfix: new HarmonyMethod(typeof(StartMenuHandler), nameof(ProgramsLoaded)));
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"Start menu hooks failed: {ex.Message}");
            }
        }

        private static void Opened(MenuInicio __instance)
        {
            _openedFrame = Time.frameCount;
            _programs = false;
            ReadItems(__instance);
        }

        private static void ProgramsLoaded(MenuInicio __instance)
        {
            if (_programs && IsOpen) ReadItems(__instance);
        }

        private static void ReadItems(MenuInicio menu)
        {
            _index = 0;
            _buttons.Clear();
            // The Programs heading uses a pointer trigger rather than a Button.
            // Keep it as a separate first item. The remaining entries are native clicks.
            if (!_programs) _buttons.Add(null);
            var root = _programs ? menu.pendingPanelTool : menu.transform;
            foreach (var button in root.GetComponentsInChildren<Button>())
            {
                if (!button.isActiveAndEnabled || !button.IsInteractable()) continue;
                if (_programs)
                {
                    if (button.GetComponent<ItemMainMenu>() == null) continue;
                }
                else if (button.transform.IsChildOf(menu.pendingPanelTool) || button.name == "Programs")
                    continue;
                _buttons.Add(button);
            }
            Announce(true);
        }

        internal static void Open()
        {
            var menu = MenuInicio.Singleton;
            if (menu != null && DesktopFinder.Singleton != null && DesktopFinder.Singleton.isActiveAndEnabled)
                menu.OnClickOpenMenu();
        }

        internal static void Update()
        {
            var menu = MenuInicio.Singleton;
            if (!IsOpen)
            {
                Open();
                return;
            }

            if (Time.frameCount == _openedFrame) return;
            bool escape = Input.GetKeyDown(KeyCode.Escape);
            if (Input.GetKeyDown(KeyCode.F7) || Input.GetKeyDown(KeyCode.F8) || (escape && !_programs))
            {
                menu.OnHideMainMenu();
                ScreenReader.Say(Loc.Get("context_menu_closed"));
                return;
            }
            if (_programs && (escape || Input.GetKeyDown(KeyCode.LeftArrow)))
            {
                menu.OnHidePanel(menu.pendingPanelTool);
                _programs = false;
                ReadItems(menu);
                return;
            }
            if (_buttons.Count == 0)
            {
                if (Input.GetKeyDown(KeyCode.F2) || Main.EnterPressed) ReadItems(menu);
                return;
            }

            if (Input.GetKeyDown(KeyCode.UpArrow)) _index = Math.Max(0, _index - 1);
            else if (Input.GetKeyDown(KeyCode.DownArrow)) _index = Math.Min(_buttons.Count - 1, _index + 1);
            else if (Input.GetKeyDown(KeyCode.Home)) _index = 0;
            else if (Input.GetKeyDown(KeyCode.End)) _index = _buttons.Count - 1;
            else if (!_programs && _index == 0 && (Main.EnterPressed || Input.GetKeyDown(KeyCode.RightArrow)))
            {
                menu.OnShowPanelTool(menu.pendingPanelTool);
                _programs = true;
                ReadItems(menu);
                return;
            }
            else if (Main.EnterPressed)
            {
                var button = _buttons[_index];
                if (button != null && button.isActiveAndEnabled && button.IsInteractable())
                    button.onClick.Invoke();
                else ReadItems(menu);
                return;
            }
            else if (!Input.GetKeyDown(KeyCode.F2)) return;
            Announce(false);
        }

        private static void Announce(bool opening)
        {
            if (_buttons.Count == 0)
            {
                ScreenReader.Say(Loc.Get("programs_empty"));
                return;
            }

            var button = _buttons[_index];
            string label;
            if (!_programs && _index == 0) label = Loc.Get("programs_heading");
            else if (button != null)
            {
                label = button.GetComponentInChildren<TMP_Text>()?.text;
                if (string.IsNullOrWhiteSpace(label)) label = button.name;
            }
            else
            {
                ScreenReader.Say(Loc.Get("programs_empty"));
                return;
            }

            string item = Loc.Get("tray_item", label, _index + 1, _buttons.Count);
            ScreenReader.Say(opening ? Loc.Get(_programs ? "programs_open" : "start_menu_open", item) : item);
        }
    }
}
