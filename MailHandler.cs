using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using HarmonyLib;
using MelonLoader;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.EventSystems;
using MailConfig;
using MailListPoolSystem;
using TMPro;

namespace GreyHaccess
{
    /// <summary>
    /// Handles accessibility for the MailWindow.
    /// Announces mail login, inbox contents, write panel templates,
    /// thread reading, reply, compose, delete, filters, email review,
    /// and attachment download.
    /// </summary>
    public static partial class MailHandler
    {
        #region Fields

        private static MailWindow _mailWindow;
        private static int _mailIndex = -1;
        private static int _messageIndex = 0;

        private static bool Foreground(MailWindow window) => window != null && window.isActiveAndEnabled &&
            !DesktopHandler.HasDesktopFocus && !Main.OverlayActive && !DesktopHandler.SwitcherOpen && window.IsFocused();

        internal static void FocusWindow(MailWindow window)
        {
            if (_mailWindow == window) return;
            _loginPanel = null;
            _mailWindow = window;
            _mailIndex = -1;
            ResetDraft();
            _messageIndex = 0;
            _emailReview.Reset();
        }

        /// <summary>Line-by-line and word-by-word email body review.</summary>
        private static TextReviewHelper _emailReview = new TextReviewHelper();

        /// <summary>Cached reflection field for MailWindow.selectedMail (private Mail).</summary>
        private static FieldInfo _selectedMailField;

        /// <summary>Cached reflection field for MailWindow.replyObjects (private List&lt;GameObject&gt;).</summary>
        private static FieldInfo _replyObjectsField;

        #endregion

        #region Registration

        /// <summary>
        /// Registers Harmony patches for mail accessibility.
        /// </summary>
        public static void Register(HarmonyLib.Harmony harmony)
        {
            try
            {
                // Cache reflection fields
                _selectedMailField = AccessTools.Field(typeof(MailWindow), "selectedMail");
                _replyObjectsField = AccessTools.Field(typeof(MailWindow), "replyObjects");

                harmony.Patch(AccessTools.Method(typeof(MailWindow), "ShowLogin"),
                    postfix: new HarmonyMethod(typeof(MailHandler), nameof(LoginShown)));

                // Patch ResumeLogin — mail loaded
                var resumeLoginMethod = AccessTools.Method(typeof(MailWindow), "ResumeLogin",
                    new Type[] { typeof(UserMail), typeof(bool) });
                if (resumeLoginMethod != null)
                {
                    harmony.Patch(resumeLoginMethod,
                        postfix: new HarmonyMethod(typeof(MailHandler), nameof(ResumeLogin_Postfix)));
                    MelonLogger.Msg("Patched MailWindow.ResumeLogin");
                }

                // Patch ShowPanelPrincipal — return to inbox
                var showPrincipalMethod = AccessTools.Method(typeof(MailWindow), "ShowPanelPrincipal");
                if (showPrincipalMethod != null)
                {
                    harmony.Patch(showPrincipalMethod,
                        postfix: new HarmonyMethod(typeof(MailHandler), nameof(ShowPanelPrincipal_Postfix)));
                    MelonLogger.Msg("Patched MailWindow.ShowPanelPrincipal");
                }

                // Patch OnShowPanelRedactar — open write panel
                var showRedactarMethod = AccessTools.Method(typeof(MailWindow), "OnShowPanelRedactar");
                if (showRedactarMethod != null)
                {
                    harmony.Patch(showRedactarMethod,
                        postfix: new HarmonyMethod(typeof(MailHandler), nameof(OnShowPanelRedactar_Postfix)));
                    MelonLogger.Msg("Patched MailWindow.OnShowPanelRedactar");
                }

                // Patch OnClickSeItem — template selected
                var clickSeItemMethod = AccessTools.Method(typeof(MailWindow), "OnClickSeItem",
                    new Type[] { typeof(ItemSE) });
                if (clickSeItemMethod != null)
                {
                    harmony.Patch(clickSeItemMethod,
                        postfix: new HarmonyMethod(typeof(MailHandler), nameof(OnClickSeItem_Postfix)));
                    MelonLogger.Msg("Patched MailWindow.OnClickSeItem");
                }

                // Patch EnableReply — announce reply field opened/closed
                var enableReplyMethod = AccessTools.Method(typeof(MailWindow), "EnableReply",
                    new Type[] { typeof(bool) });
                if (enableReplyMethod != null)
                {
                    harmony.Patch(enableReplyMethod,
                        postfix: new HarmonyMethod(typeof(MailHandler), nameof(EnableReply_Postfix)));
                    MelonLogger.Msg("Patched MailWindow.EnableReply");
                }

                harmony.Patch(AccessTools.Method(typeof(MailWindow), nameof(MailWindow.ResumeDialogFinder),
                    new[] { typeof(FileSystem.Archivo) }),
                    postfix: new HarmonyMethod(typeof(MailHandler), nameof(Attached)));

                // Patch ResumeDeleteMail — announce deletion
                var deleteMethod = AccessTools.Method(typeof(MailWindow), "ResumeDeleteMail",
                    new Type[] { typeof(List<string>) });
                if (deleteMethod != null)
                {
                    harmony.Patch(deleteMethod,
                        postfix: new HarmonyMethod(typeof(MailHandler), nameof(ResumeDeleteMail_Postfix)));
                    MelonLogger.Msg("Patched MailWindow.ResumeDeleteMail");
                }

                // Discard review text prepared under the previous privacy settings.
                harmony.Patch(AccessTools.Method(typeof(Util.OS), nameof(Util.OS.SetStreamingMode)),
                    postfix: new HarmonyMethod(typeof(MailHandler), nameof(StreamingModeChanged)));
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"MailHandler.Register failed: {ex.Message}");
            }
        }

        #endregion

        #region Patch Callbacks

        /// <summary>
        /// Announces mail loaded with email address and count.
        /// </summary>
        private static void ResumeLogin_Postfix(MailWindow __instance)
        {
            try
            {
                if (!Foreground(__instance)) return;
                _loginPanel = null;
                _mailWindow = __instance;
                _mailIndex = 0;
                _messageIndex = 0;
                _emailReview.Reset();

                string address = AccountLabel();
                int count = __instance.mainListAdapter?.Data?.Count ?? 0;

                string announcement;
                if (count > 0)
                {
                    announcement = Loc.Get("mail_loaded", address, count);
                    // Announce the first mail's subject + sender + message count
                    var selectedMail = GetSelectedMail();
                    if (selectedMail?.messages != null && selectedMail.messages.Count > 0)
                    {
                        announcement += ". " + Loc.Get("mail_thread_info",
                            MailText(selectedMail.messages[0].titulo),
                            MailText(selectedMail.otherMail),
                            selectedMail.messages.Count);
                    }
                }
                else
                {
                    announcement = Loc.Get("mail_loaded", address, 0) + ". " + Loc.Get("mail_no_emails");
                }

                DebugLogger.Log(LogCategory.Handler, "Mail", $"Login: {address}, {count} emails");
                ScreenReader.Say(announcement);
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Mail", $"ResumeLogin_Postfix error: {ex.Message}");
            }
        }

        /// <summary>
        /// Announces return to inbox.
        /// </summary>
        private static void ShowPanelPrincipal_Postfix(MailWindow __instance)
        {
            try
            {
                if (!Foreground(__instance)) return;
                FocusWindow(__instance);
                _emailReview.Reset();
                DebugLogger.Log(LogCategory.Handler, "Mail", "Inbox shown");
                ScreenReader.Say(Loc.Get("mail_inbox"));
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Mail", $"ShowPanelPrincipal_Postfix error: {ex.Message}");
            }
        }

        /// <summary>
        /// Announces write panel opened with template instructions.
        /// </summary>
        private static void OnShowPanelRedactar_Postfix(MailWindow __instance)
        {
            try
            {
                RestoreBody(__instance);
                if (!Foreground(__instance)) return;
                FocusWindow(__instance);
                ResetDraft();
                _emailReview.Reset();

                DebugLogger.Log(LogCategory.Handler, "Mail", "Write panel opened");
                ScreenReader.Say(Loc.Get("mail_write_panel"));
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Mail", $"OnShowPanelRedactar_Postfix error: {ex.Message}");
            }
        }

        /// <summary>
        /// Announces selected template name.
        /// </summary>
        private static void OnClickSeItem_Postfix(MailWindow __instance, ItemSE itemSE)
        {
            try
            {
                if (!Foreground(__instance)) return;
                string name = itemSE?.titleText?.text ?? "";
                _stop = -1;
                _sendAnyway = false;
                _emailReview.Reset();
                int blanks = Blanks(__instance).Count;
                DebugLogger.Log(LogCategory.Handler, "Mail", $"Template selected: {name}, {blanks} blanks");
                ScreenReader.Say(Loc.Get(blanks == 0 ? "mail_template_chosen" :
                    blanks == 1 ? "mail_template_blank" : "mail_template_blanks", name, blanks));
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Mail", $"OnClickSeItem_Postfix error: {ex.Message}");
            }
        }

        /// <summary>
        /// Announces reply field opened or closed.
        /// </summary>
        private static void EnableReply_Postfix(MailWindow __instance, bool enable)
        {
            try
            {
                if (!Foreground(__instance)) return;
                string state = enable ? Loc.Get("mail_reply_opened") : Loc.Get("mail_reply_closed");
                DebugLogger.Log(LogCategory.Handler, "Mail", $"Reply: {(enable ? "opened" : "closed")}");
                ScreenReader.Say(state);
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Mail", $"EnableReply_Postfix error: {ex.Message}");
            }
        }

        /// <summary>
        /// Announces mail deletion.
        /// </summary>
        private static void ResumeDeleteMail_Postfix(MailWindow __instance)
        {
            try
            {
                if (!Foreground(__instance)) return;
                _emailReview.Reset();
                DebugLogger.Log(LogCategory.Handler, "Mail", "Mail deleted");
                ScreenReader.Say(Loc.Get("mail_deleted"));
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "Mail", $"ResumeDeleteMail_Postfix error: {ex.Message}");
            }
        }

        #endregion

        #region Update

        /// <summary>
        /// Called from Main.OnUpdate(). Handles mail navigation keys.
        /// </summary>
        public static void Update()
        {
            if (_mailWindow == null || !_mailWindow.isActiveAndEnabled) return;

            // Check the mail window is still active and focused
            try
            {
                if (!_mailWindow.IsFocused()) return;
            }
            catch
            {
                _mailWindow = null;
                return;
            }

            if (IsMainPanelActive())
            {
                UpdateInbox();
            }
            else if (IsWritePanelActive())
            {
                UpdateWritePanel();
            }
        }

        #endregion

        internal static bool HandlesTab => _mailWindow != null && _mailWindow.isActiveAndEnabled &&
            IsWritePanelActive() && _mailWindow.IsFocused() && !DesktopHandler.HasDesktopFocus;

        private static void Attached(FileSystem.Archivo archivo)
        {
            if (archivo != null) ScreenReader.Say(Loc.Get("mail_attached", archivo.nombre));
        }

        #region Inbox Navigation

        /// <summary>
        /// Handles mail navigation, email review, thread reading, reply, delete, filters.
        /// </summary>
        private static void UpdateInbox()
        {
            var reply = _mailWindow.inputReply;
            if (reply != null && reply.isActiveAndEnabled && reply.IsInteractable())
            {
                if (Input.GetKeyDown(KeyCode.F10))
                {
                    _mailWindow.LoadAttach();
                    return;
                }
                if (Input.GetKeyDown(KeyCode.F2))
                {
                    ReadField(reply);
                    return;
                }
                if (Main.ControlHeld && Main.EnterPressed && GetSelectedMail() != null)
                {
                    _mailWindow.OnReplyMessage();
                    return;
                }
                if (Main.EnterPressed || Main.EditingText) return;
            }

            bool inputFocused = IsAnyInputFocused();
            var data = _mailWindow.mainListAdapter?.Data;
            if (data == null) return;
            int count = data.Count;

            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

            // Ctrl+Shift+C: copy from email review
            if (ctrl && shift && Input.GetKeyDown(KeyCode.C) && _emailReview.IsActive && !inputFocused)
            {
                HandleReviewCopy();
                return;
            }

            // Ctrl+Up/Down: line navigation in email review
            if (ctrl && !inputFocused && count > 0)
            {
                if (Input.GetKeyDown(KeyCode.UpArrow))
                {
                    HandleReviewLineUp();
                    return;
                }
                if (Input.GetKeyDown(KeyCode.DownArrow))
                {
                    HandleReviewLineDown();
                    return;
                }
            }

            // Ctrl+Left/Right: word navigation in email review
            if (ctrl && !inputFocused && _emailReview.IsActive)
            {
                // With Shift, move by character.
                if (Input.GetKeyDown(KeyCode.LeftArrow))
                {
                    if (shift) HandleReviewCharacter(true);
                    else HandleReviewWordLeft();
                    return;
                }
                if (Input.GetKeyDown(KeyCode.RightArrow))
                {
                    if (shift) HandleReviewCharacter(false);
                    else HandleReviewWordRight();
                    return;
                }
            }

            // Alt+Up/Down: thread navigation between messages
            if (alt && !inputFocused && count > 0)
            {
                if (Input.GetKeyDown(KeyCode.UpArrow))
                {
                    NavigateThread(-1);
                    return;
                }
                if (Input.GetKeyDown(KeyCode.DownArrow))
                {
                    NavigateThread(1);
                    return;
                }
            }

            // Up: previous mail
            if (Input.GetKeyDown(KeyCode.UpArrow) && count > 0 && !inputFocused && !ctrl && !alt)
            {
                _mailIndex = Math.Max(0, _mailIndex - 1);
                SelectAndAnnounceMail(_mailIndex, count);
            }

            // Down: next mail
            if (Input.GetKeyDown(KeyCode.DownArrow) && count > 0 && !inputFocused && !ctrl && !alt)
            {
                _mailIndex = Math.Min(count - 1, _mailIndex + 1);
                SelectAndAnnounceMail(_mailIndex, count);
            }

            if (inputFocused || ctrl || alt) return;

            // W: open write panel (plain W only, not Ctrl+W which closes window)
            if (Input.GetKeyDown(KeyCode.W) && !ctrl)
            {
                DebugLogger.LogInput("W", "Open write panel");
                _mailWindow.OnShowPanelRedactar();
                _mailWindow.OnTutoStepNewMail();
            }

            // R: reply (plain R only)
            if (Input.GetKeyDown(KeyCode.R) && GetSelectedMail() != null)
            {
                DebugLogger.LogInput("R", "Reply");
                _mailWindow.OnShowReplyField();
            }

            // Delete: delete email
            if (Input.GetKeyDown(KeyCode.Delete))
            {
                DebugLogger.LogInput("Delete", "Delete email");
                _mailWindow.OnDeleteMail();
            }

            // I: inbox filter
            if (Input.GetKeyDown(KeyCode.I))
            {
                DebugLogger.LogInput("I", "Show inbox");
                _mailWindow.OnShowInbox();
                _mailIndex = -1;
                _emailReview.Reset();
                ScreenReader.Say(Loc.Get("mail_filter_inbox"));
            }

            // O: outbox filter
            if (Input.GetKeyDown(KeyCode.O))
            {
                DebugLogger.LogInput("O", "Show outbox");
                _mailWindow.OnShowOutbox();
                _mailIndex = -1;
                _emailReview.Reset();
                ScreenReader.Say(Loc.Get("mail_filter_outbox"));
            }

            // A: announce attachment (with filename)
            if (Input.GetKeyDown(KeyCode.A) && !shift)
            {
                AnnounceAttachment();
            }

            // Shift+A: download attachment
            if (Input.GetKeyDown(KeyCode.A) && shift)
            {
                DownloadAttachment();
            }

            // F2: re-read current email
            if (Input.GetKeyDown(KeyCode.F2))
            {
                AnnounceCurrentEmail();
            }
        }

        private static void SelectAndAnnounceMail(int index, int count)
        {
            var data = _mailWindow.mainListAdapter.Data;
            if (index < 0 || index >= count) return;

            var item = data[index];

            // Select the mail via the public string overload
            _mailWindow.OnClickMail(item.ID);
            _messageIndex = 0;

            string subject = MailText(item.subject);
            string sender = MailText(item.address);
            string announcement = Loc.Get(item.isUnread ? "mail_item_unread" : "mail_item", subject, sender);

            // Add message count and first message body
            var selectedMail = GetSelectedMail();
            if (selectedMail != null)
            {
                int msgCount = selectedMail.messages?.Count ?? 0;
                if (msgCount > 1)
                    announcement += ". " + Loc.Get("mail_message_count", msgCount);

                // Read first message body (newest = last in list, displayed first)
                string body = InitializeEmailReview(selectedMail, 0);
                if (!string.IsNullOrEmpty(body))
                    announcement += ". " + body;
            }

            DebugLogger.Log(LogCategory.Handler, "Mail",
                $"Mail {index + 1}/{count}: {subject} from {sender}");
            ScreenReader.Say(announcement);
        }

        #endregion

        #region Email Review Mode

        /// <summary>
        /// Initializes the email review helper with the body of the specified message.
        /// </summary>
        private static string InitializeEmailReview(Mail mail, int displayIndex)
        {
            string body = GetMessageBody(mail, displayIndex);
            if (!string.IsNullOrEmpty(body))
            {
                _emailReview.SetContent(body);
                DebugLogger.Log(LogCategory.Handler, "Mail",
                    $"Review initialized: {_emailReview.LineCount} lines");
            }
            else
            {
                _emailReview.Reset();
            }
            return body;
        }

        /// <summary>
        /// Handles Ctrl+Up: navigate up one line in email body.
        /// </summary>
        private static void HandleReviewLineUp()
        {
            if (!_emailReview.IsActive)
            {
                // Initialize from current message if not yet active
                var mail = GetSelectedMail();
                if (mail != null)
                {
                    InitializeEmailReview(mail, _messageIndex);
                    if (_emailReview.IsActive)
                    {
                        _emailReview.GoToLine(0);
                        string line = _emailReview.GetCurrentLineText();
                        string text = string.IsNullOrEmpty(line)
                            ? Loc.Get("mail_review_blank") : line;
                        DebugLogger.Log(LogCategory.Handler, "Mail", $"Review line 1/{_emailReview.LineCount}");
                        ScreenReader.Say(text);
                    }
                }
                return;
            }

            string result = _emailReview.LineUp();
            if (result == null)
            {
                ScreenReader.Say(Loc.Get("mail_review_top"));
            }
            else
            {
                string text = string.IsNullOrEmpty(result)
                    ? Loc.Get("mail_review_blank") : result;
                DebugLogger.Log(LogCategory.Handler, "Mail",
                    $"Review line {_emailReview.LineIndex + 1}/{_emailReview.LineCount}");
                ScreenReader.Say(text);
            }
        }

        /// <summary>
        /// Handles Ctrl+Down: navigate down one line in email body.
        /// </summary>
        private static void HandleReviewLineDown()
        {
            if (!_emailReview.IsActive)
            {
                // Initialize from current message if not yet active
                var mail = GetSelectedMail();
                if (mail != null)
                {
                    InitializeEmailReview(mail, _messageIndex);
                    if (_emailReview.IsActive)
                    {
                        _emailReview.GoToLine(0);
                        string line = _emailReview.GetCurrentLineText();
                        string text = string.IsNullOrEmpty(line)
                            ? Loc.Get("mail_review_blank") : line;
                        DebugLogger.Log(LogCategory.Handler, "Mail", $"Review line 1/{_emailReview.LineCount}");
                        ScreenReader.Say(text);
                    }
                }
                return;
            }

            string result = _emailReview.LineDown();
            if (result == null)
            {
                ScreenReader.Say(Loc.Get("mail_review_bottom"));
            }
            else
            {
                string text = string.IsNullOrEmpty(result)
                    ? Loc.Get("mail_review_blank") : result;
                DebugLogger.Log(LogCategory.Handler, "Mail",
                    $"Review line {_emailReview.LineIndex + 1}/{_emailReview.LineCount}");
                ScreenReader.Say(text);
            }
        }

        /// <summary>
        /// Handles Ctrl+Left: navigate to previous word in current line.
        /// </summary>
        private static void HandleReviewWordLeft()
        {
            string result = _emailReview.WordLeft();
            if (result == null)
            {
                ScreenReader.Say(Loc.Get("mail_review_beginning"));
            }
            else if (result == "")
            {
                ScreenReader.Say(Loc.Get("mail_review_blank"));
            }
            else
            {
                ScreenReader.Say(result);
            }
        }

        /// <summary>
        /// Handles Ctrl+Right: navigate to next word in current line.
        /// </summary>
        private static void HandleReviewWordRight()
        {
            string result = _emailReview.WordRight();
            if (result == null)
            {
                ScreenReader.Say(Loc.Get("mail_review_end"));
            }
            else if (result == "")
            {
                ScreenReader.Say(Loc.Get("mail_review_blank"));
            }
            else
            {
                ScreenReader.Say(result);
            }
        }

        /// <summary>
        /// Handles Ctrl+Shift+Left and Ctrl+Shift+Right: move by character in the current line.
        /// </summary>
        private static void HandleReviewCharacter(bool left)
        {
            string result = left ? _emailReview.CharacterLeft() : _emailReview.CharacterRight();
            if (result == null)
                ScreenReader.Say(Loc.Get(left ? "mail_review_beginning" : "mail_review_end"));
            else
                ScreenReader.Say(result.Length == 0 ? Loc.Get("mail_review_blank") : result);
        }

        /// <summary>
        /// Handles Ctrl+Shift+C: copy current word or line from email review.
        /// </summary>
        private static void HandleReviewCopy()
        {
            string text = _emailReview.CopyText();
            if (text == null)
            {
                ScreenReader.Say(Loc.Get("mail_review_nothing_to_copy"));
                return;
            }

            GUIUtility.systemCopyBuffer = text;
            DebugLogger.Log(LogCategory.Handler, "Mail", $"Copied: {text}");
            ScreenReader.Say(Loc.Get("mail_review_copied", text));
        }

        #endregion

        #region Thread Navigation

        /// <summary>
        /// Navigates messages within a mail thread.
        /// Messages are stored oldest-first, displayed newest-first.
        /// </summary>
        private static void NavigateThread(int direction)
        {
            var mail = GetSelectedMail();
            if (mail == null || mail.messages == null || mail.messages.Count <= 1)
            {
                ScreenReader.Say(Loc.Get("mail_no_thread"));
                return;
            }

            int msgCount = mail.messages.Count;
            int newIndex = _messageIndex + direction;

            if (newIndex < 0)
            {
                ScreenReader.Say(Loc.Get("mail_thread_top"));
                return;
            }
            if (newIndex >= msgCount)
            {
                ScreenReader.Say(Loc.Get("mail_thread_bottom"));
                return;
            }

            _messageIndex = newIndex;

            // Display index: messages stored oldest-first, we show newest-first
            // So display index 0 = messages[count-1], display index 1 = messages[count-2]
            int storeIndex = msgCount - 1 - _messageIndex;

            var msg = mail.messages[storeIndex];
            string sender = msg.isSending ? AccountLabel() : MailText(mail.otherMail);
            string body = InitializeEmailReview(mail, _messageIndex);

            string announcement = Loc.Get("mail_thread_message",
                _messageIndex + 1, msgCount, sender, body);

            DebugLogger.Log(LogCategory.Handler, "Mail",
                $"Thread message {_messageIndex + 1}/{msgCount} from {sender}");
            ScreenReader.Say(announcement);
        }

        /// <summary>
        /// Gets the body of a message at display index (0 = newest).
        /// </summary>
        private static string GetMessageBody(Mail mail, int displayIndex)
        {
            if (mail?.messages == null || mail.messages.Count == 0) return "";
            int storeIndex = mail.messages.Count - 1 - displayIndex;
            if (storeIndex < 0 || storeIndex >= mail.messages.Count) return "";

            // The game masks the rendered message. Its backing model still
            // contains the original addresses, including in earlier replies.
            return StripHtml(MailText(mail.messages[storeIndex].mensaje));
        }

        #endregion

        #region Attachment Info

        /// <summary>
        /// Announces attachment info for the current message, including filename.
        /// Deserializes serialAttach JSON to get the filename.
        /// </summary>
        private static void AnnounceAttachment()
        {
            var mail = GetSelectedMail();
            if (mail == null || mail.messages == null || mail.messages.Count == 0)
            {
                ScreenReader.Say(Loc.Get("mail_no_attachment"));
                return;
            }

            int storeIndex = mail.messages.Count - 1 - _messageIndex;
            if (storeIndex < 0 || storeIndex >= mail.messages.Count)
            {
                ScreenReader.Say(Loc.Get("mail_no_attachment"));
                return;
            }

            string serialAttach = mail.messages[storeIndex].serialAttach;
            if (string.IsNullOrEmpty(serialAttach))
            {
                ScreenReader.Say(Loc.Get("mail_no_attachment"));
                DebugLogger.LogInput("A", "Attachment: none");
                return;
            }

            // Deserialize to get filename
            try
            {
                var attachFile = JsonConvert.DeserializeObject<FileSystem.Archivo>(serialAttach);
                string filename = attachFile?.nombre ?? "Unknown";
                ScreenReader.Say(Loc.Get("mail_attachment_name", filename));
                DebugLogger.LogInput("A", $"Attachment: {filename}");
            }
            catch (Exception ex)
            {
                // Fallback to generic message if deserialization fails
                ScreenReader.Say(Loc.Get("mail_has_attachment"));
                DebugLogger.Log(LogCategory.Handler, "Mail", $"Attachment deserialize error: {ex.Message}");
            }
        }

        /// <summary>
        /// Downloads the attachment from the current message.
        /// Finds the MailAttachment component in the reply objects and calls OnDownloadAttach.
        /// </summary>
        private static void DownloadAttachment()
        {
            var mail = GetSelectedMail();
            if (mail == null || mail.messages == null || mail.messages.Count == 0)
            {
                ScreenReader.Say(Loc.Get("mail_no_attachment"));
                return;
            }

            int storeIndex = mail.messages.Count - 1 - _messageIndex;
            if (storeIndex < 0 || storeIndex >= mail.messages.Count)
            {
                ScreenReader.Say(Loc.Get("mail_no_attachment"));
                return;
            }

            string serialAttach = mail.messages[storeIndex].serialAttach;
            if (string.IsNullOrEmpty(serialAttach))
            {
                ScreenReader.Say(Loc.Get("mail_no_attachment"));
                return;
            }

            // Find the MailAttachment component in replyObjects
            try
            {
                var replyObjects = _replyObjectsField?.GetValue(_mailWindow) as List<GameObject>;
                if (replyObjects == null || replyObjects.Count == 0)
                {
                    ScreenReader.Say(Loc.Get("mail_no_attachment"));
                    DebugLogger.Log(LogCategory.Handler, "Mail", "Download: no reply objects");
                    return;
                }

                // replyObjects contains message GOs alternating with separators
                // For display index N: GO is at replyObjects[N * 2]
                int replyIndex = _messageIndex * 2;
                if (replyIndex >= replyObjects.Count)
                {
                    ScreenReader.Say(Loc.Get("mail_no_attachment"));
                    DebugLogger.Log(LogCategory.Handler, "Mail",
                        $"Download: replyIndex {replyIndex} out of range ({replyObjects.Count})");
                    return;
                }

                var messageGO = replyObjects[replyIndex];
                var mailAttach = messageGO.GetComponentInChildren<MailAttachment>(true);
                if (mailAttach == null)
                {
                    ScreenReader.Say(Loc.Get("mail_no_attachment"));
                    DebugLogger.Log(LogCategory.Handler, "Mail", "Download: no MailAttachment component");
                    return;
                }

                DebugLogger.LogInput("Shift+A", $"Downloading: {mailAttach.nombre?.text}");
                ScreenReader.Say(Loc.Get("mail_attachment_downloading", mailAttach.nombre?.text ?? "file"));
                _mailWindow.OnDownloadAttach(mailAttach);
            }
            catch (Exception ex)
            {
                ScreenReader.Say(Loc.Get("mail_no_attachment"));
                DebugLogger.Log(LogCategory.Handler, "Mail", $"Download error: {ex.Message}");
            }
        }

        #endregion

        #region Re-read Email

        /// <summary>
        /// Re-reads the current email: subject, sender, message count and text.
        /// </summary>
        private static void AnnounceCurrentEmail()
        {
            var mail = GetSelectedMail();
            if (mail == null)
            {
                ScreenReader.Say(Loc.Get("mail_no_selection"));
                return;
            }

            string subject = MailText(_mailWindow.readSubject?.text);
            string sender = MailText(_mailWindow.readAddress?.text);
            int msgCount = mail.messages?.Count ?? 0;

            string announcement = Loc.Get("mail_reread", subject, sender, msgCount);
            string body = GetMessageBody(mail, _messageIndex);
            if (body.Length > 0) announcement += ". " + body;
            DebugLogger.LogInput("F2", $"Re-read: {subject} from {sender}, {msgCount} messages");
            ScreenReader.Say(announcement);
        }

        #endregion

        #region Helpers

        private static bool IsMainPanelActive()
        {
            if (_mailWindow == null) return false;
            var panels = _mailWindow.panelsMail;
            return panels != null && panels.Count > 0 && panels[0].activeInHierarchy;
        }

        private static bool IsWritePanelActive()
        {
            if (_mailWindow == null) return false;
            var panels = _mailWindow.panelsMail;
            return panels != null && panels.Count > 1 && panels[1].activeInHierarchy;
        }

        /// <summary>
        /// Gets the currently selected Mail via reflection.
        /// </summary>
        private static Mail GetSelectedMail()
        {
            if (_mailWindow == null || _selectedMailField == null) return null;
            try
            {
                return _selectedMailField.GetValue(_mailWindow) as Mail;
            }
            catch
            {
                return null;
            }
        }

        private static void StreamingModeChanged()
        {
            _emailReview.Reset();
            UIFocusHandler.ClearNotifications();
        }

        private static string AccountLabel() => Util.OS.IsStreamingMode(Util.OS.StreamingMode.EMAIL)
            ? Loc.Get("hidden_value") : _mailWindow.titleMail?.text ?? Loc.Get("hidden_value");

        private static string MailText(string text) => string.IsNullOrEmpty(text)
            ? string.Empty : ScreenReader.MaskHiddenValues(text.CensorAddress());

        /// <summary>
        /// Checks if any TMP_InputField is currently focused.
        /// </summary>
        private static bool IsAnyInputFocused()
        {
            var selected = UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject;
            if (selected == null) return false;
            var input = selected.GetComponent<TMP_InputField>();
            return input != null && input.isFocused;
        }

        /// <summary>
        /// Strips HTML tags from a string.
        /// </summary>
        private static string StripHtml(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return Regex.Replace(text, "<.*?>", "").Trim();
        }

        #endregion
    }
}
