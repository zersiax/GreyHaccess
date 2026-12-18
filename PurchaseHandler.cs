using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GreyHaccess
{
    /// <summary>Review visible shop options and explicitly choose the game's purchase actions.</summary>
    internal static class PurchaseHandler
    {
        private static string Price(TMP_Text price)
        {
            string value = price?.text ?? "";
            int oldPrice = value.IndexOf("</s>", System.StringComparison.OrdinalIgnoreCase);
            if (oldPrice >= 0)
                return Loc.Get("purchase_discount", ScreenReader.PlainText(value.Substring(0, oldPrice)),
                    ScreenReader.PlainText(value.Substring(oldPrice + 4)).Trim());
            return Loc.Get("purchase_price", WindowControls.Visible(price));
        }

        private static string Description(Ventana window, bool details)
        {
            var software = window as PreBuy;
            var hardware = window as PreBuyHardware;
            string name = WindowControls.Visible(software != null ? software.nombre : hardware.nombre);
            string price = Price(software != null ? software.precio : hardware.precio);
            string cost = WindowControls.Visible(software != null ? software.cuponesPrecio : hardware.cuponesPrecio);
            string available = WindowControls.Visible(software != null ? software.cuponesText : hardware.cuponesText);
            string result = Loc.Get("purchase_summary", name, price);
            if (!string.IsNullOrEmpty(cost) && !string.IsNullOrEmpty(available))
                result += " " + Loc.Get("purchase_coupons", cost, available);
            if (details)
            {
                result += " " + WindowControls.Visible(software != null ? software.description : hardware.description);
                if (software != null) result += " " + WindowControls.Visible(software.serviceAffected);
            }
            return result.Trim();
        }

        private static string Control(Selectable control, Ventana window)
        {
            if (control is TMP_Dropdown versions)
                return Loc.Get("purchase_version", versions.options[versions.value].text, Price(((PreBuy)window).precio));
            if (control is Toggle source)
                return Loc.Get(source.isOn ? "settings_on" : "settings_off", Loc.Get("purchase_source"));
            return Loc.Get("purchase_buy") + " " + Description(window, false);
        }

        internal static void Review(Ventana window, bool opening)
        {
            if (opening || Input.GetKeyDown(KeyCode.F5))
            {
                ScreenReader.SayPlain(Description(window, true) + " " + Loc.Get("purchase_hint"));
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                window.CloseTaskBar();
                return;
            }

            var controls = new List<Selectable>(3);
            if (window is PreBuy software)
            {
                if (software.dropdown != null && software.dropdown.options.Count > 0)
                    WindowControls.Add(controls, software.dropdown);
                WindowControls.Add(controls, software.toggleSourceCode);
            }
            WindowControls.Add(controls, WindowControls.FindButton(window.transform, nameof(PreBuy.OnBuy)));
            int index = WindowControls.Selection(controls);
            if (WindowControls.Step || Input.GetKeyDown(KeyCode.Tab))
            {
                index = WindowControls.Move(index, controls.Count);
                if (index >= 0) WindowControls.Select(controls[index]);
            }
            else if (index >= 0)
            {
                if (WindowControls.Activate && controls[index] is Button buy)
                {
                    buy.onClick.Invoke();
                    return;
                }
                if (WindowControls.Activate && controls[index] is Toggle toggle)
                    toggle.isOn = !toggle.isOn;
                else if (controls[index] is TMP_Dropdown list && WindowControls.Horizontal != 0)
                    list.value = Mathf.Clamp(list.value + WindowControls.Horizontal, 0, list.options.Count - 1);
            }
            string text = index < 0 ? Description(window, true) + " " +
                Loc.Get(controls.Count == 0 ? "purchase_unavailable" : "purchase_hint") :
                Loc.Get("dialog_control", Control(controls[index], window), index + 1, controls.Count);
            ScreenReader.SayPlain(text);
        }

        private static bool _preview;
        private static int _itemCount, _item;
        private static HardwareForSale _warehouse;

        private static string StockInfo(ItemShopHardware item) => Loc.Get("warehouse_item",
            WindowControls.Visible(item.nombre), WindowControls.Visible(item.tagText),
            Price(item.precio), WindowControls.Visible(item.description));

        internal static void Warehouse(HardwareForSale sale, bool opening, bool key)
        {
            bool preview = sale.panelPreview != null && sale.panelPreview.activeInHierarchy;
            var parent = preview ? sale.parentPreview : sale.parentItems;
            if (parent == null) return;
            if (!key && !opening && preview == _preview && _warehouse == sale && parent.childCount == _itemCount) return;
            var items = parent.GetComponentsInChildren<ItemShopHardware>();
            string intro = preview ? Loc.Get("warehouse_preview", WindowControls.Visible(sale.totalPrice), items.Length) :
                Loc.Get(items.Length == 0 ? "warehouse_empty" : "warehouse_stock", items.Length);
            if (opening || preview != _preview || _warehouse != sale || _itemCount != parent.childCount)
            {
                _item = -1;
                _itemCount = parent.childCount;
                _preview = preview;
                _warehouse = sale;
                ScreenReader.Say(intro);
                return;
            }
            if (!key) return;
            var buttons = new List<Selectable>();
            if (preview)
            {
                WindowControls.Add(buttons, WindowControls.FindButton(sale.panelPreview.transform, nameof(sale.OnCancelPurchaseHardware)));
                WindowControls.Add(buttons, WindowControls.FindButton(sale.panelPreview.transform, nameof(sale.OnConfirmPurchaseHardware)));
            }
            else WindowControls.Add(buttons, WindowControls.FindButton(sale.transform, nameof(sale.OnPurchaseStockHardware)));

            int index = WindowControls.Selection(buttons);
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (!preview) sale.CloseTaskBar();
                else
                {
                    var cancel = WindowControls.FindButton(sale.panelPreview.transform, nameof(sale.OnCancelPurchaseHardware));
                    if (WindowControls.Available(cancel)) cancel.onClick.Invoke();
                }
            }
            else if (Input.GetKeyDown(KeyCode.F5))
            {
                var lines = System.Array.ConvertAll(items, StockInfo);
                ScreenReader.SayPlain(intro + "\n" + string.Join("\n", lines));
            }
            else if (WindowControls.Step)
            {
                _item = WindowControls.Move(_item, items.Length);
                if (_item < 0) { ScreenReader.Say(intro); return; }
                var item = items[_item];
                var button = item.GetComponent<Button>();
                if (!preview && WindowControls.Available(button)) WindowControls.Select(button);
                else EventSystem.current?.SetSelectedGameObject(null);
                ScreenReader.SayPlain(Loc.Get("dialog_control", StockInfo(item), _item + 1, items.Length));
            }
            else if (Input.GetKeyDown(KeyCode.Tab) && buttons.Count > 0)
            {
                index = WindowControls.Next(index, buttons.Count, Main.ShiftHeld);
                WindowControls.Select(buttons[index]);
                DescribeAction(sale, (Button)buttons[index]);
            }
            else if (WindowControls.Activate && index >= 0)
            {
                ((Button)buttons[index]).onClick.Invoke();
            }
            else if (index >= 0) DescribeAction(sale, (Button)buttons[index]);
            else if (_item >= 0 && _item < items.Length)
            {
                var chosen = items[_item].GetComponent<Button>();
                if (WindowControls.Activate && !preview && WindowControls.Available(chosen) &&
                    EventSystem.current?.currentSelectedGameObject == chosen.gameObject)
                    chosen.onClick.Invoke();
                else ScreenReader.SayPlain(StockInfo(items[_item]));
            }
            else ScreenReader.Say(intro);
        }

        private static void DescribeAction(HardwareForSale sale, Button button)
        {
            if (!_preview) ScreenReader.Say(Loc.Get("warehouse_show"));
            else if (WindowControls.Invokes(button, nameof(sale.OnConfirmPurchaseHardware)))
                ScreenReader.Say(Loc.Get("warehouse_buy", WindowControls.Visible(sale.totalPrice)));
            else ScreenReader.Say(Loc.Get("warehouse_cancel"));
        }
    }
}
