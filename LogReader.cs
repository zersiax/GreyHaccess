using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace GreyHaccess
{
    /// <summary>Review visible log data without changing native row selection.</summary>
    internal static class LogReader
    {
        private const int PageSize = 20;
        private sealed class Position
        {
            public object First;
            public int Index;
            public int Count;
        }
        private static readonly ConditionalWeakTable<LogWindow, Position> Positions =
            new ConditionalWeakTable<LogWindow, Position>();

        internal static bool ExtraKey => !Main.AltHeld && !Main.ShiftHeld &&
            (Main.ControlHeld ? Input.GetKeyDown(KeyCode.O) :
            Input.GetKeyDown(KeyCode.PageDown) || Input.GetKeyDown(KeyCode.PageUp));

        internal static void Update(LogWindow window, bool opening, bool key)
        {
            if (key && Main.ControlHeld && Input.GetKeyDown(KeyCode.O))
            {
                var load = WindowControls.FindButton(window.transform, nameof(LogWindow.Load));
                if (WindowControls.Available(load)) load.onClick.Invoke();
                else ScreenReader.Say(Loc.Get("log_picker_unavailable"));
                return;
            }
            bool chat = window.panelChatLog.activeInHierarchy;
            var rows = chat || !window.panelSystemLog.activeInHierarchy || window.msgNoLogOpen.activeInHierarchy ||
                window.msgEmpty.activeInHierarchy ? null : window.GetComponent<ScrollerController>()?.GetScrollerData();
            var messages = chat && window.chatListAdapter != null ? window.chatListAdapter.Data : null;
            int count = messages?.Count ?? rows?.Count ?? 0;
            object first = count == 0 ? null : chat ? (object)messages[0] : rows[0];
            var position = Positions.GetOrCreateValue(window);
            bool changed = first != position.First || count != position.Count;
            if (first != position.First) position.Index = 0;
            position.First = first;
            position.Count = count;
            if (!opening && !changed && !key) return;
            if (count == 0)
            {
                ScreenReader.Say(Loc.Get(!chat && window.msgNoLogOpen.activeInHierarchy ? "log_closed" : "log_empty"));
                return;
            }
            int index = Mathf.Clamp(position.Index, 0, count - 1);
            if (key)
            {
                if (WindowControls.Step) index = WindowControls.Move(index, count);
                else if (Input.GetKeyDown(KeyCode.PageUp)) index = Mathf.Max(0, index - PageSize);
                else if (Input.GetKeyDown(KeyCode.PageDown)) index = Mathf.Min(count - 1, index + PageSize);
                else if (!WindowControls.Read) return;
            }
            position.Index = index;
            string Entry(int i)
            {
                if (chat) return Loc.Get("chat_line", PanelControls.Clean(messages[i].npcName),
                    PanelControls.Clean(messages[i].message));
                var row = rows[i];
                return Loc.Get("log_columns", WindowControls.Visible(window.labelDate), PanelControls.Clean(row.panelDate),
                    WindowControls.Visible(window.labelAction), PanelControls.Clean(row.panelAction),
                    WindowControls.Visible(window.labelAddress), PanelControls.Clean(row.panelAddress));
            }
            if (key && Input.GetKeyDown(KeyCode.F5))
            {
                var page = new List<string>();
                int last = Mathf.Min(count, index + PageSize);
                for (int i = index; i < last; ++i) page.Add(Entry(i));
                ScreenReader.Say(Loc.Get("log_page", index + 1, last, count, string.Join(". ", page)));
            }
            else
            {
                var content = Loc.Get("dialog_control", Entry(index), index + 1, count);
                if (key) ScreenReader.Say(content);
                else ScreenReader.SayQueued(Loc.Get("log_intro", content));
            }
        }
    }
}
