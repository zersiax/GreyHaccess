using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GreyHaccess
{
    /// <summary>The bookmark list that Alt+B opens over the current page.</summary>
    public static partial class BrowserHandler
    {
        // The position in the list. The panel's "add this page" button comes after the last bookmark.
        private static int _bookmarkIndex;

        private static bool BookmarksOpen => _browser.panelMarcadores != null && _browser.panelMarcadores.activeInHierarchy;

        private static List<ItemMarcador> Bookmarks()
        {
            var items = new List<ItemMarcador>();
            if (_browser.contentMarcadores == null) return items;
            foreach (Transform child in _browser.contentMarcadores)
            {
                var item = child.GetComponent<ItemMarcador>();
                if (item != null && child.gameObject.activeInHierarchy) items.Add(item);
            }
            return items;
        }

        private static string Address(ItemMarcador item) => WindowControls.Visible(item.GetComponentInChildren<TMP_Text>());

        private static void ToggleBookmarks()
        {
            if (BookmarksOpen)
            {
                HideBookmarks();
                ScreenReader.Say(Loc.Get("browser_bookmarks_closed"));
                return;
            }
            _browser.OnShowMarcadores();
            if (!BookmarksOpen)
            {
                DebugLogger.Log(LogCategory.Handler, "Browser", "The bookmark panel did not open");
                ScreenReader.Say(Loc.Get("browser_bookmarks_unavailable"));
                return;
            }
            // A field that keeps the cursor would receive the keys meant for the list.
            GetPowerUIDocument()?.htmlActiveElement?.blur();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            _bookmarkIndex = 0;
            ReadBookmarks();
        }

        // The game closes this panel on a click elsewhere, which has no keyboard equivalent.
        private static void HideBookmarks()
        {
            if (_browser.panelMarcadores != null) _browser.panelMarcadores.SetActive(false);
        }

        private static void UpdateBookmarks()
        {
            var items = Bookmarks();
            int count = items.Count + 1;
            _bookmarkIndex = Mathf.Clamp(_bookmarkIndex, 0, count - 1);
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Backspace)) ToggleBookmarks();
            else if (Main.EnterPressed)
            {
                if (_bookmarkIndex < items.Count) OpenBookmark(items[_bookmarkIndex]);
                else AddBookmark(items.Count);
            }
            else if (Input.GetKeyDown(KeyCode.Delete)) DeleteBookmark(items);
            else if (Input.GetKeyDown(KeyCode.F5)) ReadBookmarks();
            else if (Input.GetKeyDown(KeyCode.F2)) ScreenReader.Say(DescribeBookmark(items));
            else if (WindowControls.Step || Input.GetKeyDown(KeyCode.Tab))
            {
                _bookmarkIndex = WindowControls.Move(_bookmarkIndex, count);
                ScreenReader.Say(DescribeBookmark(items));
            }
        }

        private static string DescribeBookmark(List<ItemMarcador> items)
        {
            string name = _bookmarkIndex < items.Count ? Address(items[_bookmarkIndex]) : Loc.Get("browser_bookmark_add");
            return Loc.Get("browser_bookmark_item", name, _bookmarkIndex + 1, items.Count + 1);
        }

        private static void ReadBookmarks()
        {
            var items = Bookmarks();
            string summary = items.Count == 0 ? Loc.Get("browser_bookmarks_none") : Loc.Get("browser_bookmarks_open", items.Count);
            ScreenReader.Say(summary + " " + DescribeBookmark(items));
        }

        private static void OpenBookmark(ItemMarcador item)
        {
            DebugLogger.LogInput("Enter", "Open bookmark");
            string address = Address(item);
            HideBookmarks();
            ScreenReader.Say(Loc.Get("browser_bookmark_opening", address));
            item.OnClickMarcador();
        }

        // The game refuses to save a page without an address and says so in its own message window.
        private static void AddBookmark(int before)
        {
            _browser.AddMarcador();
            var items = Bookmarks();
            if (items.Count <= before) return;
            _bookmarkIndex = items.Count - 1;
            ScreenReader.Say(Loc.Get("browser_bookmark_added", Address(items[_bookmarkIndex])));
        }

        private static void DeleteBookmark(List<ItemMarcador> items)
        {
            if (_bookmarkIndex >= items.Count)
            {
                ScreenReader.Say(Loc.Get("browser_bookmark_no_delete"));
                return;
            }
            var item = items[_bookmarkIndex];
            string address = Address(item);
            item.Delete();
            // Unity removes it at the end of the frame.
            items.RemoveAt(_bookmarkIndex);
            ScreenReader.Say(Loc.Get("browser_bookmark_deleted", address) + " " + DescribeBookmark(items));
        }
    }
}
