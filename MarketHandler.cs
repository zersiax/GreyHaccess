using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GreyHaccess
{
    internal static class MarketHandler
    {
        private static readonly FieldInfo CompanyMode = AccessTools.Field(typeof(Stocks), "compSubPanel");
        private static readonly FieldInfo UnitPrice = AccessTools.Field(typeof(Stocks), "unitPrice");
        private static Button _pending;
        private static string _details;
        private static bool _chart;
        private static int _point;
        private static AwesomeCharts.LineEntry _first;

        internal static void Reset()
        {
            _pending = null;
            _details = null;
            _chart = false;
            _first = null;
        }

        private static string Label(Stocks market, Selectable control)
        {
            if (control == market.inputCoins) return Loc.Get("market_coins");
            if (control == market.inputPrice) return Loc.Get("market_price");
            if (control == market.dropCoins) return Loc.Get("market_currency");
            if (control == market.dropSubwallet) return Loc.Get("market_wallet");
            if (control == market.intputStocksSearch) return Loc.Get("market_search");
            if (control == market.dropdownPlayerStocks) return Loc.Get("market_saved");
            if (control == market.sharesAmount) return Loc.Get("market_shares");
            if (control == market.inputPriceShare) return Loc.Get("market_share_price");
            if (control is Button button && WindowControls.Invokes(button, "OnCancelOffer"))
                return Loc.Get("market_cancel");
            return null;
        }

        private static string Choice(TMP_Dropdown dropdown) => dropdown.value >= 0 && dropdown.value < dropdown.options.Count
            ? PanelControls.Clean(dropdown.options[dropdown.value].text) : Loc.Get("panel_blank");

        // Several market actions take effect immediately without a native question.
        // Confirm the same visible order on the same button. A price refresh invalidates it.
        private static string Order(Stocks app, Button button)
        {
            string action = PanelControls.Describe(button, item => Label(app, item));
            if (WindowControls.Invokes(button, "OnPublishOffer"))
                return Loc.Get("market_offer", action, Choice(app.dropCoins), Choice(app.dropSubwallet),
                    PanelControls.Clean(app.inputCoins.text), PanelControls.Clean(app.inputPrice.text));
            if (WindowControls.Invokes(button, "OnCancelOffer"))
                return Loc.Get("market_cancel_order", action, Choice(app.dropCoins), PanelControls.Text(app.contentWallet));
            if (WindowControls.Invokes(button, "OnWithDrawMoney"))
                return Loc.Get("market_payment", action, WindowControls.Visible(app.companyName), WindowControls.Visible(app.playerDividends));
            if (!WindowControls.Invokes(button, "OnPerformStocksTransaction")) return null;
            bool sell = CompanyMode?.GetValue(app) is Stocks.OPTIONS_ID mode && mode == Stocks.OPTIONS_ID.SELL;
            string company = WindowControls.Visible(app.companyName);
            if (!app.sharesAmount.gameObject.activeInHierarchy)
                return Loc.Get("market_cancel_order", action, company, WindowControls.Visible(app.sharesForSale));
            string price = sell ? PanelControls.Clean(app.inputPriceShare.text) : UnitPrice?.GetValue(app)?.ToString();
            return Loc.Get("market_transaction", action, company, Loc.Get(sell ? "market_sell" : "market_buy"),
                PanelControls.Clean(app.sharesAmount.text), price, WindowControls.Visible(app.totalPriceShares));
        }

        private static bool ReviewOrder(Stocks app, Transform scope)
        {
            var button = EventSystem.current?.currentSelectedGameObject?.GetComponent<Button>();
            if (!WindowControls.Available(button) || !PanelControls.Visible(button, scope)) button = null;
            if (_pending != null && (_pending != button || !WindowControls.Activate && !Input.GetKeyDown(KeyCode.F2)))
            {
                bool cancel = Input.GetKeyDown(KeyCode.Escape);
                Reset();
                if (cancel)
                {
                    ScreenReader.Say(Loc.Get("market_cancelled"));
                    return true;
                }
            }
            if (button == null || (!WindowControls.Activate && _pending == null)) return false;
            string order = Order(app, button);
            if (order == null) return false;
            if (Main.EnterPressed && button == _pending && order == _details)
            {
                Reset();
                button.onClick.Invoke();
            }
            else
            {
                _pending = button;
                _details = order;
                ScreenReader.Say(Loc.Get("market_confirm", order));
            }
            return true;
        }

        private static void ReadChart(Stocks app, bool entering)
        {
            bool company = app.panelStocksComp.activeInHierarchy;
            var panel = company ? app.panelErrorComp : app.panelError;
            var chart = company ? app.lineChartComp : app.lineChart;
            var sets = chart != null && chart.gameObject.activeInHierarchy ? chart.GetChartData()?.DataSets : null;
            var entries = sets != null && sets.Count > 0 ? sets[0].Entries : null;
            if (panel.activeInHierarchy || entries == null || entries.Count == 0)
            {
                string error = PanelControls.Text(panel.transform);
                Reset();
                ScreenReader.Say(error.Length == 0 ? Loc.Get("market_no_chart") : error);
                return;
            }
            _chart = true;
            if (entering || _first != entries[0] || _point >= entries.Count) _point = entries.Count - 1;
            _first = entries[0];
            var dates = chart.AxisConfig.HorizontalAxisConfig.ValueFormatterConfig.CustomValues;
            string Value(int i)
            {
                string date = i < dates.Count ? PanelControls.Clean(dates[i]) : Loc.Get("market_point", i + 1);
                return Loc.Get("market_value", date, entries[i].Value);
            }
            if (Input.GetKeyDown(KeyCode.F5))
            {
                var history = new List<string>();
                for (int i = 0; i < entries.Count; ++i) history.Add(Value(i));
                ScreenReader.Say(string.Join(". ", history));
                return;
            }
            if (WindowControls.Step) _point = WindowControls.Move(_point, entries.Count);
            else if (!entering && !WindowControls.Read) return;
            ScreenReader.Say(Loc.Get("dialog_control", Value(_point), _point + 1, entries.Count));
        }

        internal static void Update(Stocks app, bool opening, bool key)
        {
            if (_pending != null && EventSystem.current?.currentSelectedGameObject != _pending.gameObject) Reset();
            if (!key && !opening) return;
            var root = PanelControls.Content(app);
            if (_chart && (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.F6)))
            {
                Reset();
                ScreenReader.Say(Loc.Get("market_controls"));
                return;
            }
            if (_chart && Input.GetKeyDown(KeyCode.Tab)) Reset();
            if (_chart || Input.GetKeyDown(KeyCode.F6))
            {
                if (!_chart)
                {
                    Reset();
                    PanelControls.Reset();
                    EventSystem.current?.SetSelectedGameObject(null);
                }
                ReadChart(app, !_chart);
                return;
            }
            if (key && !opening && ReviewOrder(app, root)) return;
            PanelControls.Update(root, opening, key, item => Label(app, item), intro:Loc.Get("market_intro"));
        }
    }
}
