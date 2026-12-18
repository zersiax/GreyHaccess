using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GreyHaccess
{
    public static partial class MailHandler
    {
        private static GameObject _loginPanel;
        private static Button _loginButton;
        private static GameObject _loginSelection;

        internal static bool LoginActive => _mailWindow != null && _mailWindow.isActiveAndEnabled &&
            _mailWindow.panelsMail != null && _mailWindow.panelsMail.Count > 3 &&
            _mailWindow.panelsMail[3] != null && _mailWindow.panelsMail[3].activeInHierarchy &&
            !IsMainPanelActive() && !IsWritePanelActive() && !DesktopHandler.HasDesktopFocus && _mailWindow.IsFocused();

        internal static bool LoginKey => (Main.EnterPressed || Input.GetKeyDown(KeyCode.Tab)) &&
            !Main.AltHeld && LoginActive;

        private static void LoginShown(MailWindow __instance)
        {
            // Focus may be granted after the panel has been built.
            if (__instance.IsFocused()) FocusWindow(__instance);
            if (_mailWindow == __instance)
            {
                _loginPanel = null;
                _emailReview.Reset();
            }
        }

        private static string LoginName(Selectable item)
        {
            if (item == _mailWindow.userLogin) return Loc.Get("mail_login_account");
            if (item == _mailWindow.passwordLogin) return Loc.Get("install_password");
            return Loc.Get("mail_login_submit");
        }

        private static string LoginLabel(Selectable item, int index, int count, bool readValue)
        {
            string label = LoginName(item);
            if (readValue && item is TMP_InputField input && !string.IsNullOrEmpty(input.text))
            {
                bool hidden = input == _mailWindow.passwordLogin || input.inputType == TMP_InputField.InputType.Password ||
                    Util.OS.IsStreamingMode(Util.OS.StreamingMode.EMAIL);
                label = Loc.Get("mail_field_value", label, hidden ? Loc.Get("hidden_value") : MailText(input.text));
            }
            return Loc.Get("dialog_control", label, index + 1, count);
        }

        internal static void UpdateLogin()
        {
            var panel = _mailWindow.panelsMail[3];
            var selection = EventSystem.current?.currentSelectedGameObject;
            bool opening = _loginPanel != panel;
            bool repeat = Input.GetKeyDown(KeyCode.F2);
            if (!opening && !LoginKey && !repeat && _loginSelection == selection) return;
            if (opening || _loginButton == null)
            {
                _loginPanel = panel;
                _loginButton = WindowControls.FindButton(panel.transform, nameof(MailWindow.OnLogin));
            }

            var controls = new List<Selectable>(3);
            WindowControls.Add(controls, _mailWindow.userLogin);
            WindowControls.Add(controls, _mailWindow.passwordLogin);
            WindowControls.Add(controls, _loginButton);
            int index = WindowControls.Selection(controls);
            _loginSelection = selection;
            if (controls.Count == 0)
            {
                ScreenReader.Say(Loc.Get("mail_login_unavailable"));
                return;
            }
            // Never submit on the key that opened this panel.
            if (opening)
            {
                if (index < 0 || controls[index] == _loginButton) index = 0;
            }
            else if (LoginKey && Main.EnterPressed && (Main.ControlHeld ||
                (index >= 0 && controls[index] == _loginButton)))
            {
                if (!WindowControls.Available(_loginButton) || !WindowControls.Available(_mailWindow.userLogin) ||
                    !WindowControls.Available(_mailWindow.passwordLogin))
                {
                    ScreenReader.Say(Loc.Get("mail_login_unavailable"));
                    return;
                }
                var blank = string.IsNullOrEmpty(_mailWindow.userLogin.text) ? _mailWindow.userLogin :
                    string.IsNullOrEmpty(_mailWindow.passwordLogin.text) ? _mailWindow.passwordLogin : null;
                if (blank != null)
                {
                    WindowControls.Select(blank);
                    _loginSelection = blank.gameObject;
                    ScreenReader.Say(Loc.Get("mail_login_required", LoginName(blank)));
                    return;
                }
                ScreenReader.Say(Loc.Get("mail_login_wait"));
                _loginButton.onClick.Invoke();
                return;
            }
            else if (LoginKey) index = WindowControls.Next(index, controls.Count, Main.ShiftHeld);
            else if (index < 0)
            {
                if (repeat) ScreenReader.Say(Loc.Get("mail_login_intro"));
                return;
            }

            if (opening || LoginKey) WindowControls.Select(controls[index]);
            _loginSelection = controls[index].gameObject;
            string label = LoginLabel(controls[index], index, controls.Count, repeat);
            ScreenReader.SayPlain(opening ? Loc.Get("mail_login_intro") + " " + label : label);
        }
    }
}
