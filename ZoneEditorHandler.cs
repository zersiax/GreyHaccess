using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UI.Dialogs;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GreyHaccess
{
    internal static class ZoneEditorHandler
    {
        private static readonly FieldInfo Working = AccessTools.Field(typeof(WindowZoneEditor), "workingCopy");
        private static readonly FieldInfo Selected = AccessTools.Field(typeof(WindowZoneEditor), "selectedNode");
        private static readonly FieldInfo EditingArea = AccessTools.Field(typeof(WindowZoneEditor), "editingArea");
        private static readonly MethodInfo Select = AccessTools.Method(typeof(WindowZoneEditor), "SelectZone");
        private static readonly MethodInfo Resize = AccessTools.Method(typeof(WindowZoneEditor), "SetSplitRatio");
        private static int _level;
        private static WindowZoneLayout _delete;

        internal static void Reset()
        {
            _level = 0;
            _delete = null;
        }

        // Match the native numbering and retain the ancestor splitters for nested layouts.
        private static bool Visit(WindowZoneNode node, WindowZoneNode selected, List<WindowZoneNode> zones,
            List<WindowZoneNode> ancestors)
        {
            if (node.IsZone)
            {
                zones.Add(node);
                return node == selected;
            }
            bool first = Visit(node.first, selected, zones, ancestors);
            bool second = Visit(node.second, selected, zones, ancestors);
            if (!first && !second) return false;
            ancestors.Add(node);
            return true;
        }

        private static string Label(Selectable item)
        {
            if (item.name == "Save") return Loc.Get("zone_save");
            if (item.name == "Cancel") return Loc.Get("zone_cancel");
            if (item.name == "RemoveZone") return Loc.Get("zone_remove");
            if (item.name == "DeleteLayout") return Loc.Get("zone_delete_action");
            if (item is TMP_InputField) return Loc.Get("zone_name");
            if (item is TMP_Dropdown) return Loc.Get("zone_layout");
            if (item.name == "SplitVertical") return Loc.Get("zone_vertical");
            if (item.name == "SplitHorizontal") return Loc.Get("zone_horizontal");
            return null;
        }

        private static void Read(WindowZoneEditor editor, WindowZoneLayout layout, bool all)
        {
            var zones = new List<WindowZoneNode>();
            var ancestors = new List<WindowZoneNode>();
            var current = (WindowZoneNode)Selected.GetValue(editor);
            Visit(layout.root, current, zones, ancestors);
            int index = zones.IndexOf(current);
            if (index < 0) return;
            Rect area = (Rect)EditingArea.GetValue(editor);
            if (area.width <= 0 || area.height <= 0) return;
            var bounds = layout.GetZoneRects(area);
            string Zone(int number)
            {
                var rect = bounds[number];
                return Loc.Get("zone_area", number + 1, zones.Count,
                    Mathf.RoundToInt((rect.xMin - area.xMin) * 100f / area.width),
                    Mathf.RoundToInt((area.yMax - rect.yMax) * 100f / area.height),
                    Mathf.RoundToInt(rect.width * 100f / area.width),
                    Mathf.RoundToInt(rect.height * 100f / area.height));
            }
            var parts = new List<string> { PanelControls.Clean(layout.name) };
            if (all) for (int i = 0; i < bounds.Count; ++i) parts.Add(Zone(i));
            else
            {
                parts.Add(Zone(index));
                if (ancestors.Count != 0)
                {
                    _level = Mathf.Clamp(_level, 0, ancestors.Count - 1);
                    var split = ancestors[_level];
                    parts.Add(Loc.Get(split.type == WindowZoneNodeType.Vertical ? "zone_left" : "zone_top",
                        _level + 1, ancestors.Count, Mathf.RoundToInt(100f * split.ratio)));
                }
            }
            ScreenReader.Say(string.Join(". ", parts));
        }

        internal static void Update(WindowZoneEditor editor, bool opening, bool key)
        {
            if (!key && !opening) return;
            if (!(Working?.GetValue(editor) is WindowZoneLayoutCollection layouts) ||
                layouts.layouts.Count == 0 || Selected == null || EditingArea == null || Select == null || Resize == null)
            {
                if (key) ScreenReader.Say(Loc.Get("zone_unavailable"));
                return;
            }
            var layout = layouts.ActiveLayout;
            var root = PanelControls.Content(editor);
            var events = EventSystem.current;
            var selected = events?.currentSelectedGameObject?.GetComponent<Selectable>();
            if (!WindowControls.Available(selected) || !PanelControls.Visible(selected, root)) selected = null;
            if (opening && !key)
            {
                Read(editor, layout, false);
                ScreenReader.SayQueued(Loc.Get("zone_intro"));
                return;
            }
            bool deleting = selected is Button && selected.name == "DeleteLayout";
            if (_delete != null && (!deleting || !WindowControls.Activate))
            {
                Reset();
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    ScreenReader.Say(Loc.Get("dialog_cancelled"));
                    return;
                }
            }
            if (Input.GetKeyDown(KeyCode.F5) && !Main.ShiftHeld) { Read(editor, layout, true); return; }
            bool cycle = Input.GetKeyDown(KeyCode.F6);
            if (cycle || selected == null && (WindowControls.Step || WindowControls.Horizontal != 0 || Input.GetKeyDown(KeyCode.F2)))
            {
                var zones = new List<WindowZoneNode>();
                var ancestors = new List<WindowZoneNode>();
                var node = (WindowZoneNode)Selected.GetValue(editor);
                Visit(layout.root, node, zones, ancestors);
                if (cycle || Input.GetKeyDown(KeyCode.Home) || Input.GetKeyDown(KeyCode.End))
                {
                    Reset();
                    PanelControls.Reset();
                    events?.SetSelectedGameObject(null);
                    int index = zones.IndexOf(node);
                    index = cycle ? WindowControls.Next(index, zones.Count, Main.ShiftHeld) : WindowControls.Move(index, zones.Count);
                    Select.Invoke(editor, new object[] { zones[index] });
                }
                else if (ancestors.Count > 0)
                {
                    if (Input.GetKeyDown(KeyCode.UpArrow)) ++_level;
                    if (Input.GetKeyDown(KeyCode.DownArrow)) --_level;
                    _level = Mathf.Clamp(_level, 0, ancestors.Count - 1);
                    if (WindowControls.Horizontal != 0)
                    {
                        var divider = ancestors[_level];
                        Resize.Invoke(editor, new object[] { divider, divider.ratio + .05f * WindowControls.Horizontal });
                    }
                }
                Read(editor, layout, false);
                return;
            }
            if (deleting && !opening && WindowControls.Activate && (_delete != layout || !Main.EnterPressed))
            {
                _delete = layout;
                ScreenReader.Say(Loc.Get("zone_delete", PanelControls.Clean(layout.name)));
                return;
            }
            bool activated = !opening && WindowControls.Activate && selected is Button;
            PanelControls.Update(root, opening, key, Label);
            if (activated)
            {
                Reset();
                if (editor != null && editor.gameObject.activeInHierarchy && selected != null &&
                    selected.name != "Save" && selected.name != "Cancel") Read(editor, layouts.ActiveLayout, false);
            }
        }
    }
}
