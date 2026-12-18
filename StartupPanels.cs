using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GreyHaccess
{
    public partial class MenuHandler
    {
        private static bool _versionPending, _warningVisible, _continueSelected;
        private static int _startChoice;
        private static string _resetConfirmation;

        internal static string HelpKey => _warningVisible ? "help_version" :
            _state == MenuState.Options ? "help_startup" :
            _state == MenuState.StartConfirmation ? "help_start_choices" : "help_menu";

        private static string OptionName(Selectable item, GameResolution display)
        {
            if (item is Slider slider)
            {
                var audio = slider.GetComponentInParent<GameAudio>();
                return Loc.Get(audio != null && slider == audio.musicVolumeSlider ? "settings_music" : "settings_effects",
                    Mathf.RoundToInt(slider.normalizedValue * 100f));
            }
            if (item is Toggle toggle)
            {
                string key = null;
                if (display != null) key = toggle == display.checkBoxFullScreen ? "startup_full" : "startup_vsync";
                else if (item == _biosMenu.enableEditor) key = "startup_editor";
                else
                {
                    switch (item.transform.parent.parent.name)
                    {
                        case "MenuMusic": key = "startup_menu_music"; break;
                        case "BGMusic": key = "startup_bg_music"; break;
                        case "BGSfx": key = "startup_bg_effects"; break;
                        case "DesktopNotifications": key = "startup_notifications"; break;
                        case "IncomingMail": key = "startup_mail"; break;
                        case "PrivateMessages": key = "startup_messages"; break;
                    }
                }
                string label = key != null ? Loc.Get(key) : PanelControls.Words(item.transform.parent.name);
                return Loc.Get(toggle.isOn ? "settings_on" : "settings_off", label);
            }
            if (item is Button button)
            {
                if (display != null && WindowControls.Invokes(button, "NextFPS"))
                    return Loc.Get(button.name == "Prev" ? "startup_fps_prev" : "startup_fps_next",
                        WindowControls.Visible(display.maxFPS));
                var entry = button.GetComponentInParent<ResEntry>() ?? button.GetComponentInChildren<ResEntry>();
                if (entry != null)
                    return Loc.Get(entry.borderDefaultRes.activeInHierarchy ? "startup_res_current" : "startup_res",
                        WindowControls.Visible(entry.GetComponentInChildren<TMP_Text>()));
                if (WindowControls.Invokes(button, "OnExitGame")) return Loc.Get("startup_exit");
            }
            return PanelControls.Describe(item);
        }

        private static void BackToMenu()
        {
            EventSystem.current?.SetSelectedGameObject(null);
            _state = MenuState.MainMenu;
            ScreenReader.Say(Loc.Get("menu_main", GetButtonLabel(_biosMenu, _selectedIndex)));
        }

        private static void UpdateOptions(bool opening)
        {
            if (!opening && Input.GetKeyDown(KeyCode.Escape)) { BackToMenu(); return; }
            var panel = _biosMenu.panelsOptions[_selectedIndex];
            if (panel == null || !panel.activeInHierarchy) { BackToMenu(); return; }
            var display = panel.GetComponentInChildren<GameResolution>();
            var controls = PanelControls.Collect(panel.transform);
            // Several label buttons and their child toggle change the same setting.
            controls.RemoveAll(item => item is Button button && button.GetComponentInChildren<Toggle>() != null);
            if (controls.Count == 0)
            {
                var text = PanelControls.Text(panel.transform);
                ScreenReader.Say(text.Length == 0 ? Loc.Get("panel_none") : text);
                return;
            }
            string Label(Selectable item) => OptionName(item, display);
            int index = WindowControls.Selection(controls);
            if (Input.GetKeyDown(KeyCode.F5))
            {
                ScreenReader.Say(string.Join(". ", controls.ConvertAll(Label)));
                return;
            }
            if (opening || WindowControls.Step || Input.GetKeyDown(KeyCode.Tab))
            {
                index = opening ? 0 : WindowControls.Move(index, controls.Count);
                WindowControls.Select(controls[index]);
            }
            else if (index == -1)
            {
                ScreenReader.Say(Loc.Get("panel_intro", controls.Count));
                return;
            }
            else if (WindowControls.Activate && controls[index] is Button action)
            {
                action.onClick.Invoke();
                if (DialogHandler.IsOpen || !WindowControls.Available(action)) return;
            }
            else if (WindowControls.Activate && controls[index] is Toggle toggle)
                toggle.isOn = !toggle.isOn;
            else if (WindowControls.Horizontal != 0 && controls[index] is Slider volume)
                volume.normalizedValue += WindowControls.Horizontal * 0.05f;
            ScreenReader.Say(Loc.Get("dialog_control", Label(controls[index]), index + 1, controls.Count));
        }

        private static string ResetName(Toggle toggle) => Loc.Get(toggle == _biosMenu.wipeWorld ? "startup_world" : "startup_computer");

        private static void UpdateStartConfirmation()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (_resetConfirmation != null)
                {
                    _resetConfirmation = null;
                    ScreenReader.Say(Loc.Get("dialog_cancelled"));
                    return;
                }
                _biosMenu.OnBackOnlineMode();
                _state = MenuState.GameModeSelection;
                ScreenReader.Say(Loc.Get("menu_gamemode", Loc.Get(_gameModeIndex == 0 ? "menu_online" : "menu_singleplayer")));
                return;
            }
            var options = new List<Toggle> { null }; // Start is the default choice.
            if (WindowControls.Available(_biosMenu.wipeComputer)) options.Add(_biosMenu.wipeComputer);
            if (_gameModeIndex == 1 && WindowControls.Available(_biosMenu.wipeWorld)) options.Add(_biosMenu.wipeWorld);
            if (_startChoice >= options.Count) _startChoice = 0;
            if (Input.GetKeyDown(KeyCode.Tab) || WindowControls.Step)
            {
                _startChoice = WindowControls.Move(_startChoice, options.Count);
                _resetConfirmation = null;
            }
            var selected = options[_startChoice];
            if (selected != null)
            {
                // A reset must be opted into with Space. Enter never toggles a
                // destructive flag and never starts from a checkbox.
                if (Input.GetKeyDown(KeyCode.Space)) selected.isOn = !selected.isOn;
                string state = Loc.Get(selected.isOn ? "settings_on" : "settings_off", ResetName(selected));
                ScreenReader.Say(Loc.Get("startup_reset_hint", state));
                return;
            }
            var resets = new List<string>();
            if (_biosMenu.wipeComputer != null && _biosMenu.wipeComputer.isOn) resets.Add(ResetName(_biosMenu.wipeComputer));
            if (_gameModeIndex == 1 && _biosMenu.wipeWorld != null && _biosMenu.wipeWorld.isOn)
                resets.Add(ResetName(_biosMenu.wipeWorld));
            string pending = string.Join(". ", resets);
            if (!Main.EnterPressed)
            {
                string mode = Loc.Get(_gameModeIndex == 0 ? "menu_online" : "menu_singleplayer");
                ScreenReader.Say(mode + ". " + (pending.Length == 0 ? "" : pending + ". ") + Loc.Get("menu_start_confirm"));
                return;
            }
            if (pending.Length > 0 && _resetConfirmation != pending)
            {
                _resetConfirmation = pending;
                ScreenReader.Say(Loc.Get("startup_reset_confirm", pending));
                return;
            }
            _resetConfirmation = null;
            if (_versionPending)
            {
                var panel = _biosMenu.panelsOptions[(int)BiosMenu.MenuOptions.WipeMessage];
                panel.SetActive(true);
                VersionWarning(panel);
                return;
            }
            ScreenReader.Say(Loc.Get("menu_starting"));
            _biosMenu.OnStartGame();
        }

        // ShouldShowWipeMessage writes the database version when queried. Never call
        // it to inspect state. If the user goes back, redisplay the pending notice.
        private static void VersionWarning(GameObject panel)
        {
            bool opening = !_warningVisible;
            _warningVisible = _versionPending = true;
            var button = WindowControls.FindButton(panel.transform, "OnStartGame");
            if (opening)
            {
                _continueSelected = false;
                EventSystem.current?.SetSelectedGameObject(null);
            }
            if (!opening && Input.GetKeyDown(KeyCode.Escape))
            {
                panel.SetActive(false);
                _warningVisible = _continueSelected = false;
                EventSystem.current?.SetSelectedGameObject(null);
                _state = MenuState.StartConfirmation;
                _startChoice = 0;
                ScreenReader.Say(Loc.Get("menu_start_confirm"));
                return;
            }
            if (!opening && Input.GetKeyDown(KeyCode.Tab) && WindowControls.Available(button))
            {
                WindowControls.Select(button);
                _continueSelected = true;
                ScreenReader.Say(Loc.Get("startup_continue"));
                return;
            }
            if (!opening && Main.EnterPressed && _continueSelected && WindowControls.Available(button) &&
                EventSystem.current?.currentSelectedGameObject == button.gameObject)
            {
                _warningVisible = _versionPending = _continueSelected = false;
                button.onClick.Invoke();
                return;
            }
            if (opening || Main.EnterPressed || WindowControls.Read)
                ScreenReader.Say(Loc.Get("startup_version", PanelControls.Text(panel.transform)));
        }
    }
}
