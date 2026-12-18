using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace GreyHaccess
{
    /// <summary>Recovery dialogs can outlive the taskbar and native keyboard navigation.</summary>
    internal static class RecoveryHandler
    {
        private static readonly FieldInfo Strike = AccessTools.Field(typeof(GameOverWindow), "isStrike");
        private static Button _finish, _confirm;
        private static int _row;

        internal static bool Supports(Ventana window) => window is GameOverWindow || window is KernelPanicWindow;

        private static bool Details(GameOverWindow over) => over != null && over.detailContent != null &&
            over.detailContent.gameObject.activeInHierarchy;

        private static string ActionName(GameOverWindow over, Selectable button)
        {
            if (over == null) return Loc.Get("recovery_restart");
            if (button == over.detailButton) return Loc.Get(Details(over) ? "recovery_hide" : "recovery_show");
            if (button == over.copyLogButton) return Loc.Get("recovery_copy");
            return Loc.Get(Strike?.GetValue(over) is true ? "recovery_close" : "recovery_disconnect");
        }

        internal static void Update(Ventana window, bool opening)
        {
            var over = window as GameOverWindow;
            if (opening)
            {
                _confirm = null;
                _row = 0;
                _finish = WindowControls.FindButton(window.transform, over == null ?
                    nameof(KernelPanicWindow.OnRestartComputer) : nameof(GameOverWindow.OnCloseDialog));
                Read(over, true);
                return;
            }

            bool back = Input.GetKeyDown(KeyCode.Escape);
            bool repeat = Input.GetKeyDown(KeyCode.F2);
            bool forward = Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.RightArrow);
            bool reverse = Input.GetKeyDown(KeyCode.LeftArrow) || (Main.ShiftHeld && Input.GetKeyDown(KeyCode.Tab));
            if (Input.GetKeyDown(KeyCode.F5)) { Read(over, false, true); return; }
            if (Details(over) && (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow) ||
                Input.GetKeyDown(KeyCode.Home) || Input.GetKeyDown(KeyCode.End)))
            {
                _confirm = null;
                if (Input.GetKeyDown(KeyCode.Home)) _row = 0;
                else if (Input.GetKeyDown(KeyCode.End)) _row = int.MaxValue;
                else _row += Input.GetKeyDown(KeyCode.UpArrow) ? -1 : 1;
                Read(over, false);
                return;
            }
            if (!forward && !reverse && !repeat && !Main.EnterPressed && !back) return;
            var controls = new List<Selectable>(3);
            if (over != null)
            {
                WindowControls.Add(controls, over.detailButton);
                WindowControls.Add(controls, over.copyLogButton);
            }
            WindowControls.Add(controls, _finish);
            int index = WindowControls.Selection(controls);
            if (index < 0 || _confirm != controls[index]) _confirm = null;
            if (back)
            {
                if (_confirm != null)
                {
                    ScreenReader.Say(Loc.Get("recovery_cancelled", ActionName(over, _confirm)));
                    _confirm = null;
                }
                else if (Details(over) && WindowControls.Available(over.detailButton))
                {
                    over.detailButton.onClick.Invoke();
                    WindowControls.Select(over.detailButton);
                    _row = 0;
                    Read(over, false);
                }
                else Read(over, true);
                return;
            }
            if (forward || reverse)
            {
                _confirm = null;
                index = WindowControls.Next(index, controls.Count, reverse);
                if (index >= 0)
                {
                    WindowControls.Select(controls[index]);
                    ScreenReader.Say(Loc.Get("dialog_control", ActionName(over, controls[index]), index + 1, controls.Count));
                    return;
                }
            }
            if (repeat || index < 0)
            {
                Read(over, index < 0);
                if (index >= 0) ScreenReader.SayQueued(ActionName(over, controls[index]));
                return;
            }

            var button = (Button)controls[index];
            if (button == _finish && _confirm != button && (over == null || !(Strike?.GetValue(over) is true)))
            {
                _confirm = button;
                ScreenReader.Say(Loc.Get("recovery_confirm", ActionName(over, button)));
                return;
            }
            _confirm = null;
            button.onClick.Invoke();
            if (over != null && button == over.detailButton)
            {
                _row = 0;
                Read(over, false);
            }
        }

        private static string RowText(ItemLogStrike row)
        {
            var text = Loc.Get("recovery_log", row.action?.text, row.date?.text,
                row.publicIP?.text, row.localIP?.text, row.fromIP?.text);
            if (!string.IsNullOrEmpty(row.bounceIP?.text)) text += Loc.Get("recovery_via", row.bounceIP.text);
            return text.CensorAddress();
        }

        private static void Read(GameOverWindow over, bool intro, bool all = false)
        {
            string message;
            if (over == null) message = Loc.Get("recovery_panic");
            else if (!Details(over))
            {
                string title = over.title?.text;
                if (string.IsNullOrWhiteSpace(title)) title = Loc.Get("recovery_game_over");
                message = (title + ". " + over.content?.text).CensorAddress();
            }
            else
            {
                var rows = over.contentListDetail.GetComponentsInChildren<ItemLogStrike>();
                if (rows.Length == 0) message = Loc.Get("recovery_no_details");
                else
                {
                    _row = Mathf.Clamp(_row, 0, rows.Length - 1);
                    message = all ? string.Join("\n", System.Array.ConvertAll(rows, RowText)) :
                        Loc.Get("recovery_row", _row + 1, rows.Length, RowText(rows[_row]));
                }
            }
            ScreenReader.Say(intro ? Loc.Get("recovery_intro", message) : message);
        }
    }
}
