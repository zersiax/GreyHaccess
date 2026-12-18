using System.Collections.Generic;
using System.Text.RegularExpressions;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

namespace GreyHaccess
{
    /// <summary>
    /// Speaks the Admin Monitor's trace warnings and countdown. Sighted players keep the window in view
    /// while they work in a terminal, so these messages don't depend on keyboard focus.
    /// </summary>
    internal static class MonitorHandler
    {
        private sealed class Trace
        {
            internal AdminMonitor Monitor;
            internal string Id, Address;
            internal float End;
            internal int NextMark;
            internal int Left => Mathf.Max(0, Mathf.CeilToInt(End - Time.realtimeSinceStartup));
        }

        // Seconds left at which the countdown is spoken.
        private static readonly int[] Marks = { 600, 300, 180, 120, 60, 30, 10 };
        private static readonly Regex Marker = new Regex(@"^\[.\]\s*", RegexOptions.Compiled);
        private static readonly List<Trace> Traces = new List<Trace>();
        private static int _line;

        internal static void Register(HarmonyLib.Harmony harmony)
        {
            try
            {
                harmony.Patch(AccessTools.Method(typeof(AdminMonitor), nameof(AdminMonitor.StartCuentaAtras)),
                    postfix: new HarmonyMethod(typeof(MonitorHandler), nameof(Started)));
                harmony.Patch(AccessTools.Method(typeof(AdminMonitor), nameof(AdminMonitor.CancelCuentaAtras)),
                    postfix: new HarmonyMethod(typeof(MonitorHandler), nameof(Cancelled)));
            }
            catch (System.Exception ex) { MelonLogger.Error($"MonitorHandler.Register failed: {ex.Message}"); }
        }

        private static string Duration(int seconds)
        {
            int minutes = seconds / 60, rest = seconds % 60;
            string second = rest == 1 ? Loc.Get("time_second") : Loc.Get("time_seconds", rest);
            if (minutes == 0) return second;
            string minute = minutes == 1 ? Loc.Get("time_minute") : Loc.Get("time_minutes", minutes);
            return rest == 0 ? minute : Loc.Get("time_both", minute, second);
        }

        // Every open monitor gets each message. One announcement is enough.
        private static void Started(AdminMonitor __instance, string ipRemotePc, string remoteComputerID, int tiempoRestante)
        {
            Traces.RemoveAll(trace => trace.Monitor == null);
            if (Traces.Exists(trace => trace.Id == remoteComputerID)) return;
            var started = new Trace
            {
                Monitor = __instance,
                Id = remoteComputerID,
                Address = PanelControls.Clean(ipRemotePc),
                End = Time.realtimeSinceStartup + tiempoRestante
            };
            while (started.NextMark < Marks.Length && Marks[started.NextMark] >= tiempoRestante) started.NextMark++;
            Traces.Add(started);
            UIFocusHandler.AddNotice(Loc.Get("monitor_started", started.Address, Duration(tiempoRestante)), true);
        }

        private static void Cancelled(string remoteComputerID)
        {
            var trace = Traces.Find(item => item.Id == remoteComputerID);
            if (trace == null) return;
            Traces.Remove(trace);
            UIFocusHandler.AddNotice(Loc.Get("monitor_cancelled", trace.Address), false);
        }

        /// <summary>Called every frame. Speaks the time left at fixed points.</summary>
        internal static void Tick()
        {
            for (int i = Traces.Count - 1; i >= 0; i--)
            {
                var trace = Traces[i];
                // Closing the monitor ends its countdown for everyone.
                if (trace.Monitor == null)
                {
                    Traces.RemoveAt(i);
                    continue;
                }
                int left = trace.Left;
                if (left == 0)
                {
                    Traces.RemoveAt(i);
                    UIFocusHandler.AddNotice(Loc.Get("monitor_completed", trace.Address), true);
                    continue;
                }
                bool reached = false;
                while (trace.NextMark < Marks.Length && left <= Marks[trace.NextMark])
                {
                    trace.NextMark++;
                    reached = true;
                }
                // A late message would give a wrong time, so the last ones don't wait for other speech.
                if (reached) ScreenReader.Say(Describe(trace), left <= 30);
            }
        }

        private static string Describe(Trace trace) => Traces.Count > 1
            ? Loc.Get("monitor_left_from", trace.Address, Duration(trace.Left)) : Loc.Get("monitor_left", Duration(trace.Left));

        private static string DescribeAll() => Traces.Count == 0 ? Loc.Get("monitor_no_trace") :
            string.Join(" ", Traces.ConvertAll(Describe));

        /// <summary>Ctrl+F2 reads the time left without leaving the current window.</summary>
        internal static void ReadTime()
        {
            Traces.RemoveAll(trace => trace.Monitor == null);
            ScreenReader.Say(Traces.Count == 0 && Object.FindObjectOfType<AdminMonitor>() == null
                ? Loc.Get("monitor_closed") : DescribeAll());
        }

        internal static void Update(AdminMonitor window, bool opening, bool key)
        {
            string status = Loc.Get("monitor_status", WindowControls.Visible(window.adminLabel), DescribeAll());
            if (opening)
            {
                _line = -1;
                if (!key) ScreenReader.SayQueued(status);
            }
            if (!key) return;
            if (Input.GetKeyDown(KeyCode.F2))
            {
                ScreenReader.Say(status);
                return;
            }
            if (!WindowControls.Step && !Input.GetKeyDown(KeyCode.F5)) return;
            var lines = new List<string>();
            foreach (string line in (window.logAdmin.text ?? "").Split('\n'))
            {
                string text = Marker.Replace(PanelControls.Clean(line), "");
                if (text.Length > 0) lines.Add(text);
            }
            if (lines.Count == 0) ScreenReader.Say(status);
            else if (Input.GetKeyDown(KeyCode.F5)) ScreenReader.Say(string.Join(". ", lines));
            else
            {
                _line = WindowControls.Move(_line, lines.Count);
                ScreenReader.Say(Loc.Get("dialog_control", lines[_line], _line + 1, lines.Count));
            }
        }
    }
}
