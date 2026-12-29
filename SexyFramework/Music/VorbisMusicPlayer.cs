using System;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Threading;
using Microsoft.Xna.Framework.Audio;
using NVorbis;

namespace Sexy
{
    /// <summary>
    /// Music player implementation on top of NVorbis and DynamicSoundEffectInstance.
    /// Uses a dedicated background thread for decoding and buffer submission so music 
    /// continues playing seamlessly even if the main game thread freezes during screen transitions.
    /// Port addition: it also plays tracker modules (.mo3, through libopenmpt; see TrackerTrack), the PC
    /// games' music, which can start at an order and jump to another one in time with the music.
    /// </summary>
    public partial class VorbisMusicPlayer : MusicPlayer, IDisposable
    {
        /// <summary>A track the streaming thread decodes into its DynamicSoundEffectInstance, a buffer at a time.</summary>
        internal abstract class StreamedTrack : IDisposable
        {
            public string Path;
            public DynamicSoundEffectInstance Instance;
            public bool Loop;
            public bool Finished;

            public bool Failed;

            /// <summary>Play was asked for before the track was ready (a module still loading): the streaming thread starts it.</summary>
            public bool PlayPending;

            protected StreamedTrack(string path)
            {
                Path = path;
            }

            /// <summary>How many buffers the streaming thread keeps queued.</summary>
            public abstract int TargetBufferCount { get; }

            /// <summary>Opens what's needed to decode (false if it can't be).</summary>
            public abstract bool EnsureLoaded();

            /// <summary>Whether it can decode now (a module may still be loading in the background).</summary>
            public virtual bool IsReady => true;

            /// <summary>Goes back to the start (a tracker module: to theStartOrder, or its first order for -1).</summary>
            public abstract void Rewind(int theStartOrder);

            /// <summary>Decodes the next buffer of 16-bit PCM, looping when Loop is set; null at the end.</summary>
            public abstract byte[] Decode(out int theBytes);

            protected void DisposeInstance()
            {
                if (Instance != null)
                {
                    try
                    {
                        if (!Instance.IsDisposed)
                        {
                            Instance.Stop();
                            Instance.Dispose();
                        }
                    }
                    catch { }
                    Instance = null;
                }
            }

            public abstract void Dispose();
        }

        internal sealed class VorbisTrack : StreamedTrack
        {
            public VorbisReader Reader;
            public float[] FloatBuffer;

            public VorbisTrack(string path)
                : base(path)
            {
            }

            public override int TargetBufferCount => 8; // ~750ms of queued audio headroom

            public override bool EnsureLoaded()
            {
                if (Reader != null && Instance != null && !Instance.IsDisposed)
                {
                    return true;
                }
                try
                {
                    if (Reader == null)
                    {
                        Reader = new VorbisReader(ContentFS.OpenResolved(Path), true);
                    }
                    if (Instance == null || Instance.IsDisposed)
                    {
                        var channels = Reader.Channels == 2 ? AudioChannels.Stereo : AudioChannels.Mono;
                        Instance = new DynamicSoundEffectInstance(Reader.SampleRate, channels);
                    }
                    if (FloatBuffer == null)
                    {
                        // 4096 samples per channel = ~85-93ms of audio per buffer
                        int bufferSamples = Reader.Channels * 4096;
                        FloatBuffer = new float[bufferSamples];
                    }
                    return true;
                }
                catch (Exception e)
                {
                    Debug.OutputDebug("VorbisTrack load failed: " + Path + " " + e.Message);
                    Dispose();
                    return false;
                }
            }

            public override void Rewind(int theStartOrder)
            {
                SeekToStart(Reader);
            }

            public override byte[] Decode(out int theBytes)
            {
                theBytes = 0;
                if (Reader == null)
                {
                    Finished = true;
                    return null;
                }
                int totalRead = 0;
                while (totalRead < FloatBuffer.Length)
                {
                    int read = Reader.ReadSamples(FloatBuffer, totalRead, FloatBuffer.Length - totalRead);
                    if (read == 0)
                    {
                        if (Loop)
                        {
                            SeekToStart(Reader);
                            int loopedRead = Reader.ReadSamples(FloatBuffer, totalRead, FloatBuffer.Length - totalRead);
                            if (loopedRead == 0)
                            {
                                Finished = true;
                                break;
                            }
                            totalRead += loopedRead;
                        }
                        else
                        {
                            Finished = true;
                            break;
                        }
                    }
                    else
                    {
                        totalRead += read;
                    }
                }
                if (totalRead == 0)
                {
                    return null;
                }
                // Allocate a fresh byte array per buffer submission to prevent driver buffer corruption
                byte[] pcmBuffer = new byte[totalRead * 2];
                for (int i = 0; i < totalRead; i++)
                {
                    short pcm = (short)Math.Clamp((int)(FloatBuffer[i] * 32767f), -32768, 32767);
                    pcmBuffer[i * 2] = (byte)(pcm & 0xFF);
                    pcmBuffer[i * 2 + 1] = (byte)(pcm >> 8);
                }
                theBytes = totalRead * 2;
                return pcmBuffer;
            }

            public override void Dispose()
            {
                DisposeInstance();
                if (Reader != null)
                {
                    try { Reader.Dispose(); } catch { }
                    Reader = null;
                }
                FloatBuffer = null;
            }
        }

        /// <summary>
        /// Port fix: MonoGame updates every playing DynamicSoundEffectInstance from the game thread each frame
        /// (DynamicSoundEffectInstanceManager.UpdatePlayingInstances -> UpdateQueue, which dequeues the buffers OpenAL
        /// has finished), while this player submits buffers from its streaming thread (SubmitBuffer enqueues). That
        /// queue isn't thread-safe: after a stall of the game thread (e.g. a window being resized) a buffer could
        /// finish before its enqueue was seen, and UpdateQueue threw "Queue empty", ending the game. So the music
        /// instance is taken off MonoGame's list once it plays, and the streaming thread runs its UpdateQueue itself.
        /// Where those internals aren't there (another backend), MonoGame keeps updating it as before.
        /// </summary>
        private static class OwnedQueue
        {
            private static bool sInitialized;

            private static MethodInfo sRemoveInstance;

            private static MethodInfo sUpdateQueue;

            [DynamicDependency("RemoveInstance", "Microsoft.Xna.Framework.Audio.DynamicSoundEffectInstanceManager", "MonoGame.Framework")]
            [DynamicDependency("UpdateQueue", "Microsoft.Xna.Framework.Audio.DynamicSoundEffectInstance", "MonoGame.Framework")]
            private static void Init()
            {
                sInitialized = true;
                try
                {
                    Type aManager = typeof(DynamicSoundEffectInstance).Assembly.GetType("Microsoft.Xna.Framework.Audio.DynamicSoundEffectInstanceManager");
                    MethodInfo aRemove = aManager?.GetMethod("RemoveInstance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
                        null, new[] { typeof(DynamicSoundEffectInstance) }, null);
                    MethodInfo anUpdate = typeof(DynamicSoundEffectInstance).GetMethod("UpdateQueue", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                        null, Type.EmptyTypes, null);
                    if (aRemove != null && anUpdate != null)
                    {
                        sRemoveInstance = aRemove;
                        sUpdateQueue = anUpdate;
                    }
                }
                catch (Exception)
                {
                    sRemoveInstance = null;
                    sUpdateQueue = null;
                }
            }

            /// <summary>Takes a playing instance off MonoGame's per-frame update (Play and Resume put it back on).</summary>
            public static bool Detach(DynamicSoundEffectInstance theInstance)
            {
                if (!sInitialized)
                {
                    Init();
                }
                if (sRemoveInstance == null)
                {
                    return false;
                }
                try
                {
                    sRemoveInstance.Invoke(null, new object[] { theInstance });
                    return true;
                }
                catch (Exception)
                {
                    return false;
                }
            }

            /// <summary>What MonoGame would do for it each frame: recycle the finished buffers, ask for more.</summary>
            public static void Update(DynamicSoundEffectInstance theInstance)
            {
                sUpdateQueue?.Invoke(theInstance, null);
            }
        }

        /// <summary>The current instance is off MonoGame's list (OwnedQueue), so the streaming thread updates it.</summary>
        private bool mOwnsQueue;

        private readonly object mLock = new object();
        private readonly AutoResetEvent mWakeEvent = new AutoResetEvent(false);
        private readonly Thread mStreamingThread;
        private volatile bool mIsRunning = true;

        private StreamedTrack mCurrent;
        private float mVolume = 1f;

        /// <summary>Port addition: Pause came while the current track was waiting to start (PlayPending); it waits for Resume.</summary>
        private bool mPauseRequested;

        public VorbisMusicPlayer()
        {
            mStreamingThread = new Thread(StreamingThreadProc)
            {
                IsBackground = true,
                Name = "VorbisAudioStreamingThread",
                Priority = ThreadPriority.Highest
            };
            mStreamingThread.Start();
        }

        ~VorbisMusicPlayer()
        {
            Dispose(false);
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            mIsRunning = false;
            mWakeEvent.Set();
            Stop();
        }

        /// <summary>
        /// Dedicated background streaming loop running independently of the game thread.
        /// </summary>
        private void StreamingThreadProc()
        {
            while (mIsRunning)
            {
                StreamedTrack decodingTrack = null;
                try
                {
                    mWakeEvent.WaitOne(10);
                    if (!mIsRunning)
                    {
                        break;
                    }

                    lock (mLock)
                    {
                        StreamedTrack track = mCurrent;
                        decodingTrack = track;
                        if (track == null)
                        {
                            continue;
                        }
                        if (track.PlayPending)
                        {
                            // Port addition: a module that was still loading when it was asked to play.
                            if (!mPauseRequested && track.IsReady && track.EnsureLoaded())
                            {
                                StartInstance(track);
                            }
                        }
                        else if (track.EnsureLoaded())
                        {
                            if (track.Instance != null && !track.Instance.IsDisposed && track.Instance.State == SoundState.Playing)
                            {
                                if (mOwnsQueue)
                                {
                                    OwnedQueue.Update(track.Instance);
                                }
                                FillBuffers(track);
                            }
                        }
                    }
                }
                catch (Exception e)
                {
                    Debug.Log(DebugType.Warn, "Vorbis audio thread error: " + e.Message);
                    lock (mLock)
                    {
                        if (decodingTrack != null)
                        {
                            decodingTrack.Failed = true;
                            decodingTrack.PlayPending = false;
                        }
                    }
                }
            }
        }

        public override object Open(string theFullPath)
        {
            // theFullPath comes from ContentFS.Resolve, so the file exists (possibly only inside the APK).
            if (string.IsNullOrEmpty(theFullPath))
            {
                return null;
            }
            StreamedTrack track;
            if (TrackerTrack.IsTrackerFile(theFullPath))
            {
                if (!OpenMpt.Available)
                {
                    return null;
                }
                track = new TrackerTrack(theFullPath);
            }
            else
            {
                track = new VorbisTrack(theFullPath);
            }
            if (!track.EnsureLoaded())
            {
                return null;
            }
            return track;
        }

        public override void Preload(object theTrack)
        {
            if (theTrack is StreamedTrack track)
            {
                lock (mLock)
                {
                    track.EnsureLoaded();
                }
            }
        }

        private static void SeekToStart(VorbisReader reader)
        {
            try
            {
                if (reader != null && reader.SamplePosition != 0)
                {
                    reader.SamplePosition = 0;
                }
            }
            catch
            {
                // Ignore seek error if reader is already at start or seeking is not supported
            }
        }

        public override void Play(object theTrack, bool loop)
        {
            Play(theTrack, loop, -1);
        }

        public override void Play(object theTrack, bool loop, int theStartOrder)
        {
            if (!(theTrack is StreamedTrack track))
            {
                return;
            }

            lock (mLock)
            {
                if (mCurrent != null && mCurrent != track)
                {
                    Stop();
                }

                if (!track.EnsureLoaded())
                {
                    return;
                }

                mCurrent = track;
                track.Loop = loop;
                track.Instance.Pitch = 0f;
                track.Finished = false;
                track.PlayPending = false;
                track.Rewind(theStartOrder);

                if (track.Instance.State != SoundState.Stopped)
                {
                    track.Instance.Stop();
                }

                track.Instance.BufferNeeded -= OnBufferNeeded;
                track.Instance.BufferNeeded += OnBufferNeeded;

                if (!track.IsReady)
                {
                    // Port addition: a module still loading starts on the streaming thread once it is ready.
                    track.PlayPending = true;
                    mWakeEvent.Set();
                    return;
                }
                StartInstance(track);
            }
        }

        /// <summary>Pre-fills the track's buffers and starts its instance (under mLock).</summary>
        private void StartInstance(StreamedTrack track)
        {
            track.PlayPending = false;
            try
            {
                // Pre-fill initial buffers, then start only a successfully decoded track.
                FillBuffers(track);
                if (track.Failed) return;
                track.Instance.Volume = mVolume;
                track.Instance.Play();
                mOwnsQueue = OwnedQueue.Detach(track.Instance);
                OpenALDirectChannels.Apply(track.Instance);
                mWakeEvent.Set();
            }
            catch (Exception e)
            {
                track.Failed = true;
                Debug.Log(DebugType.Warn, "Music playback failed: " + track.Path + " " + e.Message);
            }
        }

        public override void SetTrackGain(object theTrack, int theMillibel)
        {
            lock (mLock)
            {
                (theTrack as TrackerTrack)?.SetGain(theMillibel);
            }
        }

        /// <summary>Port addition: the current tracker module moves to theOrder once its row crosses the next multiple of theBoundaryRows.</summary>
        public override void QueueOrderJump(int theOrder, int theBoundaryRows)
        {
            lock (mLock)
            {
                (mCurrent as TrackerTrack)?.QueueJump(theOrder, theBoundaryRows);
            }
        }

        private void OnBufferNeeded(object sender, EventArgs e)
        {
            mWakeEvent.Set();
        }

        private void FillBuffers(StreamedTrack track)
        {
            if (track.Instance == null || track.Instance.IsDisposed)
            {
                return;
            }

            while (track.Instance.PendingBufferCount < track.TargetBufferCount && !track.Finished)
            {
                byte[] pcmBuffer = track.Decode(out int bytes);
                if (pcmBuffer == null || bytes <= 0)
                {
                    break;
                }
                track.Instance.SubmitBuffer(pcmBuffer, 0, bytes);
            }
        }

        public override void Stop()
        {
            lock (mLock)
            {
                if (mCurrent != null)
                {
                    mCurrent.PlayPending = false;
                    if (mCurrent.Instance != null && !mCurrent.Instance.IsDisposed)
                    {
                        mCurrent.Instance.BufferNeeded -= OnBufferNeeded;
                        mCurrent.Instance.Stop();
                    }
                    if (mCurrent is VorbisTrack vorbis)
                    {
                        SeekToStart(vorbis.Reader);
                    }
                    mCurrent = null;
                }
                mPauseRequested = false;
            }
        }

        public override void Pause()
        {
            lock (mLock)
            {
                if (mCurrent != null && mCurrent.PlayPending)
                {
                    mPauseRequested = true;
                    return;
                }
                if (mCurrent?.Instance != null && !mCurrent.Instance.IsDisposed && mCurrent.Instance.State == SoundState.Playing)
                {
                    mCurrent.Instance.Pause();
                }
            }
        }

        public override void Resume()
        {
            lock (mLock)
            {
                if (mPauseRequested)
                {
                    mPauseRequested = false;
                    mWakeEvent.Set();
                }
                if (mCurrent?.Instance != null && !mCurrent.Instance.IsDisposed && mCurrent.Instance.State == SoundState.Paused)
                {
                    mCurrent.Instance.Resume();
                    mOwnsQueue = OwnedQueue.Detach(mCurrent.Instance);
                    mWakeEvent.Set();
                }
            }
        }

        public override void SetVolume(float theVolume)
        {
            lock (mLock)
            {
                mVolume = Math.Clamp(theVolume, 0f, 1f);
                if (mCurrent?.Instance != null && !mCurrent.Instance.IsDisposed)
                {
                    mCurrent.Instance.Volume = mVolume;
                }
            }
        }

        public override bool IsStopped()
        {
            lock (mLock)
            {
                if (mCurrent == null)
                {
                    return true;
                }
                if (mCurrent.PlayPending)
                {
                    return false;
                }
                if (mCurrent.Instance == null || mCurrent.Instance.IsDisposed)
                {
                    return true;
                }
                if (mCurrent.Instance.PendingBufferCount != 0)
                {
                    return false;
                }
                return mCurrent.Finished || mCurrent.Instance.State == SoundState.Stopped;
            }
        }

        public override bool HasFailed(object theTrack)
        {
            lock (mLock)
            {
                if (theTrack is StreamedTrack track)
                {
                    // Polling readiness also observes a module's completed background load.
                    bool ready = track.IsReady;
                    return track.Failed;
                }
                return true;
            }
        }

        public override void Close(object theTrack)
        {
            if (theTrack is StreamedTrack track)
            {
                lock (mLock)
                {
                    if (mCurrent == track)
                    {
                        Stop();
                    }
                    track.Dispose();
                }
            }
        }
    }
}
