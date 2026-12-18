using System.Collections.Generic;
using System.Text.RegularExpressions;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GreyHaccess
{
    /// <summary>Forms, shop filters, and shop and job lists in the browser.</summary>
    public static partial class BrowserHandler
    {
        // The selected shop item or job. An index could point at a different item, and
        // buy it, after a filter hides the one that was announced.
        private static Component _card;
        private static readonly Regex FieldNoise = new Regex(@"TextMeshPro|Input\s*Field|Input|\(TMP\)|\(\d+\)|^[\s_\-]+",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static bool IsShop(int panel) => panel == 5 || panel == 6 || panel == 12;
        private static bool IsJobs(int panel) => panel == 7 || panel == 16;
        private static bool IsFormPanel(int panel) => panel > 0 && panel != 3 && panel != 10 && !IsShop(panel) && !IsJobs(panel);

        /// <summary>True while a message covers the form, so keys must not edit the field behind it.</summary>
        internal static bool BlocksField(TMP_InputField field) =>
            _browser != null && MessageOpen && DesktopHandler.Owner(field) == _browser;

        // True when this handler acts on the key, so Unity must not also move or submit the selection.
        internal static bool HandlesNavigation
        {
            get
            {
                if (!WindowControls.HasKey || Main.AltHeld || Main.ControlHeld || _browser == null ||
                    !_browser.isActiveAndEnabled || DesktopHandler.HasDesktopFocus || !_browser.IsFocused()) return false;
                if (MessageOpen) return true;
                if (BookmarksOpen) return true;
                var selected = EventSystem.current?.currentSelectedGameObject;
                if (!Input.GetKeyDown(KeyCode.Tab) && selected != null && selected == _browser.barAddress?.gameObject) return false;
                int panel = GetCurrentPanelIndex();
                if (BankOpen || IsShop(panel) || IsJobs(panel)) return true;
                if (!IsFormPanel(panel)) return false;
                if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow)) return true;
                // Fields and buttons receive their native submit action.
                var controls = FormControls();
                int index = WindowControls.Selection(controls);
                return index >= 0 && !(controls[index] is Button) && !(controls[index] is TMP_InputField);
            }
        }

        // Some pages have their own Tab order, and put the cursor in the password field without
        // saying so. This handler already moves and announces focus on the same key press.
        private static bool AllowNativeTab(TabInputField __instance) =>
            !InstallHandler.IsActive && !(DesktopHandler.Owner(__instance) is HtmlBrowser);

        private static bool AllowNativeFirstField(TabInputField __instance) =>
            !(DesktopHandler.Owner(__instance) is HtmlBrowser);

        private static void RegisterForms(HarmonyLib.Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(TabInputField), "Update"),
                prefix: new HarmonyMethod(typeof(BrowserHandler), nameof(AllowNativeTab)));
            harmony.Patch(AccessTools.Method(typeof(TabInputField), "Start"),
                prefix: new HarmonyMethod(typeof(BrowserHandler), nameof(AllowNativeFirstField)));
        }

        private static Transform FormRoot => _browser != null && _browser.panelGroup != null ? _browser.panelGroup.transform : null;

        // Items have their own navigation. The column buttons only change the visual layout.
        private static bool IsFormControl(Transform item)
        {
            if (_browser.panelMessage != null && item.IsChildOf(_browser.panelMessage.transform)) return false;
            if (item.GetComponentInParent<ItemShop>() != null || item.GetComponentInParent<ItemShopHardware>() != null ||
                item.GetComponentInParent<ItemJobs>() != null || LockedRule(RuleOf(item))) return false;
            var button = item.GetComponent<Button>();
            return button == null || !WindowControls.Invokes(button, nameof(ScaleGrid.ChangeNumCols));
        }

        private static List<Selectable> FormControls() => PanelControls.Collect(FormRoot, IsFormControl);

        // Use the game's own references to name a control. The text beside it can be missing,
        // translated or laid out in a different order. Null leaves the name to PanelControls.
        private static string FormLabel(Selectable item)
        {
            string rule = RuleLabel(item);
            if (rule != null) return rule;
            if (item is TMP_InputField field)
            {
                string key = FieldKey(field);
                if (key != null) return Loc.Get(key);
                string hint = PanelControls.Clean((field.placeholder as TMP_Text)?.text);
                if (hint.Length > 0 && !hint.StartsWith("Enter text", System.StringComparison.OrdinalIgnoreCase)) return hint;
                string name = PanelControls.Words(FieldNoise.Replace(field.name, " "));
                return name.Length > 0 ? name : Loc.Get("browser_form_text_field");
            }
            if (item is TMP_Dropdown menu)
            {
                var isp = menu.GetComponentInParent<ISPPanel>();
                if (isp != null && menu == isp.dropDomain) return Loc.Get("web_domain_ending");
                if (!IsShop(GetCurrentPanelIndex())) return null;
                var library = menu.GetComponentInParent<BrowserHackshop>();
                if (menu.name == "BankAccount") return Loc.Get("web_pay_from");
                if (menu == _browser.filterDropdownPerm || menu.name == "DropdownPerm") return Loc.Get("web_permissions");
                if ((library != null && menu == library.libraryId) || menu.name == "Dropdown Libs") return Loc.Get("web_library");
                return Loc.Get("web_category");
            }
            if (item is Button button)
            {
                if (WindowControls.Invokes(button, nameof(BrowserHackshop.OnClickRumor))) return Loc.Get("web_rumor");
                if (WindowControls.Invokes(button, nameof(BrowserHackshop.OnClickDownloadCreds))) return Loc.Get("web_buy_credentials");
                if (WindowControls.Invokes(button, nameof(BrowserHackshop.OnClickSellCreds))) return Loc.Get("web_sell_credentials");
                if (WindowControls.Invokes(button, nameof(BrowserHackshop.OnSearchExploits))) return Loc.Get("web_search_exploits");
            }
            return null;
        }

        private static string FieldKey(TMP_InputField field)
        {
            if (field == _browser.bank_account) return "web_account_number";
            if (field == _browser.passwordLogin || field == _browser.passwordRegister || field == _browser.passwordMail)
                return "web_password";
            if (field == _browser.mailAddress) return "web_email";
            if (field == _browser.mailUser) return "web_email_name";
            if (field == _browser.reportPublicIp) return "web_public_ip";
            var isp = field.GetComponentInParent<ISPPanel>();
            if (isp != null && field == isp.inputDomain) return "web_domain";
            var coin = field.GetComponentInParent<CurrencyPanel>();
            if (coin != null)
                return field == coin.coinInput ? "web_coin" : field == coin.userInput ? "web_user" :
                    field == coin.passInput ? "web_password" : null;
            if (GetCurrentPanelIndex() == 12) return "web_library_version";
            return null;
        }

        private static string DescribeForm(List<Selectable> controls, int index) =>
            Loc.Get("dialog_control", PanelControls.Describe(controls[index], FormLabel), index + 1, controls.Count);

        /// <summary>Tab focuses controls. Up and Down review them without changing anything.</summary>
        private static void UpdateFormPanel()
        {
            if (IsRouter(GetCurrentPanelIndex()) && UpdateRules()) return;
            if (!WindowControls.HasKey) return;
            var controls = FormControls();
            int index = WindowControls.Selection(controls);
            var current = index < 0 ? null : controls[index];
            if (_formElementIndex >= controls.Count) _formElementIndex = -1;

            if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow))
            {
                if (current is TMP_InputField text && text.isFocused && text.multiLine) return;
                if (controls.Count == 0) return;
                PanelControls.Reset();
                if (index >= 0) _formElementIndex = index;
                Deselect();
                _formElementIndex = WindowControls.Move(_formElementIndex, controls.Count);
                ScreenReader.Say(DescribeForm(controls, _formElementIndex));
                return;
            }
            if (Main.EnterPressed && current == null)
            {
                if (_formElementIndex < 0 || EventSystem.current?.currentSelectedGameObject != null) return;
                var reviewed = controls[_formElementIndex];
                if (reviewed is Button button)
                {
                    _formElementIndex = -1;
                    ScreenReader.Say(Loc.Get("browser_form_activated", PanelControls.Describe(button, FormLabel)));
                    button.onClick.Invoke();
                    return;
                }
                WindowControls.Select(reviewed);
                ScreenReader.Say(DescribeForm(controls, _formElementIndex));
                return;
            }
            // The event system submits these once by itself.
            if (WindowControls.Activate && (current is Button || current is TMP_InputField)) return;
            if (Input.GetKeyDown(KeyCode.Tab) && current == null && _formElementIndex >= 0)
            {
                // Continue from the control that was reviewed last.
                PanelControls.Reset();
                _formElementIndex = WindowControls.Next(_formElementIndex, controls.Count, Main.ShiftHeld);
                WindowControls.Select(controls[_formElementIndex]);
                ScreenReader.Say(DescribeForm(controls, _formElementIndex));
                return;
            }
            if (current == null && Input.GetKeyDown(KeyCode.F2))
            {
                AnnounceCurrentState();
                return;
            }
            if (current == null && !Input.GetKeyDown(KeyCode.Tab) && !Input.GetKeyDown(KeyCode.F5)) return;
            PanelControls.Update(FormRoot, false, true, FormLabel, IsFormControl);
            _formElementIndex = WindowControls.Selection(controls);
        }

        private static void Deselect()
        {
            var events = EventSystem.current;
            var selected = events?.currentSelectedGameObject;
            if (selected != null && DesktopHandler.Owner(selected.transform) == _browser) events.SetSelectedGameObject(null);
        }

        private static List<Component> Cards(int panel)
        {
            var cards = new List<Component>();
            if (IsJobs(panel))
            {
                int list = panel == 7 ? 3 : 4;
                if (_browser.contentShop == null || list >= _browser.contentShop.Count) return cards;
                foreach (Transform child in _browser.contentShop[list])
                {
                    var job = child.GetComponent<ItemJobs>();
                    if (job != null && job.gameObject.activeInHierarchy) cards.Add(job);
                }
                return cards;
            }
            foreach (var item in GetListaItems() ?? new List<ItemShop>())
                if (item != null && item.gameObject.activeInHierarchy) cards.Add(item);
            foreach (var item in GetListaItemsHw() ?? new List<ItemShopHardware>())
                if (item != null && item.gameObject.activeInHierarchy) cards.Add(item);
            return cards;
        }

        private static void AnnounceCard(List<Component> cards, int index)
        {
            if (cards[index] is ItemJobs) AnnounceJob((ItemJobs)cards[index], index, cards.Count);
            else AnnounceShopItem(cards, index, cards.Count);
        }

        private static string CardName(Component card) => PanelControls.Clean(
            card is ItemJobs job ? job.title?.text : card is ItemShopHardware part ? part.nombre?.text : ((ItemShop)card).nombre?.text);

        // Choosing a bank account or a library leaves the list unchanged.
        private static bool FiltersCards(TMP_Dropdown menu)
        {
            var changed = menu.onValueChanged;
            for (int i = 0; i < changed.GetPersistentEventCount(); i++)
                if (changed.GetPersistentMethodName(i).StartsWith("OnFilter")) return true;
            return false;
        }

        /// <summary>Arrows move through shop items or jobs. Tab reaches the filters and the other sections.</summary>
        private static void UpdateCards(int panel)
        {
            if (!WindowControls.HasKey) return;
            var cards = Cards(panel);
            int card = _card == null ? -1 : cards.IndexOf(_card);
            if (card < 0) _card = null;
            var controls = FormControls();
            int index = WindowControls.Selection(controls);

            if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow) ||
                (WindowControls.Step && !Main.EditingText))
            {
                PanelControls.Reset();
                Deselect();
                if (cards.Count == 0)
                {
                    ScreenReader.Say(Loc.Get("browser_cards_empty"));
                    return;
                }
                card = WindowControls.Move(card, cards.Count);
                _card = cards[card];
                AnnounceCard(cards, card);
            }
            else if (Input.GetKeyDown(KeyCode.F5) && !Main.ShiftHeld)
            {
                string names = string.Join(". ", cards.ConvertAll(CardName).ToArray());
                ScreenReader.Say(names.Length > 0 ? names : Loc.Get("browser_cards_empty"));
            }
            else if (index >= 0 || Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.F5))
            {
                var menu = index >= 0 ? controls[index] as TMP_Dropdown : null;
                int before = menu != null ? menu.value : 0;
                PanelControls.Update(FormRoot, false, true, FormLabel, IsFormControl);
                if (menu != null && menu.value != before && FiltersCards(menu))
                    ScreenReader.SayQueued(Loc.Get("browser_shop_loaded", Cards(panel).Count));
            }
            else if (Input.GetKeyDown(KeyCode.F2))
            {
                if (_card != null) AnnounceCard(cards, card);
                else AnnounceCurrentState();
            }
            else if (Main.EnterPressed && _card != null)
            {
                DebugLogger.LogInput("Enter", $"Open {CardName(_card)}");
                if (_card is ItemJobs job) job.OnClick();
                else if (_card is ItemShopHardware part) part.OnBuy();
                else ((ItemShop)_card).OnBuy();
            }
        }
    }
}
