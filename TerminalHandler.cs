using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine.EventSystems;
using Com.TheFallenGames.OSA.DataHelpers;
using HarmonyLib;
using MelonLoader;
using TerminalPoolSystem;
using UnityEngine;

namespace GreyHaccess
{
    /// <summary>
    /// Handles terminal accessibility: announces new output, command history navigation,
    /// tab completion feedback, virtual buffer review mode, and copy to clipboard.
    /// </summary>
    public static class TerminalHandler
    {
        #region Enums

        /// <summary>
        /// Tracks the last navigation type for determining what to copy.
        /// </summary>
        private enum NavMode
        {
            None,
            Line,
            Word
        }

        #endregion

        #region Fields

        // Reflection cache
        private static FieldInfo _historialField;
        private static FieldInfo _indiceHistorialField;
        private static FieldInfo _listAdapterField;
        private static FieldInfo _charIndexInputField;
        private static FieldInfo _minPosCursorField;

        // Review mode state
        private static bool _isReviewMode;
        private static int _reviewLineIndex;
        private static int _reviewWordIndex;
        private static NavMode _lastNavMode = NavMode.None;
        private static Terminal _reviewTerminal;

        // Progress throttle for PrintLinea subLastLine updates
        private static float _lastProgressTime;
        private const float ProgressThrottleSeconds = 3f;

        private const int ReadRows = 10;

        #endregion

        #region Registration

        /// <summary>
        /// Registers Harmony patches for terminal text interception.
        /// </summary>
        public static void Register(HarmonyLib.Harmony harmony)
        {
            try
            {
                // Cache reflection fields
                _historialField = AccessTools.Field(typeof(Terminal), "historialComandos");
                _indiceHistorialField = AccessTools.Field(typeof(Terminal), "indiceHistorial");
                _listAdapterField = AccessTools.Field(typeof(Terminal), "listAdapter");
                _charIndexInputField = AccessTools.Field(typeof(TerminalListAdapter), "charIndexInput");
                _minPosCursorField = AccessTools.Field(typeof(TerminalListAdapter), "minPosCursor");

                // Patch AddTexto — fires when any text is added to terminal
                var addTextoMethod = AccessTools.Method(typeof(Terminal), "AddTexto",
                    new Type[] { typeof(string), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool) });

                if (addTextoMethod != null)
                {
                    harmony.Patch(addTextoMethod,
                        postfix: new HarmonyMethod(typeof(TerminalHandler), nameof(AddTexto_Postfix)));
                    MelonLogger.Msg("Patched Terminal.AddTexto");
                }
                else
                {
                    MelonLogger.Warning("Terminal.AddTexto not found");
                }

                // Patch UpdateHistorialPrompt — fires when user navigates command history
                var updateHistorialMethod = AccessTools.Method(typeof(Terminal), "UpdateHistorialPrompt");

                if (updateHistorialMethod != null)
                {
                    harmony.Patch(updateHistorialMethod,
                        postfix: new HarmonyMethod(typeof(TerminalHandler), nameof(UpdateHistorial_Postfix)));
                    MelonLogger.Msg("Patched Terminal.UpdateHistorialPrompt");
                }
                else
                {
                    MelonLogger.Warning("Terminal.UpdateHistorialPrompt not found");
                }

                // Patch ResumeAutoCompletar — fires when tab completion returns from server
                var resumeAutoMethod = AccessTools.Method(typeof(Terminal), "ResumeAutoCompletar",
                    new Type[] { typeof(byte[]), typeof(bool) });

                if (resumeAutoMethod != null)
                {
                    harmony.Patch(resumeAutoMethod,
                        postfix: new HarmonyMethod(typeof(TerminalHandler), nameof(ResumeAutoCompletar_Postfix)));
                    MelonLogger.Msg("Patched Terminal.ResumeAutoCompletar");
                }
                else
                {
                    MelonLogger.Warning("Terminal.ResumeAutoCompletar not found");
                }

                // Patch MoveCaret — announce character at cursor when Left/Right pressed
                var moveCaretMethod = AccessTools.Method(typeof(TerminalListAdapter), "MoveCaret",
                    new Type[] { typeof(KeyCode) });

                if (moveCaretMethod != null)
                {
                    harmony.Patch(moveCaretMethod,
                        postfix: new HarmonyMethod(typeof(TerminalHandler), nameof(MoveCaret_Postfix)));
                    MelonLogger.Msg("Patched TerminalListAdapter.MoveCaret");
                }
                else
                {
                    MelonLogger.Warning("TerminalListAdapter.MoveCaret not found");
                }

                // Patch PrintLinea — fires for progress-style output (subLastLine=true)
                var printLineaMethod = AccessTools.Method(typeof(Terminal), "PrintLinea",
                    new Type[] { typeof(string), typeof(bool), typeof(bool) });

                if (printLineaMethod != null)
                {
                    harmony.Patch(printLineaMethod,
                        postfix: new HarmonyMethod(typeof(TerminalHandler), nameof(PrintLinea_Postfix)));
                    MelonLogger.Msg("Patched Terminal.PrintLinea");
                }
                else
                {
                    MelonLogger.Warning("Terminal.PrintLinea not found");
                }

                // Output is queued, so a new command or Ctrl+C has to silence the old output.
                foreach (string name in new[] { "ProcesaLinea", "CancelCommandFromKeyboard" })
                {
                    var inputMethod = AccessTools.Method(typeof(Terminal), name);
                    if (inputMethod != null)
                    {
                        harmony.Patch(inputMethod,
                            prefix: new HarmonyMethod(typeof(TerminalHandler), nameof(Submit_Prefix)));
                        MelonLogger.Msg($"Patched Terminal.{name}");
                    }
                    else
                    {
                        MelonLogger.Warning($"Terminal.{name} not found");
                    }
                }

                // Patch OnGUI — prefix to consume Ctrl+Arrow events for review mode
                var onGUIMethod = AccessTools.Method(typeof(Terminal), "OnGUI");

                if (onGUIMethod != null)
                {
                    harmony.Patch(onGUIMethod,
                        prefix: new HarmonyMethod(typeof(TerminalHandler), nameof(OnGUI_Prefix)));
                    MelonLogger.Msg("Patched Terminal.OnGUI (prefix)");
                }
                else
                {
                    MelonLogger.Warning("Terminal.OnGUI not found");
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"TerminalHandler.Register failed: {ex.Message}");
            }
        }

        #endregion

        #region Update

        /// <summary>
        /// Called every frame from Main.OnUpdate(). Handles review mode keyboard input.
        /// </summary>
        public static void Update()
        {
            if (_isReviewMode && (_reviewTerminal == null || GetFocusedTerminal() != _reviewTerminal))
                ExitReviewMode(false);

            if (Main.AltHeld) return;
            if (Input.GetKeyDown(KeyCode.F2) || Input.GetKeyDown(KeyCode.F5))
            {
                ReadBuffer(Input.GetKeyDown(KeyCode.F5));
                return;
            }

            // Only process when Ctrl is held
            if (!Input.GetKey(KeyCode.LeftControl) && !Input.GetKey(KeyCode.RightControl))
                return;

            // Check for Ctrl+Shift+C (copy) — only in review mode
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (shift && Input.GetKeyDown(KeyCode.C) && _isReviewMode)
            {
                HandleCopy();
                return;
            }

            if (_isReviewMode && (Input.GetKeyDown(KeyCode.Home) || Input.GetKeyDown(KeyCode.End)))
            {
                var data = GetBufferData(_reviewTerminal);
                if (data == null || data.Count == 0) { ExitReviewMode(); return; }
                _reviewLineIndex = Input.GetKeyDown(KeyCode.Home) ? 0 : data.Count - 1;
                _reviewWordIndex = 0;
                _lastNavMode = NavMode.Line;
                ReadBuffer(false);
                return;
            }

            // Ctrl+Arrow navigation
            if (Input.GetKeyDown(KeyCode.UpArrow))
            {
                HandleReviewUp();
            }
            else if (Input.GetKeyDown(KeyCode.DownArrow))
            {
                HandleReviewDown();
            }
            else if (Input.GetKeyDown(KeyCode.LeftArrow))
            {
                HandleReviewWordLeft();
            }
            else if (Input.GetKeyDown(KeyCode.RightArrow))
            {
                HandleReviewWordRight();
            }
        }

        #endregion

        #region Harmony Patches

        /// <summary>
        /// Prefix for Terminal.OnGUI — consumes Ctrl+Arrow and Ctrl+Shift+C events
        /// to prevent them from reaching the game's input handler.
        /// </summary>
        private static bool OnGUI_Prefix(Terminal __instance)
        {
            try
            {
                if (Event.current == null || Event.current.type != EventType.KeyDown)
                    return true;

                if (Main.OwnsInput || DesktopHandler.HasDesktopFocus) return false;
                if (GetListAdapter(__instance)?.IsFocus() != true) return true;

                if (!Event.current.control)
                {
                    if (_isReviewMode && _reviewTerminal == __instance &&
                        (Event.current.character != 0 || Event.current.keyCode == KeyCode.Backspace ||
                         Event.current.keyCode == KeyCode.Delete || Event.current.keyCode == KeyCode.Return))
                        ExitReviewMode();
                    return true;
                }

                var key = Event.current.keyCode;

                // Consume Ctrl+Arrow events (review mode navigation)
                if (key == KeyCode.UpArrow || key == KeyCode.DownArrow ||
                    key == KeyCode.LeftArrow || key == KeyCode.RightArrow ||
                    (_isReviewMode && (key == KeyCode.Home || key == KeyCode.End)))
                {
                    Event.current.Use();
                    return false;
                }

                // Consume Ctrl+Shift+C only when in review mode
                if (Event.current.shift && key == KeyCode.C && _isReviewMode)
                {
                    Event.current.Use();
                    return false;
                }
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Terminal", $"OnGUI_Prefix error: {ex.Message}");
            }

            return true;
        }

        /// <summary>
        /// Prefix for submitted and cancelled input. Silences output from the previous command.
        /// </summary>
        private static void Submit_Prefix() => ScreenReader.Stop();

        /// <summary>
        /// Postfix for Terminal.AddTexto — announces new terminal text and exits review mode.
        /// The game writes a command's output and the next prompt in separate calls within
        /// one frame, so each call must wait for the text before it.
        /// </summary>
        private static void AddTexto_Postfix(Terminal __instance, string texto, bool isMsgInput, bool isPassword,
            bool autocompleting, bool replaceText, bool echo)
        {
            try
            {
                // Exit review mode on new output
                if (_isReviewMode && _reviewTerminal == __instance)
                    ExitReviewMode();

                if (isPassword || !echo)
                {
                    if (isMsgInput) ScreenReader.SayQueued(Loc.Get("terminal_hidden"));
                    return;
                }
                if (string.IsNullOrEmpty(texto)) return;
                // The game applies its streaming masks inside AddTexto. The
                // postfix receives the original argument before those edits.
                string output = ScreenReader.PlainText(texto.CensorAddress());
                if (string.IsNullOrWhiteSpace(output)) return;
                // Completions answer the Tab key. Replaced text is no longer on the screen.
                ScreenReader.SayPlain(output, (autocompleting || replaceText) && !Main.OwnsInput);
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Terminal", $"AddTexto_Postfix error: {ex.Message}");
            }
        }

        /// <summary>
        /// Postfix for Terminal.UpdateHistorialPrompt — announces history item and exits review mode.
        /// </summary>
        private static void UpdateHistorial_Postfix(Terminal __instance)
        {
            try
            {
                // Exit review mode on history navigation
                if (_isReviewMode && _reviewTerminal == __instance)
                    ExitReviewMode();

                if (_historialField == null || _indiceHistorialField == null) return;

                var historial = _historialField.GetValue(__instance) as List<string>;
                int index = (int)_indiceHistorialField.GetValue(__instance);

                if (historial != null && index >= 0 && index < historial.Count)
                {
                    string command = historial[index];
                    DebugLogger.Log(LogCategory.Handler, "Terminal", $"History [{index + 1}/{historial.Count}]: {command}");
                    ScreenReader.Say(command);
                }
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Terminal", $"UpdateHistorial_Postfix error: {ex.Message}");
            }
        }

        /// <summary>
        /// Postfix for Terminal.ResumeAutoCompletar — announces tab completion results.
        /// </summary>
        private static void ResumeAutoCompletar_Postfix(Terminal __instance, byte[] zipOutput, bool listFiles)
        {
            try
            {
                // No matches — zipOutput is null or empty
                if (zipOutput == null || zipOutput.Length == 0)
                {
                    DebugLogger.Log(LogCategory.Handler, "Terminal", "Tab completion: no matches");
                    ScreenReader.Say(Loc.Get("terminal_no_completions"));
                    return;
                }

                // Multiple matches — listFiles is true, AddTexto already announces via our patch
                if (listFiles)
                {
                    DebugLogger.Log(LogCategory.Handler, "Terminal", "Tab completion: multiple matches (announced via AddTexto)");
                    return;
                }

                // Single match — read the completed line from the list adapter
                var adapter = GetListAdapter(__instance);
                if (adapter == null) return;

                var data = adapter.Data;
                if (data == null || data.Count == 0) return;

                if (Hidden(data[data.Count - 1])) return;
                string lastLine = data[data.Count - 1].line;
                string cleaned = StripTags(lastLine);

                DebugLogger.Log(LogCategory.Handler, "Terminal", $"Tab completion: single match — {cleaned}");
                ScreenReader.Say(cleaned);
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Terminal", $"ResumeAutoCompletar_Postfix error: {ex.Message}");
            }
        }

        /// <summary>
        /// Postfix for TerminalListAdapter.MoveCaret — announces the character
        /// at the cursor position when Left/Right arrow is pressed on the command line.
        /// </summary>
        private static void MoveCaret_Postfix(TerminalListAdapter __instance, KeyCode keyCode)
        {
            try
            {
                if (_charIndexInputField == null || _minPosCursorField == null) return;

                int charIndex = (int)_charIndexInputField.GetValue(__instance);
                int minPos = (int)_minPosCursorField.GetValue(__instance);

                var data = __instance.Data;
                if (data == null || data.Count == 0) return;

                if (Hidden(data[data.Count - 1])) return;
                string rawLine = data[data.Count - 1].line ?? "";
                if (rawLine.Length == 0) return;

                // The adapter stores the raw index *before* the caret, including
                // all TMP markup. Speak the character just to the right of it.
                string line = StripTags(rawLine);
                int offset = Mathf.Clamp(charIndex + 1, 0, rawLine.Length);
                int caret = StripTags(rawLine.Substring(0, offset)).Length;
                if (caret >= line.Length)
                    ScreenReader.Say(Loc.Get("terminal_input_end"));
                else if (charIndex < minPos)
                    ScreenReader.Say(Loc.Get("terminal_input_start"));
                else
                    ScreenReader.SayPlain(line[caret] == ' ' ? Loc.Get("editor_space") : line[caret].ToString());
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Terminal", $"MoveCaret_Postfix error: {ex.Message}");
            }
        }

        /// <summary>
        /// Postfix for Terminal.PrintLinea — announces progress-style output
        /// that bypasses AddTexto when subLastLine is true. Throttled to avoid spam.
        /// </summary>
        private static void PrintLinea_Postfix(Terminal __instance, string linea, bool subLastLine)
        {
            try
            {
                if (!subLastLine) return; // Handled by AddTexto patch
                if (string.IsNullOrEmpty(linea)) return;

                float now = Time.time;
                if (now - _lastProgressTime < ProgressThrottleSeconds) return;

                _lastProgressTime = now;
                string cleaned = StripTags(linea).Trim();
                if (cleaned.Length == 0) return;

                DebugLogger.Log(LogCategory.Handler, "Terminal", $"Progress: {cleaned}");
                ScreenReader.SayQueued(cleaned);
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Terminal", $"PrintLinea_Postfix error: {ex.Message}");
            }
        }

        #endregion

        #region Review Mode Navigation

        /// <summary>
        /// Handles Ctrl+Up: enter review mode or move up one line.
        /// </summary>
        private static void HandleReviewUp()
        {
            var terminal = GetFocusedTerminal();
            if (terminal == null) return;

            var data = GetBufferData(terminal);
            if (data == null || data.Count == 0) return;

            if (!_isReviewMode)
            {
                // Enter review mode at last line
                _isReviewMode = true;
                _reviewTerminal = terminal;
                _reviewLineIndex = data.Count - 1;
                _reviewWordIndex = 0;
                _lastNavMode = NavMode.Line;

                string line = GetCleanLine(data, _reviewLineIndex);
                DebugLogger.Log(LogCategory.Handler, "Terminal", $"Review mode entered at line {_reviewLineIndex}");
                ScreenReader.Say(Loc.Get("terminal_review_mode"));
                ScreenReader.Say(line.Length == 0 ? Loc.Get("terminal_empty_line") : line, false);
                return;
            }

            // Already in review mode — move up
            if (_reviewLineIndex <= 0)
            {
                ScreenReader.Say(Loc.Get("terminal_top_of_buffer"));
                return;
            }

            _reviewLineIndex--;
            _reviewWordIndex = 0;
            _lastNavMode = NavMode.Line;

            string currentLine = GetCleanLine(data, _reviewLineIndex);
            DebugLogger.Log(LogCategory.Handler, "Terminal", $"Review line {_reviewLineIndex}: {currentLine}");
            ScreenReader.Say(currentLine.Length == 0 ? Loc.Get("terminal_empty_line") : currentLine);
        }

        /// <summary>
        /// Handles Ctrl+Down: move down one line or exit review mode at bottom.
        /// </summary>
        private static void HandleReviewDown()
        {
            if (!_isReviewMode) return;

            var data = GetBufferData(_reviewTerminal);
            if (data == null || data.Count == 0)
            {
                ExitReviewMode();
                return;
            }

            if (_reviewLineIndex >= data.Count - 1)
            {
                // At bottom — exit review mode
                ExitReviewMode();
                return;
            }

            _reviewLineIndex++;
            _reviewWordIndex = 0;
            _lastNavMode = NavMode.Line;

            string currentLine = GetCleanLine(data, _reviewLineIndex);
            DebugLogger.Log(LogCategory.Handler, "Terminal", $"Review line {_reviewLineIndex}: {currentLine}");
            ScreenReader.Say(currentLine.Length == 0 ? Loc.Get("terminal_empty_line") : currentLine);
        }

        /// <summary>
        /// Handles Ctrl+Left: move to previous word within current line.
        /// </summary>
        private static void HandleReviewWordLeft()
        {
            if (!_isReviewMode) return;

            var data = GetBufferData(_reviewTerminal);
            if (data == null || data.Count == 0) return;

            string line = GetCleanLine(data, _reviewLineIndex);
            string[] words = GetWords(line);

            if (words.Length == 0)
            {
                ScreenReader.Say(Loc.Get("terminal_empty_line"));
                return;
            }

            if (_lastNavMode != NavMode.Word)
            {
                _reviewWordIndex = words.Length - 1;
                _lastNavMode = NavMode.Word;
                ScreenReader.Say(words[_reviewWordIndex]);
                return;
            }

            if (_reviewWordIndex <= 0)
            {
                ScreenReader.Say(Loc.Get("terminal_beginning_of_line"));
                return;
            }

            _reviewWordIndex--;
            ScreenReader.Say(words[_reviewWordIndex]);
        }

        /// <summary>
        /// Handles Ctrl+Right: move to next word within current line.
        /// </summary>
        private static void HandleReviewWordRight()
        {
            if (!_isReviewMode) return;

            var data = GetBufferData(_reviewTerminal);
            if (data == null || data.Count == 0) return;

            string line = GetCleanLine(data, _reviewLineIndex);
            string[] words = GetWords(line);

            if (words.Length == 0)
            {
                ScreenReader.Say(Loc.Get("terminal_empty_line"));
                return;
            }

            if (_lastNavMode != NavMode.Word)
            {
                _reviewWordIndex = 0;
                _lastNavMode = NavMode.Word;
                ScreenReader.Say(words[_reviewWordIndex]);
                return;
            }

            if (_reviewWordIndex >= words.Length - 1)
            {
                ScreenReader.Say(Loc.Get("terminal_end_of_line"));
                return;
            }

            _reviewWordIndex++;
            ScreenReader.Say(words[_reviewWordIndex]);
        }

        #endregion

        #region Copy

        /// <summary>
        /// Handles Ctrl+Shift+C: copies current review line or word to clipboard.
        /// </summary>
        private static void HandleCopy()
        {
            if (!_isReviewMode)
                return;

            var data = GetBufferData(_reviewTerminal);
            if (data == null || data.Count == 0)
            {
                ScreenReader.Say(Loc.Get("terminal_nothing_to_copy"));
                return;
            }

            string line = GetCleanLine(data, _reviewLineIndex);
            string textToCopy;

            if (_lastNavMode == NavMode.Word)
            {
                string[] words = GetWords(line);
                if (words.Length == 0 || _reviewWordIndex < 0 || _reviewWordIndex >= words.Length)
                {
                    ScreenReader.Say(Loc.Get("terminal_nothing_to_copy"));
                    return;
                }
                textToCopy = words[_reviewWordIndex];
            }
            else
            {
                // Line mode or no navigation yet — copy full line
                if (string.IsNullOrEmpty(line))
                {
                    ScreenReader.Say(Loc.Get("terminal_nothing_to_copy"));
                    return;
                }
                textToCopy = line;
            }

            GUIUtility.systemCopyBuffer = textToCopy;
            DebugLogger.Log(LogCategory.Handler, "Terminal", $"Copied: {textToCopy}");
            ScreenReader.Say(Loc.Get("terminal_copied", textToCopy));
        }

        #endregion

        #region Helpers

        /// <summary>
        /// Exits review mode and announces return to live output.
        /// </summary>
        private static void ExitReviewMode(bool announce = true)
        {
            if (!_isReviewMode) return;

            _isReviewMode = false;
            _reviewTerminal = null;
            _reviewLineIndex = 0;
            _reviewWordIndex = 0;
            _lastNavMode = NavMode.None;

            DebugLogger.Log(LogCategory.Handler, "Terminal", "Review mode exited");
            if (announce) ScreenReader.Say(Loc.Get("terminal_review_exit"));
        }

        /// <summary>
        /// Gets the TerminalListAdapter from a Terminal instance via reflection.
        /// </summary>
        private static TerminalListAdapter GetListAdapter(Terminal terminal)
        {
            if (_listAdapterField == null || terminal == null) return null;

            try
            {
                return _listAdapterField.GetValue(terminal) as TerminalListAdapter;
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Terminal", $"GetListAdapter error: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Gets the buffer data (SimpleDataHelper) from the terminal's list adapter.
        /// </summary>
        private static SimpleDataHelper<TerminalListItemModel> GetBufferData(Terminal terminal)
        {
            var adapter = GetListAdapter(terminal);
            return adapter?.Data;
        }

        /// <summary>
        /// True while typing goes to a terminal, even if the tutorial is drawn above it.
        /// </summary>
        internal static bool HasKeyboard => GetFocusedTerminal() != null;

        /// <summary>
        /// Finds the currently focused Terminal instance.
        /// </summary>
        private static Terminal GetFocusedTerminal()
        {
            var selected = EventSystem.current?.currentSelectedGameObject;
            if (selected == null) return null;
            var control = selected.GetComponent<SelectableTerminal>();
            if (control == null || !control.isActiveAndEnabled) return null;
            var terminal = control.terminal;
            return terminal != null && terminal.isActiveAndEnabled &&
                control.listAdapter != null && control.listAdapter.IsFocus() ? terminal : null;
        }

        private static void ReadBuffer(bool multiple)
        {
            var terminal = GetFocusedTerminal();
            if (terminal == null) return;
            var data = GetBufferData(terminal);
            if (data == null || data.Count == 0)
            {
                ScreenReader.Say(Loc.Get("terminal_empty_line"));
                return;
            }

            bool reviewing = _isReviewMode && _reviewTerminal == terminal;
            int index = reviewing ? Mathf.Clamp(_reviewLineIndex, 0, data.Count - 1) : data.Count - 1;
            int start = multiple && !reviewing ? Mathf.Max(0, index - ReadRows + 1) : index;
            int end = multiple ? Mathf.Min(data.Count, start + ReadRows) : start + 1;
            var lines = new List<string>(end - start);
            for (int i = start; i < end; i++)
            {
                string text = Hidden(data[i]) ? Loc.Get("terminal_hidden") : GetCleanLine(data, i);
                if (text.Length != 0) lines.Add(text);
            }
            string message = lines.Count == 0 ? Loc.Get("terminal_empty_line") : string.Join("\n", lines);
            if (!multiple) message = Loc.Get("terminal_line", index + 1, data.Count, message);
            ScreenReader.SayPlain(message);
        }

        /// <summary>
        /// Gets a clean (tag-stripped) line from the buffer at the given index.
        /// </summary>
        private static string GetCleanLine(SimpleDataHelper<TerminalListItemModel> data, int index)
        {
            if (data == null || index < 0 || index >= data.Count)
                return string.Empty;

            if (Hidden(data[index])) return string.Empty;
            string raw = data[index].line ?? string.Empty;
            return StripTags(raw).Trim();
        }

        private static bool Hidden(TerminalListItemModel item) =>
            item == null || item.isPassword || !item.echo;

        /// <summary>
        /// Strips TMP rich text tags from a string.
        /// </summary>
        private static string StripTags(string input) => ScreenReader.PlainText(input);

        /// <summary>
        /// Splits a line into words, filtering out empty entries.
        /// </summary>
        private static string[] GetWords(string line)
        {
            if (string.IsNullOrEmpty(line))
                return Array.Empty<string>();

            return line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        }

        #endregion
    }
}
