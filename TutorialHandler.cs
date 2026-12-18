using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using HarmonyLib;
using MelonLoader;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UI.Dialogs;

namespace GreyHaccess
{
    /// <summary>
    /// Handles accessibility for the AdvancedTutorial system.
    /// Reads each step as it appears, whichever window has the keyboard, and says how to do it.
    /// N and Enter act as Next only when the page has a Next button. On the other pages the
    /// player must do the action, so Enter goes to the window or desktop where it happens.
    /// </summary>
    public static class TutorialHandler
    {
        #region Fields

        private static AdvancedTutorial _tutorial;
        private static uDialog _tutorialDialog;
        private static FieldInfo _paginaField;
        private static FieldInfo _backButtonField;
        private static float _pollTimer = 0f;
        private const float POLL_INTERVAL = 0.5f;

        // CleanPage uses Destroy, so the previous page still exists during ConstruyePagina.
        private static int _readAfterFrame = -1;
        internal static bool HandledKey { get; private set; }

        // Text IDs from the game's tutorial data. These pages name a place that the
        // tutorial is not linked to, and have no pending action that identifies it.
        private static readonly HashSet<string> SettingsSteps = new HashSet<string>
        {
            "TUTORIALSETTINGS_SKIP", "TUTORIALAPPEARANCE_SKIP", "TUTORIALINSTALL_SKIP", "TUTORIALPSU_SKIP",
            "TUTORIALHDD_SKIP", "TUTORIAL_SETTINGS_01", "TUTORIAL_SETTINGS_02", "TUTORIAL_SETTINGS_03", "TUTORIAL_SETTINGS_04"
        };
        private static readonly HashSet<string> DesktopSteps = new HashSet<string>
        {
            "TUTORIAL_WELCOME_ACTION", "TUTORIALFILEEXPLORER_SKIP", "TUTORIAL_PAGE_TERMINAL", "TUTORIAL_PAGE_END1",
            "TUTORIAL_FIRST_CONN_02", "TUTORIAL_ACCOUNTS_15", "TUTORIALMAIL_SKIP"
        };
        private static readonly HashSet<string> PropertiesSteps = new HashSet<string> { "TUTORIAL_PERMISSIONS_01" };
        private static readonly Regex ManualLink = new Regex("<link=\"([^\"]+)\">", RegexOptions.CultureInvariant);

        #endregion

        #region Registration

        /// <summary>
        /// Registers Harmony patches for the tutorial system.
        /// </summary>
        public static void Register(HarmonyLib.Harmony harmony)
        {
            // Cache reflection fields individually — one failure must not abort the rest
            _paginaField = AccessTools.Field(typeof(AdvancedTutorial), "pagina");
            _backButtonField = AccessTools.Field(typeof(ButtonTutoNext), "isBackButton");

            // Patch both Iniciar overloads — game now has two:
            //   Iniciar(Tutorial.Steps, Ventana, List<RectTransformEntry>, bool) — main tutorial
            //   Iniciar(string) — skip/disable window
            try
            {
                var iniciarMain = AccessTools.Method(typeof(AdvancedTutorial), "Iniciar",
                    new[] { typeof(Tutorial.Steps), typeof(Ventana), typeof(System.Collections.Generic.List<RectTransformEntry>), typeof(bool) });
                if (iniciarMain != null)
                {
                    harmony.Patch(iniciarMain,
                        postfix: new HarmonyMethod(typeof(TutorialHandler), nameof(Iniciar_Postfix)));
                    MelonLogger.Msg("Patched AdvancedTutorial.Iniciar (main)");
                }
                var iniciarString = AccessTools.Method(typeof(AdvancedTutorial), "Iniciar",
                    new[] { typeof(string) });
                if (iniciarString != null)
                {
                    harmony.Patch(iniciarString,
                        postfix: new HarmonyMethod(typeof(TutorialHandler), nameof(Iniciar_Postfix)));
                    MelonLogger.Msg("Patched AdvancedTutorial.Iniciar (string)");
                }
            }
            catch (Exception ex) { MelonLogger.Error($"TutorialHandler: Iniciar patch failed: {ex.Message}"); }

            // Patch ConstruyePagina — page built, read its text
            try
            {
                var construyeMethod = AccessTools.Method(typeof(AdvancedTutorial), "ConstruyePagina");
                if (construyeMethod != null)
                {
                    harmony.Patch(construyeMethod,
                        postfix: new HarmonyMethod(typeof(TutorialHandler), nameof(ConstruyePagina_Postfix)));
                    MelonLogger.Msg("Patched AdvancedTutorial.ConstruyePagina");
                }
            }
            catch (Exception ex) { MelonLogger.Error($"TutorialHandler: ConstruyePagina patch failed: {ex.Message}"); }

            // Patch ShowWrongAction
            try
            {
                var wrongActionMethod = AccessTools.Method(typeof(AdvancedTutorial), "ShowWrongAction");
                if (wrongActionMethod != null)
                {
                    harmony.Patch(wrongActionMethod,
                        postfix: new HarmonyMethod(typeof(TutorialHandler), nameof(ShowWrongAction_Postfix)));
                    MelonLogger.Msg("Patched AdvancedTutorial.ShowWrongAction");
                }
            }
            catch (Exception ex) { MelonLogger.Error($"TutorialHandler: ShowWrongAction patch failed: {ex.Message}"); }
        }

        #endregion

        #region Patch Callbacks

        private static void Iniciar_Postfix(AdvancedTutorial __instance)
        {
            QueuePage(__instance);
        }

        private static void ConstruyePagina_Postfix(AdvancedTutorial __instance)
        {
            QueuePage(__instance);
        }

        private static void QueuePage(AdvancedTutorial tutorial)
        {
            _tutorial = tutorial;
            _tutorialDialog = tutorial.GetComponentInParent<uDialog>();
            _readAfterFrame = Time.frameCount + 1;
        }

        private static void ShowWrongAction_Postfix(string text)
        {
            try
            {
                string cleaned = StripRichText(text);
                if (!string.IsNullOrEmpty(cleaned))
                {
                    ScreenReader.Say(cleaned);
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"ShowWrongAction_Postfix error: {ex.Message}");
            }
        }

        #endregion

        #region Update

        /// <summary>
        /// Reads a new page once it is built. Called every frame, before menus and other windows
        /// take their keys, because a step can appear while any of them is open.
        /// </summary>
        internal static void AnnouncePending()
        {
            if (_tutorialDialog == null)
            {
                _pollTimer += Time.unscaledDeltaTime;
                if (_pollTimer < POLL_INTERVAL) return;
                _pollTimer = 0f;
                var tutorial = AdvancedTutorial.Singleton;
                if (tutorial != null && tutorial.isActiveAndEnabled) QueuePage(tutorial);
                return;
            }
            if (_tutorial == null || !_tutorialDialog.gameObject.activeInHierarchy)
            {
                ClearTutorial();
                return;
            }
            if (_readAfterFrame < 0 || Time.frameCount < _readAfterFrame || !_tutorialDialog.isVisible) return;
            // Do not cut off the menu, terminal output or page that the player just opened.
            AnnounceTutorialContent(IsTutorialFocused() && !Main.OverlayActive && !TerminalHandler.HasKeyboard);
        }

        /// <summary>Repeats the current step from any window or menu.</summary>
        internal static void Repeat()
        {
            if (IsActive && _tutorial != null) AnnounceTutorialContent(true);
            else ScreenReader.Say(Loc.Get("tutorial_none"));
        }

        /// <summary>Returns to the tutorial window from any other window and reads the step.</summary>
        internal static void Return()
        {
            if (IsActive && _tutorial != null) DesktopHandler.Activate(_tutorialDialog);
            Repeat();
        }

        /// <summary>
        /// Called from Main.OnUpdate(). Handles keys for the focused tutorial window.
        /// </summary>
        public static void Update()
        {
            HandledKey = false;
            if (_tutorial == null || !IsActive || !_tutorialDialog.isVisible) return;
            if (Main.ControlHeld || Main.EditingText || DesktopHandler.HasDesktopFocus) return;
            if (!IsTutorialFocused())
            {
                // The folder steps ask for a folder and then Next. Nothing is typed in
                // File Explorer, so N can check the folder without switching windows.
                if (Input.GetKeyDown(KeyCode.N) && !Main.AltHeld && !Main.ShiftHeld && IsFolderStep() &&
                    DesktopHandler.FocusedWindow() == _tutorial.GetLinkedWindow()) Next();
                return;
            }
            // A linked terminal can own the keyboard even when the tutorial is drawn above it.
            var selected = EventSystem.current?.currentSelectedGameObject;
            if (selected != null && (selected.GetComponent<SelectableTerminal>() != null ||
                selected.GetComponent<SelectableNotepad>() != null)) return;

            if (HasPendingAction()) ForwardNavigationToLinkedWindow();

            bool enter = Main.EnterPressed && selected == null;
            if (Main.AltHeld || Main.ShiftHeld) return;
            if (enter && FindButton(false) == null)
            {
                HandledKey = true;
                GoToAction();
            }
            else if (Input.GetKeyDown(KeyCode.N) || enter)
            {
                Next();
            }
            else if (Input.GetKeyDown(KeyCode.Backspace))
            {
                HandledKey = true;
                var back = FindButton(true);
                if (back != null) back.OnNext();
                else ScreenReader.Say(Loc.Get("tutorial_no_back"));
            }
            else if (Input.GetKeyDown(KeyCode.R))
            {
                HandledKey = true;
                Repeat();
            }
            else if (Input.GetKeyDown(KeyCode.M))
            {
                string link = FindManualLink();
                if (link == null) return;
                HandledKey = true;
                ScreenReader.Stop(); // The page is queued when it opens.
                ManualHelp.OpenManualLink(link);
            }
            else if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.Escape))
            {
                HandledKey = true;
                // The native skip action may open a confirmation. It has not closed yet.
                _tutorial.OnSkipTutorial();
            }
        }

        // OnNext on a page without a Next button skips the player's action. On the last
        // page of a step it also empties the window, and the next step never starts.
        private static void Next()
        {
            HandledKey = true;
            if (FindButton(false) != null) _tutorial.OnNext();
            else ScreenReader.Say(Loc.Get("tutorial_no_next", Hint()));
        }

        // The buttons fade in after the text has been typed out. Keyboard users have
        // already heard the text by then, so ignore that temporary disabled state.
        private static ButtonTutoNext FindButton(bool back)
        {
            if (_tutorial == null || _tutorial.parentPages == null || _backButtonField == null) return null;
            foreach (var item in _tutorial.parentPages.GetComponentsInChildren<ButtonTutoNext>())
            {
                var button = item.GetComponent<Button>();
                if (button != null && button.isActiveAndEnabled && button.interactable &&
                    (bool)_backButtonField.GetValue(item) == back) return item;
            }
            return null;
        }

        #endregion

        #region Where The Step Happens

        private static bool StepIn(HashSet<string> ids)
        {
            int page = GetCurrentPage();
            if (_tutorial?.pages == null || page < 0 || page >= _tutorial.pages.Count) return false;
            foreach (var item in _tutorial.pages[page].items)
                if (item.info != null && ids.Contains(item.info)) return true;
            return false;
        }

        private static bool IsFolderStep()
        {
            var action = _tutorial.GetPendingAction();
            return action == AdvancedTutorial.PendingAction.EXPLORER_ROOT ||
                action == AdvancedTutorial.PendingAction.EXPLORER_BIN ||
                action == AdvancedTutorial.PendingAction.EXPLORER_USRBIN;
        }

        private static bool IsCloseStep()
        {
            var action = _tutorial.GetPendingAction();
            return action == AdvancedTutorial.PendingAction.CLOSE_APPEARANCE ||
                action == AdvancedTutorial.PendingAction.CLOSE_INSTALL_HARDWARE ||
                action == AdvancedTutorial.PendingAction.CLOSE_PSU || action == AdvancedTutorial.PendingAction.CLOSE_HDD;
        }

        // True when the step needs the Main Menu, either to open it or to reach Settings.
        private static bool NeedsMenu() =>
            _tutorial.GetPendingAction() == AdvancedTutorial.PendingAction.OPEN_MENU ||
            (StepIn(SettingsSteps) && FindWindow() == null);

        private static bool NeedsNetwork() =>
            _tutorial.GetPendingAction() == AdvancedTutorial.PendingAction.OPEN_WIFI;

        // The open window where the step happens, or null for the desktop.
        private static uDialog FindWindow()
        {
            var bar = uDialog_TaskBar.Singleton;
            if (bar == null || StepIn(DesktopSteps)) return null;
            // A window that has just closed can stay linked, but leaves the taskbar at once.
            var linked = _tutorial.GetLinkedWindow();
            var dialog = linked != null ? linked.GetComponentInParent<uDialog>() : null;
            if (dialog != null && bar.Tasks.Contains(dialog)) return dialog;
            // After a device window closes, the tutorial continues in the Settings window behind it.
            foreach (var task in bar.Tasks)
            {
                var helper = task != null ? task.GetComponentInChildren<HelperTutorialWindow>(true) : null;
                if (helper != null && helper.isParentWindow && helper.IsPendingTutorialSubWindow()) return task;
            }
            return null;
        }

        private static void GoToAction()
        {
            if (NeedsMenu())
            {
                StartMenuHandler.Open();
                return;
            }
            if (NeedsNetwork())
            {
                SystemTrayHandler.GoToNetwork();
                return;
            }
            var window = FindWindow();
            if (window == null)
            {
                DesktopHandler.FocusDesktop();
                return;
            }
            DesktopHandler.Activate(window);
            DesktopHandler.AnnounceTask(uDialog_TaskBar.Singleton, window);
        }

        // Say how to do this step with the keyboard. The page text only describes mouse clicks.
        private static string Hint()
        {
            bool tray = SystemTrayHandler.IsTrayMode;
            if (NeedsNetwork()) return Loc.Get(tray ? "tutorial_hint_network_here" : "tutorial_hint_network");
            return tray ? Loc.Get("tutorial_hint_tray") + " " + PlaceHint() : PlaceHint();
        }

        private static string PlaceHint()
        {
            bool focused = IsTutorialFocused() && !DesktopHandler.HasDesktopFocus;
            if (FindButton(false) != null)
            {
                if (IsFolderStep()) return Loc.Get("tutorial_hint_folder");
                if (!focused || StartMenuHandler.IsOpen) return Loc.Get("tutorial_hint_return");
                return Loc.Get(FindButton(true) != null ? "tutorial_nav_back" : "tutorial_nav_next");
            }
            if (NeedsMenu()) return Loc.Get(StartMenuHandler.IsOpen ? "tutorial_hint_settings" : "tutorial_hint_menu");

            var window = FindWindow();
            string place = window != null ? DesktopHandler.Title(window) : Loc.Get("tutorial_desktop");
            bool there = window != null ? DesktopHandler.IsFocused(window) : DesktopHandler.HasDesktopFocus;
            if (window != null && IsCloseStep())
                return Loc.Get(there ? "tutorial_hint_close_here" : "tutorial_hint_close", place);
            if (StepIn(PropertiesSteps)) return Loc.Get("tutorial_hint_properties");
            return Loc.Get(there || !focused ? "tutorial_hint_here" : "tutorial_hint_go", place);
        }

        // A page can link one Manual entry. The game only offers it to the mouse.
        private static string FindManualLink()
        {
            if (_tutorial.parentPages == null) return null;
            foreach (var text in _tutorial.parentPages.GetComponentsInChildren<TMP_Text>(false))
            {
                var match = ManualLink.Match(text.text ?? "");
                if (match.Success) return match.Groups[1].Value;
            }
            return null;
        }

        #endregion

        #region Content Reading

        /// <summary>
        /// Reads all text from the tutorial window.
        /// </summary>
        private static void AnnounceTutorialContent(bool interrupt)
        {
            _readAfterFrame = -1;
            var texts = CollectTexts();
            if (texts.Count == 0)
            {
                DebugLogger.Log(LogCategory.Handler, "Tutorial", $"No text. Step {_tutorial.GetCurrentStep()}, page {GetCurrentPage() + 1}");
                ScreenReader.Say(Loc.Get("tutorial_blank"), interrupt);
                return;
            }

            int totalPages = GetTotalPages();
            if (totalPages > 1) texts.Insert(0, Loc.Get("tutorial_page", GetCurrentPage() + 1, totalPages));
            else texts.Insert(0, Loc.Get("tutorial_title"));
            texts.Add(Hint());
            if (IsTutorialFocused() && FindManualLink() != null) texts.Add(Loc.Get("tutorial_hint_manual"));
            if (FindButton(false) == null) texts.Add(Loc.Get("tutorial_hint_repeat"));

            for (int i = 0; i < texts.Count; i++)
                if (".!?:".IndexOf(texts[i][texts[i].Length - 1]) < 0) texts[i] += ".";
            string content = string.Join(" ", texts.ToArray());
            ScreenReader.Say(content, interrupt);
            DebugLogger.Log(LogCategory.Handler, "Tutorial",
                $"Step {_tutorial.GetCurrentStep()}, action {_tutorial.GetPendingAction()}: {content}");
        }

        /// <summary>
        /// Collects all visible text from the tutorial dialog.
        /// </summary>
        private static List<string> CollectTexts()
        {
            var texts = new List<string>();

            // Try parentPages first (AdvancedTutorial-specific)
            if (_tutorial != null && _tutorial.parentPages != null)
            {
                var tmpTexts = _tutorial.parentPages.GetComponentsInChildren<TMP_Text>(false);
                foreach (var tmp in tmpTexts)
                {
                    if (tmp == null || !tmp.enabled || tmp.GetComponentInParent<ButtonTutoNext>() != null) continue;
                    // Skip button text (we handle Next separately)
                    if (tmp.GetComponentInParent<Button>() != null) continue;

                    string cleaned = StripRichText(tmp.text);
                    if (!string.IsNullOrEmpty(cleaned) && !texts.Contains(cleaned))
                    {
                        texts.Add(cleaned);
                    }
                }
            }

            // Fallback: read from the dialog itself
            if (texts.Count == 0 && _tutorialDialog != null)
            {
                // Get TMP_Text from the dialog's viewport
                var viewport = _tutorialDialog.GO_Viewport;
                Transform searchRoot = viewport != null ? viewport.transform : _tutorialDialog.transform;

                var tmpTexts = searchRoot.GetComponentsInChildren<TMP_Text>(false);
                foreach (var tmp in tmpTexts)
                {
                    if (tmp == null || !tmp.enabled || tmp.GetComponentInParent<ButtonTutoNext>() != null) continue;
                    if (tmp.GetComponentInParent<Button>() != null) continue;

                    string cleaned = StripRichText(tmp.text);
                    if (!string.IsNullOrEmpty(cleaned) && !texts.Contains(cleaned))
                    {
                        texts.Add(cleaned);
                    }
                }

                // Also check legacy UI.Text
                var uiTexts = searchRoot.GetComponentsInChildren<Text>(false);
                foreach (var uiText in uiTexts)
                {
                    if (uiText == null) continue;
                    if (uiText.GetComponentInParent<Button>() != null) continue;

                    string cleaned = StripRichText(uiText.text);
                    if (!string.IsNullOrEmpty(cleaned) && !texts.Contains(cleaned))
                    {
                        texts.Add(cleaned);
                    }
                }
            }

            return texts;
        }

        #endregion

        #region Navigation Forwarding

        /// <summary>
        /// Forwards arrow and Alt+arrow keys to the linked VentanaFinder (file explorer)
        /// so the user can navigate it while the tutorial window has focus.
        /// </summary>
        private static void ForwardNavigationToLinkedWindow()
        {
            var finder = _tutorial.GetLinkedWindow() as VentanaFinder;
            if (finder == null || finder is DesktopFinder || finder.IsFocused()) return;

            bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);

            if (alt && Input.GetKeyDown(KeyCode.UpArrow))
            {
                DebugLogger.LogInput("Alt+Up", "Tutorial forward: Up to parent");
                finder.PulsadoUp();
                finder.ReselectFirstItem();
            }
            else if (alt && Input.GetKeyDown(KeyCode.LeftArrow))
            {
                DebugLogger.LogInput("Alt+Left", "Tutorial forward: Back");
                finder.PulsadoBack();
                finder.ReselectFirstItem();
            }
            else if (alt && Input.GetKeyDown(KeyCode.RightArrow))
            {
                DebugLogger.LogInput("Alt+Right", "Tutorial forward: Forward");
                finder.PulsadoForward();
                finder.ReselectFirstItem();
            }
            else if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow) ||
                     Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.RightArrow))
            {
                // Focus the linked window and select first icon so arrow navigation works
                try
                {
                    UIFocusHandler.SuppressNextFocusAnnouncement = true;
                    finder.SetFocus();
                    FileExplorerHandler.RestoreSelection(finder);
                    DebugLogger.LogInput("Arrow", "Tutorial forward: focused linked window");
                }
                catch (Exception ex)
                {
                    DebugLogger.Log(LogCategory.Handler, "Tutorial", $"SetFocus failed: {ex.Message}");
                }
            }
        }

        #endregion

        #region Helpers

        /// <summary>
        /// Returns true if the tutorial window has the keyboard. It can be drawn on top without having it.
        /// </summary>
        internal static bool IsTutorialFocused() => DesktopHandler.IsFocused(_tutorialDialog);

        private static void ClearTutorial()
        {
            _tutorial = null;
            _tutorialDialog = null;
            _readAfterFrame = -1;
        }

        private static int GetCurrentPage()
        {
            if (_paginaField == null || _tutorial == null) return 0;
            try { return (int)_paginaField.GetValue(_tutorial); }
            catch { return 0; }
        }

        private static int GetTotalPages() => _tutorial?.pages?.Count ?? 0;

        private static bool HasPendingAction() =>
            _tutorial != null && _tutorial.GetPendingAction() != AdvancedTutorial.PendingAction.NONE;

        /// <summary>
        /// Strips Unity rich text tags and action wrapper tags.
        /// </summary>
        private static string StripRichText(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            text = Regex.Replace(text, @"\[/?ACTION\]", "");
            return ScreenReader.PlainText(text).Trim();
        }

        /// <summary>
        /// Returns true if the tutorial is currently active.
        /// </summary>
        public static bool IsActive
        {
            get
            {
                if (_tutorialDialog == null) return false;
                try { return _tutorialDialog.gameObject.activeInHierarchy; }
                catch { return false; }
            }
        }

        #endregion
    }
}
