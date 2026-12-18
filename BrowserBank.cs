using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GreyHaccess
{
    public static partial class BrowserHandler
    {
        private static bool MessageOpen => _browser.panelMessage != null && _browser.panelMessage.activeInHierarchy;
        private static bool BankOpen => GetCurrentPanelIndex() == 3 && _browser.transactionsPanel != null &&
            _browser.transactionsPanel.gameObject.activeInHierarchy;

        internal static string Help(HtmlBrowser window) =>
            window != _browser ? "help_browser" : BookmarksOpen ? "help_bookmarks" :
            BankOpen ? "help_bank" : CameraViewOpen ? "help_camera" : IsShop(GetCurrentPanelIndex()) ? "help_shop" :
            IsRouter(GetCurrentPanelIndex()) ? "help_router" : "help_browser";

        private static void UpdateMessage()
        {
            if (Main.EnterPressed || Input.GetKeyDown(KeyCode.Escape))
            {
                _browser.OnCloseMessage();
                ScreenReader.Say(Loc.Get("web_message_closed"));
            }
            else if (WindowControls.Read || Input.GetKeyDown(KeyCode.Tab))
                ReadMessage(_browser);
        }

        private static void ReadMessage(HtmlBrowser web) =>
            ScreenReader.Say(Loc.Get("web_message", WindowControls.Visible(web.panelMessage.GetComponentInChildren<TMP_Text>())));

        private static void ChangePage(bool next)
        {
            var button = next ? _browser.nextPageWeb : _browser.prevPageWeb;
            if (!WindowControls.Available(button) || !int.TryParse(_browser.numPage?.text, out int page))
            {
                ScreenReader.Say(Loc.Get(next ? "web_page_last" : "web_page_first"));
                return;
            }
            _searchIndex = -1;
            ScreenReader.Say(Loc.Get("web_page_loading", page + (next ? 1 : -1)));
            button.onClick.Invoke();
        }

        private static bool HideBank => Util.OS.IsStreamingMode(Util.OS.StreamingMode.BANK);
        private static string BankAccountLabel() =>
            HideBank ? Loc.Get("hidden_value") : WindowControls.Visible(_browser.labelAccount);

        // Only a second Enter on the same visible button and unchanged data can
        // submit. Never use the masked/spoken destination as the identity.
        private static (TransactionsPanel form, string from, string to, string amount, string fee) _payment;
        private static float _expires;
        internal static void CancelPayment() => _payment = default;

        private static void PaymentResult(TransactionsPanel __instance)
        {
            if (_browser == null || _browser.transactionsPanel != __instance ||
                !UseFocusedBrowser(_browser) || !__instance.panels[2].activeInHierarchy || MessageOpen) return;
            ScreenReader.Say(Loc.Get("web_message", WindowControls.Visible(__instance.message)));
        }

        private static void UpdateBank()
        {
            var form = _browser.transactionsPanel;
            bool available = form != null && form.isActiveAndEnabled && form.panels?.Count >= 3;
            if (available && form.panels[2].activeInHierarchy)
            {
                if (Main.EnterPressed || Input.GetKeyDown(KeyCode.Escape)) CloseTransfer(form.panels[2]);
                else if (WindowControls.Read || Input.GetKeyDown(KeyCode.Tab)) PaymentResult(form);
                return;
            }
            if (available && form.panels[1].activeInHierarchy)
            {
                TransferForm(form);
                return;
            }

            var controls = new List<Selectable>();
            if (available && form.panels[0].activeInHierarchy)
            {
                WindowControls.Add(controls, WindowControls.FindButton(form.panels[0].transform, nameof(TransactionsPanel.PerformTransaction)));
                WindowControls.Add(controls, WindowControls.FindButton(_browser.panelsBrowser[0].transform, nameof(HtmlBrowser.OnCopyCustomerBank)));
            }
            int selected = WindowControls.Selection(controls);
            int count = _browser.bankListAdapter?.Data?.Count ?? 0;
            if (Input.GetKeyDown(KeyCode.Tab) && controls.Count > 0)
            {
                _transactionIndex = -1;
                selected = WindowControls.Next(selected, controls.Count, Main.ShiftHeld);
                WindowControls.Select(controls[selected]);
                AnnounceBankButton((Button)controls[selected]);
            }
            else if (Main.EnterPressed && selected >= 0)
            {
                ((Button)controls[selected]).onClick.Invoke();
                if (form.panels[1].activeInHierarchy)
                {
                    WindowControls.Select(form.accountDest);
                    ScreenReader.Say(Loc.Get("bank_dest", ReadField(form.accountDest)));
                }
            }
            else if (WindowControls.Step && !Main.EditingText)
            {
                if (selected >= 0) EventSystem.current.SetSelectedGameObject(null);
                _transactionIndex = WindowControls.Move(_transactionIndex, count);
                if (count == 0) ScreenReader.Say(Loc.Get("bank_empty"));
                else AnnounceTransaction(_transactionIndex, count);
            }
            else if (Input.GetKeyDown(KeyCode.F2) && selected >= 0)
                AnnounceBankButton((Button)controls[selected]);
            else if (Input.GetKeyDown(KeyCode.F2) && _transactionIndex >= 0 && _transactionIndex < count)
                AnnounceTransaction(_transactionIndex, count);
            else if (WindowControls.Read)
            {
                string summary = Loc.Get("bank_summary", WindowControls.Visible(_browser.balanceBank),
                    BankAccountLabel(), WindowControls.Visible(_browser.labelOrigBank));
                if (_browser.panelPayments != null && _browser.panelPayments.activeInHierarchy)
                    foreach (var label in _browser.panelPayments.GetComponentsInChildren<TMP_Text>())
                        summary += ". " + WindowControls.Visible(label);
                ScreenReader.Say(summary);
            }
        }

        private static void AnnounceBankButton(Button button) =>
            ScreenReader.Say(Loc.Get(WindowControls.Invokes(button, nameof(TransactionsPanel.PerformTransaction))
                ? "bank_start" : "bank_copy"));

        private static void CloseTransfer(GameObject panel)
        {
            CancelPayment();
            var close = WindowControls.FindButton(panel.transform, nameof(TransactionsPanel.OnCloseMessage));
            if (!WindowControls.Available(close)) return;
            EventSystem.current?.SetSelectedGameObject(null);
            close.onClick.Invoke();
            ScreenReader.Say(Loc.Get("bank_back"));
        }

        private static string TransferDetails(TransactionsPanel form) =>
            Loc.Get("bank_details", ReadField(form.accountDest), ReadField(form.inputAmount), WindowControls.Visible(form.feeText));

        private static void TransferForm(TransactionsPanel form)
        {
            if (!Main.EnterPressed) CancelPayment();
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                CloseTransfer(form.panels[1]);
                return;
            }
            var cancel = WindowControls.FindButton(form.panels[1].transform, nameof(TransactionsPanel.OnCloseMessage));
            var controls = new List<Selectable>();
            WindowControls.Add(controls, form.accountDest);
            WindowControls.Add(controls, form.inputAmount);
            WindowControls.Add(controls, form.applyTransaction);
            WindowControls.Add(controls, cancel);
            int index = WindowControls.Selection(controls);
            if (Input.GetKeyDown(KeyCode.Tab) && controls.Count > 0)
            {
                index = WindowControls.Next(index, controls.Count, Main.ShiftHeld);
                WindowControls.Select(controls[index]);
            }
            else if (Main.EnterPressed && index >= 0)
            {
                if (controls[index] == cancel) CloseTransfer(form.panels[1]);
                else if (controls[index] == form.applyTransaction) ReviewPayment(form);
                return;
            }
            else if (!WindowControls.Read) return;

            if (Input.GetKeyDown(KeyCode.F5) || index < 0) ScreenReader.Say(TransferDetails(form));
            else if (controls[index] == form.accountDest) ScreenReader.Say(Loc.Get("bank_dest", ReadField(form.accountDest)));
            else if (controls[index] == form.inputAmount) ScreenReader.Say(Loc.Get("bank_money", ReadField(form.inputAmount)));
            else ScreenReader.Say(Loc.Get(controls[index] == cancel ? "bank_cancel" : "bank_apply"));
        }

        private static void ReviewPayment(TransactionsPanel form)
        {
            string to = form.accountDest.text;
            if (string.IsNullOrWhiteSpace(to) || !int.TryParse(form.inputAmount.text, out int amount) || amount <= 0)
            {
                CancelPayment();
                WindowControls.Select(string.IsNullOrWhiteSpace(to) ? form.accountDest : form.inputAmount);
                ScreenReader.Say(Loc.Get("bank_error"));
                return;
            }
            var current = (form, _browser.bank_account.text, to, form.inputAmount.text, form.feeText.text);
            if (!_payment.Equals(current) || Time.unscaledTime > _expires)
            {
                _payment = current;
                _expires = Time.unscaledTime + 20f;
                ScreenReader.Say(Loc.Get("bank_confirm", TransferDetails(form)));
                return;
            }
            CancelPayment();
            ScreenReader.Say(Loc.Get("bank_wait"));
            form.applyTransaction.onClick.Invoke();
        }
    }
}
