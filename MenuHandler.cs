using System;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace GreyHaccess
{
    /// <summary>
    /// Handles main menu accessibility: keyboard navigation for BiosMenu buttons,
    /// game mode selection, and connection status announcements.
    ///
    /// Menu flow:
    /// 1. Main menu: Play Game / Graphics / Language / Audio / Credits / Exit
    /// 2. Game mode: Online / Single Player (after selecting Play Game)
    /// 3. Start confirmation: Enter to start, toggles for wipe options, Escape to go back
    /// </summary>
    public partial class MenuHandler
    {
        #region Fields

        private enum MenuState
        {
            MainMenu,
            GameModeSelection,
            Options,
            StartConfirmation
        }

        private static BiosMenu _biosMenu;
        private static int _selectedIndex = 0;
        private static MenuState _state = MenuState.MainMenu;
        private static int _gameModeIndex = 0; // 0 = Online, 1 = Single Player
        private static string _lastConnectionText = "";

        // Fallback menu option names
        private static readonly string[] _menuOptionNames = new string[]
        {
            "Play Game",
            "Graphics",
            "Language",
            "Audio",
            "Credits",
            "Exit"
        };

        #endregion

        #region Registration

        /// <summary>
        /// Registers Harmony patches for menu system.
        /// </summary>
        public static void Register(HarmonyLib.Harmony harmony)
        {
            try
            {
                var startMethod = AccessTools.Method(typeof(BiosMenu), "Start");
                if (startMethod != null)
                {
                    harmony.Patch(startMethod,
                        postfix: new HarmonyMethod(typeof(MenuHandler), nameof(BiosMenuStart_Postfix)));
                    MelonLogger.Msg("Patched BiosMenu.Start");
                }

                var selectMethod = AccessTools.Method(typeof(BiosMenu), "SelectOption",
                    new Type[] { typeof(BiosMenu.MenuOptions) });
                if (selectMethod != null)
                {
                    harmony.Patch(selectMethod,
                        postfix: new HarmonyMethod(typeof(MenuHandler), nameof(SelectOption_Postfix)));
                    MelonLogger.Msg("Patched BiosMenu.SelectOption");
                }

            }
            catch (Exception ex)
            {
                MelonLogger.Error($"MenuHandler.Register failed: {ex.Message}");
            }
        }

        #endregion

        #region Patch Callbacks

        private static void BiosMenuStart_Postfix(BiosMenu __instance)
        {
            _biosMenu = __instance;
            _versionPending = _warningVisible = _continueSelected = false;
            _resetConfirmation = null;
            _startChoice = 0;
            _selectedIndex = 0;
            _state = MenuState.MainMenu;
            _lastConnectionText = "";

            ScreenReader.Say(Loc.Get("menu_main", GetButtonLabel(__instance, 0)));
        }

        private static void SelectOption_Postfix(BiosMenu __instance, BiosMenu.MenuOptions option)
        {
            if (__instance != _biosMenu) return;
            _state = MenuState.MainMenu;
            _resetConfirmation = null;
            int index = (int)option;
            if (index >= 0 && index < _menuOptionNames.Length)
            {
                _selectedIndex = index;
                string label = GetButtonLabel(__instance, index);
                DebugLogger.Log(LogCategory.Handler, "Menu", $"Selected: {label}");
                ScreenReader.Say(label);
            }
        }

        #endregion

        #region Update

        /// <summary>
        /// Called from Main.OnUpdate(). Handles keyboard input for menu navigation.
        /// </summary>
        public static void Update()
        {
            if (!IsMenuActive) return;

            CheckConnectionStatus();
            var panels = _biosMenu.panelsOptions;
            if (panels != null && panels.Length > 6 && panels[6] != null && panels[6].activeInHierarchy)
            {
                if (Input.GetKeyDown(KeyCode.Escape) && _biosMenu.objBackButtonConn != null &&
                    _biosMenu.objBackButtonConn.activeInHierarchy)
                {
                    _biosMenu.OnBackErrorWindow();
                    _lastConnectionText = "";
                    ScreenReader.Say(Loc.Get("menu_start_confirm"));
                }
                else if (Input.GetKeyDown(KeyCode.F2)) ScreenReader.Say(_biosMenu.connect_text?.text);
                return;
            }
            if (panels != null && panels.Length > 7 && panels[7] != null && panels[7].activeInHierarchy)
            {
                VersionWarning(panels[7]);
                return;
            }
            _warningVisible = false;
            // Starting a local game sends this canvas behind the loading screen.
            if (_biosMenu.canvas != null && _biosMenu.canvas.sortingOrder < 0) return;
            if (_state == MenuState.Options)
            {
                if (HandlesKey) UpdateOptions(false);
                return;
            }
            if (_state == MenuState.StartConfirmation)
            {
                if (HandlesKey) UpdateStartConfirmation();
                return;
            }
            if (Input.GetKeyDown(KeyCode.F2))
            {
                string mode = Loc.Get(_gameModeIndex == 0 ? "menu_online" : "menu_singleplayer");
                ScreenReader.Say(_state == MenuState.MainMenu ? Loc.Get("menu_main", GetButtonLabel(_biosMenu, _selectedIndex))
                    : _state == MenuState.GameModeSelection ? Loc.Get("menu_gamemode", mode)
                    : mode + ". " + Loc.Get("menu_start_confirm"));
                return;
            }

            switch (_state)
            {
                case MenuState.MainMenu:
                    UpdateMainMenu();
                    break;
                case MenuState.GameModeSelection:
                    UpdateGameModeSelection();
                    break;
            }
        }

        private static void UpdateMainMenu()
        {
            if (_biosMenu.btnOptions == null) return;

            int maxIndex = 5; // PlayGame through Exit

            if (Input.GetKeyDown(KeyCode.UpArrow))
            {
                int newIndex = _selectedIndex - 1;
                if (newIndex < 0) newIndex = maxIndex;
                _biosMenu.OnOptionSelected(newIndex);
            }
            else if (Input.GetKeyDown(KeyCode.DownArrow))
            {
                int newIndex = _selectedIndex + 1;
                if (newIndex > maxIndex) newIndex = 0;
                _biosMenu.OnOptionSelected(newIndex);
            }
            else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                ActivateCurrentOption();
            }
        }

        private static void UpdateGameModeSelection()
        {
            if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow))
            {
                _gameModeIndex = _gameModeIndex == 0 ? 1 : 0;
                string label = _gameModeIndex == 0
                    ? Loc.Get("menu_online")
                    : Loc.Get("menu_singleplayer");
                ScreenReader.Say(label);
            }
            else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                // Select the game mode — this triggers an animation revealing
                // the start button and wipe options
                if (_gameModeIndex == 0)
                {
                    _biosMenu.OnSelectOnlineMode();
                }
                else
                {
                    _biosMenu.OnSelectSinglePlayer();
                }
                _state = MenuState.StartConfirmation;
                _startChoice = 0;
                _resetConfirmation = null;
                ScreenReader.Say(Loc.Get("menu_start_confirm"));
            }
            else if (Input.GetKeyDown(KeyCode.Escape))
            {
                _state = MenuState.MainMenu;
                _biosMenu.OnBackOnlineMode();
                ScreenReader.Say(Loc.Get("menu_main", GetButtonLabel(_biosMenu, _selectedIndex)));
            }
        }

        private static void ActivateCurrentOption()
        {
            if (_selectedIndex == (int)BiosMenu.MenuOptions.PlayGame)
            {
                _state = MenuState.GameModeSelection;
                _gameModeIndex = 0;
                ScreenReader.Say(Loc.Get("menu_gamemode", Loc.Get("menu_online")));
            }
            else
            {
                _state = MenuState.Options;
                UpdateOptions(true);
            }
        }

        private static void CheckConnectionStatus()
        {
            if (_biosMenu == null || _biosMenu.connect_text == null ||
                !_biosMenu.connect_text.gameObject.activeInHierarchy) return;

            string currentText = _biosMenu.connect_text.text;
            if (!string.IsNullOrEmpty(currentText) && currentText != _lastConnectionText)
            {
                string trimmed = currentText.TrimEnd('.');
                string lastTrimmed = _lastConnectionText.TrimEnd('.');
                if (trimmed != lastTrimmed)
                {
                    ScreenReader.Say(currentText);
                }
                _lastConnectionText = currentText;
            }
        }

        private static string GetButtonLabel(BiosMenu menu, int index)
        {
            if (menu.btnOptions == null || index < 0 || index >= menu.btnOptions.Length)
                return index < _menuOptionNames.Length ? _menuOptionNames[index] : "Unknown";

            var textComponent = menu.btnOptions[index].GetComponentInChildren<TMP_Text>();
            if (textComponent != null && !string.IsNullOrEmpty(textComponent.text))
                return textComponent.text;

            return index < _menuOptionNames.Length ? _menuOptionNames[index] : "Unknown";
        }

        /// <summary>
        /// Returns true if the BiosMenu is currently active.
        /// </summary>
        public static bool IsMenuActive => _biosMenu != null && _biosMenu.isActiveAndEnabled;
        internal static bool HandlesKey => IsMenuActive && !Main.AltHeld && !Main.ControlHeld && WindowControls.HasKey;

        #endregion
    }
}
