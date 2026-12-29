using System;
using System.Runtime.InteropServices;

namespace Sexy
{
    /// <summary>
    /// Port addition: the dav1d C API (VideoLAN's AV1 decoder, natives/dav1d, see distribution/build_dav1d.sh), for
    /// the Console edition's intro video. iOS links it statically, so its functions come from "__Internal" there.
    /// The structs are opaque blocks here, read at the offsets dav1d 1.x's headers give (pointer-size dependent);
    /// Available is false where the library can't be loaded, and the video is skipped.
    /// </summary>
    internal static class Dav1d
    {
        private static readonly bool sInternal = OperatingSystem.IsIOS() || OperatingSystem.IsTvOS();

        /// <summary>DAV1D_ERR(EAGAIN): -EAGAIN, which is 35 on Apple systems and 11 elsewhere (MSVC included).</summary>
        public static readonly int EAGAIN = OperatingSystem.IsMacOS() || OperatingSystem.IsIOS() || OperatingSystem.IsTvOS() ? -35 : -11;

        /// <summary>Room for Dav1dSettings, Dav1dData and Dav1dPicture (all much smaller).</summary>
        public const int STRUCT_BYTES = 1024;

        private static int sAvailable = -1;

        private static readonly object sLock = new object();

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
                                IntPtr aVersion = sInternal ? Internal.dav1d_version() : Lib.dav1d_version();
                                uint anApi = sInternal ? Internal.dav1d_version_api() : Lib.dav1d_version_api();
                                // (The API major version, bits 16-23, is 7 for dav1d 1.x: the layouts read here.)
                                if (((anApi >> 16) & 0xff) != 7)
                                {
                                    throw new NotSupportedException("dav1d API " + (anApi >> 16));
                                }
                                Debug.Log("dav1d " + Marshal.PtrToStringUTF8(aVersion));
                                sAvailable = 1;
                            }
                            catch (Exception e)
                            {
                                Debug.Log(DebugType.Warn, "dav1d unavailable: " + e.Message);
                                sAvailable = 0;
                            }
                        }
                    }
                }
                return sAvailable == 1;
            }
        }

        public static void DefaultSettings(IntPtr s) { if (sInternal) Internal.dav1d_default_settings(s); else Lib.dav1d_default_settings(s); }

        public static int Open(out IntPtr c, IntPtr s) => sInternal ? Internal.dav1d_open(out c, s) : Lib.dav1d_open(out c, s);

        public static int SendData(IntPtr c, IntPtr data) => sInternal ? Internal.dav1d_send_data(c, data) : Lib.dav1d_send_data(c, data);

        public static int GetPicture(IntPtr c, IntPtr pic) => sInternal ? Internal.dav1d_get_picture(c, pic) : Lib.dav1d_get_picture(c, pic);

        public static void PictureUnref(IntPtr pic) { if (sInternal) Internal.dav1d_picture_unref(pic); else Lib.dav1d_picture_unref(pic); }

        public static IntPtr DataCreate(IntPtr data, UIntPtr sz) => sInternal ? Internal.dav1d_data_create(data, sz) : Lib.dav1d_data_create(data, sz);

        public static void DataUnref(IntPtr data) { if (sInternal) Internal.dav1d_data_unref(data); else Lib.dav1d_data_unref(data); }

        public static void Close(ref IntPtr c) { if (sInternal) Internal.dav1d_close(ref c); else Lib.dav1d_close(ref c); }

        // Dav1dSettings: int n_threads, int max_frame_delay, ...
        public const int SETTINGS_N_THREADS = 0;

        // Dav1dData: const uint8_t *data, size_t sz, ...
        public static int DATA_SZ => IntPtr.Size;

        // Dav1dPicture: seq_hdr*, frame_hdr*, void *data[3], ptrdiff_t stride[2], Dav1dPictureParameters p { int w, h,
        // enum layout, int bpc }, ...
        public static int PICTURE_DATA => IntPtr.Size * 2;

        public static int PICTURE_STRIDE => IntPtr.Size * 5;

        public static int PICTURE_W => IntPtr.Size * 7;

        public static int PICTURE_H => IntPtr.Size * 7 + 4;

        public static int PICTURE_LAYOUT => IntPtr.Size * 7 + 8;

        public static int PICTURE_BPC => IntPtr.Size * 7 + 12;

        /// <summary>DAV1D_PIXEL_LAYOUT_I420.</summary>
        public const int LAYOUT_I420 = 1;

        private static class Lib
        {
            private const string DLL = "dav1d";

            [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr dav1d_version();
            [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)] public static extern uint dav1d_version_api();
            [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)] public static extern void dav1d_default_settings(IntPtr s);
            [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)] public static extern int dav1d_open(out IntPtr c, IntPtr s);
            [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)] public static extern int dav1d_send_data(IntPtr c, IntPtr data);
            [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)] public static extern int dav1d_get_picture(IntPtr c, IntPtr pic);
            [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)] public static extern void dav1d_picture_unref(IntPtr pic);
            [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr dav1d_data_create(IntPtr data, UIntPtr sz);
            [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)] public static extern void dav1d_data_unref(IntPtr data);
            [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)] public static extern void dav1d_close(ref IntPtr c);
        }

        private static class Internal
        {
            private const string DLL = "__Internal";

            [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr dav1d_version();
            [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)] public static extern uint dav1d_version_api();
            [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)] public static extern void dav1d_default_settings(IntPtr s);
            [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)] public static extern int dav1d_open(out IntPtr c, IntPtr s);
            [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)] public static extern int dav1d_send_data(IntPtr c, IntPtr data);
            [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)] public static extern int dav1d_get_picture(IntPtr c, IntPtr pic);
            [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)] public static extern void dav1d_picture_unref(IntPtr pic);
            [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr dav1d_data_create(IntPtr data, UIntPtr sz);
            [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)] public static extern void dav1d_data_unref(IntPtr data);
            [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)] public static extern void dav1d_close(ref IntPtr c);
        }
    }
}
