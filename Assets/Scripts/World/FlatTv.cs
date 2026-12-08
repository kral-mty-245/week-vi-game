using System.IO;
using UnityEngine;
using UnityEngine.Video;

namespace ViceCity
{
    /// <summary>
    /// The television in a Sahil Apartmanı flat. Plays one of the TV channels (looping videos from
    /// StreamingAssets/Videos) on its screen with 3D sound, so everyone in the room sees and hears it. Off by default.
    /// In an online game the channel and its start time come from NetSession, so all players watch the same moment.
    /// </summary>
    public class FlatTv : MonoBehaviour
    {
        public static readonly string[] ChannelNames = { "Verity TV", "APOYA BASAYIM TV", "ÇOK HABER" };
        static readonly string[] ChannelFiles = { "tv_verity.mp4", "tv_apoya.mp4", "tv_cokhaber.mp4" };

        public int Flat;
        public Renderer Screen;
        public int Channel { get; private set; } = -1;

        VideoPlayer player;
        AudioSource sound;
        RenderTexture rt;
        Material offMat, onMat;
        double startClock;
        bool seekPending;

        public void Init(int flat, Renderer screen)
        {
            Flat = flat;
            Screen = screen;
            offMat = screen.sharedMaterial;
            sound = gameObject.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.spatialBlend = 1f;
            sound.rolloffMode = AudioRolloffMode.Linear;
            sound.minDistance = 4f;
            sound.maxDistance = 22f;
            sound.priority = 40;
            sound.dopplerLevel = 0f;
        }

        /// <summary>Switches to a channel (-1 = off). start = shared clock time when that channel was put on.</summary>
        public void Apply(int channel, double start)
        {
            if (channel < 0 || channel >= ChannelFiles.Length) { TurnOff(); return; }
            if (!MediaPack.Ready(MediaPack.Pack.Tv))
            {
                // 4.12: the TV videos are an optional download — ask when the player is close to this TV
                GameManager g = GameManager.I;
                if (g != null && g.Player != null && Screen != null && (Screen.transform.position - g.Player.transform.position).sqrMagnitude < 30f * 30f)
                {
                    int ch = channel; double st = start;
                    MediaPack.Ask(MediaPack.Pack.Tv, () => Apply(ch, st));
                }
                return;
            }
            startClock = start;
            if (channel == Channel && player != null) { seekPending = true; return; }
            Channel = channel;
            EnsurePlayer();
            player.Stop();
            player.url = Url(ChannelFiles[channel]);
            player.isLooping = true;   // every channel loops
            seekPending = true;
            player.prepareCompleted -= OnPrepared;
            player.prepareCompleted += OnPrepared;
            player.Prepare();
            if (Screen != null) Screen.sharedMaterial = onMat;
        }

        void OnPrepared(VideoPlayer vp)
        {
            Seek();
            vp.Play();
        }

        void Seek()
        {
            if (player == null || player.length <= 0.5) return;
            double now = NetSession.I != null ? NetSession.I.Now : Time.realtimeSinceStartupAsDouble;
            double t = (now - startClock) % player.length;
            if (t < 0) t += player.length;
            player.time = t;
            seekPending = false;
        }

        void Update()
        {
            if (player == null || Channel < 0) return;
            if (seekPending && player.isPrepared) Seek();
            sound.volume = Mathf.Clamp01(GameSettings.MasterVolume * GameSettings.SfxVolume);
        }

        public void TurnOff()
        {
            Channel = -1;
            if (player != null) player.Stop();
            if (Screen != null && offMat != null) Screen.sharedMaterial = offMat;
        }

        void EnsurePlayer()
        {
            if (player != null) return;
            rt = new RenderTexture(1280, 720, 0, RenderTextureFormat.ARGB32) { name = "FlatTvRT" + Flat };
            rt.Create();
            player = gameObject.AddComponent<VideoPlayer>();
            player.playOnAwake = false;
            player.source = VideoSource.Url;
            player.renderMode = VideoRenderMode.RenderTexture;
            player.targetTexture = rt;
            player.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;   // keeps playing while a menu pauses the game
            player.skipOnDrop = true;
            // sound: the first audio track of the clip goes to the TV's 3D speaker (without these two lines it stayed silent)
            player.audioOutputMode = VideoAudioOutputMode.AudioSource;
            player.controlledAudioTrackCount = 1;
            player.EnableAudioTrack(0, true);
            player.SetTargetAudioSource(0, sound);
            player.errorReceived += (vp, msg) => Debug.LogWarning("[TV] " + msg);
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) sh = Shader.Find("Unlit/Texture");
            onMat = new Material(sh);
            onMat.mainTexture = rt;
            if (onMat.HasProperty("_BaseMap")) onMat.SetTexture("_BaseMap", rt);
            if (onMat.HasProperty("_BaseColor")) onMat.SetColor("_BaseColor", Color.white);

        }

        static string Url(string file) { return MediaPack.Url(MediaPack.Pack.Tv, file); }   // downloaded copy, else the shipped one

        void OnDestroy()
        {
            if (rt != null) rt.Release();
        }
    }
}
