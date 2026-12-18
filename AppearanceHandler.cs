using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GreyHaccess
{
    internal static class AppearanceHandler
    {
        private static readonly string[] Hues = {
            "color_red", "color_orange", "color_yellow", "color_lime", "color_green", "color_teal",
            "color_cyan", "color_azure", "color_blue", "color_violet", "color_magenta", "color_rose"
        };

        // Give a broad hue and the exact RGBA code, including transparency.
        private static string Swatch(Image image)
        {
            if (image == null) return "";
            Color color = image.color;
            Color.RGBToHSV(color, out float hue, out float saturation, out float brightness);
            string key = brightness < .04f ? "color_black" : saturation < .09f ?
                (brightness > .95f ? "color_white" : "color_gray") : Hues[Mathf.RoundToInt(hue * Hues.Length) % Hues.Length];
            return Loc.Get("color_code", Loc.Get(key), ColorUtility.ToHtmlStringRGBA(color));
        }

        private static string Section(Button button)
        {
            string label = WindowControls.Label(button);
            return label.Length > 0 ? label : PanelControls.Words(button.name.Replace("Nav", ""));
        }

        private static string Name(Apariencia app, Selectable item)
        {
            if (item == app.dropdownTheme) return Loc.Get("look_theme");
            if (item == app.dropdownWallpaper) return Loc.Get("look_wallpaper");
            if (item == app.scaleUI) return Loc.Get("look_scale", WindowControls.Visible(app.labelScale));
            if (item == app.toggleSymlink) return Loc.Get("look_symlink");
            if (item == app.toggleWindowSnapping) return Loc.Get("look_snapping");
            if (item == app.toggleSnapTopBar) return Loc.Get("look_top");
            if (item == app.toggleSnapTaskbar) return Loc.Get("look_bottom");
            if (item == app.toggleSnapDesktopSides) return Loc.Get("look_sides");
            if (item == app.toggleRememberWindowPlacement) return Loc.Get("look_positions");
            if (item == app.toggleRememberMultipleWindowPlacements) return Loc.Get("look_multiple");
            if (item == app.toggleWindowZones) return Loc.Get("look_zones");
            if (item == app.toggleWindowZonesRequireShift) return Loc.Get("look_require_shift");
            if (item == app.editWindowZoneLayouts) return Loc.Get("look_layouts");
            if (!(item is Button button)) return null;
            if (Array.IndexOf(app.sectionButtons, button) >= 0) return Section(button);
            if (WindowControls.Invokes(button, "OnLaunchColor"))
            {
                var label = item.transform.parent.GetComponentInChildren<TMP_Text>();
                return Loc.Get("look_swatch", WindowControls.Visible(label), Swatch(item.GetComponent<Image>()));
            }
            return null;
        }

        private static bool Setting(Apariencia app, Transform node)
        {
            // The preview contains a miniature desktop, taskbar, Start menu
            // and dialogs. Only the settings themselves belong in this order.
            var control = node.GetComponent<Selectable>();
            if (control is Button button)
                return button == app.applyChanges || button == app.restoreChanges ||
                    button == app.editWindowZoneLayouts || Array.IndexOf(app.sectionButtons, button) >= 0 ||
                    WindowControls.Invokes(button, "OnLaunchColor") || WindowControls.Invokes(button, "OnLoadTheme") ||
                    WindowControls.Invokes(button, "OnCopyWallpaperPath") || WindowControls.Invokes(button, "ApplyScaleUIChanged");
            return control != null && Name(app, control) != null;
        }

        internal static void Update(Apariencia app, bool opening, bool key)
        {
            if (!key && !opening) return;
            if (Input.GetKeyDown(KeyCode.F6))
            {
                int index = Array.FindIndex(app.sectionPanels, panel => panel != null && panel.activeInHierarchy);
                for (int i = 0; i < app.sectionButtons.Length; i++)
                {
                    index = WindowControls.Next(index, app.sectionButtons.Length, Main.ShiftHeld);
                    var button = app.sectionButtons[index];
                    if (!WindowControls.Available(button)) continue;
                    PanelControls.Reset();
                    EventSystem.current?.SetSelectedGameObject(null);
                    button.onClick.Invoke();
                    ScreenReader.Say(Loc.Get("look_section", Section(button)));
                    break;
                }
                return;
            }
            var selected = EventSystem.current?.currentSelectedGameObject?.GetComponent<Button>();
            bool sectionButton = selected != null && Array.IndexOf(app.sectionButtons, selected) >= 0;
            PanelControls.Update(PanelControls.Content(app), opening, key, item => Name(app, item),
                node => Setting(app, node), Loc.Get("look_intro"), listOnly:true);
            if (!opening && sectionButton && WindowControls.Activate && !selected.interactable)
            {
                EventSystem.current?.SetSelectedGameObject(null);
                ScreenReader.Say(Loc.Get("look_section", Section(selected)));
            }
        }

        private static string ColorName(Selectable item)
        {
            if (item is TMP_InputField) return Loc.Get("color_hex");
            if (item is Slider slider)
            {
                var channel = slider.GetComponent<ColorSlider>();
                if (channel == null) return PanelControls.Words(slider.name);
                switch (channel.type)
                {
                    case ColorValues.R: return Loc.Get("color_red");
                    case ColorValues.G: return Loc.Get("color_green");
                    case ColorValues.B: return Loc.Get("color_blue");
                    case ColorValues.A: return Loc.Get("color_alpha");
                    case ColorValues.Hue: return Loc.Get("color_hue");
                    case ColorValues.Saturation: return Loc.Get("color_saturation");
                    case ColorValues.Value: return Loc.Get("color_brightness");
                }
            }
            if (item is Button button && WindowControls.Invokes(button, "PresetSelect"))
                return Loc.Get("color_preset", Swatch(button.GetComponent<Image>()));
            return null;
        }

        internal static void ColorPicker(ColorSettings picker, bool opening, bool key)
        {
            if (key && WindowControls.Horizontal != 0)
            {
                var channel = EventSystem.current?.currentSelectedGameObject?.GetComponent<ColorSlider>();
                if (channel != null && PanelControls.Visible(channel, picker.transform) &&
                    WindowControls.Available(channel.GetComponent<Slider>()))
                {
                    // ColorSlider can ignore the first value event after an HSV refresh.
                    // Assign through the picker so the color, hex field and preview stay in sync.
                    var model = channel.hsvpicker;
                    float step = Main.ShiftHeld ? 1f / 255f : 0.05f;
                    model.AssignColor(channel.type, Mathf.Clamp01(model.GetValue(channel.type) +
                        step * WindowControls.Horizontal));
                    var slider = channel.GetComponent<Slider>();
                    ScreenReader.Say(Loc.Get("color_adjusted", ColorName(slider),
                        Mathf.RoundToInt(100f * model.GetValue(channel.type)), ColorUtility.ToHtmlStringRGBA(model.CurrentColor)));
                    return;
                }
            }
            PanelControls.Update(PanelControls.Content(picker), opening, key, ColorName, listOnly:true);
        }
    }
}
