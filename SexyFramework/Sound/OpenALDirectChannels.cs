using System;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework.Audio;

namespace Sexy
{
    /// <summary>
    /// Plays stereo sounds straight to the left/right outputs on MonoGame's OpenAL backend.
    /// MonoGame renders a stereo buffer as two virtual speakers at +/-30 degrees (AL_STEREO_ANGLES),
    /// which OpenAL Soft pans back down to stereo: each channel bleeds into the other and the
    /// overlap comb-filters the sound, so samples sound duller in game than in a media player
    /// (Windows, Linux, Android and iOS alike). AL_SOFT_direct_channels skips that virtualization.
    /// Does nothing on a backend without OpenAL (e.g. KNI on the web).
    /// </summary>
    internal static class OpenALDirectChannels
    {
        private const int AL_DIRECT_CHANNELS_SOFT = 0x1033;

        private const int AL_DROP_UNMATCHED_SOFT = 1;

        private const int AL_REMIX_UNMATCHED_SOFT = 2;

        [DllImport("openal", EntryPoint = "alSourcei", CallingConvention = CallingConvention.Cdecl)]
        private static extern void alSourcei(int source, int param, int value);

        [DllImport("openal", EntryPoint = "alGetError", CallingConvention = CallingConvention.Cdecl)]
        private static extern int alGetError();

        [DllImport("openal", EntryPoint = "alIsExtensionPresent", CallingConvention = CallingConvention.Cdecl)]
        private static extern bool alIsExtensionPresent([MarshalAs(UnmanagedType.LPStr)] string name);

        [DllImport("__Internal", EntryPoint = "alSourcei", CallingConvention = CallingConvention.Cdecl)]
        private static extern void alSourcei_iOS(int source, int param, int value);

        [DllImport("__Internal", EntryPoint = "alGetError", CallingConvention = CallingConvention.Cdecl)]
        private static extern int alGetError_iOS();

        [DllImport("__Internal", EntryPoint = "alIsExtensionPresent", CallingConvention = CallingConvention.Cdecl)]
        private static extern bool alIsExtensionPresent_iOS([MarshalAs(UnmanagedType.LPStr)] string name);

        private static readonly bool sIOS = OperatingSystem.IsIOS() || OperatingSystem.IsTvOS();

        private static bool sInitialized;

        private static bool sEnabled;

        /// <summary>The mode to set on stereo sources: remix when supported, so a mono output still gets both channels.</summary>
        private static int sMode;

        private static FieldInfo sSourceIdField;

        private static FieldInfo sHasSourceIdField;

        [DynamicDependency("SourceId", "Microsoft.Xna.Framework.Audio.SoundEffectInstance", "MonoGame.Framework")]
        [DynamicDependency("HasSourceId", "Microsoft.Xna.Framework.Audio.SoundEffectInstance", "MonoGame.Framework")]
        private static void Init()
        {
            sInitialized = true;
            try
            {
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
                sSourceIdField = typeof(SoundEffectInstance).GetField("SourceId", flags);
                sHasSourceIdField = typeof(SoundEffectInstance).GetField("HasSourceId", flags);
                if (sSourceIdField == null || sSourceIdField.FieldType != typeof(int))
                {
                    return;
                }
                if (IsExtensionPresent("AL_SOFT_direct_channels_remix"))
                {
                    sMode = AL_REMIX_UNMATCHED_SOFT;
                }
                else if (IsExtensionPresent("AL_SOFT_direct_channels"))
                {
                    sMode = AL_DROP_UNMATCHED_SOFT;
                }
                else
                {
                    return;
                }
                GetError();
                sEnabled = true;
            }
            catch (Exception)
            {
                sEnabled = false;
            }
        }

        /// <summary>
        /// Call right after theInstance starts playing (MonoGame assigns a SoundEffectInstance its
        /// OpenAL source in Play). OpenAL ignores the mode on mono sources. Panned sources keep
        /// MonoGame's virtualized rendering, since direct channels can't pan; sources are pooled,
        /// so the mode is set on every play.
        /// </summary>
        public static void Apply(SoundEffectInstance theInstance, bool isPanned = false)
        {
            if (!sInitialized)
            {
                Init();
            }
            if (!sEnabled || theInstance == null)
            {
                return;
            }
            try
            {
                if (sHasSourceIdField != null && !(bool)sHasSourceIdField.GetValue(theInstance))
                {
                    return;
                }
                int aSource = (int)sSourceIdField.GetValue(theInstance);
                if (aSource == 0)
                {
                    return;
                }
                SetSource(aSource, AL_DIRECT_CHANNELS_SOFT, isPanned ? 0 : sMode);
                // Clear any error so MonoGame's own ALHelper.CheckError doesn't trip over it later.
                GetError();
            }
            catch (Exception)
            {
                sEnabled = false;
            }
        }

        private static void SetSource(int theSource, int theParam, int theValue)
        {
            if (sIOS)
            {
                alSourcei_iOS(theSource, theParam, theValue);
            }
            else
            {
                alSourcei(theSource, theParam, theValue);
            }
        }

        private static int GetError()
        {
            return sIOS ? alGetError_iOS() : alGetError();
        }

        private static bool IsExtensionPresent(string theName)
        {
            return sIOS ? alIsExtensionPresent_iOS(theName) : alIsExtensionPresent(theName);
        }
    }
}
