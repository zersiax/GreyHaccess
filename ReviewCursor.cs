using System.Collections.Generic;
using System.Globalization;

namespace GreyHaccess
{
    /// <summary>
    /// Word and character position within one line of reviewed text, shared by every review mode.
    /// Word moves enter a line at its first or last word. Character moves enter the current word,
    /// or the line, at its first or last character. Words are separated by spaces and tabs.
    /// Callers pass the current line on every call, so a line that changes stays safe.
    /// </summary>
    public sealed class ReviewCursor
    {
        /// <summary>The unit of the last review move.</summary>
        public enum Unit
        {
            /// <summary>Nothing reviewed yet.</summary>
            None,
            /// <summary>Moved by line, or jumped to a line.</summary>
            Line,
            /// <summary>Moved by word.</summary>
            Word,
            /// <summary>Moved by character.</summary>
            Character
        }

        private struct Span
        {
            internal int Start, End;
        }

        private Unit _unit;
        private int _word;
        private int _element;

        /// <summary>The unit of the last move.</summary>
        public Unit LastUnit => _unit;

        /// <summary>Places the cursor on a whole line, with no word or character selected.</summary>
        public void Reset(Unit unit)
        {
            _unit = unit;
            _word = 0;
            _element = 0;
        }

        /// <summary>Moves to the previous word. Null at the start of the line, empty for a blank line.</summary>
        public string WordLeft(string line) => MoveWord(line, -1);

        /// <summary>Moves to the next word. Null at the end of the line, empty for a blank line.</summary>
        public string WordRight(string line) => MoveWord(line, 1);

        /// <summary>Moves to the previous character and describes it. Null at the start of the line, empty for a blank line.</summary>
        public string CharacterLeft(string line) => MoveCharacter(line, -1);

        /// <summary>Moves to the next character and describes it. Null at the end of the line, empty for a blank line.</summary>
        public string CharacterRight(string line) => MoveCharacter(line, 1);

        /// <summary>
        /// The current word after a word or character move, otherwise the line. A character
        /// between words gives the line. Null for a blank line.
        /// </summary>
        public string Current(string line)
        {
            line = line ?? "";
            var words = Words(line);
            if (words.Count > 0 && _unit == Unit.Word)
                return Text(line, words[Clamp(_word, words.Count)]);
            if (words.Count > 0 && _unit == Unit.Character)
            {
                int[] starts = StringInfo.ParseCombiningCharacters(line);
                int found = WordAt(words, starts[Clamp(_element, starts.Length)]);
                if (found >= 0) return Text(line, words[found]);
            }
            return line.Length == 0 ? null : line;
        }

        private string MoveWord(string line, int step)
        {
            line = line ?? "";
            var words = Words(line);
            if (words.Count == 0) return "";
            int target;
            if (_unit == Unit.Word) target = Clamp(_word, words.Count) + step;
            else if (_unit == Unit.Character)
            {
                int[] starts = StringInfo.ParseCombiningCharacters(line);
                int at = starts[Clamp(_element, starts.Length)];
                int next = words.FindIndex(word => word.Start > at);
                if (next < 0) next = words.Count;
                // From inside a word, or from the space after it, the previous word is the one before it.
                int inside = WordAt(words, at);
                target = step > 0 ? next : (inside >= 0 ? inside : next) - 1;
            }
            else target = step > 0 ? 0 : words.Count - 1;
            if (target < 0 || target >= words.Count) return null;
            _unit = Unit.Word;
            _word = target;
            return Text(line, words[target]);
        }

        private string MoveCharacter(string line, int step)
        {
            line = line ?? "";
            int[] starts = StringInfo.ParseCombiningCharacters(line);
            if (starts.Length == 0) return "";
            int target;
            if (_unit == Unit.Character) target = Clamp(_element, starts.Length) + step;
            else
            {
                var words = Words(line);
                if (_unit == Unit.Word && words.Count > 0)
                {
                    var word = words[Clamp(_word, words.Count)];
                    target = ElementAt(starts, step > 0 ? word.Start : word.End - 1);
                }
                else target = step > 0 ? 0 : starts.Length - 1;
            }
            if (target < 0 || target >= starts.Length) return null;
            _unit = Unit.Character;
            _element = target;
            return Spelling.Character(StringInfo.GetNextTextElement(line, starts[target]));
        }

        private static List<Span> Words(string line)
        {
            var words = new List<Span>();
            int start = -1;
            for (int i = 0; i <= line.Length; i++)
            {
                bool gap = i == line.Length || line[i] == ' ' || line[i] == '\t';
                if (!gap && start < 0) start = i;
                else if (gap && start >= 0)
                {
                    words.Add(new Span { Start = start, End = i });
                    start = -1;
                }
            }
            return words;
        }

        private static int WordAt(List<Span> words, int index) =>
            words.FindIndex(word => word.Start <= index && index < word.End);

        // The element that contains a UTF-16 index.
        private static int ElementAt(int[] starts, int index)
        {
            int element = 0;
            while (element + 1 < starts.Length && starts[element + 1] <= index) element++;
            return element;
        }

        private static string Text(string line, Span word) => line.Substring(word.Start, word.End - word.Start);

        private static int Clamp(int value, int count) => value < 0 ? 0 : value >= count ? count - 1 : value;
    }
}
