using System;
using System.Collections.Generic;
using UnityEngine.UI;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GreyHaccess
{
    /// <summary>
    /// Handles accessibility for VentanaFinder (file explorer) windows.
    /// Announces folder contents, icon selection, and navigation via Harmony patches.
    /// Also handles desktop icon selection (shared OnSelect patch).
    /// </summary>
    public static class FileExplorerHandler
    {
        #region Registration

        /// <summary>
        /// Registers Harmony patches for file explorer accessibility.
        /// </summary>
        public static void Register(HarmonyLib.Harmony harmony)
        {
            try
            {
                harmony.Patch(AccessTools.Method(typeof(VentanaFinder), "Update"),
                    prefix: new HarmonyMethod(typeof(FileExplorerHandler), nameof(AllowFinderInput)));
                harmony.Patch(AccessTools.Method(typeof(IconoPapelera), nameof(IconoPapelera.OnClickFichero)),
                    prefix: new HarmonyMethod(typeof(FileExplorerHandler), nameof(BeforeTrashClick)));

                var refreshMethod = AccessTools.Method(typeof(VentanaFinder), "RefrescarContenido",
                    new Type[] { typeof(FileSystem.Carpeta), typeof(bool) });
                if (refreshMethod != null)
                {
                    harmony.Patch(refreshMethod,
                        prefix: new HarmonyMethod(typeof(FileExplorerHandler), nameof(BeforeRefresh)),
                        postfix: new HarmonyMethod(typeof(FileExplorerHandler), nameof(AfterRefresh)));
                    MelonLogger.Msg("Patched VentanaFinder.RefrescarContenido");
                }
                else
                {
                    MelonLogger.Warning("VentanaFinder.RefrescarContenido not found");
                }

                // Patch UpdateWindow — announces path + item count when folder loads
                var updateWindowMethod = AccessTools.Method(typeof(VentanaFinder), "UpdateWindow",
                    new Type[] { typeof(FileSystem.Carpeta), typeof(string), typeof(bool) });
                if (updateWindowMethod != null)
                {
                    harmony.Patch(updateWindowMethod,
                        postfix: new HarmonyMethod(typeof(FileExplorerHandler), nameof(UpdateWindow_Postfix)));
                    MelonLogger.Msg("Patched VentanaFinder.UpdateWindow");
                }

                // Patch IconoVentana.OnSelect — announces selected icon
                var onSelectMethod = AccessTools.Method(typeof(IconoVentana), "OnSelect",
                    new Type[] { typeof(BaseEventData) });
                if (onSelectMethod != null)
                {
                    harmony.Patch(onSelectMethod,
                        postfix: new HarmonyMethod(typeof(FileExplorerHandler), nameof(OnSelect_Postfix)));
                    MelonLogger.Msg("Patched IconoVentana.OnSelect");
                }

                // Patch PulsadoUp — announce "Up to parent"
                var pulsadoUpMethod = AccessTools.Method(typeof(VentanaFinder), "PulsadoUp");
                if (pulsadoUpMethod != null)
                {
                    harmony.Patch(pulsadoUpMethod,
                        postfix: new HarmonyMethod(typeof(FileExplorerHandler), nameof(PulsadoUp_Postfix)));
                    MelonLogger.Msg("Patched VentanaFinder.PulsadoUp");
                }

                // Patch PulsadoBack — announce "Back"
                var pulsadoBackMethod = AccessTools.Method(typeof(VentanaFinder), "PulsadoBack");
                if (pulsadoBackMethod != null)
                {
                    harmony.Patch(pulsadoBackMethod,
                        postfix: new HarmonyMethod(typeof(FileExplorerHandler), nameof(PulsadoBack_Postfix)));
                    MelonLogger.Msg("Patched VentanaFinder.PulsadoBack");
                }

                // Patch PulsadoForward — announce "Forward"
                var pulsadoForwardMethod = AccessTools.Method(typeof(VentanaFinder), "PulsadoForward");
                if (pulsadoForwardMethod != null)
                {
                    harmony.Patch(pulsadoForwardMethod,
                        postfix: new HarmonyMethod(typeof(FileExplorerHandler), nameof(PulsadoForward_Postfix)));
                    MelonLogger.Msg("Patched VentanaFinder.PulsadoForward");
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"FileExplorerHandler.Register failed: {ex.Message}");
            }
        }

        #endregion

        #region Patch Callbacks

        /// <summary>
        /// Announces path and item count when a folder is loaded.
        /// Skips DesktopFinder (handled by DesktopHandler).
        /// </summary>
        private static void UpdateWindow_Postfix(VentanaFinder __instance)
        {
            try
            {
                if (__instance is DesktopFinder) return;

                string path = __instance.barraDir != null ? __instance.barraDir.text : "";
                int count = GetIcons(__instance).Count;

                string announcement;
                if (count > 0)
                {
                    announcement = Loc.Get("explorer_path", path, count);
                }
                else
                {
                    announcement = Loc.Get("explorer_empty", path);
                }

                // A copy also refreshes the window it came from. Say which computer changed.
                string computer = __instance.IsFocused() ? null : DesktopHandler.Computer(__instance);
                if (computer != null) announcement = computer + ". " + announcement;

                DebugLogger.Log(LogCategory.Handler, "FileExplorer", $"UpdateWindow: {path}, {count} items");
                // Queue instead of interrupt — PulsadoUp/Back/Forward postfixes
                // may have just announced "Up to parent" etc.
                ScreenReader.SayQueued(announcement);
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "FileExplorer", $"UpdateWindow_Postfix error: {ex.Message}");
            }
        }

        /// <summary>
        /// Announces selected icon name, type, and position.
        /// Works for both file explorer and desktop icons.
        /// </summary>
        private static void OnSelect_Postfix(IconoVentana __instance)
        {
            try
            {
                if (DesktopHandler.Switching || Main.MenuActive) return;
                var finder = __instance.GetVentanaFinder();
                if (finder == null) return;
                var icons = GetIcons(finder);
                int index = icons.IndexOf(__instance);
                if (index >= 0) ScreenReader.Say(Describe(icons[index], index, icons.Count));
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "FileExplorer", $"OnSelect_Postfix error: {ex.Message}");
            }
        }

        private static void PulsadoUp_Postfix(VentanaFinder __instance)
        {
            try
            {
                if (__instance is DesktopFinder) return;
                var button = __instance.upButton;
                ScreenReader.Say(Loc.Get(button != null && button.IsInteractable() ? "explorer_up" : "explorer_boundary"));
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "FileExplorer", $"PulsadoUp_Postfix error: {ex.Message}");
            }
        }

        private static void PulsadoBack_Postfix(VentanaFinder __instance)
        {
            try
            {
                if (__instance is DesktopFinder) return;
                var button = __instance.backButton;
                ScreenReader.Say(Loc.Get(button != null && button.IsInteractable() ? "explorer_back" : "explorer_boundary"));
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "FileExplorer", $"PulsadoBack_Postfix error: {ex.Message}");
            }
        }

        private static void PulsadoForward_Postfix(VentanaFinder __instance)
        {
            try
            {
                if (__instance is DesktopFinder) return;
                var button = __instance.forwardButton;
                ScreenReader.Say(Loc.Get(button != null && button.IsInteractable() ? "explorer_forward" : "explorer_boundary"));
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "FileExplorer", $"PulsadoForward_Postfix error: {ex.Message}");
            }
        }

        #endregion

        // A window without focus has arrow navigation turned off on its icons. If its folder is
        // redrawn in that state, the game rebuilds its list of icons to turn back on and leaves
        // those out. The arrows then stay dead. Creating a file in the home folder is enough,
        // because that also redraws the desktop. Turn the icons on while the list is rebuilt.
        private static void BeforeRefresh(VentanaFinder __instance, Dictionary<Selectable, Navigation.Mode> ___selectablesFocus,
            out bool __state)
        {
            __state = false;
            foreach (var icon in ___selectablesFocus.Keys)
                if (icon != null && icon.navigation.mode == Navigation.Mode.None) __state = true;
            if (__state) __instance.OnEnableSelectables();
        }

        private static void AfterRefresh(VentanaFinder __instance, bool __state)
        {
            if (__state && !(__instance is DesktopFinder && DesktopHandler.HasDesktopFocus)) __instance.UnFocus();
        }

        private static bool AllowFinderInput(VentanaFinder __instance)
        {
            if (Main.MenuActive || DesktopHandler.SwitcherOpen) return false;
            if (DialogHandler.IsOpen) return __instance == DialogHandler.FileDialog;
            if (Main.OwnsInput) return false;
            if (DesktopHandler.HasDesktopFocus && !(__instance is DesktopFinder)) return false;
            // DesktopFinder inherits directory navigation, but has no path or history buttons.
            return !(__instance is DesktopFinder && Main.AltHeld);
        }

        private static void BeforeTrashClick(IconoPapelera __instance, ref float ___lastTimeClick)
        {
            // The desktop Trash overrides the normal icon action with a mouse
            // double-click check. A keyboard Submit should open it in one press.
            if (Main.EnterPressed && DesktopHandler.HasDesktopFocus &&
                DesktopFinder.Singleton.GetIconSelected() == __instance)
                ___lastTimeClick = Time.time;
        }

        /// <summary>Reads or navigates the active finder without replacing native arrow navigation.</summary>
        public static bool Update()
        {
            if (Main.ControlHeld || Main.AltHeld || Main.ShiftHeld) return false;
            bool read = Input.GetKeyDown(KeyCode.F2);
            bool list = Input.GetKeyDown(KeyCode.F5);
            bool first = Input.GetKeyDown(KeyCode.Home);
            bool last = Input.GetKeyDown(KeyCode.End);
            int direction = Input.GetKeyDown(KeyCode.PageDown) ? 1 : Input.GetKeyDown(KeyCode.PageUp) ? -1 : 0;
            if (!read && !list && !first && !last && direction == 0) return false;

            var finder = GetFocusedFinder();
            if (finder == null) return false;
            if (read) AnnounceCurrentState(finder);
            else if (list) ListContents(finder);
            else
            {
                if (Main.EditingText) return false;
                MoveSelection(finder, direction, first, last);
            }
            return true;
        }

        internal static VentanaFinder GetFocusedFinder()
        {
            if (DialogHandler.IsOpen) return DialogHandler.FileDialog;
            if (DesktopHandler.HasDesktopFocus) return DesktopFinder.Singleton;

            var bar = UI.Dialogs.uDialog_TaskBar.Singleton;
            if (bar == null) return null;
            foreach (var task in bar.Tasks)
            {
                if (task == null || !task.isVisible || !task.gameObject.activeInHierarchy || !DesktopHandler.IsFocused(task)) continue;
                return task.GetComponentInChildren<VentanaFinder>();
            }
            return null;
        }

        // Use the finder's order, even when desktop icons have been dragged out of the grid.
        // File pickers may also display disabled entries of the wrong type.
        private static List<IconoVentana> GetIcons(VentanaFinder finder)
        {
            var icons = new List<IconoVentana>();
            var items = finder.GetObjetosActuales();
            if (items == null) return icons;
            foreach (var item in items)
            {
                if (item == null || !item.activeInHierarchy) continue;
                var button = item.GetComponent<Button>();
                if (button == null || !button.isActiveAndEnabled || !button.IsInteractable()) continue;
                var icon = item.GetComponent<IconoVentana>();
                if (icon != null) icons.Add(icon);
            }
            // Trash is a separate, permanent desktop button. It is never in
            // the list of files received when the desktop folder refreshes.
            if (finder is DesktopFinder desktop && desktop.trashIcon != null && !icons.Contains(desktop.trashIcon))
            {
                var button = desktop.trashIcon.GetComponent<Button>();
                if (button != null && button.isActiveAndEnabled && button.IsInteractable())
                    icons.Add(desktop.trashIcon);
            }
            return icons;
        }

        private static string Describe(IconoVentana icon, int index, int count)
        {
            if (icon is IconoPapelera) return Loc.Get("desktop_trash", index + 1, count);
            var type = icon.GetTipoOpenFile();
            string key = type == FileSystem.TipoOpenFile.Folder ? "explorer_folder" :
                type == FileSystem.TipoOpenFile.Binary ? "explorer_program" : "explorer_file";
            return Loc.Get(key, icon.GetNombre(), index + 1, count);
        }

        private static void MoveSelection(VentanaFinder finder, int direction, bool first, bool last)
        {
            var icons = GetIcons(finder);
            if (icons.Count == 0)
            {
                ScreenReader.Say(Loc.Get("explorer_no_items"));
                return;
            }

            int index = icons.IndexOf(finder.GetIconSelected());
            int target = first ? 0 : last ? icons.Count - 1 :
                index < 0 ? (direction > 0 ? 0 : icons.Count - 1) : Mathf.Clamp(index + direction, 0, icons.Count - 1);
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == icons[target].gameObject)
                ScreenReader.Say(Describe(icons[target], target, icons.Count));
            else
                icons[target].GetComponent<Button>().Select();
        }

        internal static void RestoreSelection(VentanaFinder finder)
        {
            var icons = GetIcons(finder);
            if (icons.Count == 0)
            {
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
                return;
            }
            int index = icons.IndexOf(finder.GetIconSelected());
            icons[Math.Max(index, 0)].GetComponent<Button>().Select();
        }

        internal static void AnnounceCurrentState(VentanaFinder finder, bool queued = false)
        {
            var icons = GetIcons(finder);
            int index = icons.IndexOf(finder.GetIconSelected());
            string path = finder.barraDir != null ? finder.barraDir.text : "";
            string state = finder is DesktopFinder ? Loc.Get("desktop_focus", icons.Count) :
                Loc.Get("explorer_path", path, icons.Count);

            string computer = finder is DesktopFinder ? null : DesktopHandler.Computer(finder);
            if (computer != null) state = computer + ". " + state;

            if (index >= 0) state += ". " + Describe(icons[index], index, icons.Count);
            if (finder is DialogoFinder dialog && DialogHandler.CanName(dialog))
                state += ". " + PanelControls.Field(dialog.nombreArchivo, Loc.Get("dialog_file_name"));
            ScreenReader.Say(state, !queued);
        }

        private static void ListContents(VentanaFinder finder)
        {
            var icons = GetIcons(finder);
            if (icons.Count == 0)
            {
                ScreenReader.Say(Loc.Get("explorer_no_items"));
                return;
            }
            var names = new List<string>(icons.Count);
            foreach (var icon in icons)
            {
                if (icon is IconoPapelera)
                {
                    names.Add(Loc.Get("trash_name"));
                    continue;
                }
                string name = icon.GetNombre();
                names.Add(icon.GetTipoOpenFile() == FileSystem.TipoOpenFile.Folder
                    ? Loc.Get("explorer_folder_name", name) : name);
            }
            ScreenReader.Say(string.Join(", ", names));
        }
    }
}
