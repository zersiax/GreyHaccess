using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using Dom;
using HarmonyLib;
using MelonLoader;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GreyHaccess
{
    /// <summary>
    /// Handles accessibility for the HtmlBrowser (web browser).
    /// Announces panel changes, search results, errors, and provides
    /// keyboard navigation for search, shop, jobs, bank, bookmarks, etc.
    /// </summary>
    public static partial class BrowserHandler
    {
        #region Fields

        private static HtmlBrowser _browser;

        internal static void FocusWindow(HtmlBrowser window)
        {
            if (_browser == window) return;
            CancelPayment();
            _browser = window;
            _camOpen = false;
            _searchIndex = _transactionIndex = -1;
            _bookmarkIndex = 0;
            _card = null;
            PanelControls.Reset();
            _webItems.Clear();
            _webItemIndex = _formElementIndex = -1;
        }

        // A delayed response from another browser must not redirect keyboard
        // navigation or move the text cursor out of the foreground window.
        private static bool UseFocusedBrowser(HtmlBrowser window)
        {
            if (!window.isActiveAndEnabled || !window.IsFocused() || DesktopHandler.HasDesktopFocus ||
                Main.OverlayActive) return false;
            FocusWindow(window);
            return true;
        }

        internal static bool HandlesTab
        {
            get
            {
                if (_browser == null || !_browser.isActiveAndEnabled || DesktopHandler.HasDesktopFocus ||
                    !_browser.IsFocused()) return false;
                if (BookmarksOpen) return true;
                int panel = GetCurrentPanelIndex();
                return panel == 0 || panel == 10 || IsFormPanel(panel);
            }
        }

        private static int _searchIndex = -1;
        private static int _transactionIndex = -1;

        /// <summary>Cached reflection field for WebAddressItem.address (private TMP_Text).</summary>
        private static FieldInfo _webAddressField;

        /// <summary>Cached reflection field for HtmlBrowser.currentPanel (private enum).</summary>
        private static FieldInfo _currentPanelField;

        /// <summary>Cached reflection field for HtmlBrowser.listaItems (private List&lt;ItemShop&gt;).</summary>
        private static FieldInfo _listaItemsField;

        /// <summary>Cached reflection field for HtmlBrowser.listaItemsHw (private List&lt;ItemShopHardware&gt;).</summary>
        private static FieldInfo _listaItemsHwField;

        /// <summary>Cached reflection field for HtmlBrowser.panelCustom (private HtmlUIPanelCustom).</summary>
        private static FieldInfo _panelCustomField;

        /// <summary>Ordered list of content items on the current web page (text blocks + interactive elements).</summary>
        private static List<WebPageItem> _webItems = new List<WebPageItem>();

        /// <summary>Current index in the web items list.</summary>
        private static int _webItemIndex = -1;

        /// <summary>Current index in the generic form element list for non-web panels.</summary>
        private static int _formElementIndex = -1;

        /// <summary>Represents a single item on a web page: either a text block or an interactive element.</summary>
        private struct WebPageItem
        {
            public string Text;
            public PowerUI.HtmlElement Element;
            public bool IsInteractive;
        }

        /// <summary>Panel name mapping from SubPanelWebs int to readable string.</summary>
        private static readonly string[] PanelNames = new string[]
        {
            "Web",              // 0
            "Bank Login",       // 1
            "Bank Register",    // 2
            "Bank",             // 3 BankProgram
            "Mail Register",    // 4
            "Shop",             // 5
            "Hack Shop Tools",  // 6
            "Jobs",             // 7
            "Router Ports",     // 8
            "Router Help",      // 9
            "Search",           // 10
            "No Internet",      // 11
            "Hack Shop Exploits", // 12
            "Firewall",         // 13
            "CCTV",             // 14
            "Police Report",    // 15
            "Police Jobs",      // 16
            "ISP Config",       // 17
            "Create Currency",  // 18
            "CTF",              // 19
            "Find Device Manual" // 20
        };

        #endregion

        #region Registration

        /// <summary>
        /// Registers Harmony patches for browser accessibility.
        /// </summary>
        public static void Register(HarmonyLib.Harmony harmony)
        {
            try
            {
                // Cache reflection fields
                _currentPanelField = AccessTools.Field(typeof(HtmlBrowser), "currentPanel");
                _webAddressField = AccessTools.Field(typeof(WebAddressItem), "address");
                _listaItemsField = AccessTools.Field(typeof(HtmlBrowser), "listaItems");
                _listaItemsHwField = AccessTools.Field(typeof(HtmlBrowser), "listaItemsHw");
                _panelCustomField = AccessTools.Field(typeof(HtmlBrowser), "panelCustom");

                RegisterForms(harmony);
                RegisterRouter(harmony);
                RegisterCameras(harmony);

                // ShowPanel — announce panel name
                var showPanelMethod = AccessTools.Method(typeof(HtmlBrowser), "ShowPanel");
                if (showPanelMethod != null)
                {
                    harmony.Patch(showPanelMethod,
                        postfix: new HarmonyMethod(typeof(BrowserHandler), nameof(ShowPanel_Postfix)));
                    MelonLogger.Msg("Patched HtmlBrowser.ShowPanel");
                }
                else
                {
                    MelonLogger.Warning("HtmlBrowser.ShowPanel not found — panel announcements may not work");
                }

                // SetFocus — capture browser reference and announce panel on focus
                var setFocusMethod = AccessTools.Method(typeof(HtmlBrowser), "SetFocus");
                if (setFocusMethod != null)
                {
                    harmony.Patch(setFocusMethod,
                        postfix: new HarmonyMethod(typeof(BrowserHandler), nameof(SetFocus_Postfix)));
                    MelonLogger.Msg("Patched HtmlBrowser.SetFocus");
                }

                // SyncSearchResults — announce result count
                var syncSearchMethod = AccessTools.Method(typeof(HtmlBrowser), "SyncSearchResults");
                if (syncSearchMethod != null)
                {
                    harmony.Patch(syncSearchMethod,
                        postfix: new HarmonyMethod(typeof(BrowserHandler), nameof(SyncSearchResults_Postfix)));
                    MelonLogger.Msg("Patched HtmlBrowser.SyncSearchResults");
                }

                // ResumeConnectionWeb — announce page loaded
                var resumeWebMethod = AccessTools.Method(typeof(HtmlBrowser), "ResumeConnectionWeb",
                    new Type[] { typeof(string), typeof(HelperWebComputer), typeof(bool) });
                if (resumeWebMethod != null)
                {
                    harmony.Patch(resumeWebMethod,
                        postfix: new HarmonyMethod(typeof(BrowserHandler), nameof(ResumeConnectionWeb_Postfix)));
                    MelonLogger.Msg("Patched HtmlBrowser.ResumeConnectionWeb");
                }

                // CloseConnection — announce error/not-found
                var closeConnMethod = AccessTools.Method(typeof(HtmlBrowser), "CloseConnection",
                    new Type[] { typeof(string) });
                if (closeConnMethod != null)
                {
                    harmony.Patch(closeConnMethod,
                        postfix: new HarmonyMethod(typeof(BrowserHandler), nameof(CloseConnection_Postfix)));
                    MelonLogger.Msg("Patched HtmlBrowser.CloseConnection");
                }

                // ShowMessage — announce error message
                var showMsgMethod = AccessTools.Method(typeof(HtmlBrowser), "ShowMessage",
                    new Type[] { typeof(string) });
                if (showMsgMethod != null)
                {
                    harmony.Patch(showMsgMethod,
                        postfix: new HarmonyMethod(typeof(BrowserHandler), nameof(ShowMessage_Postfix)));
                    MelonLogger.Msg("Patched HtmlBrowser.ShowMessage");
                }

                harmony.Patch(AccessTools.Method(typeof(TransactionsPanel), nameof(TransactionsPanel.OnResumeMessage)),
                    postfix: new HarmonyMethod(typeof(BrowserHandler), nameof(PaymentResult)));

                // PlayerLoginBank — announce balance
                var bankLoginMethod = AccessTools.Method(typeof(HtmlBrowser), "PlayerLoginBank",
                    new Type[] { typeof(string), typeof(byte[]) });
                if (bankLoginMethod != null)
                {
                    harmony.Patch(bankLoginMethod,
                        postfix: new HarmonyMethod(typeof(BrowserHandler), nameof(PlayerLoginBank_Postfix)));
                    MelonLogger.Msg("Patched HtmlBrowser.PlayerLoginBank");
                }

                // ResumeConnectionWindowFilesShop — announce shop items
                var shopMethod = AccessTools.Method(typeof(HtmlBrowser), "ResumeConnectionWindowFilesShop");
                if (shopMethod != null)
                {
                    harmony.Patch(shopMethod,
                        postfix: new HarmonyMethod(typeof(BrowserHandler), nameof(ResumeShop_Postfix)));
                    MelonLogger.Msg("Patched HtmlBrowser.ResumeConnectionWindowFilesShop");
                }

                // ResumeConnectionAllJobs — announce job count
                var jobsMethod = AccessTools.Method(typeof(HtmlBrowser), "ResumeConnectionAllJobs",
                    new Type[] { typeof(string) });
                if (jobsMethod != null)
                {
                    harmony.Patch(jobsMethod,
                        postfix: new HarmonyMethod(typeof(BrowserHandler), nameof(ResumeJobs_Postfix)));
                    MelonLogger.Msg("Patched HtmlBrowser.ResumeConnectionAllJobs");
                }

                // ResumeShowExploits — announce exploit count
                var exploitsMethod = AccessTools.Method(typeof(HtmlBrowser), "ResumeShowExploits",
                    new Type[] { typeof(byte[]) });
                if (exploitsMethod != null)
                {
                    harmony.Patch(exploitsMethod,
                        postfix: new HarmonyMethod(typeof(BrowserHandler), nameof(ResumeExploits_Postfix)));
                    MelonLogger.Msg("Patched HtmlBrowser.ResumeShowExploits");
                }

                // PanelWebHelper.ShowMessage — announce form submission messages
                // (e.g., "Check your mail" after registration, bank errors via panelWebHelper)
                var panelHelperShowMsg = AccessTools.Method(typeof(PanelWebHelper), "ShowMessage",
                    new Type[] { typeof(string) });
                if (panelHelperShowMsg != null)
                {
                    harmony.Patch(panelHelperShowMsg,
                        postfix: new HarmonyMethod(typeof(BrowserHandler), nameof(PanelWebHelper_ShowMessage_Postfix)));
                    MelonLogger.Msg("Patched PanelWebHelper.ShowMessage");
                }

                MelonLogger.Msg("BrowserHandler patches registered");
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"BrowserHandler.Register failed: {ex.Message}");
            }
        }

        #endregion

        #region Patch Callbacks

        /// <summary>
        /// Captures browser reference and announces panel when browser gets focus.
        /// </summary>
        private static void SetFocus_Postfix(HtmlBrowser __instance)
        {
            try
            {
                if (!UseFocusedBrowser(__instance)) return;
                // Clear stale items when browser regains focus (user may have navigated with mouse)
                _webItems.Clear();
                _webItemIndex = -1;

                int panelIndex = GetCurrentPanelIndex();
                string panelName = GetPanelName(panelIndex);
                // Some fields focus their window again when this mod selects them.
                if (WindowControls.Selecting || DesktopHandler.Switching || Main.OverlayActive) return;
                DebugLogger.Log(LogCategory.Handler, "Browser", $"SetFocus: panel {panelName} ({panelIndex})");
                ScreenReader.Say(Loc.Get("browser_panel", panelName));
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Browser", $"SetFocus_Postfix error: {ex.Message}");
            }
        }

        /// <summary>
        /// Announces panel name when browser navigates to a new panel.
        /// </summary>
        private static void ShowPanel_Postfix(HtmlBrowser __instance)
        {
            try
            {
                // A new camera picture starts a new session, even at the same position.
                if (__instance == _browser) _camOpen = false;
                if (!UseFocusedBrowser(__instance)) return;
                int panelIndex = GetCurrentPanelIndex();
                string panelName = GetPanelName(panelIndex);
                CancelPayment();
                _searchIndex = -1;
                _card = null;
                PanelControls.Reset();
                _transactionIndex = -1;
                _webItemIndex = -1;
                _webItems.Clear();
                _formElementIndex = -1;
                _rule = _addedRule = null;

                DebugLogger.Log(LogCategory.Handler, "Browser", $"Panel: {panelName} ({panelIndex})");
                string announcement = Loc.Get("browser_panel", panelName);

                // Add context for specific panels
                if (panelIndex == 10) // Search
                {
                    announcement += ". " + Loc.Get("browser_search_hint");
                    if (!BookmarksOpen) FocusSearchInput();
                }
                else if (panelIndex == 1) // BankLogin
                    announcement += ". " + Loc.Get("browser_bank_login_hint");
                else if (IsRouter(panelIndex) && !_routerLoading)
                    announcement += ". " + CountRules(Rules());

                ScreenReader.Say(announcement);
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Browser", $"ShowPanel_Postfix error: {ex.Message}");
            }
        }

        /// <summary>
        /// Announces search result count and page number.
        /// </summary>
        private static void SyncSearchResults_Postfix(HtmlBrowser __instance,
            List<string> results, int page, bool nextPage)
        {
            try
            {
                if (!UseFocusedBrowser(__instance)) return;
                _searchIndex = -1;
                int count = results?.Count ?? 0;
                string announcement = Loc.Get("browser_search_results", count, page);
                DebugLogger.Log(LogCategory.Handler, "Browser", $"Search: {count} results, page {page}");
                ScreenReader.Say(announcement);
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Browser", $"SyncSearchResults_Postfix error: {ex.Message}");
            }
        }

        /// <summary>
        /// Announces page loaded with text content from the HTML document.
        /// </summary>
        private static void ResumeConnectionWeb_Postfix(HtmlBrowser __instance)
        {
            try
            {
                if (!UseFocusedBrowser(__instance)) return;
                // Clear stale web page items — new page content loaded
                _webItems.Clear();
                _webItemIndex = -1;

                string url = ReadField(__instance.barAddress);
                string pageText = GetWebPageText();

                string announcement;
                if (!string.IsNullOrEmpty(pageText))
                {
                    announcement = Loc.Get("browser_page_content", url, pageText);
                }
                else
                {
                    announcement = Loc.Get("browser_page_loaded") + ". " + url;
                }

                DebugLogger.Log(LogCategory.Handler, "Browser", $"Page loaded: {url}, text length: {pageText?.Length ?? 0}");
                ScreenReader.Say(announcement);
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Browser", $"ResumeConnectionWeb_Postfix error: {ex.Message}");
            }
        }

        /// <summary>
        /// Announces connection errors.
        /// </summary>
        private static void CloseConnection_Postfix(HtmlBrowser __instance, string msg)
        {
            try
            {
                if (!UseFocusedBrowser(__instance)) return;
                string announcement;
                if (string.IsNullOrEmpty(msg) || msg.Contains("ip address not found"))
                    announcement = Loc.Get("browser_not_found");
                else if (msg.Equals("url_not_found"))
                    announcement = Loc.Get("browser_url_not_found");
                else if (msg.Equals("no_net_access"))
                    announcement = Loc.Get("browser_no_internet");
                else
                    announcement = Loc.Get("browser_connection_closed", msg);

                DebugLogger.Log(LogCategory.Handler, "Browser", $"Connection closed: {msg}");
                ScreenReader.Say(announcement);
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Browser", $"CloseConnection_Postfix error: {ex.Message}");
            }
        }

        /// <summary>
        /// Announces error messages shown in the browser.
        /// </summary>
        private static void ShowMessage_Postfix(HtmlBrowser __instance)
        {
            try
            {
                if (!UseFocusedBrowser(__instance)) return;
                CancelPayment();
                ReadMessage(__instance);
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Browser", $"ShowMessage_Postfix error: {ex.Message}");
            }
        }

        /// <summary>
        /// Announces messages from PanelWebHelper (form submission results like
        /// "Check your mail", bank registration confirmations, etc.)
        /// </summary>
        private static void PanelWebHelper_ShowMessage_Postfix(PanelWebHelper __instance, string message)
        {
            try
            {
                if (DesktopHandler.Owner(__instance) is HtmlBrowser web && UseFocusedBrowser(web))
                    ScreenReader.Say((message ?? "").CensorAddress());
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Browser", $"PanelWebHelper_ShowMessage error: {ex.Message}");
            }
        }

        /// <summary>
        /// Announces bank login with balance and account.
        /// </summary>
        private static void PlayerLoginBank_Postfix(HtmlBrowser __instance)
        {
            try
            {
                if (!UseFocusedBrowser(__instance)) return;
                string balance = __instance.balanceBank?.text ?? "$0";
                string account = BankAccountLabel();
                ScreenReader.Say(Loc.Get("browser_bank_logged", account, balance));
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Browser", $"PlayerLoginBank_Postfix error: {ex.Message}");
            }
        }

        /// <summary>
        /// Announces shop item count after items load.
        /// </summary>
        private static void ResumeShop_Postfix(HtmlBrowser __instance)
        {
            try
            {
                if (!UseFocusedBrowser(__instance)) return;
                _card = null;
                var items = GetListaItems();
                var hwItems = GetListaItemsHw();
                int swCount = items?.Count ?? 0;
                int hwCount = hwItems?.Count ?? 0;
                DebugLogger.Log(LogCategory.Handler, "Browser", $"Shop loaded: {swCount} software, {hwCount} hardware");
                ScreenReader.Say(Loc.Get("browser_shop_loaded", swCount + hwCount));
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Browser", $"ResumeShop_Postfix error: {ex.Message}");
            }
        }

        /// <summary>
        /// Announces job count after jobs load.
        /// </summary>
        private static void ResumeJobs_Postfix(HtmlBrowser __instance, string info)
        {
            try
            {
                if (!UseFocusedBrowser(__instance)) return;
                _card = null;
                // Count jobs from the info JSON if available
                int count = 0;
                if (!string.IsNullOrEmpty(info))
                {
                    // Count by looking at current content shop children
                    int panelIndex = GetCurrentPanelIndex();
                    int shopIdx = (panelIndex == 7) ? 3 : 4; // Jobs=7 -> contentShop[3], PoliceJobs=16 -> contentShop[4]
                    if (_browser.contentShop != null && shopIdx < _browser.contentShop.Count)
                    {
                        count = _browser.contentShop[shopIdx].childCount;
                    }
                }
                DebugLogger.Log(LogCategory.Handler, "Browser", $"Jobs loaded: {count}");
                ScreenReader.Say(Loc.Get("browser_jobs_loaded", count));
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Browser", $"ResumeJobs_Postfix error: {ex.Message}");
            }
        }

        /// <summary>
        /// Announces exploit count after exploits load.
        /// </summary>
        private static void ResumeExploits_Postfix(HtmlBrowser __instance)
        {
            try
            {
                if (!UseFocusedBrowser(__instance)) return;
                _card = null;
                var items = GetListaItems();
                int count = items?.Count ?? 0;
                DebugLogger.Log(LogCategory.Handler, "Browser", $"Exploits loaded: {count}");
                ScreenReader.Say(Loc.Get("browser_exploits_loaded", count));
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Browser", $"ResumeExploits_Postfix error: {ex.Message}");
            }
        }

        #endregion

        #region Update

        /// <summary>
        /// Called from Main.OnUpdate(). Handles browser navigation keys.
        /// </summary>
        public static void Update()
        {
            if (_browser == null || !_browser.isActiveAndEnabled || !_browser.IsFocused()) return;
            if (MessageOpen)
            {
                if (!Main.ControlHeld && !Main.AltHeld) UpdateMessage();
                return;
            }
            if (Main.ControlHeld)
            {
                if (ReviewCameraNote()) return;
                if (!Main.AltHeld && !Main.ShiftHeld && Input.GetKeyDown(KeyCode.L)) FocusAddress();
                return;
            }

            // The browser owns its Alt shortcuts even during address entry.
            if (Main.AltHeld)
            {
                ProcessNavigationKeys();
                return;
            }
            if (BookmarksOpen)
            {
                UpdateBookmarks();
                return;
            }
            var address = _browser.barAddress;
            if (address != null && EventSystem.current?.currentSelectedGameObject == address.gameObject &&
                (address.isFocused || Main.EnterPressed) && !Input.GetKeyDown(KeyCode.Tab))
            {
                // Leave native text editing and address submission to the field.
                if (Input.GetKeyDown(KeyCode.F2)) ScreenReader.Say(PanelControls.Field(address, Loc.Get("browser_address")));
                return;
            }

            int panel = GetCurrentPanelIndex();
            if (panel == 3)
            {
                if (WindowControls.HasKey) UpdateBank();
                return;
            }
            // The camera picture turns with the arrows, so the form review stays off there.
            if (panel == CameraPanel && UpdateCamera()) return;

            if (Input.GetKeyDown(KeyCode.F2) && (panel == 0 || panel == 10))
            {
                AnnounceCurrentState();
                return;
            }

            switch (panel)
            {
                case 0: // Web — navigate interactive page elements
                    UpdateWebPage();
                    break;
                case 10: // PanelSearch — always handle, deselect input on arrow keys
                    UpdateSearch();
                    break;
                case 5: // Shop
                case 6: // HackShopTools
                case 7: // Jobs
                case 12: // HackShopExploits
                case 16: // PoliceJobs
                    UpdateCards(panel);
                    break;
                default: // Generic form panels (MailRegister, BankLogin, BankRegister, ISPConfig, etc.)
                    UpdateFormPanel();
                    break;
            }
        }

        #endregion

        #region Navigation Keys

        private static void FocusAddress()
        {
            var address = _browser.barAddress;
            if (address == null || !address.isActiveAndEnabled || !address.IsInteractable() || address.readOnly)
            {
                ScreenReader.Say(Loc.Get("browser_address_unavailable"));
                return;
            }
            HideBookmarks();
            GetPowerUIDocument()?.htmlActiveElement?.blur();
            _searchIndex = _webItemIndex = _formElementIndex = -1;
            address.Select();
            address.ActivateInputField();
            address.selectionStringAnchorPosition = 0;
            address.selectionStringFocusPosition = address.text.Length;
            ScreenReader.Say(PanelControls.Field(address, Loc.Get("browser_address")));
        }

        /// <summary>Processes Alt shortcuts before handing keys to the current panel.</summary>
        private static void ProcessNavigationKeys()
        {
            // The new page would otherwise load behind the bookmarks, which keep the keys.
            if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.RightArrow) ||
                Input.GetKeyDown(KeyCode.H) || Input.GetKeyDown(KeyCode.R)) HideBookmarks();
            if (Input.GetKeyDown(KeyCode.LeftArrow))
            {
                DebugLogger.LogInput("Alt+Left", "Browser back");
                _browser.OnBack();
            }
            else if (Input.GetKeyDown(KeyCode.RightArrow))
            {
                DebugLogger.LogInput("Alt+Right", "Browser forward");
                _browser.OnForward();
            }
            else if (Input.GetKeyDown(KeyCode.H))
            {
                DebugLogger.LogInput("Alt+H", "Browser home");
                _browser.EnterWebHome();
            }
            else if (Input.GetKeyDown(KeyCode.R))
            {
                DebugLogger.LogInput("Alt+R", "Browser reload");
                _browser.Reload();
            }
            else if (Input.GetKeyDown(KeyCode.B))
            {
                DebugLogger.LogInput("Alt+B", "Browser bookmarks");
                ToggleBookmarks();
            }
            else if (GetCurrentPanelIndex() == 10 && !BookmarksOpen)
            {
                if (Input.GetKeyDown(KeyCode.N))
                {
                    DebugLogger.LogInput("Alt+N", "Search new/recent");
                    _browser.ShowRecentWebs(Database.TypeWebSearch.NEW);
                    ScreenReader.Say(Loc.Get("browser_filter_new"));
                }
                else if (Input.GetKeyDown(KeyCode.P))
                {
                    DebugLogger.LogInput("Alt+P", "Search popular");
                    _browser.ShowRecentWebs(Database.TypeWebSearch.POPULAR);
                    ScreenReader.Say(Loc.Get("browser_filter_popular"));
                }
                else if (Input.GetKeyDown(KeyCode.L))
                {
                    DebugLogger.LogInput("Alt+L", "Search lucky");
                    _browser.ShowRecentWebs(Database.TypeWebSearch.LUCKY);
                    ScreenReader.Say(Loc.Get("browser_filter_lucky"));
                }
            }
        }

        /// <summary>
        /// Announces current URL and panel name via F2.
        /// </summary>
        private static void AnnounceCurrentState()
        {
            int panel = GetCurrentPanelIndex();
            string panelName = GetPanelName(panel);
            string url = ReadField(_browser.barAddress);

            string announcement = Loc.Get("browser_current_state", panelName, url);

            // Panel-specific extra info
            switch (panel)
            {
                case 0: // Web — read page text
                    string pageText = GetWebPageText();
                    if (!string.IsNullOrEmpty(pageText))
                        announcement = Loc.Get("browser_page_content", url, pageText);
                    break;
                case 3: // BankProgram
                    string balance = _browser.balanceBank?.text ?? "";
                    if (!string.IsNullOrEmpty(balance))
                        announcement += ". " + Loc.Get("browser_bank_balance", balance);
                    break;
                case 14: // CCTV
                    if (_browser.browserCam?.title != null)
                        announcement += ". " + _browser.browserCam.title.text;
                    break;
                case 8: // PanelPorts
                case 13: // PanelFirewall
                    announcement += ". " + CountRules(Rules());
                    break;
                case 15: // PoliceReport
                    string ip = ReadField(_browser.reportPublicIp);
                    string file = _browser.attachFileName?.text ?? "";
                    if (!string.IsNullOrEmpty(ip))
                        announcement += ". " + Loc.Get("browser_police_info", ip, file);
                    break;
                case 4: // MailRegister
                    string mailUser = ReadField(_browser.mailUser);
                    if (!string.IsNullOrEmpty(mailUser))
                        announcement += ". " + Loc.Get("browser_mail_user", mailUser);
                    break;
            }

            DebugLogger.LogInput("F2", $"Browser state: {panelName}, {url}");
            ScreenReader.Say(announcement);
        }

        #endregion

        #region Search Navigation

        /// <summary>
        /// Handles Up/Down/Enter for search result navigation.
        /// Deselects the search input when navigating results.
        /// </summary>
        private static void UpdateSearch()
        {
            if (!IsAnyInputFocused() && (Input.GetKeyDown(KeyCode.PageDown) || Input.GetKeyDown(KeyCode.PageUp)))
            {
                ChangePage(Input.GetKeyDown(KeyCode.PageDown));
                return;
            }
            if (_browser.parentSearch == null) return;

            var results = GetSearchResults();
            int count = results?.Count ?? 0;

            // Escape or Tab: re-focus search input (always available on search panel)
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Tab))
            {
                _searchIndex = -1;
                FocusSearchInput();
                ScreenReader.Say(_browser.inputSearch != null ?
                    PanelControls.Field(_browser.inputSearch, Loc.Get("browser_search_input")) : Loc.Get("browser_search_input"));
                return;
            }

            // No results — don't intercept arrow keys, let the input field handle them
            if (count == 0) return;

            // Results exist — handle navigation
            if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow))
            {
                // Deselect input so we can navigate results
                DeselectSearchInput();

                if (Input.GetKeyDown(KeyCode.UpArrow))
                {
                    _searchIndex = Math.Max(0, _searchIndex - 1);
                }
                else
                {
                    if (_searchIndex < 0)
                        _searchIndex = 0;
                    else
                        _searchIndex = Math.Min(count - 1, _searchIndex + 1);
                }
                AnnounceSearchResult(results, _searchIndex, count);
            }
            else if ((Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                && _searchIndex >= 0 && _searchIndex < count)
            {
                string address = GetSearchResultAddress(results[_searchIndex]);
                if (!string.IsNullOrEmpty(address))
                {
                    DebugLogger.LogInput("Enter", $"Visit search result: {address}");
                    _browser.ClickResultSearch(address);
                }
            }
        }

        /// <summary>
        /// Deselects the search input field to allow arrow key navigation.
        /// </summary>
        private static void DeselectSearchInput()
        {
            if (_browser.inputSearch != null && _browser.inputSearch.isFocused)
            {
                _browser.inputSearch.DeactivateInputField();
                var eventSystem = UnityEngine.EventSystems.EventSystem.current;
                if (eventSystem != null)
                    eventSystem.SetSelectedGameObject(null);
            }
        }

        /// <summary>
        /// Focuses the search input field so the user can type.
        /// </summary>
        private static void FocusSearchInput()
        {
            if (_browser?.inputSearch != null)
            {
                _browser.inputSearch.Select();
                _browser.inputSearch.ActivateInputField();
            }
        }

        /// <summary>
        /// Gets search result WebAddressItem transforms from parentSearch.
        /// Skips "ContentTop" and "Pages" children.
        /// </summary>
        private static List<Transform> GetSearchResults()
        {
            var results = new List<Transform>();
            for (int i = 0; i < _browser.parentSearch.childCount; i++)
            {
                var child = _browser.parentSearch.GetChild(i);
                if (child == null) continue;
                if (child.name.Equals("ContentTop") || child.name.Equals("Pages")) continue;

                // Only include WebAddressItem children (URLs), not content TMP_Text
                var addressItem = child.GetComponentInChildren<WebAddressItem>();
                if (addressItem != null)
                {
                    results.Add(child);
                }
            }
            return results;
        }

        /// <summary>
        /// Announces a search result by reading URL and description.
        /// </summary>
        private static void AnnounceSearchResult(List<Transform> results, int index, int count)
        {
            if (index < 0 || index >= count) return;

            var resultTransform = results[index];
            string url = GetSearchResultAddress(resultTransform);

            // Description is the next sibling TMP_Text after the WebAddressItem
            string description = "";
            int sibIdx = resultTransform.GetSiblingIndex();
            if (sibIdx + 1 < _browser.parentSearch.childCount)
            {
                var nextSibling = _browser.parentSearch.GetChild(sibIdx + 1);
                var tmpText = nextSibling?.GetComponent<TMP_Text>();
                if (tmpText != null && nextSibling.GetComponent<WebAddressItem>() == null)
                {
                    description = tmpText.text ?? "";
                }
            }

            string announcement = Loc.Get("browser_search_item", url, description, index + 1, count);
            DebugLogger.Log(LogCategory.Handler, "Browser", $"Search {index + 1}/{count}: {url}");
            ScreenReader.Say(announcement);
        }

        /// <summary>
        /// Gets the URL string from a search result via reflection on WebAddressItem.address.
        /// </summary>
        private static string GetSearchResultAddress(Transform resultTransform)
        {
            var addressItem = resultTransform.GetComponentInChildren<WebAddressItem>();
            if (addressItem == null) return "";

            try
            {
                if (_webAddressField != null)
                {
                    var tmpText = _webAddressField.GetValue(addressItem) as TMP_Text;
                    return tmpText?.text ?? "";
                }
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Browser", $"Reflection error: {ex.Message}");
            }

            return "";
        }

        #endregion

        #region Web Page Navigation

        /// <summary>
        /// Handles Up/Down/Tab/Enter navigation for web page content (panel 0).
        /// Items include text blocks and interactive elements in document order.
        /// </summary>
        private static void UpdateWebPage()
        {
            // Tab: jump to next interactive element only
            if (Input.GetKeyDown(KeyCode.Tab))
            {
                if (_browser.barAddress != null && EventSystem.current?.currentSelectedGameObject == _browser.barAddress.gameObject)
                    EventSystem.current.SetSelectedGameObject(null);
                if (_webItems.Count == 0) CollectWebPageItems();
                if (_webItems.Count == 0)
                {
                    ScreenReader.Say(Loc.Get("browser_web_no_elements"));
                    return;
                }

                bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                int dir = shift ? -1 : 1;
                int idx = _webItemIndex;

                // Find next interactive item
                for (int i = 0; i < _webItems.Count; i++)
                {
                    idx += dir;
                    if (idx >= _webItems.Count) idx = 0;
                    if (idx < 0) idx = _webItems.Count - 1;

                    if (_webItems[idx].IsInteractive)
                    {
                        _webItemIndex = idx;
                        AnnounceWebItem(_webItems[idx], idx);
                        return;
                    }
                }
                // No interactive elements found
                ScreenReader.Say(Loc.Get("browser_web_no_elements"));
                return;
            }

            // Up/Down: move through all items (text + interactive) in order
            if (Input.GetKeyDown(KeyCode.DownArrow))
            {
                if (_webItems.Count == 0) CollectWebPageItems();
                if (_webItems.Count == 0) return;

                if (_webItemIndex < 0)
                    _webItemIndex = 0;
                else
                    _webItemIndex = Math.Min(_webItems.Count - 1, _webItemIndex + 1);
                AnnounceWebItem(_webItems[_webItemIndex], _webItemIndex);
            }
            else if (Input.GetKeyDown(KeyCode.UpArrow))
            {
                if (_webItems.Count == 0) CollectWebPageItems();
                if (_webItems.Count == 0) return;

                _webItemIndex = Math.Max(0, _webItemIndex - 1);
                AnnounceWebItem(_webItems[_webItemIndex], _webItemIndex);
            }
            // Enter: activate current item if interactive
            else if ((Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                && _webItemIndex >= 0 && _webItemIndex < _webItems.Count
                && _webItems[_webItemIndex].IsInteractive)
            {
                ActivateWebElement(_webItems[_webItemIndex].Element);
            }
        }

        /// <summary>
        /// Walks the PowerUI DOM body in document order, collecting text blocks
        /// and interactive elements as a flat list of WebPageItems.
        /// </summary>
        private static void CollectWebPageItems()
        {
            _webItems.Clear();
            _webItemIndex = -1;

            try
            {
                var doc = GetPowerUIDocument();
                if (doc?.body == null) return;
                WalkDomNode(doc.body);
                DebugLogger.Log(LogCategory.Handler, "Browser", $"Web page: {_webItems.Count} items");
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Browser", $"CollectWebPageItems error: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// Recursively walks a DOM node. Interactive elements are added as-is.
        /// Non-interactive elements with direct text content become text items.
        /// </summary>
        private static void WalkDomNode(Dom.Node node)
        {
            if (node == null) return;

            // Text nodes (TextNode, RenderableTextNode, etc.) — extract their text directly
            if (node is Dom.CharacterData charData)
            {
                string text = charData.textContent ?? "";
                text = Regex.Replace(text, @"\s+", " ").Trim();
                if (text.Length > 0)
                {
                    _webItems.Add(new WebPageItem
                    {
                        Text = text,
                        Element = null,
                        IsInteractive = false
                    });
                }
                return;
            }

            // Interactive elements — add as interactive items, don't descend
            if (node is PowerUI.HtmlAnchorElement || node is PowerUI.HtmlButtonElement)
            {
                string text = ((PowerUI.HtmlElement)node).textContent?.Trim() ?? "";
                if (text.Length > 0 || node is PowerUI.HtmlAnchorElement)
                {
                    _webItems.Add(new WebPageItem
                    {
                        Text = text,
                        Element = (PowerUI.HtmlElement)node,
                        IsInteractive = true
                    });
                }
                return;
            }

            if (node is PowerUI.HtmlInputElement inputEl)
            {
                if (inputEl.Type != PowerUI.InputType.Hidden)
                {
                    _webItems.Add(new WebPageItem
                    {
                        Text = string.Equals(inputEl.type, "password", StringComparison.OrdinalIgnoreCase)
                            ? Loc.Get("install_password")
                            : inputEl.Value ?? inputEl.placeholder ?? inputEl.type ?? Loc.Get("browser_web_input"),
                        Element = inputEl,
                        IsInteractive = true
                    });
                }
                return;
            }

            // For all other elements, recurse into children.
            // This handles mixed content like <p>text<br/>more text</p> correctly
            // because text nodes are picked up by the CharacterData check above.
            var childNodes = node.childNodes;
            if (childNodes != null)
            {
                for (int i = 0; i < childNodes.length; i++)
                {
                    WalkDomNode(childNodes[i]);
                }
            }
        }

        /// <summary>
        /// Gets the PowerUI HtmlDocument from the panelCustom field.
        /// </summary>
        private static PowerUI.HtmlDocument GetPowerUIDocument()
        {
            if (_browser == null || _panelCustomField == null) return null;

            try
            {
                var panelCustom = _panelCustomField.GetValue(_browser) as PowerUI.HtmlUIPanelCustom;
                return panelCustom?.document;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Announces a web page item (text block or interactive element).
        /// </summary>
        private static void AnnounceWebItem(WebPageItem item, int index)
        {
            int count = _webItems.Count;

            if (!item.IsInteractive)
            {
                // Text block — just read the text
                ScreenReader.Say(item.Text);
                DebugLogger.Log(LogCategory.Handler, "Browser", $"WebItem {index + 1}/{count}: text - {item.Text}");
                return;
            }

            // Interactive element — announce with type prefix
            string type;
            string text = item.Text;

            if (item.Element is PowerUI.HtmlAnchorElement anchor)
            {
                type = Loc.Get("browser_web_link");
                string href = anchor.href ?? "";
                if (!string.IsNullOrEmpty(href) && !string.IsNullOrEmpty(text))
                    text += ", " + href;
                else if (!string.IsNullOrEmpty(href))
                    text = href;
            }
            else if (item.Element is PowerUI.HtmlInputElement inputEl)
            {
                string inputType = inputEl.type ?? "text";
                if (inputType == "submit" || inputType == "button")
                    type = Loc.Get("browser_web_button");
                else
                    type = Loc.Get("browser_web_input");
            }
            else if (item.Element is PowerUI.HtmlButtonElement)
            {
                type = Loc.Get("browser_web_button");
            }
            else
            {
                type = Loc.Get("browser_web_element");
            }

            // Collapse whitespace
            if (!string.IsNullOrEmpty(text))
                text = Regex.Replace(text, @"\s+", " ").Trim();

            string announcement = $"{type}: {text}";
            DebugLogger.Log(LogCategory.Handler, "Browser", $"WebItem {index + 1}/{count}: {type} - {text}");
            ScreenReader.Say(announcement);
        }

        /// <summary>
        /// Activates a web page element using the game's own navigation methods.
        /// Links: navigates via the browser's EnterWeb.
        /// Inputs/buttons: submits the form or focuses the field.
        /// </summary>
        private static void ActivateWebElement(PowerUI.HtmlElement element)
        {
            try
            {
                string desc = element.textContent?.Trim() ?? "";
                DebugLogger.LogInput("Enter", $"Activate web element: {desc}");

                // For text inputs, focus instead of click
                if (element is PowerUI.HtmlInputElement inputEl
                    && inputEl.Type != PowerUI.InputType.Submit
                    && inputEl.Type != PowerUI.InputType.Button)
                {
                    element.focus();
                    ScreenReader.Say(Loc.Get("browser_web_input_focused", WebInput(inputEl)));
                    return;
                }

                // Dispatch mousedown first — triggers onmousedown handlers
                // (game's AddListeners() registers OnButtonWebClick on mousedown)
                var mouseDownEvent = new PowerUI.MouseEvent();
                mouseDownEvent.type = "mousedown";
                mouseDownEvent.bubbles = true;
                element.dispatchEvent(mouseDownEvent);

                // Then dispatch click — triggers OnClickEvent for anchors (OnFollowLink)
                // and runs any onclick attributes
                element.click();

                // Clear web items so they're re-collected after content changes
                _webItems.Clear();
                _webItemIndex = -1;

                ScreenReader.Say(Loc.Get("browser_web_activated", desc));
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Browser", $"ActivateWebElement error: {ex.Message}");
            }
        }

        #endregion

        #region Shop Navigation

        /// <summary>
        /// Announces a shop item: name, description, price.
        /// </summary>
        private static void AnnounceShopItem(List<Component> items, int index, int count)
        {
            if (index < 0 || index >= count) return;

            var item = items[index];
            string name = "";
            string desc = "";
            string price = "";

            if (item is ItemShopHardware hwItem)
            {
                name = hwItem.nombre?.text ?? "";
                desc = hwItem.description?.text ?? "";
                price = hwItem.precio?.text ?? "";
                string tag = hwItem.tagText?.text ?? "";
                if (!string.IsNullOrEmpty(tag))
                    name = tag + ": " + name;
            }
            else if (item is ItemShop shopItem)
            {
                name = shopItem.nombre?.text ?? "";
                desc = shopItem.description?.text ?? "";
            }

            string announcement = Loc.Get("browser_shop_item", name, desc, index + 1, count);
            if (!string.IsNullOrEmpty(price))
                announcement += ". " + price;

            DebugLogger.Log(LogCategory.Handler, "Browser", $"Shop {index + 1}/{count}: {name}");
            ScreenReader.Say(announcement);
        }

        #endregion

        #region Jobs Navigation

        /// <summary>
        /// Announces a job: title, content, min reputation.
        /// </summary>
        private static void AnnounceJob(ItemJobs job, int index, int count)
        {
            if (index < 0 || index >= count) return;

            string title = job.title?.text ?? "";
            string content = job.content?.text ?? "";
            string rep = job.minRep?.text ?? "";

            string announcement = Loc.Get("browser_job_item", title, content, index + 1, count);
            if (!string.IsNullOrEmpty(rep))
                announcement += ". " + Loc.Get("browser_job_rep", rep);

            DebugLogger.Log(LogCategory.Handler, "Browser", $"Job {index + 1}/{count}: {title}");
            ScreenReader.Say(announcement);
        }

        #endregion

        #region Bank Navigation

        /// <summary>
        /// Reads the same fields as the game's transaction row, including its direction and failure state.
        /// </summary>
        private static void AnnounceTransaction(int index, int count)
        {
            if (index < 0 || index >= count) return;

            try
            {
                var data = _browser.bankListAdapter.Data;
                var item = data[index];
                if (item == null) return;
                string transaction = Loc.Get("browser_transaction_details",
                    item.success ? "" : Loc.Get("browser_payment_failed"),
                    item.date, item.amount, HideBank ? Loc.Get("hidden_value") : (item.fromAccount ?? "").CensorAddress(),
                    (item.reason ?? "").CensorAddress());

                string announcement = Loc.Get("browser_transaction", transaction, index + 1, count);
                DebugLogger.Log(LogCategory.Handler, "Browser", $"Transaction {index + 1}/{count}");
                ScreenReader.Say(announcement);
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Browser", $"AnnounceTransaction error: {ex.Message}");
            }
        }

        #endregion

        #region Field Text

        /// <summary>
        /// Keep masked fields and browser passwords out of speech and logs.
        /// </summary>
        private static string ReadField(TMP_InputField field)
        {
            if (field == null || string.IsNullOrEmpty(field.text)) return "";
            return FormFieldHandler.Protected(field) ? Loc.Get("hidden_value") :
                ScreenReader.MaskHiddenValues(field.text.CensorAddress());
        }

        /// <summary>
        /// Names a web page input as PanelControls.Field names a game field. Passwords are never read.
        /// </summary>
        private static string WebInput(PowerUI.HtmlInputElement input)
        {
            string name = PanelControls.Clean(input.placeholder);
            if (name.Length == 0) name = PanelControls.Words(input.name ?? "");
            if (name.Length == 0) name = Loc.Get("browser_web_input");
            string value = string.IsNullOrWhiteSpace(input.Value) ? "" :
                string.Equals(input.type, "password", StringComparison.OrdinalIgnoreCase) ? Loc.Get("hidden_value") :
                PanelControls.Clean(input.Value);
            return Loc.Get("panel_input", name, value.Length > 0 ? value : Loc.Get("panel_blank"));
        }

        #endregion

        #region Helpers

        /// <summary>
        /// Reads the text content of the current web page from the PowerUI HTML document.
        /// </summary>
        private static string GetWebPageText()
        {
            if (_browser == null || _panelCustomField == null) return null;

            try
            {
                var panelCustom = _panelCustomField.GetValue(_browser);
                if (panelCustom == null) return null;

                // panelCustom.Document.body.textContent
                var docProp = panelCustom.GetType().GetProperty("Document");
                if (docProp == null)
                    docProp = panelCustom.GetType().GetProperty("document");
                if (docProp == null)
                {
                    // Try field
                    var docField = panelCustom.GetType().GetField("Document");
                    if (docField == null) return null;
                    var doc = docField.GetValue(panelCustom);
                    return ExtractBodyText(doc);
                }
                else
                {
                    var doc = docProp.GetValue(panelCustom);
                    return ExtractBodyText(doc);
                }
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Browser", $"GetWebPageText error: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Extracts textContent from a document's body element.
        /// </summary>
        private static string ExtractBodyText(object doc)
        {
            if (doc == null) return null;

            var bodyField = doc.GetType().GetField("body");
            if (bodyField == null)
            {
                var bodyProp = doc.GetType().GetProperty("body");
                if (bodyProp == null) return null;
                var body = bodyProp.GetValue(doc);
                return GetTextContent(body);
            }
            else
            {
                var body = bodyField.GetValue(doc);
                return GetTextContent(body);
            }
        }

        /// <summary>
        /// Gets the textContent property from a DOM element.
        /// </summary>
        private static string GetTextContent(object element)
        {
            if (element == null) return null;

            var prop = element.GetType().GetProperty("textContent");
            if (prop == null) return null;

            string text = prop.GetValue(element) as string;
            if (string.IsNullOrEmpty(text)) return null;

            // Clean up: collapse whitespace, trim
            text = Regex.Replace(text, @"\s+", " ").Trim();

            // Cap length to avoid overwhelming the screen reader
            if (text.Length > 500)
                text = text.Substring(0, 500);

            return text;
        }

        /// <summary>
        /// Gets the current panel index via reflection.
        /// </summary>
        private static int GetCurrentPanelIndex()
        {
            if (_browser == null || _currentPanelField == null) return -1;

            try
            {
                object val = _currentPanelField.GetValue(_browser);
                return (int)val;
            }
            catch
            {
                return -1;
            }
        }

        /// <summary>
        /// Gets the human-readable panel name.
        /// </summary>
        private static string GetPanelName(int panelIndex)
        {
            if (panelIndex >= 0 && panelIndex < PanelNames.Length)
                return PanelNames[panelIndex];
            return "Unknown";
        }

        /// <summary>
        /// Gets the private listaItems via reflection.
        /// </summary>
        private static List<ItemShop> GetListaItems()
        {
            if (_browser == null || _listaItemsField == null) return null;
            try
            {
                return _listaItemsField.GetValue(_browser) as List<ItemShop>;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Gets the private listaItemsHw via reflection.
        /// </summary>
        private static List<ItemShopHardware> GetListaItemsHw()
        {
            if (_browser == null || _listaItemsHwField == null) return null;
            try
            {
                return _listaItemsHwField.GetValue(_browser) as List<ItemShopHardware>;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Checks if any TMP_InputField is currently focused.
        /// </summary>
        private static bool IsAnyInputFocused()
        {
            var selected = UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject;
            if (selected == null) return false;
            var input = selected.GetComponent<TMP_InputField>();
            return input != null && input.isFocused;
        }

        #endregion
    }
}
