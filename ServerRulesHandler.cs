using System;
using HarmonyLib;
using MelonLoader;
using TMPro;
using UnityEngine;
using UI.Dialogs;

namespace GreyHaccess
{
    /// <summary>
    /// Handles accessibility for the ServerRulesWindow dialog shown in online mode.
    /// Announces rules text, Enter to agree, Escape to cancel.
    /// </summary>
    public static class ServerRulesHandler
    {
        #region Fields

        private static ServerRulesWindow _rulesWindow;
        private static bool _announced;
        internal static bool IsOpen => _rulesWindow != null && _rulesWindow.isActiveAndEnabled;

        #endregion

        #region Registration

        /// <summary>
        /// Registers Harmony patches for ServerRulesWindow.
        /// </summary>
        public static void Register(HarmonyLib.Harmony harmony)
        {
            try
            {
                var startMethod = AccessTools.Method(typeof(ServerRulesWindow), "Start");
                if (startMethod != null)
                {
                    harmony.Patch(startMethod,
                        postfix: new HarmonyMethod(typeof(ServerRulesHandler), nameof(Start_Postfix)));
                    MelonLogger.Msg("Patched ServerRulesWindow.Start");
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"ServerRulesHandler.Register failed: {ex.Message}");
            }
        }

        #endregion

        #region Patch Callbacks

        private static void Start_Postfix(ServerRulesWindow __instance)
        {
            _rulesWindow = __instance;
            _announced = false;
        }

        #endregion

        #region Update

        /// <summary>
        /// Called from Main.OnUpdate(). Announces dialog and handles keyboard.
        /// </summary>
        public static void Update()
        {
            if (_rulesWindow == null) return;

            try
            {
                if (!_rulesWindow.gameObject.activeInHierarchy)
                {
                    _rulesWindow = null;
                    _announced = false;
                    return;
                }
            }
            catch
            {
                _rulesWindow = null;
                _announced = false;
                return;
            }

            if (!_announced || Input.GetKeyDown(KeyCode.F2))
            {
                AnnounceRules();
                _announced = true;
                return;
            }

            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                DebugLogger.LogInput("Enter", "ServerRules Agree");
                try
                {
                    _rulesWindow.OnAgreeRules();
                    _rulesWindow = null;
                    _announced = false;
                }
                catch (Exception ex)
                {
                    DebugLogger.Log(LogCategory.Handler, "ServerRules", $"OnAgreeRules failed: {ex.Message}");
                }
            }
            else if (Input.GetKeyDown(KeyCode.Escape))
            {
                DebugLogger.LogInput("Escape", "ServerRules Cancel");
                try
                {
                    _rulesWindow.OnCancelRules();
                    _rulesWindow = null;
                    _announced = false;
                }
                catch (Exception ex)
                {
                    DebugLogger.Log(LogCategory.Handler, "ServerRules", $"OnCancelRules failed: {ex.Message}");
                }
            }
        }

        #endregion

        #region Helpers

        private static void AnnounceRules()
        {
            try
            {
                var dialog = _rulesWindow.GetComponent<uDialog>();
                if (dialog == null) return;

                var texts = dialog.GetComponentsInChildren<TMP_Text>(true);
                var sb = new System.Text.StringBuilder();
                foreach (var t in texts)
                {
                    if (t == null) continue;
                    string cleaned = t.text?.Trim();
                    if (!string.IsNullOrEmpty(cleaned))
                    {
                        if (sb.Length > 0) sb.Append(". ");
                        sb.Append(cleaned);
                    }
                }

                string content = sb.Length > 0 ? sb.ToString() : Loc.Get("server_rules_no_text");
                ScreenReader.Say(Loc.Get("server_rules_opened", content));
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "ServerRules", $"AnnounceRules failed: {ex.Message}");
                ScreenReader.Say(Loc.Get("server_rules_fallback"));
            }
        }

        #endregion
    }
}
