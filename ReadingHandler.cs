using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MelonLoader;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GreyHaccess
{
    /// <summary>Reads in-game documents and the currently filtered News feed.</summary>
    internal static class ReadingHandler
    {
        private sealed class Page
        {
            internal string Text;
            internal readonly TextReviewHelper Review = new TextReviewHelper();
        }

        private sealed class Feed
        {
            internal News.Category Category;
            internal List<NewsItem> Items;
            internal int Index;
        }

        // Preserve the reading position for each open window without keeping closed windows alive.
        private static readonly ConditionalWeakTable<PDFReader, Page> Pages = new ConditionalWeakTable<PDFReader, Page>();
        private static readonly ConditionalWeakTable<News, Feed> Feeds = new ConditionalWeakTable<News, Feed>();

        internal static void Register(HarmonyLib.Harmony harmony)
        {
            try
            {
                harmony.Patch(AccessTools.Method(typeof(PDFReader), "ConfigureReader"),
                    postfix: new HarmonyMethod(typeof(ReadingHandler), nameof(AfterConfigure)));
                harmony.Patch(AccessTools.Method(typeof(News), "RenderFeed"),
                    postfix: new HarmonyMethod(typeof(ReadingHandler), nameof(FeedRendered)));
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"ReadingHandler.Register failed: {ex.Message}");
            }
        }

        private static Ventana Target()
        {
            if (Main.AltHeld) return null;
            bool line = Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow) ||
                Input.GetKeyDown(KeyCode.Home) || Input.GetKeyDown(KeyCode.End);
            bool horizontal = Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.RightArrow);
            bool read = !Main.ControlHeld && (Input.GetKeyDown(KeyCode.F2) || Input.GetKeyDown(KeyCode.F5));
            bool copy = Main.ControlHeld && Main.ShiftHeld && Input.GetKeyDown(KeyCode.C);
            // Control Shift with Left or Right moves by character.
            if (Main.ShiftHeld && !copy && !(Main.ControlHeld && horizontal)) return null;
            bool pdfKey = line || read || copy || (Main.ControlHeld && (horizontal || Input.GetKeyDown(KeyCode.O)));
            bool newsKey = Main.ControlHeld ? Input.GetKeyDown(KeyCode.R) : line || horizontal || read || Main.EnterPressed;
            if ((!pdfKey && !newsKey) || Main.EditingText) return null;
            var window = DesktopHandler.FocusedWindow();
            return (window is PDFReader && pdfKey) || (window is News && newsKey) ? window : null;
        }

        internal static bool HandlesNavigation => Target() != null;

        internal static bool Update()
        {
            var window = Target();
            if (window is PDFReader pdf) ReadDocument(pdf);
            else if (window is News news) ReadNews(news);
            else return false;
            return true;
        }

        // The game removes the previous page, yields twice, then inserts translated,
        // formatted text. Wait for its coroutine to complete before reading the view.
        private static void AfterConfigure(PDFReader __instance, ref IEnumerator __result)
        {
            __result = WhenReady(__instance, __result);
        }

        private static IEnumerator WhenReady(PDFReader reader, IEnumerator render)
        {
            yield return render;
            if (reader == null) yield break;
            Pages.Remove(reader);
            if (Main.OverlayActive || DesktopHandler.FocusedWindow() != reader) yield break;
            var page = GetPage(reader);
            ScreenReader.Say(page.Review.IsActive ? Loc.Get("document_ready", CurrentLine(page.Review)) :
                Loc.Get("document_empty"));
        }

        private static Page GetPage(PDFReader reader)
        {
            var page = Pages.GetOrCreateValue(reader);
            var paragraphs = new List<string>();
            if (reader.parentContent != null)
            {
                foreach (var text in reader.parentContent.GetComponentsInChildren<TMP_Text>())
                {
                    if (!text.isActiveAndEnabled || text == reader.porcentaje || string.IsNullOrWhiteSpace(text.text)) continue;
                    if (reader.prefabContent != null && text.transform.IsChildOf(reader.prefabContent.transform)) continue;
                    paragraphs.Add(text.text);
                }
            }
            string body = string.Join("\n", paragraphs);
            if (page.Text != body)
            {
                page.Text = body;
                page.Review.SetContent(body);
            }
            return page;
        }

        private static string CurrentLine(TextReviewHelper review)
        {
            string line = review.GetCurrentLineText();
            return Loc.Get("terminal_line", review.LineIndex + 1, review.LineCount,
                line.Length > 0 ? line : Loc.Get("terminal_empty_line"));
        }

        private static void ReadDocument(PDFReader reader)
        {
            if (Main.ControlHeld && Input.GetKeyDown(KeyCode.O))
            {
                reader.Load();
                return;
            }
            var page = GetPage(reader);
            var review = page.Review;
            if (!review.IsActive)
            {
                ScreenReader.Say(Loc.Get("document_empty"));
                return;
            }
            if (Input.GetKeyDown(KeyCode.F5))
            {
                ScreenReader.Say(page.Text);
                return;
            }
            if (Input.GetKeyDown(KeyCode.C))
            {
                string text = review.CopyText();
                if (text == null) ScreenReader.Say(Loc.Get("terminal_nothing_to_copy"));
                else
                {
                    GUIUtility.systemCopyBuffer = text;
                    ScreenReader.Say(Loc.Get("terminal_copied", text));
                }
                return;
            }
            bool left = Input.GetKeyDown(KeyCode.LeftArrow);
            if (left || Input.GetKeyDown(KeyCode.RightArrow))
            {
                string word = Main.ShiftHeld ? left ? review.CharacterLeft() : review.CharacterRight() :
                    left ? review.WordLeft() : review.WordRight();
                if (word == null) word = Loc.Get(left ? "terminal_beginning_of_line" : "terminal_end_of_line");
                ScreenReader.Say(word.Length == 0 ? Loc.Get("terminal_empty_line") : word);
                return;
            }
            if (Input.GetKeyDown(KeyCode.Home)) review.GoToLine(0);
            else if (Input.GetKeyDown(KeyCode.End)) review.GoToLine(review.LineCount - 1);
            else if (Input.GetKeyDown(KeyCode.UpArrow)) review.LineUp();
            else if (Input.GetKeyDown(KeyCode.DownArrow)) review.LineDown();
            else if (Input.GetKeyDown(KeyCode.F2)) SpellHandler.Offer(review.CopyText());
            ScreenReader.Say(CurrentLine(review));
        }

        // This list has already been filtered by the game. Previous rows can still
        // be in the hierarchy until Unity destroys them at the end of the frame.
        private static void FeedRendered(News __instance, List<NewsItem> ___visibleItems, News.Category ___selectedCategory)
        {
            var feed = Feeds.GetOrCreateValue(__instance);
            feed.Items = ___visibleItems;
            feed.Category = ___selectedCategory;
            feed.Index = 0;
            if (!Main.OverlayActive && DesktopHandler.FocusedWindow() == __instance)
                AnnounceNews(__instance, feed, false);
        }

        private static bool Available(Button button) =>
            button != null && button.isActiveAndEnabled && button.IsInteractable();

        private static void ReadNews(News news)
        {
            var feed = Feeds.GetOrCreateValue(news);
            if (Main.ControlHeld && Available(news.refreshButton))
            {
                news.refreshButton.onClick.Invoke();
                if (news.stateText != null && news.stateText.isActiveAndEnabled) ScreenReader.Say(news.stateText.text);
                return;
            }
            var filters = news.filterButtons;
            int delta = Input.GetKeyDown(KeyCode.LeftArrow) ? -1 : Input.GetKeyDown(KeyCode.RightArrow) ? 1 : 0;
            if (delta != 0 && filters != null)
            {
                for (int step = 1; step < filters.Length; step++)
                {
                    int index = ((int)feed.Category + filters.Length + step * delta) % filters.Length;
                    if (!Available(filters[index])) continue;
                    filters[index].onClick.Invoke();
                    return;
                }
            }
            if (Input.GetKeyDown(KeyCode.Home)) feed.Index = 0;
            else if (Input.GetKeyDown(KeyCode.End)) feed.Index = (feed.Items?.Count ?? 0) - 1;
            else if (Input.GetKeyDown(KeyCode.UpArrow)) feed.Index--;
            else if (Input.GetKeyDown(KeyCode.DownArrow)) feed.Index++;
            AnnounceNews(news, feed, Main.EnterPressed || Input.GetKeyDown(KeyCode.F5));
        }

        private static void AnnounceNews(News news, Feed feed, bool detail)
        {
            if (news.stateText != null && news.stateText.isActiveAndEnabled && !string.IsNullOrWhiteSpace(news.stateText.text))
            {
                ScreenReader.Say(Loc.Get("news_state", feed.Category, news.stateText.text));
                return;
            }
            if (feed.Items == null || feed.Items.Count == 0)
            {
                ScreenReader.Say(Loc.Get("news_empty", feed.Category));
                return;
            }
            feed.Index = Mathf.Clamp(feed.Index, 0, feed.Items.Count - 1);
            var item = feed.Items[feed.Index];
            if (item == null) return;
            string headline = Loc.Get("news_headline", feed.Category, item.headlineText?.text, feed.Index + 1, feed.Items.Count);
            if (detail)
            {
                headline += ". " + item.categoryText?.text + ". " + item.timestampText?.text + ". " + item.summaryText?.text;
                if (item.highlightText != null && item.highlightText.isActiveAndEnabled) headline += " " + item.highlightText.text;
            }
            ScreenReader.Say(headline);
        }
    }
}
