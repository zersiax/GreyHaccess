using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GreyHaccess
{
    /// <summary>Keyboard equivalent of picking up a stored part, choosing a slot and dropping it.</summary>
    internal static class HardwareHandler
    {
        private enum Area { Storage, Slots, Warehouse, Apply, Restore, Sell, Delete }
        private static readonly FieldInfo CurrentBoard = AccessTools.Field(typeof(HardwareInstallation), "currentMotherBoard");
        private static readonly FieldInfo InstalledPart = AccessTools.Field(typeof(PlacaSlotUI), "itemHardware");
        private static readonly MethodInfo CheckDrag = AccessTools.Method(typeof(PlacaSlotUI), "CheckDraggingItem");
        private static HardwareInstallation _installer;
        private static InstallHardwareUI _board;
        private static Area _area;
        private static int _storage, _slot;
        private static ItemHardwareInstall _selected, _pending;
        private static PlacaSlotUI _remove;
        private static Button _shop;

        internal static void Update(HardwareInstallation installer, bool opening, bool key)
        {
            var board = CurrentBoard?.GetValue(installer) as InstallHardwareUI;
            if (opening || installer != _installer || board != _board)
            {
                _installer = installer;
                _board = board;
                _storage = _slot = -1;
                _pending = _selected = null;
                _remove = null;
                _area = Area.Storage;
                _shop = WindowControls.FindButton(installer.transform, nameof(installer.OnLaunchStorageShop));
                if (!Ready) ScreenReader.Say(Loc.Get("hardware_wait"));
                else ScreenReader.Say(Loc.Get("hardware_intro", board.GetHardware().motherBoard.name, Storage().Length));
                return;
            }
            if (!key) return;
            if (!Ready)
            {
                ScreenReader.Say(Loc.Get("hardware_wait"));
                return;
            }
            var parts = Storage();
            var slots = _board.GetComponentsInChildren<PlacaSlotUI>();
            _storage = _selected != null ? Array.IndexOf(parts, _selected) : -1;
            _selected = _storage >= 0 ? parts[_storage] : null;
            if (_slot >= slots.Length) _slot = -1;
            if (_pending != null && (_pending != _selected || !ReadyToMove(_pending)))
            {
                _pending = null;
                ScreenReader.Say(Loc.Get("hardware_loading"));
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                bool pending = _pending != null || _remove != null;
                _pending = null;
                _remove = null;
                if (!pending) _area = Area.Storage;
                ScreenReader.Say(Loc.Get("hardware_cancel") + " " + Current(parts, slots));
                return;
            }
            if (Input.GetKeyDown(KeyCode.Tab))
            {
                _remove = null;
                _pending = null;
                var areas = new List<Area> { Area.Storage, Area.Slots };
                foreach (var area in new[] { Area.Warehouse, Area.Apply, Area.Restore, Area.Sell, Area.Delete })
                    if (WindowControls.Available(ActionButton(area))) areas.Add(area);
                _area = areas[WindowControls.Next(areas.IndexOf(_area), areas.Count, Main.ShiftHeld)];
                var button = ActionButton(_area);
                if (button != null) WindowControls.Select(button);
                else EventSystem.current?.SetSelectedGameObject(null);
            }
            else if (WindowControls.Step)
            {
                _remove = null;
                if (_area == Area.Slots)
                    _slot = WindowControls.Move(_slot, slots.Length);
                else
                {
                    _area = Area.Storage;
                    _pending = null;
                    _storage = WindowControls.Move(_storage, parts.Length);
                    _selected = _storage < 0 ? null : parts[_storage];
                }
            }
            else if (Input.GetKeyDown(KeyCode.F5))
            {
                string list = _area == Area.Slots
                    ? string.Join("\n", Array.ConvertAll(slots, s => Slot(s, slots))) :
                    string.Join("\n", Array.ConvertAll(parts, Part));
                if (_area == Area.Slots) list = _board.GetHardware().motherBoard.name + "\n" + list;
                ScreenReader.Say(string.IsNullOrWhiteSpace(list) ? Loc.Get("hardware_none") : list);
                return;
            }
            else if (WindowControls.Activate)
            {
                if (_area == Area.Storage) Pick(slots);
                else if (_area == Area.Slots) PlaceOrRemove(slots);
                else
                {
                    var button = ActionButton(_area);
                    if (WindowControls.Available(button) &&
                        EventSystem.current?.currentSelectedGameObject == button.gameObject)
                        button.onClick.Invoke();
                    else ScreenReader.Say(Loc.Get("hardware_unavailable"));
                }
                return;
            }
            ScreenReader.Say(Current(parts, slots));
        }

        private static bool Ready => _board != null && _board.isActiveAndEnabled && _board.GetHardware()?.motherBoard != null;
        private static ItemHardwareInstall[] Storage() =>
            _installer.contentSavedHardware.GetComponentsInChildren<ItemHardwareInstall>();
        private static bool ReadyToMove(ItemHardwareInstall part) => part != null && part.isActiveAndEnabled &&
            part.GetItemHardware() != null && part.notReadyPanel != null && !part.notReadyPanel.activeSelf;

        private static Button ActionButton(Area area)
        {
            if (area == Area.Warehouse) return _shop;
            if (area == Area.Apply) return _installer.applyChanges;
            if (area == Area.Restore) return _installer.restoreChanges;
            if (_selected != null && (area == Area.Sell || area == Area.Delete))
                return WindowControls.FindButton(_selected.transform, area == Area.Sell ?
                    nameof(ItemHardwareInstall.OnSellItem) : nameof(ItemHardwareInstall.OnDeleteItem));
            return null;
        }

        private static string Current(ItemHardwareInstall[] parts, PlacaSlotUI[] slots)
        {
            switch (_area)
            {
                case Area.Storage:
                    if (_selected == null) return Loc.Get(parts.Length == 0 ? "hardware_none" : "hardware_storage");
                    if (_pending != null) return Loc.Get("hardware_replace", Name(_pending));
                    return Loc.Get("dialog_control", Part(_selected), _storage + 1, parts.Length);
                case Area.Slots:
                    if (_slot < 0) return Loc.Get(slots.Length == 0 ? "hardware_no_slots" : "hardware_slots");
                    string label = Slot(slots[_slot], slots);
                    if (_remove != null) return Loc.Get("hardware_remove", label);
                    return _pending == null ? label : Loc.Get("hardware_place", Name(_pending), label);
                case Area.Warehouse: return Loc.Get("hardware_shop");
                case Area.Apply: return Loc.Get("hardware_apply");
                case Area.Restore: return Loc.Get("hardware_restore");
                default: return _selected == null ? Loc.Get("hardware_unavailable") :
                    Loc.Get(_area == Area.Sell ? "hardware_sell" : "hardware_delete", Name(_selected));
            }
        }

        private static string Name(ItemHardwareInstall part) => WindowControls.Visible(part.nombre);

        private static string Part(ItemHardwareInstall part)
        {
            string label = Loc.Get("hardware_part", Name(part), part.GetTypeHardware(),
                WindowControls.Visible(part.health), WindowControls.Visible(part.quality));
            if (!ReadyToMove(part)) label += " " + Loc.Get("hardware_not_ready");
            label += " " + WindowControls.Visible(part.details);
            return label.Trim();
        }

        private static string Slot(PlacaSlotUI slot, PlacaSlotUI[] slots)
        {
            int number = 1;
            foreach (var other in slots)
            {
                if (slot == other) break;
                if (other.tipoSlot == slot.tipoSlot) number++;
            }
            var item = InstalledPart?.GetValue(slot) as Hardware.ItemHardware;
            string description = item != null ? Loc.Get("hardware_part", item.name, slot.tipoSlot,
                item.health.ToString("0.#"), item.quality) : Loc.Get("hardware_empty");
            return Loc.Get("hardware_slot", slot.tipoSlot, number, description);
        }

        private static void Pick(PlacaSlotUI[] slots)
        {
            if (_selected == null) { ScreenReader.Say(Loc.Get("hardware_choose")); return; }
            if (!ReadyToMove(_selected)) { ScreenReader.Say(Loc.Get("hardware_not_ready")); return; }
            if (_selected.GetTypeHardware() == Hardware.TypeHardware.MOTHERBOARD)
            {
                if (_pending == _selected) Drop(null);
                else
                {
                    _pending = _selected;
                    ScreenReader.Say(Loc.Get("hardware_replace", Name(_pending)));
                }
                return;
            }
            int destination = Array.FindIndex(slots, s => s.tipoSlot == _selected.GetTypeHardware() &&
                _board.IsSlotEmpty(s.transform) && WindowControls.Available(s.GetComponent<Button>()));
            if (destination < 0)
            {
                ScreenReader.Say(Loc.Get("hardware_occupied", _selected.GetTypeHardware()));
                return;
            }
            _area = Area.Slots;
            _pending = _selected;
            _slot = destination;
            ScreenReader.Say(Loc.Get("hardware_place", Name(_pending), Slot(slots[_slot], slots)));
        }

        private static void PlaceOrRemove(PlacaSlotUI[] slots)
        {
            if (_slot < 0 || !WindowControls.Available(slots[_slot].GetComponent<Button>()) ||
                HardwareInstallation.draggingItem != null || EventSystem.current == null)
            {
                ScreenReader.Say(Loc.Get("hardware_unavailable"));
                return;
            }
            var slot = slots[_slot];
            if (_pending != null)
            {
                if (_pending.GetTypeHardware() == slot.tipoSlot && _board.IsSlotEmpty(slot.transform)) Drop(slot);
                else ScreenReader.Say(Loc.Get("hardware_wrong_slot", _pending.GetTypeHardware()));
                return;
            }
            if (_board.IsSlotEmpty(slot.transform)) { ScreenReader.Say(Loc.Get("hardware_choose")); return; }
            var item = InstalledPart?.GetValue(slot) as Hardware.ItemHardware;
            if (item == null) { ScreenReader.Say(Loc.Get("hardware_unavailable")); return; }
            if (_remove != slot)
            {
                _remove = slot;
                ScreenReader.Say(Loc.Get("hardware_remove", item.name));
                return;
            }
            _remove = null;
            slot.OnPointerClick(new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Right });
            ScreenReader.Say(_board.IsSlotEmpty(slot.transform) ? Loc.Get("hardware_removed", item.name) :
                Loc.Get("hardware_unavailable"));
        }

        // Use the game's drag lifecycle only once a destination is confirmed.
        // OnPointerEnter performs native validation and sets the drop target's
        // highlight. Dropping without that step would skip compatibility checks.
        private static void Drop(PlacaSlotUI slot)
        {
            var part = _pending;
            _pending = null;
            if (!ReadyToMove(part) || HardwareInstallation.draggingItem != null || EventSystem.current == null ||
                part.GetPID() != _installer.GetPID() || (slot != null && CheckDrag == null))
            {
                ScreenReader.Say(Loc.Get("hardware_unavailable"));
                return;
            }
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            bool begun = false;
            bool entered = false;
            try
            {
                part.OnBeginDrag(pointer);
                begun = HardwareInstallation.draggingItem == part;
                if (!begun) { ScreenReader.Say(Loc.Get("hardware_unavailable")); return; }
                if (slot != null)
                {
                    var args = new object[] { "" };
                    if (!(CheckDrag.Invoke(slot, args) is true))
                    {
                        string reason = args[0] as string;
                        ScreenReader.Say(string.IsNullOrEmpty(reason) ? Loc.Get("hardware_unavailable") : reason);
                        return;
                    }
                    slot.OnPointerEnter(pointer);
                    entered = true;
                    slot.OnDrop(pointer);
                    if (InstalledPart?.GetValue(slot) != part.GetItemHardware())
                    {
                        ScreenReader.Say(Loc.Get("hardware_unavailable"));
                        return;
                    }
                }
                else
                {
                    _board.OnDrop(pointer);
                    if (ReferenceEquals(CurrentBoard.GetValue(_installer), _board))
                    {
                        ScreenReader.Say(Loc.Get("hardware_unavailable"));
                        return;
                    }
                }
                _selected = null;
                _storage = -1;
                ScreenReader.Say(Loc.Get("hardware_applied", Name(part)));
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Hardware", $"Cannot place part. {ex.Message}");
                ScreenReader.Say(Loc.Get("hardware_unavailable"));
            }
            finally
            {
                try { if (entered && slot != null) slot.OnPointerExit(pointer); }
                finally { if (begun && part != null) part.OnEndDrag(pointer); }
            }
        }
    }
}
