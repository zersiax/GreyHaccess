using System.Collections.Generic;
using TMPro;
using UI.Dialogs;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GreyHaccess
{
    /// <summary>Keyboard access to Preferences and the desktop power prompts.</summary>
    internal static class SettingsHandler
    {
        private static TMP_Dropdown _preview;
        private static int _choice;

        internal static bool Supports(Ventana window) => window is SettingsWindow ||
            window is SettingsAudio || window is MouseSettings || window is StreamingMode ||
            window is TutorialSettings;

        private static bool HasKey => Main.EnterPressed || Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.Space) ||
                Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow) ||
                Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.RightArrow) ||
                Input.GetKeyDown(KeyCode.Home) || Input.GetKeyDown(KeyCode.End) ||
                Input.GetKeyDown(KeyCode.F2) || Input.GetKeyDown(KeyCode.F5) ||
                (_preview != null && Input.GetKeyDown(KeyCode.Escape));

        private static Ventana Target()
        {
            if (!HasKey || Main.ControlHeld || Main.AltHeld || Main.EditingText) return null;
            return DesktopHandler.FocusedWindow();
        }

        internal static bool HandlesNavigation => Supports(Target());

        internal static bool Update()
        {
            var window = Target();
            if (window is Propiedades info && (Input.GetKeyDown(KeyCode.F2) || Input.GetKeyDown(KeyCode.F5)))
            {
                ScreenReader.Say(Loc.Get("properties_info", info.nombreArchivo?.text, info.infoType?.text?.Trim(),
                    info.infoSize?.text?.Trim(), info.infoPath?.text, info.infoDate?.text));
                return true;
            }
            if (!Supports(window)) return false;
            Navigate(window);
            return true;
        }

        internal static void Power(Ventana window, bool opening)
        {
            if (opening || (Input.GetKeyDown(KeyCode.F2) && EventSystem.current?.currentSelectedGameObject == null))
            {
                ScreenReader.Say(Loc.Get(window is RebootUI ? "reboot_question" : "shutdown_question"));
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (window is RebootUI restart) restart.Cancel();
                else ((ShutdownUI)window).Cancel();
                ScreenReader.Say(Loc.Get("dialog_cancelled"));
                return;
            }
            if (HasKey && !Main.ControlHeld && !Main.AltHeld) Navigate(window);
        }

        private static List<Selectable> Controls(Ventana window)
        {
            var controls = new List<Selectable>();
            var dialog = window.GetComponentInParent<uDialog>();
            foreach (var item in window.GetComponentsInChildren<Selectable>())
            {
                if (!item.isActiveAndEnabled || !item.IsInteractable()) continue;
                if (item is Button button)
                {
                    // Ignore the dialog frame, preview buttons and blank placeholders.
                    if (button == dialog.GO_TitleCloseButton || button == dialog.GO_TitleMinimizeButton ||
                        button == dialog.GO_TitleMaximizeButton || button.onClick.GetPersistentEventCount() == 0 ||
                        button.onClick.GetPersistentTarget(0) != window) continue;
                }
                else if (!(item is Toggle) && !(item is Slider) && !(item is TMP_Dropdown)) continue;
                controls.Add(item);
            }
            return controls;
        }

        private static void Navigate(Ventana window)
        {
            var controls = Controls(window);
            if (controls.Count == 0)
            {
                ScreenReader.Say(Loc.Get("settings_empty"));
                return;
            }
            var selected = EventSystem.current?.currentSelectedGameObject;
            int index = controls.FindIndex(item => item.gameObject == selected);
            if (_preview != null && (index < 0 || _preview != controls[index])) _preview = null;
            if (Input.GetKeyDown(KeyCode.F5))
            {
                ScreenReader.Say(string.Join(", ", controls.ConvertAll(Label)));
                return;
            }

            bool tab = Input.GetKeyDown(KeyCode.Tab);
            bool back = tab ? Main.ShiftHeld : Input.GetKeyDown(KeyCode.UpArrow);
            bool first = Input.GetKeyDown(KeyCode.Home);
            bool last = Input.GetKeyDown(KeyCode.End);
            if (first || last || tab || back || Input.GetKeyDown(KeyCode.DownArrow))
            {
                _preview = null;
                if (first) index = 0;
                else if (last) index = controls.Count - 1;
                else if (index < 0) index = back ? controls.Count - 1 : 0;
                else index = (index + (back ? -1 : 1) + controls.Count) % controls.Count;
                controls[index].Select();
            }
            else if (index < 0)
            {
                // In particular, Enter must never default to Yes on a power prompt.
                ScreenReader.Say(Loc.Get("settings_choose", controls.Count));
                return;
            }
            else
            {
                var control = controls[index];
                bool enter = Main.EnterPressed || Input.GetKeyDown(KeyCode.Space);
                int step = Input.GetKeyDown(KeyCode.LeftArrow) ? -1 : Input.GetKeyDown(KeyCode.RightArrow) ? 1 : 0;
                if (enter && control is Button button)
                {
                    button.onClick.Invoke();
                    return;
                }
                if (enter && control is Toggle toggle) toggle.isOn = !toggle.isOn;
                else if (step != 0 && control is Slider slider)
                    slider.normalizedValue = Mathf.Clamp01(slider.normalizedValue + step * 0.05f);
                else if (control is TMP_Dropdown list && list.options.Count > 0)
                {
                    if (step != 0)
                    {
                        if (_preview != list) _choice = list.value;
                        _preview = list;
                        _choice = Mathf.Clamp(_choice + step, 0, list.options.Count - 1);
                    }
                    else if (enter && _preview == list)
                    {
                        _preview = null;
                        list.value = _choice;
                    }
                    else if (Input.GetKeyDown(KeyCode.Escape)) _preview = null;
                    else if (!enter && !Input.GetKeyDown(KeyCode.F2)) return;
                }
                else if (!enter && !Input.GetKeyDown(KeyCode.F2)) return;
            }
            ScreenReader.Say(Loc.Get("dialog_control", Label(controls[index]), index + 1, controls.Count));
        }

        private static string Label(Selectable item)
        {
            if (item is Slider slider)
            {
                var audio = slider.GetComponentInParent<GameAudio>();
                string key = audio != null && audio.musicVolumeSlider == slider ? "settings_music" : "settings_effects";
                return Loc.Get(key, Mathf.RoundToInt(slider.normalizedValue * 100f));
            }
            if (item is TMP_Dropdown list)
            {
                int index = list == _preview ? _choice : list.value;
                string option = index >= 0 && index < list.options.Count ? list.options[index].text : "";
                return Loc.Get(list == _preview ? "settings_preview" : "settings_step", option);
            }
            string label = item.GetComponentInChildren<TMP_Text>()?.text?.Trim();
            if (string.IsNullOrEmpty(label)) label = item.name;
            if (item is Toggle toggle) return Loc.Get(toggle.isOn ? "settings_on" : "settings_off", label);
            return label;
        }
    }
}
