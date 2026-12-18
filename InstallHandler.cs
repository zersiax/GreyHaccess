using System;
using HarmonyLib;
using MelonLoader;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GreyHaccess
{
    /// <summary>First computer setup. Never read credentials back from the form.</summary>
    public static class InstallHandler
    {
        private static WindowFirstLogin _window;
        private static Selectable[] _controls;
        private static GameObject _lastSelection;

        public static bool IsActive => _window != null && _window.isActiveAndEnabled;

        public static void Register(HarmonyLib.Harmony harmony)
        {
            try
            {
                harmony.Patch(AccessTools.Method(typeof(WindowFirstLogin), "Start"),
                    postfix: new HarmonyMethod(typeof(InstallHandler), nameof(Started)));
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"InstallHandler.Register failed: {ex.Message}");
            }
        }

        private static void Started(WindowFirstLogin __instance)
        {
            _window = __instance;
            _controls = new Selectable[] { _window.inputUser, _window.inputPcName,
                _window.inputPass, _window.inputConfirmPass, _window.nextButton };
            _lastSelection = EventSystem.current?.currentSelectedGameObject;
            ScreenReader.Say(Loc.Get("install_welcome"));
        }

        private static bool Available(Selectable item) =>
            item != null && item.isActiveAndEnabled && item.IsInteractable();

        public static void Update()
        {
            if (!IsActive || Main.ControlHeld || Main.AltHeld) return;
            var selected = EventSystem.current?.currentSelectedGameObject;
            int index = Array.FindIndex(_controls, item => item != null && item.gameObject == selected);
            bool tab = Input.GetKeyDown(KeyCode.Tab);
            if (tab)
            {
                int delta = Main.ShiftHeld ? -1 : 1;
                if (index < 0 && delta < 0) index = 0;
                for (int i = 0; i < _controls.Length; i++)
                {
                    index = (index + delta + _controls.Length) % _controls.Length;
                    var item = _controls[index];
                    if (!Available(item)) continue;
                    item.Select();
                    if (item is TMP_InputField input) input.ActivateInputField();
                    selected = item.gameObject;
                    break;
                }
            }

            if (index >= 0 && Available(_controls[index]))
            {
                if (Main.EnterPressed && _controls[index] == _window.nextButton)
                {
                    _window.OnClickNext();
                    return;
                }
                if (tab || selected != _lastSelection || Input.GetKeyDown(KeyCode.F2))
                    ScreenReader.Say(Loc.Get("dialog_control", Describe(index), index + 1, _controls.Length));
            }
            else if (Input.GetKeyDown(KeyCode.F2)) ScreenReader.Say(Loc.Get("install_welcome"));
            _lastSelection = selected;
        }

        // The password fields are protected by FormFieldHandler.Protected.
        private static string Describe(int index) =>
            _controls[index] is TMP_InputField field ? PanelControls.Field(field, Label(index)) : Label(index);

        private static string Label(int index)
        {
            switch (index)
            {
                case 0: return Loc.Get("install_username");
                case 1: return Loc.Get("install_pcname");
                case 2: return Loc.Get("install_password");
                case 3: return Loc.Get("install_confirm_password");
                default: return Loc.Get("install_next");
            }
        }
    }
}
