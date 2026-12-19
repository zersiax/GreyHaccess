using System.Collections.Generic;
using System.Globalization;

namespace GreyHaccess
{
    /// <summary>
    /// Names single characters the way a screen reader does when it moves by character:
    /// capitals get "cap" before them and whitespace is named. Other symbols are left
    /// to the screen reader. Returns strings only; callers speak them.
    /// </summary>
    public static class Spelling
    {
        /// <summary>Describes one text element, such as a letter, a surrogate pair or a space.</summary>
        public static string Character(string element)
        {
            switch (element)
            {
                case null: case "": return Loc.Get("field_blank");
                case " ": return Loc.Get("editor_space");
                case "\t": return Loc.Get("editor_tab");
                case "\v": case "\r": case "\n": case "\r\n": return Loc.Get("field_newline");
            }
            // Passwords and hashes in the game are case-sensitive. Plain speech loses the case of a single letter.
            return char.IsUpper(element, 0) ? Loc.Get("char_cap", element) : element;
        }

        /// <summary>Describes the text element that starts at, or contains, a UTF-16 index.</summary>
        public static string CharacterAt(string text, int index)
        {
            if (index > 0 && char.IsLowSurrogate(text[index]) && char.IsHighSurrogate(text[index - 1])) index--;
            return Character(StringInfo.GetNextTextElement(text, index));
        }

        /// <summary>Describes every text element of a string in order, for spelling it out.</summary>
        public static List<string> Pieces(string text)
        {
            var pieces = new List<string>();
            var elements = StringInfo.GetTextElementEnumerator(text ?? "");
            while (elements.MoveNext()) pieces.Add(Character(elements.GetTextElement()));
            return pieces;
        }
    }
}
