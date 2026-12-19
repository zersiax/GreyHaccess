using System.Collections.Generic;

namespace GreyHaccess
{
    /// <summary>
    /// Centralized localization for the accessibility mod.
    /// All screenreader strings go through Loc.Get().
    /// </summary>
    public static class Loc
    {
        #region Fields

        private static bool _initialized = false;
        private static readonly Dictionary<string, string> _english = new();

        #endregion

        #region Public Methods

        /// <summary>
        /// Initializes localization. Call once at mod startup.
        /// </summary>
        public static void Initialize()
        {
            InitializeStrings();
            _initialized = true;
        }

        /// <summary>
        /// Gets a localized string by key.
        /// </summary>
        public static string Get(string key)
        {
            if (!_initialized) Initialize();

            if (_english.TryGetValue(key, out string value))
                return value;

            // Fallback: key itself (helps with debugging)
            return key;
        }

        /// <summary>
        /// Gets a localized string with placeholders {0}, {1}, etc.
        /// </summary>
        public static string Get(string key, params object[] args)
        {
            string template = Get(key);
            try
            {
                return string.Format(template, args);
            }
            catch
            {
                return template;
            }
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// All strings defined here.
        /// </summary>
        private static void InitializeStrings()
        {
            // ===== GENERAL =====
            _english["mod_loaded"] = "Not-quite-JAWS for GreyHackOS is ready. F1 for help.";
            _english["help_bank"] = "Bank. Up and Down read transactions. Tab and Shift Tab move between fields and actions. Enter chooses. Check the destination, amount and fee, then press Enter again to send. Escape cancels. F2 repeats. F5 reads the balance, payments or transfer details.";
            _english["help_shop"] = "Shop. Up and Down read items. Home and End jump to the first or last. Enter opens the selected item. Tab and Shift Tab move between filters and sections. In a filter, Left and Right preview a choice and Enter applies it. F2 repeats. F5 reads the item names. Shift F5 lists the filters and sections.";
            _english["bank_start"] = "Send money";
            _english["bank_dest"] = "Destination. {0}";
            _english["bank_money"] = "Amount. {0}";
            _english["bank_apply"] = "Send payment";
            _english["bank_cancel"] = "Cancel";
            _english["bank_copy"] = "Copy customer's bank";
            _english["bank_summary"] = "Balance {0}. {1}. {2}";
            _english["bank_confirm"] = "{0}. Press Enter again to send, or Escape to cancel.";
            _english["bank_details"] = "Destination {0}. Amount {1}. {2}";
            _english["bank_error"] = "Enter a destination and a positive amount.";
            _english["bank_back"] = "Back to transactions.";
            _english["bank_wait"] = "Waiting for the bank.";
            _english["bank_empty"] = "No transactions.";
            _english["web_page_last"] = "Already on the last page.";
            _english["web_page_first"] = "Already on the first page.";
            _english["web_page_loading"] = "Loading page {0}.";
            _english["web_message"] = "{0}. Press Enter or Escape to close.";
            _english["web_message_closed"] = "Message closed.";
            _english["web_account_number"] = "Account number";
            _english["web_password"] = "Password";
            _english["web_email"] = "Email address";
            _english["web_email_name"] = "Email name";
            _english["web_public_ip"] = "Public IP address";
            _english["web_domain"] = "Domain name";
            _english["web_domain_ending"] = "Domain ending";
            _english["web_coin"] = "Currency name";
            _english["web_user"] = "User name";
            _english["web_category"] = "Category";
            _english["web_permissions"] = "Permissions";
            _english["web_pay_from"] = "Pay from account";
            _english["web_library"] = "Library";
            _english["web_library_version"] = "Library version";
            _english["web_rumor"] = "Ask for a rumor";
            _english["web_buy_credentials"] = "Buy debug tools credentials";
            _english["web_sell_credentials"] = "Sell debug tools credentials";
            _english["web_search_exploits"] = "Search exploits";
            // ===== ROUTER RULES =====
            _english["help_router"] = "Router rules. Up and Down read the rules. Home and End go to the first and last. Enter edits the rule you hear, and Space selects it for removal. Tab and Shift Tab move through the fields and buttons. Each rule has its own Save button. Add Entry, Remove selected and the page buttons are also on the Tab path. F2 repeats. F5 reads all rules.";
            _english["router_external"] = "External port";
            _english["router_internal"] = "Internal port";
            _english["router_lan"] = "LAN IP address";
            _english["router_save"] = "Save";
            _english["router_select"] = "Select for removal";
            _english["router_action"] = "Action";
            _english["router_port"] = "Port";
            _english["router_any_port"] = "Any port";
            _english["router_source"] = "Source IP";
            _english["router_any_source"] = "Any source";
            _english["router_dest"] = "Destination IP";
            _english["router_any_dest"] = "Any destination";
            _english["router_field"] = "{0}, rule {1}";
            _english["router_port_rule"] = "External port {0} to {1}, internal port {2}";
            _english["router_firewall_rule"] = "{0}, port {1}, from {2} to {3}";
            _english["router_is_protected"] = "{0}, protected";
            _english["router_is_selected"] = "{0}, selected for removal";
            _english["router_is_unsaved"] = "{0}, not saved";
            _english["router_ports_none"] = "No port forwarding rules";
            _english["router_ports_one"] = "1 port forwarding rule";
            _english["router_ports_count"] = "{0} port forwarding rules";
            _english["router_firewall_none"] = "No firewall rules";
            _english["router_firewall_one"] = "1 firewall rule";
            _english["router_firewall_count"] = "{0} firewall rules";
            _english["router_protected"] = "This rule is protected and can't be changed.";
            _english["router_no_select"] = "This rule can't be selected for removal.";
            _english["router_added"] = "New rule. {0}";
            _english["router_list"] = "{0}. {1}";
            _english["router_line"] = "{0}. {1}";
            // ===== RECORDS =====
            _english["help_record"] = "Records. Page Down and Page Up go to the next and previous person. Up and Down read the details. Enter edits a grade or year, adds a charge from the Criminal charges line, or copies another detail. Delete removes the charge you hear. Control S saves. Tab and Shift Tab move between fields and buttons. F2 repeats. F5 reads the whole record.";
            _english["help_hire"] = "Hiring. Tab to the company and job. Left and Right preview a choice and Enter applies it. Page Down and Page Up go to the next and previous candidate. Up and Down read the details. Tab to Hire worker. F2 repeats. F5 reads the candidate.";
            _english["help_record_settings"] = "Database connection. Tab moves between the IP address, the port and Apply. F2 repeats. F5 reads the window.";
            _english["record_intro"] = "{0}. {1}";
            _english["record_position"] = "{0}. Record {1} of {2}";
            _english["record_loading"] = "Loading records.";
            _english["record_none"] = "No record is shown.";
            _english["record_first"] = "First record.";
            _english["record_last"] = "Last record.";
            _english["record_grade"] = "{0}, grade {1}";
            _english["record_grade_field"] = "{0} grade";
            _english["record_charge"] = "{0}, {1}";
            _english["record_year"] = "{0}, year";
            _english["record_charges"] = "Criminal charges, {0}";
            _english["record_charges_add"] = "Criminal charges, {0}. Enter adds one";
            _english["record_new"] = "New charge";
            _english["record_new_row"] = "New charge, {0}, year {1}";
            _english["record_new_pending"] = "Save the new charge before you add another.";
            _english["record_removed"] = "Charge removed, {0} left. Control S saves the change.";
            _english["record_remove"] = "Remove {0}";
            _english["record_no_remove"] = "Only a criminal charge can be removed. Go to one with Up and Down.";
            _english["record_detail"] = "{0}: {1}";
            _english["record_prev"] = "Previous record";
            _english["record_next"] = "Next record";
            _english["record_save"] = "Save changes";
            _english["record_no_save"] = "These records can't be changed.";
            _english["record_delete"] = "Delete the whole record";
            _english["record_settings"] = "Database connection";
            _english["record_add"] = "Add charge";
            _english["record_jobs"] = "Open positions: {0}";
            _english["record_settings_intro"] = "Database connection. Tab to move.";
            _english["record_ip"] = "IP address";
            _english["record_port"] = "Port";
            _english["hire_intro"] = "Hiring. Tab to choose a company and job.";
            _english["hire_company"] = "Company";
            _english["hire_job"] = "Job";
            _english["hire_none"] = "No candidates.";
            // ===== ADMIN MONITOR =====
            _english["help_monitor"] = "Admin Monitor. While this window is open, new traces and the time left are announced everywhere. F2 reads the administrator's status and any active trace. Up and Down read the log. F5 reads all of it. Control F2 reads the time left from any window.";
            _english["monitor_started"] = "Warning. An administrator started tracing you from {0}. {1} left.";
            _english["monitor_cancelled"] = "Trace from {0} cancelled.";
            _english["monitor_completed"] = "Trace from {0} completed.";
            _english["monitor_left"] = "Trace, {0} left.";
            _english["monitor_left_from"] = "Trace from {0}, {1} left.";
            _english["monitor_no_trace"] = "No active trace.";
            _english["monitor_closed"] = "Admin Monitor isn't open.";
            _english["monitor_status"] = "Administrator {0}. {1}";
            _english["time_second"] = "1 second";
            _english["time_seconds"] = "{0} seconds";
            _english["time_minute"] = "1 minute";
            _english["time_minutes"] = "{0} minutes";
            _english["time_both"] = "{0} {1}";
            _english["zone_save"] = "Save layout";
            _english["zone_cancel"] = "Cancel changes";
            _english["zone_remove"] = "Remove zone";
            _english["zone_delete_action"] = "Delete layout";
            _english["help_zones"] = "Desktop zones. F6 or Shift F6 selects a zone. Up selects the outer divider and Down the inner. Left and Right adjust it in five percent steps. F5 reads the layout. Shift F5 lists controls. Tab moves between controls. Enter activates. Only Save commits the layout.";
            _english["zone_name"] = "Layout name";
            _english["zone_layout"] = "Layout";
            _english["zone_vertical"] = "Split into columns";
            _english["zone_horizontal"] = "Split into rows";
            _english["zone_area"] = "Zone {0} of {1}. {2} percent from the left, {3} percent from the top. {4} percent wide, {5} percent high";
            _english["zone_left"] = "Divider {0} of {1}. Left side {2} percent";
            _english["zone_top"] = "Divider {0} of {1}. Top {2} percent";
            _english["zone_unavailable"] = "Desktop zones unavailable.";
            _english["zone_intro"] = "F6 for the next zone, Tab for controls.";
            _english["zone_delete"] = "Delete layout {0}? Press Enter again to remove it from this draft or Escape to cancel.";
            _english["help_startup"] = "Menu settings. Up and Down or Tab to move. Enter or Space to activate. Left and Right adjust volume. F2 repeats, F5 lists settings and Escape goes back.";
            _english["help_start_choices"] = "Start game. Enter on Start begins play. Tab reviews optional resets. Space changes a reset. Enter twice on Start confirms a reset. Escape cancels or goes back.";
            _english["help_version"] = "Version warning. F2 repeats. Tab selects Continue. Enter confirms. Escape returns to the start screen.";
            _english["startup_full"] = "Full screen";
            _english["startup_vsync"] = "VSync";
            _english["startup_editor"] = "Translation editor";
            _english["startup_menu_music"] = "Menu music";
            _english["startup_bg_music"] = "Background music";
            _english["startup_bg_effects"] = "Background sound effects";
            _english["startup_notifications"] = "Desktop notifications";
            _english["startup_mail"] = "Incoming mail";
            _english["startup_messages"] = "Private messages";
            _english["startup_fps_prev"] = "Previous frame rate. Limit {0}";
            _english["startup_fps_next"] = "Next frame rate. Limit {0}";
            _english["startup_res_current"] = "Resolution {0}, current";
            _english["startup_res"] = "Resolution {0}";
            _english["startup_exit"] = "Exit Grey Hack. Enter to quit. Escape to go back.";
            _english["startup_computer"] = "Reset computer";
            _english["startup_world"] = "Reset world";
            _english["startup_reset_hint"] = "{0}. Space changes this setting. Tab to return to Start.";
            _english["startup_reset_confirm"] = "{0}. This can erase saved progress. Press Enter again to reset and start. Escape cancels.";
            _english["startup_continue"] = "Continue. Enter accepts the version warning and starts the game.";
            _english["startup_version"] = "Version warning. {0}. Tab to select Continue or Escape to go back.";
            _english["help_clipboard"] = "Clipboard. Up and Down choose an entry. F2 reads the visible preview. Enter twice replaces the Windows clipboard with that entry. Escape cancels or returns to the tray.";
            _english["help_music"] = "Music player. Tab to Play or Pause, Next and Playlist. Enter activates. In the playlist use Up and Down to move, Enter to play and Space for autoplay. F2 repeats, F5 lists and Escape goes back.";
            _english["help_activity"] = "Activity. Up and Down to review visible processes. F2 repeats. F5 reads all. Escape returns to the tray.";
            _english["clip_stream"] = "Clipboard unavailable in Streaming Mode.";
            _english["clip_empty"] = "The clipboard list is empty.";
            _english["clip_index"] = "Entry {0} of {1}";
            _english["clip_checked"] = "Entry {0} of {1}, selected";
            _english["clip_confirm"] = "Replace the Windows clipboard with entry {0}? Enter confirms, Escape cancels.";
            _english["clip_selected"] = "Selected entry {0}.";
            _english["clip_intro"] = "Clipboard. {0}. Up and Down to choose. F2 reads the preview.";
            _english["activity_row"] = "{0}, {1}";
            _english["music_play"] = "Play";
            _english["music_pause"] = "Pause";
            _english["music_next"] = "Next track";
            _english["music_list"] = "Playlist";
            _english["music_playing"] = "{0}, playing";
            _english["music_autoplay_on"] = "{0}, autoplay on";
            _english["music_autoplay_off"] = "{0}, autoplay off";
            _english["music_intro"] = "Playlist. {0}. Enter to play, Space for autoplay.";
            _english["music_empty"] = "No tracks in the playlist.";
            _english["notif_item"] = "{0}. {1}";
            _english["notif_none"] = "No notifications.";
            _english["notif_clipboard"] = "Copied to clipboard.";
            _english["help_appearance"] = "Appearance. F6 and Shift F6 switch sections. Tab for controls. F2 repeats. F5 lists controls. Left and Right adjust scale or preview a dropdown. Enter applies a choice or activates a button. Escape cancels a preview.";
            _english["help_color"] = "Color picker. Tab to the hex field, color channels or presets. Left and Right adjust a slider. Hold Shift for small steps. Enter chooses a preset. F2 repeats. F5 lists controls.";
            _english["look_intro"] = "Appearance. F6 switches sections, Tab moves through controls.";
            _english["look_theme"] = "Theme";
            _english["look_wallpaper"] = "Wallpaper";
            _english["look_scale"] = "Interface scale {0}";
            _english["look_symlink"] = "Hide shortcut icons";
            _english["look_snapping"] = "Window snapping";
            _english["look_top"] = "Snap to top bar";
            _english["look_bottom"] = "Snap to taskbar";
            _english["look_sides"] = "Snap to desktop sides";
            _english["look_positions"] = "Remember window positions";
            _english["look_multiple"] = "Remember multiple window positions";
            _english["look_zones"] = "Show window zones icon";
            _english["look_require_shift"] = "Require Shift for window zones";
            _english["look_layouts"] = "Edit window layouts";
            _english["look_swatch"] = "{0}. {1}";
            _english["look_section"] = "{0}. Tab for controls.";
            _english["color_hex"] = "Hex color";
            _english["color_code"] = "{0}, #{1}";
            _english["color_preset"] = "Preset {0}";
            _english["color_alpha"] = "Opacity";
            _english["color_hue"] = "Hue";
            _english["color_saturation"] = "Saturation";
            _english["color_brightness"] = "Brightness";
            _english["color_red"] = "Red";
            _english["color_orange"] = "Orange";
            _english["color_yellow"] = "Yellow";
            _english["color_lime"] = "Lime";
            _english["color_green"] = "Green";
            _english["color_teal"] = "Teal";
            _english["color_cyan"] = "Cyan";
            _english["color_azure"] = "Azure";
            _english["color_blue"] = "Blue";
            _english["color_violet"] = "Violet";
            _english["color_magenta"] = "Magenta";
            _english["color_rose"] = "Rose";
            _english["color_gray"] = "Gray";
            _english["color_black"] = "Black";
            _english["color_white"] = "White";
            _english["color_adjusted"] = "{0} {1} percent. #{2}";
            _english["help_accounts"] = "Accounts. Up, Down or Tab to review account names. F2 repeats, F5 lists all. Passwords stay hidden.";
            _english["help_users"] = "Users. Up, Down or Tab to choose a user, Enter to view details. F2 repeats the current user, F5 reads the details. Shift F5 lists users.";
            _english["help_scan"] = "LAN map. Up and Down read devices. Left goes to the device this one is connected to. Right goes to the first device connected to it. Enter or F9 opens a device's menu: details, gateway, subnet and ping. Tab and Shift Tab reach the IP address, subnet and reload buttons. F2 repeats. F5 reads the whole map. Escape closes a message.";
            _english["scan_wait"] = "Scanning the network.";
            _english["scan_failed"] = "The scan failed.";
            _english["scan_ready"] = "LAN map, {0} devices.";
            _english["scan_router"] = "Router";
            _english["scan_switch"] = "Switch";
            _english["scan_hub"] = "Hub";
            _english["scan_computer"] = "Computer";
            _english["scan_server"] = "Server";
            _english["scan_camera"] = "Security camera";
            _english["scan_fridge"] = "Fridge";
            _english["scan_microwave"] = "Microwave";
            _english["scan_phone"] = "Smartphone";
            _english["scan_subnet"] = "subnet {0} of {1}";
            _english["scan_internet"] = "connected to the internet";
            _english["scan_internet_off"] = "no internet connection, network disabled due to non-payment";
            _english["scan_parent"] = "connected to {0}";
            _english["scan_attached"] = "{0} connects {1}";
            _english["scan_top"] = "This device connects to the internet.";
            _english["scan_end"] = "Nothing is connected to this device.";
            _english["scan_choose"] = "Choose a device with Up and Down first.";
            _english["scan_unavailable"] = "This device can't be chosen here.";
            _english["scan_reload"] = "Scan again";
            _english["scan_ips_on"] = "IP addresses, shown";
            _english["scan_ips_off"] = "IP addresses, hidden";
            _english["scan_subnets_on"] = "Subnets, shown";
            _english["scan_subnets_off"] = "Subnets, hidden";
            _english["scan_details"] = "{0}. Tab moves to the values. Enter copies one.";
            _english["scan_no_gateway"] = "This device has no gateway.";
            _english["scan_gateway"] = "Gateway: {0}.";
            _english["scan_gateway_path"] = "Gateway: {0}, reached through {1}.";
            _english["scan_subnet_members"] = "{0} others in this subnet: {1}.";
            _english["scan_subnet_alone"] = "No other device is in this subnet.";
            _english["scan_copied"] = "Copied.";
            _english["help_visor"] = "Hardware details. F2 or F5 reads the specifications. Use Left and Right for multiple processors, memory modules or network cards.";
            _english["accounts_none"] = "No accounts listed.";
            _english["account_item"] = "{0}. {1}. Password hidden";
            _english["account_mail"] = "Mail";
            _english["account_bank"] = "Bank";
            _english["account_wallet"] = "Wallet";
            _english["account_coin"] = "Coin";
            _english["account_ctf"] = "CTF";
            _english["account_generic"] = "Account";
            _english["users_choose"] = "Select a user.";
            _english["users_none"] = "No users listed.";
            _english["users_intro"] = "{0} users. Tab to choose, Enter for details. {1}";
            _english["users_level"] = "Level {0}. Experience {1}";
            _english["users_karma"] = "Karma {0}";
            _english["visor_cpu"] = "{0}. {1}. {2}. {3} cores. Socket {4}. Health {5}.";
            _english["visor_ram"] = "{0}. {1}. {2}. {3}. Health {4}.";
            _english["visor_gpu"] = "{0}. {1}. Health {2}.";
            _english["visor_psu"] = "{0}. {1}. Available power {2}. Health {3}.";
            _english["visor_board"] = "{0}. {1} processors. Socket {2}. {3} memory slots, {4}. Maximum per slot {5}. {6} PCI slots. Health {7}.";
            _english["visor_disk"] = "{0}. Free {1}. Used {2}. Total {3}. Rated speed {4}. Actual speed {5}. Performance {6}. Health {7}.";
            _english["visor_card"] = "{0}. {1}. {2}. Health {3}.";
            _english["visor_monitor"] = " Monitor support {0}.";
            _english["help_market"] = "Markets. Tab and Shift Tab move between controls. F2 repeats. F5 reads the panel. Shift F5 lists controls. Enter activates. Left and Right preview a dropdown. Enter applies it. F6 switches to the price chart. Up and Down review points. Enter twice confirms a direct transaction. Escape cancels the review.";
            _english["market_intro"] = "Markets. Tab for controls. F5 reads the panel. F6 reviews the price chart.";
            _english["market_coins"] = "Coin amount";
            _english["market_price"] = "Unit price";
            _english["market_wallet"] = "Wallet";
            _english["market_currency"] = "Currency";
            _english["market_search"] = "Search company";
            _english["market_saved"] = "Saved companies";
            _english["market_shares"] = "Shares";
            _english["market_share_price"] = "Share price";
            _english["market_cancel"] = "Cancel offer";
            _english["market_offer"] = "{0}. {1}. Wallet {2}. Quantity {3}. Unit price {4}.";
            _english["market_payment"] = "{0}. {1}. Dividends {2}.";
            _english["market_cancel_order"] = "{0}. {1}. {2}.";
            _english["market_transaction"] = "{0}. {1}. {2} {3} shares at {4}. {5}.";
            _english["market_sell"] = "Sell";
            _english["market_buy"] = "Buy";
            _english["market_confirm"] = "{0} Press Enter again to confirm, Escape to cancel.";
            _english["market_cancelled"] = "Cancelled.";
            _english["market_no_chart"] = "No price history available.";
            _english["market_point"] = "Point {0}";
            _english["market_value"] = "{0}. ${1}";
            _english["market_controls"] = "Market controls. Tab to move.";
            _english["help_log"] = "Log viewer. Control O opens a log. Up and Down read entries. Home and End go to the ends. Page Up and Page Down move 20 entries. F2 repeats. F5 reads up to 20 entries from here.";
            _english["log_picker_unavailable"] = "Open file is unavailable.";
            _english["log_closed"] = "No log open. Control O to open a file.";
            _english["log_empty"] = "This log is empty. Control O to open a file.";
            _english["log_columns"] = "{0} {1}. {2} {3}. {4} {5}";
            _english["log_page"] = "Entries {0} to {1} of {2}. {3}";
            _english["log_intro"] = "Log viewer. {0}. Up and Down to review.";
            _english["help_chat"] = "Chat. Tab or Shift Tab moves between controls. Enter activates or sends a message from the message field. F10 switches between typing and review. Up and Down review messages. Home and End go to the ends. F2 repeats, F5 reads recent messages and Shift F5 lists controls. Shift F10 turns live announcements on or off. F6 switches between chat and guild.";
            _english["chat_message"] = "Message";
            _english["chat_nickname"] = "Nickname";
            _english["chat_register"] = "Register nickname";
            _english["chat_block"] = "Block user";
            _english["chat_show_blocked"] = "Show blocked messages";
            _english["chat_guild_name"] = "Guild name";
            _english["chat_donation"] = "Donation amount";
            _english["chat_invite"] = "Invitation link";
            _english["chat_line"] = "{0}. {1}";
            _english["chat_close_tab"] = "Close {0}";
            _english["chat_unread"] = "{0}, unread messages";
            _english["chat_tab"] = "{0}, channel";
            _english["chat_no_channel"] = "No active channel. Tab to choose one.";
            _english["chat_empty"] = "{0}. No messages.";
            _english["chat_review"] = "{0}. {1}, {2} of {3}";
            _english["chat_register_intro"] = "Register a nickname. Tab to find the field and the Register button.";
            _english["chat_config_intro"] = "Chat settings. Tab to move, Escape to close.";
            _english["chat_live_on"] = "Chat announcements on for the current channel.";
            _english["chat_live_off"] = "Chat announcements off.";
            _english["chat_guild_intro"] = "Guild. Tab for controls. F5 reads the panel. F6 returns to chat.";
            _english["chat_intro"] = "Chat. F10 to type or review. Tab for controls. F6 for guild.";
            _english["help_script"] = "Script window. Tab and Shift Tab move between controls. F2 repeats, F5 reads the window, Shift F5 lists controls. Enter or Space activates. Left and Right preview a choice. Enter applies it and Escape cancels.";
            _english["panel_progress"] = "{0}, {1} percent";
            _english["panel_no_options"] = "No choices.";
            _english["panel_input"] = "{0}, edit. {1}";
            _english["panel_readonly"] = "{0}, read only. {1}";
            _english["panel_blank"] = "Blank";
            _english["panel_toggle"] = "{0}, checkbox";
            _english["panel_dropdown"] = "{0}, dropdown. {1}";
            _english["panel_slider"] = "{0}, slider. {1}";
            _english["panel_button"] = "{0}, button";
            _english["panel_intro"] = "{0} controls. Tab to move. F5 reads the panel.";
            _english["panel_none"] = "No controls available.";
            _english["help_hardware"] = "Hardware installation. Tab and Shift Tab move between storage, slots and actions. Up and Down browse parts or slots. Enter picks a part, then Enter places it in the chosen slot. On an occupied slot Enter requests removal. Escape cancels. Apply sends the changes. F2 repeats, F5 lists.";
            _english["hardware_wait"] = "Loading hardware.";
            _english["hardware_intro"] = "Hardware installation. {0}. {1} parts in storage. Up and Down to review, Tab for slots and actions.";
            _english["hardware_part"] = "{0}. {1}. Health {2} percent. Quality {3}.";
            _english["hardware_storage"] = "Storage";
            _english["hardware_none"] = "No parts in storage.";
            _english["hardware_slots"] = "Installed hardware";
            _english["hardware_no_slots"] = "No slots available.";
            _english["hardware_not_ready"] = "Not ready.";
            _english["hardware_slot"] = "{0} slot {1}. {2}";
            _english["hardware_empty"] = "Empty";
            _english["hardware_place"] = "Place {0}. {1} Enter to install. Escape to cancel.";
            _english["hardware_replace"] = "Replace the motherboard with {0}? Current components will move to storage. Press Enter to continue or Escape to cancel.";
            _english["hardware_remove"] = "Remove {0} to storage? Press Enter to continue or Escape to cancel.";
            _english["hardware_applied"] = "Installed {0} in the preview. Tab to Apply changes.";
            _english["hardware_removed"] = "Moved {0} to storage in the preview.";
            _english["hardware_unavailable"] = "That action is unavailable.";
            _english["hardware_wrong_slot"] = "Choose a matching empty {0} slot.";
            _english["hardware_occupied"] = "No empty {0} slot. Remove a part before fitting another.";
            _english["hardware_shop"] = "Open warehouse";
            _english["hardware_apply"] = "Apply changes";
            _english["hardware_restore"] = "Restore original hardware";
            _english["hardware_sell"] = "Sell {0}";
            _english["hardware_delete"] = "Delete {0}";
            _english["hardware_choose"] = "Choose a part first.";
            _english["hardware_cancel"] = "Cancelled.";
            _english["hardware_loading"] = "Hardware changed. Choose a part again.";
            _english["help_transfer"] = "Transfer. F2 or F5 reads the file, destination and progress. Tab or Shift Tab selects an available action. Enter activates it.";
            _english["help_purchase"] = "Purchase review. F5 reads details. Tab moves through available options. Left and Right change the version and price. Enter toggles the source option or activates Buy. Escape closes without buying.";
            _english["help_warehouse"] = "Warehouse. Up and Down browse devices. Enter selects the current device. Tab finds the pack preview. In the preview use Up and Down to review items, Tab to choose Cancel or Buy, and Enter to activate. F5 reads all. Escape leaves the preview.";
            _english["purchase_summary"] = "{0}. {1}.";
            _english["purchase_hint"] = "Tab to choose options or Buy. Escape to cancel.";
            _english["purchase_unavailable"] = "Purchase unavailable.";
            _english["purchase_price"] = "Price {0}";
            _english["purchase_discount"] = "Was {0}. Now {1}";
            _english["purchase_version"] = "Version {0}. {1}";
            _english["purchase_source"] = "Source code";
            _english["purchase_buy"] = "Buy.";
            _english["purchase_coupons"] = "Cost {0} coupons. {1} available.";
            _english["warehouse_item"] = "{0}, {1}. {2}. {3}";
            _english["warehouse_stock"] = "Warehouse. {0} devices. Up and Down to review. Tab to preview a pack.";
            _english["warehouse_empty"] = "Warehouse. No devices listed. Tab to preview a pack.";
            _english["warehouse_preview"] = "Pack preview. {0}. {1} items. Up and Down to review. Tab for Cancel or Buy.";
            _english["warehouse_show"] = "Preview hardware pack";
            _english["warehouse_buy"] = "Buy pack. {0}";
            _english["warehouse_cancel"] = "Cancel purchase";
            _english["transfer_copy"] = "Copy";
            _english["transfer_download"] = "Download";
            _english["transfer_summary"] = "{0}. {1}. Destination {2}.";
            _english["transfer_hint"] = "Tab to choose an action.";
            _english["transfer_done"] = "Complete.";
            _english["transfer_failed"] = "Transfer failed.";
            _english["transfer_cancel"] = "Cancel transfer";
            _english["transfer_open"] = "Open";
            _english["transfer_close"] = "Close";
            _english["help_mail_login"] = "Mail sign-in. Tab or Shift Tab moves between Account, Password and Sign in. Enter advances or activates Sign in. Control Enter submits. F2 reads the field. Shift F2 reads the selection or caret position.";
            _english["mail_login_intro"] = "Mail sign-in. Tab through the fields. Enter on Sign in or Control Enter submits.";
            _english["mail_login_account"] = "Account";
            _english["mail_login_submit"] = "Sign in";
            _english["mail_login_required"] = "{0} is required.";
            _english["mail_login_wait"] = "Signing in.";
            _english["mail_login_unavailable"] = "Sign in unavailable.";
            _english["reader_active"] = "Output device, {0}.";
            _english["help_text"] = "F11 stops speech. Control F11 redetects your screen reader. Control D shows the desktop or restores windows. Page Up and Page Down step through icons. Home and End go to the first and last. Enter opens an icon. F2 reads the current item. In text, F2 twice spells. F5 lists a folder. F9 opens the item menu, Shift F9 the folder menu. F3 and F4 switch windows. Control W closes the focused window. F7 opens the Main Menu. F8 opens the system tray. Control F8 reviews notifications, newest first. Control Shift F8 moves forward. Control F1 repeats the current tutorial step, and Control Shift F1 goes to it. Control F2 reads the time left on a trace. Shift F1 for application shortcuts.";
            _english["app_help"] = "Inside an app, press Shift F1 again for its shortcuts. F2 repeats the current item. F5 reads more text. F10 edits a save name or attaches a file in mail. Control Enter confirms an Open or Save dialog.";
            _english["help_question"] = "Prompt. F2 repeats the question. Tab or Shift Tab chooses a control. Enter activates a selected button. Escape cancels or dismisses.";
            _english["help_save"] = "Save file. Page Up and Page Down move through items. F2 reads the path and name. F10 switches between the file name and list. Shift F10 changes Allow Import if available. Control Shift N creates a folder. Control Enter saves. Escape cancels.";
            _english["help_open"] = "Open file. Page Up and Page Down move through items. F2 reads the path and selection. F5 lists items. Enter opens a folder. Control Enter confirms the file. Escape cancels.";
            _english["help_setup"] = "Computer setup. Tab and Shift Tab move between fields. F2 repeats the label. Enter on Next submits.";
            _english["help_menu"] = "Main menu. Up and Down choose an option. Enter activates it. F2 repeats the current state. Escape goes back when available.";
            _english["help_switcher"] = "Task switcher. Hold Left Control and press Tab to move. Release Control to switch. Escape cancels.";
            _english["help_context"] = "Context menu. Up, Down, Home and End move through options. F2 repeats. Enter chooses. Escape closes.";
            _english["help_start"] = "Main Menu. Use Up, Down, Home and End. Enter chooses. Right opens Programs. Left returns. Escape goes back or closes.";
            _english["help_tray"] = "System tray. Left and Right move. F2 repeats. Enter activates. Up and Down move through the network list. Escape exits.";
            _english["help_welcome"] = "Welcome. F2 repeats the page. Tab or Shift Tab moves between buttons. Enter chooses. Escape skips.";
            _english["help_tutorial"] = "Tutorial. N or Enter goes to the next page when there is one. On other steps, Enter goes to the window or desktop where you do the action. Backspace goes back when available. R repeats. M opens a linked Manual page. From any window, Control F1 repeats the step and Control Shift F1 returns to the tutorial. S or Escape asks whether to turn the whole tutorial off.";
            _english["help_files"] = "File Explorer. Page Up and Page Down step through icons. Home and End move to the ends. Enter opens. Alt Up goes to the parent folder. F2 reads the path. F5 lists items. F9 opens the item menu. Shift F9 opens the folder menu. Each computer has its own File Explorer window. F3 and F4 switch between windows. To copy a file to another computer, choose Copy in the item menu, switch windows, then choose Paste in the folder menu.";
            _english["help_terminal"] = "Terminal. F2 reads the current line. F5 reads ten lines. Control Up starts review. Control Up and Down move by line. Control Left and Right move by word, and with Shift by character. F2 twice spells the word or line. Control Shift C copies. Control Shift V pastes, here and in text fields. Type to return to live input.";
            _english["help_editor"] = "Editor. F2 reads the current line and column, and twice spells the line. F5 reads your selection or the text from the caret. Control O opens a file. Control S saves.";
            _english["help_document"] = "Document. Control O opens a file. F2 reads the line. F5 reads the document. Up and Down move by line. Home and End jump to the ends. Control Left and Right move by word, and with Shift by character. F2 twice spells the word or line. Control Shift C copies.";
            _english["help_news"] = "News. Up and Down move through headlines. Enter or F5 reads details. Left and Right change the category. Control R refreshes.";
            _english["help_browser"] = "Browser. Control L selects the address. Alt Left and Right go back and forward. Alt H opens home. Alt B opens bookmarks. Up and Down browse items. Page Up and Page Down change results pages. Tab and Shift Tab focus controls. Enter chooses. F2 repeats.";
            _english["help_bookmarks"] = "Bookmarks. Up, Down, Home and End move through the list. Enter opens a bookmark. Delete removes it. The last item adds the current page. F2 repeats. F5 says how many there are. Escape or Alt B closes the list.";
            _english["help_mail"] = "Mail. Up and Down move through messages. Alt Up and Down move within a thread. Control with arrows reviews text, and Control Shift Left and Right move by character. F2 reads the message, and twice spells the reviewed word or line. W writes, R replies. In a new email, Tab moves through the fields, the blanks of a template and its buttons, and Enter fills in a blank. Control V pastes. F10 attaches. Control Enter sends. A reads the attachment name. Shift A downloads it.";
            _english["help_map"] = "Map. F2 reads the current state. Up and Down browse history. S toggles saved computers. C centers the map. Escape closes the saved list.";
            _english["help_manual"] = "Manual. Up, Down, Home and End move through sections, entries and the lines of a page. Enter opens. Backspace returns from a page to its list, then up a level. On a page, Tab and Shift Tab move between links, headings and buttons. Control Left and Control Right read words, and with Shift characters. Control Shift C copies, and F2 twice spells the word or line. Control F searches all entries. Enter or Down goes to the results. Alt Left and Alt Right follow the page history and Alt H goes to the main sections. C reads the whole page and R repeats.";
            _english["help_mission"] = "Mission. F2 repeats the details. Enter accepts. Escape cancels.";
            _english["help_properties"] = "Properties. F2 or F5 reads the file details. Control W closes the window.";
            _english["help_settings"] = "Preferences. Tab or Shift Tab moves between controls. F2 repeats. F5 lists controls. Enter or Space selects. Left and Right adjust a slider or preview a tutorial choice. Enter applies the choice. Escape cancels the preview.";
            _english["debug_enabled"] = "Debug mode enabled";
            _english["debug_disabled"] = "Debug mode disabled";
            _english["editor_position"] = "Line {0} of {1}, column {2}. {3}";
            _english["editor_output"] = "Editor output. {0}";
            _english["help_code"] = "Code editor. Control B compiles. Shift F5 reads all editor output. Control F5 and Control Shift F5 read the next and previous output lines. F2 reads the source line and column. F5 reads the selection or remaining source. Control O opens a file. Control S saves.";
            _english["diagnostic_line"] = "Output {0} of {1}. {2}";
            _english["diagnostics_empty"] = "No editor output.";
            _english["help_recovery"] = "Recovery. Tab or Shift Tab selects an action. Enter chooses it. Press Enter again to confirm restart or disconnect. Escape cancels or leaves details. Up, Down, Home and End review details. F2 repeats. F5 reads all.";
            _english["recovery_intro"] = "{0}. Tab to choose an action. Enter to activate.";
            _english["recovery_panic"] = "Kernel panic. The simulated computer stopped responding";
            _english["recovery_game_over"] = "Game over";
            _english["recovery_show"] = "Show details";
            _english["recovery_hide"] = "Hide details";
            _english["recovery_copy"] = "Copy history to clipboard";
            _english["recovery_close"] = "Dismiss strike";
            _english["recovery_disconnect"] = "Close and disconnect";
            _english["recovery_restart"] = "Restart computer";
            _english["recovery_confirm"] = "{0}? Press Enter again to confirm or Escape to cancel.";
            _english["recovery_cancelled"] = "Cancelled. {0}";
            _english["recovery_no_details"] = "No details available.";
            _english["recovery_row"] = "Detail {0} of {1}. {2}";
            _english["recovery_log"] = "{0}. {1}. Public address {2}. Local address {3}. From {4}.";
            _english["recovery_via"] = " Via {0}.";
            _english["editor_selection"] = "Selection. {0}";
            _english["editor_unavailable"] = "Cannot read the editor";
            _english["editor_line_end"] = "End of line";
            _english["editor_space"] = "Space";
            // A capital letter read on its own, while moving or spelling by character.
            _english["char_cap"] = "cap {0}";
            _english["editor_tab"] = "Tab";
            _english["field_deleted"] = "Deleted {0}";
            _english["field_pasted"] = "Pasted {0}";
            _english["field_pasted_cut"] = "Field full. Only pasted {0}";
            _english["field_paste_refused"] = "Nothing pasted. The field is full or does not accept this text.";
            _english["field_clipboard_empty"] = "Clipboard is empty";
            _english["field_begin"] = "Beginning of field";
            _english["field_end"] = "End of field";
            _english["field_newline"] = "New line";
            _english["field_selected"] = "{0}, selected";
            _english["field_unselected"] = "{0}, unselected";
            _english["field_cleared_selection"] = "Selection cleared. {0}";
            _english["field_blank"] = "Blank";

            // ===== TRAFFIC CAMERAS =====
            _english["help_traffic"] = "Traffic camera. Left and Right switch cameras while the picture shows its camera buttons. Up and Down go through the traffic lights and cars in the picture, from left to right. Enter switches the traffic light you hear, if the lights are unlocked. T reads the tracked vehicle and selects its next traffic light. F2 reads the camera and status. F5 reads everything in the picture. While this window is in front, the tracked vehicle's distance to its next traffic light is spoken at 45, 30 and 15 meters.";
            _english["traffic_camera"] = "Camera {0} of {1}.";
            _english["traffic_counts"] = "Traffic lights in view: {0}. Cars: {1}.";
            _english["traffic_locked"] = "Traffic lights locked.";
            _english["traffic_unlocked"] = "Traffic lights unlocked.";
            _english["traffic_no_signal"] = "No Signal";
            _english["traffic_unavailable"] = "The camera picture isn't available.";
            _english["traffic_nothing"] = "No traffic lights or cars in view.";
            _english["traffic_none_selected"] = "Nothing selected. Use Up and Down to choose a traffic light.";
            _english["traffic_gone"] = "That is no longer in view.";
            _english["traffic_follows"] = "The camera follows the vehicle and can't be switched.";
            _english["traffic_no_switch"] = "The camera can't be switched.";
            _english["traffic_green"] = "green";
            _english["traffic_red"] = "red";
            _english["traffic_mixed"] = "green and red";
            _english["traffic_left"] = "left";
            _english["traffic_center"] = "center";
            _english["traffic_right"] = "right";
            _english["traffic_away"] = "moving away";
            _english["traffic_toward"] = "coming toward the camera";
            _english["traffic_leftward"] = "going left";
            _english["traffic_rightward"] = "going right";
            _english["traffic_stopped"] = "stopped";
            _english["traffic_light"] = "Traffic light, {0}, for traffic {1}, {2}, {3}";
            _english["traffic_light_plain"] = "Traffic light, {0}, {1}, {2}";
            _english["traffic_light_tracked"] = "{0}, the tracked vehicle's next light";
            _english["traffic_car"] = "Car, {0}, {1}, {2}, {3}";
            _english["traffic_vehicle_tracked"] = "Tracked vehicle, {0}, {1}, {2}, {3}";
            _english["traffic_switched"] = "Traffic light switched to {0}.";
            _english["traffic_switch_locked"] = "Locked. These traffic lights can't be switched.";
            _english["traffic_no_target"] = "No vehicle is being tracked.";
            _english["traffic_target_hidden"] = "The tracked vehicle isn't in the picture.";
            _english["traffic_target_selected"] = "Its light is selected.";
            _english["traffic_target_switch"] = "Its light is selected. Enter switches it.";
            _english["traffic_meter"] = "1 meter";
            _english["traffic_meters"] = "{0} meters";
            _english["traffic_cue"] = "Junction in {0}.";
            _english["traffic_cue_light"] = "Light {0}.";
            _english["traffic_cue_light_hidden"] = "Light not in view.";
            _english["traffic_cue_crossing"] = "Crossing {0}.";
            _english["traffic_cue_car"] = "1 other car at the junction.";
            _english["traffic_cue_cars"] = "{0} other cars at the junction.";
            _english["traffic_cue_changed"] = "Light {0}.";
            _english["traffic_cue_stopped"] = "The vehicle stopped at the light.";
            _english["traffic_cue_passed"] = "The vehicle passed the junction.";
            _english["traffic_crash"] = "The tracked vehicle crashed.";

            // ===== UI FOCUS =====
            _english["ui_focus"] = "{0}";
            _english["ui_opened"] = "{0} opened";
            _english["ui_closed"] = "{0} closed";

            // ===== NOTIFICATIONS =====
            _english["notif_info"] = "Notification";
            _english["notif_warning"] = "Warning";
            _english["error_prefix"] = "Error: {0}";
            _english["warning_message"] = "Warning: {0}. Press Enter or Escape to dismiss.";

            // ===== INSTALL DIALOG =====
            _english["install_welcome"] = "New computer setup. Tab between fields, Enter on Next to confirm. Username, 1 of 5.";
            _english["install_next"] = "Next";
            _english["install_username"] = "Username";
            _english["install_pcname"] = "Computer name";
            _english["install_password"] = "Password";
            _english["install_confirm_password"] = "Confirm password";
            _english["install_unknown_field"] = "Input field";

            // ===== INTRO =====
            _english["intro_skip"] = "Grey Hack. Press Escape to skip intro.";

            // ===== MAIN MENU =====
            _english["menu_main"] = "Main menu. {0}";
            _english["menu_gamemode"] = "Select game mode: {0}. Up and Down to switch, Enter to confirm, Escape to go back.";
            _english["menu_online"] = "Online Mode";
            _english["menu_singleplayer"] = "Single Player";
            _english["menu_connecting"] = "Connecting to server...";
            _english["menu_start_confirm"] = "Press Enter to start game. Tab for reset options. Escape to go back.";
            _english["menu_starting"] = "Starting game...";

            // ===== TUTORIAL =====
            _english["tutorial_page"] = "Tutorial page {0} of {1}";
            _english["tutorial_title"] = "Tutorial";
            _english["tutorial_none"] = "No tutorial step is open.";
            _english["tutorial_blank"] = "The tutorial window is empty. Restart the game to resume your last unfinished step.";
            _english["tutorial_nav_next"] = "N for next, R to repeat.";
            _english["tutorial_nav_back"] = "N for next, Backspace for previous, R to repeat.";
            _english["tutorial_no_next"] = "This step has no Next button. {0}";
            _english["tutorial_desktop"] = "the desktop";
            _english["tutorial_hint_return"] = "Control Shift F1 goes to the tutorial, then N for next.";
            _english["tutorial_hint_folder"] = "Arrow keys go to File Explorer. Open that folder there, then press N.";
            _english["tutorial_hint_menu"] = "Press F7 to open the Main Menu, then choose Settings.";
            _english["tutorial_hint_settings"] = "Move down to Settings in this menu, then press Enter.";
            _english["tutorial_hint_network"] = "Press F8 to open the system tray, move right to Network, then press Enter.";
            _english["tutorial_hint_network_here"] = "Move to Network in the system tray, then press Enter.";
            _english["tutorial_hint_tray"] = "Press F8 to close the system tray.";
            _english["tutorial_hint_close"] = "Enter goes to {0}. Control W closes it when you are done.";
            _english["tutorial_hint_close_here"] = "Control W closes {0} when you are done.";
            _english["tutorial_hint_properties"] = "In File Explorer, move to a file, press F9 and choose Properties. Enter goes there.";
            _english["tutorial_hint_go"] = "Enter goes to {0}. The tutorial continues when you have done this.";
            _english["tutorial_hint_here"] = "Do this in {0}. The tutorial then continues.";
            _english["tutorial_hint_manual"] = "M opens the linked Manual page.";
            _english["tutorial_hint_repeat"] = "Control F1 repeats this step from anywhere.";
            _english["tutorial_no_back"] = "No previous page available.";

            // ===== WELCOME =====
            _english["welcome_buttons"] = "Buttons: {0}. Tab to switch, Enter to press.";
            _english["welcome_button_focus"] = "{0}, button {1} of {2}";
            _english["welcome_skip"] = "Tutorial skipped. You can re-enable it in Settings.";
            _english["welcome_terminal_question"] = "Do you have experience with terminals?";
            _english["welcome_terminal_yes"] = "Terminal tutorial will be shortened. Starting tutorial.";
            _english["welcome_terminal_no"] = "Starting tutorial.";

            // ===== FILE EXPLORER =====
            _english["explorer_path"] = "Path: {0}, {1} items";
            _english["explorer_empty"] = "Path: {0}, empty folder";
            _english["explorer_folder"] = "Folder: {0}, {1} of {2}";
            _english["explorer_file"] = "{0}, {1} of {2}";
            _english["explorer_program"] = "Program: {0}, {1} of {2}";
            _english["explorer_up"] = "Up to parent";
            _english["explorer_back"] = "Back";
            _english["explorer_forward"] = "Forward";
            _english["explorer_boundary"] = "No folder in that direction";

            // ===== DESKTOP =====
            _english["desktop_focus"] = "Desktop, {0} icons";
            _english["desktop_trash"] = "Trash, {0} of {1}";
            _english["trash_name"] = "Trash";
            _english["explorer_no_items"] = "No selectable items";
            _english["explorer_folder_name"] = "{0} folder";
            _english["taskbar_no_focus"] = "No window focused";
            _english["dialog_question"] = "{0}. {1}. Tab to choose, Enter to activate, Escape to cancel.";
            _english["dialog_control"] = "{0}, {1} of {2}";
            _english["dialog_price"] = "Price";
            _english["reboot_question"] = "Restart this computer? Tab to choose, Enter to activate, Escape to cancel.";
            _english["shutdown_question"] = "Shut down this computer? Tab to choose, Enter to activate, Escape to cancel.";
            _english["settings_intro"] = "{0}. Tab to move, Enter to choose, F5 to list controls.";
            _english["settings_choose"] = "{0} controls. Tab to choose, Enter to activate.";
            _english["settings_empty"] = "No available controls";
            _english["settings_music"] = "Music volume, {0} percent. Left or Right to adjust";
            _english["settings_effects"] = "Sound effects volume, {0} percent. Left or Right to adjust";
            _english["settings_on"] = "{0}, on";
            _english["settings_off"] = "{0}, off";
            _english["settings_step"] = "Tutorial step, {0}. Left or Right to preview";
            _english["settings_preview"] = "{0}. Enter to apply, Escape to cancel";
            _english["properties_info"] = "{0}, {1}, {2}. Location {3}. Date {4}.";
            _english["dialog_save"] = "{0}. F10 to edit the file name. Control Enter to save, Escape to cancel.";
            _english["dialog_open"] = "{0}. Choose a file. Control Enter to confirm, Escape to cancel.";
            _english["dialog_cancelled"] = "Cancelled";
            _english["dialog_file_name"] = "File name";
            _english["dialog_file_list"] = "File list";
            _english["dialog_import_on"] = "Allow import on. Shift F10 to change.";
            _english["dialog_import_off"] = "Allow import off. Shift F10 to change.";
            _english["dialog_new_folder"] = "New folder. Type a name and press Enter.";
            _english["dialog_no_folder"] = "New folder is unavailable.";
            _english["dialog_unavailable"] = "Cannot confirm. Check the selection or file name.";
            _english["context_disabled"] = "{0}, unavailable";
            _english["programs_heading"] = "Programs, submenu";
            _english["start_menu_open"] = "Main Menu. {0}. Up and Down to move, Enter to choose, Escape to close.";
            _english["programs_open"] = "Programs. {0}. Enter to open, Left to go back.";
            _english["programs_empty"] = "No programs listed yet. Left to go back.";
            _english["taskbar_window"] = "{0}, window {1} of {2}";
            _english["computer_local"] = "this computer";
            _english["computer_remote"] = "remote computer";
            _english["taskbar_no_windows"] = "No windows open";

            // ===== MAIL =====
            _english["mail_loaded"] = "Mail: {0}. {1} emails";
            _english["mail_item"] = "{0}, from {1}";
            _english["mail_item_unread"] = "{0}, from {1}, unread";
            _english["mail_no_emails"] = "No emails";
            _english["mail_write_panel"] = "Write email. Tab through fields. F10 to attach a file. Control Enter to send. Up and Down to browse templates, Enter to select.";
            _english["help_mail_blank"] = "Fill in a blank. Type or paste the value. Enter accepts, Escape cancels and F2 reads what you typed.";
            _english["mail_template_chosen"] = "{0}. Tab moves through the email.";
            _english["mail_template_blank"] = "{0}. 1 blank to fill in. Tab moves through the email, Enter fills in a blank.";
            _english["mail_template_blanks"] = "{0}. {1} blanks to fill in. Tab moves through the email, Enter fills in a blank.";
            _english["mail_template_remove"] = "Remove template, button";
            _english["mail_template_removed"] = "Template removed. Body";
            _english["mail_blank"] = "{0}, blank {1} of {2}. {3}";
            _english["mail_blank_empty"] = "Not filled in. Enter to fill in.";
            _english["mail_blank_intro"] = "{0}. Type or paste the value. Enter accepts, Escape cancels.";
            _english["mail_blank_warning"] = "Not filled in: {0}. Press Control Enter again to send anyway.";
            _english["mail_blank_unavailable"] = "This blank cannot be filled in.";
            _english["mail_blank_ID_NAME"] = "User name";
            _english["mail_blank_ID_NAME_ADMIN"] = "Admin name";
            _english["mail_blank_ID_SIGN"] = "Signature";
            _english["mail_blank_ID_ACCTYPE"] = "Account type";
            _english["mail_blank_ID_COMPANY_NAME"] = "Company name";
            _english["mail_blank_ID_LIB_NAME"] = "Library name";
            _english["mail_blank_ID_LOCAL_IP"] = "Local IP";
            _english["mail_blank_ID_SERVICE"] = "Service";
            _english["mail_blank_ID_POLICE_STATION"] = "Police station";
            _english["mail_blank_ID_POLICE_NAME"] = "Police name";
            _english["mail_blank_ID_SUSPECT_NAME"] = "Suspect name";
            _english["mail_shell_settings"] = "Reverse shell settings, button. {0}";
            _english["mail_shell_ready"] = "Configured";
            _english["mail_shell_not_ready"] = "Not configured";
            _english["mail_shell_open"] = "Reverse shell settings. Public IP address";
            _english["mail_shell_closed"] = "Reverse shell settings closed";
            _english["mail_shell_address"] = "Public IP address";
            _english["mail_shell_port"] = "Port";
            _english["mail_shell_apply"] = "Apply, button";
            _english["mail_shell_applied"] = "Reverse shell configured";
            _english["mail_paste_no_field"] = "No text field selected. Tab to one first.";
            _english["mail_templates"] = "Templates. Up and Down to browse, Enter to choose. Tab to edit.";
            _english["mail_template_preview"] = "{0}. {1}";
            _english["mail_field_reply"] = "Reply";
            _english["mail_field_value"] = "{0}. {1}";
            _english["hidden_value"] = "Hidden";
            _english["mail_attached"] = "Attached {0}";
            _english["mail_attach_unavailable"] = "Attachments unavailable here";
            _english["mail_template"] = "{0}, {1} of {2}";
            _english["mail_inbox"] = "Inbox";

            // ===== MANUAL =====
            _english["manual_title"] = "Manual";
            _english["manual_view"] = "{0}. {1}";
            _english["manual_empty"] = "Nothing is listed here.";
            _english["manual_not_opened"] = "{0} did not open.";
            _english["manual_top"] = "These are the main sections.";
            _english["manual_no_back"] = "No earlier page.";
            _english["manual_no_forward"] = "No later page.";
            _english["manual_search"] = "Search the manual";
            _english["manual_no_search"] = "Search is not available in this guide. Backspace goes back to Scripting.";
            _english["manual_no_content"] = "No entry is open. Choose one in the list and press Enter.";
            _english["manual_blank"] = "This entry has no text.";
            _english["manual_link"] = "link {0}";
            _english["manual_expanded"] = "{0}, expanded";
            _english["manual_collapsed"] = "{0}, collapsed";
            _english["manual_links_hint"] = "Tab moves between the links, headings and buttons. Enter opens them.";
            _english["manual_no_links"] = "This page has no links or headings.";
            _english["manual_nothing_here"] = "Nothing to open on this line.";
            _english["manual_choose_link"] = "This line has {0} links. Press Tab to choose one.";
            _english["manual_bad_link"] = "This link does not lead to a manual page.";
            _english["manual_link_back"] = "Alt Left goes back to {0}.";
            _english["manual_page"] = "Page {0} of {1}. {2}";
            _english["manual_guide"] = "GreyScript guide";
            _english["manual_guide_opened"] = "GreyScript guide, {0} pages. Up and Down read lines. Page Up and Page Down change pages. Enter on a line of the contents goes to that chapter. Backspace closes the guide.";
            _english["manual_guide_failed"] = "The GreyScript guide could not be read. Backspace closes it.";

            // ===== TERMINAL =====
            _english["terminal_no_completions"] = "No completions";
            _english["terminal_review_mode"] = "Review mode";
            _english["terminal_review_exit"] = "Live";
            _english["terminal_top_of_buffer"] = "Top of buffer";
            _english["terminal_beginning_of_line"] = "Beginning of line";
            _english["terminal_end_of_line"] = "End of line";
            _english["terminal_empty_line"] = "Blank";
            _english["terminal_hidden"] = "Hidden input";
            _english["terminal_line"] = "Line {0} of {1}. {2}";
            _english["terminal_copied"] = "Copied: {0}";
            _english["terminal_nothing_to_copy"] = "Nothing to copy";
            _english["terminal_input_start"] = "Start of input";
            _english["terminal_input_end"] = "End of input";

            // ===== DOCUMENTS AND NEWS =====
            _english["document_ready"] = "Document. {0}. Up and Down to read, F5 for the full text.";
            _english["document_empty"] = "No document text. Control O to open a file.";
            _english["news_headline"] = "News, {0}. {1}. {2} of {3}";
            _english["news_state"] = "News, {0}. {1}";
            _english["news_empty"] = "News, {0}. No headlines.";

            // ===== BROWSER =====
            _english["browser_panel"] = "{0}";
            _english["browser_search_hint"] = "Type a query and press Enter to search. Up and Down to navigate results. Page Up and Page Down to change page. Alt+N new pages, Alt+P popular, Alt+L lucky.";
            _english["browser_bank_login_hint"] = "Enter account and password, then press Enter.";
            _english["browser_no_results"] = "No results";
            _english["browser_search_input"] = "Search";
            _english["browser_address"] = "Address bar";
            _english["browser_address_unavailable"] = "Address bar unavailable";
            _english["browser_page_content"] = "{0}. {1}";
            _english["browser_web_no_elements"] = "No interactive elements on this page";
            _english["browser_web_link"] = "Link";
            _english["browser_web_button"] = "Button";
            _english["browser_web_input"] = "Input";
            _english["browser_web_element"] = "Element";
            _english["browser_web_item"] = "{0}: {1}. {2} of {3}";
            _english["browser_web_activated"] = "Activated {0}";
            _english["browser_web_input_focused"] = "{0}. Type text.";
            _english["browser_filter_new"] = "Searching new pages";
            _english["browser_filter_popular"] = "Searching popular pages";
            _english["browser_filter_lucky"] = "Feeling lucky";
            _english["browser_search_results"] = "{0} results, page {1}";
            _english["browser_page_loaded"] = "Page loaded";
            _english["browser_not_found"] = "Page not found";
            _english["browser_url_not_found"] = "URL not found";
            _english["browser_no_internet"] = "No internet access";
            _english["browser_connection_closed"] = "{0}";
            _english["browser_current_state"] = "{0}. {1}";
            _english["browser_bank_balance"] = "Balance: {0}";
            _english["browser_bank_logged"] = "{0}. {1}";
            _english["browser_police_info"] = "IP: {0}, File: {1}";
            _english["browser_mail_user"] = "User: {0}";
            _english["browser_search_item"] = "{0}. {1}. {2} of {3}";
            _english["browser_shop_loaded"] = "{0} items";
            _english["browser_shop_item"] = "{0}. {1}. {2} of {3}";
            _english["browser_cards_empty"] = "Nothing is listed here.";
            _english["browser_jobs_loaded"] = "{0} jobs";
            _english["browser_job_item"] = "{0}. {1}. {2} of {3}";
            _english["browser_job_rep"] = "Min reputation: {0}";
            _english["browser_exploits_loaded"] = "{0} exploits";
            _english["browser_transaction"] = "{0}. {1} of {2}";
            _english["browser_transaction_details"] = "{0}{1}. {2:+$#,0;-$#,0;$0}. From account {3}. Reason, {4}";
            _english["browser_payment_failed"] = "Failed. ";
            _english["browser_bookmark_item"] = "{0}, {1} of {2}";
            _english["browser_bookmarks_closed"] = "Bookmarks closed";
            _english["browser_bookmarks_open"] = "Bookmarks, {0} saved.";
            _english["browser_bookmarks_none"] = "No bookmarks saved.";
            _english["browser_bookmarks_unavailable"] = "Bookmarks did not open";
            _english["browser_bookmark_add"] = "Add this page, button";
            _english["browser_bookmark_added"] = "Added {0}";
            _english["browser_bookmark_deleted"] = "Deleted {0}.";
            _english["browser_bookmark_no_delete"] = "This is not a bookmark";
            _english["browser_bookmark_opening"] = "Opening {0}";
            _english["browser_form_activated"] = "Activated {0}";
            _english["browser_form_text_field"] = "Text field";

            // ===== SECURITY CAMERAS =====
            _english["help_camera"] = "Security camera. Arrow keys or W A S D turn the camera, and things are spoken as they come into view. Page Up and Page Down zoom in and out. Small text can only be read when you zoom in. F5 lists what is in view, from left to right. Tab and Shift Tab, Home and End choose an item, and the mod then says where it moves while you turn. Enter copies the chosen note. Control Up and Control Down read it by line, Control Left and Control Right by word, and with Shift by character. Control Shift C copies the line or word, and F2 twice spells it. F2 reads the camera, its direction and zoom.";
            _english["cam_opened"] = "{0}. Arrows turn the camera. Page Up and Page Down zoom. F5 lists what is in view.";
            _english["cam_no_position"] = "The mod can't find the notes for this camera. People are still announced.";
            _english["cam_no_signal"] = "No signal";
            _english["cam_status"] = "{0}. {1}. {2}. {3}.";
            _english["cam_status_static"] = "{0}. {1}.";
            _english["cam_turn_left"] = "{0} degrees left";
            _english["cam_turn_right"] = "{0} degrees right";
            _english["cam_turn_up"] = "{0} degrees up";
            _english["cam_turn_down"] = "{0} degrees down";
            _english["cam_turn_none"] = "Facing straight ahead";
            _english["cam_zoom"] = "Zoom {0} times";
            _english["cam_zoom_max"] = "Maximum zoom, {0} times";
            _english["cam_zoom_none"] = "No zoom";
            _english["cam_limit_left"] = "Left limit";
            _english["cam_limit_right"] = "Right limit";
            _english["cam_limit_up"] = "Top limit";
            _english["cam_limit_down"] = "Bottom limit";
            _english["cam_count"] = "{0} in view";
            _english["cam_nothing"] = "Nothing in view";
            _english["cam_list"] = "{0}. {1}";
            _english["cam_new_items"] = "{0} new in view: {1}";
            _english["cam_position"] = "{0}, {1} of {2}";
            _english["cam_item"] = "{0}, {1}";
            _english["cam_item_text"] = "{0}, {1}: {2}";
            _english["cam_item_small"] = "{0}, {1}, too small to read";
            _english["cam_sticky_note"] = "Sticky note";
            _english["cam_note"] = "Note";
            _english["cam_sign"] = "Sign";
            _english["cam_sticky_notes"] = "{0} sticky notes";
            _english["cam_notes"] = "{0} notes";
            _english["cam_signs"] = "{0} signs";
            _english["cam_person"] = "Person, {0}";
            _english["cam_person_unnamed"] = "Person";
            _english["cam_person_at"] = "{0}, {1}";
            _english["cam_microwave"] = "Microwave";
            _english["cam_fridge"] = "Fridge";
            _english["cam_appliance"] = "Appliance";
            _english["cam_microwave_at"] = "at the microwave";
            _english["cam_fridge_at"] = "at the fridge";
            _english["cam_appliance_at"] = "at the appliance";
            _english["cam_dir_top_left"] = "top left";
            _english["cam_dir_top_center"] = "top";
            _english["cam_dir_top_right"] = "top right";
            _english["cam_dir_middle_left"] = "left";
            _english["cam_dir_middle_center"] = "center";
            _english["cam_dir_middle_right"] = "right";
            _english["cam_dir_bottom_left"] = "bottom left";
            _english["cam_dir_bottom_center"] = "bottom";
            _english["cam_dir_bottom_right"] = "bottom right";
            _english["cam_selected_gone"] = "{0} is out of view";
            _english["cam_choose_first"] = "Choose something in view with Tab first.";
            _english["cam_copy_small"] = "{0} is too small to read. Zoom in first.";
            _english["cam_copied_address"] = "Copied address {0}";
            _english["cam_copy_failed"] = "The game's clipboard isn't available.";
            _english["cam_review_top"] = "First line of the note";
            _english["cam_review_bottom"] = "Last line of the note";
            _english["cam_review_line_start"] = "Beginning of line";
            _english["cam_review_line_end"] = "End of line";
            _english["cam_review_blank"] = "Blank";

            // ===== MAIL ENHANCEMENTS =====
            _english["mail_thread_info"] = "{0}, from {1}, {2} messages";
            _english["mail_message_count"] = "{0} messages";
            _english["mail_thread_message"] = "Message {0} of {1}, from {2}. {3}";
            _english["mail_thread_top"] = "First message";
            _english["mail_thread_bottom"] = "Last message";
            _english["mail_no_thread"] = "Single message";
            _english["mail_reply_opened"] = "Reply field opened";
            _english["mail_reply_closed"] = "Reply field closed";
            _english["mail_deleted"] = "Email deleted";
            _english["mail_filter_inbox"] = "Inbox";
            _english["mail_filter_outbox"] = "Outbox";
            _english["mail_has_attachment"] = "Attachment present";
            _english["mail_no_attachment"] = "No attachment";
            _english["mail_no_selection"] = "No email selected";
            _english["mail_reread"] = "{0}, from {1}, {2} messages";
            _english["mail_field_to"] = "To";
            _english["mail_field_subject"] = "Subject";
            _english["mail_field_body"] = "Body";
            _english["mail_attachment_name"] = "Attachment: {0}";
            _english["mail_attachment_downloading"] = "Downloading {0}";
            _english["mail_review_top"] = "Top of message";
            _english["mail_review_bottom"] = "End of message";
            _english["mail_review_blank"] = "Blank";
            _english["mail_review_beginning"] = "Beginning of line";
            _english["mail_review_end"] = "End of line";
            _english["mail_review_copied"] = "Copied: {0}";
            _english["mail_review_nothing_to_copy"] = "Nothing to copy";

            // ===== NETWORK MAP =====
            _english["map_loaded"] = "Network map. {0} history entries";
            _english["map_node_scanned"] = "Node scanned: {0}";
            _english["map_saved_opened"] = "Saved computers. {0} entries. Up and Down to navigate, Enter to connect, E to edit, Delete to remove, Escape to close.";
            _english["map_saved_closed"] = "Saved computers closed";
            _english["map_add_computer"] = "Add computer. Fill in user, password, and IP, then apply.";
            _english["map_centered"] = "Centered on player";
            _english["map_no_saved_ips"] = "Map history is empty";
            _english["map_saved_ip"] = "{0}, {1} of {2}";
            _english["map_state"] = "Map. IP: {0}. {1} history entries";
            _english["map_saved_pc"] = "{0} at {1}, {2} of {3}";
            _english["map_pc_deleted"] = "Computer deleted";
            _english["map_pc_editing"] = "Editing. Tab between fields, apply to save.";
            _english["map_pc_user"] = "User";
            _english["map_pc_address"] = "Address";

            // ===== LAN CONFIGURATION AND COMPANY ADMIN =====
            _english["help_lan_config"] = "LAN Configuration. Tab and Shift Tab reach the network list, Connect, the network actions, the panels below the map and the network speed. After you connect, Up and Down read the devices, and Left and Right follow their connections. While configuration mode is on, Enter on a device lists the changes you can make: add a device, set its address, or remove it. Apply changes and Restore Payment take money, so they need a second Enter. F2 repeats. F5 reads the network details and the whole map.";
            _english["help_company"] = "Company Admin. Tab and Shift Tab reach the map buttons, admin restore, the internet speed, the company list and the rshell settings. Up and Down read the devices, and Left and Right follow their connections. Enter or F9 opens a device's menu, which also offers Open rshell. F2 repeats. F5 reads the company details and the whole map.";
            _english["help_lan_address"] = "Device address. Type the local address. Tab reaches the gateway when it is shown, then Apply and Cancel.";
            _english["lan_config_listing"] = "LAN Configuration. Loading your rented networks.";
            _english["lan_config_title"] = "LAN Configuration. {0}.";
            _english["lan_config_loading"] = "Loading the network.";
            _english["lan_config_ready"] = "{0}, {1} devices. {2}";
            _english["lan_mode_hint_on"] = "Configuration mode is on. Enter on a device lists the changes you can make.";
            _english["lan_mode_hint_off"] = "Configuration mode is off. Enter on a device opens its menu.";
            _english["lan_mode"] = "Configure local network";
            _english["lan_network_list"] = "Rented network";
            _english["lan_network"] = "Network {0}";
            _english["lan_password"] = "Root password: {0}";
            _english["lan_speed"] = "Network speed";
            _english["lan_speed_pending"] = "Not applied yet. Tab to Apply new network speed.";
            _english["lan_speed_kept"] = "Speed change cancelled. {0}";
            _english["lan_group"] = "{0}: {1}";
            _english["lan_fire"] = "Fire administrator. {0}";
            _english["lan_marked"] = "marked for removal";
            _english["lan_no_address"] = "address not set";
            _english["lan_actions"] = "Changes for {0}.";
            _english["lan_no_actions"] = "{0} can't be changed.";
            _english["lan_action_add"] = "Add a device";
            _english["lan_action_address"] = "Set the address";
            _english["lan_action_remove"] = "Remove";
            _english["lan_action_restore"] = "Undo removal";
            _english["lan_action_failed"] = "The change could not be started.";
            _english["lan_added"] = "{0} added. {1}";
            _english["lan_removed_new"] = "New device removed. {0}";
            _english["lan_marked_now"] = "Marked for removal. {0}";
            _english["lan_unmarked"] = "Removal undone. {0}";
            _english["lan_address_intro"] = "Device address. {0} {1}";
            _english["lan_address_set"] = "Address set to {0}.";
            _english["lan_apply_charge"] = "Apply changes. You pay ${0} now, and your monthly invoice goes up by ${0}. Press Enter again to apply, or Escape to cancel.";
            _english["lan_apply_refund"] = "Apply changes. Your monthly invoice goes down by ${0}. Press Enter again to apply, or Escape to cancel.";
            _english["lan_apply_free"] = "Apply changes. Nothing is charged. Press Enter again to apply, or Escape to cancel.";
            _english["lan_payment_confirm"] = "Restore Payment. You pay ${0} now to turn the network back on. Press Enter again to pay, or Escape to cancel.";
            _english["lan_applying"] = "Applying changes.";
            _english["lan_paying"] = "Paying.";
            _english["lan_cancelled"] = "Cancelled.";
            _english["lan_discarded"] = "Changes discarded. {0}";
            _english["lan_connecting"] = "Connecting.";
            _english["lan_company_listing"] = "Company Admin. Loading your companies.";
            _english["lan_company_title"] = "Company Admin. {0}.";
            _english["lan_company_loading"] = "Loading {0}.";
            _english["lan_company_ready"] = "{0}, {1} devices.";
            _english["lan_restore"] = "Admin restore";
            _english["lan_switch"] = "{0}, switch, {1}";

            // ===== SYSTEM TRAY =====
            _english["tray_entered"] = "System tray. Left and Right to navigate, Enter to activate, Escape to exit.";
            _english["tray_exited"] = "System tray closed";
            _english["tray_empty"] = "System tray not available";
            _english["tray_item"] = "{0}, {1} of {2}";
            _english["tray_item_status"] = "{0}, {1}, {2} of {3}";
            _english["tray_name_menu"] = "Main menu";
            _english["tray_name_network"] = "Network";
            _english["tray_name_ram"] = "RAM";
            _english["tray_name_cpu"] = "CPU";
            _english["tray_name_music"] = "Music player";
            _english["tray_name_clipboard"] = "Clipboard";
            _english["tray_name_clock"] = "Clock";
            _english["tray_net_wifi"] = "WiFi connected";
            _english["tray_net_ethernet"] = "Ethernet connected";
            _english["tray_net_searching"] = "Searching";
            _english["tray_net_disabled"] = "Disabled";
            _english["tray_ram_status"] = "Used: {0}, Free: {1}";
            _english["tray_cpu_status"] = "Usage: {0}";
            _english["tray_wifi_networks_found"] = "{0} networks found. Up and Down to navigate, Enter to connect, Escape to close.";
            _english["tray_wifi_network"] = "{0}, signal {1}, {2} of {3}";
            _english["tray_wifi_closed"] = "Network panel closed";
            _english["tray_wifi_connected"] = "WiFi connected";
            _english["tray_wifi_no_selection"] = "No network selected";
            _english["tray_ethernet_connected"] = "Ethernet connected";
            _english["tray_ethernet_failed"] = "Ethernet failed: {0}";
            _english["tray_wifi_password"] = "Connect to {0}. Type password and press Enter.";

            // ===== CONTEXT MENU =====
            _english["context_menu_opened"] = "Context menu, {0} options";
            _english["context_menu_option"] = "{0}, {1} of {2}";
            _english["context_menu_closed"] = "Menu closed";
            _english["context_menu_no_target"] = "No item selected";
            _english["context_menu_activated"] = "{0}";

            // ===== SERVER RULES =====
            _english["server_rules_opened"] = "Server rules dialog. {0}. Press Enter to agree, Escape to cancel.";
            _english["server_rules_no_text"] = "No text";
            _english["server_rules_fallback"] = "Server rules dialog. Press Enter to agree, Escape to cancel.";

            // ===== MISSIONS =====
            _english["mission_details"] = "Mission: {0}. {1}. Reward: {2}. Enter to accept, Escape to cancel.";
            _english["mission_accepted"] = "Mission accepted. Check your email for the contract.";
            _english["mission_cancelled"] = "Mission cancelled";
        }

        #endregion
    }
}
