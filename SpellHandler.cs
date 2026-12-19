using UnityEngine;

namespace GreyHaccess
{
    /// <summary>
    /// F2 pressed twice quickly spells the current item, as a screen reader's read-current key
    /// does when pressed twice. Review moves and F2 readers offer what to spell. Any other key
    /// withdraws the offer, so it always belongs to the last thing the player did.
    /// </summary>
    internal static class SpellHandler
    {
        // The interval screen readers use to recognise a repeated key.
        private const float RepeatSeconds = 0.5f;
        private static string _offer;
        private static float _lastF2 = -1f;
        private static bool _lastShift;

        /// <summary>Sets what a following second F2 spells. Called by review moves and F2 readers.</summary>
        internal static void Offer(string text) => _offer = text;

        /// <summary>
        /// Runs before every other key handler. Returns true when the key was a second F2 and
        /// something was spelled, so nothing else reads the item again.
        /// </summary>
        internal static bool Update()
        {
            bool f2 = Input.GetKeyDown(KeyCode.F2) && !Main.ControlHeld && !Main.AltHeld;
            if (!f2)
            {
                if (Input.anyKeyDown)
                {
                    _offer = null;
                    _lastF2 = -1f;
                }
                return false;
            }
            float now = Time.realtimeSinceStartup;
            bool shift = Main.ShiftHeld;
            bool twice = _lastF2 >= 0f && now - _lastF2 <= RepeatSeconds && shift == _lastShift;
            _lastF2 = now;
            _lastShift = shift;
            if (!twice) return false;
            // A focused text field spells its line or selection, whatever the window's F2 read first.
            string text = _offer ?? FormFieldHandler.SpellTarget();
            if (text == null) return false;
            // A third press reads normally again.
            _lastF2 = -1f;
            DebugLogger.LogInput("F2 twice", "Spell");
            if (text.Trim().Length == 0) ScreenReader.Say(Loc.Get("field_blank"));
            else ScreenReader.Spell(Spelling.Pieces(text), text);
            return true;
        }
    }
}
