using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UI.Dialogs;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GreyHaccess
{
    /// <summary>One keyboard path through standard Unity controls, including dynamically added widgets.</summary>
    internal static class PanelControls
    {
        private static Selectable _preview;
        private static int _option, _original;
        private static object _choice;
        private static readonly Regex BreakWords = new Regex(@"(?<=[a-z0-9])(?=[A-Z])|[_\-]+", RegexOptions.Compiled);

        internal static void Reset()
        {
            _preview = null;
            _choice = null;
        }

        internal static Transform Content(Ventana window)
        {
            if (window is ScriptWindow script) return script.content;
            var dialog = window.GetComponentInParent<uDialog>();
            return dialog != null && dialog.GO_Content != null ? dialog.GO_Content.transform : window.transform;
        }

        // Grey Hack keeps inactive pages in the hierarchy with transparent canvas groups.
        internal static bool Visible(Component item, Transform root)
        {
            if (item == null || root == null || !item.gameObject.activeInHierarchy) return false;
            for (Transform node = item.transform; node != null; node = node.parent)
            {
                if (node.TryGetComponent<CanvasGroup>(out var group) && group.enabled && group.alpha <= 0f) return false;
                if (node == root) return true;
            }
            return false;
        }

        internal static List<Selectable> Collect(Transform root, Predicate<Transform> include = null)
        {
            var controls = new List<Selectable>();
            if (root == null) return controls;
            foreach (var item in root.GetComponentsInChildren<Selectable>())
            {
                if (!(item is Button || item is TMP_InputField || IsMenu(item) ||
                    item is Toggle || item is Slider) || !WindowControls.Available(item) ||
                    !Visible(item, root) || (include != null && !include(item.transform))) continue;
                if (item is Slider && item.GetComponentInParent<ScriptWidget>() != null) continue;
                if (item is Toggle && (item.GetComponentInParent<TMP_Dropdown>() != null ||
                    item.GetComponentInParent<Dropdown>() != null)) continue;
                controls.Add(item);
            }
            return controls;
        }

        internal static string Clean(string value) =>
            string.IsNullOrEmpty(value) ? "" : ScreenReader.PlainText(value.CensorAddress()).Trim();

        internal static string Text(Transform root, Predicate<Transform> include = null, Selectable owner = null)
        {
            if (root == null) return "";
            var lines = new List<string>();
            foreach (var item in root.GetComponentsInChildren<Graphic>())
            {
                if (!(item is TMP_Text || item is Text) || !item.isActiveAndEnabled ||
                    item.GetComponentInParent<Selectable>() != owner || !Visible(item, root) ||
                    (include != null && !include(item.transform))) continue;
                string value = Clean(item is TMP_Text label ? label.text : ((Text)item).text);
                if (value.Length > 0 && (lines.Count == 0 || lines[lines.Count - 1] != value)) lines.Add(value);
            }
            foreach (var widget in root.GetComponentsInChildren<ScriptWidget>())
            {
                if (widget.progress != null && Visible(widget.progress, root))
                    lines.Add(Loc.Get("panel_progress", Clean(widget.GetId()), Mathf.RoundToInt(widget.progress.normalizedValue * 100f)));
            }
            return string.Join(". ", lines);
        }

        internal static string Words(string id) =>
            BreakWords.Replace(Clean(id).Replace("(Clone)", "").Replace("(TMP)", ""), " ").Trim();

        private static string Name(Selectable item, Func<Selectable, string> label)
        {
            string custom = label?.Invoke(item);
            if (!string.IsNullOrWhiteSpace(custom)) return Clean(custom);
            var widget = item.GetComponentInParent<ScriptWidget>();
            if (item is Toggle || item is Button)
            {
                string words = Text(item.transform, null, item);
                if (words.Length > 0) return words;
                if (widget != null && widget.label != null && widget.listItem == null)
                    return WindowControls.Visible(widget.label);
            }
            if (widget != null && !string.IsNullOrEmpty(widget.GetId())) return Words(widget.GetId());
            if (item is TMP_InputField field && field.placeholder is TMP_Text hint)
            {
                string words = Clean(hint.text);
                if (words.Length > 0 && !words.StartsWith("Enter text", StringComparison.OrdinalIgnoreCase)) return words;
            }
            if (item is Button button && button.onClick.GetPersistentEventCount() > 0)
            {
                string action = button.onClick.GetPersistentMethodName(0);
                if (action.StartsWith("On") && action.Length > 2) action = action.Substring(2);
                if (action.Length > 0 && action != "Click") return Words(action);
            }
            return Words(item.name);
        }

        // Most dropdowns are TextMesh Pro controls. A few windows still use Unity's older type.
        private static bool IsMenu(Selectable item) => item is TMP_Dropdown || item is Dropdown;
        private static int Count(Selectable menu) => menu is TMP_Dropdown text ? text.options.Count : ((Dropdown)menu).options.Count;
        private static int Value(Selectable menu) => menu is TMP_Dropdown text ? text.value : ((Dropdown)menu).value;
        private static object Choice(Selectable menu, int index) =>
            menu is TMP_Dropdown text ? text.options[index] : (object)((Dropdown)menu).options[index];

        private static string Option(Selectable menu, int index)
        {
            if (index < 0 || index >= Count(menu)) return Loc.Get("panel_no_options");
            string text = menu is TMP_Dropdown list ? list.options[index].text : ((Dropdown)menu).options[index].text;
            return Loc.Get("dialog_control", Clean(text), index + 1, Count(menu));
        }

        /// <summary>
        /// Names a text field the way a screen reader does on focus: label, role, then the contents or Blank.
        /// Protected contents are never read, only whether the field is empty.
        /// </summary>
        internal static string Field(TMP_InputField field, string name)
        {
            string value = string.IsNullOrWhiteSpace(field.text) ? "" :
                FormFieldHandler.Protected(field) ? Loc.Get("hidden_value") : Clean(field.text);
            return Loc.Get(field.readOnly ? "panel_readonly" : "panel_input", name,
                value.Length > 0 ? value : Loc.Get("panel_blank"));
        }

        internal static string Describe(Selectable item, Func<Selectable, string> label = null)
        {
            string name = Name(item, label);
            if (item is TMP_InputField field) return Field(field, name);
            if (item is Toggle toggle)
                return Loc.Get(toggle.isOn ? "settings_on" : "settings_off", Loc.Get("panel_toggle", name));
            if (IsMenu(item)) return Loc.Get("panel_dropdown", name, Option(item, Value(item)));
            if (item is Slider slider) return Loc.Get("panel_slider", name, slider.value.ToString("0.##"));
            return Loc.Get("panel_button", name);
        }

        private static bool Previewing(Selectable menu)
        {
            return _preview != null && _preview == menu && _original == Value(menu) &&
                _option >= 0 && _option < Count(menu) && Choice(menu, _option) == _choice;
        }

        private static void Adjust(Selectable menu, int direction)
        {
            if (Count(menu) == 0)
            {
                ScreenReader.Say(Loc.Get("panel_no_options"));
                return;
            }
            _option = Mathf.Clamp((Previewing(menu) ? _option : Value(menu)) + direction, 0, Count(menu) - 1);
            _original = Value(menu);
            _preview = menu;
            _choice = Choice(menu, _option);
            ScreenReader.Say(Loc.Get("settings_preview", Option(menu, _option)));
        }

        internal static void Update(Transform root, bool opening, bool key, Func<Selectable, string> label = null,
            Predicate<Transform> include = null, string intro = null, bool listOnly = false)
        {
            if (!key && !opening) return;
            var controls = Collect(root, include);
            int index = WindowControls.Selection(controls);
            var current = index < 0 ? null : controls[index];
            if (opening && !key)
            {
                ScreenReader.SayQueued(intro ?? Loc.Get("panel_intro", controls.Count));
                return;
            }
            if (Input.GetKeyDown(KeyCode.F5))
            {
                string text = listOnly || Main.ShiftHeld ? "" : Text(root, include);
                if (text.Length == 0) text = string.Join(". ", controls.ConvertAll(item => Describe(item, label)));
                ScreenReader.Say(text.Length == 0 ? Loc.Get("panel_none") : text);
                return;
            }
            if (controls.Count == 0)
            {
                if (WindowControls.Read || WindowControls.Step || Input.GetKeyDown(KeyCode.Tab))
                    ScreenReader.Say(Loc.Get("panel_none"));
                return;
            }
            if (!Previewing(current)) Reset();
            // The input module still delivers native text editing and submission.
            // In particular, Enter in a chat field must not send a second message.
            if (current is TMP_InputField input && !Input.GetKeyDown(KeyCode.Tab) && !WindowControls.Read)
            {
                if (Main.EnterPressed && !input.isFocused) input.ActivateInputField();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Tab) || WindowControls.Step)
            {
                Reset();
                index = WindowControls.Move(index, controls.Count);
                current = controls[index];
                WindowControls.Select(current);
            }
            else if (current == null)
            {
                if (WindowControls.Read || WindowControls.Activate) ScreenReader.Say(Loc.Get("panel_intro", controls.Count));
                return;
            }
            else if (WindowControls.Horizontal != 0)
            {
                if (IsMenu(current)) { Adjust(current, WindowControls.Horizontal); return; }
                if (!(current is Slider slider)) return;
                slider.value += WindowControls.Horizontal * (slider.wholeNumbers ? 1f : (slider.maxValue - slider.minValue) / 20f);
            }
            else if (WindowControls.Activate)
            {
                if (current is Button button)
                {
                    if (!opening) button.onClick.Invoke();
                    return;
                }
                if (current is Toggle toggle) toggle.isOn = !toggle.isOn;
                if (Previewing(current))
                {
                    Reset();
                    if (current is TMP_Dropdown menu) menu.value = _option;
                    else ((Dropdown)current).value = _option;
                }
            }
            else if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (_preview == null) return;
                Reset();
            }
            else if (!WindowControls.Read) return;
            if (current == null || !Visible(current, root)) return;
            string description = _preview != null ? Loc.Get("settings_preview", Option(_preview, _option)) : Describe(current, label);
            ScreenReader.Say(Loc.Get("dialog_control", description, index + 1, controls.Count));
        }
    }
}
