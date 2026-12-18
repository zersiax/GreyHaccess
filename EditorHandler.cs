using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using Com.TheFallenGames.OSA.DataHelpers;
using HarmonyLib;
using MelonLoader;
using NotepadPoolSystem;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GreyHaccess
{
    /// <summary>Reads the native caret in Notepad and CodeEditor, including off-screen document rows.</summary>
    internal static class EditorHandler
    {
        private static PropertyInfo _data;
        private static FieldInfo _line, _character, _side, _anchorLine, _anchorCharacter;
        private sealed class Position { internal int Index = -1; }
        private static readonly ConditionalWeakTable<MsVisualEditor, Position> Positions =
            new ConditionalWeakTable<MsVisualEditor, Position>();

        internal static void Register(HarmonyLib.Harmony harmony)
        {
            try
            {
                var type = typeof(NotepadListAdapter);
                _data = AccessTools.Property(type, "Data");
                _line = AccessTools.Field(type, "caretLineIndex");
                _character = AccessTools.Field(type, "charIndex");
                _side = AccessTools.Field(type, "caretPosition");
                _anchorLine = AccessTools.Field(type, "lineIndexStartSel");
                _anchorCharacter = AccessTools.Field(type, "charIndexStartSel");

                harmony.Patch(AccessTools.Method(type, "ProcessInput"),
                    prefix: new HarmonyMethod(typeof(EditorHandler), nameof(BeforeInput)),
                    postfix: new HarmonyMethod(typeof(EditorHandler), nameof(AfterInput)));
                foreach (var window in new[] { typeof(Notepad), typeof(MsVisualEditor) })
                    harmony.Patch(AccessTools.Method(window, "Update"),
                        prefix: new HarmonyMethod(typeof(EditorHandler), nameof(AllowShortcuts)));
                harmony.Patch(AccessTools.Method(typeof(MsVisualEditor), nameof(MsVisualEditor.OutPut)),
                    postfix: new HarmonyMethod(typeof(EditorHandler), nameof(Output)));
                MelonLogger.Msg("Patched Notepad and CodeEditor input and output");
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"EditorHandler.Register failed: {ex.Message}");
            }
        }

        private static bool AllowShortcuts() => !Main.OwnsInput && !DesktopHandler.HasDesktopFocus;

        private static void Output(MsVisualEditor __instance, string message)
        {
            Positions.Remove(__instance);
            if (!string.IsNullOrWhiteSpace(message))
                ScreenReader.Say(Loc.Get("editor_output", message.CensorAddress()),
                    !Main.OverlayActive && __instance.IsFocused() && !DesktopHandler.HasDesktopFocus);
        }

        private static void ReviewOutput(MsVisualEditor editor)
        {
            string value = ScreenReader.PlainText((editor.outputErrors?.text ?? "").CensorAddress()).TrimEnd();
            if (string.IsNullOrWhiteSpace(value))
            {
                Positions.Remove(editor);
                ScreenReader.Say(Loc.Get("diagnostics_empty"));
                return;
            }
            if (!Main.ControlHeld)
            {
                ScreenReader.SayPlain(Loc.Get("editor_output", value));
                return;
            }
            string[] lines = value.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            var position = Positions.GetValue(editor, _ => new Position());
            int index = position.Index < 0 ? (Main.ShiftHeld ? lines.Length - 1 : 0) :
                Mathf.Clamp(position.Index + (Main.ShiftHeld ? -1 : 1), 0, lines.Length - 1);
            position.Index = index;
            string line = string.IsNullOrWhiteSpace(lines[index]) ? Loc.Get("field_blank") : lines[index];
            ScreenReader.SayPlain(Loc.Get("diagnostic_line", index + 1, lines.Length, line));
        }

        private static bool BeforeInput(out KeyCode __state)
        {
            __state = KeyCode.None;
            if (Main.OwnsInput || DesktopHandler.HasDesktopFocus) return false;
            var input = Event.current;
            if (input == null || input.type != EventType.KeyDown) return true;
            switch (input.keyCode)
            {
                case KeyCode.UpArrow:
                case KeyCode.DownArrow:
                case KeyCode.LeftArrow:
                case KeyCode.RightArrow:
                case KeyCode.Home:
                case KeyCode.End:
                case KeyCode.Return:
                case KeyCode.KeypadEnter:
                case KeyCode.Backspace:
                case KeyCode.Delete:
                    __state = input.keyCode;
                    break;
                case KeyCode.V:
                case KeyCode.X:
                case KeyCode.Z:
                case KeyCode.Y:
                case KeyCode.A:
                    if (input.control || input.command) __state = input.keyCode;
                    break;
            }
            return true;
        }

        private static void AfterInput(NotepadListAdapter __instance, KeyCode __state)
        {
            if (__state != KeyCode.None) Read(__instance, __state);
        }

        // F2 and F5 use the actual selection, not the most recently created editor.
        internal static bool Update()
        {
            bool read = Input.GetKeyDown(KeyCode.F2);
            if (!read && !Input.GetKeyDown(KeyCode.F5)) return false;
            if (!read && (Main.ControlHeld || Main.ShiftHeld) && DesktopHandler.FocusedWindow() is MsVisualEditor code)
            {
                ReviewOutput(code);
                return true;
            }
            var selected = EventSystem.current?.currentSelectedGameObject;
            if (selected == null) return false;
            var editor = selected.GetComponent<SelectableNotepad>();
            if (editor == null || editor.listAdapter == null || !editor.isActiveAndEnabled) return false;
            Read(editor.listAdapter, read ? KeyCode.F2 : KeyCode.F5);
            return true;
        }

        private static void Read(NotepadListAdapter adapter, KeyCode key)
        {
            try
            {
                var rows = _data.GetValue(adapter) as SimpleDataHelper<NotepadListItemModel>;
                if (rows == null || rows.Count == 0)
                {
                    ScreenReader.Say(Loc.Get("terminal_empty_line"));
                    return;
                }
                int line = Mathf.Clamp((int)_line.GetValue(adapter), 0, rows.Count - 1);
                string text = rows[line].line ?? "";
                // TMP places a caret on the left or right edge of a character.
                int column = (int)_character.GetValue(adapter);
                if ((CaretPosition)_side.GetValue(adapter) == CaretPosition.Right) column++;
                column = Mathf.Clamp(column, 0, text.Length);
                bool selection = adapter.IsSelectionActive();
                string value;

                if (key == KeyCode.F5)
                {
                    value = selection ? Selection(adapter, rows, line, column) : FromLine(rows, line);
                }
                else if (key == KeyCode.LeftArrow || key == KeyCode.RightArrow)
                {
                    value = Character(text, column);
                }
                else
                {
                    value = string.IsNullOrWhiteSpace(text) ? Loc.Get("terminal_empty_line") : text;
                    if (key == KeyCode.F2 || key == KeyCode.Home || key == KeyCode.End ||
                        key == KeyCode.Return || key == KeyCode.KeypadEnter)
                        value = Loc.Get("editor_position", line + 1, rows.Count, column + 1, value);
                }

                if (string.IsNullOrWhiteSpace(value)) value = Loc.Get("terminal_empty_line");
                if (selection) value = Loc.Get("editor_selection", value);
                // The underlying model contains literal text, not TMP syntax highlighting.
                ScreenReader.SayPlain(value);
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Editor", $"Cannot read document: {ex.Message}");
                ScreenReader.Say(Loc.Get("editor_unavailable"));
            }
        }

        private static string Character(string text, int column)
        {
            if (text.Length == 0) return Loc.Get("terminal_empty_line");
            if (column == text.Length) return Loc.Get("editor_line_end");
            if (text[column] == ' ') return Loc.Get("editor_space");
            if (text[column] == '\t') return Loc.Get("editor_tab");
            if (column > 0 && char.IsSurrogatePair(text, column - 1)) column--;
            return System.Globalization.StringInfo.GetNextTextElement(text, column);
        }

        private static string FromLine(SimpleDataHelper<NotepadListItemModel> rows, int line)
        {
            var result = new StringBuilder(rows[line].line);
            for (int i = line + 1; i < rows.Count; i++)
                result.Append('\n').Append(rows[i].line);
            return result.ToString();
        }

        private static string Selection(NotepadListAdapter adapter, SimpleDataHelper<NotepadListItemModel> rows,
            int line, int column)
        {
            int start = Mathf.Clamp((int)_anchorLine.GetValue(adapter), 0, rows.Count - 1);
            int offset = Mathf.Clamp((int)_anchorCharacter.GetValue(adapter), 0, rows[start].line.Length);
            if (start > line || (start == line && offset > column))
            {
                (line, start) = (start, line);
                (column, offset) = (offset, column);
            }

            if (start == line) return rows[line].line.Substring(offset, column - offset);
            var result = new StringBuilder(rows[start].line.Substring(offset));
            for (int i = start + 1; i < line; i++) result.Append('\n').Append(rows[i].line);
            result.Append('\n').Append(rows[line].line, 0, column);
            return result.ToString();
        }
    }
}
