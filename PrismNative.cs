using System;
using System.Runtime.InteropServices;
using System.Text;

namespace GreyHaccess
{
    /// <summary>Windows x64 Prism 0.17.3 C API. Handles are owned by ScreenReader.</summary>
    internal static class PrismNative
    {
        private const string Library = "prism.dll";

        // PrismError values used by the output and recovery paths in this mod.
        internal enum Result
        {
            Ok = 0,
            NotInitialized = 1,
            NotImplemented = 3,
            SpeakFailure = 6,
            NotSpeaking = 10,
            BackendUnavailable = 16,
            UndefinedState = 20
        }

        [Flags]
        internal enum Features : ulong
        {
            Speak = 1UL << 2,
            Braille = 1UL << 4,
            Output = 1UL << 5,
            Stop = 1UL << 7
        }

        // Match include/prism.h exactly. C bool occupies one byte.
        [StructLayout(LayoutKind.Sequential)]
        internal struct Config
        {
            internal byte Version;
            internal IntPtr Registry;
            internal IntPtr AvailabilityCallback;
            internal IntPtr UserData;
            internal uint PollIntervalMs;
            internal uint DebounceSamples;
            internal uint BackoffMaxMs;
            internal byte AutoPowerManage;
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate void AvailabilityCallback(IntPtr userData, ulong backendId, IntPtr name, byte available);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        internal static extern Config prism_config_init();

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        internal static extern IntPtr prism_init(ref Config config);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        internal static extern void prism_shutdown(IntPtr context);

        // create_best returns an initialized, caller-owned instance.
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        internal static extern IntPtr prism_registry_create_best(IntPtr context);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        internal static extern void prism_backend_free(IntPtr backend);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        internal static extern IntPtr prism_backend_name(IntPtr backend);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        internal static extern Features prism_backend_get_features(IntPtr backend);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        internal static extern Result prism_backend_output(IntPtr backend, byte[] text,
            [MarshalAs(UnmanagedType.I1)] bool interrupt);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        internal static extern Result prism_backend_speak(IntPtr backend, byte[] text,
            [MarshalAs(UnmanagedType.I1)] bool interrupt);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        internal static extern Result prism_backend_braille(IntPtr backend, byte[] text);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        internal static extern Result prism_backend_stop(IntPtr backend);

        // net472 has no Marshal.PtrToStringUTF8. Prism owns this string.
        internal static string Name(IntPtr backend)
        {
            IntPtr name = prism_backend_name(backend);
            if (name == IntPtr.Zero) return "Unknown";
            int length = 0;
            while (Marshal.ReadByte(name, length) != 0) length++;
            var bytes = new byte[length];
            Marshal.Copy(name, bytes, 0, length);
            return Encoding.UTF8.GetString(bytes);
        }

        internal static byte[] Encode(string text)
        {
            // A literal NUL inside a document must not truncate the rest of the line.
            if (text.IndexOf('\0') >= 0) text = text.Replace('\0', ' ');
            var bytes = new byte[Encoding.UTF8.GetByteCount(text) + 1];
            Encoding.UTF8.GetBytes(text, 0, text.Length, bytes, 0);
            return bytes;
        }
    }
}
