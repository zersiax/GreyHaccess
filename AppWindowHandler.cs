using UI.Dialogs;
using UnityEngine;

namespace GreyHaccess
{
    /// <summary>Route foreground windows whose content can arrive after uDialog.Show.</summary>
    internal static class AppWindowHandler
    {
        private static Ventana _target;
        // The browser uses the same controls but handles them itself. Without this, every key
        // pressed there would look like a window change and cancel a dropdown preview.
        private static Ventana _focused;
        private static bool _opening;
        private static float _nextCheck;

        internal static string Help(Ventana window)
        {
            if (window is WindowZoneEditor) return "help_zones";
            if (window is Apariencia) return "help_appearance";
            if (window is ColorSettings) return "help_color";
            if (window is AccountsInfoPanel) return "help_accounts";
            if (window is UsersPanelUI) return "help_users";
            if (window is HardwareVisor) return "help_visor";
            if (window is Stocks) return "help_market";
            if (window is LogWindow) return "help_log";
            if (window is ChatGuild) return "help_chat";
            if (window is ScriptWindow) return "help_script";
            if (window is Downloads) return "help_transfer";
            if (window is PreBuy || window is PreBuyHardware) return "help_purchase";
            if (window is HardwareForSale) return "help_warehouse";
            if (window is HardwareInstallation) return "help_hardware";
            if (window is ConfigLanUI) return "help_lan_config";
            if (window is AdminCompany) return "help_company";
            if (window is ConfigLanIP) return "help_lan_address";
            if (ScanLanHandler.Supports(window)) return "help_scan";
            if (window is HireViewer) return "help_hire";
            if (window is FichaViewer) return "help_record";
            if (window is FichaConfigUI) return "help_record_settings";
            if (window is AdminMonitor) return "help_monitor";
            if (TrafficCameraHandler.Supports(window)) return "help_traffic";
            return null;
        }

        /// <summary>Look at the focused window again on the next frame, without waiting for the usual interval.</summary>
        internal static void CheckSoon() => _nextCheck = 0f;

        internal static void Focus(Ventana window)
        {
            if (window == _focused) return;
            _focused = window;
            PanelControls.Reset();
            ChatHandler.Reset();
            MarketHandler.Reset();
            ZoneEditorHandler.Reset();
            _target = Help(window) != null ? window : null;
            _opening = _target != null;
        }

        private static bool NavigationKey
        {
            get
            {
                if (Main.AltHeld) return false;
                if (RecordHandler.ExtraKey && DesktopHandler.FocusedWindow() is FichaViewer) return true;
                if (LogReader.ExtraKey && DesktopHandler.FocusedWindow() is LogWindow) return true;
                if (TrafficCameraHandler.ExtraKey && DesktopHandler.FocusedWindow() is CameraWindow) return true;
                if (Main.ControlHeld) return false;
                if (WindowControls.HasKey) return true;
                bool section = Input.GetKeyDown(KeyCode.F6);
                if (!section && !Input.GetKeyDown(KeyCode.F10)) return false;
                var window = DesktopHandler.FocusedWindow();
                return window is ChatGuild || section && (window is Stocks || window is Apariencia || window is WindowZoneEditor);
            }
        }

        internal static bool HandlesNavigation => NavigationKey && Help(DesktopHandler.FocusedWindow()) != null;

        internal static bool Update()
        {
            bool key = NavigationKey;
            if (!key && !_opening && (_target == null || Time.unscaledTime < _nextCheck)) return false;
            _nextCheck = Time.unscaledTime + 0.25f;
            var window = DesktopHandler.FocusedWindow();
            Focus(window);
            if (_target == null) return false;
            bool opening = _opening;
            _opening = false;
            if (window is WindowZoneEditor editor) ZoneEditorHandler.Update(editor, opening, key);
            else if (window is Apariencia appearance) AppearanceHandler.Update(appearance, opening, key);
            else if (window is ColorSettings picker) AppearanceHandler.ColorPicker(picker, opening, key);
            else if (window is AccountsInfoPanel accounts) DetailsHandler.Accounts(accounts, opening, key);
            else if (window is UsersPanelUI users) DetailsHandler.Users(users, opening, key);
            else if (window is HardwareVisor visor) DetailsHandler.Hardware(visor, opening, key);
            else if (window is ScanLanUI scan) ScanLanHandler.Update(scan, opening, key);
            else if (window is ConfigLanIP address) LanConfigHandler.Address(address, opening, key);
            else if (window is Stocks market) MarketHandler.Update(market, opening, key);
            else if (window is LogWindow log) LogReader.Update(log, opening, key);
            else if (window is FichaViewer records) RecordHandler.Update(records, opening, key);
            else if (window is FichaConfigUI connection) RecordHandler.Settings(connection, opening, key);
            else if (window is AdminMonitor monitor) MonitorHandler.Update(monitor, opening, key);
            else if (window is CameraWindow camera) TrafficCameraHandler.Update(camera, opening, key);
            else if (window is ChatGuild chat) ChatHandler.Update(chat, opening, key);
            else if (window is Downloads transfer) TransferHandler.Update(transfer, opening, key);
            else if (window is HardwareInstallation installer) HardwareHandler.Update(installer, opening, key);
            else if (window is HardwareForSale warehouse) PurchaseHandler.Warehouse(warehouse, opening, key);
            else if (window is PreBuy || window is PreBuyHardware)
            {
                if (opening || key) PurchaseHandler.Review(window, opening);
            }
            else PanelControls.Update(PanelControls.Content(window), opening, key);
            return key;
        }
    }
}
