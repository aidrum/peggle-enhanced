using System;
using System.Runtime.InteropServices;

namespace Sexy
{
    /// <summary>
    /// Port addition: the libopenmpt C API, for the PC games' tracker music (.mo3). The library ships next to
    /// the game (natives/libopenmpt, see distribution/build_libopenmpt.sh); iOS links it statically, so its
    /// functions are imported from "__Internal" there. Where the library can't be loaded, Available is false
    /// and the game keeps its streamed music.
    /// </summary>
    public static class OpenMpt
    {
        public const int SAMPLE_RATE = 44100;

        private const int RENDER_INTERPOLATIONFILTER_LENGTH = 3;

        private static readonly bool sInternal = OperatingSystem.IsIOS() || OperatingSystem.IsTvOS();

        private static int sAvailable = -1;

        private static readonly object sLock = new object();

        /// <summary>Whether libopenmpt could be loaded (checked once).</summary>
        public static bool Available
        {
            get
            {
                if (sAvailable < 0)
                {
                    lock (sLock)
                    {
                        if (sAvailable < 0)
                        {
                            try
                            {
                                uint aVersion = sInternal ? Internal.openmpt_get_library_version() : Lib.openmpt_get_library_version();
                                IntPtr aFeatures = sInternal ? Internal.openmpt_get_string("library_features") : Lib.openmpt_get_string("library_features");
                                string aFeatureText;
                                try { aFeatureText = Marshal.PtrToStringUTF8(aFeatures) ?? ""; }
                                finally
                                {
                                    if (sInternal) Internal.openmpt_free_string(aFeatures); else Lib.openmpt_free_string(aFeatures);
                                }
                                // A module can load successfully with all its compressed samples missing.
                                // Require both codecs before offering PC Music, rather than playing silence.
                                if ((!aFeatureText.Contains("+MPG123") && !aFeatureText.Contains("+MINIMP3") && !aFeatureText.Contains("+MF"))
                                    || (!aFeatureText.Contains("+VORBIS") && !aFeatureText.Contains("+STBVORBIS")))
                                {
                                    throw new NotSupportedException("MO3 sample decoders are missing: " + aFeatureText);
                                }
                                Debug.Log(string.Format("libopenmpt {0}.{1}.{2}: {3}", aVersion >> 24, (aVersion >> 16) & 0xff, aVersion & 0xffff, aFeatureText));
                                sAvailable = 1;
                            }
                            catch (Exception e)
                            {
                                Debug.Log(DebugType.Warn, "libopenmpt unavailable: " + e.Message);
                                sAvailable = 0;
                            }
                        }
                    }
                }
                return sAvailable == 1;
            }
        }

        /// <summary>Loads a module from memory (IntPtr.Zero on failure).</summary>
        public static IntPtr Create(byte[] theData)
        {
            IntPtr aMod = sInternal
                ? Internal.openmpt_module_create_from_memory2(theData, (UIntPtr)theData.Length, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, out _, IntPtr.Zero, IntPtr.Zero)
                : Lib.openmpt_module_create_from_memory2(theData, (UIntPtr)theData.Length, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, out _, IntPtr.Zero, IntPtr.Zero);
            if (aMod == IntPtr.Zero)
            {
                return aMod;
            }
            // BASS, which the PC games played their modules with, mixes MOD music with linear interpolation by default.
            SetRenderParam(aMod, RENDER_INTERPOLATIONFILTER_LENGTH, 2);
            return aMod;
        }

        public static void Destroy(IntPtr theMod)
        {
            if (sInternal) Internal.openmpt_module_destroy(theMod); else Lib.openmpt_module_destroy(theMod);
        }

        /// <summary>-1 loops for ever (following the module's own jumps), 0 plays through once.</summary>
        public static void SetRepeatCount(IntPtr theMod, int theCount)
        {
            if (sInternal) Internal.openmpt_module_set_repeat_count(theMod, theCount); else Lib.openmpt_module_set_repeat_count(theMod, theCount);
        }

        private static void SetRenderParam(IntPtr theMod, int theParam, int theValue)
        {
            if (sInternal) Internal.openmpt_module_set_render_param(theMod, theParam, theValue); else Lib.openmpt_module_set_render_param(theMod, theParam, theValue);
        }

        /// <summary>Jumps to theRow of theOrder (playing notes are cut, as BASS_MusicPlayEx's position reset did).</summary>
        public static void SetPosition(IntPtr theMod, int theOrder, int theRow)
        {
            if (sInternal) Internal.openmpt_module_set_position_order_row(theMod, theOrder, theRow); else Lib.openmpt_module_set_position_order_row(theMod, theOrder, theRow);
        }

        public static int GetCurrentOrder(IntPtr theMod)
        {
            return sInternal ? Internal.openmpt_module_get_current_order(theMod) : Lib.openmpt_module_get_current_order(theMod);
        }

        public static int GetCurrentRow(IntPtr theMod)
        {
            return sInternal ? Internal.openmpt_module_get_current_row(theMod) : Lib.openmpt_module_get_current_row(theMod);
        }

        public static int GetNumOrders(IntPtr theMod)
        {
            return sInternal ? Internal.openmpt_module_get_num_orders(theMod) : Lib.openmpt_module_get_num_orders(theMod);
        }

        /// <summary>Renders theFrames frames of float stereo at SAMPLE_RATE into theBuffer from theOffset (floats); returns the frames rendered (0 at the end).</summary>
        public static unsafe int Read(IntPtr theMod, float[] theBuffer, int theOffset, int theFrames)
        {
            fixed (float* aPtr = &theBuffer[theOffset])
            {
                UIntPtr aRead = sInternal
                    ? Internal.openmpt_module_read_interleaved_float_stereo(theMod, SAMPLE_RATE, (UIntPtr)theFrames, (IntPtr)aPtr)
                    : Lib.openmpt_module_read_interleaved_float_stereo(theMod, SAMPLE_RATE, (UIntPtr)theFrames, (IntPtr)aPtr);
                return (int)aRead;
            }
        }

        private static class Lib
        {
            private const string LIB = "libopenmpt";

            [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
            public static extern uint openmpt_get_library_version();

            [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
            public static extern IntPtr openmpt_get_string([MarshalAs(UnmanagedType.LPUTF8Str)] string key);

            [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
            public static extern void openmpt_free_string(IntPtr value);

            [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
            public static extern IntPtr openmpt_module_create_from_memory2(byte[] data, UIntPtr size, IntPtr logfunc, IntPtr loguser, IntPtr errfunc, IntPtr erruser, out int error, IntPtr errorMessage, IntPtr ctls);

            [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
            public static extern void openmpt_module_destroy(IntPtr mod);

            [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
            public static extern int openmpt_module_set_repeat_count(IntPtr mod, int count);

            [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
            public static extern int openmpt_module_set_render_param(IntPtr mod, int param, int value);

            [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
            public static extern double openmpt_module_set_position_order_row(IntPtr mod, int order, int row);

            [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
            public static extern int openmpt_module_get_current_order(IntPtr mod);

            [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
            public static extern int openmpt_module_get_current_row(IntPtr mod);

            [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
            public static extern int openmpt_module_get_num_orders(IntPtr mod);

            [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
            public static extern UIntPtr openmpt_module_read_interleaved_float_stereo(IntPtr mod, int samplerate, UIntPtr count, IntPtr interleaved);
        }

        /// <summary>The same functions, statically linked into the iOS app.</summary>
        private static class Internal
        {
            private const string LIB = "__Internal";

            [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
            public static extern uint openmpt_get_library_version();

            [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
            public static extern IntPtr openmpt_get_string([MarshalAs(UnmanagedType.LPUTF8Str)] string key);

            [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
            public static extern void openmpt_free_string(IntPtr value);

            [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
            public static extern IntPtr openmpt_module_create_from_memory2(byte[] data, UIntPtr size, IntPtr logfunc, IntPtr loguser, IntPtr errfunc, IntPtr erruser, out int error, IntPtr errorMessage, IntPtr ctls);

            [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
            public static extern void openmpt_module_destroy(IntPtr mod);

            [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
            public static extern int openmpt_module_set_repeat_count(IntPtr mod, int count);

            [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
            public static extern int openmpt_module_set_render_param(IntPtr mod, int param, int value);

            [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
            public static extern double openmpt_module_set_position_order_row(IntPtr mod, int order, int row);

            [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
            public static extern int openmpt_module_get_current_order(IntPtr mod);

            [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
            public static extern int openmpt_module_get_current_row(IntPtr mod);

            [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
            public static extern int openmpt_module_get_num_orders(IntPtr mod);

            [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
            public static extern UIntPtr openmpt_module_read_interleaved_float_stereo(IntPtr mod, int samplerate, UIntPtr count, IntPtr interleaved);
        }
    }
}
