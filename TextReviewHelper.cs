using System;

namespace GreyHaccess
{
    /// <summary>
    /// Reusable line, word and character review helper.
    /// Strips HTML/TMP tags, splits into lines, and keeps a <see cref="ReviewCursor"/> within the current line.
    /// Returns raw strings — caller handles ScreenReader.Say and DebugLogger.
    /// Every move offers the current word or line to <see cref="SpellHandler"/>, so F2 pressed twice spells it.
    /// </summary>
    public class TextReviewHelper
    {
        #region Fields

        private string[] _lines = Array.Empty<string>();
        private int _lineIndex;
        private readonly ReviewCursor _cursor = new ReviewCursor();
        private bool _isActive;

        #endregion

        #region Properties

        /// <summary>Whether the helper has content loaded.</summary>
        public bool IsActive => _isActive;

        /// <summary>Current line index (0-based).</summary>
        public int LineIndex => _lineIndex;

        /// <summary>Total number of lines.</summary>
        public int LineCount => _lines.Length;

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
            _cursor.Reset(ReviewCursor.Unit.None);
            _isActive = _lines.Length > 0;
        }

        /// <summary>
        /// Moves up one line. Returns the line text,
        /// or null if already at the top (caller should announce boundary).
        /// </summary>
        public string LineUp() => MoveLine(-1);

        /// <summary>
        /// Moves down one line. Returns the line text,
        /// or null if already at the bottom (caller should announce boundary).
        /// </summary>
        public string LineDown() => MoveLine(1);

        /// <summary>
        /// Moves to the previous word. Returns the word text,
        /// or null if at beginning of line (caller should announce boundary).
        /// When entering a line from the right, start at its last word.
        /// </summary>
        public string WordLeft() => Within(_cursor.WordLeft);

        /// <summary>
        /// Moves to the next word. Returns the word text,
        /// or null if at end of line (caller should announce boundary).
        /// When reading forward, start with the first word.
        /// </summary>
        public string WordRight() => Within(_cursor.WordRight);

        /// <summary>
        /// Moves to the previous character and describes it, with "cap" before a capital.
        /// From a word, starts at its last character. Returns null at the beginning of the line.
        /// </summary>
        public string CharacterLeft() => Within(_cursor.CharacterLeft);

        /// <summary>
        /// Moves to the next character and describes it, with "cap" before a capital.
        /// From a word, starts at its first character. Returns null at the end of the line.
        /// </summary>
        public string CharacterRight() => Within(_cursor.CharacterRight);

        /// <summary>Jump to a line, dropping any previous word selection.</summary>
        public void GoToLine(int index)
        {
            if (!_isActive) return;
            _lineIndex = Math.Max(0, Math.Min(index, _lines.Length - 1));
            _cursor.Reset(ReviewCursor.Unit.Line);
            SpellHandler.Offer(GetCurrentLineText());
        }

        /// <summary>
        /// Returns text suitable for copying or spelling: the current word after a word or
        /// character move, the current line otherwise. Returns null if nothing to copy.
        /// </summary>
        public string CopyText()
        {
            if (!_isActive || _lines.Length == 0) return null;
            return _cursor.Current(GetCurrentLineText());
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
            _cursor.Reset(ReviewCursor.Unit.None);
            _isActive = false;
        }

        #endregion

        #region Private Methods

        private string MoveLine(int step)
        {
            if (!_isActive || _lines.Length == 0) return null;
            int target = _lineIndex + step;
            if (target < 0 || target >= _lines.Length)
            {
                SpellHandler.Offer(CopyText());
                return null; // At a boundary
            }
            _lineIndex = target;
            _cursor.Reset(ReviewCursor.Unit.Line);
            string line = GetCurrentLineText();
            SpellHandler.Offer(line);
            return line;
        }

        private string Within(Func<string, string> move)
        {
            if (!_isActive || _lines.Length == 0) return null;
            string line = GetCurrentLineText();
            string result = move(line);
            SpellHandler.Offer(_cursor.Current(line));
            return result;
        }

        #endregion
    }
}
