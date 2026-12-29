using System;

namespace Sexy
{
    public abstract class MusicInterface
    {
        public MusicInterface()
        {
        }

        public virtual void Dispose()
        {
        }

        public virtual void Enable(bool enable)
        {
        }

        public virtual bool LoadMusic(int theSongId, string theFileName)
        {
            return false;
        }

        /// <summary>
        /// Port addition: a song that is a tracker module (the PC games' .mo3 music) played from theStartOrder.
        /// Several songs can share one module, each starting at its own order.
        /// </summary>
        public virtual bool LoadMusic(int theSongId, string theFileName, int theStartOrder, int theGainMillibel = 0)
        {
            return false;
        }

        /// <summary>
        /// Port addition: while theSongId (a tracker module) plays, it moves to theOrder once its row crosses the
        /// next multiple of theBoundaryRows (the PC games' music intensity changes).
        /// </summary>
        public virtual void QueueMusicOrder(int theSongId, int theOrder, int theBoundaryRows)
        {
        }

        /// <summary>Port addition: gets a song ready so PlayMusic starts it without a stall.</summary>
        public virtual void PreloadMusic(int theSongId)
        {
        }

        public virtual void PlayMusic(int theSongId)
        {
            PlayMusic(theSongId, mDefaultFadeOutSeconds, mDefaultFadeInSeconds, true);
        }

        public virtual void PlayMusic(int theSongId, bool loop)
        {
            PlayMusic(theSongId, mDefaultFadeOutSeconds, mDefaultFadeInSeconds, loop);
        }

        public virtual void PlayMusic(int theSongId, float fadeInSeconds)
        {
            PlayMusic(theSongId, mDefaultFadeOutSeconds, fadeInSeconds, true);
        }

        public virtual void PlayMusic(int theSongId, float fadeInSeconds, bool loop)
        {
            PlayMusic(theSongId, mDefaultFadeOutSeconds, fadeInSeconds, loop);
        }

        public virtual void PlayMusic(int theSongId, float fadeOutSeconds, float fadeInSeconds)
        {
            PlayMusic(theSongId, fadeOutSeconds, fadeInSeconds, true);
        }

        public virtual void PlayMusic(int theSongId, float fadeOutSeconds, float fadeInSeconds, bool loop)
        {
            PlayMusic(theSongId, 0, fadeOutSeconds, fadeInSeconds, loop);
        }

        public virtual void PlayMusic(int theSongId, int offset)
        {
            PlayMusic(theSongId, offset, mDefaultFadeOutSeconds, mDefaultFadeInSeconds, true);
        }

        public virtual void PlayMusic(int theSongId, int offset, bool loop)
        {
            PlayMusic(theSongId, offset, mDefaultFadeOutSeconds, mDefaultFadeInSeconds, loop);
        }

        public virtual void PlayMusic(int theSongId, int offset, float fadeInSeconds)
        {
            PlayMusic(theSongId, offset, mDefaultFadeOutSeconds, fadeInSeconds, true);
        }

        public virtual void PlayMusic(int theSongId, int offset, float fadeInSeconds, bool loop)
        {
            PlayMusic(theSongId, offset, mDefaultFadeOutSeconds, fadeInSeconds, loop);
        }

        public virtual void PlayMusic(int theSongId, int offset, float fadeOutSeconds, float fadeInSeconds)
        {
            PlayMusic(theSongId, offset, fadeOutSeconds, fadeInSeconds, true);
        }

        public virtual void PlayMusic(int theSongid, int offset, float fadeOutSeconds, float fadeinSeconds, bool loop)
        {
        }

        public virtual void StopMusic()
        {
            StopMusic(mDefaultFadeOutSeconds);
        }

        public virtual void StopMusic(float fadeOutSeconds)
        {
        }

        public virtual void PauseMusic()
        {
        }

        public virtual void ResumeMusic()
        {
        }

        public virtual void UnloadMusic(int theSongId)
        {
        }

        public virtual void UnloadAllMusic()
        {
        }

        public virtual void SetDefaultFadeOut(float fadeOutSeconds)
        {
            mDefaultFadeOutSeconds = fadeOutSeconds;
        }

        public virtual void SetDefaultFadeIn(float fadeInSeconds)
        {
            mDefaultFadeInSeconds = fadeInSeconds;
        }

        public virtual bool IsPlaying(int theSongId)
        {
            return false;
        }

        public virtual bool HasMusicFailed(int theSongId) => false;

        public virtual void SetVolume(float theVolume)
        {
        }

#if PEGGLE_CONSOLE
        /// <summary>A track's gain beneath the music volume and fade envelope (the console's Fever slider).</summary>
        public virtual void SetSongGain(int theSongId, float theGain)
        {
        }
#endif

        public abstract float GetVolume();

        public virtual void Update()
        {
        }

        public virtual int GetFreeMusicId()
        {
            return -1;
        }

        internal const bool kMusicLoop = true;

        internal const bool kMusicNoLoop = false;

        internal const float kMusicNoFade = 0f;

        public static bool USER_MUSIC_PLAYING;

        public bool isStopped;

        protected float mDefaultFadeInSeconds;

        protected float mDefaultFadeOutSeconds;
    }
}
