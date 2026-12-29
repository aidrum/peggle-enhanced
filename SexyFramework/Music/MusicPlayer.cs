using System;
using Microsoft.Xna.Framework.Media;

namespace Sexy
{
    /// <summary>
    /// The audio backend under StreamMusicInterface: plays one track at a time. A track is an
    /// opaque handle from Open(). Platforms can replace the MonoGame one (see
    /// StreamMusicInterface.PlatformPlayer).
    /// </summary>
    public abstract class MusicPlayer
    {
        /// <summary>Opens a track (null on failure).</summary>
        public abstract object Open(string theFullPath);

        /// <summary>Gets a track ready so a later Play() starts without delay, and keeps it ready.</summary>
        public virtual void Preload(object theTrack)
        {
        }

        public abstract void Play(object theTrack, bool loop);

        /// <summary>Port addition: plays a tracker module from theStartOrder (-1: its first order); other tracks ignore it.</summary>
        public virtual void Play(object theTrack, bool loop, int theStartOrder)
        {
            Play(theTrack, loop);
        }

        /// <summary>Port addition: a tracker module's output gain in 1/100 dB; other tracks ignore it.</summary>
        public virtual void SetTrackGain(object theTrack, int theMillibel)
        {
        }

        /// <summary>Port addition: a playing tracker module moves to theOrder when its row next crosses a multiple of theBoundaryRows.</summary>
        public virtual void QueueOrderJump(int theOrder, int theBoundaryRows)
        {
        }

        public abstract void Stop();

        public abstract void Pause();

        public abstract void Resume();

        public abstract void SetVolume(float theVolume);

        /// <summary>True once the current track has ended (or nothing is playing).</summary>
        public abstract bool IsStopped();

        /// <summary>Whether this track failed to load or decode, including asynchronous failures.</summary>
        public virtual bool HasFailed(object theTrack) => false;

        public abstract void Close(object theTrack);
    }
}
