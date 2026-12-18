using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GreyHaccess
{
    /// <summary>Keyboard access to the actual enabled controls in a window or subpanel.</summary>
    internal static class WindowControls
    {
        internal static bool Activate => Main.EnterPressed || Input.GetKeyDown(KeyCode.Space);
        internal static bool Read => Input.GetKeyDown(KeyCode.F2) || Input.GetKeyDown(KeyCode.F5);
        internal static bool Step => Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow) ||
            Input.GetKeyDown(KeyCode.Home) || Input.GetKeyDown(KeyCode.End);
        internal static int Horizontal => Input.GetKeyDown(KeyCode.LeftArrow) ? -1 :
            Input.GetKeyDown(KeyCode.RightArrow) ? 1 : 0;
        internal static bool HasKey => Activate || Read || Step || Horizontal != 0 ||
            Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.Escape);

        internal static int Move(int index, int count)
        {
            if (count < 1) return -1;
            if (Input.GetKeyDown(KeyCode.Home)) return 0;
            if (Input.GetKeyDown(KeyCode.End)) return count - 1;
            if (Input.GetKeyDown(KeyCode.Tab)) return Next(index, count, Main.ShiftHeld);
            if (Input.GetKeyDown(KeyCode.UpArrow)) return index < 0 ? count - 1 : Mathf.Max(0, index - 1);
            if (Input.GetKeyDown(KeyCode.DownArrow)) return Mathf.Min(count - 1, index + 1);
            return index;
        }

        internal static string Visible(TMP_Text label) => label != null && label.isActiveAndEnabled
            ? ScreenReader.PlainText((label.text ?? "").CensorAddress()).Trim() : "";

        internal static string Label(Selectable item)
        {
            if (item == null || item is TMP_InputField) return "";
            string value = Visible(item.GetComponentInChildren<TMP_Text>());
            if (!string.IsNullOrWhiteSpace(value)) return value;
            return item.GetComponentInChildren<Text>()?.text?.Trim() ?? "";
        }

        internal static bool Available(Selectable control) =>
            control != null && control.isActiveAndEnabled && control.IsInteractable();

        internal static void Add(List<Selectable> controls, Selectable control)
        {
            if (Available(control)) controls.Add(control);
        }

        // Serialized callback names are stable across translations. A label or
        // an arbitrary first button could select the wrong action.
        internal static Button FindButton(Transform root, string action)
        {
            if (root == null) return null;
            foreach (var button in root.GetComponentsInChildren<Button>(true))
                if (Invokes(button, action)) return button;
            return null;
        }

        internal static bool Invokes(Button button, string action)
        {
            var click = button.onClick;
            for (int i = 0; i < click.GetPersistentEventCount(); i++)
                if (click.GetPersistentMethodName(i) == action) return true;
            return false;
        }

        internal static int Selection(List<Selectable> controls)
        {
            var selected = EventSystem.current?.currentSelectedGameObject;
            if (selected == null) return -1;
            return controls.FindIndex(control => control.gameObject == selected);
        }

        internal static int Next(int index, int count, bool reverse)
        {
            if (count == 0) return -1;
            if (index < 0) return reverse ? count - 1 : 0;
            return (index + (reverse ? -1 : 1) + count) % count;
        }

        internal static bool Selecting { get; private set; }

        internal static void Select(Selectable item)
        {
            if (!Available(item)) return;
            bool previous = Selecting;
            Selecting = true;
            try
            {
                item.Select();
                if (item is TMP_InputField input) input.ActivateInputField();
            }
            finally { Selecting = previous; }
        }
    }
}
