using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UI.Dialogs;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GreyHaccess
{
    /// <summary>Routes keys to the frontmost question, warning or floating file picker.</summary>
    internal static class DialogHandler
    {
        // A save dialog can open an overwrite question and remain alive underneath it.
        private static readonly List<uDialog> _dialogs = new List<uDialog>();
        private static uDialog _announced;
        // uDialog.Focus re-enables all TMP inputs, including the read-only name
        // in a Load dialog. SetMode's flag is the authoritative value.
        private static readonly FieldInfo SaveMode = AccessTools.Field(typeof(DialogoFinder), "saveFile");

        private static uDialog Current
        {
            get
            {
                while (_dialogs.Count > 0)
                {
                    var top = _dialogs[_dialogs.Count - 1];
                    if (top != null && top.isVisible && top.gameObject.activeInHierarchy) return top;
                    _dialogs.RemoveAt(_dialogs.Count - 1);
                }
                return null;
            }
        }

        internal static bool IsOpen => Current != null;
        internal static bool RecoveryOpen => IsOpen && RecoveryHandler.Supports(Current.GetComponentInChildren<Ventana>());
        internal static bool Contains(Transform item) => Current != null && item.IsChildOf(Current.transform);
        internal static bool BlankOpen => IsOpen && Current.GetComponent<InputMailTags>() != null;
        internal static DialogoFinder FileDialog => IsOpen ? Current.GetComponentInChildren<DialogoFinder>() : null;

        internal static bool Track(uDialog dialog)
        {
            var window = dialog.GetComponentInChildren<Ventana>();
            if (!RecoveryHandler.Supports(window) && !(window is ErrorWindow) && !(window is RebootUI) && !(window is ShutdownUI) &&
                !(window is DialogoFinder) && dialog.GetComponentInChildren<WarningMsg>() == null &&
                dialog.GetComponent<InputMailTags>() == null) return false;

            _dialogs.Remove(dialog);
            _dialogs.Add(dialog);
            _announced = null;
            return true;
        }

        internal static bool Forget(uDialog dialog)
        {
            if (!_dialogs.Remove(dialog)) return false;
            _announced = null;
            return true;
        }

        // A question's own Update and LateUpdate also poll Tab and Enter. Let the
        // handler perform one action even when the first key opens another dialog.
        internal static bool AllowNativeQuestionKeys(ErrorWindow __instance)
        {
            return !Main.OwnsInput;
        }

        internal static void Update()
        {
            var dialog = Current;
            if (dialog == null) return;
            bool opening = _announced != dialog;
            _announced = dialog;
            var window = dialog.GetComponentInChildren<Ventana>();
            if (RecoveryHandler.Supports(window))
            {
                RecoveryHandler.Update(window, opening);
                return;
            }
            if (window is RebootUI || window is ShutdownUI)
            {
                SettingsHandler.Power(window, opening);
                return;
            }
            var blank = dialog.GetComponent<InputMailTags>();
            if (blank != null)
            {
                MailHandler.UpdateBlank(blank, opening);
                return;
            }
            var question = window as ErrorWindow;
            var picker = window as DialogoFinder;
            var warning = dialog.GetComponentInChildren<WarningMsg>();
            if (opening || Input.GetKeyDown(KeyCode.F2))
            {
                if (question != null) ReadQuestion(question);
                else if (picker != null)
                {
                    string prompt = Loc.Get(IsSave(picker) ? "dialog_save" : "dialog_open", dialog.TitleText);
                    if (Available(picker.toggleImport)) prompt += " " + ImportStatus(picker);
                    ScreenReader.Say(prompt);
                    if (!opening) FileExplorerHandler.AnnounceCurrentState(picker, true);
                }
                else if (warning != null)
                    ScreenReader.Say(Loc.Get("warning_message", warning.message?.text ?? ""));
                // A key that created the dialog must never confirm it.
                if (opening) return;
            }

            if (question != null) UpdateQuestion(question);
            else if (picker != null) UpdatePicker(picker);
            else if (warning != null && (Main.EnterPressed || Input.GetKeyDown(KeyCode.Escape)))
                warning.OnClickOK();
        }

        private static void ReadQuestion(ErrorWindow window)
        {
            string message = window.message != null ? window.message.text : "";
            if (Available(window.okButton))
            {
                ScreenReader.Say(Loc.Get("warning_message", message));
                return;
            }
            var names = Controls(window).ConvertAll(control => Label(window, control));
            ScreenReader.Say(Loc.Get("dialog_question", message, string.Join(", ", names)));
        }

        private static List<Selectable> Controls(ErrorWindow window)
        {
            var controls = new List<Selectable>();
            if (window is ErrorWindowInput field) Add(controls, field.inputField);
            if (window is ErrorWindowInputCreds form)
            {
                Add(controls, form.inputFieldUser);
                Add(controls, form.inputFieldPassword);
                Add(controls, form.inputFieldPrice);
            }
            Add(controls, window.yesButton);
            Add(controls, window.noButton);
            Add(controls, window.cancelButton);
            return controls;
        }

        private static bool Available(Selectable control) =>
            control != null && control.isActiveAndEnabled && control.IsInteractable();

        private static void Add(List<Selectable> controls, Selectable control)
        {
            if (Available(control)) controls.Add(control);
        }

        private static string Label(ErrorWindow window, Selectable control)
        {
            // Use labels only. Reading the children of an input can expose a password.
            if (window is ErrorWindowInputCreds form)
            {
                if (control == form.inputFieldUser) return Loc.Get("install_username");
                if (control == form.inputFieldPassword) return Loc.Get("install_password");
                if (control == form.inputFieldPrice) return Loc.Get("dialog_price");
            }
            if (window is ErrorWindowInput field && control == field.inputField)
                return field.placeHolder != null ? field.placeHolder.text : Loc.Get("install_unknown_field");

            string label = control.GetComponentInChildren<TMP_Text>()?.text;
            return string.IsNullOrWhiteSpace(label) ? control.name : label;
        }

        private static void UpdateQuestion(ErrorWindow window)
        {
            if (Main.ControlHeld || Main.AltHeld) return;
            bool escape = Input.GetKeyDown(KeyCode.Escape);
            if (Available(window.okButton))
            {
                if (escape || Main.EnterPressed) window.CloseTaskBar();
                return;
            }
            if (escape)
            {
                // In a three-way save prompt, No discards changes. Always prefer Cancel.
                if (Available(window.cancelButton)) window.OnClickCancel();
                else if (Available(window.noButton)) window.OnClickNo();
                return;
            }
            bool tab = Input.GetKeyDown(KeyCode.Tab);
            bool previous = tab ? Main.ShiftHeld : !Main.EditingText && Input.GetKeyDown(KeyCode.LeftArrow);
            bool next = tab || (!Main.EditingText && Input.GetKeyDown(KeyCode.RightArrow));
            if (!previous && !next && !Main.EnterPressed) return;

            var controls = Controls(window);
            if (controls.Count == 0) return;
            var selected = EventSystem.current?.currentSelectedGameObject;
            int index = controls.FindIndex(control => control.gameObject == selected);
            if (next || previous)
            {
                if (index < 0) index = previous ? controls.Count - 1 : 0;
                else index = (index + (previous ? -1 : 1) + controls.Count) % controls.Count;
                var control = controls[index];
                control.Select();
                string name = Label(window, control);
                if (control is TMP_InputField input)
                {
                    input.ActivateInputField();
                    name = PanelControls.Field(input, name);
                }
                ScreenReader.Say(Loc.Get("dialog_control", name, index + 1, controls.Count));
            }
            else if (index < 0) ReadQuestion(window);
            else if (controls[index] == window.yesButton) window.OnClickYes();
            else if (controls[index] == window.noButton) window.OnClickNo();
            else if (controls[index] == window.cancelButton) window.OnClickCancel();
        }

        private static bool IsSave(DialogoFinder picker) => SaveMode?.GetValue(picker) is true;

        internal static bool CanName(DialogoFinder picker) => IsSave(picker) && Available(picker.nombreArchivo);

        private static string ImportStatus(DialogoFinder picker) =>
            Loc.Get(picker.toggleImport.isOn ? "dialog_import_on" : "dialog_import_off");

        private static bool CanConfirm(DialogoFinder picker)
        {
            if (picker.GetCurrentFolder() == null || !Available(picker.openBtn)) return false;
            if (IsSave(picker)) return CanName(picker) && !string.IsNullOrWhiteSpace(picker.nombreArchivo.text);
            var icon = picker.GetIconSelected();
            return icon != null && Available(icon.GetComponent<Button>()) &&
                icon.GetFichero() is FileSystem.Archivo && picker.GetObjetosActuales().Contains(icon.gameObject);
        }

        private static void UpdatePicker(DialogoFinder picker)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                picker.OnCancelBtn();
                ScreenReader.Say(Loc.Get("dialog_cancelled"));
            }
            else if (Main.ShiftHeld && Input.GetKeyDown(KeyCode.F10) && Available(picker.toggleImport))
            {
                picker.toggleImport.isOn = !picker.toggleImport.isOn;
                ScreenReader.Say(ImportStatus(picker));
            }
            else if (!Main.ShiftHeld && Input.GetKeyDown(KeyCode.F10) && CanName(picker))
            {
                if (EventSystem.current.currentSelectedGameObject == picker.nombreArchivo.gameObject)
                {
                    EventSystem.current.SetSelectedGameObject(null);
                    ScreenReader.Say(Loc.Get("dialog_file_list"));
                }
                else
                {
                    picker.nombreArchivo.Select();
                    picker.nombreArchivo.ActivateInputField();
                    ScreenReader.Say(PanelControls.Field(picker.nombreArchivo, Loc.Get("dialog_file_name")));
                }
            }
            else if (Main.ControlHeld && Main.ShiftHeld && Input.GetKeyDown(KeyCode.N) && !Main.EditingText)
            {
                // The toolbar is a sibling of the file grid in the game prefab.
                foreach (var button in Current.GetComponentsInChildren<Button>())
                {
                    if (Available(button) && button.onClick.GetPersistentEventCount() > 0 &&
                        button.onClick.GetPersistentTarget(0) == picker &&
                        button.onClick.GetPersistentMethodName(0) == nameof(DialogoFinder.OnCreateFolder))
                    {
                        button.onClick.Invoke();
                        ScreenReader.Say(Loc.Get("dialog_new_folder"));
                        return;
                    }
                }
                ScreenReader.Say(Loc.Get("dialog_no_folder"));
            }
            else if (Main.ControlHeld && Main.EnterPressed)
            {
                if (CanConfirm(picker))
                    picker.OnOpenBtn();
                else
                    ScreenReader.Say(Loc.Get("dialog_unavailable"));
            }
            else if (!Input.GetKeyDown(KeyCode.F2)) FileExplorerHandler.Update();
        }
    }
}
