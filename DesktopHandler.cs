using System;
using HarmonyLib;
using MelonLoader;
using UI.Dialogs;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GreyHaccess
{
    /// <summary>Keyboard access to the desktop and both of the game's window switchers.</summary>
    public static class DesktopHandler
    {
        private static readonly System.Reflection.FieldInfo SwitcherTask = AccessTools.Field(typeof(TaskSwitcherItem), "taskBarItem");
        private static int _switchFrame = -1;
        private static uDialog _lastFocused;

        // Restoring a group calls Show and SetFocus on several windows in succession.
        internal static bool Switching => _switchFrame == Time.frameCount;

        internal static bool HasDesktopFocus => DesktopFinder.Singleton != null &&
            DesktopFinder.Singleton.isActiveAndEnabled && DesktopFinder.Singleton.IsFocused();

        internal static Ventana FocusedWindow()
        {
            if (HasDesktopFocus) return null;
            var bar = uDialog_TaskBar.Singleton;
            var task = bar != null ? bar.CurrentTask : null;
            // Some floating windows are never added to Tasks. Recheck the
            // native focus before using a dialog remembered from a focus event.
            if (IsForeground(task)) return task.GetComponentInChildren<Ventana>();
            return _lastFocused != task && IsForeground(_lastFocused) ? _lastFocused.GetComponentInChildren<Ventana>() : null;
        }

        private static bool IsForeground(uDialog dialog) => dialog != null && dialog.isVisible &&
            dialog.gameObject.activeInHierarchy && IsFocused(dialog);

        // uDialog.IsFocused means "drawn on top". A tutorial stays on top of the window
        // it is linked to, even after the player focuses that window. The taskbar's
        // current task then tells which of the two has the keyboard.
        internal static bool IsFocused(uDialog dialog)
        {
            if (dialog == null) return false;
            var linked = LinkedFocus();
            return linked != null ? dialog == linked : dialog.IsFocused();
        }

        private static uDialog LinkedFocus()
        {
            var bar = uDialog_TaskBar.Singleton;
            var task = bar != null ? bar.CurrentTask : null;
            if (task == null || !task.isVisible || !task.gameObject.activeInHierarchy) return null;
            var window = task.GetComponentInChildren<Ventana>();
            var tutorial = window != null ? window.GetTutorialWindow() : null;
            var above = tutorial != null ? tutorial.GetComponentInParent<uDialog>() : null;
            return above != null && above != task && above.IsFocused() ? task : null;
        }

        // The game already makes this exception for its browser. Without it, native
        // shortcuts and Tab stop working in every other window the tutorial points at.
        private static void AfterIsFocused(Ventana __instance, ref bool __result)
        {
            if (__result || __instance is DesktopFinder) return;
            var linked = LinkedFocus();
            __result = linked != null && __instance.GetComponentInParent<uDialog>() == linked;
        }

        internal static bool SwitcherOpen => TaskSwitcher.Singleton != null &&
            TaskSwitcher.Singleton.mainPanel != null && TaskSwitcher.Singleton.mainPanel.activeInHierarchy;

        /// <summary>Observes the native Ctrl+D and Ctrl+Tab actions without simulating their keys.</summary>
        public static void Register(HarmonyLib.Harmony harmony)
        {
            try
            {
                harmony.Patch(AccessTools.Method(typeof(DesktopFinder), nameof(DesktopFinder.SetFocus)),
                    postfix: new HarmonyMethod(typeof(DesktopHandler), nameof(DesktopFocused)));
                harmony.Patch(AccessTools.Method(typeof(uDialog_TaskBar), nameof(uDialog_TaskBar.ToggleDesktop)),
                    prefix: new HarmonyMethod(typeof(DesktopHandler), nameof(BeforeToggle)),
                    postfix: new HarmonyMethod(typeof(DesktopHandler), nameof(AfterToggle)));
                harmony.Patch(AccessTools.Method(typeof(TaskSwitcherItem), nameof(TaskSwitcherItem.Selection)),
                    postfix: new HarmonyMethod(typeof(DesktopHandler), nameof(SwitcherSelection)));
                harmony.Patch(AccessTools.Method(typeof(TaskSwitcher), "Update"),
                    prefix: new HarmonyMethod(typeof(DesktopHandler), nameof(AllowSwitcherInput)));
                harmony.Patch(AccessTools.Method(typeof(uDialog), nameof(uDialog.Focus)),
                    postfix: new HarmonyMethod(typeof(DesktopHandler), nameof(WindowFocused)));
                harmony.Patch(AccessTools.Method(typeof(Ventana), nameof(Ventana.IsFocused)),
                    postfix: new HarmonyMethod(typeof(DesktopHandler), nameof(AfterIsFocused)));
                MelonLogger.Msg("Patched desktop focus, Show Desktop and task switcher");
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"DesktopHandler.Register failed: {ex.Message}");
            }
        }

        private static void DesktopFocused(DesktopFinder __instance)
        {
            if (!Switching && !Main.OverlayActive)
                FileExplorerHandler.AnnounceCurrentState(__instance);
        }

        // Some controls, including every native browser form, live beside
        // the Ventana component under the containing dialog.
        internal static Ventana Owner(Component control)
        {
            var dialog = control.GetComponentInParent<uDialog>();
            return dialog != null ? dialog.GetComponentInChildren<Ventana>() : control.GetComponentInParent<Ventana>();
        }

        private static void WindowFocused(uDialog __instance)
        {
            if (!__instance.isVisible) return;
            _lastFocused = __instance;
            // Taskbar clicks go directly through uDialog.Focus, bypassing Ventana.SetFocus.
            if (__instance.GO_TaskBar != null && HasDesktopFocus)
                DesktopFinder.Singleton.UnFocus();

            var window = __instance.GetComponentInChildren<Ventana>();
            AppWindowHandler.Focus(window);
            BrowserHandler.CancelPayment();
            if (window is HtmlBrowser browser) BrowserHandler.FocusWindow(browser);
            else if (window is MailWindow mail) MailHandler.FocusWindow(mail);
            else if (window is Mapa map) MapHandler.FocusWindow(map);
            else if (window is ManualHelp manual) ManualHandler.FocusWindow(manual);

            // UnFocus disables spatial navigation but Unity can still submit a
            // selected icon or control in the window behind the new one.
            var events = EventSystem.current;
            var selected = events?.currentSelectedGameObject;
            if (selected != null && !events.alreadySelecting && !selected.transform.IsChildOf(__instance.transform)
                && Owner(selected.transform) != null)
                events.SetSelectedGameObject(null);
        }

        private static bool AllowSwitcherInput() => SwitcherOpen || !Main.OwnsInput;

        private static bool BeforeToggle(out bool __state)
        {
            __state = !Main.OverlayActive && !SwitcherOpen && WindowZoneManager.Singleton != null &&
                !WindowZoneManager.Singleton.IsEditing && DesktopFinder.Singleton != null;
            if (__state) _switchFrame = Time.frameCount;
            return __state;
        }

        private static void AfterToggle(uDialog_TaskBar __instance, bool __state)
        {
            if (!__state) return;
            var desktop = DesktopFinder.Singleton;
            var task = __instance.CurrentTask;
            if (task != null && task.isVisible && !desktop.IsFocused())
            {
                AnnounceTask(__instance, task);
                return;
            }

            FocusDesktop();
        }

        // Put a real icon under keyboard focus, even when no windows are open.
        internal static void FocusDesktop()
        {
            var desktop = DesktopFinder.Singleton;
            if (desktop == null)
            {
                DebugLogger.Log(LogCategory.Handler, "Desktop", "No desktop to focus");
                ScreenReader.Say(Loc.Get("taskbar_no_focus"));
                return;
            }
            _switchFrame = Time.frameCount;
            if (!desktop.IsFocused()) desktop.SetFocus();
            FileExplorerHandler.RestoreSelection(desktop);
            FileExplorerHandler.AnnounceCurrentState(desktop);
        }

        private static void SwitcherSelection(TaskSwitcherItem __instance, bool enable)
        {
            if (!enable || __instance.tmpText == null) return;
            var task = SwitcherTask?.GetValue(__instance) as uDialog_TaskBar_Task;
            string place = task != null && task.Dialog != null ? Place(task.Dialog) : "";
            ScreenReader.Say(Loc.Get("ui_focus", __instance.tmpText.text + place));
        }

        /// <summary>Handles unmodified F3/F4 and Ctrl+W. Returns true if the key was handled.</summary>
        public static bool Update()
        {
            var bar = uDialog_TaskBar.Singleton;
            if (bar == null || !bar.isActiveAndEnabled || Main.AltHeld || Main.ShiftHeld ||
                (WindowZoneManager.Singleton != null && WindowZoneManager.Singleton.IsEditing)) return false;

            if (Main.ControlHeld)
            {
                if (!Input.GetKeyDown(KeyCode.W)) return false;
                CloseCurrentWindow(bar);
                return true;
            }

            int direction = Input.GetKeyDown(KeyCode.F3) ? 1 : Input.GetKeyDown(KeyCode.F4) ? -1 : 0;
            if (direction == 0) return false;
            NavigateTaskbar(bar, direction);
            return true;
        }

        private static void NavigateTaskbar(uDialog_TaskBar bar, int direction)
        {
            var tasks = bar.Tasks;
            int index = HasDesktopFocus || bar.CurrentTask == null ? -1 : tasks.IndexOf(bar.CurrentTask);
            if (index < 0 && direction < 0) index = 0;
            for (int i = 0; i < tasks.Count; i++)
            {
                index = (index + direction + tasks.Count) % tasks.Count;
                var task = tasks[index];
                if (task == null) continue;
                Activate(task);
                AnnounceTask(bar, task);
                return;
            }
            ScreenReader.Say(Loc.Get("taskbar_no_windows"));
        }

        // Restore the window if it is minimized, then focus it.
        internal static void Activate(uDialog task)
        {
            _switchFrame = Time.frameCount;
            if (!task.isVisible || !task.gameObject.activeInHierarchy)
            {
                task.Show(true, true);
                if (!task.FocusOnShow) task.Focus();
            }
            else
            {
                task.Focus();
            }
        }

        internal static string Title(uDialog task) =>
            string.IsNullOrWhiteSpace(task.TitleText) ? task.name : task.TitleText;

        // The game shows a remote window by the color of its title bar, and adds the address
        // and computer name to the title. Only the missing half needs words.
        private static bool AnyRemote()
        {
            var bar = uDialog_TaskBar.Singleton;
            if (bar == null) return false;
            foreach (var task in bar.Tasks)
            {
                var window = task != null ? task.GetComponentInChildren<Ventana>(true) : null;
                if (window != null && window.IsRemoteConnection()) return true;
            }
            return false;
        }

        /// <summary>
        /// Names the computer a window works on, or returns null while every window is on the player's own.
        /// </summary>
        internal static string Computer(Ventana window)
        {
            if (window == null || !AnyRemote()) return null;
            if (!window.IsRemoteConnection()) return Loc.Get("computer_local");
            // Use the title, not the fields behind it. Streaming mode hides the address there.
            var dialog = window.GetComponentInParent<uDialog>();
            string title = dialog != null ? Title(dialog) : "";
            int start = title.LastIndexOf(" - ", StringComparison.Ordinal);
            return start >= 0 && title.IndexOf('@', start) > 0 ? title.Substring(start + 3) : Loc.Get("computer_remote");
        }

        // What to add to a title when switching, so two File Explorers or terminals can be told apart.
        private static string Place(uDialog task)
        {
            var window = task.GetComponentInChildren<Ventana>(true);
            string place = "";
            if ((window is VentanaFinder || window is Terminal) && !window.IsRemoteConnection() && AnyRemote())
                place = ", " + Loc.Get("computer_local");
            var path = window is VentanaFinder finder && !(window is DialogoFinder) ? finder.barraDir : null;
            return path != null && !string.IsNullOrEmpty(path.text) ? place + ", " + path.text : place;
        }

        internal static void AnnounceTask(uDialog_TaskBar bar, uDialog task)
        {
            var finder = task.GetComponentInChildren<VentanaFinder>();
            if (finder != null) FileExplorerHandler.RestoreSelection(finder);
            string title = Title(task) + Place(task);
            ScreenReader.Say(Loc.Get("taskbar_window", title, bar.Tasks.IndexOf(task) + 1, bar.Tasks.Count));
        }

        private static void CloseCurrentWindow(uDialog_TaskBar bar)
        {
            // CurrentTask can still point at an app behind the desktop or a floating dialog.
            var task = bar.CurrentTask;
            if (task == null || HasDesktopFocus || !task.isVisible || !task.gameObject.activeInHierarchy ||
                !bar.Tasks.Contains(task) || !IsFocused(task))
            {
                ScreenReader.Say(Loc.Get("taskbar_no_focus"));
                return;
            }

            var window = task.GetComponentInChildren<Ventana>();
            if (window == null)
            {
                ScreenReader.Say(Loc.Get("taskbar_no_focus"));
                return;
            }

            // The window can ask about unsaved changes. Only uDialog.Close confirms closure.
            // Prefer the real title button. On some windows it also tells the tutorial that
            // its "close this window" step is done, which CloseTaskBar alone does not.
            var close = task.GO_TitleCloseButton;
            if (close != null && close.isActiveAndEnabled && close.IsInteractable() && close.onClick.GetPersistentEventCount() > 0)
                close.onClick.Invoke();
            else window.CloseTaskBar();
        }
    }
}
