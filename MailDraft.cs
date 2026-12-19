using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using HarmonyLib;
using TMPro;
using UI.Dialogs;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GreyHaccess
{
    /// <summary>Writing an email: fields, templates and the blanks a template leaves to fill in.</summary>
    public static partial class MailHandler
    {
        // A template replaces the body field with text. Its blanks are links that open a small
        // window. The game counts them in this order and colors a filled one green.
        private static readonly Regex BlankPattern = new Regex(
            "<link=\"(ID_\\w+)\"><u><color=(\\w+)>(.*?)</color>", RegexOptions.Compiled | RegexOptions.Singleline);
        private static readonly FieldInfo LinkIndex = AccessTools.Field(typeof(WordInteract), "linkIndex");

        /// <summary>One place Tab stops at. Without a field, button or blank it is the template text.</summary>
        private struct Stop
        {
            internal TMP_InputField Field;
            internal Button Button;
            internal string Label;
            internal int Blank;
        }

        private static int _templateIndex = -1;
        private static int _stop = -1;
        private static int _blank = -1;
        private static bool _sendAnyway;

        // Enter in a one-line field continues with the next one. The game would otherwise
        // submit the field as well and take the keyboard back to it.
        internal static bool HandlesEnter => Main.EnterPressed && HandlesTab &&
            SelectedField()?.lineType == TMP_InputField.LineType.SingleLine;

        private static void ResetDraft()
        {
            _templateIndex = _stop = _blank = -1;
            _sendAnyway = false;
        }

        // Going back to the inbox clears a template but hides the button that removes it. The game
        // then opens the next draft without a body field and with a locked subject.
        private static void RestoreBody(MailWindow window)
        {
            var body = window.tmpInputReadMail;
            if (body == null || body.gameObject.activeSelf || window.tmpReadMail == null ||
                !string.IsNullOrEmpty(window.tmpReadMail.text)) return;
            // OnEnableRedactSE would also move the keyboard into the body, away from the templates.
            body.gameObject.SetActive(true);
            if (window.parentTextReadMail != null) window.parentTextReadMail.SetActive(false);
            if (window.subjectInput != null) window.subjectInput.interactable = true;
        }

        private static bool HasTemplate(MailWindow window) => window.tmpReadMail != null &&
            window.tmpReadMail.gameObject.activeInHierarchy && !string.IsNullOrEmpty(window.tmpReadMail.text);

        private static List<Match> Blanks(MailWindow window)
        {
            var blanks = new List<Match>();
            if (HasTemplate(window))
                foreach (Match blank in BlankPattern.Matches(window.tmpReadMail.text)) blanks.Add(blank);
            return blanks;
        }

        private static string BlankName(Match blank) => Loc.Get("mail_blank_" + blank.Groups[1].Value);

        private static bool Filled(Match blank) => blank.Groups[2].Value == "green" &&
            !string.IsNullOrWhiteSpace(blank.Groups[3].Value);

        private static string TemplateText() => StripHtml(MailText(_mailWindow.tmpReadMail.text));

        private static TMP_InputField SelectedField()
        {
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected == null || !selected.transform.IsChildOf(_mailWindow.transform)) return null;
            // The window that fills in a blank stays around for a moment while it closes.
            if (selected.GetComponentInParent<InputMailTags>() != null) return null;
            return selected.TryGetComponent<TMP_InputField>(out var input) ? input : null;
        }

        /// <summary>Handles template navigation, the draft's fields and blanks, and sending.</summary>
        private static void UpdateWritePanel()
        {
            var field = SelectedField();
            if (field != null) _stop = -1;
            if (Input.GetKeyDown(KeyCode.F2))
            {
                var stops = Stops();
                if (field != null) ReadField(field);
                else if (_stop >= 0 && _stop < stops.Count) ReadStop(stops[_stop]);
                else if (HasTemplate(_mailWindow))
                    ScreenReader.Say(Loc.Get("mail_template_preview", MailText(_mailWindow.subjectInput.text),
                        MailText(_mailWindow.tmpReadMail.text)));
                else ScreenReader.Say(Loc.Get("mail_write_panel"));
                return;
            }
            if (Input.GetKeyDown(KeyCode.F10))
            {
                if (_mailWindow.objAddAttach != null && _mailWindow.objAddAttach.activeInHierarchy)
                    _mailWindow.LoadAttach();
                else ScreenReader.Say(Loc.Get("mail_attach_unavailable"));
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape) && (field != null || _stop >= 0))
            {
                _stop = -1;
                EventSystem.current.SetSelectedGameObject(null);
                ScreenReader.Say(Loc.Get("mail_templates"));
                return;
            }
            if (Input.GetKeyDown(KeyCode.Tab))
            {
                MoveStop(Main.ShiftHeld);
                return;
            }
            if (Main.ControlHeld && Main.EnterPressed)
            {
                Send();
                return;
            }

            // Enter ends editing in a one-line field. Without this, a second Enter would pick
            // the template again and empty its blanks.
            if (field != null && Main.EnterPressed && field.lineType == TMP_InputField.LineType.SingleLine)
            {
                MoveStop(false);
                return;
            }
            if (field != null) return;

            if (Main.ControlHeld)
            {
                if (Input.GetKeyDown(KeyCode.V)) ScreenReader.Say(Loc.Get("mail_paste_no_field"));
                else if (HasTemplate(_mailWindow)) ReviewTemplate();
                return;
            }
            if (Main.AltHeld) return;

            if (Input.GetKeyDown(KeyCode.Backspace))
            {
                DebugLogger.LogInput("Backspace", "Return to inbox");
                _mailWindow.ShowPanelPrincipal();
                return;
            }
            if (_stop >= 0 && Main.EnterPressed)
            {
                ActivateStop();
                return;
            }

            var templates = GetTemplateItems();
            if (templates == null || templates.Count == 0) return;
            int count = templates.Count;

            if (Input.GetKeyDown(KeyCode.UpArrow))
            {
                _stop = -1;
                _templateIndex = Math.Max(0, _templateIndex - 1);
                AnnounceTemplate(templates, _templateIndex, count);
            }
            else if (Input.GetKeyDown(KeyCode.DownArrow))
            {
                _stop = -1;
                _templateIndex = Math.Min(count - 1, _templateIndex + 1);
                AnnounceTemplate(templates, _templateIndex, count);
            }
            else if (Main.EnterPressed && _templateIndex >= 0 && _templateIndex < count)
            {
                DebugLogger.LogInput("Enter", "Select template");
                _mailWindow.OnClickSeItem(templates[_templateIndex]);
            }
        }

        // A blank left red is easy to see on screen. Say so once before sending.
        private static void Send()
        {
            var empty = Blanks(_mailWindow).FindAll(blank => !Filled(blank));
            if (empty.Count > 0 && !_sendAnyway)
            {
                _sendAnyway = true;
                ScreenReader.Say(Loc.Get("mail_blank_warning", string.Join(", ", empty.ConvertAll(BlankName))));
                return;
            }
            _sendAnyway = false;
            DebugLogger.LogInput("Ctrl+Enter", "Send email");
            _mailWindow.OnSendNewMessage();
        }

        /// <summary>Everything in the draft that can be read, filled in or pressed.</summary>
        private static List<Stop> Stops()
        {
            var stops = new List<Stop>();
            void AddField(TMP_InputField input)
            {
                if (WindowControls.Available(input) && !input.readOnly)
                    stops.Add(new Stop { Field = input, Blank = -1 });
            }
            void AddButton(Button button, string label)
            {
                if (WindowControls.Available(button))
                    stops.Add(new Stop { Button = button, Label = label, Blank = -1 });
            }

            AddField(_mailWindow.toAddressInput);
            AddField(_mailWindow.subjectInput);
            AddField(_mailWindow.tmpInputReadMail);
            if (!HasTemplate(_mailWindow)) return stops;

            stops.Add(new Stop { Blank = -1 });
            int blanks = Blanks(_mailWindow).Count;
            for (int i = 0; i < blanks; i++) stops.Add(new Stop { Blank = i });
            var shell = _mailWindow.mailRShell;
            if (shell != null && shell.gameObject.activeInHierarchy)
            {
                AddButton(WindowControls.FindButton(shell.transform, nameof(MailRShell.OnConfigureRShell)),
                    Loc.Get("mail_shell_settings", Loc.Get(shell.IsConfigured() ? "mail_shell_ready" : "mail_shell_not_ready")));
                AddField(shell.inputIp);
                AddField(shell.port);
                AddButton(WindowControls.FindButton(shell.transform, nameof(MailRShell.OnApplyChanges)),
                    Loc.Get("mail_shell_apply"));
            }
            if (_mailWindow.objBtnDeleteSE != null)
                AddButton(WindowControls.FindButton(_mailWindow.objBtnDeleteSE.transform,
                    nameof(MailWindow.OnEnableRedactSE)), Loc.Get("mail_template_remove"));
            return stops;
        }

        private static void MoveStop(bool reverse)
        {
            _sendAnyway = false;
            var stops = Stops();
            if (stops.Count == 0) return;
            var field = SelectedField();
            int index = field != null ? stops.FindIndex(stop => stop.Field == field) : _stop;
            if (index >= stops.Count) index = -1;
            index = WindowControls.Next(index, stops.Count, reverse);

            var target = stops[index];
            if (target.Field != null)
            {
                _stop = -1;
                WindowControls.Select(target.Field);
                ScreenReader.Say(FieldName(target.Field));
                return;
            }
            EventSystem.current?.SetSelectedGameObject(null);
            _stop = index;
            ReadStop(target);
        }

        private static void ReadStop(Stop stop)
        {
            if (stop.Field != null) ReadField(stop.Field);
            else if (stop.Button != null) ScreenReader.Say(stop.Label);
            else if (stop.Blank < 0)
                ScreenReader.Say(Loc.Get("mail_field_value", Loc.Get("mail_field_body"), TemplateText()));
            else
            {
                var blanks = Blanks(_mailWindow);
                var blank = blanks[stop.Blank];
                ScreenReader.Say(Loc.Get("mail_blank", BlankName(blank), stop.Blank + 1, blanks.Count,
                    Filled(blank) ? MailText(blank.Groups[3].Value) : Loc.Get("mail_blank_empty")));
            }
        }

        private static void ActivateStop()
        {
            var stops = Stops();
            if (_stop >= stops.Count)
            {
                _stop = -1;
                return;
            }
            var stop = stops[_stop];
            if (stop.Blank >= 0) OpenBlank(stop.Blank);
            else if (stop.Button == null) ReadStop(stop);
            else if (WindowControls.Invokes(stop.Button, nameof(MailWindow.OnEnableRedactSE)))
            {
                // The game moves the keyboard to the empty body.
                stop.Button.onClick.Invoke();
                ResetDraft();
                _emailReview.Reset();
                ScreenReader.Say(Loc.Get("mail_template_removed"));
            }
            else if (WindowControls.Invokes(stop.Button, nameof(MailRShell.OnConfigureRShell)))
            {
                var shell = _mailWindow.mailRShell;
                stop.Button.onClick.Invoke();
                bool open = shell.panelConfig.activeInHierarchy;
                if (open) WindowControls.Select(shell.inputIp);
                ScreenReader.Say(Loc.Get(open ? "mail_shell_open" : "mail_shell_closed"));
            }
            else ApplyShell(stop.Button);
        }

        private static void ApplyShell(Button apply)
        {
            var shell = _mailWindow.mailRShell;
            // The game accepts a missing port here and then fails without a message when sending.
            if (!int.TryParse(shell.port.text, out _))
            {
                WindowControls.Select(shell.port);
                ScreenReader.Say(Loc.Get("mail_login_required", Loc.Get("mail_shell_port")));
                return;
            }
            apply.onClick.Invoke();
            // An invalid address opens the game's own error window, which is read separately.
            if (shell.panelConfig.activeInHierarchy) return;
            _stop = -1;
            ScreenReader.Say(Loc.Get("mail_shell_applied"));
        }

        private static void ReviewTemplate()
        {
            bool up = Input.GetKeyDown(KeyCode.UpArrow), down = Input.GetKeyDown(KeyCode.DownArrow);
            bool left = Input.GetKeyDown(KeyCode.LeftArrow), right = Input.GetKeyDown(KeyCode.RightArrow);
            // Shift copies, or with Left and Right moves by character.
            if (Main.ShiftHeld && !left && !right)
            {
                if (Input.GetKeyDown(KeyCode.C)) HandleReviewCopy();
                return;
            }
            if (!up && !down && !left && !right) return;
            if (!_emailReview.IsActive)
            {
                _emailReview.SetContent(TemplateText());
                if (up || down)
                {
                    _emailReview.GoToLine(0);
                    string line = _emailReview.GetCurrentLineText();
                    ScreenReader.Say(line.Length == 0 ? Loc.Get("mail_review_blank") : line);
                    return;
                }
            }
            if (up) HandleReviewLineUp();
            else if (down) HandleReviewLineDown();
            else if (Main.ShiftHeld) HandleReviewCharacter(left);
            else if (left) HandleReviewWordLeft();
            else HandleReviewWordRight();
        }

        // The same two steps as a click on the blank.
        private static void OpenBlank(int index)
        {
            var links = _mailWindow.tmpReadMail.GetComponent<LinksMail>();
            if (links == null || LinkIndex == null)
            {
                DebugLogger.Log(LogCategory.Handler, "Mail", "Template text has no link handler");
                ScreenReader.Say(Loc.Get("mail_blank_unavailable"));
                return;
            }
            _blank = index;
            LinkIndex.SetValue(links, index);
            uDialog.NewDialog("InputMailTags", _mailWindow.GetComponent<RectTransform>());
        }

        /// <summary>Keys for the small window that fills in one blank.</summary>
        internal static void UpdateBlank(InputMailTags dialog, bool opening)
        {
            var field = dialog.GetComponentInChildren<TMP_InputField>();
            if (field == null)
            {
                if (opening) ScreenReader.Say(Loc.Get("mail_blank_unavailable"));
                else if (Input.GetKeyDown(KeyCode.Escape)) dialog.OnCancelar();
                return;
            }
            var blanks = _mailWindow != null ? Blanks(_mailWindow) : new List<Match>();
            string name = _blank >= 0 && _blank < blanks.Count ? BlankName(blanks[_blank]) : Loc.Get("install_unknown_field");
            if (opening || Input.GetKeyDown(KeyCode.Tab))
            {
                WindowControls.Select(field);
                ScreenReader.Say(Loc.Get("mail_blank_intro", PanelControls.Field(field, name)));
            }
            else if (Input.GetKeyDown(KeyCode.F2))
            {
                string value = string.IsNullOrWhiteSpace(field.text) ? Loc.Get("mail_review_blank") : MailText(field.text);
                ScreenReader.SayPlain(Loc.Get("mail_field_value", name, value));
            }
            else if (Input.GetKeyDown(KeyCode.Escape))
            {
                EventSystem.current?.SetSelectedGameObject(null);
                dialog.OnCancelar();
                ScreenReader.Say(Loc.Get("dialog_cancelled"));
            }
            else if (Main.EnterPressed)
            {
                string value = (field.text ?? "").Trim();
                if (value.Length == 0)
                {
                    WindowControls.Select(field);
                    ScreenReader.Say(Loc.Get("mail_login_required", name));
                    return;
                }
                field.text = value;
                EventSystem.current?.SetSelectedGameObject(null);
                dialog.OnAceptar();
                _sendAnyway = false;
                _emailReview.Reset();
                ScreenReader.SayPlain(Loc.Get("mail_field_value", name, MailText(value)));
            }
        }

        private static string FieldName(TMP_InputField input)
        {
            if (input == _mailWindow.toAddressInput) return Loc.Get("mail_field_to");
            if (input == _mailWindow.subjectInput) return Loc.Get("mail_field_subject");
            if (input == _mailWindow.inputReply) return Loc.Get("mail_field_reply");
            var shell = _mailWindow.mailRShell;
            if (shell != null && input == shell.inputIp) return Loc.Get("mail_shell_address");
            if (shell != null && input == shell.port) return Loc.Get("mail_shell_port");
            return Loc.Get("mail_field_body");
        }

        private static void ReadField(TMP_InputField input)
        {
            string value = FormFieldHandler.Protected(input)
                ? Loc.Get("hidden_value") : string.IsNullOrWhiteSpace(input.text) ? Loc.Get("mail_review_blank") : MailText(input.text);
            ScreenReader.SayPlain(Loc.Get("mail_field_value", FieldName(input), value));
        }

        private static List<ItemSE> GetTemplateItems()
        {
            if (_mailWindow?.parentSeItems == null) return null;

            var result = new List<ItemSE>();
            foreach (Transform child in _mailWindow.parentSeItems)
            {
                if (!child.gameObject.activeInHierarchy) continue;
                var item = child.GetComponentInChildren<ItemSE>();
                if (item != null) result.Add(item);
            }
            return result;
        }

        private static void AnnounceTemplate(List<ItemSE> templates, int index, int count)
        {
            if (index < 0 || index >= count) return;

            string name = templates[index].titleText?.text ?? "";
            DebugLogger.Log(LogCategory.Handler, "Mail", $"Template {index + 1}/{count}: {name}");
            ScreenReader.Say(Loc.Get("mail_template", name, index + 1, count));
        }
    }
}
