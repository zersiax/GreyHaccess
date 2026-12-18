using System.Collections.Generic;
using System.Reflection;
using Fichas;
using HarmonyLib;
using MelonLoader;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GreyHaccess
{
    /// <summary>Student, police and employee records, and the hiring window that is built on the same screen.</summary>
    internal static class RecordHandler
    {
        private static readonly FieldInfo ContentField = AccessTools.Field(typeof(FichaViewer), "contentFichas");
        private static readonly FieldInfo IndexField = AccessTools.Field(typeof(FichaViewer), "currentIndexFicha");
        private static readonly FieldInfo JobsField = AccessTools.Field(typeof(EmployeesTooltip), "openJobs");

        // The window whose rows were rebuilt. The old rows stay in the hierarchy until that frame ends.
        private static FichaViewer _rebuilt;
        private static int _rebuiltFrame, _row, _charges, _newFrame;
        private static bool _intro, _waiting, _paging;
        private static string _person;
        private static Transform _newRow;

        internal static void Register(HarmonyLib.Harmony harmony)
        {
            try
            {
                var rebuilt = new HarmonyMethod(typeof(RecordHandler), nameof(Rebuilt));
                harmony.Patch(AccessTools.DeclaredMethod(typeof(FichaViewer), "CrearListaItems"), postfix: rebuilt);
                harmony.Patch(AccessTools.DeclaredMethod(typeof(HireViewer), "CrearListaItems"), postfix: rebuilt);
                harmony.Patch(AccessTools.DeclaredMethod(typeof(HireViewer), "ClearCandidates"), postfix: rebuilt);
                harmony.Patch(AccessTools.DeclaredMethod(typeof(FichaViewer), nameof(FichaViewer.OnAddCharge)),
                    postfix: new HarmonyMethod(typeof(RecordHandler), nameof(ChargeAdded)));
            }
            catch (System.Exception ex) { MelonLogger.Error($"RecordHandler.Register failed: {ex.Message}"); }
        }

        private static void Rebuilt(FichaViewer __instance)
        {
            _rebuilt = __instance;
            _rebuiltFrame = Time.frameCount;
            _newRow = null;
            AppWindowHandler.CheckSoon();
        }

        // The new row fills its list of crimes on the next frame.
        private static void ChargeAdded(FichaViewer __instance)
        {
            var rows = __instance.contenidoFicha.GetComponentsInChildren<ItemAddDelito>();
            if (rows.Length == 0) return;
            _newRow = rows[rows.Length - 1].transform;
            _newFrame = Time.frameCount;
            AppWindowHandler.CheckSoon();
        }

        /// <summary>Keys for this window that other windows don't use.</summary>
        internal static bool ExtraKey => !Main.AltHeld && (Main.ControlHeld ? !Main.ShiftHeld && Input.GetKeyDown(KeyCode.S) :
            Input.GetKeyDown(KeyCode.PageDown) || Input.GetKeyDown(KeyCode.PageUp) ||
            (Input.GetKeyDown(KeyCode.Delete) && !Main.EditingText));

        #region Rows

        private static string Crime(ItemDelito charge) => PanelControls.Clean(charge.GetComponentInChildren<TMP_Text>()?.text);

        private static string Subject(ItemAsignatura grade) =>
            PanelControls.Clean(grade.GetComponent<TMP_Text>()?.text).TrimEnd(':');

        private static string Value(TMP_InputField field)
        {
            string value = PanelControls.Clean(field?.text);
            return value.Length > 0 ? value : Loc.Get("panel_blank");
        }

        // The portrait, spacers and column titles give no text here.
        private static string Describe(Transform row)
        {
            var grade = row.GetComponent<ItemAsignatura>();
            if (grade != null) return Loc.Get("record_grade", Subject(grade), Value(row.GetComponentInChildren<TMP_InputField>()));
            var charge = row.GetComponent<ItemDelito>();
            if (charge != null) return Loc.Get("record_charge", Crime(charge), Value(charge.year));
            if (row.GetComponent<ItemAddDelito>() != null)
            {
                var menu = row.GetComponentInChildren<Dropdown>();
                string crime = menu != null && menu.value < menu.options.Count ? PanelControls.Clean(menu.options[menu.value].text) : "";
                return Loc.Get("record_new_row", crime, Value(row.GetComponentInChildren<TMP_InputField>()));
            }
            var heading = row.GetComponent<LabelCharges>();
            if (heading != null)
                return heading.addChargeButton == null ? "" : Loc.Get(WindowControls.Available(heading.addChargeButton) ?
                    "record_charges_add" : "record_charges", row.parent.GetComponentsInChildren<ItemDelito>().Length);
            var employee = row.GetComponent<ItemEmployee>();
            if (employee != null)
                return Loc.Get("record_detail", PanelControls.Clean(employee.label?.text), PanelControls.Clean(employee.record?.text));
            return PanelControls.Clean(row.GetComponent<TMP_Text>()?.text);
        }

        private static List<Transform> Rows(FichaViewer window)
        {
            var rows = new List<Transform>();
            foreach (Transform row in window.contenidoFicha)
                if (row.gameObject.activeInHierarchy && Describe(row).Length > 0) rows.Add(row);
            return rows;
        }

        #endregion

        #region Announcements

        private static List<Ficha> People(FichaViewer window, out int index)
        {
            index = IndexField?.GetValue(window) as int? ?? -1;
            return (ContentField?.GetValue(window) as ContentFichas)?.fichas ?? new List<Ficha>();
        }

        private static string Position(FichaViewer window, List<Transform> rows)
        {
            var people = People(window, out int index);
            return Loc.Get("record_position", Describe(rows[0]), index + 1, people.Count);
        }

        private static void Announce(FichaViewer window)
        {
            bool paging = _paging;
            _paging = false;
            _rebuilt = null;
            var rows = Rows(window);
            if (rows.Count == 0)
            {
                AnnounceEmpty(window as HireViewer);
                return;
            }
            var people = People(window, out int index);
            string person = index >= 0 && index < people.Count ? people[index].idPersona : null;
            int charges = window.contenidoFicha.GetComponentsInChildren<ItemDelito>().Length;
            // A new list of candidates can start with the same person, and is always announced.
            if (person == _person && !_intro && !(window is HireViewer))
            {
                // Removing a charge and saving both rebuild the same person. Saving has its own message.
                if (charges < _charges) ScreenReader.Say(Loc.Get("record_removed", charges));
                _charges = charges;
                return;
            }
            string text = Position(window, rows);
            if (_intro && !(window is HireViewer) && window.titleBadge != null)
            {
                string title = PanelControls.Clean(window.titleBadge.text).ToLowerInvariant();
                if (title.Length > 0) text = Loc.Get("record_intro", char.ToUpperInvariant(title[0]) + title.Substring(1), text);
            }
            _person = person;
            _charges = charges;
            _row = 0;
            _intro = false;
            if (paging) ScreenReader.Say(text);
            else ScreenReader.SayQueued(text);
        }

        // Records arrive from the server after the window opens. Hiring can stay empty.
        private static void AnnounceEmpty(HireViewer hiring)
        {
            string text = null;
            if (_intro && !_waiting) text = Loc.Get(hiring != null ? "hire_intro" : "record_loading");
            else if (hiring != null)
                text = hiring.panelLoad.activeInHierarchy ? PanelControls.Text(hiring.panelLoad.transform) : Loc.Get("hire_none");
            _waiting = true;
            _person = null;
            if (hiring != null) _intro = false;
            if (!string.IsNullOrEmpty(text)) ScreenReader.SayQueued(text);
        }

        private static void ReadAll(FichaViewer window, List<Transform> rows)
        {
            if (rows.Count == 0)
            {
                ScreenReader.Say(Loc.Get("record_none"));
                return;
            }
            var lines = new List<string> { Position(window, rows) };
            for (int i = 1; i < rows.Count; i++) lines.Add(Describe(rows[i]));
            // The game shows open positions only while the mouse is over a warning icon.
            if (window.tooltip != null && window.tooltip.gameObject.activeInHierarchy &&
                JobsField?.GetValue(window.tooltip) is Dictionary<JobRole, int> jobs && jobs.Count > 0)
            {
                var open = new List<string>();
                foreach (var job in jobs) open.Add(job.Key.ToString().Replace("_", " ") + (job.Value > 1 ? " x" + job.Value : ""));
                lines.Add(Loc.Get("record_jobs", string.Join(", ", open)));
            }
            if (window.ipInfo != null && window.ipInfo.isActiveAndEnabled) lines.Add(PanelControls.Clean(window.ipInfo.text));
            ScreenReader.Say(string.Join(". ", lines));
        }

        #endregion

        #region Controls

        // A click on a detail copies it, and the pencil icons only focus the field beside them.
        // Enter on a line already does both.
        private static bool IsControl(Transform item)
        {
            var button = item.GetComponent<Button>();
            return button == null || (!WindowControls.Invokes(button, nameof(FichaViewer.OnCopyNpcInfo)) &&
                !WindowControls.Invokes(button, nameof(ItemDelito.OnSelectValue)));
        }

        private static string Label(Selectable item)
        {
            var window = DesktopHandler.Owner(item) as FichaViewer;
            if (window == null) return null;
            if (item is Button button)
            {
                if (item == window.prevFicha) return Loc.Get("record_prev");
                if (item == window.nextFicha) return Loc.Get("record_next");
                if (item == window.saveButton) return Loc.Get("record_save");
                if (item == window.deleteButton) return Loc.Get("record_delete");
                if (WindowControls.Invokes(button, nameof(FichaViewer.OnSettings))) return Loc.Get("record_settings");
                if (WindowControls.Invokes(button, nameof(LabelCharges.OnAddCharge))) return Loc.Get("record_add");
                return WindowControls.Invokes(button, nameof(ItemDelito.OnDeleteItem))
                    ? Loc.Get("record_remove", Crime(item.GetComponentInParent<ItemDelito>())) : null;
            }
            if (window is HireViewer hiring)
                return item == hiring.dropComp ? Loc.Get("hire_company") : item == hiring.dropJobs ? Loc.Get("hire_job") : null;
            var grade = item.GetComponentInParent<ItemAsignatura>();
            if (grade != null) return Loc.Get("record_grade_field", Subject(grade));
            var charge = item.GetComponentInParent<ItemDelito>();
            if (charge != null) return Loc.Get("record_year", Crime(charge));
            if (item.GetComponentInParent<ItemAddDelito>() == null) return null;
            return item is TMP_InputField ? Loc.Get("record_year", Loc.Get("record_new")) : Loc.Get("record_new");
        }

        private static string SettingsLabel(Selectable item)
        {
            var window = DesktopHandler.Owner(item) as FichaConfigUI;
            return window == null ? null : item == window.ipAddress ? Loc.Get("record_ip") :
                item == window.port ? Loc.Get("record_port") : null;
        }

        /// <summary>The small window that sets the address of the record database.</summary>
        internal static void Settings(FichaConfigUI window, bool opening, bool key) =>
            PanelControls.Update(PanelControls.Content(window), opening, key, SettingsLabel, null, Loc.Get("record_settings_intro"));

        private static void Edit(Selectable item)
        {
            PanelControls.Reset();
            WindowControls.Select(item);
            ScreenReader.Say(PanelControls.Describe(item, Label));
        }

        // Enter on a line does what a click there does.
        private static void Open(Transform row)
        {
            var heading = row.GetComponent<LabelCharges>();
            if (heading != null)
            {
                Click(heading.addChargeButton, "record_new_pending");
                return;
            }
            var field = row.GetComponentInChildren<TMP_InputField>();
            if (WindowControls.Available(field)) Edit(field);
            else if (row.TryGetComponent<Button>(out var copy) && WindowControls.Available(copy)) copy.onClick.Invoke();
            else ScreenReader.Say(Describe(row));
        }

        private static bool Click(Button button, string unavailable)
        {
            bool available = WindowControls.Available(button);
            if (available) button.onClick.Invoke();
            else ScreenReader.Say(Loc.Get(unavailable));
            return available;
        }

        #endregion

        internal static void Update(FichaViewer window, bool opening, bool key)
        {
            if (opening)
            {
                _intro = true;
                _waiting = _paging = false;
                _person = null;
                _row = 0;
            }
            if (_rebuilt == window && Time.frameCount == _rebuiltFrame) AppWindowHandler.CheckSoon();
            else if (_rebuilt == window || (_intro && (!_waiting || Rows(window).Count > 0))) Announce(window);

            if (_newRow != null && Time.frameCount == _newFrame) AppWindowHandler.CheckSoon();
            else if (_newRow != null)
            {
                var added = _newRow;
                _newRow = null;
                if (added.IsChildOf(window.contenidoFicha))
                {
                    _row = Mathf.Max(0, Rows(window).IndexOf(added));
                    // The year comes before the list of crimes on the Tab path.
                    Edit(added.GetComponentInChildren<TMP_InputField>());
                }
            }
            if (!key) return;

            if (Main.ControlHeld)
            {
                Click(window.saveButton, "record_no_save");
                return;
            }
            var rows = Rows(window);
            if (Input.GetKeyDown(KeyCode.PageDown) || Input.GetKeyDown(KeyCode.PageUp))
            {
                bool next = Input.GetKeyDown(KeyCode.PageDown);
                _paging = Click(next ? window.nextFicha : window.prevFicha,
                    rows.Count == 0 ? "record_none" : next ? "record_last" : "record_first");
                return;
            }

            var selected = EventSystem.current?.currentSelectedGameObject;
            if (selected != null && (!selected.activeInHierarchy || DesktopHandler.Owner(selected.transform) != window)) selected = null;
            int focused = selected == null ? -1 : rows.FindIndex(row => selected.transform.IsChildOf(row));
            if (focused >= 0) _row = focused;
            _row = Mathf.Clamp(_row, 0, Mathf.Max(0, rows.Count - 1));

            if (Input.GetKeyDown(KeyCode.Delete))
            {
                var charge = rows.Count > 0 ? rows[_row].GetComponent<ItemDelito>() : null;
                Click(charge == null ? null : WindowControls.FindButton(charge.transform, nameof(ItemDelito.OnDeleteItem)), "record_no_remove");
                return;
            }
            if (Input.GetKeyDown(KeyCode.F5) && !Main.ShiftHeld)
            {
                ReadAll(window, rows);
                return;
            }
            bool step = Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow) ||
                (WindowControls.Step && !Main.EditingText);
            if (!step && (selected != null || (!Input.GetKeyDown(KeyCode.F2) && !WindowControls.Activate)))
            {
                PanelControls.Update(PanelControls.Content(window), false, true, Label, IsControl);
                return;
            }
            if (rows.Count == 0)
            {
                ScreenReader.Say(Loc.Get("record_none"));
                return;
            }
            if (step)
            {
                PanelControls.Reset();
                if (selected != null) EventSystem.current.SetSelectedGameObject(null);
                _row = WindowControls.Move(_row, rows.Count);
            }
            else if (WindowControls.Activate)
            {
                Open(rows[_row]);
                return;
            }
            ScreenReader.Say(Loc.Get("dialog_control", Describe(rows[_row]), _row + 1, rows.Count));
        }
    }
}
