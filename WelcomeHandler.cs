using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using HarmonyLib;
using MelonLoader;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GreyHaccess
{
    /// <summary>
    /// Handles accessibility for the Welcome dialog shown on first boot.
    /// Reads body text, manages Tab/Enter/Escape for button navigation,
    /// and handles panel transitions.
    /// </summary>
    public static class WelcomeHandler
    {
        #region Fields

        private static Welcome _welcome;
        private static GameObject _lastActivePanel;
        private static List<Button> _currentButtons = new List<Button>();
        private static int _buttonIndex = -1;
        internal static bool IsFocused => _welcome != null && _welcome.isActiveAndEnabled && _welcome.IsFocused();
        internal static bool HandlesKey =>
            (Main.EnterPressed || Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.Escape) ||
             Input.GetKeyDown(KeyCode.F2)) && IsFocused;

        #endregion

        #region Registration

        /// <summary>
        /// Registers Harmony patches for the Welcome dialog.
        /// </summary>
        public static void Register(HarmonyLib.Harmony harmony)
        {
            try
            {
                // Patch Welcome.ConfigWelcome to capture instance
                var configMethod = AccessTools.Method(typeof(Welcome), nameof(Welcome.ConfigWelcome));
                if (configMethod != null)
                {
                    harmony.Patch(configMethod,
                        postfix: new HarmonyMethod(typeof(WelcomeHandler), nameof(ConfigWelcome_Postfix)));
                    MelonLogger.Msg("Patched Welcome.ConfigWelcome");
                }
                else
                {
                    MelonLogger.Warning("Welcome.ConfigWelcome NOT FOUND");
                }

                // Patch OnSkipTutorial
                var skipMethod = AccessTools.Method(typeof(Welcome), "OnSkipTutorial");
                if (skipMethod != null)
                {
                    harmony.Patch(skipMethod,
                        postfix: new HarmonyMethod(typeof(WelcomeHandler), nameof(OnSkipTutorial_Postfix)));
                    MelonLogger.Msg("Patched Welcome.OnSkipTutorial");
                }

                // Patch OnRespuestaTerminal
                var respuestaMethod = AccessTools.Method(typeof(Welcome), "OnRespuestaTerminal");
                if (respuestaMethod != null)
                {
                    harmony.Patch(respuestaMethod,
                        postfix: new HarmonyMethod(typeof(WelcomeHandler), nameof(OnRespuestaTerminal_Postfix)));
                    MelonLogger.Msg("Patched Welcome.OnRespuestaTerminal");
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"WelcomeHandler.Register failed: {ex.Message}");
            }
        }

        #endregion

        #region Patch Callbacks

        private static void ConfigWelcome_Postfix(Welcome __instance)
        {
            try
            {
                _welcome = __instance;
                _lastActivePanel = null;
                _currentButtons.Clear();
                _buttonIndex = -1;
                MelonLogger.Msg("Welcome dialog detected");
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"Welcome ConfigWelcome_Postfix error: {ex.Message}");
            }
        }

        private static void OnSkipTutorial_Postfix(Welcome __instance)
        {
            if (_welcome != __instance) ConfigWelcome_Postfix(__instance);
            try
            {
                ScreenReader.Say(Loc.Get("welcome_skip"));
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Welcome", $"OnSkipTutorial error: {ex.Message}");
            }
        }

        private static void OnRespuestaTerminal_Postfix(Welcome __instance, bool confirmacion)
        {
            try
            {
                string msg = confirmacion
                    ? Loc.Get("welcome_terminal_yes")
                    : Loc.Get("welcome_terminal_no");
                ScreenReader.Say(msg);
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Welcome", $"OnRespuestaTerminal error: {ex.Message}");
            }
        }

        #endregion

        #region Update

        /// <summary>
        /// Called from Main.OnUpdate(). Handles Tab/Enter/Escape and panel changes.
        /// </summary>
        public static void Update()
        {
            if (_welcome == null) return;

            try
            {
                if (_welcome.gameObject == null || !_welcome.gameObject.activeInHierarchy)
                {
                    _welcome = null;
                    _lastActivePanel = null;
                    _currentButtons.Clear();
                    _buttonIndex = -1;
                    return;
                }
            }
            catch
            {
                _welcome = null;
                return;
            }

            if (!_welcome.IsFocused()) return;

            // Detect panel change and read its text
            DetectPanelChange();
            if (Input.GetKeyDown(KeyCode.F2) && _lastActivePanel != null)
            {
                AnnouncePanel(_lastActivePanel);
                return;
            }

            // Tab: cycle buttons
            if (Input.GetKeyDown(KeyCode.Tab))
            {
                if (_currentButtons.Count > 0)
                {
                    if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
                    {
                        _buttonIndex = _buttonIndex < 0 ? _currentButtons.Count - 1 :
                            (_buttonIndex - 1 + _currentButtons.Count) % _currentButtons.Count;
                    }
                    else
                    {
                        _buttonIndex = (_buttonIndex + 1) % _currentButtons.Count;
                    }
                    AnnounceButton(_buttonIndex);
                }
            }

            // Enter: press focused button
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                if (_buttonIndex >= 0 && _buttonIndex < _currentButtons.Count)
                {
                    var btn = _currentButtons[_buttonIndex];
                    if (btn != null && btn.isActiveAndEnabled && btn.IsInteractable())
                    {
                        DebugLogger.LogInput("Enter", $"Press button {_buttonIndex}");
                        btn.onClick.Invoke();
                    }
                }
            }

            // Escape: close the Welcome window
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                // Only allow closing if the close button is visible
                if (_welcome.closeButtonWindow != null && _welcome.closeButtonWindow.activeInHierarchy)
                {
                    DebugLogger.LogInput("Escape", "Close Welcome");
                    _welcome.CloseTaskBar();
                }
            }
        }

        #endregion

        #region Helpers

        /// <summary>
        /// Checks if the active panel changed and announces new content.
        /// </summary>
        private static void DetectPanelChange()
        {
            GameObject activePanel = null;

            if (_welcome.mainPanel != null && _welcome.mainPanel.activeInHierarchy)
                activePanel = _welcome.mainPanel;
            else if (_welcome.startTutoPanel != null && _welcome.startTutoPanel.activeInHierarchy)
                activePanel = _welcome.startTutoPanel;
            else if (_welcome.panelInfoText != null && _welcome.panelInfoText.activeInHierarchy)
                activePanel = _welcome.panelInfoText;
            else if (_welcome.terminalQuestion != null && _welcome.terminalQuestion.activeInHierarchy)
                activePanel = _welcome.terminalQuestion;

            if (activePanel != null && activePanel != _lastActivePanel)
            {
                _lastActivePanel = activePanel;
                RefreshButtons(activePanel);
                AnnouncePanel(activePanel);
            }
        }

        /// <summary>
        /// Finds all active buttons in the panel for Tab navigation.
        /// </summary>
        private static void RefreshButtons(GameObject panel)
        {
            _currentButtons.Clear();
            _buttonIndex = -1;

            // Collect buttons from the panel itself
            var panelButtons = panel.GetComponentsInChildren<Button>(false);
            foreach (var btn in panelButtons)
            {
                if (btn.interactable && btn.gameObject.activeInHierarchy)
                {
                    _currentButtons.Add(btn);
                }
            }

            // Also check the close button (it's outside the panels)
            if (_welcome.closeButtonWindow != null && _welcome.closeButtonWindow.activeInHierarchy)
            {
                var closeBtn = _welcome.closeButtonWindow.GetComponentInChildren<Button>(false);
                if (closeBtn != null && closeBtn.interactable && !_currentButtons.Contains(closeBtn))
                {
                    _currentButtons.Add(closeBtn);
                }
            }

            DebugLogger.Log(LogCategory.Handler, "Welcome", $"Found {_currentButtons.Count} buttons");
        }

        /// <summary>
        /// Reads all text content from a panel + button names.
        /// </summary>
        private static void AnnouncePanel(GameObject panel)
        {
            var texts = new List<string>();

            // Get TMP_Text components (skip button labels — we list those separately)
            var tmpTexts = panel.GetComponentsInChildren<TMP_Text>(false);
            foreach (var tmp in tmpTexts)
            {
                // Skip if this is inside a Button
                if (tmp.GetComponentInParent<Button>() != null) continue;

                string cleaned = StripTags(tmp.text);
                if (!string.IsNullOrEmpty(cleaned))
                {
                    texts.Add(cleaned);
                }
            }

            // Get legacy UI.Text components
            var uiTexts = panel.GetComponentsInChildren<Text>(false);
            foreach (var uiText in uiTexts)
            {
                if (uiText.GetComponentInParent<Button>() != null) continue;

                string cleaned = StripTags(uiText.text);
                if (!string.IsNullOrEmpty(cleaned) && !texts.Contains(cleaned))
                {
                    texts.Add(cleaned);
                }
            }

            // List button names
            var buttonNames = new List<string>();
            foreach (var btn in _currentButtons)
            {
                string label = GetButtonLabel(btn);
                if (!string.IsNullOrEmpty(label))
                {
                    buttonNames.Add(label);
                }
            }

            string announcement = string.Join(". ", texts);
            if (buttonNames.Count > 0)
            {
                announcement += ". " + Loc.Get("welcome_buttons", string.Join(", ", buttonNames));
            }

            if (!string.IsNullOrEmpty(announcement))
            {
                DebugLogger.Log(LogCategory.Handler, "Welcome", $"Panel: {announcement}");
                ScreenReader.Say(announcement);
            }
        }

        /// <summary>
        /// Announces the button at the given index.
        /// </summary>
        private static void AnnounceButton(int index)
        {
            if (index < 0 || index >= _currentButtons.Count) return;

            string label = GetButtonLabel(_currentButtons[index]);
            if (!string.IsNullOrEmpty(label))
            {
                string announcement = Loc.Get("welcome_button_focus", label, index + 1, _currentButtons.Count);
                DebugLogger.Log(LogCategory.Handler, "Welcome", $"Button focus: {label}");
                ScreenReader.Say(announcement);
            }
        }

        private static string GetButtonLabel(Button btn)
        {
            if (btn == null) return null;

            var tmpText = btn.GetComponentInChildren<TMP_Text>();
            if (tmpText != null && !string.IsNullOrEmpty(tmpText.text))
                return tmpText.text;

            var legacyText = btn.GetComponentInChildren<Text>();
            if (legacyText != null && !string.IsNullOrEmpty(legacyText.text))
                return legacyText.text;

            return btn.name;
        }

        private static string StripTags(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            text = Regex.Replace(text, @"<[^>]+>", "");
            return text.Trim();
        }

        #endregion
    }
}
