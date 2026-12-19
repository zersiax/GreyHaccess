using System;
using System.Globalization;
using HarmonyLib;
using MelonLoader;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GreyHaccess
{
    /// <summary>Observe edits made by TMP, including keyboard repeats, without synthesizing input.</summary>
    internal static class FormFieldHandler
    {
        private struct Edit
        {
            internal bool Observe, Hidden;
            internal int Anchor, Focus, Length;
            internal string Text;
        }

        internal static void Register(HarmonyLib.Harmony harmony)
        {
            try
            {
                harmony.Patch(AccessTools.Method(typeof(TMP_InputField), "KeyPressed", new[] { typeof(Event) }),
                    prefix: new HarmonyMethod(typeof(FormFieldHandler), nameof(Before)),
                    postfix: new HarmonyMethod(typeof(FormFieldHandler), nameof(After)));
            }
            catch (Exception ex) { MelonLogger.Error($"FormFieldHandler.Register failed: {ex.Message}"); }
        }

        private static bool Current(TMP_InputField field)
        {
            if (!WindowControls.Available(field) || !field.isFocused || Main.MenuActive || DesktopHandler.SwitcherOpen ||
                EventSystem.current?.currentSelectedGameObject != field.gameObject) return false;
            if (DialogHandler.IsOpen) return DialogHandler.Contains(field.transform);
            if (ServerRulesHandler.IsOpen) return false;
            var owner = DesktopHandler.Owner(field);
            return owner == null || owner.IsFocused();
        }

        // A visibility toggle can make a password look like a standard field.
        // Never capture its old value for deletion feedback, even then.
        internal static bool Protected(TMP_InputField field)
        {
            if (field.inputType == TMP_InputField.InputType.Password ||
                field.contentType == TMP_InputField.ContentType.Password || field.contentType == TMP_InputField.ContentType.Pin ||
                field.name.IndexOf("pass", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            var setup = field.GetComponentInParent<WindowFirstLogin>();
            if (setup != null && (field == setup.inputPass || field == setup.inputConfirmPass)) return true;
            var owner = DesktopHandler.Owner(field);
            if (owner is MailWindow mail)
                return field == mail.passwordLogin || ((field == mail.userLogin || field == mail.toAddressInput) &&
                    Util.OS.IsStreamingMode(Util.OS.StreamingMode.EMAIL));
            if (owner is HtmlBrowser web)
                return field == web.passwordRegister || field == web.passwordLogin || field == web.passwordMail ||
                    (field == web.barAddress && (Util.OS.IsStreamingMode(Util.OS.StreamingMode.URL) ||
                        web.panelCensor != null && web.panelCensor.activeInHierarchy)) ||
                    ((field == web.mailUser || field == web.mailAddress) && Util.OS.IsStreamingMode(Util.OS.StreamingMode.EMAIL)) ||
                    ((field == web.bank_account || field == web.inputAccountDest) && Util.OS.IsStreamingMode(Util.OS.StreamingMode.BANK));
            if (owner is ErrorWindowInputCreds form) return field == form.inputFieldPassword;
            if (owner is NetConnDialog wifi) return field == wifi.password;
            return false;
        }

        // Selection offsets refer to the unmasked string. Applying them to a
        // shortened, masked string could expose fragments or move the caret.
        private static bool Hidden(TMP_InputField field)
        {
            if (Protected(field)) return true;
            string value = field.text ?? "";
            return value.IndexOf("<mark=", StringComparison.OrdinalIgnoreCase) >= 0 ||
                (Util.OS.IsStreamingAnyMode() && value.CensorAddress() != value);
        }

        private static bool Before(TMP_InputField __instance, Event evt, out Edit __state)
        {
            // TMP separately polls Event.PopEvent even when the Unity input module
            // has navigation disabled. Returning the default EditState.Continue
            // consumes a background edit without triggering Submit or Escape.
            __state = default;
            if (Main.BlockFieldInput || BrowserHandler.BlocksField(__instance) ||
                (DialogHandler.IsOpen && !DialogHandler.Contains(__instance.transform))) return false;
            // The terminal pastes with Ctrl+Shift+V, which does nothing in the game's text fields.
            // Treat it as their own Ctrl+V.
            if (evt.keyCode == KeyCode.V && evt.control && evt.shift && !evt.alt) evt.shift = false;
            Observe(__instance, evt, out __state);
            return true;
        }

        private static void Observe(TMP_InputField __instance, Event evt, out Edit __state)
        {
            __state = default;
            switch (evt.keyCode)
            {
                case KeyCode.LeftArrow: case KeyCode.RightArrow: case KeyCode.UpArrow: case KeyCode.DownArrow:
                case KeyCode.Home: case KeyCode.End: case KeyCode.PageUp: case KeyCode.PageDown:
                case KeyCode.Backspace: case KeyCode.Delete:
                    break;
                case KeyCode.A: case KeyCode.X: case KeyCode.V:
                    if (!evt.control || evt.shift) return;
                    break;
                default: return; // Let the user's normal typing echo stand.
            }
            if (evt.alt || !Current(__instance)) return;
            __state.Observe = true;
            __state.Hidden = Hidden(__instance);
            __state.Length = (__instance.text ?? "").Length;
            if (__state.Hidden) return;
            __state.Text = __instance.text ?? "";
            __state.Anchor = Mathf.Clamp(__instance.selectionStringAnchorPosition, 0, __state.Text.Length);
            __state.Focus = Mathf.Clamp(__instance.selectionStringFocusPosition, 0, __state.Text.Length);
        }

        private static void After(TMP_InputField __instance, Event evt, Edit __state)
        {
            if (!__state.Observe || !Current(__instance)) return;
            if (__state.Hidden || Hidden(__instance))
            {
                bool pasted = evt.keyCode == KeyCode.V && (__instance.text ?? "").Length > __state.Length;
                ScreenReader.Say(pasted ? Loc.Get("field_pasted", Loc.Get("hidden_value")) : Loc.Get("hidden_value"));
                return;
            }
            string text = __instance.text ?? "";
            int focus = Mathf.Clamp(__instance.selectionStringFocusPosition, 0, text.Length);
            int anchor = Mathf.Clamp(__instance.selectionStringAnchorPosition, 0, text.Length);
            string result;
            if (evt.keyCode == KeyCode.V) result = Pasted(__state, text, __instance.characterLimit);
            else if (evt.keyCode == KeyCode.Delete || evt.keyCode == KeyCode.Backspace || evt.keyCode == KeyCode.X)
            {
                int removed = __state.Text.Length - text.Length;
                if (removed > 0 && focus + removed <= __state.Text.Length)
                    result = Loc.Get("field_deleted", Describe(__state.Text.Substring(focus, removed)));
                else if (evt.keyCode == KeyCode.Backspace && focus == 0) result = Loc.Get("field_begin");
                else if (evt.keyCode == KeyCode.Delete && focus == text.Length) result = Loc.Get("field_end");
                else return;
            }
            else if (evt.shift && focus != __state.Focus && anchor == __state.Anchor && text == __state.Text)
            {
                bool extending = Math.Abs(focus - anchor) > Math.Abs(__state.Focus - anchor);
                result = Loc.Get(extending ? "field_selected" : "field_unselected",
                    Describe(Range(text, focus, __state.Focus)));
            }
            else if (focus != anchor) result = Loc.Get("editor_selection", Describe(Range(text, focus, anchor)));
            else if (evt.keyCode == KeyCode.LeftArrow || evt.keyCode == KeyCode.RightArrow)
            {
                result = Character(text, focus, evt.control);
                if (__state.Focus != __state.Anchor) result = Loc.Get("field_cleared_selection", result);
                else if (focus == 0 && evt.keyCode == KeyCode.LeftArrow && __state.Focus == 0)
                    result = Loc.Get("field_begin");
            }
            else result = Line(text, focus);
            ScreenReader.SayPlain(result);
        }

        // Screen readers don't echo a paste. Say what arrived, or why nothing did.
        private static string Pasted(Edit before, string text, int limit)
        {
            string clipboard = GUIUtility.systemCopyBuffer ?? "";
            if (clipboard.Length == 0) return Loc.Get("field_clipboard_empty");
            int start = Math.Min(before.Anchor, before.Focus);
            int added = text.Length - before.Text.Length + Math.Abs(before.Focus - before.Anchor);
            if (added <= 0 || start + added > text.Length) return Loc.Get("field_paste_refused");
            bool cut = limit > 0 && text.Length >= limit && added < clipboard.Length;
            return Loc.Get(cut ? "field_pasted_cut" : "field_pasted", Describe(text.Substring(start, added)));
        }

        // StandaloneInputModuleWithTab selects the next control a frame after Tab, from a coroutine.
        private const int NativeTabFrames = 5;
        private static GameObject _tabFrom;
        private static int _tabFrame = -1;

        /// <summary>Notes that the game's own Tab handling ran this frame, because no handler claimed the key.</summary>
        internal static void NativeTab(GameObject from)
        {
            _tabFrom = from;
            _tabFrame = Time.frameCount;
        }

        /// <summary>Reads a text field that the game's own Tab moved to, with its contents, as a screen reader would.</summary>
        internal static void Tick()
        {
            if (_tabFrame < 0) return;
            if (Time.frameCount - _tabFrame > NativeTabFrames)
            {
                _tabFrame = -1;
                return;
            }
            var selected = EventSystem.current?.currentSelectedGameObject;
            if (selected == null || selected == _tabFrom) return;
            _tabFrame = -1;
            if (!selected.TryGetComponent<TMP_InputField>(out var field) || !WindowControls.Available(field) ||
                Main.OverlayActive || DesktopHandler.SwitcherOpen) return;
            var owner = DesktopHandler.Owner(field);
            if (owner != null && !owner.IsFocused()) return;
            DebugLogger.Log(LogCategory.State, "FormField", "Native Tab reached " + field.name);
            ScreenReader.Say(PanelControls.Describe(field, KnownLabel));
        }

        // Fields the game's own Tab reaches whose placeholder or object name is not a good label.
        private static string KnownLabel(UnityEngine.UI.Selectable item)
        {
            var saved = item.GetComponentInParent<ItemSavedPc>();
            if (saved == null) return null;
            if (item == saved.user) return Loc.Get("map_pc_user");
            if (item == saved.password) return Loc.Get("install_password");
            if (item == saved.ipAddress) return Loc.Get("map_pc_address");
            return null;
        }

        internal static bool ReadCurrent()
        {
            var field = EventSystem.current?.currentSelectedGameObject?.GetComponent<TMP_InputField>();
            if (!Current(field)) return false;
            if (Hidden(field)) ScreenReader.Say(Loc.Get("hidden_value"));
            else
            {
                string text = field.text ?? "";
                int focus = Mathf.Clamp(field.selectionStringFocusPosition, 0, text.Length);
                int anchor = Mathf.Clamp(field.selectionStringAnchorPosition, 0, text.Length);
                ScreenReader.SayPlain(anchor == focus ? Line(text, focus) :
                    Loc.Get("editor_selection", Describe(Range(text, anchor, focus))));
            }
            return true;
        }

        /// <summary>
        /// The focused field's selection, or the line with the caret, for F2 pressed twice.
        /// Null when no field has the keyboard or its value is private.
        /// </summary>
        internal static string SpellTarget()
        {
            var field = EventSystem.current?.currentSelectedGameObject?.GetComponent<TMP_InputField>();
            if (!Current(field) || Hidden(field)) return null;
            string text = field.text ?? "";
            int focus = Mathf.Clamp(field.selectionStringFocusPosition, 0, text.Length);
            int anchor = Mathf.Clamp(field.selectionStringAnchorPosition, 0, text.Length);
            if (anchor != focus) return Range(text, anchor, focus);
            Bounds(text, focus, out int start, out int end, out _, out _);
            return text.Substring(start, end - start);
        }

        private static string Range(string value, int a, int b) =>
            value.Substring(Math.Min(a, b), Math.Abs(a - b));

        // A single character, a line break included, is named and marked when it is a capital.
        private static string Describe(string value)
        {
            if (value.Length == 0) return Loc.Get("field_blank");
            return value == "\r\n" || new StringInfo(value).LengthInTextElements == 1 ? Spelling.Character(value) : value;
        }

        private static string Character(string text, int focus, bool word)
        {
            if (focus == text.Length) return Loc.Get("field_end");
            if (focus > 0 && char.IsLowSurrogate(text[focus]) && char.IsHighSurrogate(text[focus - 1])) focus--;
            if (!word || char.IsWhiteSpace(text[focus]))
                return Describe(StringInfo.GetNextTextElement(text, focus));
            int end = focus + 1;
            while (end < text.Length && !char.IsWhiteSpace(text[end])) end++;
            return text.Substring(focus, end - focus);
        }

        private static string Line(string text, int focus)
        {
            Bounds(text, focus, out int start, out int end, out int number, out int total);
            int column = 1 + new StringInfo(text.Substring(start, focus - start)).LengthInTextElements;
            return Loc.Get("editor_position", number, total, column, Describe(text.Substring(start, end - start)));
        }

        // The line that contains the caret, and its number among all lines.
        private static void Bounds(string text, int focus, out int start, out int end, out int number, out int total)
        {
            number = 1;
            total = 1;
            start = 0;
            end = text.Length;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] != '\n' && text[i] != '\r' && text[i] != '\v') continue;
                total++;
                if (i >= focus && end == text.Length) end = i;
                if (text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                if (i < focus) { number++; start = i + 1; }
            }
        }
    }
}
