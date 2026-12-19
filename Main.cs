using MelonLoader;
using UnityEngine;
using UnityEngine.EventSystems;
using TMPro;
using HarmonyLib;
using System.Collections;

// ============================================================================
// CRITICAL: Accessing game code
// ============================================================================
// Any access to game classes BEFORE they are fully loaded will crash!
//
// FORBIDDEN in OnInitializeMelon() or earlier:
//   - Game manager singletons
//   - typeof(GameClass) in Harmony attributes
//
// ALLOWED only from OnSceneWasLoaded() / when CheckGameReady() is true.
//
// Harmony patches are registered manually in OnSceneWasLoaded to avoid
// referencing game types too early.
// ============================================================================

[assembly: MelonInfo(typeof(GreyHaccess.Main), "GreyHaccess", "1.3.3", "Florian Beijers")]
[assembly: MelonGame("Loading Home", "Grey Hack")]

namespace GreyHaccess
{
    /// <summary>
    /// Main mod entry point. Coordinates all handlers and processes global hotkeys.
    /// </summary>
    public class Main : MelonMod
    {
        #region Fields

        private bool _patchesRegistered = false;

        /// <summary>
        /// Debug mode - when true, logs all screenreader output and detailed game state.
        /// Toggle with F12.
        /// </summary>
        public static bool DebugMode = false;

        #endregion

        #region Lifecycle

        public override void OnInitializeMelon()
        {
            ScreenReader.Initialize();
            Loc.Initialize();
            MelonCoroutines.Start(AnnounceStartupDelayed());
        }

        private IEnumerator AnnounceStartupDelayed()
        {
            yield return new WaitForSeconds(1f);
            ScreenReader.Say(Loc.Get("mod_loaded"));
        }

        internal static bool ControlHeld => Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        internal static bool ShiftHeld => Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        internal static bool AltHeld => Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
        internal static bool EnterPressed => Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);

        internal static bool EditingText
        {
            get
            {
                var selected = EventSystem.current?.currentSelectedGameObject;
                if (selected == null) return false;
                var input = selected.GetComponent<TMP_InputField>();
                return input != null && input.isActiveAndEnabled && input.isFocused;
            }
        }

        // Unity polls keys for the whole frame. An Enter that closes a menu must
        // not reach another handler, a native Submit action, or a terminal underneath.
        private static int _ownedFrame = -1;
        private static int _promptFrame = -1;
        private static int _menuFrame = -1;
        internal static bool BlockFieldInput => MenuActive || DesktopHandler.SwitcherOpen ||
            ServerRulesHandler.IsOpen || _menuFrame == Time.frameCount;
        internal static bool MenuActive => SystemTrayHandler.IsTrayMode || ContextMenuHandler.IsMenuOpen ||
            StartMenuHandler.IsOpen;
        internal static bool OverlayActive => MenuActive || DialogHandler.IsOpen || ServerRulesHandler.IsOpen;
        internal static bool OwnsInput => _ownedFrame == Time.frameCount || OverlayActive || DesktopHandler.SwitcherOpen;

        public override void OnUpdate()
        {
            if (!_patchesRegistered) return;
            if (Input.GetKeyDown(KeyCode.F11))
            {
                _ownedFrame = Time.frameCount;
                if (ControlHeld) ScreenReader.Redetect();
                else ScreenReader.Stop();
                return;
            }
            FormFieldHandler.Tick();
            if (ProcessHotkeys()) return;
            MonitorHandler.Tick();
            // Read new steps even while a menu or another window has the keyboard.
            // The Main Menu step describes the menu that is open at that moment.
            if (!DialogHandler.IsOpen && !ServerRulesHandler.IsOpen && !DesktopHandler.SwitcherOpen)
                TutorialHandler.AnnouncePending();

            if (DialogHandler.IsOpen)
            {
                _ownedFrame = Time.frameCount;
                if (DialogHandler.FileDialog == null) _promptFrame = _ownedFrame;
                DialogHandler.Update();
                return;
            }
            if (ServerRulesHandler.IsOpen)
            {
                _ownedFrame = Time.frameCount;
                ServerRulesHandler.Update();
                return;
            }
            if (InstallHandler.IsActive)
            {
                if (Input.GetKeyDown(KeyCode.Tab) || EnterPressed) _ownedFrame = Time.frameCount;
                InstallHandler.Update();
                return;
            }
            if (MenuHandler.IsMenuActive)
            {
                if (MenuHandler.HandlesKey) _ownedFrame = Time.frameCount;
                MenuHandler.Update();
                return;
            }
            if (DesktopHandler.SwitcherOpen || (ControlHeld && Input.GetKeyDown(KeyCode.Tab)))
            {
                _menuFrame = Time.frameCount;
                return;
            }
            if (MenuActive) _menuFrame = Time.frameCount;
            if (ContextMenuHandler.IsMenuOpen)
            {
                _ownedFrame = Time.frameCount;
                ContextMenuHandler.Update();
                return;
            }
            if (StartMenuHandler.IsOpen || (!SystemTrayHandler.IsTrayMode && Input.GetKeyDown(KeyCode.F7)))
            {
                _ownedFrame = Time.frameCount;
                StartMenuHandler.Update();
                return;
            }
            if (SystemTrayHandler.IsTrayMode || Input.GetKeyDown(KeyCode.F8))
            {
                _ownedFrame = Time.frameCount;
                SystemTrayHandler.Update();
                return;
            }
            if (Input.GetKeyDown(KeyCode.F9))
            {
                ContextMenuHandler.Update();
                return;
            }
            if (DesktopHandler.Update() || FileExplorerHandler.Update()) return;
            if (SettingsHandler.Update() || ReadingHandler.Update() || AppWindowHandler.Update())
            {
                _ownedFrame = Time.frameCount;
                return;
            }

            bool welcomeKey = WelcomeHandler.HandlesKey;
            if (welcomeKey) _ownedFrame = Time.frameCount;
            WelcomeHandler.Update();
            if (welcomeKey) return;
            TutorialHandler.Update();
            // The key can move focus to another window, which must not receive it too.
            if (TutorialHandler.HandledKey) _ownedFrame = _menuFrame = Time.frameCount;
            if (TutorialHandler.HandledKey || DesktopHandler.HasDesktopFocus) return;
            if (EditorHandler.Update()) return;

            if (MailHandler.LoginActive)
            {
                if (MailHandler.LoginKey) _ownedFrame = Time.frameCount;
                MailHandler.UpdateLogin();
                return;
            }
            MailHandler.Update();
            if (BrowserHandler.HandlesNavigation) _ownedFrame = Time.frameCount;
            BrowserHandler.Update();
            MapHandler.Update();
            MissionHandler.Update();
            if (ManualHandler.HandlesNavigation) _ownedFrame = Time.frameCount;
            ManualHandler.Update();
            TerminalHandler.Update();
        }

        private static void BeforeUIInput(out EventSystem __state)
        {
            __state = null;
            if (!OwnsInput && !MailHandler.LoginKey && !MailHandler.HandlesEnter && !AppWindowHandler.HandlesNavigation && !BrowserHandler.HandlesNavigation &&
                !ManualHandler.HandlesNavigation && !SettingsHandler.HandlesNavigation && !ReadingHandler.HandlesNavigation && !WelcomeHandler.HandlesKey &&
                !MenuHandler.HandlesKey && !(InstallHandler.IsActive && EnterPressed) &&
                !(Input.GetKeyDown(KeyCode.Tab) && (ControlHeld || InstallHandler.IsActive ||
                    MailHandler.HandlesTab || BrowserHandler.HandlesTab))) return;
            // Keep normal arrows and Enter in the picker's native file grid.
            if (DialogHandler.FileDialog != null && _promptFrame != Time.frameCount && !MenuActive && !ControlHeld &&
                !Input.GetKeyDown(KeyCode.Escape)) return;
            var events = EventSystem.current;
            if (events == null || !events.sendNavigationEvents) return;
            __state = events;
            events.sendNavigationEvents = false;
        }

        private static void AfterUIInput(EventSystem __state)
        {
            if (__state != null) __state.sendNavigationEvents = true;
            // No handler claimed Tab, so the game moves focus itself. Read the field it lands on.
            else if (Input.GetKeyDown(KeyCode.Tab) && EventSystem.current != null && EventSystem.current.sendNavigationEvents)
                FormFieldHandler.NativeTab(EventSystem.current.currentSelectedGameObject);
        }

        public override void OnSceneWasLoaded(int buildIndex, string sceneName)
        {
            MelonLogger.Msg($"Scene loaded: {sceneName} (index {buildIndex})");
            DebugLogger.LogState($"Scene changed to: {sceneName}");
            UIFocusHandler.ClearNotifications();

            if (!_patchesRegistered)
            {
                RegisterPatches();
                _patchesRegistered = true;
            }
        }

        public override void OnApplicationQuit()
        {
            ScreenReader.Shutdown();
        }

        /// <summary>End the native availability monitor if the mod is unloaded independently.</summary>
        public override void OnDeinitializeMelon()
        {
            ScreenReader.Shutdown();
        }

        #endregion

        #region Patches

        /// <summary>
        /// Registers all Harmony patches. Called once when first scene loads.
        /// </summary>
        private void RegisterPatches()
        {
            MelonLogger.Msg("Registering Harmony patches...");

            try
            {
                HarmonyInstance.Patch(AccessTools.Method(typeof(StandaloneInputModuleWithTab), "Process"),
                    prefix: new HarmonyMethod(typeof(Main), nameof(BeforeUIInput)),
                    finalizer: new HarmonyMethod(typeof(Main), nameof(AfterUIInput)));
                foreach (string method in new[] { "Update", "LateUpdate" })
                    HarmonyInstance.Patch(AccessTools.Method(typeof(ErrorWindow), method),
                        prefix: new HarmonyMethod(typeof(DialogHandler), nameof(DialogHandler.AllowNativeQuestionKeys)));
            }
            catch (System.Exception ex)
            {
                MelonLogger.Error($"Navigation hooks failed: {ex.Message}");
            }

            MenuHandler.Register(HarmonyInstance);
            InstallHandler.Register(HarmonyInstance);
            FormFieldHandler.Register(HarmonyInstance);
            ChatHandler.Register(HarmonyInstance);
            ServerRulesHandler.Register(HarmonyInstance);
            TerminalHandler.Register(HarmonyInstance);
            UIFocusHandler.Register(HarmonyInstance);
            TutorialHandler.Register(HarmonyInstance);
            WelcomeHandler.Register(HarmonyInstance);
            FileExplorerHandler.Register(HarmonyInstance);
            EditorHandler.Register(HarmonyInstance);
            ReadingHandler.Register(HarmonyInstance);
            DesktopHandler.Register(HarmonyInstance);
            MailHandler.Register(HarmonyInstance);
            BrowserHandler.Register(HarmonyInstance);
            MapHandler.Register(HarmonyInstance);
            ManualHandler.Register(HarmonyInstance);
            MissionHandler.Register(HarmonyInstance);
            SystemTrayHandler.Register(HarmonyInstance);
            StartMenuHandler.Register(HarmonyInstance);
            ContextMenuHandler.Register(HarmonyInstance);
            ScanLanHandler.Register(HarmonyInstance);
            RecordHandler.Register(HarmonyInstance);
            MonitorHandler.Register(HarmonyInstance);
            TrafficCameraHandler.Register(HarmonyInstance);

            MelonLogger.Msg("All patches registered");
        }

        #endregion

        #region Hotkeys

        /// <summary>
        /// Processes global hotkeys.
        /// </summary>
        private bool ProcessHotkeys()
        {
            // Before every F2 reader, so a second F2 spells instead of reading again.
            if (SpellHandler.Update()) return true;
            if (ControlHeld && !AltHeld && Input.GetKeyDown(KeyCode.F8))
            {
                UIFocusHandler.ReviewNotification(ShiftHeld);
                return true;
            }
            if (ControlHeld && !AltHeld && !ShiftHeld && Input.GetKeyDown(KeyCode.F2))
            {
                MonitorHandler.ReadTime();
                return true;
            }
            if (ShiftHeld && Input.GetKeyDown(KeyCode.F2) && FormFieldHandler.ReadCurrent()) return true;
            if (Input.GetKeyDown(KeyCode.F12))
            {
                DebugMode = !DebugMode;
                var status = DebugMode ? "enabled" : "disabled";
                MelonLogger.Msg($"Debug mode {status}");
                ScreenReader.Say(Loc.Get(DebugMode ? "debug_enabled" : "debug_disabled"));
                return true;
            }

            if (Input.GetKeyDown(KeyCode.F1) && ControlHeld && !AltHeld)
            {
                if (ShiftHeld && !OverlayActive && !DesktopHandler.SwitcherOpen) TutorialHandler.Return();
                else TutorialHandler.Repeat();
                return true;
            }
            if (Input.GetKeyDown(KeyCode.F1))
            {
                DebugLogger.LogInput("F1", "Help");
                ScreenReader.Say(Loc.Get(ShiftHeld ? ApplicationHelp() : "help_text"));
                return true;
            }
            return false;
        }

        #endregion

        #region Help

        private static string ApplicationHelp()
        {
            if (DialogHandler.IsOpen)
            {
                if (DialogHandler.RecoveryOpen) return "help_recovery";
                if (DialogHandler.BlankOpen) return "help_mail_blank";
                var picker = DialogHandler.FileDialog;
                if (picker == null) return "help_question";
                return DialogHandler.CanName(picker) ? "help_save" : "help_open";
            }
            if (ServerRulesHandler.IsOpen) return "server_rules_fallback";
            if (InstallHandler.IsActive) return "help_setup";
            if (MenuHandler.IsMenuActive) return MenuHandler.HelpKey;
            if (DesktopHandler.SwitcherOpen) return "help_switcher";
            if (ContextMenuHandler.IsMenuOpen) return "help_context";
            if (StartMenuHandler.IsOpen) return "help_start";
            if (SystemTrayHandler.IsTrayMode) return SystemTrayHandler.HelpKey;
            if (WelcomeHandler.IsFocused) return "help_welcome";
            if (TutorialHandler.IsActive && TutorialHandler.IsTutorialFocused()) return "help_tutorial";

            var window = DesktopHandler.FocusedWindow();
            var help = AppWindowHandler.Help(window);
            if (help != null) return help;
            if (window is VentanaFinder) return "help_files";
            if (window is Terminal) return "help_terminal";
            if (window is MsVisualEditor) return "help_code";
            if (window is Notepad) return "help_editor";
            if (window is PDFReader) return "help_document";
            if (window is News) return "help_news";
            if (window is HtmlBrowser web) return BrowserHandler.Help(web);
            if (window is MailWindow || MailHandler.LoginActive) return MailHandler.LoginActive ? "help_mail_login" : "help_mail";
            if (window is Mapa) return "help_map";
            if (window is ManualHelp) return "help_manual";
            if (window is PanelMission) return "help_mission";
            if (window is Propiedades) return "help_properties";
            return SettingsHandler.Supports(window) ? "help_settings" : "app_help";
        }

        #endregion
    }
}
