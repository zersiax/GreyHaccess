using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using UI.Dialogs;

namespace GreyHaccess
{
    /// <summary>
    /// Handles UI accessibility: announces window focus changes, dialog open/close,
    /// and in-game notifications.
    /// </summary>
    public static class UIFocusHandler
    {
        private static FieldInfo _dialogoField;

        /// <summary>
        /// When true, the next SetFocus announcement is suppressed.
        /// Used by TutorialHandler to avoid redundant "file explorer" announcements
        /// when forwarding navigation to the linked window.
        /// </summary>
        public static bool SuppressNextFocusAnnouncement = false;

        /// <summary>
        /// Registers Harmony patches for UI focus and notification events.
        /// </summary>
        public static void Register(HarmonyLib.Harmony harmony)
        {
            try
            {
                // Cache reflection for protected dialogo field
                _dialogoField = AccessTools.Field(typeof(Ventana), "dialogo");

                // Patch Ventana.SetFocus — fires when a window gets focus
                var setFocusMethod = AccessTools.Method(typeof(Ventana), "SetFocus");
                if (setFocusMethod != null)
                {
                    harmony.Patch(setFocusMethod,
                        postfix: new HarmonyMethod(typeof(UIFocusHandler), nameof(SetFocus_Postfix)));
                    MelonLogger.Msg("Patched Ventana.SetFocus");
                }

                // Patch uDialog.Show — fires when a dialog is shown
                var showMethod = AccessTools.Method(typeof(uDialog), "Show",
                    new Type[] { typeof(bool), typeof(bool) });
                if (showMethod != null)
                {
                    harmony.Patch(showMethod,
                        postfix: new HarmonyMethod(typeof(UIFocusHandler), nameof(DialogShow_Postfix)));
                    MelonLogger.Msg("Patched uDialog.Show");
                }

                // Patch uDialog.Close — fires when a dialog is closed
                var closeMethod = AccessTools.Method(typeof(uDialog), "Close",
                    new Type[] { typeof(bool), typeof(bool), typeof(bool) });
                if (closeMethod != null)
                {
                    harmony.Patch(closeMethod,
                        postfix: new HarmonyMethod(typeof(UIFocusHandler), nameof(DialogClose_Postfix)));
                    MelonLogger.Msg("Patched uDialog.Close");
                }

                // Spawn runs only for accepted notifications, after the game's privacy filter.
                harmony.Patch(AccessTools.Method(typeof(ItemNotification), nameof(ItemNotification.Spawn)),
                    postfix: new HarmonyMethod(typeof(UIFocusHandler), nameof(NotificationShown)));
                MelonLogger.Msg("Patched ItemNotification.Spawn");
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"UIFocusHandler.Register failed: {ex.Message}");
            }
        }

        /// <summary>
        /// Announces which window received focus.
        /// </summary>
        private static void SetFocus_Postfix(Ventana __instance)
        {
            try
            {
                if (SuppressNextFocusAnnouncement)
                {
                    SuppressNextFocusAnnouncement = false;
                    return;
                }

                // Suppress focus announcements during system tray operations
                if (WindowControls.Selecting || DesktopHandler.Switching || Main.OverlayActive || SystemTrayHandler.SuppressFocusAnnouncements)
                    return;

                string title = GetWindowTitle(__instance);
                if (string.IsNullOrEmpty(title)) return;

                DebugLogger.Log(LogCategory.State, "UIFocus", $"Focus: {title}");
                ScreenReader.Say(Loc.Get("ui_focus", title));
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "UIFocus", $"SetFocus_Postfix error: {ex.Message}");
            }
        }

        /// <summary>
        /// Announces dialog shown with its title.
        /// </summary>
        private static void DialogShow_Postfix(uDialog __instance, bool restoreWindow)
        {
            try
            {
                if (DialogHandler.Track(__instance) || restoreWindow || DesktopHandler.Switching) return;
                if (SystemTrayHandler.SuppressFocusAnnouncements)
                    return;

                string title = __instance.GO_TitleText != null ? __instance.GO_TitleText.text : __instance.TitleText;
                if (string.IsNullOrEmpty(title)) return;

                DebugLogger.Log(LogCategory.State, "UIFocus", $"Dialog shown: {title}");
                bool settings = SettingsHandler.Supports(__instance.GetComponentInChildren<Ventana>());
                ScreenReader.Say(Loc.Get(settings ? "settings_intro" : "ui_opened", title));
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "UIFocus", $"DialogShow_Postfix error: {ex.Message}");
            }
        }

        /// <summary>
        /// Announces dialog closed.
        /// </summary>
        private static void DialogClose_Postfix(uDialog __instance, bool minimize)
        {
            try
            {
                if (DialogHandler.Forget(__instance) || minimize || DesktopHandler.Switching) return;
                // The game replaces the tutorial window for every step. "Closed" would sound like the end.
                if (__instance.GetComponentInChildren<AdvancedTutorial>() != null) return;
                string title = __instance.GO_TitleText != null ? __instance.GO_TitleText.text : "";
                if (string.IsNullOrEmpty(title)) return;

                DebugLogger.Log(LogCategory.State, "UIFocus", $"Dialog closed: {title}");
                ScreenReader.Say(Loc.Get("ui_closed", title));
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "UIFocus", $"DialogClose_Postfix error: {ex.Message}");
            }
        }

        private const int NotificationLimit = 30;
        private static readonly List<string> Notices = new List<string>(NotificationLimit);
        private static int _notice = -1;

        internal static void ClearNotifications()
        {
            Notices.Clear();
            _notice = -1;
        }

        internal static void ReviewNotification(bool newer)
        {
            if (Notices.Count == 0)
            {
                ScreenReader.Say(Loc.Get("notif_none"));
                return;
            }
            _notice = Mathf.Clamp(_notice + (newer ? -1 : 1), 0, Notices.Count - 1);
            ScreenReader.Say(Loc.Get("dialog_control", Notices[_notice], _notice + 1, Notices.Count));
        }

        /// <summary>Speaks a message and keeps it for review with Ctrl+F8.</summary>
        internal static void AddNotice(string message, bool interrupt)
        {
            if (Notices.Count == NotificationLimit) Notices.RemoveAt(Notices.Count - 1);
            Notices.Insert(0, message);
            _notice = -1;
            ScreenReader.Say(message, interrupt);
        }

        private static void NotificationShown(ItemNotification __instance, Notifications.NotifType notifType)
        {
            try
            {
                string message = WindowControls.Visible(__instance.message);
                if (message.Length == 0) return;
                if (notifType == Notifications.NotifType.CLIPBOARD ||
                    message.IndexOf("copied to the clipboard", StringComparison.OrdinalIgnoreCase) >= 0)
                    message = Loc.Get("notif_clipboard");
                bool warning = notifType == Notifications.NotifType.WARNING;
                AddNotice(Loc.Get("notif_item", Loc.Get(warning ? "notif_warning" : "notif_info"), message), warning);
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "UIFocus", $"NotificationShown error: {ex.Message}");
            }
        }

        /// <summary>
        /// Gets the title text of a window via its uDialog.
        /// </summary>
        private static string GetWindowTitle(Ventana ventana)
        {
            if (_dialogoField == null) return null;

            var dialog = _dialogoField.GetValue(ventana) as uDialog;
            if (dialog == null) return null;

            return dialog.GO_TitleText != null ? dialog.GO_TitleText.text : null;
        }
    }
}
