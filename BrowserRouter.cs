using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GreyHaccess
{
    /// <summary>The router's port forwarding and firewall pages, where every rule is a row of fields.</summary>
    public static partial class BrowserHandler
    {
        private static readonly FieldInfo PortRows = AccessTools.Field(typeof(RouterConfigUI), "itemsRouter");
        private static readonly FieldInfo FirewallRows = AccessTools.Field(typeof(HwFirewallConfigUI), "itemsRouter");

        // The rule read last, and a new rule that still has to receive the cursor.
        private static Component _rule, _addedRule;
        private static int _ruleIndex = -1, _addedFrame;
        private static string _rulePage;
        private static bool _routerLoading;

        private static bool IsRouter(int panel) => panel == 8 || panel == 13;

        private static void RegisterRouter(HarmonyLib.Harmony harmony)
        {
            HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(BrowserHandler), name);
            foreach (var page in new[] { typeof(RouterConfigUI), typeof(HwFirewallConfigUI) })
            {
                harmony.Patch(AccessTools.Method(page, "Update"), prefix: Hook(nameof(AllowNativeRuleTab)));
                harmony.Patch(AccessTools.Method(page, "Configure"), postfix: Hook(nameof(RulesLoaded)));
                harmony.Patch(AccessTools.Method(page, "AddEntry"), postfix: Hook(nameof(RuleAdded)));
            }
            harmony.Patch(AccessTools.Method(typeof(HtmlBrowser), nameof(HtmlBrowser.ResumeRouterConfig)),
                prefix: Hook(nameof(BeforeRouter)), finalizer: Hook(nameof(AfterRouter)));
        }

        // Both pages use Update only to put the cursor in the last rule on Tab. This handler
        // moves and announces focus on the same key press.
        private static bool AllowNativeRuleTab() => false;

        // The page opens before its rules arrive, so a count at that moment would be wrong.
        private static void BeforeRouter() => _routerLoading = true;
        private static void AfterRouter() => _routerLoading = false;

        private static List<Component> Rules()
        {
            var rules = new List<Component>();
            if (_browser == null || _browser.panelsBrowser.Count < 5 || _browser.panelsBrowser[4] == null) return rules;
            int panel = GetCurrentPanelIndex();
            Component page = panel == 8 ? _browser.panelsBrowser[4].GetComponentInChildren<RouterConfigUI>() :
                panel == 13 ? _browser.panelsBrowser[4].GetComponentInChildren<HwFirewallConfigUI>() : (Component)null;
            if (page == null || !((panel == 8 ? PortRows : FirewallRows)?.GetValue(page) is IEnumerable rows)) return rules;
            foreach (Component row in rows)
                if (row != null) rules.Add(row);
            return rules;
        }

        private static Component RuleOf(Component item)
        {
            var port = item.GetComponentInParent<ItemPortForward>();
            return port != null ? port : (Component)item.GetComponentInParent<ItemHwFirewall>();
        }

        // The game enables every text field when its window gets focus, but a protected rule still can't be saved.
        private static bool LockedRule(Component rule) => rule is ItemPortForward port && port.protectedIcon.activeSelf;

        private static Toggle RuleSelection(Component rule) =>
            rule is ItemHwFirewall firewall ? firewall.selection : rule.GetComponentInChildren<Toggle>();

        // The controls in a rule have no text of their own. Null means the control is not in a rule.
        private static string RuleLabel(Selectable item)
        {
            string key;
            var rule = RuleOf(item);
            if (rule is ItemPortForward port)
                key = item == port.externalPort ? "router_external" : item == port.internalPort ? "router_internal" :
                    item == port.lanIpAddress ? "router_lan" : item == port.saveButton ? "router_save" : "router_select";
            else if (rule is ItemHwFirewall firewall)
                key = item == firewall.dropdownAction ? "router_action" : item == firewall.port ? "router_port" :
                    item == firewall.togglePort ? "router_any_port" : item == firewall.sourceAddress ? "router_source" :
                    item == firewall.toggleSource ? "router_any_source" : item == firewall.destAddress ? "router_dest" :
                    item == firewall.toggleDest ? "router_any_dest" : item == firewall.saveButton ? "router_save" : "router_select";
            else return null;
            return Loc.Get("router_field", Loc.Get(key), Rules().IndexOf(rule) + 1);
        }

        private static string RuleValue(TMP_InputField field)
        {
            if (FormFieldHandler.Protected(field)) return Loc.Get("hidden_value");
            string value = PanelControls.Clean(field.text);
            return value.Length > 0 ? value : Loc.Get("panel_blank");
        }

        private static string DescribeRule(Component rule)
        {
            string text;
            Button save;
            if (rule is ItemPortForward port)
            {
                text = Loc.Get("router_port_rule", RuleValue(port.externalPort), RuleValue(port.lanIpAddress), RuleValue(port.internalPort));
                if (LockedRule(port)) text = Loc.Get("router_is_protected", text);
                save = port.saveButton;
            }
            else
            {
                var firewall = (ItemHwFirewall)rule;
                var action = firewall.dropdownAction;
                string chosen = action.value >= 0 && action.value < action.options.Count ? action.options[action.value].text : "";
                text = Loc.Get("router_firewall_rule", PanelControls.Clean(chosen), RuleValue(firewall.port),
                    RuleValue(firewall.sourceAddress), RuleValue(firewall.destAddress));
                save = firewall.saveButton;
            }
            var selection = RuleSelection(rule);
            if (selection != null && selection.isOn) text = Loc.Get("router_is_selected", text);
            if (WindowControls.Available(save)) text = Loc.Get("router_is_unsaved", text);
            return text;
        }

        private static string CountRules(List<Component> rules)
        {
            string key = GetCurrentPanelIndex() == 8 ? "router_ports_" : "router_firewall_";
            return Loc.Get(key + (rules.Count == 0 ? "none" : rules.Count == 1 ? "one" : "count"), rules.Count);
        }

        private static string RulePosition(List<Component> rules) =>
            Loc.Get("dialog_control", DescribeRule(_rule), rules.IndexOf(_rule) + 1, rules.Count);

        private static string CurrentRulePage() => GetCurrentPanelIndex() + " " + _browser.barAddress?.text;

        private static void RulesLoaded(MonoBehaviour __instance)
        {
            try
            {
                if (!__instance.gameObject.activeInHierarchy || !(DesktopHandler.Owner(__instance) is HtmlBrowser web) ||
                    !UseFocusedBrowser(web) || GetCurrentPanelIndex() != (__instance is RouterConfigUI ? 8 : 13)) return;
                _rule = _addedRule = null;
                var rules = Rules();
                string text = CountRules(rules);
                // Saving or removing a rule rebuilds the list. Confirm the rule at the same position.
                if (_ruleIndex >= 0 && _ruleIndex < rules.Count && _rulePage == CurrentRulePage())
                {
                    _rule = rules[_ruleIndex];
                    text = Loc.Get("router_list", text, RulePosition(rules));
                }
                ScreenReader.SayQueued(text);
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Browser", $"RulesLoaded error: {ex.Message}");
            }
        }

        private static void RuleAdded(MonoBehaviour __instance)
        {
            if (!(DesktopHandler.Owner(__instance) is HtmlBrowser web) || !UseFocusedBrowser(web)) return;
            var rules = Rules();
            if (rules.Count == 0) return;
            // The Enter that added the rule would also submit a field that gets the cursor right now.
            _addedRule = rules[rules.Count - 1];
            _addedFrame = Time.frameCount;
        }

        private static void FocusRuleControl(List<Selectable> controls, int index, bool added = false)
        {
            PanelControls.Reset();
            _formElementIndex = index;
            WindowControls.Select(controls[index]);
            string text = DescribeForm(controls, index);
            // A tutorial step that reacts to the new rule is read first.
            if (added) ScreenReader.SayQueued(Loc.Get("router_added", text));
            else ScreenReader.Say(text);
        }

        private static void RememberRule(int index)
        {
            _ruleIndex = index;
            _rulePage = CurrentRulePage();
        }

        // Up and Down read whole rules. Tab, Enter and Space act on the rule that was read.
        // Returns false when the general form keys should handle the key press.
        private static bool UpdateRules()
        {
            if (_addedRule != null)
            {
                if (Time.frameCount == _addedFrame) return true;
                var added = _addedRule;
                _addedRule = null;
                var fields = FormControls();
                int first = fields.FindIndex(item => RuleOf(item) == added);
                if (first >= 0)
                {
                    _rule = added;
                    FocusRuleControl(fields, first, true);
                    return true;
                }
            }
            if (!WindowControls.HasKey) return true;

            var rules = Rules();
            var selected = EventSystem.current?.currentSelectedGameObject;
            if (selected != null && !selected.activeInHierarchy) selected = null;
            var focused = selected != null ? RuleOf(selected.transform) : null;
            if (focused != null) _rule = focused;
            int index = rules.IndexOf(_rule);
            if (index < 0) _rule = null;

            if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow) ||
                (WindowControls.Step && !Main.EditingText))
            {
                PanelControls.Reset();
                Deselect();
                _formElementIndex = -1;
                if (rules.Count > 0) _rule = rules[index = WindowControls.Move(index, rules.Count)];
                RememberRule(index);
                ScreenReader.Say(_rule != null ? RulePosition(rules) : CountRules(rules));
                return true;
            }
            RememberRule(index);
            if (Input.GetKeyDown(KeyCode.F5) && !Main.ShiftHeld)
            {
                var lines = new List<string>();
                foreach (var rule in rules) lines.Add(Loc.Get("router_line", lines.Count + 1, DescribeRule(rule)));
                string count = CountRules(rules);
                ScreenReader.Say(lines.Count > 0 ? Loc.Get("router_list", count, string.Join(". ", lines)) : count);
                return true;
            }
            if (selected != null || _rule == null) return false;

            if (Input.GetKeyDown(KeyCode.F2)) ScreenReader.Say(RulePosition(rules));
            else if (Input.GetKeyDown(KeyCode.Space))
            {
                var selection = RuleSelection(_rule);
                if (!WindowControls.Available(selection)) ScreenReader.Say(Loc.Get("router_no_select"));
                else
                {
                    selection.isOn = !selection.isOn;
                    ScreenReader.Say(RulePosition(rules));
                }
            }
            else if (Main.EnterPressed || Input.GetKeyDown(KeyCode.Tab))
            {
                var controls = FormControls();
                int first = controls.FindIndex(item => RuleOf(item) == _rule);
                if (first < 0 && Main.EnterPressed)
                {
                    ScreenReader.Say(Loc.Get("router_protected"));
                    return true;
                }
                // A protected rule has no enabled controls. Go on with the next rule, or the buttons below the list.
                if (first < 0) first = controls.FindIndex(item => rules.IndexOf(RuleOf(item)) > index);
                if (first < 0) first = controls.FindIndex(item => item is Button button &&
                    WindowControls.Invokes(button, nameof(RouterConfigUI.AddEntry)));
                if (first < 0) return false;
                bool back = Input.GetKeyDown(KeyCode.Tab) && Main.ShiftHeld;
                FocusRuleControl(controls, back ? WindowControls.Next(first, controls.Count, true) : first);
            }
            else return false;
            return true;
        }
    }
}
