using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using HarmonyLib;
using MelonLoader;
using Paroxe.PdfRenderer;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GreyHaccess
{
    /// <summary>
    /// Keyboard access to the in-game Manual: its sections, entry lists, pages, links, search
    /// and the GreyScript guide, which the game shows as a PDF.
    /// The game's own panels decide what is on screen. This class only keeps a position in them.
    /// </summary>
    public static class ManualHandler
    {
        #region Fields

        private enum View { Main, Terminal, Scripting, List, Guide }

        /// <summary>One line of a page, or one control that the game draws between the lines.</summary>
        private sealed class Row
        {
            internal string Text, Spoken;
            internal readonly List<KeyValuePair<string, string>> Links = new List<KeyValuePair<string, string>>();
            internal ManualContent Heading;
            internal Button Button;
            internal int Page;
            internal int Target = -1; // Guide contents only: the row of the chapter itself.
            internal int Stops => Heading != null || Button != null || Target >= 0 ? 1 : Links.Count;
        }

        private static ManualHelp _manual;
        private static FieldInfo _headingContent;
        private static readonly Dictionary<View, int> LastIndex = new Dictionary<View, int>();
        private static int _index;
        private static bool _inPage;
        private static int _row = -1, _stop = -1;
        private static readonly TextReviewHelper Words = new TextReviewHelper();
        private static List<Row> _guide;

        // The game removes the previous page with Destroy, so both pages exist until the next frame.
        private static int _announceFrame = -1;
        private static bool _pageChanged, _opened, _hadKeyboard;
        private static string _previousTitle;
        private static bool _keepKeyboard;

        private const float SearchDelay = 0.8f;
        private static float _searchChanged = -1f;

        private static readonly Regex Link = new Regex("<link=\"([^\"]+)\">(.*?)</link>",
            RegexOptions.CultureInvariant | RegexOptions.Singleline);
        // Private-use characters keep the links in place while the formatting tags are removed.
        private static readonly Regex Marked = new Regex("\uE000(\\d+)\uE001([^\uE002]*)\uE002", RegexOptions.CultureInvariant);
        private static readonly Regex ContentsLine = new Regex(@"^(.+?)\s*\.{4,}\s*\d+$", RegexOptions.CultureInvariant);
        private static readonly Regex PageNumber = new Regex(@"^-\s*\d+\s*-$", RegexOptions.CultureInvariant);

        #endregion

        #region Registration

        /// <summary>
        /// Registers Harmony patches for the Manual window.
        /// </summary>
        public static void Register(HarmonyLib.Harmony harmony)
        {
            _headingContent = AccessTools.Field(typeof(ManualContent), "content");
            if (_headingContent == null) MelonLogger.Warning("ManualContent.content not found");

            // The section buttons, links and history buttons reach these through different public methods.
            Patch(harmony, "Start", nameof(Started));
            Patch(harmony, "ShowMainPanel", nameof(ViewChanged), typeof(bool));
            Patch(harmony, "ShowTerminalPanel", nameof(ViewChanged), typeof(bool));
            Patch(harmony, "ShowScriptingPanel", nameof(ViewChanged), typeof(bool));
            Patch(harmony, "OnShowListItemsSection", nameof(ViewChanged), typeof(ManualHelp.Section), typeof(bool));
            Patch(harmony, "OnShowListScripting", nameof(ViewChanged), typeof(string), typeof(bool));
            Patch(harmony, "OnSearch", nameof(ViewChanged), typeof(bool));
            Patch(harmony, "OnScriptingBasics", nameof(ViewChanged));
            Patch(harmony, "OnBackBasicScripting", nameof(ViewChanged));
            Patch(harmony, "ShowItemContent", nameof(PageOpened), typeof(string), typeof(ManualHelp.ContentItem),
                typeof(string), typeof(bool), typeof(int));
            try
            {
                harmony.Patch(AccessTools.Method(typeof(ManualHelp), nameof(ManualHelp.OnClearSearch)),
                    prefix: new HarmonyMethod(typeof(ManualHandler), nameof(BeforeClearSearch)));
            }
            catch (Exception ex) { MelonLogger.Error($"ManualHandler.Register failed for OnClearSearch: {ex.Message}"); }
        }

        private static void Patch(HarmonyLib.Harmony harmony, string name, string postfix, params Type[] signature)
        {
            try
            {
                var method = AccessTools.Method(typeof(ManualHelp), name, signature);
                if (method == null)
                {
                    MelonLogger.Warning($"ManualHelp.{name} not found");
                    return;
                }
                harmony.Patch(method, postfix: new HarmonyMethod(typeof(ManualHandler), postfix));
                MelonLogger.Msg($"Patched ManualHelp.{name}");
            }
            catch (Exception ex) { MelonLogger.Error($"ManualHandler.Register failed for {name}: {ex.Message}"); }
        }

        #endregion

        #region Patch Callbacks

        private static void ViewChanged(ManualHelp __instance)
        {
            Use(__instance);
            _inPage = _pageChanged = false;
            _row = _stop = -1;
            _index = LastIndex.TryGetValue(Current, out int last) ? last : 0;
            _searchChanged = Time.unscaledTime;
            _announceFrame = Time.frameCount + 1;
        }

        // A link can open the window, and then Start has already shown the linked page.
        private static void Started(ManualHelp __instance)
        {
            Use(__instance);
            if (!_pageChanged) ViewChanged(__instance);
        }

        private static void PageOpened(ManualHelp __instance)
        {
            Use(__instance);
            _inPage = _pageChanged = _opened = true;
            _row = _stop = -1;
            _announceFrame = Time.frameCount + 1;
        }

        // Returning to the main sections also puts the cursor in the search field, where
        // it takes the arrows and Enter. A mouse user still gets that.
        private static bool BeforeClearSearch(ManualHelp __instance)
        {
            if (!_keepKeyboard) return true;
            __instance.inputSearch.text = "";
            return false;
        }

        internal static void FocusWindow(ManualHelp manual) => Use(manual);

        private static void Use(ManualHelp manual)
        {
            if (_manual == manual) return;
            _manual = manual;
            LastIndex.Clear();
            _inPage = _pageChanged = false;
            _index = 0;
            _row = _stop = -1;
            _previousTitle = null;
            _announceFrame = Time.frameCount + 1;
        }

        #endregion

        #region Update

        // The game counts the top window as focused even while the desktop has the keyboard.
        private static bool HasKeyboard => _manual != null && _manual.gameObject.activeInHierarchy &&
            !DesktopHandler.HasDesktopFocus && _manual.IsFocused();

        private static bool InSearch => _manual.inputSearch != null && EventSystem.current != null &&
            EventSystem.current.currentSelectedGameObject == _manual.inputSearch.gameObject;

        private static bool LeavesSearch => Main.EnterPressed || Input.GetKeyDown(KeyCode.DownArrow) ||
            Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.Escape);

        /// <summary>True when the Manual takes this key, so that the game does not also apply it to a selected button.</summary>
        internal static bool HandlesNavigation => (LeavesSearch || WindowControls.HasKey || Input.GetKeyDown(KeyCode.Backspace)) &&
            HasKeyboard && (InSearch ? LeavesSearch : !Main.EditingText);

        /// <summary>
        /// Called from Main.OnUpdate(). Announces what the game has opened and handles keys for the focused Manual.
        /// </summary>
        public static void Update()
        {
            bool returned = !_hadKeyboard;
            _hadKeyboard = HasKeyboard;
            if (!_hadKeyboard) return;
            if (returned && _announceFrame < 0) _announceFrame = Time.frameCount;
            if (InSearch)
            {
                UpdateSearch();
                return;
            }
            if (Main.EditingText) return;
            if (_announceFrame >= 0 && Time.frameCount >= _announceFrame) Announce();

            _keepKeyboard = true;
            try { HandleKeys(); }
            finally { _keepKeyboard = false; }
            // Say a new list at once, before a tutorial step that the same key completed.
            if (_announceFrame >= 0 && !_pageChanged) Announce();
        }

        private static void HandleKeys()
        {
            if (Main.AltHeld)
            {
                if (Main.ControlHeld || Main.ShiftHeld) return;
                if (Input.GetKeyDown(KeyCode.LeftArrow)) History(false);
                else if (Input.GetKeyDown(KeyCode.RightArrow)) History(true);
                else if (Input.GetKeyDown(KeyCode.UpArrow)) GoUp();
                else if (Input.GetKeyDown(KeyCode.H)) GoHome();
                return;
            }
            if (Main.ControlHeld)
            {
                if (Input.GetKeyDown(KeyCode.F) && !Main.ShiftHeld) StartSearch();
                else if (_inPage) ReviewWords();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Tab)) MoveToStop(Main.ShiftHeld);
            if (Main.ShiftHeld) return;
            if (WindowControls.Step) Move();
            else if (Main.EnterPressed) Activate();
            else if (Input.GetKeyDown(KeyCode.Backspace)) GoBack();
            else if (Input.GetKeyDown(KeyCode.PageUp)) TurnPage(-1);
            else if (Input.GetKeyDown(KeyCode.PageDown)) TurnPage(1);
            else if (Input.GetKeyDown(KeyCode.C) || Input.GetKeyDown(KeyCode.F5)) ReadPage();
            else if (Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.F2)) Repeat();
        }

        #endregion

        #region Sections And Lists

        private static View Current
        {
            get
            {
                if (_manual.PDF_viewer.activeSelf) return View.Guide;
                if (_manual.panelInfo.activeSelf) return View.List;
                if (_manual.panels[1].activeSelf) return View.Terminal;
                return _manual.panels[2].activeSelf ? View.Scripting : View.Main;
            }
        }

        private static Transform Panel(View view) => view == View.List ? _manual.contentParent :
            view == View.Guide ? null : _manual.panels[(int)view].transform;

        private static List<Button> Items()
        {
            var items = new List<Button>();
            var panel = Panel(Current);
            if (panel == null) return items;
            foreach (var button in panel.GetComponentsInChildren<Button>(false))
                if (WindowControls.Available(button)) items.Add(button);
            return items;
        }

        private static string ViewTitle()
        {
            var view = Current;
            if (view == View.Main) return Loc.Get("manual_title");
            if (view == View.Guide) return Loc.Get("manual_guide");
            if (view == View.List) return WindowControls.Visible(_manual.titleLeftColumn);
            foreach (var text in Panel(view).GetComponentsInChildren<TMP_Text>(false))
                if (text.GetComponentInParent<Button>() == null) return WindowControls.Visible(text);
            return Loc.Get("manual_title");
        }

        private static string DescribeItem(List<Button> items)
        {
            if (items.Count == 0) return Loc.Get("manual_empty");
            _index = Mathf.Clamp(_index, 0, items.Count - 1);
            return Loc.Get("dialog_control", WindowControls.Label(items[_index]), _index + 1, items.Count);
        }

        private static void Activate()
        {
            if (_inPage)
            {
                ActivateRow();
                return;
            }
            var items = Items();
            if (items.Count == 0)
            {
                ScreenReader.Say(Loc.Get("manual_empty"));
                return;
            }
            _index = Mathf.Clamp(_index, 0, items.Count - 1);
            if (Current != View.List) LastIndex[Current] = _index;
            _previousTitle = null;
            DebugLogger.LogInput("Enter", $"Manual {Current} item {_index}");
            ScreenReader.Stop();
            // The click also sets the title and completes the tutorial's Getting Started step.
            items[_index].onClick.Invoke();
            if (_announceFrame < 0) ScreenReader.Say(Loc.Get("manual_not_opened", WindowControls.Label(items[_index])));
        }

        private static void GoBack()
        {
            if (Current == View.Guide || !_inPage)
            {
                GoUp();
                return;
            }
            // Return to this entry in the list beside the page.
            _inPage = false;
            var items = Items();
            _index = Mathf.Max(0, items.FindIndex(item => WindowControls.Label(item) == WindowControls.Visible(_manual.titleRightColumn)));
            Repeat();
        }

        private static void GoUp()
        {
            if (Current == View.Main)
            {
                ScreenReader.Say(Loc.Get("manual_top") + " " + DescribeItem(Items()));
                return;
            }
            ScreenReader.Stop();
            if (Current == View.Guide) _manual.OnBackBasicScripting();
            else _manual.OnUp();
            // The game has no parent for a search that matched nothing.
            if (_announceFrame < 0) _manual.OnHome();
        }

        private static void GoHome()
        {
            ScreenReader.Stop();
            if (Current == View.Guide) _manual.OnBackBasicScripting();
            _manual.OnHome();
        }

        private static void History(bool forward)
        {
            if (Current == View.Guide && !forward)
            {
                GoUp(); // The guide is not part of the game's history.
                return;
            }
            var button = forward ? _manual.forwardButtonObj : _manual.backButtonObj;
            if (Current == View.Guide || !button.interactable)
            {
                ScreenReader.Say(Loc.Get(forward ? "manual_no_forward" : "manual_no_back"));
                return;
            }
            _previousTitle = null;
            ScreenReader.Stop();
            if (forward) _manual.OnForward();
            else _manual.OnBack();
        }

        #endregion

        #region Search

        private static void StartSearch()
        {
            var field = _manual.inputSearch;
            if (!WindowControls.Available(field))
            {
                ScreenReader.Say(Loc.Get("manual_no_search"));
                return;
            }
            _searchChanged = -1f;
            WindowControls.Select(field);
            ScreenReader.Say(Loc.Get("panel_input", Loc.Get("manual_search"),
                field.text.Length > 0 ? field.text : Loc.Get("panel_blank")));
        }

        // The game searches after every character. Report the count once typing pauses.
        private static void UpdateSearch()
        {
            if (LeavesSearch)
            {
                _manual.inputSearch.DeactivateInputField();
                EventSystem.current.SetSelectedGameObject(null);
                _announceFrame = -1;
                _searchChanged = -1f;
                Repeat();
                return;
            }
            if (_searchChanged < 0f || Time.unscaledTime - _searchChanged < SearchDelay) return;
            _searchChanged = -1f;
            _announceFrame = -1;
            if (_manual.inputSearch.text.Length > 1) ScreenReader.SayQueued(ViewTitle());
        }

        #endregion

        #region Pages

        private static List<Row> Rows()
        {
            if (Current == View.Guide) return _guide ?? (_guide = ReadGuide());
            var rows = new List<Row>();
            foreach (Transform node in _manual.contentParentInfo)
            {
                if (!node.gameObject.activeSelf) continue;
                var heading = node.GetComponentInChildren<ManualContent>();
                if (heading != null)
                {
                    string title = WindowControls.Visible(heading.GetComponent<TMP_Text>());
                    rows.Add(new Row { Heading = heading, Text = title,
                        Spoken = Loc.Get(Expanded(heading) ? "manual_expanded" : "manual_collapsed", title) });
                    continue;
                }
                foreach (var text in node.GetComponentsInChildren<TMP_Text>(false)) AddLines(rows, text.text);
            }
            var code = _manual.showCodeButton;
            if (rows.Count > 0 && WindowControls.Available(code))
                rows.Add(new Row { Button = code, Text = WindowControls.Label(code),
                    Spoken = Loc.Get("panel_button", WindowControls.Label(code)) });
            return rows;
        }

        private static bool Expanded(ManualContent heading) =>
            _headingContent?.GetValue(heading) is GameObject content && content != null && content.activeSelf;

        private static void AddLines(List<Row> rows, string text)
        {
            var links = new List<string>();
            text = Link.Replace(text ?? "", match =>
            {
                links.Add(match.Groups[1].Value);
                return "\uE000" + (links.Count - 1) + "\uE001" + match.Groups[2].Value + "\uE002";
            });
            foreach (string line in ScreenReader.PlainText(text).Split('\n'))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                var row = new Row
                {
                    Text = Marked.Replace(line, "$2").Trim(),
                    Spoken = Marked.Replace(line, match => Loc.Get("manual_link", match.Groups[2].Value)).Trim()
                };
                foreach (Match match in Marked.Matches(line))
                    row.Links.Add(new KeyValuePair<string, string>(links[int.Parse(match.Groups[1].Value)], match.Groups[2].Value));
                rows.Add(row);
            }
        }

        // The viewer draws each PDF page as a picture. The same library can return the text.
        private static List<Row> ReadGuide()
        {
            var rows = new List<Row>();
            try
            {
                var asset = _manual.PDF_viewer.GetComponent<PDFViewer>().PDFAsset;
                using (var document = new PDFDocument(asset.m_FileContent, asset.m_Password ?? ""))
                {
                    for (int i = 0; i < document.GetPageCount(); i++)
                    {
                        string content;
                        using (var page = document.GetPage(i))
                        using (var text = page.GetTextPage()) content = text.GetText(0, text.CountChars());
                        bool first = true;
                        foreach (string raw in content.Trim('\0').Split('\r', '\n'))
                        {
                            string line = raw.Trim('\0', ' ');
                            // Every page repeats the title above and the page number below.
                            if (line.Length == 0 || PageNumber.IsMatch(line)) continue;
                            if (first && i > 0 && rows.Count > 0 && line == rows[0].Text) { first = false; continue; }
                            first = false;
                            rows.Add(new Row { Text = line, Spoken = line, Page = i });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"The GreyScript guide could not be read: {ex.Message}");
                return rows;
            }
            // Link each line of the table of contents to its chapter.
            int end = rows.FindLastIndex(row => ContentsLine.IsMatch(row.Text));
            for (int i = 0, from = end + 1; i <= end; i++)
            {
                var match = ContentsLine.Match(rows[i].Text);
                if (!match.Success) continue;
                string title = match.Groups[1].Value;
                int target = rows.FindIndex(from, row => row.Text == title);
                rows[i].Text = rows[i].Spoken = title;
                if (target < 0) continue;
                rows[i].Target = from = target;
                rows[i].Spoken = Loc.Get("manual_link", title);
            }
            return rows;
        }

        private static string PageTitle() => Current == View.Guide ? Loc.Get("manual_guide") :
            WindowControls.Visible(_manual.titleRightColumn);

        private static string Join(IEnumerable<Row> rows)
        {
            var lines = new List<string>();
            foreach (var row in rows) lines.Add(row.Spoken);
            return string.Join("\n", lines);
        }

        private static void SayRow(List<Row> rows)
        {
            ScreenReader.Say(rows[_row].Spoken);
        }

        private static void Select(List<Row> rows, int row)
        {
            _row = Mathf.Clamp(row, 0, rows.Count - 1);
            // A heading or button is the whole line. A line of text can hold several links.
            _stop = rows[_row].Links.Count == 0 && rows[_row].Stops > 0 ? 0 : -1;
            Words.SetContent(rows[_row].Text);
        }

        private static bool NoPage(List<Row> rows)
        {
            if (rows.Count > 0) return false;
            ScreenReader.Say(Loc.Get("manual_no_content"));
            return true;
        }

        private static void Move()
        {
            if (!_inPage)
            {
                var items = Items();
                _index = WindowControls.Move(_index, items.Count);
                ScreenReader.Say(DescribeItem(items));
                return;
            }
            var rows = Rows();
            if (NoPage(rows)) return;
            Select(rows, WindowControls.Move(_row, rows.Count));
            SayRow(rows);
        }

        // Tab goes through the links, headings and buttons of a page, as in a web browser.
        private static void MoveToStop(bool back)
        {
            var rows = Rows();
            if (NoPage(rows)) return;
            if (!_inPage)
            {
                _inPage = true;
                _row = _stop = -1;
                ScreenReader.Say(PageTitle());
                return;
            }
            int total = 0, current = -1, before = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                if (i == _row && _stop >= 0) current = total + Mathf.Min(_stop, rows[i].Stops - 1);
                total += rows[i].Stops;
                if (i < _row) before = total;
            }
            if (total == 0)
            {
                ScreenReader.Say(Loc.Get("manual_no_links"));
                return;
            }
            int next;
            if (current >= 0) next = WindowControls.Next(current, total, back);
            else if (_row < 0) next = back ? total - 1 : 0;
            else next = (back ? before - 1 + total : before) % total;
            for (int i = 0; i < rows.Count; i++)
            {
                if (next >= rows[i].Stops) { next -= rows[i].Stops; continue; }
                Select(rows, i);
                _stop = next;
                ScreenReader.Say(rows[i].Links.Count > 0 ? Loc.Get("manual_link", rows[i].Links[next].Value) : rows[i].Spoken);
                return;
            }
        }

        private static void ActivateRow()
        {
            var rows = Rows();
            if (NoPage(rows)) return;
            var row = _row >= 0 && _row < rows.Count ? rows[_row] : null;
            if (row == null || row.Stops == 0) ScreenReader.Say(Loc.Get("manual_nothing_here"));
            else if (row.Heading != null) Toggle(row.Heading);
            else if (row.Button != null)
            {
                ScreenReader.Stop();
                row.Button.onClick.Invoke();
            }
            else if (row.Target >= 0)
            {
                Select(rows, row.Target);
                SayRow(rows);
            }
            else if (_stop < 0 && row.Links.Count > 1) ScreenReader.Say(Loc.Get("manual_choose_link", row.Links.Count));
            else OpenLink(row.Links[Mathf.Max(0, _stop)].Key);
        }

        private static void Toggle(ManualContent heading)
        {
            int before = Rows().Count;
            ExecuteEvents.Execute(heading.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);
            var rows = Rows();
            _row = Mathf.Max(0, rows.FindIndex(row => row.Heading == heading));
            ScreenReader.Say(Join(rows.GetRange(_row, 1 + Mathf.Clamp(rows.Count - before, 0, rows.Count - _row - 1))));
        }

        private static void OpenLink(string token)
        {
            string from = PageTitle();
            _opened = false;
            ScreenReader.Stop();
            ManualHelp.OpenManualLink(token);
            if (_opened) _previousTitle = from;
            else ScreenReader.Say(Loc.Get("manual_bad_link"));
        }

        private static void TurnPage(int direction)
        {
            if (!_inPage || Current != View.Guide) return;
            var rows = Rows();
            if (NoPage(rows)) return;
            int page = Mathf.Clamp((_row < 0 ? direction > 0 ? -1 : 0 : rows[_row].Page) + direction, 0, rows[rows.Count - 1].Page);
            Select(rows, rows.FindIndex(row => row.Page >= page));
            ScreenReader.Say(Loc.Get("manual_page", rows[_row].Page + 1, rows[rows.Count - 1].Page + 1, rows[_row].Spoken));
        }

        private static void ReviewWords()
        {
            bool left = Input.GetKeyDown(KeyCode.LeftArrow), copy = Main.ShiftHeld && Input.GetKeyDown(KeyCode.C);
            if (!copy && !left && !Input.GetKeyDown(KeyCode.RightArrow)) return;
            var rows = Rows();
            if (NoPage(rows)) return;
            if (_row < 0) Select(rows, 0);
            if (copy)
            {
                string text = Words.CopyText();
                if (text != null) GUIUtility.systemCopyBuffer = text;
                ScreenReader.Say(text == null ? Loc.Get("terminal_nothing_to_copy") : Loc.Get("terminal_copied", text));
                return;
            }
            // With Shift, move by character.
            string word = Main.ShiftHeld ? left ? Words.CharacterLeft() : Words.CharacterRight() :
                left ? Words.WordLeft() : Words.WordRight();
            ScreenReader.Say(word ?? Loc.Get(left ? "terminal_beginning_of_line" : "terminal_end_of_line"));
        }

        private static void ReadPage()
        {
            var rows = Rows();
            if (NoPage(rows)) return;
            // The guide has 29 pages. Read the current one.
            int page = _row < 0 ? 0 : rows[Mathf.Min(_row, rows.Count - 1)].Page;
            ScreenReader.Say(PageTitle() + "\n" + Join(Current == View.Guide ? rows.FindAll(row => row.Page == page) : rows));
        }

        private static string Position()
        {
            if (!_inPage) return Loc.Get("manual_view", ViewTitle(), DescribeItem(Items()));
            var rows = Rows();
            return _row < 0 || _row >= rows.Count ? PageTitle() :
                Loc.Get("terminal_line", _row + 1, rows.Count, rows[_row].Spoken);
        }

        private static void Repeat()
        {
            // A second F2 spells the reviewed word, or the line.
            if (_inPage && _row >= 0) SpellHandler.Offer(Words.CopyText());
            ScreenReader.Say(Position());
        }

        #endregion

        #region Announcements

        // Keys stop earlier speech themselves. Queue here so a tutorial step is not cut off.
        private static void Announce()
        {
            _announceFrame = -1;
            _searchChanged = -1f;
            bool page = _pageChanged;
            _pageChanged = false;
            if (Current == View.Guide && !_inPage)
            {
                _inPage = true;
                var guide = Rows();
                ScreenReader.SayQueued(guide.Count == 0 ? Loc.Get("manual_guide_failed") :
                    Loc.Get("manual_guide_opened", guide[guide.Count - 1].Page + 1));
                return;
            }
            if (!page)
            {
                ScreenReader.SayQueued(Position());
                return;
            }
            var rows = Rows();
            string title = PageTitle();
            var start = rows;
            // A link can point at one heading, which the game opens among collapsed ones.
            int section = rows.FindIndex(row => row.Heading != null && Expanded(row.Heading));
            if (section >= 0)
            {
                Select(rows, section);
                int next = rows.FindIndex(section + 1, row => row.Heading != null || row.Button != null);
                start = rows.GetRange(section, (next < 0 ? rows.Count : next) - section);
            }
            string content = rows.Count > 0 ? Join(start) : Loc.Get("manual_blank");
            if (rows.Exists(row => row.Stops > 0)) content += "\n" + Loc.Get("manual_links_hint");
            if (_previousTitle != null) content += "\n" + Loc.Get("manual_link_back", _previousTitle);
            _previousTitle = null;
            DebugLogger.Log(LogCategory.Handler, "Manual", $"Page {title}, {rows.Count} rows");
            ScreenReader.SayQueued(title + "\n" + content);
        }

        #endregion
    }
}
