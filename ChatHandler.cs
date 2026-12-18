using System;
using System.Collections.Generic;
using System.Reflection;
using ChatPoolSystem;
using HarmonyLib;
using MelonLoader;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GreyHaccess
{
    internal static class ChatHandler
    {
        private static readonly FieldInfo ChannelField = AccessTools.Field(typeof(ChatGuild), "currentChannel");
        private static ChatListAdapter _channel;
        private static int _position = -1;
        private static bool _guild, _live;

        internal static void Register(HarmonyLib.Harmony harmony)
        {
            try
            {
                harmony.Patch(AccessTools.Method(typeof(ChatListAdapter), nameof(ChatListAdapter.InsertItemsAtEnd)),
                    postfix: new HarmonyMethod(typeof(ChatHandler), nameof(Inserted)));
            }
            catch (Exception ex) { MelonLogger.Error($"ChatHandler.Register failed: {ex.Message}"); }
        }

        internal static void Reset()
        {
            _guild = false;
            _channel = null;
            _position = -1;
        }

        private static ChatListAdapter Channel(ChatGuild chat, out string name)
        {
            var active = ChannelField?.GetValue(chat) as ChatGuild.NetworkChannelInfo;
            name = PanelControls.Clean(active?.channelName);
            var panel = active?.GetPanelChat();
            if (panel == null || !PanelControls.Visible(panel.transform, chat.transform)) return null;
            return panel.GetComponentInChildren<ChatListAdapter>();
        }

        private static Transform Overlay(ChatGuild chat)
        {
            if (chat.panelBlacklist.gameObject.activeInHierarchy) return chat.panelBlacklist;
            if (chat.panelNickName.gameObject.activeInHierarchy) return chat.panelNickName;
            return null;
        }

        private static string Line(ChatListItemModel row)
        {
            string sender = PanelControls.Clean(row.nickname);
            string body = PanelControls.Clean(row.message);
            return sender.Length == 0 ? body : Loc.Get("chat_line", sender, body);
        }

        // Only observe rows admitted and formatted by the game's block filter.
        // Never read a network event or enumerate hidden channel histories.
        private static void Inserted(ChatListAdapter __instance)
        {
            if (!_live || _guild || Main.OverlayActive || DesktopHandler.SwitcherOpen ||
                !(DesktopHandler.FocusedWindow() is ChatGuild chat) || Overlay(chat) != null ||
                Channel(chat, out _) != __instance || __instance.Data == null || __instance.Data.Count == 0) return;
            ScreenReader.SayQueued(Line(__instance.Data[__instance.Data.Count - 1]));
        }

        private static string Label(ChatGuild chat, Selectable item)
        {
            if (item == chat.inputField) return Loc.Get("chat_message");
            if (item == chat.inputNickName) return Loc.Get("chat_nickname");
            if (item == chat.buttonNickName) return Loc.Get("chat_register");
            if (item == chat.inputBlockUser) return Loc.Get("chat_block");
            if (item == chat.toggleShowMessages) return Loc.Get("chat_show_blocked");
            if (chat.guildPanel != null)
            {
                if (item == chat.guildPanel.inputGuildName) return Loc.Get("chat_guild_name");
                if (item == chat.guildPanel.bankDonationAmount) return Loc.Get("chat_donation");
                if (item == chat.guildPanel.linkInput) return Loc.Get("chat_invite");
            }
            var tab = item.GetComponentInParent<TabChat>();
            if (tab == null) return null;
            string name = WindowControls.Visible(tab.GetComponentInChildren<TMP_Text>());
            if (item == tab.closeTab) return Loc.Get("chat_close_tab", name);
            return Loc.Get(tab.pendingMsgImg.gameObject.activeInHierarchy ? "chat_unread" : "chat_tab", name);
        }

        private static void Review(ChatGuild chat, bool recent = false, bool latest = false)
        {
            var adapter = Channel(chat, out string name);
            int count = adapter != null && adapter.Data != null ? adapter.Data.Count : 0;
            if (_channel != adapter)
            {
                _channel = adapter;
                _position = -1;
            }
            if (count == 0)
            {
                _position = -1;
                ScreenReader.Say(Loc.Get(adapter == null ? "chat_no_channel" : "chat_empty", name));
                return;
            }
            if (recent)
            {
                var lines = new List<string> { name };
                for (int i = Mathf.Max(0, count - 5); i < count; ++i) lines.Add(Line(adapter.Data[i]));
                ScreenReader.Say(string.Join(". ", lines));
                return;
            }
            if (latest || _position >= count) _position = -1;
            if (WindowControls.Step) _position = WindowControls.Move(_position, count);
            if (_position < 0) _position = count - 1;
            ScreenReader.Say(Loc.Get("chat_review", name, Line(adapter.Data[_position]), _position + 1, count));
        }

        private static void LeaveControl()
        {
            PanelControls.Reset();
            EventSystem.current?.SetSelectedGameObject(null);
        }

        internal static void Update(ChatGuild chat, bool opening, bool key)
        {
            if (!opening && !key) return;
            var panel = Overlay(chat);
            var events = EventSystem.current;
            var selected = events?.currentSelectedGameObject;
            if (panel != null)
            {
                _guild = false;
                if (panel == chat.panelBlacklist && Input.GetKeyDown(KeyCode.Escape) &&
                    (selected == null || selected.GetComponent<TMP_InputField>() == null))
                {
                    chat.OnCloseBlackList();
                    LeaveControl();
                    Review(chat);
                    return;
                }
                PanelControls.Update(panel, opening, key, item => Label(chat, item),
                    intro: Loc.Get(panel == chat.panelNickName ? "chat_register_intro" : "chat_config_intro"));
                return;
            }
            if (Input.GetKeyDown(KeyCode.F10) && Main.ShiftHeld)
            {
                _live = !_live;
                ScreenReader.Say(Loc.Get(_live ? "chat_live_on" : "chat_live_off"));
                return;
            }
            var root = PanelControls.Content(chat);
            var guild = chat.panelGuild;
            if (!guild.activeInHierarchy) _guild = false;
            if (Input.GetKeyDown(KeyCode.F6))
            {
                LeaveControl();
                if (!_guild && !guild.activeInHierarchy)
                {
                    var show = WindowControls.FindButton(root, "OnShowGuild");
                    if (WindowControls.Available(show)) show.onClick.Invoke();
                }
                _guild = !_guild && guild.activeInHierarchy;
                if (_guild) ScreenReader.Say(Loc.Get("chat_guild_intro"));
                else Review(chat);
                return;
            }
            if (_guild)
            {
                PanelControls.Update(guild.transform, opening, key, item => Label(chat, item));
                return;
            }
            if (Input.GetKeyDown(KeyCode.F10))
            {
                if (selected == chat.inputField.gameObject)
                {
                    LeaveControl();
                    Review(chat, latest:true);
                }
                else if (chat.disableInput.gameObject.activeInHierarchy || !WindowControls.Available(chat.inputField))
                    ScreenReader.Say(Loc.Get("chat_no_channel"));
                else
                {
                    WindowControls.Select(chat.inputField);
                    ScreenReader.Say(PanelControls.Describe(chat.inputField, item => Label(chat, item)));
                }
                return;
            }
            bool editing = selected != null && selected.GetComponent<TMP_InputField>() != null;
            if (!editing && WindowControls.Step)
            {
                LeaveControl();
                Review(chat);
                return;
            }
            if (Input.GetKeyDown(KeyCode.F5) && !Main.ShiftHeld) { Review(chat, recent:true); return; }
            if (Input.GetKeyDown(KeyCode.F2) && selected == null) { Review(chat); return; }
            if (WindowControls.Activate && selected != null && !opening)
            {
                var user = selected.GetComponent<UserChatList>();
                if (user != null && user.GetUserChat() != null && PanelControls.Visible(user, root) &&
                    WindowControls.Available(user.GetComponent<Button>()))
                {
                    user.OnPointerClick(new PointerEventData(events) { button = PointerEventData.InputButton.Left });
                    return;
                }
            }
            bool Include(Transform t) => !t.IsChildOf(guild.transform) &&
                !(chat.disableInput.gameObject.activeInHierarchy && t.IsChildOf(chat.inputField.transform.parent));
            PanelControls.Update(root, opening, key, item => Label(chat, item), Include, Loc.Get("chat_intro"));
        }
    }
}
