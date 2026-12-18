using System;
using HarmonyLib;
using MelonLoader;
using MissionConfig;
using UnityEngine;

namespace GreyHaccess
{
    /// <summary>
    /// Handles accessibility for the PanelMission dialog (mission contract details).
    /// Announces mission title, description, and reward when a mission is selected.
    /// Provides Enter to accept and Escape to cancel.
    /// </summary>
    public static class MissionHandler
    {
        #region Fields

        private static PanelMission _panel;

        #endregion

        #region Registration

        /// <summary>
        /// Registers Harmony patches for mission accessibility.
        /// </summary>
        public static void Register(HarmonyLib.Harmony harmony)
        {
            try
            {
                // Patch PanelMission.AddMission — announce mission details
                var addMissionMethod = AccessTools.Method(typeof(PanelMission), "AddMission",
                    new Type[] { typeof(DirectMission), typeof(string), typeof(GameObject), typeof(bool) });
                if (addMissionMethod != null)
                {
                    harmony.Patch(addMissionMethod,
                        postfix: new HarmonyMethod(typeof(MissionHandler), nameof(AddMission_Postfix)));
                    MelonLogger.Msg("Patched PanelMission.AddMission");
                }

                // Patch PanelMission.OnAceptar — announce mission accepted
                var acceptMethod = AccessTools.Method(typeof(PanelMission), "OnAceptar");
                if (acceptMethod != null)
                {
                    harmony.Patch(acceptMethod,
                        postfix: new HarmonyMethod(typeof(MissionHandler), nameof(OnAceptar_Postfix)));
                    MelonLogger.Msg("Patched PanelMission.OnAceptar");
                }

                MelonLogger.Msg("MissionHandler patches registered");
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"MissionHandler.Register failed: {ex.Message}");
            }
        }

        #endregion

        #region Patch Callbacks

        /// <summary>
        /// Announces mission details when the panel is populated.
        /// </summary>
        private static void AddMission_Postfix(PanelMission __instance)
        {
            try
            {
                _panel = __instance;

                string title = __instance.titleLabel?.text ?? "";
                string content = __instance.contentMission?.text ?? "";
                string reward = __instance.rewardText?.text ?? "";

                string announcement = Loc.Get("mission_details", title, content, reward);
                DebugLogger.Log(LogCategory.Handler, "Mission", $"Mission: {title}, reward: {reward}");
                ScreenReader.Say(announcement);
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Mission", $"AddMission_Postfix error: {ex.Message}");
            }
        }

        /// <summary>
        /// Announces mission accepted.
        /// </summary>
        private static void OnAceptar_Postfix()
        {
            try
            {
                _panel = null;
                ScreenReader.Say(Loc.Get("mission_accepted"));
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Mission", $"OnAceptar_Postfix error: {ex.Message}");
            }
        }

        #endregion

        #region Update

        /// <summary>
        /// Called from Main.OnUpdate(). Handles mission panel keyboard input.
        /// </summary>
        public static void Update()
        {
            if (_panel == null) return;

            try
            {
                if (!_panel.IsFocused())
                {
                    _panel = null;
                    return;
                }
            }
            catch
            {
                _panel = null;
                return;
            }

            // Enter: accept mission
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                DebugLogger.LogInput("Enter", "Accept mission");
                _panel.OnAceptar();
            }
            // Escape: cancel / close
            else if (Input.GetKeyDown(KeyCode.Escape))
            {
                DebugLogger.LogInput("Escape", "Cancel mission");
                _panel.OnCancelar();
                _panel = null;
                ScreenReader.Say(Loc.Get("mission_cancelled"));
            }
            // F2: re-read mission details
            else if (Input.GetKeyDown(KeyCode.F2))
            {
                string title = _panel.titleLabel?.text ?? "";
                string content = _panel.contentMission?.text ?? "";
                string reward = _panel.rewardText?.text ?? "";

                ScreenReader.Say(Loc.Get("mission_details", title, content, reward));
            }
        }

        #endregion
    }
}
