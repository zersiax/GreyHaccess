using System;

namespace GreyHaccess
{
    /// <summary>
    /// Reusable line-by-line and word-by-word text review helper.
    /// Strips HTML/TMP tags, splits into lines and words, provides navigation.
    /// Returns raw strings — caller handles ScreenReader.Say and DebugLogger.
    /// </summary>
    public class TextReviewHelper
    {
        #region Enums

        /// <summary>
        /// Tracks the last navigation type for determining what to copy.
        /// </summary>
        public enum NavMode
        {
            None,
            Line,
            Word
        }

        #endregion

        #region Fields

        private string[] _lines = Array.Empty<string>();
        private int _lineIndex;
        private int _wordIndex;
        private NavMode _lastNavMode = NavMode.None;
        private bool _isActive;


        #endregion

        #region Properties

        /// <summary>Whether the helper has content loaded.</summary>
        public bool IsActive => _isActive;

        /// <summary>Current line index (0-based).</summary>
        public int LineIndex => _lineIndex;

        /// <summary>Total number of lines.</summary>
        public int LineCount => _lines.Length;

        /// <summary>Last navigation mode used.</summary>
        public NavMode LastNavigation => _lastNavMode;

        #endregion

        #region Public Methods

        /// <summary>
        /// Loads text content for review. Strips HTML/TMP tags, splits on newlines.
        /// Resets indices to the top.
        /// </summary>
        public void SetContent(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                Reset();
                return;
            }

            string cleaned = ScreenReader.PlainText(text);
            _lines = cleaned.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None);
            _lineIndex = 0;
            _wordIndex = 0;
            _lastNavMode = NavMode.None;
            _isActive = _lines.Length > 0;
        }

        /// <summary>
        /// Moves up one line. Returns the line text,
        /// or null if already at the top (caller should announce boundary).
        /// </summary>
        public string LineUp()
        {
            if (!_isActive || _lines.Length == 0) return null;

            if (_lineIndex <= 0)
                return null; // At top boundary

            _lineIndex--;
            _wordIndex = 0;
            _lastNavMode = NavMode.Line;

            return GetCurrentLineText();
        }

        /// <summary>
        /// Moves down one line. Returns the line text,
        /// or null if already at the bottom (caller should announce boundary).
        /// </summary>
        public string LineDown()
        {
            if (!_isActive || _lines.Length == 0) return null;

            if (_lineIndex >= _lines.Length - 1)
                return null; // At bottom boundary

            _lineIndex++;
            _wordIndex = 0;
            _lastNavMode = NavMode.Line;

            return GetCurrentLineText();
        }

        /// <summary>
        /// Moves to the previous word. Returns the word text,
        /// or null if at beginning of line (caller should announce boundary).
        /// When entering a line from the right, start at its last word.
        /// </summary>
        public string WordLeft()
        {
            if (!_isActive || _lines.Length == 0) return null;

            string[] words = GetCurrentWords();
            if (words.Length == 0) return ""; // blank line

            if (_lastNavMode != NavMode.Word)
            {
                _wordIndex = words.Length - 1;
                _lastNavMode = NavMode.Word;
                return words[_wordIndex];
            }

            if (_wordIndex <= 0)
                return null; // At beginning

            _wordIndex--;
            return words[_wordIndex];
        }

        /// <summary>
        /// Moves to the next word. Returns the word text,
        /// or null if at end of line (caller should announce boundary).
        /// When reading forward, start with the first word.
        /// </summary>
        public string WordRight()
        {
            if (!_isActive || _lines.Length == 0) return null;

            string[] words = GetCurrentWords();
            if (words.Length == 0) return ""; // blank line

            if (_lastNavMode != NavMode.Word)
            {
                _wordIndex = 0;
                _lastNavMode = NavMode.Word;
                return words[_wordIndex];
            }

            if (_wordIndex >= words.Length - 1)
                return null; // At end

            _wordIndex++;
            return words[_wordIndex];
        }

        /// <summary>Jump to a line, dropping any previous word selection.</summary>
        public void GoToLine(int index)
        {
            if (!_isActive) return;
            _lineIndex = Math.Max(0, Math.Min(index, _lines.Length - 1));
            _wordIndex = 0;
            _lastNavMode = NavMode.Line;
        }

        /// <summary>
        /// Returns text suitable for copying: current word if in word mode, current line otherwise.
        /// Returns null if nothing to copy.
        /// </summary>
        public string CopyText()
        {
            if (!_isActive || _lines.Length == 0) return null;

            if (_lastNavMode == NavMode.Word)
            {
                string[] words = GetCurrentWords();
                if (words.Length == 0 || _wordIndex < 0 || _wordIndex >= words.Length)
                    return null;
                return words[_wordIndex];
            }

            string line = _lines[_lineIndex].Trim();
            return string.IsNullOrEmpty(line) ? null : line;
        }

        /// <summary>
        /// Returns the current line text (trimmed). Empty string for blank lines.
        /// </summary>
        public string GetCurrentLineText()
        {
            if (!_isActive || _lineIndex < 0 || _lineIndex >= _lines.Length)
                return "";
            return _lines[_lineIndex].Trim();
        }

        /// <summary>
        /// Clears all state.
        /// </summary>
        public void Reset()
        {
            _lines = Array.Empty<string>();
            _lineIndex = 0;
            _wordIndex = 0;
            _lastNavMode = NavMode.None;
            _isActive = false;
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Gets words from the current line, filtering empty entries.
        /// </summary>
        private string[] GetCurrentWords()
        {
            if (_lineIndex < 0 || _lineIndex >= _lines.Length)
                return Array.Empty<string>();

            string line = _lines[_lineIndex].Trim();
            if (string.IsNullOrEmpty(line))
                return Array.Empty<string>();

            return line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        }

        #endregion
    }
}
