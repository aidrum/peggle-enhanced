using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Sexy;

static class Program
{
    static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    static void Main(string[] args)
    {
        // Neither these failure tests nor native decoding need an audio device or game window.
        TestFailures();
        if (args.Length == 2) TestNative(Path.GetFullPath(args[0]), Path.GetFullPath(args[1]));
        Console.WriteLine("Tracker tests passed.");
    }

    static void TestFailures()
    {
        ContentFS.Root = "Content";
        ContentFS.Source = new TestContent();
        var backend = new TestPlayer();
        StreamMusicInterface.PlatformPlayer = backend;
        var music = new StreamMusicInterface();
        Require(music.LoadMusic(40, "test.mo3", 0), "Register tracker");
        Require(!music.HasMusicFailed(40), "Unopened tracks must not fail");
        music.PreloadMusic(40);
        Require(!music.HasMusicFailed(40), "Pending async loads must not fail");
        backend.Failed = true;
        Require(music.HasMusicFailed(40), "Async decoder failure must be visible");
        backend.ReturnNull = true;
        Require(music.LoadMusic(41, "other.mo3", 0), "Register second tracker");
        music.PreloadMusic(41);
        Require(music.HasMusicFailed(41), "Open failure must be visible");
        backend.ReturnNull = false;
        backend.Failed = false;
        Require(!music.HasMusicFailed(40), "Backend recovered before playback test");
        backend.ThrowOnPlay = true;
        music.PlayMusic(40, true);
        Require(music.HasMusicFailed(40), "A synchronous playback exception must be visible");
        StreamMusicInterface.PlatformPlayer = null;

        using (var player = new VorbisMusicPlayer())
        {
            Type type = typeof(VorbisMusicPlayer).GetNestedType("TrackerTrack", BindingFlags.NonPublic)!;
            object track = Activator.CreateInstance(type, "broken.mo3")!;
            FieldInfo load = type.GetField("mLoad", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var pending = new TaskCompletionSource<IntPtr>();
            load.SetValue(track, pending.Task);
            Require(!player.HasFailed(track), "Background load must remain pending");
            pending.SetResult(IntPtr.Zero);
            Require(player.HasFailed(track), "A null module must report failure");
            player.Close(track);
            track = Activator.CreateInstance(type, "broken.mo3")!;
            load.SetValue(track, Task.FromException<IntPtr>(new IOException("Unreadable asset")));
            Require(player.HasFailed(track), "A faulted load must report failure");
            player.Close(track);
        }

        // Exercise the actual game switch, preserving both the user's saved preference and loop mode.
        var app = (ThunderballApp)RuntimeHelpers.GetUninitializedObject(typeof(ThunderballApp));
        var failure = new FailedMusic();
        app.mMusicInterface = failure;
        app.mPCMusic = true;
        Set(app, "mPCMusicLoaded", true);
        Set(app, "mCurMusic", 3);
        Set(app, "mCurMusicPlayed", 40);
        Set(app, "mCurMusicLoop", true);
        app.UpdateMusic();
        Require(failure.Played == 3 && failure.Loop, "Failed level tracker must switch to its streamed song");
        Require(app.mPCMusic && !app.CanPlayPCMusic(), "Fallback must disable PC playback for this session without changing the preference");
        app.UpdateMusic();
        Require(failure.Plays == 1, "Fallback must run only once");
        Set(app, "mPCMusicLoaded", true);
        Set(app, "mCurMusic", ThunderballApp.NIGHTS_SONG_OFFSET + 3);
        Set(app, "mCurMusicPlayed", 52);
        Set(app, "mCurMusicLoop", false);
        app.UpdateMusic();
        Require(failure.Played == ThunderballApp.NIGHTS_SONG_OFFSET + 3 && !failure.Loop, "Nights fallback must retain its song and loop mode");
        Console.WriteLine("PASS: pending, failed, faulted and missing tracks; Deluxe/Nights fallback and saved preference.");
    }

    static void Set(object instance, string name, object value) =>
        typeof(ThunderballApp).GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.SetValue(instance, value);

    static void TestNative(string library, string root)
    {
        NativeLibrary.SetDllImportResolver(typeof(OpenMpt).Assembly,
            (name, assembly, searchPath) => name == "libopenmpt" ? NativeLibrary.Load(library) : IntPtr.Zero);
        Require(OpenMpt.Available, "Native library must include MP3 and Vorbis decoders");
        void Check(string relative, IEnumerable<int> orders)
        {
            IntPtr module = OpenMpt.Create(File.ReadAllBytes(Path.Combine(root, "Peggle/Content.Shared", relative)));
            Require(module != IntPtr.Zero, "Load " + relative);
            try
            {
                OpenMpt.SetRepeatCount(module, 0);
                foreach (int order in orders)
                {
                    Require(order < OpenMpt.GetNumOrders(module), "Missing order " + order);
                    OpenMpt.SetPosition(module, order, 0);
                    float[] pcm = new float[2048];
                    double energy = 0;
                    for (int block = 0; block < 220; ++block)
                    {
                        int frames = OpenMpt.Read(module, pcm, 0, 1024);
                        if (frames == 0) break;
                        for (int i = 0; i < frames * 2; ++i)
                        {
                            Require(float.IsFinite(pcm[i]), "Non-finite decoded audio");
                            energy += (double)pcm[i] * pcm[i];
                        }
                    }
                    Require(energy > 0.001, $"Silent tracker: {relative}, order {order}");
                }
                Console.WriteLine("PASS: " + relative);
            }
            finally { OpenMpt.Destroy(module); }
        }
        Check("music/pc/PeggleBeats.mo3", Enumerable.Range(0, 61).Append(62));
        for (int song = 1; song <= 10; ++song)
            Check($"music/nights/pc/{song:00}.mo3", Enumerable.Range(0, 6));
        Require(OpenMpt.Create(new byte[32]) == IntPtr.Zero, "Invalid modules must fail cleanly");
    }

    sealed class TestContent : ContentSource
    {
        public override IEnumerable<string> EnumerateFiles() => new[] { "test.mo3", "other.mo3" };
        public override Stream OpenRead(string path) => new MemoryStream();
    }
    sealed class TestPlayer : MusicPlayer
    {
        public bool Failed, ReturnNull, ThrowOnPlay;
        public override object Open(string path) => ReturnNull ? null : new object();
        public override bool HasFailed(object track) => Failed;
        public override void Play(object track, bool loop) { if (ThrowOnPlay) throw new IOException("Audio backend unavailable"); }
        public override void Stop() { }
        public override void Pause() { }
        public override void Resume() { }
        public override void SetVolume(float volume) { }
        public override bool IsStopped() => false;
        public override void Close(object track) { }
    }
    sealed class FailedMusic : MusicInterface
    {
        public int Played = -1, Plays;
        public bool Loop;
        public override bool HasMusicFailed(int id) => true;
        public override void PlayMusic(int id, bool loop) { Played = id; Loop = loop; ++Plays; }
        public override float GetVolume() => 1;
    }
}
