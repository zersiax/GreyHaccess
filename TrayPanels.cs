using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GreyHaccess
{
    // Use a review index instead of selecting Unity controls over the app beneath the tray.
    public static partial class SystemTrayHandler
    {
        private static ClipboardUI _clipboard;
        private static ClipboardItemUI _confirmCopy;
        private static RamWidget _activity;
        private static MusicPlayerUI _player;
        private static int _row, _transport;
        private static readonly MethodInfo HideClipboard = AccessTools.Method(typeof(ClipboardUI), "OnHideClipboard");

        internal static string HelpKey => _clipboard != null ? "help_clipboard" :
            _player != null ? "help_music" : _activity != null ? "help_activity" : "help_tray";

        private static void ClosePanel()
        {
            if (_clipboard != null && _clipboard.gameObject.activeSelf) HideClipboard.Invoke(_clipboard, null);
            if (_player != null && _player.panelMusicPlayer.activeInHierarchy) _player.OnShowPlayerMusic();
            if (_activity != null && _activity.panelRamDetail.activeSelf) _activity.OnShowDetails();
            _clipboard = null;
            _player = null;
            _activity = null;
            _confirmCopy = null;
            _row = _transport = 0;
        }

        private static bool UpdatePanel()
        {
            if (_clipboard == null && _activity == null && _player == null) return false;
            if (_clipboard != null && Util.OS.IsStreamingAnyMode())
            {
                ClosePanel();
                ScreenReader.Say(Loc.Get("clip_stream"));
                return true;
            }
            if ((_clipboard != null && !_clipboard.gameObject.activeInHierarchy) ||
                (_player != null && !_player.panelMusicPlayer.activeInHierarchy) ||
                (_activity != null && !_activity.panelRamDetail.activeInHierarchy))
            {
                ClosePanel();
                AnnounceTrayItem();
                return true;
            }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (_confirmCopy != null)
                {
                    _confirmCopy = null;
                    ScreenReader.Say(Loc.Get("dialog_cancelled"));
                }
                else if (_player != null && _player.parentTracks.activeInHierarchy)
                {
                    _player.OnShowPlayList();
                    Transport(true);
                }
                else
                {
                    ClosePanel();
                    AnnounceTrayItem();
                }
                return true;
            }
            if (!WindowControls.HasKey) return true;
            if (_clipboard != null) ReadClipboard(false);
            else if (_activity != null) ReadActivity(false);
            else if (_player.parentTracks.activeInHierarchy) Playlist(false);
            else Transport(false);
            return true;
        }

        private static void OpenClipboard(ClipboardUI panel)
        {
            if (panel == null) return;
            if (Util.OS.IsStreamingAnyMode())
            {
                ScreenReader.Say(Loc.Get("clip_stream"));
                return;
            }
            if (!panel.gameObject.activeInHierarchy) panel.OnShowClipboard();
            if (!panel.gameObject.activeInHierarchy) return;
            _clipboard = panel;
            _confirmCopy = null;
            _row = 0;
            ReadClipboard(true);
        }

        // ClipboardUI indexes its backing list by sibling number, even after
        // new copies. Close stale rows before the list changes underneath them.
        private static void BeforeClipboardChange(ClipboardUI __instance)
        {
            if (__instance == _clipboard) ClosePanel();
        }

        private static void ReadClipboard(bool opening)
        {
            var rows = _clipboard.GetComponentsInChildren<ClipboardItemUI>();
            if (rows.Length == 0 || !WindowControls.Available(rows[0].GetComponent<Button>()))
            {
                ScreenReader.Say(Loc.Get("clip_empty"));
                return;
            }
            _row = Mathf.Clamp(_row, 0, rows.Length - 1);
            if (!opening) _row = WindowControls.Move(_row, rows.Length);
            var row = rows[_row];
            var button = row.GetComponent<Button>();
            if (!WindowControls.Available(button)) return;
            if (!opening && Main.EnterPressed)
            {
                if (_confirmCopy != row)
                {
                    _confirmCopy = row;
                    ScreenReader.Say(Loc.Get("clip_confirm", _row + 1));
                    return;
                }
                _confirmCopy = null;
                button.onClick.Invoke();
                ScreenReader.Say(Loc.Get("clip_selected", _row + 1));
                return;
            }
            _confirmCopy = null;
            if (!opening && Input.GetKeyDown(KeyCode.F2))
            {
                // Use the short rendered preview only. Never fetch the full value
                // or read the Windows clipboard, and keep previews out of F12 logs.
                string preview = WindowControls.Visible(row.GetComponentInChildren<TMP_Text>());
                ScreenReader.SayPlain(preview.Length > 0 ? preview : Loc.Get("panel_blank"), logText:false);
                return;
            }
            string text = Loc.Get(row.check.gameObject.activeInHierarchy ? "clip_checked" : "clip_index", _row + 1, rows.Length);
            ScreenReader.Say(opening ? Loc.Get("clip_intro", text) : text);
        }

        private static void OpenActivity(RamWidget widget)
        {
            if (widget == null) return;
            if (!widget.panelRamDetail.activeSelf) widget.OnShowDetails();
            _activity = widget;
            _row = 0;
            ReadActivity(true);
        }

        private static void ReadActivity(bool opening)
        {
            var rows = new List<string>();
            foreach (var item in _activity.procesosWidget)
            {
                if (item == null || !item.activeInHierarchy) continue;
                var text = item.GetComponentsInChildren<TMP_Text>();
                if (text.Length >= 2) rows.Add(Loc.Get("activity_row", WindowControls.Visible(text[0]), WindowControls.Visible(text[1])));
            }
            string summary = Loc.Get("tray_ram_status", WindowControls.Visible(_activity.detailsUsedRam),
                WindowControls.Visible(_activity.detailsFreeRam));
            if (rows.Count == 0) { ScreenReader.Say(summary); return; }
            if (!opening && Input.GetKeyDown(KeyCode.F5))
            {
                ScreenReader.Say(summary + ". " + string.Join(". ", rows));
                return;
            }
            _row = Mathf.Clamp(_row, 0, rows.Count - 1);
            if (!opening) _row = WindowControls.Move(_row, rows.Count);
            var description = Loc.Get("dialog_control", rows[_row], _row + 1, rows.Count);
            ScreenReader.Say(opening ? summary + ". " + description : description);
        }

        private static void OpenPlayer()
        {
            _player = MusicPlayerUI.Singleton;
            if (_player == null) return;
            if (!_player.panelMusicPlayer.activeInHierarchy) _player.OnShowPlayerMusic();
            _row = _transport = 0;
            if (_player.parentTracks.activeInHierarchy) Playlist(true);
            else Transport(true);
        }

        private static void Transport(bool opening)
        {
            var root = _player.panelMusicPlayer.transform;
            var actions = new List<Button>();
            var labels = new List<string>();
            void Add(string method, string label)
            {
                var button = WindowControls.FindButton(root, method);
                if (!WindowControls.Available(button)) return;
                actions.Add(button);
                labels.Add(Loc.Get(label));
            }
            Add("OnResumeMusic", "music_play");
            Add("OnPauseMusic", "music_pause");
            Add("OnNextTrack", "music_next");
            Add("OnShowPlayList", "music_list");
            string track = WindowControls.Visible(_player.trackLabel);
            if (actions.Count == 0) { ScreenReader.Say(Loc.Get("tray_name_music") + ". " + track); return; }
            _transport = Mathf.Clamp(_transport, 0, actions.Count - 1);
            if (!opening && WindowControls.Activate)
            {
                actions[_transport].onClick.Invoke();
                if (_player.parentTracks.activeInHierarchy)
                {
                    _row = 0;
                    Playlist(true);
                    return;
                }
                Transport(true);
                return;
            }
            if (!opening && Input.GetKeyDown(KeyCode.F5))
            {
                ScreenReader.Say(track + ". " + string.Join(". ", labels));
                return;
            }
            if (!opening) _transport = WindowControls.Move(_transport, actions.Count);
            ScreenReader.Say(track + ". " + Loc.Get("dialog_control", labels[_transport], _transport + 1, actions.Count));
        }

        private static string Track(MusicTrackButton item)
        {
            var toggle = item.GetComponentInChildren<Toggle>();
            string title = item.Track.ToString();
            if (title == WindowControls.Visible(_player.trackLabel)) title = Loc.Get("music_playing", title);
            return toggle == null ? title : Loc.Get(toggle.isOn ? "music_autoplay_on" : "music_autoplay_off", title);
        }

        private static void Playlist(bool opening)
        {
            var tracks = _player.parentTracks.GetComponentsInChildren<MusicTrackButton>();
            if (tracks.Length == 0) { ScreenReader.Say(Loc.Get("music_empty")); return; }
            _row = Mathf.Clamp(_row, 0, tracks.Length - 1);
            if (!opening) _row = WindowControls.Move(_row, tracks.Length);
            var track = tracks[_row];
            if (!opening && Input.GetKeyDown(KeyCode.F5))
            {
                var lines = new List<string>();
                foreach (var item in tracks) lines.Add(Track(item));
                ScreenReader.Say(string.Join(". ", lines));
                return;
            }
            if (!opening && Main.EnterPressed)
            {
                var play = WindowControls.FindButton(track.transform, "OnPlayTrack");
                if (WindowControls.Available(play)) play.onClick.Invoke();
            }
            if (!opening && Input.GetKeyDown(KeyCode.Space))
            {
                var toggle = track.GetComponentInChildren<Toggle>();
                if (WindowControls.Available(toggle)) toggle.isOn = !toggle.isOn;
            }
            string description = Loc.Get("dialog_control", Track(track), _row + 1, tracks.Length);
            ScreenReader.Say(opening ? Loc.Get("music_intro", description) : description);
        }
    }
}
