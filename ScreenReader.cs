using System;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using MelonLoader;
using Features = GreyHaccess.PrismNative.Features;
using Result = GreyHaccess.PrismNative.Result;

namespace GreyHaccess
{
    /// <summary>Speech and braille for the game through an owned Prism backend.</summary>
    public static class ScreenReader
    {
        private static readonly object Gate = new object();
        // Keep the unmanaged callback alive until the context and its poll thread are gone.
        private static readonly PrismNative.AvailabilityCallback AvailabilityChanged = OnAvailabilityChanged;
        private static IntPtr _context, _backend;
        private static Features _features;
        private static int _refreshPending;
        private static DateTime _retryAfter;
        /// <summary>The selected Prism device, or null until one is available.</summary>
        public static string BackendName { get; private set; }

        /// <summary>True when Prism has selected a usable output device.</summary>
        public static bool IsAvailable
        {
            get { lock (Gate) return _backend != IntPtr.Zero; }
        }

        // Restrict removal to formatting tags. A comparison like "a < b and c > d"
        // or a literal <filename> is meaningful in a terminal.
        private static readonly Regex Formatting = new Regex(
            @"</?(?:b|i|u|s|br|p|div|span|font|size|color|mark|link|sprite|align|alpha|cspace|font-weight|indent|line-height|line-indent|margin|mspace|nobr|noparse|pos|rotate|space|style|sub|sup|voffset|width)(?=[=\s>/])[^<>\r\n]*>|<#[0-9a-f]{3,8}>",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex LineBreak = new Regex(@"<br\s*/?>",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex _masked = new Regex(
            @"<mark=#(?:534D4aFf|431D4aFf|2310AaFf|33683AFf)>[^<]*</mark>",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        internal static string PlainText(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            if (text.IndexOf('<') < 0) return text;
            text = MaskHiddenValues(text);
            return Formatting.Replace(LineBreak.Replace(text, "\n"), string.Empty);
        }

        // Keep literal input intact while removing game-marked private spans.
        internal static string MaskHiddenValues(string text) =>
            _masked.Replace(text, Loc.Get("hidden_value"));

        // Invoked on Prism's worker. Never call Unity, log, lock or dispose from here.
        private static void OnAvailabilityChanged(IntPtr userData, ulong backendId, IntPtr name, byte available)
        {
            Interlocked.Exchange(ref _refreshPending, 1);
        }

        /// <summary>Start Prism once. The existing screen reader takes priority over standalone voices.</summary>
        public static void Initialize() => InitializeWithRegistry(IntPtr.Zero);

        // A null registry selects Prism's built-in providers. Prism retains an
        // explicitly supplied registry for the lifetime of the context.
        internal static void InitializeWithRegistry(IntPtr registry)
        {
            lock (Gate)
            {
                if (_context != IntPtr.Zero) return;
                try
                {
                    var config = PrismNative.prism_config_init();
                    if (config.Version != 3)
                        throw new NotSupportedException($"Expected Prism config version 3, found {config.Version}.");
                    config.Registry = registry;
                    config.AvailabilityCallback = Marshal.GetFunctionPointerForDelegate(AvailabilityChanged);
                    _context = PrismNative.prism_init(ref config);
                    if (_context == IntPtr.Zero)
                    {
                        MelonLogger.Error("Prism initialization failed. Press Ctrl+F11 to try again.");
                        return;
                    }
                    SelectBackend();
                }
                catch (Exception ex) { NativeFailure(ex); }
            }
        }

        private static bool SelectBackend()
        {
            Interlocked.Exchange(ref _refreshPending, 0);
            ReleaseBackend();
            _backend = PrismNative.prism_registry_create_best(_context);
            if (_backend != IntPtr.Zero)
            {
                _features = PrismNative.prism_backend_get_features(_backend);
                if ((_features & (Features.Output | Features.Speak | Features.Braille)) != 0)
                {
                    BackendName = PrismNative.Name(_backend);
                    MelonLogger.Msg($"Prism output device: {BackendName} (features 0x{(ulong)_features:X})");
                    return true;
                }
                ReleaseBackend();
            }
            _retryAfter = DateTime.UtcNow.AddSeconds(5);
            MelonLogger.Warning("Prism has no available output device. Will retry on subsequent announcements.");
            return false;
        }

        /// <summary>Force a fresh device selection, even if a fallback is working.</summary>
        internal static void Redetect()
        {
            lock (Gate)
            {
                if (_context == IntPtr.Zero) Initialize();
                else Interlocked.Exchange(ref _refreshPending, 1);
                try
                {
                    if (EnsureBackend()) Say(Loc.Get("reader_active", BackendName));
                }
                catch (Exception ex) { NativeFailure(ex); }
            }
        }

        private static bool EnsureBackend()
        {
            if (_context == IntPtr.Zero) return false;
            if (Volatile.Read(ref _refreshPending) != 0) return SelectBackend();
            return _backend != IntPtr.Zero || (DateTime.UtcNow >= _retryAfter && SelectBackend());
        }

        /// <summary>Announce game text after removing its presentation markup.</summary>
        public static void Say(string text, bool interrupt = true)
        {
            if (!string.IsNullOrEmpty(text)) SayPlain(PlainText(text), interrupt);
        }

        /// <summary>Reads literal editor text without treating angle brackets as markup.</summary>
        internal static void SayPlain(string text, bool interrupt = true, bool logText = true)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (logText) DebugLogger.LogScreenReader(text);
            lock (Gate)
            {
                try
                {
                    if (!EnsureBackend()) return;
                    byte[] message = PrismNative.Encode(text);
                    Result result = Send(message, interrupt);
                    if (Disconnected(result))
                    {
                        // A restarted reader requires a fresh native connection. Retry the
                        // failed announcement exactly once with the same interrupt flag.
                        if (!SelectBackend()) return;
                        result = Send(message, interrupt);
                    }
                    if (result == Result.Ok) return;
                    MelonLogger.Warning($"Prism output failed on {BackendName} ({result}).");
                    ReleaseBackend();
                    _retryAfter = DateTime.UtcNow.AddSeconds(5);
                }
                catch (Exception ex) { NativeFailure(ex); }
            }
        }

        private static bool Disconnected(Result result) => result == Result.BackendUnavailable ||
            result == Result.NotInitialized || result == Result.SpeakFailure || result == Result.UndefinedState;

        private static Result Send(byte[] text, bool interrupt)
        {
            // Output includes braille on readers offering it. A backend can expose
            // speech or braille alone without implementing the combined operation.
            if ((_features & Features.Output) != 0)
            {
                var result = PrismNative.prism_backend_output(_backend, text, interrupt);
                if (result != Result.NotImplemented) return result;
                _features &= ~Features.Output;
            }
            Result speech = Result.NotImplemented;
            if ((_features & Features.Speak) != 0)
                speech = PrismNative.prism_backend_speak(_backend, text, interrupt);
            if (speech == Result.UndefinedState || (_features & Features.Braille) == 0) return speech;

            var braille = PrismNative.prism_backend_braille(_backend, text);
            // Match Prism's output semantics. Retrying a partially delivered
            // announcement would repeat it for users of the working channel.
            if (speech == Result.Ok || braille == Result.Ok) return Result.Ok;
            return speech != Result.NotImplemented ? speech : braille;
        }

        /// <summary>Request that the backend queue this message after current speech.</summary>
        public static void SayQueued(string text) => Say(text, false);

        /// <summary>
        /// Spells text: each piece is its own utterance, as when a screen reader spells, so
        /// single letters are read as letters. Braille shows the whole text once. A device
        /// without separate speech and braille gets the pieces as one message.
        /// </summary>
        internal static void Spell(System.Collections.Generic.IList<string> pieces, string whole)
        {
            if (pieces == null || pieces.Count == 0) return;
            string joined = string.Join(" ", pieces);
            DebugLogger.LogScreenReader(joined);
            lock (Gate)
            {
                try
                {
                    if (EnsureBackend() && (_features & Features.Speak) != 0)
                    {
                        Result result = PrismNative.prism_backend_speak(_backend, PrismNative.Encode(pieces[0]), true);
                        if (Disconnected(result) && SelectBackend() && (_features & Features.Speak) != 0)
                            result = PrismNative.prism_backend_speak(_backend, PrismNative.Encode(pieces[0]), true);
                        if (result == Result.Ok)
                        {
                            for (int i = 1; i < pieces.Count && result == Result.Ok; i++)
                                result = PrismNative.prism_backend_speak(_backend, PrismNative.Encode(pieces[i]), false);
                            if ((_features & Features.Braille) != 0)
                                PrismNative.prism_backend_braille(_backend, PrismNative.Encode(whole));
                            if (result == Result.Ok) return;
                            MelonLogger.Warning($"Prism stopped spelling on {BackendName} ({result}).");
                            return;
                        }
                    }
                }
                catch (Exception ex)
                {
                    NativeFailure(ex);
                    return;
                }
            }
            SayPlain(joined, true, false);
        }

        /// <summary>Silence the active reader without starting a new device.</summary>
        public static void Stop()
        {
            lock (Gate)
            {
                if (_backend == IntPtr.Zero || (_features & Features.Stop) == 0) return;
                try
                {
                    Result result = PrismNative.prism_backend_stop(_backend);
                    if (result == Result.Ok || result == Result.NotSpeaking) return;
                    if (Disconnected(result)) Interlocked.Exchange(ref _refreshPending, 1);
                    MelonLogger.Warning($"Prism stop failed on {BackendName} ({result}).");
                }
                catch (Exception ex) { NativeFailure(ex); }
            }
        }

        private static void NativeFailure(Exception ex)
        {
            MelonLogger.Error($"Prism unavailable. Place the supplied Windows x64 prism.dll next to Grey Hack.exe. {ex.Message}");
            Shutdown();
        }

        private static void ReleaseBackend()
        {
            IntPtr device = _backend;
            _backend = IntPtr.Zero;
            BackendName = null;
            _features = 0;
            if (device != IntPtr.Zero) PrismNative.prism_backend_free(device);
        }

        /// <summary>Free the selected backend before shutting down its context and monitor.</summary>
        public static void Shutdown()
        {
            lock (Gate)
            {
                IntPtr context = _context;
                _context = IntPtr.Zero;
                try { ReleaseBackend(); }
                catch (Exception ex) { MelonLogger.Warning($"Prism device cleanup failed. {ex.Message}"); }
                try { if (context != IntPtr.Zero) PrismNative.prism_shutdown(context); }
                catch (Exception ex) { MelonLogger.Warning($"Prism shutdown failed. {ex.Message}"); }
                Interlocked.Exchange(ref _refreshPending, 0);
            }
        }
    }
}
