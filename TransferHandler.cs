using System.Collections.Generic;
using ProgressBar;
using UnityEngine;
using UnityEngine.UI;

namespace GreyHaccess
{
    /// <summary>Report copy and download progress without speaking each percentage change.</summary>
    internal static class TransferHandler
    {
        private enum Phase { Active, Ready, Failed }
        private static Phase _phase;
        private static Downloads _transfer;

        private static string Status(Downloads transfer, Phase phase)
        {
            string label = Loc.Get(transfer is CopyWindow ? "transfer_copy" : "transfer_download");
            string message = Loc.Get("transfer_summary", label, WindowControls.Visible(transfer.fileName),
                WindowControls.Visible(transfer.downloadTo));
            if (phase != Phase.Active)
                return message + " " + Loc.Get(phase == Phase.Ready ? "transfer_done" : "transfer_failed");
            var progress = transfer.GetComponentInChildren<ProgressBarBehaviour>();
            string value = progress != null ? progress.GetComponentInChildren<Text>()?.text : null;
            return (message + " " + value + " " + WindowControls.Visible(transfer.estimatedTime) +
                " " + WindowControls.Visible(transfer.transfer_rate)).Trim();
        }

        internal static void Update(Downloads transfer, bool opening, bool key)
        {
            // Use the visible outcome. The simulation may decide an error in
            // advance while the progress bar is still moving.
            Phase phase = WindowControls.Available(transfer.btnOpen) ? Phase.Ready :
                transfer.estimatedTime?.text == "???" ? Phase.Failed : Phase.Active;
            if (opening || _transfer != transfer || _phase != phase)
            {
                _transfer = transfer;
                _phase = phase;
                ScreenReader.SayPlain(Status(transfer, phase) + " " + Loc.Get("transfer_hint"), opening || key);
                return;
            }
            if (!key) return;
            var choices = new List<Selectable>(2);
            WindowControls.Add(choices, transfer.btnOpen);
            WindowControls.Add(choices, transfer.btnCancel);
            int index = WindowControls.Selection(choices);
            if (WindowControls.Step || Input.GetKeyDown(KeyCode.Tab))
            {
                index = WindowControls.Move(index, choices.Count);
                if (index >= 0) WindowControls.Select(choices[index]);
            }
            else if (index >= 0 && WindowControls.Activate)
            {
                ((Button)choices[index]).onClick.Invoke();
                return;
            }
            else if (!WindowControls.Read && !WindowControls.Activate) return;

            string info = WindowControls.Read || index < 0 ? Status(transfer, phase) : "";
            if (index >= 0)
            {
                string name = Loc.Get(choices[index] == transfer.btnOpen ? "transfer_open" :
                    phase == Phase.Active ? "transfer_cancel" : "transfer_close");
                info += " " + Loc.Get("dialog_control", name, index + 1, choices.Count);
            }
            else info += " " + Loc.Get("transfer_hint");
            ScreenReader.SayPlain(info.Trim());
        }
    }
}
