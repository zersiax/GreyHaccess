using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GreyHaccess
{
    internal static class DetailsHandler
    {
        private static int _account, _previousCount;
        private static string _hardware;

        internal static void Accounts(AccountsInfoPanel panel, bool opening, bool key)
        {
            if (opening) _account = -1;
            var rows = panel.parentAccounts.GetComponentsInChildren<ItemAccountUI>();
            if (!key && !opening && rows.Length == _previousCount) return;
            _previousCount = rows.Length;
            if (rows.Length == 0)
            {
                _account = -1;
                ScreenReader.Say(Loc.Get("accounts_none"));
                return;
            }
            if (_account >= rows.Length) _account = -1;
            if (key) _account = WindowControls.Move(_account, rows.Length);
            if (_account < 0) _account = 0;
            if (key && Input.GetKeyDown(KeyCode.F5))
            {
                var lines = new List<string>();
                foreach (var row in rows) lines.Add(Account(row));
                ScreenReader.Say(string.Join(". ", lines));
            }
            else ScreenReader.Say(Loc.Get("dialog_control", Account(rows[_account]), _account + 1, rows.Length));
        }

        // Passwords in this view are plain TMP labels. Use only the account
        // label and icon. A general text walk would expose the password too.
        private static string Account(ItemAccountUI item)
        {
            var sprite = item.typeAccountImg?.sprite;
            string type;
            switch (sprite != null ? sprite.name : "")
            {
                case "email_alter": type = "account_mail"; break;
                case "bank": type = "account_bank"; break;
                case "_wallet": type = "account_wallet"; break;
                case "coin": type = "account_coin"; break;
                case "ctf": type = "account_ctf"; break;
                default: type = "account_generic"; break;
            }
            bool hidden = Util.OS.IsStreamingAnyMode();
            if (item.panelsCensor != null)
                foreach (var panel in item.panelsCensor) hidden |= panel != null && panel.activeInHierarchy;
            return Loc.Get("account_item", Loc.Get(type), hidden ? Loc.Get("hidden_value") : WindowControls.Visible(item.account));
        }

        private static string UserInfo(UsersPanelUI panel)
        {
            if (!panel.panelUserInfo.activeInHierarchy) return Loc.Get("users_choose");
            var lines = new List<string> { WindowControls.Visible(panel.userNameType) };
            if (panel.reputationPanel.activeInHierarchy)
                lines.Add(Loc.Get("users_level", WindowControls.Visible(panel.level), WindowControls.Visible(panel.exp)));
            if (panel.karmaPanel.activeInHierarchy)
                lines.Add(Loc.Get("users_karma", WindowControls.Visible(panel.karma)));
            return string.Join(". ", lines);
        }

        internal static void Users(UsersPanelUI panel, bool opening, bool key)
        {
            var users = panel.contentListUsers.GetComponentsInChildren<UserInfoUI>();
            if (!key && !opening && users.Length == _previousCount) return;
            _previousCount = users.Length;
            var buttons = new List<Selectable>();
            foreach (var user in users) WindowControls.Add(buttons, user.GetComponent<Button>());
            if (buttons.Count == 0)
            {
                ScreenReader.Say(Loc.Get("users_none"));
                return;
            }
            if (!key)
            {
                ScreenReader.SayQueued(Loc.Get("users_intro", buttons.Count, UserInfo(panel)));
                return;
            }
            int index = WindowControls.Selection(buttons);
            if (WindowControls.Step || Input.GetKeyDown(KeyCode.Tab))
            {
                index = WindowControls.Move(index, buttons.Count);
                WindowControls.Select(buttons[index]);
            }
            else if (WindowControls.Activate && index >= 0 && !opening)
            {
                ((Button)buttons[index]).onClick.Invoke();
                ScreenReader.Say(UserInfo(panel));
                return;
            }
            else if (Input.GetKeyDown(KeyCode.F5))
            {
                ScreenReader.Say(Main.ShiftHeld ? string.Join(". ", buttons.ConvertAll(WindowControls.Label)) : UserInfo(panel));
                return;
            }
            else if (!WindowControls.Read) return;
            ScreenReader.Say(index == -1 ? UserInfo(panel) :
                Loc.Get("dialog_control", WindowControls.Label(buttons[index]), index + 1, buttons.Count));
        }

        private static string Value(TMP_Text text) => WindowControls.Visible(text);

        private static string HardwareInfo(HardwareVisor window)
        {
            if (window is HardwareVisorCPU cpu)
                return Loc.Get("visor_cpu", Value(cpu.cpusLabel), Value(cpu.nombre), Value(cpu.speed), Value(cpu.cores),
                    Value(cpu.socket), Value(cpu.porcentSalud));
            if (window is HardwareVisorRAM ram)
                return Loc.Get("visor_ram", Value(ram.ramsLabel), Value(ram.nombre), Value(ram.size), Value(ram.model), Value(ram.porcentSalud));
            if (window is HardwareVisorGPU gpu)
                return Value(gpu.porcentSalud).Length == 0 ? Value(gpu.nombre) :
                    Loc.Get("visor_gpu", Value(gpu.nombre), Value(gpu.hashrate), Value(gpu.porcentSalud));
            if (window is HardwareVisorPSU psu)
                return Loc.Get("visor_psu", Value(psu.nombre), Value(psu.power), Value(psu.porcentAvailPower), Value(psu.porcentSalud));
            if (window is HardwareVisorMotherBoard board)
                return Loc.Get("visor_board", Value(board.nombre), Value(board.cpus), Value(board.cpuSocket), Value(board.rams),
                    Value(board.ramSocket), Value(board.maxRamSocket), Value(board.numPcis), Value(board.porcentSalud));
            if (window is HardwareVisorHdd drive)
                return Loc.Get("visor_disk", Value(drive.nombre), Value(drive.freeSpace), Value(drive.userSpace), Value(drive.totalSpace),
                    Value(drive.speed), Value(drive.actualSpeed), Value(drive.porcentPerformance), Value(drive.porcentSalud));
            if (window is NetworkCardVisor card)
                return Loc.Get("visor_card", Value(card.cardsLabel), Value(card.nombre), Value(card.typeCard), Value(card.porcentSalud)) +
                    (card.objLabelMonitor.activeInHierarchy ? Loc.Get("visor_monitor", Value(card.monitorSupport)) : "");
            return "";
        }

        internal static void Hardware(HardwareVisor window, bool opening, bool key)
        {
            int direction = WindowControls.Horizontal;
            if (key && direction != 0)
            {
                Button button = null;
                if (window is HardwareVisorCPU cpu) button = direction < 0 ? cpu.prevButton : cpu.nextButton;
                if (window is HardwareVisorRAM ram) button = direction < 0 ? ram.prevButton : ram.nextButton;
                if (window is NetworkCardVisor card) button = direction < 0 ? card.prevButton : card.nextButton;
                if (WindowControls.Available(button)) button.onClick.Invoke();
            }
            var value = HardwareInfo(window);
            if (!opening && !key && value == _hardware) return;
            _hardware = value;
            if (key) ScreenReader.Say(value);
            else ScreenReader.SayQueued(value);
        }
    }
}
