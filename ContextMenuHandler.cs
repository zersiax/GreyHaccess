using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace GreyHaccess
{
    /// <summary>
    /// Handles accessibility for context menus (right-click menus).
    /// Patches ContextualMenu.OpenMenu/ClearOptions for announcements,
    /// provides keyboard navigation (Up/Down/Enter/Escape),
    /// and F9 trigger from file explorer.
    /// </summary>
    public static class ContextMenuHandler
    {
        #region Fields

        private static bool _isMenuOpen;
        private static int _optionIndex = -1;
        private static ContextualMenu _activeMenu;
        private static List<GameObject> _activeOptions;
        private static bool _activating;
        private static VentanaFinder _background;
        private static IconoPapelera _trash;
        private static FieldInfo _optionId;

        /// <summary>Cached reflection field for ContextualMenu.listaOpciones (protected List&lt;GameObject&gt;).</summary>
        private static FieldInfo _listaOpcionesField;

        /// <summary>Cached reflection field for InteractableContextual.contextualMenu (protected).</summary>
        private static FieldInfo _contextualMenuField;

        #endregion

        #region Registration

        /// <summary>
        /// Registers Harmony patches for context menu accessibility.
        /// </summary>
        public static void Register(HarmonyLib.Harmony harmony)
        {
            try
            {
                // Cache reflection fields
                _optionId = AccessTools.Field(typeof(OpcionContextual), "opcionMenu");
                _listaOpcionesField = AccessTools.Field(typeof(ContextualMenu), "listaOpciones");
                _contextualMenuField = AccessTools.Field(typeof(InteractableContextual), "contextualMenu");
                // Patch ContextualMenu.OpenMenu — announce menu opened
                var openMenuMethod = AccessTools.Method(typeof(ContextualMenu), "OpenMenu",
                    new Type[] { typeof(List<OpcionContextual.Opciones>), typeof(Vector3), typeof(Vector2) });
                if (openMenuMethod != null)
                {
                    harmony.Patch(openMenuMethod,
                        postfix: new HarmonyMethod(typeof(ContextMenuHandler), nameof(OpenMenu_Postfix)));
                    MelonLogger.Msg("Patched ContextualMenu.OpenMenu");
                }

                // Patch ContextualMenu.ClearOptions — announce menu closed
                var clearOptionsMethod = AccessTools.Method(typeof(ContextualMenu), "ClearOptions");
                if (clearOptionsMethod != null)
                {
                    harmony.Patch(clearOptionsMethod,
                        postfix: new HarmonyMethod(typeof(ContextMenuHandler), nameof(ClearOptions_Postfix)));
                    MelonLogger.Msg("Patched ContextualMenu.ClearOptions");
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"ContextMenuHandler.Register failed: {ex.Message}");
            }
        }

        #endregion

        #region Patch Callbacks

        /// <summary>
        /// Announces context menu opened with option count and first option names.
        /// </summary>
        private static void OpenMenu_Postfix(ContextualMenu __instance)
        {
            try
            {
                var options = _listaOpcionesField?.GetValue(__instance) as List<GameObject>;
                if (options == null || options.Count == 0) return;

                _activeMenu = __instance;
                _activeOptions = options;
                _optionIndex = 0;
                _isMenuOpen = true;

                _activating = false;
                _background = null;
                _trash = null;
                AnnounceOption(0, options.Count, true);
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "ContextMenu", $"OpenMenu_Postfix error: {ex.Message}");
            }
        }

        /// <summary>
        /// Announces context menu closed.
        /// </summary>
        private static void ClearOptions_Postfix(ContextualMenu __instance)
        {
            try
            {
                // Only announce if this was our tracked menu
                if (!_isMenuOpen) return;
                if (__instance != _activeMenu) return;

                _isMenuOpen = false;
                _activeMenu = null;
                _activeOptions = null;
                _optionIndex = -1;

                DebugLogger.Log(LogCategory.Handler, "ContextMenu", "Closed");
                // The native action closes the menu after a delay. A "closed"
                // announcement then would interrupt a new window or prompt.
                if (!_activating) ScreenReader.Say(Loc.Get("context_menu_closed"));
                _background = null;
                _trash = null;
                _activating = false;
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "ContextMenu", $"ClearOptions_Postfix error: {ex.Message}");
            }
        }

        #endregion

        #region Update

        /// <summary>
        /// Whether a context menu is currently open and being navigated.
        /// Other handlers should check this to avoid processing keys.
        /// </summary>
        public static bool IsMenuOpen => _isMenuOpen && _activeMenu != null &&
            _activeMenu.isActiveAndEnabled && _activeOptions != null && _activeOptions.Count > 0;

        /// <summary>
        /// Called from Main.OnUpdate(). Handles context menu keyboard navigation
        /// and F9 trigger for file explorer.
        /// </summary>
        public static void Update()
        {
            // Handle open context menu navigation
            if (IsMenuOpen)
            {
                UpdateMenuNavigation();
                return;
            }

            // F9: open context menu on selected item in file explorer
            if (Input.GetKeyDown(KeyCode.F9) && !Main.EditingText)
            {
                TriggerContextMenu();
            }
        }

        #endregion

        #region Menu Navigation

        /// <summary>
        /// Handles keyboard navigation within an open context menu.
        /// </summary>
        private static void UpdateMenuNavigation()
        {
            if (_activeOptions == null || _activeOptions.Count == 0)
            {
                _isMenuOpen = false;
                return;
            }

            if (_activating) return;

            // Escape: close menu
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                DebugLogger.LogInput("Escape", "Close context menu");
                CloseMenu();
                return;
            }

            int count = _activeOptions.Count;
            if (Input.GetKeyDown(KeyCode.F2))
            {
                AnnounceOption(_optionIndex, count);
                return;
            }

            if (Input.GetKeyDown(KeyCode.Home))
            {
                _optionIndex = 0;
                AnnounceOption(_optionIndex, count);
            }
            else if (Input.GetKeyDown(KeyCode.End))
            {
                _optionIndex = count - 1;
                AnnounceOption(_optionIndex, count);
            }
            else if (Input.GetKeyDown(KeyCode.UpArrow))
            {
                _optionIndex = Math.Max(0, _optionIndex - 1);
                AnnounceOption(_optionIndex, count);
            }

            // Down: next option
            if (Input.GetKeyDown(KeyCode.DownArrow))
            {
                _optionIndex = Math.Min(count - 1, _optionIndex + 1);
                AnnounceOption(_optionIndex, count);
            }

            // Enter: activate selected option
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                ActivateOption(_optionIndex);
            }
        }

        /// <summary>
        /// Announces the current option name and position.
        /// </summary>
        private static void AnnounceOption(int index, int count, bool opening = false)
        {
            if (index < 0 || index >= count) return;

            string name = GetOptionName(_activeOptions[index]);
            if (!IsEnabled(_activeOptions[index])) name = Loc.Get("context_disabled", name);
            string announcement = Loc.Get("context_menu_option", name, index + 1, count);

            DebugLogger.Log(LogCategory.Handler, "ContextMenu", $"Option {index + 1}/{count}: {name}");
            ScreenReader.Say(opening ? Loc.Get("context_menu_opened", count) + ". " + announcement : announcement);
        }

        /// <summary>
        /// Activates the option at the given index by calling OptionSelected().
        /// </summary>
        private static void ActivateOption(int index)
        {
            if (_activeOptions == null || index < 0 || index >= _activeOptions.Count) return;

            try
            {
                if (!IsEnabled(_activeOptions[index]))
                {
                    AnnounceOption(index, _activeOptions.Count);
                    return;
                }
                var opcion = _activeOptions[index].GetComponent<OpcionContextual>();
                if (opcion != null)
                {
                    string name = GetOptionName(_activeOptions[index]);
                    DebugLogger.LogInput("Enter", $"Activate context option: {name}");
                    ScreenReader.Say(Loc.Get("context_menu_activated", name));
                    _activating = true;
                    // The generic Open action expects a file. Trash has its own handler.
                    if (_trash != null && _optionId?.GetValue(opcion) is OpcionContextual.Opciones.Open)
                    {
                        var trash = _trash;
                        CloseMenu();
                        trash.OnClickFichero();
                        return;
                    }

                    // Background Properties must target the folder, even if an
                    // icon was selected when the keyboard opened this menu.
                    var background = _background;
                    var selected = background != null ? background.GetIconSelected() : null;
                    if (background != null) background.SelectIcon(null);
                    try { opcion.OptionSelected(); }
                    finally
                    {
                        if (background != null && selected != null && background.GetIconSelected() == null)
                            background.SelectIcon(selected);
                    }
                }
            }
            catch (Exception ex)
            {
                _activating = false;
                DebugLogger.Log(LogCategory.Handler, "ContextMenu", $"ActivateOption error: {ex.Message}");
            }
        }

        /// <summary>
        /// Closes the active context menu.
        /// </summary>
        private static void CloseMenu()
        {
            try
            {
                if (ControlContextualMenus.Singleton != null)
                {
                    ControlContextualMenus.Singleton.ClearMenus();
                }
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "ContextMenu", $"CloseMenu error: {ex.Message}");
                // Force-reset state if ClearMenus fails
                _isMenuOpen = false;
                _activeMenu = null;
                _activeOptions = null;
                _optionIndex = -1;
            }
        }

        #endregion

        #region F9 Context Menu Trigger

        // Use the background component from the focused finder only. A desktop
        // also contains taskbar menus, icon menus and other open windows.
        private static InteractableContextual Background(VentanaFinder finder)
        {
            foreach (var target in finder.GetComponentsInChildren<InteractableContextual>())
            {
                if (target.GetType() == typeof(InteractableContextual) && target.isActiveAndEnabled &&
                    target.GetComponentInParent<Ventana>() == finder)
                    return target;
            }
            return null;
        }

        private static void TriggerContextMenu()
        {
            try
            {
                var window = DesktopHandler.FocusedWindow();
                if (ScanLanHandler.Supports(window))
                {
                    ScanLanHandler.OpenMenu((ScanLanUI)window);
                    return;
                }
                var finder = FileExplorerHandler.GetFocusedFinder();
                var icon = finder != null ? finder.GetIconSelected() : null;
                bool background = Main.ShiftHeld || icon == null;
                InteractableContextual target = null;
                if (finder != null)
                {
                    if (background) target = Background(finder);
                    else if (IsEnabled(icon.gameObject) && icon.GetVentanaFinder() == finder) target = icon;
                }

                var menu = target != null ? _contextualMenuField?.GetValue(target) as ContextualMenu : null;
                if (menu == null || target.options == null || target.options.Count == 0)
                {
                    ScreenReader.Say(Loc.Get("context_menu_no_target"));
                    return;
                }

                if (ControlContextualMenus.Singleton != null) ControlContextualMenus.Singleton.ClearMenus();
                menu.SetVentana(finder);
                menu.OpenMenu(target.options, target.transform.position);
                _background = background ? finder : null;
                _trash = target as IconoPapelera;
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "ContextMenu", $"TriggerContextMenu error: {ex.Message}");
                ScreenReader.Say(Loc.Get("context_menu_no_target"));
            }
        }

        #endregion

        #region Helpers

        /// <summary>
        /// Gets the display name of a context menu option from its TMP_Text child.
        /// </summary>
        private static string GetOptionName(GameObject optionGO)
        {
            if (optionGO == null) return "";
            var text = optionGO.GetComponentInChildren<TMP_Text>();
            return text?.text ?? "";
        }

        private static bool IsEnabled(GameObject item)
        {
            if (item == null || !item.activeInHierarchy) return false;
            var button = item.GetComponent<Button>();
            return button != null && button.isActiveAndEnabled && button.IsInteractable();
        }

        #endregion
    }
}
