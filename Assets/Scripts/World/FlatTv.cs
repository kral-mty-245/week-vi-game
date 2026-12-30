using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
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
        static string[] ChannelFiles { get { return MediaPack.TvFiles; } }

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
            if (WeeKPlay.I != null && WeeKPlay.I.On && WeeKPlay.I.Flat == Flat) { if (channel < 0) return; WeeKPlay.I.PowerOff(); }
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

        /// <summary>The games console takes the screen (null gives it back).</summary>
        public void Show(Material m) { if (player != null) player.Stop(); Channel = -1; if (Screen != null) Screen.sharedMaterial = m != null ? m : offMat; }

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

    // =====================================================================================================
    // 7.1: WeeK Play 5 - the games console under the TV. Walk up, switch it on, sit on the sofa, play.
    // It draws into a picture (RenderTexture) with its own camera, light and canvas, far away from both cities.
    // =====================================================================================================

    /// <summary>The controller of this frame: keyboard + mouse, gamepad or the touch pad, all in one.</summary>
    public struct WpPad
    {
        public Vector2 move, look, point; public bool pointing; public int navX, navY, num; public float wheel;
        public bool a, b, x, y, fire, aim, run; public bool aDown, bDown, xDown, yDown, fireDown, fireUp, aimDown, start;
    }

    public class WpInfo
    {
        public string id, name, kind, desc, how, gb; public int price, players; public Color a, b; public Func<WpGame> make;
    }

    [Serializable] public class WpUser { public string name = "Oyuncu"; public int color; public List<string> keys = new List<string>(); public List<float> vals = new List<float>(); }
    [Serializable] public class WpSave { public List<WpUser> users = new List<WpUser>(); public List<string> owned = new List<string>(); public int last; public float vol = 0.8f, music = 0.6f; public bool full; public int theme; }

    /// <summary>A game on the console. It lives under T (world far away), draws with C.Cam and talks through Send/Net.</summary>
    public abstract class WpGame
    {
        public WeeKPlay C; public Transform T; public WpInfo info; public WpPad P;
        public bool online; public int me; public ulong[] ids = { 0 }; public string[] names = { "Sen" }; public string mode = ""; public int seed = 1; public System.Random rnd = new System.Random(1);
        public bool Host { get { return !online || me == 0; } }
        public int Humans { get { return online ? ids.Length : 1; } }
        public bool paused;
        /// <summary>The game's own first menu.</summary>
        public abstract void Title();
        /// <summary>A match with friends begins: same seed and mode everywhere, ids[0] is the host.</summary>
        public virtual void OnlineStart() { }
        public abstract void Tick(float dt);
        public virtual void Net(int from, System.IO.BinaryReader r) { }
        public virtual void Left(int who) { }
        public virtual void Quit() { }
        public virtual void Qa(string s) { }
        /// <summary>The choices the host has when he opens a room.</summary>
        public virtual string[] OnlineModes { get { return new[] { "Hızlı maç" }; } }
        public void Send(Action<System.IO.BinaryWriter> f, bool sure = false, int to = -1)
        {
            if (!online || NetSession.I == null) return;
            using (System.IO.MemoryStream m = new System.IO.MemoryStream()) using (System.IO.BinaryWriter w = new System.IO.BinaryWriter(m))
            {
                w.Write((byte)'G'); f(w); w.Flush(); byte[] d = m.ToArray();
                if (to >= 0) NetSession.I.SendPlay(ids[to], d, sure); else for (int i = 0; i < ids.Length; i++) if (i != me) NetSession.I.SendPlay(ids[i], d, sure);
            }
        }
        protected void Clear() { for (int i = T.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(T.GetChild(i).gameObject); C.ClearHud(); }
        protected float Get(string k, float d = 0f) { return C.Get(info.id + "." + k, d); }
        protected void Set(string k, float v) { C.Set(info.id + "." + k, v); }
        protected static float Rnd(float a, float b) { return UnityEngine.Random.Range(a, b); }
    }

    /// <summary>Small building helpers for the console's games.</summary>
    public static class WpB
    {
        static readonly Dictionary<PrimitiveType, Mesh> meshes = new Dictionary<PrimitiveType, Mesh>();
        public static Mesh M(PrimitiveType t) { Mesh m; if (meshes.TryGetValue(t, out m) && m != null) return m; GameObject g = GameObject.CreatePrimitive(t); m = g.GetComponent<MeshFilter>().sharedMesh; UnityEngine.Object.Destroy(g); return meshes[t] = m; }
        public static GameObject Prim(Transform p, PrimitiveType t, Vector3 at, Vector3 size, Material m, float yaw = 0f)
        {
            GameObject g = new GameObject(t.ToString()); g.transform.SetParent(p, false); g.transform.localPosition = at; g.transform.localScale = size; if (yaw != 0f) g.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            g.AddComponent<MeshFilter>().sharedMesh = M(t); g.AddComponent<MeshRenderer>().sharedMaterial = m; return g;
        }
        public static GameObject Box(Transform p, Vector3 at, Vector3 size, Color c, float yaw = 0f) { return Prim(p, PrimitiveType.Cube, at, size, MaterialLibrary.Cloth(c), yaw); }
        public static GameObject Ball(Transform p, Vector3 at, float d, Color c) { return Prim(p, PrimitiveType.Sphere, at, Vector3.one * d, MaterialLibrary.Cloth(c)); }
        public static GameObject Cyl(Transform p, Vector3 at, float d, float h, Color c) { return Prim(p, PrimitiveType.Cylinder, at, new Vector3(d, h * 0.5f, d), MaterialLibrary.Cloth(c)); }
        public static GameObject Glow(Transform p, PrimitiveType t, Vector3 at, Vector3 size, Color c) { return Prim(p, t, at, size, MaterialLibrary.Neon(c)); }
        public static GameObject Solid(Transform p, string name, List<Vector3> v, List<int> t, List<Vector2> uv, Material m)
        {
            Mesh k = new Mesh { name = name }; if (v.Count > 65000) k.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32; k.SetVertices(v); if (uv != null) k.SetUVs(0, uv); k.SetTriangles(t, 0); k.RecalculateNormals(); k.RecalculateBounds();
            GameObject g = new GameObject(name); g.transform.SetParent(p, false); g.AddComponent<MeshFilter>().sharedMesh = k; g.AddComponent<MeshRenderer>().sharedMaterial = m; return g;
        }
        public static Transform Group(Transform p, string n) { Transform t = new GameObject(n).transform; t.SetParent(p, false); return t; }
        public static Transform Tree(Transform p, Vector3 at, float s, Color leaf)
        {
            Transform g = Group(p, "Tree"); g.localPosition = at; Cyl(g, Vector3.up * s * 0.6f, 0.35f * s, 1.2f * s, new Color(0.36f, 0.24f, 0.14f));
            Ball(g, Vector3.up * s * 2f, 2.1f * s, leaf); Ball(g, new Vector3(0.5f, 1.5f, 0.3f) * s, 1.4f * s, leaf * 0.9f); return g;
        }
        public static Transform Pine(Transform p, Vector3 at, float s, Color leaf)
        {
            Transform g = Group(p, "Pine"); g.localPosition = at; Cyl(g, Vector3.up * s * 0.5f, 0.3f * s, s, new Color(0.3f, 0.2f, 0.12f));
            for (int i = 0; i < 3; i++) { GameObject b = Box(g, Vector3.up * s * (1.2f + i * 0.75f), new Vector3(1.9f - i * 0.5f, 0.7f, 1.9f - i * 0.5f) * s, leaf, i * 30f); } return g;
        }
        public static CharacterRig Man(Transform p, CharacterStyle st, Vector3 at) { CharacterRig r = CharacterBuilder.Build(p, st, false, "Man"); r.transform.localPosition = at; return r; }
    }

    /// <summary>Sounds made by arithmetic: beeps, engines, kicks and a small endless tune for every game.</summary>
    public static class WpSound
    {
        const int Rate = 22050; static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        static AudioClip Make(string k, float dur, Func<float, float> f)
        {
            AudioClip c; if (clips.TryGetValue(k, out c) && c != null) return c; float[] d = new float[(int)(dur * Rate)]; for (int i = 0; i < d.Length; i++) d[i] = Mathf.Clamp(f(i / (float)Rate), -1f, 1f);
            c = AudioClip.Create("wp_" + k, d.Length, 1, Rate, false); c.SetData(d, 0); return clips[k] = c;
        }
        static float S(float f, float t) { return Mathf.Sin(f * t * Mathf.PI * 2f); }
        static float Sq(float f, float t) { return Mathf.Repeat(f * t, 1f) < 0.5f ? 1f : -1f; }
        static float Tri(float f, float t) { return Mathf.PingPong(f * t * 4f, 2f) - 1f; }
        static uint ns = 7; static float N() { ns = ns * 1664525u + 1013904223u; return (ns >> 16) / 32768f - 1f; }
        public static AudioClip Get(string k)
        {
            switch (k)
            {
                case "move": return Make(k, 0.06f, t => S(620f, t) * Mathf.Exp(-t * 60f) * 0.35f);
                case "ok": return Make(k, 0.22f, t => (S(660f, t) + (t > 0.06f ? S(990f, t) : 0f)) * Mathf.Exp(-t * 14f) * 0.3f);
                case "back": return Make(k, 0.18f, t => S(520f - t * 1200f, t) * Mathf.Exp(-t * 18f) * 0.35f);
                case "boot": return Make(k, 4.2f, t => { float e = Mathf.Min(1f, t * 1.2f) * Mathf.Exp(-Mathf.Max(0f, t - 2f) * 1.3f), o = 0f; float[] n = { 130.8f, 196f, 261.6f, 329.6f, 392f, 523.3f, 784f }; for (int i = 0; i < n.Length; i++) if (t > i * 0.22f) o += S(n[i], t) * Mathf.Exp(-(t - i * 0.22f) * 0.7f) * 0.14f; return o * e; });
                case "coin": return Make(k, 0.3f, t => Sq(t < 0.07f ? 988f : 1319f, t) * Mathf.Exp(-t * 9f) * 0.16f);
                case "trophy": return Make(k, 1.1f, t => S(t < 0.14f ? 784f : t < 0.28f ? 988f : 1175f, t) * Mathf.Exp(-t * 2.6f) * 0.34f);
                case "jump": return Make(k, 0.2f, t => Sq(260f + t * 1900f, t) * Mathf.Exp(-t * 12f) * 0.14f);
                case "kick": return Make(k, 0.16f, t => S(150f - t * 500f, t) * Mathf.Exp(-t * 24f) * 0.9f);
                case "hit": return Make(k, 0.14f, t => (N() * 0.6f + S(120f, t)) * Mathf.Exp(-t * 28f) * 0.8f);
                case "shot": return Make(k, 0.18f, t => N() * Mathf.Exp(-t * 26f) * 0.6f);
                case "boom": return Make(k, 0.9f, t => (N() * 0.7f + S(60f - t * 30f, t)) * Mathf.Exp(-t * 5f));
                case "whistle": return Make(k, 0.7f, t => S(2300f + S(32f, t) * 120f, t) * (t < 0.62f ? 0.28f : 0f));
                case "beep": return Make(k, 0.22f, t => S(440f, t) * (t < 0.18f ? 0.4f : 0f));
                case "go": return Make(k, 0.6f, t => S(880f, t) * (t < 0.52f ? 0.4f : 0f));
                case "dig": return Make(k, 0.1f, t => N() * Mathf.Exp(-t * 40f) * 0.5f);
                case "crowd": return Make(k, 2.6f, t => N() * Mathf.Sin(Mathf.Clamp01(t / 2.6f) * Mathf.PI) * 0.4f);
                case "engine": { return Make(k, 0.5f, t => (Mathf.Repeat(t * 80f, 1f) - 0.5f) * 0.4f + (Mathf.Repeat(t * 40f, 1f) - 0.5f) * 0.4f + Tri(160f, t) * 0.1f); }
            }
            return Get("move");
        }
        /// <summary>A 16-bar loop from a seed: bass, chords, melody and drums.</summary>
        public static AudioClip Tune(string key, int seed, float bpm, bool minor)
        {
            string k = "tune_" + key; AudioClip c; if (clips.TryGetValue(k, out c) && c != null) return c;
            System.Random r = new System.Random(seed); float beat = 60f / bpm; int steps = 64; int[] scale = minor ? new[] { 0, 2, 3, 5, 7, 8, 10 } : new[] { 0, 2, 4, 5, 7, 9, 11 }; int[][] prog = minor ? new[] { new[] { 0, 5, 2, 6 }, new[] { 0, 3, 5, 4 } } : new[] { new[] { 0, 4, 5, 3 }, new[] { 0, 5, 3, 4 } };
            int[] pr = prog[r.Next(2)]; float root = 110f * Mathf.Pow(2f, r.Next(0, 6) / 12f); int[] mel = new int[steps]; int at = 4;
            for (int i = 0; i < steps; i++) { if (i >= 32 && i < 48) { mel[i] = mel[i - 32]; continue; } if (r.NextDouble() < (i % 2 == 0 ? 0.28 : 0.6)) { mel[i] = -99; continue; } at = Mathf.Clamp(at + r.Next(-2, 3), 0, 11); mel[i] = at; }
            Func<int, float> hz = d => root * Mathf.Pow(2f, (scale[((d % 7) + 7) % 7] + 12 * Mathf.FloorToInt(d / 7f)) / 12f);
            float st = beat * 0.5f; int len = (int)(steps * st * Rate); float[] o = new float[len];
            for (int i = 0; i < steps; i++)
            {
                int ch = pr[i / 8 % 4]; int s0 = (int)(i * st * Rate), n = Mathf.Min((int)(st * Rate * 1.9f), len - s0); float fb = hz(ch) * 0.5f, f1 = hz(ch + (i % 4 == 1 ? 2 : i % 4 == 3 ? 4 : 0)) * 2f, fm = mel[i] > -50 ? hz(mel[i]) * 2f : 0f;
                for (int j = 0; j < n; j++)
                {
                    float t = j / (float)Rate, v = Tri(fb, t) * Mathf.Exp(-t * 5f) * 0.26f + Sq(f1, t) * Mathf.Exp(-t * 14f) * 0.045f; if (fm > 0f) v += (Tri(fm, t) * 0.13f + Sq(fm * 1.003f, t) * 0.025f) * Mathf.Exp(-t * 4.5f);
                    if (i % 4 == 0) v += S(95f - Mathf.Min(50f, t * 500f), t) * Mathf.Exp(-t * 17f) * 0.42f; if (i % 4 == 2) v += N() * Mathf.Exp(-t * 24f) * 0.11f; if (i % 2 == 1) v += N() * Mathf.Exp(-t * 70f) * 0.05f; o[s0 + j] += v;
                }
            }
            c = AudioClip.Create("wp_" + k, len, 1, Rate, false); c.SetData(o, 0); return clips[k] = c;
        }
    }

    public partial class WeeKPlay : MonoBehaviour
    {
        public static WeeKPlay I;
        public static WeeKPlay Ensure() { if (I == null) { GameObject g = new GameObject("WeeKPlay5"); DontDestroyOnLoad(g); I = g.AddComponent<WeeKPlay>(); } return I; }
        public static bool Seated { get { return I != null && I.seated; } }

        public static readonly Vector3 Far = new Vector3(0f, 900f, 14000f);
        static readonly Color Ink = new Color(0.035f, 0.045f, 0.085f), Acc = new Color(0.25f, 0.62f, 1f), Soft = new Color(1f, 1f, 1f, 0.09f);
        static readonly Color[] Cols = { new Color(0.25f, 0.6f, 1f), new Color(1f, 0.4f, 0.45f), new Color(0.35f, 0.85f, 0.5f), new Color(1f, 0.75f, 0.25f), new Color(0.75f, 0.45f, 1f), new Color(1f, 0.5f, 0.85f) };

        public Camera Cam; public RenderTexture Rt; public Material Mat; Canvas canvas; RectTransform ui, page, hud, over; Transform stage; Light sun; AudioSource fx, music, hum;
        FlatTv tv; bool on, seated; int flat = -1; Action leaveSeat; RawImage full; GameObject touch;
        public WpSave Save; WpUser user; WpGame game; string screen = ""; float clock;
        public bool On { get { return on; } }
        public int Flat { get { return flat; } }
        public WpGame Game { get { return game; } }

        // ------------------------------------------------------------------ the catalogue
        public static readonly List<WpInfo> Games = new List<WpInfo>
        {
            new WpInfo { id = "bulut", name = "BULUT ADALARI", kind = "3B platform · macera", price = 0, players = 8, gb = "4,1 GB", a = new Color(0.35f, 0.75f, 1f), b = new Color(1f, 0.75f, 0.45f), desc = "Gökyüzündeki adalarda koş, zıpla, yıldızları topla. 20 bölüm ve arkadaşlarla yarış.", how = "WASD koş · BOŞLUK zıpla (havada bir daha) · Fare kamera", make = () => new WpSky() },
            new WpInfo { id = "turbo", name = "TURBO LİGA", kind = "Yarış · 8 pist", price = 1500, players = 8, gb = "18,6 GB", a = new Color(1f, 0.35f, 0.2f), b = new Color(0.2f, 0.1f, 0.35f), desc = "Sekiz araç, sekiz pist, drift ve nitro. Şampiyonayı kazan, garajını doldur, arkadaşlarınla yarış.", how = "W gaz · S fren · A/D direksiyon · BOŞLUK drift · SHIFT nitro", make = () => new WpRace() },
            new WpInfo { id = "saha", name = "HALI SAHA 27", kind = "Spor · futbol 5'e 5", price = 2000, players = 10, gb = "22,4 GB", a = new Color(0.2f, 0.7f, 0.35f), b = new Color(0.05f, 0.2f, 0.15f), desc = "Tel örgülü halı sahada 5'e 5 maç. Kupa, lig ve arkadaşlarla online maç.", how = "WASD koş · BOŞLUK pas · Sol tık şut (basılı tut) · SHIFT depar · E top kap / oyuncu değiştir", make = () => new WpFoot() },
            new WpInfo { id = "kale", name = "SON KALE", kind = "Hayatta kalma · zombi", price = 2500, players = 4, gb = "27,9 GB", a = new Color(0.55f, 0.75f, 0.25f), b = new Color(0.12f, 0.1f, 0.14f), desc = "Her gece daha kalabalık geliyorlar. Silah al, taret kur, kaleni koru. 4 kişiye kadar birlikte.", how = "WASD yürü · Fare nişan · Sol tık ateş · R doldur · 1-5 silah · E yapı kur", make = () => new WpFort() },
            new WpInfo { id = "blok", name = "BLOK DİYARI", kind = "Sandbox · inşa", price = 3000, players = 8, gb = "9,2 GB", a = new Color(0.45f, 0.65f, 0.3f), b = new Color(0.45f, 0.3f, 0.2f), desc = "Kaz, topla, üret, inşa et. Yaratıcı mod ve hayatta kalma, kayıtlı dünyalar, birlikte inşa.", how = "WASD yürü · Sol tık kır · Sağ tık koy · 1-9 blok · E çanta · F uç", make = () => new WpBlok() },
            new WpInfo { id = "yumruk", name = "YUMRUK KRALI", kind = "Dövüş · 8 dövüşçü", price = 1800, players = 2, gb = "14,3 GB", a = new Color(0.9f, 0.2f, 0.35f), b = new Color(0.15f, 0.05f, 0.2f), desc = "Sekiz dövüşçü, kombolar ve özel vuruşlar. Kule modunda krala ulaş, arkadaşını ringe çağır.", how = "A/D yürü · W zıpla · S blok · Sol tık yumruk · Sağ tık tekme · E ağır · Q özel", make = () => new WpFight() },
        };
        public static WpInfo Info(string id) { foreach (WpInfo g in Games) if (g.id == id) return g; return null; }
        public bool Owned(WpInfo g) { return g.price == 0 || Save.owned.Contains(g.id); }

        // ------------------------------------------------------------------ power
        void Setup()
        {
            if (Cam != null) return;
            try { Save = JsonUtility.FromJson<WpSave>(PlayerPrefs.GetString("wp5", "")); } catch { }
            if (Save == null) Save = new WpSave();
            int w = GInput.Light ? 1280 : 1920, h = w * 9 / 16;
            Rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { name = "WeeKPlay5", antiAliasing = GInput.Light ? 1 : 4 }; Rt.Create();
            stage = new GameObject("WpStage").transform; stage.SetParent(transform, false); stage.position = Far;
            GameObject c = new GameObject("WpCam"); c.transform.SetParent(transform, false); Cam = c.AddComponent<Camera>(); Cam.targetTexture = Rt; Cam.clearFlags = CameraClearFlags.SolidColor; Cam.backgroundColor = Ink; Cam.nearClipPlane = 0.2f; Cam.farClipPlane = 700f; Cam.depth = -20; Cam.transform.position = Far;
            sun = new GameObject("WpSun").AddComponent<Light>(); sun.transform.SetParent(transform, false); sun.type = LightType.Directional; sun.shadows = LightShadows.Soft; sun.enabled = false;
            GameObject cv = new GameObject("WpCanvas", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler)); cv.transform.SetParent(transform, false); canvas = cv.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = Cam; canvas.planeDistance = 0.3f;
            UnityEngine.UI.CanvasScaler s = cv.GetComponent<UnityEngine.UI.CanvasScaler>(); s.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080);
            ui = UIFactory.Full(cv.transform, "Ui"); hud = UIFactory.Full(ui, "Hud"); page = UIFactory.Full(ui, "Page"); over = UIFactory.Full(ui, "Over");
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit"); if (sh == null) sh = Shader.Find("Unlit/Texture"); Mat = new Material(sh); Mat.mainTexture = Rt; if (Mat.HasProperty("_BaseMap")) Mat.SetTexture("_BaseMap", Rt); if (Mat.HasProperty("_BaseColor")) Mat.SetColor("_BaseColor", Color.white);
            fx = gameObject.AddComponent<AudioSource>(); music = gameObject.AddComponent<AudioSource>(); music.loop = true; hum = gameObject.AddComponent<AudioSource>(); hum.loop = true;
            foreach (AudioSource a in new[] { fx, music, hum }) { a.playOnAwake = false; a.spatialBlend = 0f; }
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += Before; UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += After;
            if (NetSession.I != null) NetSession.I.PlayReceived += OnPlay;
        }
        void OnDestroy() { UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= Before; UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= After; if (NetSession.I != null) NetSession.I.PlayReceived -= OnPlay; if (Rt != null) Rt.Release(); }

        // the console's world has its own daylight: swapped in while its camera draws, and back afterwards
        public Color SunCol = Color.white, Sky = new Color(0.55f, 0.7f, 0.9f), Ground = new Color(0.35f, 0.35f, 0.33f); public float SunPow = 1.2f; public Vector3 SunDir = new Vector3(48f, 40f, 0f); public float Fog = 0f; public Color FogCol = Color.white;
        struct Env { public Color s, e, g, fc; public UnityEngine.Rendering.AmbientMode m; public bool f; public float fd; public FogMode fm; public bool sunOn; } Env env; Light citySun; bool swapped;
        public void Look(Color sky, Color horizon, float fog, float sunPow, Color sunCol, Vector3 dir, Color? ground = null) { Cam.backgroundColor = horizon; Sky = sky; FogCol = horizon; Fog = fog; SunPow = sunPow; SunCol = sunCol; SunDir = dir; Ground = ground ?? new Color(0.32f, 0.31f, 0.3f); }
        void Before(UnityEngine.Rendering.ScriptableRenderContext x, Camera c)
        {
            if (c != Cam || swapped) return; swapped = true;
            env = new Env { s = RenderSettings.ambientSkyColor, e = RenderSettings.ambientEquatorColor, g = RenderSettings.ambientGroundColor, m = RenderSettings.ambientMode, f = RenderSettings.fog, fd = RenderSettings.fogDensity, fc = RenderSettings.fogColor, fm = RenderSettings.fogMode };
            DayNightCycle dn = GameManager.I != null ? GameManager.I.DayNight : null; citySun = dn != null ? dn.Sun : null; if (citySun != null) { env.sunOn = citySun.enabled; citySun.enabled = false; }
            sun.enabled = true; sun.color = SunCol; sun.intensity = SunPow; sun.transform.rotation = Quaternion.Euler(SunDir); sun.shadowStrength = 0.65f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight; RenderSettings.ambientSkyColor = Sky; RenderSettings.ambientEquatorColor = Color.Lerp(Sky, Ground, 0.5f); RenderSettings.ambientGroundColor = Ground;
            RenderSettings.fog = Fog > 0f; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = Fog; RenderSettings.fogColor = FogCol;
        }
        void After(UnityEngine.Rendering.ScriptableRenderContext x, Camera c)
        {
            if (c != Cam || !swapped) return; swapped = false; sun.enabled = false; if (citySun != null) citySun.enabled = env.sunOn;
            RenderSettings.ambientMode = env.m; RenderSettings.ambientSkyColor = env.s; RenderSettings.ambientEquatorColor = env.e; RenderSettings.ambientGroundColor = env.g; RenderSettings.fog = env.f; RenderSettings.fogDensity = env.fd; RenderSettings.fogColor = env.fc; RenderSettings.fogMode = env.fm;
        }

        public void PowerOn(FlatTv t, int flatIndex)
        {
            Setup(); if (on && tv != t) PowerOff();
            if (on) return; on = true; tv = t; flat = flatIndex; gameObject.SetActive(true); Cam.enabled = true; canvas.gameObject.SetActive(true); tv.Show(Mat); user = null; StopGame(); Boot(); Beat();
        }
        public void PowerOff()
        {
            if (!on) return; if (seated) Stand(); StopGame(); SetRoom(0, ""); on = false; Store(); music.Stop(); hum.Stop(); fx.Stop(); Cam.enabled = false; canvas.gameObject.SetActive(false); if (tv != null) tv.Show(null); tv = null; Beat();
        }
        public void Sit(Action onStand)
        {
            if (!on) return; seated = true; leaveSeat = onStand; GameManager.I.OpenModal("pc"); City(false); if (screen == "wait") Users();
            if (GInput.Mobile) { TouchPad(true); } ApplyFull();
        }
        public void Stand() { if (!seated) return; seated = false; City(true); if (full != null) full.gameObject.SetActive(false); TouchPad(false); if (GameManager.I != null) GameManager.I.CloseModal(); Action a = leaveSeat; leaveSeat = null; if (a != null) a(); }

        int cityMask; Camera cityCam;
        /// <summary>While somebody plays, the city's gauges are hidden; on the full screen the city is not drawn at all.</summary>
        void City(bool show)
        {
            UIManager u = GameManager.I != null ? GameManager.I.UI : null; if (u != null && u.WorldCanvas != null) u.WorldCanvas.enabled = show;
            bool blind = !show && (Save.full || GInput.Mobile); if (cityCam != null && !blind) { cityCam.cullingMask = cityMask; cityCam = null; } else if (cityCam == null && blind && Camera.main != null) { cityCam = Camera.main; cityMask = cityCam.cullingMask; cityCam.cullingMask = 0; }
        }
        void ApplyFull()
        {
            bool w = seated && (Save.full || GInput.Mobile); if (seated) City(false);
            if (w && full == null) { RectTransform r = UIFactory.Full(GameManager.I.UI.ModalCanvas.transform, "WpFull"); Image back = r.gameObject.AddComponent<Image>(); back.color = Color.black; full = UIFactory.Raw(r, "Pic", Color.white); full.texture = Rt; AspectRatioFitter f = full.gameObject.AddComponent<AspectRatioFitter>(); f.aspectMode = AspectRatioFitter.AspectMode.FitInParent; f.aspectRatio = 16f / 9f; fullRoot = r.gameObject; }
            if (fullRoot != null) { fullRoot.SetActive(w); if (full != null) full.gameObject.SetActive(w); if (touch != null) touch.transform.SetAsLastSibling(); }
        }
        GameObject fullRoot;

        // ------------------------------------------------------------------ saving
        public void Store() { if (Save == null) return; PlayerPrefs.SetString("wp5", JsonUtility.ToJson(Save)); PlayerPrefs.Save(); }
        public float Get(string k, float d = 0f) { if (user == null) return d; int i = user.keys.IndexOf(k); return i < 0 ? d : user.vals[i]; }
        public void Set(string k, float v) { if (user == null) return; int i = user.keys.IndexOf(k); if (i < 0) { user.keys.Add(k); user.vals.Add(v); } else user.vals[i] = v; dirty = 2f; }
        float dirty; public string UserName { get { return user != null ? user.name : "Oyuncu"; } } public string UserKey { get { return user != null ? Save.users.IndexOf(user).ToString() : "0"; } }

        // ------------------------------------------------------------------ sound
        public void Snd(string k, float vol = 1f, float pitch = 1f) { if (fx == null) return; fx.pitch = pitch; fx.PlayOneShot(WpSound.Get(k), vol * Loud); }
        float Loud { get { return Save.vol * GameSettings.MasterVolume * GameSettings.SfxVolume * Near; } }
        float Near { get { if (seated) return 1f; PlayerController p = GameManager.I != null ? GameManager.I.Player : null; if (p == null || tv == null) return 0f; return Mathf.Clamp01(1f - Vector3.Distance(p.transform.position, tv.transform.position) / 14f); } }
        public void Tune(string k, int seed, float bpm, bool minor) { if (k == null) { music.Stop(); return; } music.clip = WpSound.Tune(k, seed, bpm, minor); music.Play(); }
        public void Hum(string k, float vol, float pitch) { if (k == null || vol <= 0f) { if (hum.isPlaying) hum.Stop(); return; } AudioClip c = WpSound.Get(k); if (hum.clip != c || !hum.isPlaying) { hum.clip = c; hum.Play(); } hum.volume = vol * Loud; hum.pitch = pitch; }

        // ------------------------------------------------------------------ drawing helpers (1920 x 1080, x/y from the top left)
        public static RectTransform At(RectTransform r, float x, float y, float w, float h) { r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h); return r; }
        public RectTransform Hud { get { return hud; } }
        public void ClearHud() { Wipe(hud); }
        static void Wipe(RectTransform r) { for (int i = r.childCount - 1; i >= 0; i--) { GameObject g = r.GetChild(i).gameObject; g.SetActive(false); Destroy(g); } }
        public Text Txt(RectTransform p, string s, float x, float y, float w, float h, int size, Color c, TextAnchor a = TextAnchor.MiddleLeft, bool bold = true) { Text t = UIFactory.Label(p, "T", s, size, c, a, bold ? UITheme.Display : UITheme.Body); At(t.rectTransform, x, y, w, h); return t; }
        public Image Pan(RectTransform p, float x, float y, float w, float h, Color c, float round = 1f) { Image i = UIFactory.Img(p, "P", round > 0f ? UIFactory.Rounded : UIFactory.White, c); if (round > 0f) { i.type = Image.Type.Sliced; i.pixelsPerUnitMultiplier = round; } At(i.rectTransform, x, y, w, h); return i; }
        /// <summary>A name over something in the game's world.</summary>
        public void Over(Text t, Vector3 world) { Vector3 v = Cam.WorldToViewportPoint(world); bool vis = v.z > 0.5f && v.z < 120f; if (t.enabled != vis) t.enabled = vis; if (vis) t.rectTransform.anchoredPosition = new Vector2(v.x * 1920f - t.rectTransform.sizeDelta.x * 0.5f, (v.y - 1f) * 1080f + t.rectTransform.sizeDelta.y); }

        // ------------------------------------------------------------------ things to choose: arrows, stick, mouse or finger
        class It { public RectTransform r; public Action go, focus; public Image frame; public Image bg; }
        readonly List<It> items = new List<It>(); int sel; Action backTo;
        void Fresh(string name, Action back) { screen = name; Wipe(page); items.Clear(); sel = 0; backTo = back; tickPage = null; }
        Action<float> tickPage;
        It Add(RectTransform r, Action go, Action focus = null, float round = 1f)
        {
            Image f = UIFactory.Img(r, "Focus", UIFactory.Rounded, Color.white); f.type = Image.Type.Sliced; f.fillCenter = false; f.pixelsPerUnitMultiplier = round; RectTransform q = f.rectTransform; q.anchorMin = Vector2.zero; q.anchorMax = Vector2.one; q.offsetMin = new Vector2(-7, -7); q.offsetMax = new Vector2(7, 7); f.enabled = false;
            It i = new It { r = r, go = go, focus = focus, frame = f }; items.Add(i); return i;
        }
        It Btn(RectTransform p, string s, float x, float y, float w, float h, Action go, Color? c = null, int size = 26, Action focus = null)
        {
            Image b = Pan(p, x, y, w, h, c ?? new Color(1f, 1f, 1f, 0.1f), 1.4f); Text t = UIFactory.Label(b.rectTransform, "L", s, size, Color.white, TextAnchor.MiddleCenter, UITheme.Display); t.rectTransform.offsetMin = new Vector2(10, 0); t.rectTransform.offsetMax = new Vector2(-10, 0);
            It i = Add(b.rectTransform, go, focus, 1.2f); i.bg = b; return i;
        }
        void Select(int i, bool quiet = false) { if (items.Count == 0) return; sel = Mathf.Clamp(i, 0, items.Count - 1); if (!quiet) Snd("move", 0.8f); if (items[sel].focus != null) items[sel].focus(); }
        static Vector2 Mid(RectTransform r) { Vector3[] c = new Vector3[4]; r.GetWorldCorners(c); Vector3 m = (c[0] + c[2]) * 0.5f; return r.root.InverseTransformPoint(m); }
        Vector2 UiPos(RectTransform r) { Vector3[] c = new Vector3[4]; r.GetWorldCorners(c); Vector3 m = ui.InverseTransformPoint((c[0] + c[2]) * 0.5f); return new Vector2(m.x, m.y); }
        void Navigate()
        {
            if (items.Count == 0) { if (pad.bDown && backTo != null) { Snd("back"); backTo(); } return; }
            if (pad.navX != 0 || pad.navY != 0)
            {
                Vector2 p = UiPos(items[sel].r); float best = 1e9f; int to = -1;
                for (int i = 0; i < items.Count; i++)
                {
                    if (i == sel || !items[i].r.gameObject.activeInHierarchy) continue; Vector2 d = UiPos(items[i].r) - p; float al = d.x * pad.navX + d.y * pad.navY, ac = Mathf.Abs(d.x * pad.navY) + Mathf.Abs(d.y * pad.navX);
                    if (al < 8f) continue; float s = al + ac * 2.6f; if (s < best) { best = s; to = i; }
                }
                if (to >= 0) Select(to);
            }
            if (pad.pointing)
                for (int i = 0; i < items.Count; i++) { if (!items[i].r.gameObject.activeInHierarchy) continue; Vector3[] c = new Vector3[4]; items[i].r.GetWorldCorners(c); Vector3 a = ui.InverseTransformPoint(c[0]), b = ui.InverseTransformPoint(c[2]); Vector2 q = new Vector2((pad.point.x - 0.5f) * ui.rect.width, (pad.point.y - 0.5f) * ui.rect.height); if (q.x > a.x && q.x < b.x && q.y > a.y && q.y < b.y) { if (moved && i != sel) Select(i); if (tap && i == sel) { Press(); return; } if (tap) { Select(i, true); Press(); return; } } }
            if (sel < items.Count && pad.aDown) { Press(); return; }
            if (pad.bDown && backTo != null) { Snd("back"); backTo(); }
        }
        void Press() { Snd("ok"); Action a = items[sel].go; if (a != null) a(); }

        // ------------------------------------------------------------------ input
        WpPad pad; bool moved, tap; Vector3 lastMouse; float navWait; Vector2 lastNav; static readonly HashSet<string> tHeld = new HashSet<string>(), tDown = new HashSet<string>(); static Vector2 tStick, tLook; bool touchTap; Vector2 touchAt;
        void ReadPad()
        {
            pad = new WpPad(); moved = tap = false; if (!seated || TouchKeyboard.IsOpen || !Application.isFocused && !Application.isBatchMode) { tDown.Clear(); return; }
            Func<KeyCode, bool> K = k => Input.GetKey(k), D = k => Input.GetKeyDown(k); UnityEngine.InputSystem.Gamepad g = GInput.Mobile ? null : UnityEngine.InputSystem.Gamepad.current;
            pad.move = new Vector2((K(KeyCode.D) || K(KeyCode.RightArrow) ? 1 : 0) - (K(KeyCode.A) || K(KeyCode.LeftArrow) ? 1 : 0), (K(KeyCode.W) || K(KeyCode.UpArrow) ? 1 : 0) - (K(KeyCode.S) || K(KeyCode.DownArrow) ? 1 : 0)) + tStick;
            bool mouse = !GInput.Mobile;
            if (mouse) { pad.look = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * GameSettings.Sensitivity; pad.wheel = Input.mouseScrollDelta.y; } pad.look += tLook; tLook = Vector2.zero;
            pad.a = K(KeyCode.Space) || tHeld.Contains("A"); pad.aDown = D(KeyCode.Space) || D(KeyCode.Return) || D(KeyCode.KeypadEnter) || tDown.Contains("A");
            pad.b = K(KeyCode.Escape) || K(KeyCode.Backspace) || tHeld.Contains("B"); pad.bDown = esc || D(KeyCode.Backspace) && !typing || tDown.Contains("B");
            pad.x = K(KeyCode.E) || tHeld.Contains("X"); pad.xDown = D(KeyCode.E) || tDown.Contains("X"); pad.y = K(KeyCode.Q) || tHeld.Contains("Y"); pad.yDown = D(KeyCode.Q) || tDown.Contains("Y");
            pad.run = K(KeyCode.LeftShift) || tHeld.Contains("R"); pad.fire = mouse && Input.GetMouseButton(0) || tHeld.Contains("F"); pad.fireDown = mouse && Input.GetMouseButtonDown(0) || tDown.Contains("F"); pad.fireUp = mouse && Input.GetMouseButtonUp(0); pad.aim = mouse && Input.GetMouseButton(1); pad.aimDown = mouse && Input.GetMouseButtonDown(1); pad.start = esc || tDown.Contains("S");
            for (int i = 1; i <= 9; i++) if (D(KeyCode.Alpha0 + i)) pad.num = i; tHeldFire = tHeld.Contains("F");
            if (g != null)
            {
                Vector2 l = g.leftStick.ReadValue() + g.dpad.ReadValue(); if (l.magnitude > 0.18f) pad.move += l; Vector2 r = g.rightStick.ReadValue(); if (r.magnitude > 0.15f) pad.look += r * Time.unscaledDeltaTime * 90f;
                pad.a |= g.buttonSouth.isPressed; pad.aDown |= g.buttonSouth.wasPressedThisFrame; pad.b |= g.buttonEast.isPressed; pad.bDown |= g.buttonEast.wasPressedThisFrame; pad.x |= g.buttonWest.isPressed; pad.xDown |= g.buttonWest.wasPressedThisFrame; pad.y |= g.buttonNorth.isPressed; pad.yDown |= g.buttonNorth.wasPressedThisFrame;
                pad.run |= g.leftShoulder.isPressed; pad.fire |= g.rightTrigger.isPressed; pad.fireDown |= g.rightTrigger.wasPressedThisFrame; pad.aim |= g.leftTrigger.isPressed; pad.aimDown |= g.leftTrigger.wasPressedThisFrame; pad.start |= g.startButton.wasPressedThisFrame; if (g.rightShoulder.wasPressedThisFrame) pad.wheel -= 1f;
            }
            pad.move = Vector2.ClampMagnitude(pad.move, 1f);
            // one step per press in the menus, then a steady repeat
            Vector2 nv = Mathf.Abs(pad.move.x) > Mathf.Abs(pad.move.y) ? new Vector2(pad.move.x > 0.5f ? 1 : pad.move.x < -0.5f ? -1 : 0, 0) : new Vector2(0, pad.move.y > 0.5f ? 1 : pad.move.y < -0.5f ? -1 : 0); if (typing) nv = Vector2.zero;
            navWait -= Time.unscaledDeltaTime; if (nv != lastNav) { navWait = 0f; } if (nv != Vector2.zero && navWait <= 0f) { pad.navX = (int)nv.x; pad.navY = (int)nv.y; navWait = nv != lastNav ? 0.38f : 0.13f; } lastNav = nv;
            // the mouse: where on the television does it point?
            if (mouse)
            {
                Vector3 m = Input.mousePosition; moved = (m - lastMouse).sqrMagnitude > 4f; lastMouse = m; tap = pad.fireDown; Vector2 uv;
                if (Save.full && full != null) { Vector2 q; RectTransformUtility.ScreenPointToLocalPointInRectangle(full.rectTransform, m, null, out q); Rect r = full.rectTransform.rect; uv = new Vector2((q.x - r.x) / r.width, (q.y - r.y) / r.height); }
                else { Camera mc = Camera.main; Ray ray = mc != null ? mc.ScreenPointToRay(m) : new Ray(); uv = Vector2.one * -1f; if (tv != null) { Plane pl = new Plane(tv.transform.forward, tv.transform.position); float e; if (pl.Raycast(ray, out e)) { Vector3 h = tv.transform.InverseTransformPoint(ray.GetPoint(e)); uv = new Vector2(h.x + 0.5f, h.y + 0.5f); } } }
                pad.point = uv; pad.pointing = uv.x > 0f && uv.x < 1f && uv.y > 0f && uv.y < 1f;
            }
            else if (touchTap) { pad.point = touchAt; pad.pointing = true; tap = true; moved = true; touchTap = false; }
            tDown.Clear();
        }
        bool esc, typing, tHeldFire;
        /// <summary>Escape belongs to the console while somebody sits before it.</summary>
        public void Escape() { esc = true; }

        void TouchPad(bool show)
        {
            if (!GInput.Mobile) return;
            if (touch == null)
            {
                RectTransform r = UIFactory.Full(GameManager.I.UI.ModalCanvas.transform, "WpTouch"); touch = r.gameObject;
                Image look = UIFactory.Img(r, "Look", UIFactory.White, new Color(0, 0, 0, 0.004f)); look.raycastTarget = true; WpTouch lt = look.gameObject.AddComponent<WpTouch>(); lt.look = true; lt.tapped = p => { touchTap = true; Vector2 q; RectTransformUtility.ScreenPointToLocalPointInRectangle(full.rectTransform, p, null, out q); Rect fr = full.rectTransform.rect; touchAt = new Vector2((q.x - fr.x) / fr.width, (q.y - fr.y) / fr.height); };
                Image st = UIFactory.Img(r, "Stick", UIFactory.Circle, new Color(1, 1, 1, 0.12f)); st.raycastTarget = true; Pin(st.rectTransform, new Vector2(0, 0), new Vector2(210, 210), 300); st.gameObject.AddComponent<WpTouch>().stick = true;
                string[] k = { "A", "B", "X", "Y", "F", "R", "S" }, n = { "A", "B", "X", "Y", "●", "⇧", "≡" }; Vector2[] at = { new Vector2(-170, 110), new Vector2(-70, 210), new Vector2(-290, 210), new Vector2(-180, 310), new Vector2(-330, 90), new Vector2(-70, 350), new Vector2(-70, 960) };
                for (int i = 0; i < k.Length; i++) { Image b = UIFactory.Img(r, "B" + k[i], UIFactory.Circle, new Color(1, 1, 1, 0.16f)); b.raycastTarget = true; Pin(b.rectTransform, new Vector2(1, 0), at[i], i == 6 ? 70 : 104); b.gameObject.AddComponent<WpTouch>().key = k[i]; UIFactory.Label(b.rectTransform, "L", n[i], 34, Color.white, TextAnchor.MiddleCenter, UITheme.Display); }
            }
            touch.SetActive(show); if (!show) { tHeld.Clear(); tStick = Vector2.zero; }
        }
        static void Pin(RectTransform r, Vector2 a, Vector2 p, float s) { r.anchorMin = r.anchorMax = a; r.pivot = new Vector2(0.5f, 0.5f); r.anchoredPosition = p; r.sizeDelta = new Vector2(s, s); }
        public class WpTouch : MonoBehaviour, UnityEngine.EventSystems.IPointerDownHandler, UnityEngine.EventSystems.IPointerUpHandler, UnityEngine.EventSystems.IDragHandler
        {
            public string key; public bool stick, look; public Action<Vector2> tapped; float t0; Vector2 from;
            public void OnPointerDown(UnityEngine.EventSystems.PointerEventData e) { t0 = Time.unscaledTime; from = e.position; if (key != null) { tHeld.Add(key); tDown.Add(key); } if (stick) OnDrag(e); }
            public void OnPointerUp(UnityEngine.EventSystems.PointerEventData e) { if (key != null) tHeld.Remove(key); if (stick) tStick = Vector2.zero; if (look && Time.unscaledTime - t0 < 0.3f && (e.position - from).magnitude < 30f && tapped != null) tapped(e.position); }
            public void OnDrag(UnityEngine.EventSystems.PointerEventData e) { if (look) tLook += e.delta / Mathf.Max(1f, Screen.height) * 80f * GameSettings.Sensitivity * 0.6f; if (stick) { Vector2 q; RectTransform r = (RectTransform)transform; RectTransformUtility.ScreenPointToLocalPointInRectangle(r, e.position, null, out q); tStick = Vector2.ClampMagnitude(q / (r.rect.width * 0.42f), 1f); } }
        }

        // ------------------------------------------------------------------ every frame
        void Update()
        {
            if (!on) return; float dt = Mathf.Min(0.05f, Time.unscaledDeltaTime); clock += dt;
            if (tv == null) { PowerOff(); return; }
            if (seated) { Time.timeScale = 1f; if (GameManager.I != null && !GameManager.I.PcOpen) { Stand(); } }
            music.volume = Save.music * Save.vol * GameSettings.MasterVolume * GameSettings.MusicVolume * 0.7f * Near;
            ReadPad(); esc = false;
            if (seated && Input.GetKeyDown(KeyCode.F11) == false && Input.GetKeyDown(KeyCode.F2)) { Save.full = !Save.full; ApplyFull(); Store(); }
            if (seated && !typing && Input.GetKeyDown(KeyCode.V)) ToggleMic();
            if (dirty > 0f) { dirty -= dt; if (dirty <= 0f) Store(); }
            NetTick(dt);
            bool g = screen == "game"; CursorFor(g && seated && game != null && grab);
            if (g && game != null)
            {
                game.P = pad; if (pad.start && items.Count == 0) { PauseMenu(); return; }
                if (!game.online && !seated) { }   // nobody plays: the game waits
                else game.Tick(dt);
            }
            else
            {
                if (game != null && (game.online || !game.paused)) { game.P = new WpPad(); game.Tick(dt); }
                if (tickPage != null) tickPage(dt); if (seated) Navigate();
            }
            for (int i = 0; i < items.Count; i++) { bool s = i == sel && seated; It t = items[i]; if (t.frame == null) continue; if (t.frame.enabled != s) t.frame.enabled = s; if (s) t.frame.color = new Color(1f, 1f, 1f, 0.7f + 0.3f * Mathf.Sin(clock * 5f)); t.r.localScale = Vector3.one; }
            ToastTick(dt); if (hideUi > 0f) { hideUi -= dt; if (hideUi <= 0f) ui.localScale = Vector3.zero; }
        }
        /// <summary>A game that turns a camera with the mouse hides and holds the pointer.</summary>
        public bool grab;
        void CursorFor(bool hold) { if (!seated || GInput.Mobile) return; Cursor.lockState = hold ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !hold; }

        // ------------------------------------------------------------------ small messages and trophies
        RectTransform toast; float toastT; readonly Queue<string[]> toasts = new Queue<string[]>();
        public void Toast(string a, string b) { toasts.Enqueue(new[] { a, b }); }
        void ToastTick(float dt)
        {
            if (toast == null) { if (toasts.Count == 0) return; string[] m = toasts.Dequeue(); toast = Pan(over, 1420, -110, 470, 96, new Color(0.05f, 0.06f, 0.11f, 0.95f), 1.4f).rectTransform; Pan(toast, 18, 18, 60, 60, Acc, 1.2f); Txt(toast, "W5", 18, 18, 60, 60, 24, Color.white, TextAnchor.MiddleCenter); Txt(toast, m[0], 96, 10, 360, 36, 22, Color.white); Txt(toast, m[1], 96, 46, 360, 36, 19, new Color(1, 1, 1, 0.7f), TextAnchor.MiddleLeft, false); toastT = 0f; return; }
            toastT += dt; float k = Mathf.Clamp01(toastT * 4f) * Mathf.Clamp01((3.4f - toastT) * 4f); toast.anchoredPosition = new Vector2(1420, Mathf.Lerp(110, -34, k)); if (toastT > 3.5f) { Destroy(toast.gameObject); toast = null; }
        }
        public void Trophy(string id, string name, int coins = 0)
        {
            string k = "kupa." + id; if (user == null || Get(k) > 0f) return; Set(k, 1f); Set("kupa", Get("kupa") + 1f); Snd("trophy"); Toast("KUPA KAZANDIN", name);
        }
    }

    public partial class WeeKPlay
    {
        // ------------------------------------------------------------------ boot
        void Boot()
        {
            Fresh("boot", null); ClearHud(); Cam.backgroundColor = Color.black; Tune(null, 0, 0, false); Snd("boot");
            Image bg = UIFactory.Img(page, "Bg", UIFactory.White, new Color(0.01f, 0.01f, 0.025f)); RectTransform logo = UIFactory.Place(page, "Logo", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 400));
            List<Image> dots = new List<Image>(); for (int i = 0; i < 90; i++) { Image d = UIFactory.Img(page, "D", UIFactory.Circle, new Color(0.4f, 0.7f, 1f, 0f)); dots.Add(d); }
            Image ring = UIFactory.Img(logo, "Ring", UIFactory.Circle, Acc); At(ring.rectTransform, 350, 0, 200, 200); Image hole = UIFactory.Img(logo, "Hole", UIFactory.Circle, new Color(0.01f, 0.01f, 0.025f)); At(hole.rectTransform, 366, 16, 168, 168);
            Text five = Txt(logo, "W5", 350, 0, 200, 200, 84, Color.white, TextAnchor.MiddleCenter); Text name = Txt(logo, "WeeK Play 5", 0, 230, 900, 110, 78, Color.white, TextAnchor.MiddleCenter); Text sub = Txt(logo, "", 0, 340, 900, 50, 26, new Color(1, 1, 1, 0.6f), TextAnchor.MiddleCenter, false);
            float t = 0f; System.Random r = new System.Random(5); Vector3[] v = new Vector3[dots.Count]; for (int i = 0; i < v.Length; i++) v[i] = new Vector3((float)r.NextDouble() * 6.28f, 150f + (float)r.NextDouble() * 700f, 4f + (float)r.NextDouble() * 12f);
            tickPage = dt =>
            {
                t += dt; float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.5f) / 1.4f)), fade = Mathf.Clamp01((4.4f - t) * 2f);
                for (int i = 0; i < dots.Count; i++) { float a = v[i].x + t * 0.5f + k * 2.2f, d = Mathf.Lerp(v[i].y, 110f + v[i].z * 4f, k); RectTransform q = dots[i].rectTransform; q.anchorMin = q.anchorMax = new Vector2(0.5f, 0.5f); q.pivot = new Vector2(0.5f, 0.5f); q.sizeDelta = Vector2.one * v[i].z * (1f - k * 0.4f); q.anchoredPosition = new Vector2(Mathf.Cos(a) * d, Mathf.Sin(a) * d * 0.8f + 100f); dots[i].color = new Color(0.35f + 0.3f * Mathf.Sin(i), 0.7f, 1f, Mathf.Clamp01(t * 1.5f) * 0.8f * fade); }
                Color w = new Color(1, 1, 1, k * fade); five.color = w; ring.color = new Color(Acc.r, Acc.g, Acc.b, k * fade); hole.enabled = k > 0.05f; name.color = new Color(1, 1, 1, Mathf.Clamp01((t - 1.7f) * 1.4f) * fade); sub.color = new Color(1, 1, 1, 0.6f * Mathf.Clamp01((t - 2.4f) * 1.4f) * fade); sub.text = "Kanepeye otur, oyun başlasın"; logo.localScale = Vector3.one * (0.9f + k * 0.1f + t * 0.01f);
                if (t > 4.6f) { if (seated) Users(); else Waiting(); }
            };
        }
        void Waiting()
        {
            Fresh("wait", null); Backdrop(Acc, new Color(0.25f, 0.1f, 0.4f)); Txt(page, "WeeK Play 5", 0, 390, 1920, 120, 92, Color.white, TextAnchor.MiddleCenter); Txt(page, "Kanepeye otur ve oynamaya başla", 0, 520, 1920, 60, 34, new Color(1, 1, 1, 0.7f), TextAnchor.MiddleCenter, false); Tune("menu", 21, 78, false);
        }
        Image back1;
        void Backdrop(Color a, Color b)
        {
            Image g = UIFactory.Img(page, "Back", UIFactory.Gradient(Color.Lerp(a, Ink, 0.55f), Color.Lerp(b, Ink, 0.75f)), Color.white); g.transform.SetAsFirstSibling(); back1 = g;
            for (int i = 0; i < 5; i++) { Image c = UIFactory.Img(page, "Bub", UIFactory.Circle, new Color(1, 1, 1, 0.025f)); At(c.rectTransform, 150 + i * 390, 120 + (i * 377) % 620, 260 + i * 70, 260 + i * 70); }
        }
        void Bar(string title)
        {
            Pan(page, 60, 40, 66, 66, Acc, 1.2f); Txt(page, "W5", 60, 40, 66, 66, 27, Color.white, TextAnchor.MiddleCenter); Txt(page, title, 146, 40, 1000, 66, 38, Color.white);
            DayNightCycle dn = GameManager.I != null ? GameManager.I.DayNight : null; Txt(page, dn != null ? UIFactory.Clock(dn.TimeOfDay) : "", 1700, 40, 160, 66, 34, Color.white, TextAnchor.MiddleRight);
            if (user != null) { Image c = UIFactory.Img(page, "U", UIFactory.Circle, Cols[user.color % Cols.Length]); At(c.rectTransform, 1280, 46, 54, 54); Txt(page, user.name.Substring(0, 1).ToUpper(), 1280, 46, 54, 54, 26, Color.white, TextAnchor.MiddleCenter); Txt(page, user.name, 1346, 40, 200, 66, 25, Color.white); }
            if (GameManager.I != null) Txt(page, UIFactory.Money(GameManager.I.Money), 1480, 40, 230, 66, 26, UITheme.Good, TextAnchor.MiddleRight);
        }
        void Hint(string s) { Txt(page, s, 60, 1010, 1800, 44, 21, new Color(1, 1, 1, 0.55f), TextAnchor.MiddleLeft, false); }

        // ------------------------------------------------------------------ who is playing?
        void Users()
        {
            Fresh("users", null); Backdrop(Acc, new Color(0.3f, 0.1f, 0.45f)); Bar("WeeK Play 5"); if (music.clip == null || !music.isPlaying) Tune("menu", 21, 78, false);
            Txt(page, "Kim oynuyor?", 0, 230, 1920, 90, 64, Color.white, TextAnchor.MiddleCenter); int n = Save.users.Count, all = Mathf.Min(5, n + 1); float x = 960 - all * 150 + 20;
            for (int i = 0; i < n; i++)
            {
                WpUser u = Save.users[i]; Image c = UIFactory.Img(page, "User", UIFactory.Circle, Cols[u.color % Cols.Length]); At(c.rectTransform, x + i * 300 + 25, 430, 210, 210); UIFactory.Label(c.rectTransform, "L", u.name.Substring(0, 1).ToUpper(), 92, Color.white, TextAnchor.MiddleCenter, UITheme.Display);
                Txt(page, u.name, x + i * 300 - 10, 660, 280, 50, 32, Color.white, TextAnchor.MiddleCenter); float k = 0; int q = u.keys.IndexOf("kupa"); if (q >= 0) k = u.vals[q]; Txt(page, k + " kupa", x + i * 300 - 10, 706, 280, 40, 22, new Color(1, 1, 1, 0.6f), TextAnchor.MiddleCenter, false); Add(c.rectTransform, () => { user = u; Save.last = Save.users.IndexOf(u); Store(); Home(); }, null, 1f);
            }
            if (n < 5) { Image c = UIFactory.Img(page, "New", UIFactory.Circle, new Color(1, 1, 1, 0.12f)); At(c.rectTransform, x + n * 300 + 25, 430, 210, 210); UIFactory.Label(c.rectTransform, "L", "+", 92, Color.white, TextAnchor.MiddleCenter, UITheme.Display); Txt(page, "Yeni hesap", x + n * 300 - 10, 660, 280, 50, 28, Color.white, TextAnchor.MiddleCenter); Add(c.rectTransform, NewUser, null, 1f); }
            Select(Mathf.Min(Save.last, items.Count - 1), true); backTo = () => Stand(); Hint("Ok tuşları / fare: seç    ENTER: giriş    ESC: kanepeden kalk    F2: tam ekran");
        }
        void NewUser()
        {
            Fresh("newuser", null); Backdrop(Acc, new Color(0.3f, 0.1f, 0.45f)); Bar("Yeni hesap"); Txt(page, "Adın ne olsun?", 0, 220, 1920, 80, 54, Color.white, TextAnchor.MiddleCenter); Pan(page, 610, 340, 700, 96, new Color(1, 1, 1, 0.12f), 1.2f); string name = OnlineService.I != null && !string.IsNullOrEmpty(OnlineService.I.MyName) && Save.users.Count == 0 ? OnlineService.I.MyName : ""; Text t = Txt(page, name, 610, 340, 700, 96, 44, Color.white, TextAnchor.MiddleCenter);
            int col = Save.users.Count % Cols.Length; typing = true; Image[] f = new Image[Cols.Length]; It[] its = new It[Cols.Length];
            for (int i = 0; i < Cols.Length; i++) { int k = i; Image c = UIFactory.Img(page, "C", UIFactory.Circle, Cols[i]); At(c.rectTransform, 655 + i * 105, 490, 84, 84); f[i] = c; Add(c.rectTransform, () => { col = k; }, null, 0.6f); }
            Action done = () => { if (name.Trim().Length == 0) name = "Oyuncu " + (Save.users.Count + 1); typing = false; WpUser u = new WpUser { name = name.Trim(), color = col }; Save.users.Add(u); user = u; Save.last = Save.users.Count - 1; Store(); Toast("Hoş geldin", u.name); Home(); };
            if (TouchKeyboard.Needed) { Action write = () => TouchKeyboard.OpenText(name, 14, v => name = v); Btn(page, "KLAVYE", 1330, 346, 210, 84, write, new Color(0.25f, 0.3f, 0.45f), 26); write(); }
            Btn(page, "HESABI AÇ", 760, 660, 400, 84, done, Acc, 30); sel = items.Count - 1; backTo = () => { typing = false; Users(); }; Hint(TouchKeyboard.Needed ? "KLAVYE'ye dokun, adını yaz, bir renk seç" : "Adını klavyeyle yaz, bir renk seç");
            tickPage = dt =>
            {
                if (!TouchKeyboard.IsOpen) foreach (char c in Input.inputString) { if (c == '\b') { if (name.Length > 0) name = name.Substring(0, name.Length - 1); } else if (c >= ' ' && name.Length < 14) name += c; }
                t.text = name + (clock % 1f < 0.5f ? "|" : " "); for (int i = 0; i < f.Length; i++) f[i].rectTransform.localScale = Vector3.one * (i == col ? 1.15f : 0.85f);
                int nx = (Input.GetKeyDown(KeyCode.RightArrow) ? 1 : 0) - (Input.GetKeyDown(KeyCode.LeftArrow) ? 1 : 0); if (nx != 0) { col = (col + nx + Cols.Length) % Cols.Length; Snd("move"); } if (Input.GetKeyDown(KeyCode.Space)) pad.aDown = false;
            };
        }

        // ------------------------------------------------------------------ home: the games in a row
        static Texture2D Cover(string id) { return Resources.Load<Texture2D>("wp_" + id); }
        void Art(RectTransform p, WpInfo g, float x, float y, float w, float h, bool name)
        {
            Image m = Pan(p, x, y, w, h, Color.white, 1.1f); m.gameObject.AddComponent<Mask>().showMaskGraphic = true; Texture2D t = Cover(g.id);
            if (t != null) { RawImage r = UIFactory.Raw(m.rectTransform, "Pic", Color.white); r.texture = t; float want = w / h, has = t.width / (float)t.height; r.uvRect = want > has ? new Rect(0, (1f - has / want) * 0.5f, 1, has / want) : new Rect((1f - want / has) * 0.5f, 0, want / has, 1); }
            else UIFactory.Img(m.rectTransform, "Pic", UIFactory.Gradient(g.a, g.b), Color.white);
            if (name) { Image s = UIFactory.Img(m.rectTransform, "Sh", UIFactory.Gradient(new Color(0, 0, 0, 0), new Color(0, 0, 0, 0.85f)), Color.white); s.rectTransform.anchorMax = new Vector2(1, 0.5f); Text n = UIFactory.Label(m.rectTransform, "N", g.name, (int)(h * 0.095f), Color.white, TextAnchor.LowerCenter, UITheme.Display); n.rectTransform.offsetMin = new Vector2(8, 14); n.rectTransform.offsetMax = new Vector2(-8, 0); }
        }
        int homeSel;
        public void Home()
        {
            StopGame(); if (Wanted()) return; Fresh("home", null); if (music.clip == null || !music.clip.name.EndsWith("menu")) Tune("menu", 21, 78, false); else if (!music.isPlaying) music.Play();
            RectTransform bg = UIFactory.Full(page, "Bg"); Bar("Oyunlar"); RectTransform info = UIFactory.Full(page, "Info"); List<WpInfo> l = new List<WpInfo>(); foreach (WpInfo g in Games) if (Owned(g)) l.Add(g); float x = 70;
            for (int i = 0; i < l.Count; i++)
            {
                WpInfo g = l[i]; int k = i; RectTransform r = UIFactory.Place(page, "Tile", new Vector2(0, 1), Vector2.zero, Vector2.zero); At(r, x, 150, 236, 236); Art(r, g, 0, 0, 236, 236, true); x += 262;
                Add(r, () => Launch(g), () => { homeSel = k; Wipe(bg); Wipe(info); Image b = UIFactory.Img(bg, "G", UIFactory.Gradient(g.a, g.b), Color.white); Texture2D c = Cover(g.id); if (c != null) { RawImage ri = UIFactory.Raw(bg, "Pic", new Color(1, 1, 1, 1)); ri.texture = c; } UIFactory.Img(bg, "Sh", UIFactory.Gradient(new Color(0.02f, 0.02f, 0.05f, 0.78f), new Color(0.02f, 0.02f, 0.05f, 0.42f)), Color.white); Image sh = UIFactory.Img(bg, "S2", UIFactory.Gradient(new Color(0.02f, 0.02f, 0.05f, 0.9f), new Color(0, 0, 0, 0), false), Color.white); Txt(info, g.name, 70, 470, 1200, 110, 78, Color.white); Txt(info, g.kind, 74, 572, 1200, 44, 28, Color.Lerp(g.a, Color.white, 0.45f)); Txt(info, g.desc, 74, 622, 900, 100, 27, new Color(1, 1, 1, 0.85f), TextAnchor.UpperLeft, false); Txt(info, g.how, 74, 730, 1300, 60, 22, new Color(1, 1, 1, 0.6f), TextAnchor.UpperLeft, false); });
            }
            { RectTransform r = UIFactory.Place(page, "Tile", new Vector2(0, 1), Vector2.zero, Vector2.zero); At(r, x, 150, 236, 236); Pan(r, 0, 0, 236, 236, new Color(1, 1, 1, 0.14f), 1.1f); Txt(r, "+", 0, 10, 236, 150, 110, Color.white, TextAnchor.MiddleCenter); Txt(r, "Daha çok oyun", 0, 160, 236, 50, 24, Color.white, TextAnchor.MiddleCenter); Add(r, Shop, () => { Wipe(bg); Wipe(info); Image b = UIFactory.Img(bg, "G", UIFactory.Gradient(new Color(0.1f, 0.25f, 0.5f), new Color(0.15f, 0.06f, 0.25f)), Color.white); Txt(info, "WeeK Mağaza", 70, 470, 1200, 110, 78, Color.white); Txt(info, "Yeni oyunları oyundaki paranla al.", 74, 590, 900, 60, 28, new Color(1, 1, 1, 0.85f), TextAnchor.MiddleLeft, false); }); }
            string[] n = { "MAĞAZA", "ARKADAŞLAR", "KUPALAR", "AYARLAR", "HESAP DEĞİŞTİR", "KALK", "KAPAT" }; Action[] act = { Shop, Friends, Trophies, Settings, Users, Stand, PowerOff }; for (int i = 0; i < n.Length; i++) Btn(page, n[i], 70 + i * 254, 880, 236, 76, act[i], i == 6 ? new Color(0.8f, 0.2f, 0.25f, 0.6f) : new Color(1, 1, 1, 0.14f), 22);
            Select(Mathf.Min(homeSel, l.Count), true); backTo = Stand; Hint("ENTER: aç    ESC: kanepeden kalk    V: mikrofon    F2: tam ekran"); MicLabel();
        }
        Text mic; void MicLabel() { bool o = OnlineService.I != null && OnlineService.I.MicOn; mic = Txt(page, o ? "● MİKROFON AÇIK" : "○ mikrofon kapalı", 1460, 1010, 400, 44, 21, o ? UITheme.Good : new Color(1, 1, 1, 0.5f), TextAnchor.MiddleRight); }
        void ToggleMic() { OnlineService s = OnlineService.Ensure(); if (s == null) return; if (s.Status != OnlineService.State.Online) { Toast("Mikrofon", "Önce online olman gerekiyor"); return; } s.ToggleMic(); bool o = s.MicOn; Toast("Mikrofon", o ? "Açık, arkadaşların seni duyuyor" : "Kapalı"); if (mic != null) { mic.text = o ? "● MİKROFON AÇIK" : "○ mikrofon kapalı"; mic.color = o ? UITheme.Good : new Color(1, 1, 1, 0.5f); } }

        // ------------------------------------------------------------------ the store
        void Shop()
        {
            Fresh("shop", Home); Backdrop(new Color(0.1f, 0.35f, 0.6f), new Color(0.2f, 0.08f, 0.35f)); Bar("WeeK Mağaza");
            for (int i = 0; i < Games.Count; i++)
            {
                WpInfo g = Games[i]; float x = 70 + i % 3 * 602, y = 150 + i / 3 * 420; RectTransform r = UIFactory.Place(page, "Card", new Vector2(0, 1), Vector2.zero, Vector2.zero); At(r, x, y, 572, 392); Pan(r, 0, 0, 572, 392, new Color(0, 0, 0, 0.35f), 1.1f); Art(r, g, 10, 10, 552, 250, false);
                Txt(r, g.name, 24, 268, 400, 46, 30, Color.white); Txt(r, g.kind + " · " + g.gb, 24, 312, 400, 34, 19, new Color(1, 1, 1, 0.65f), TextAnchor.MiddleLeft, false); Txt(r, g.players > 1 ? "Online " + g.players + " kişi" : "Tek kişi", 24, 342, 400, 34, 18, Color.Lerp(g.a, Color.white, 0.5f), TextAnchor.MiddleLeft, false); Txt(r, Owned(g) ? "SENDE VAR" : UIFactory.Money(g.price), 330, 290, 220, 60, 28, Owned(g) ? UITheme.Good : Color.white, TextAnchor.MiddleRight); Add(r, () => Detail(g));
            }
            Hint("ENTER: ayrıntı    ESC: geri");
        }
        void Detail(WpInfo g)
        {
            Fresh("detail", Shop); Backdrop(g.a, g.b); Bar("WeeK Mağaza"); Art(page, g, 70, 150, 1100, 620, false); Txt(page, g.name, 1210, 150, 660, 90, 54, Color.white); Txt(page, g.kind, 1212, 236, 660, 40, 25, Color.Lerp(g.a, Color.white, 0.5f)); Txt(page, g.desc, 1212, 292, 640, 170, 26, new Color(1, 1, 1, 0.88f), TextAnchor.UpperLeft, false);
            Txt(page, "Boyut: " + g.gb + "\nOnline: " + g.players + " kişiye kadar\n\n" + g.how.Replace(" · ", "\n"), 1212, 460, 640, 300, 22, new Color(1, 1, 1, 0.65f), TextAnchor.UpperLeft, false);
            if (Owned(g)) Btn(page, "OYNA", 1212, 800, 380, 90, () => Launch(g), Acc, 32);
            else Btn(page, "SATIN AL · " + UIFactory.Money(g.price), 1212, 800, 480, 90, () =>
            {
                if (GameManager.I == null || GameManager.I.Money < g.price) { Snd("back"); Toast("Yetersiz para", UIFactory.Money(g.price) + " gerekiyor"); return; }
                GameManager.I.SpendMoney(g.price); Download(g);
            }, Acc, 30);
            Btn(page, "GERİ", 1212, 910, 240, 70, Shop);
        }
        void Download(WpInfo g)
        {
            Fresh("down", null); Backdrop(g.a, g.b); Bar("İndiriliyor"); Art(page, g, 560, 180, 800, 450, true); Pan(page, 560, 690, 800, 26, new Color(1, 1, 1, 0.15f), 3f); Image f = Pan(page, 560, 690, 20, 26, Acc, 3f); Text t = Txt(page, "", 560, 730, 800, 50, 26, Color.white, TextAnchor.MiddleCenter); float k = 0f;
            tickPage = dt => { k += dt / 4.5f * (0.6f + 0.8f * Mathf.PerlinNoise(clock * 2f, 0f)); f.rectTransform.sizeDelta = new Vector2(Mathf.Lerp(20, 800, Mathf.Clamp01(k)), 26); t.text = k < 0.8f ? "İndiriliyor  %" + (int)(k * 125f) : "Kuruluyor..."; if (k >= 1f) { Save.owned.Add(g.id); Store(); Toast("Kuruldu", g.name); Trophy("magaza", "İlk oyununu aldın"); Detail(g); } };
        }

        // ------------------------------------------------------------------ trophies, settings
        void Trophies()
        {
            Fresh("troph", Home); Backdrop(new Color(0.7f, 0.5f, 0.1f), new Color(0.2f, 0.1f, 0.2f)); Bar("Kupalar"); Txt(page, ((int)Get("kupa")).ToString(), 70, 160, 300, 160, 130, new Color(1f, 0.85f, 0.4f)); Txt(page, "kupa kazandın", 74, 310, 400, 50, 28, Color.white, TextAnchor.MiddleLeft, false); int n = 0;
            string[] all = { "magaza|İlk oyununu aldın", "bulut1|İlk bulut bölümü", "bulut10|Bulutların efendisi: 10 bölüm", "bulut20|Gökyüzü senin: 20 bölüm", "turbo1|İlk yarış zaferi", "turboS|Liga şampiyonu", "turboG|Dolu garaj", "saha1|İlk galibiyet", "sahaK|Halı saha kupası", "sahaH|Bir maçta 5 gol", "kale5|5 gece dayandın", "kale10|10 gece dayandın", "kaleB|Dev zombiyi devirdin", "blok1|İlk evin: 100 blok", "blokG|Altın buldun", "yumruk1|İlk nakavt", "yumrukK|Yumruk kralı", "online|Arkadaşınla oynadın" };
            foreach (string s in all) { string[] p = s.Split('|'); bool has = Get("kupa." + p[0]) > 0f; float x = 520 + n % 2 * 660, y = 150 + n / 2 * 92; n++; Pan(page, x, y, 636, 78, has ? new Color(1f, 0.8f, 0.3f, 0.22f) : new Color(1, 1, 1, 0.05f), 1.4f); Txt(page, has ? "★" : "☆", x + 18, y, 60, 78, 38, has ? new Color(1f, 0.85f, 0.4f) : new Color(1, 1, 1, 0.3f), TextAnchor.MiddleCenter); Txt(page, p[1], x + 90, y, 530, 78, 25, has ? Color.white : new Color(1, 1, 1, 0.4f)); }
            Btn(page, "GERİ", 70, 880, 240, 70, Home);
        }
        void Settings()
        {
            int keep = screen == "set" ? sel : 0; Fresh("set", Home); Backdrop(new Color(0.25f, 0.3f, 0.4f), new Color(0.08f, 0.08f, 0.14f)); Bar("Ayarlar"); float y = 170;
            Action<string, string, Action> row = (a, b, f) => { Image p = Pan(page, 360, y, 1200, 84, new Color(1, 1, 1, 0.08f), 1.4f); Txt(p.rectTransform, a, 34, 0, 700, 84, 28, Color.white); Txt(p.rectTransform, b, 700, 0, 466, 84, 27, Acc, TextAnchor.MiddleRight); Add(p.rectTransform, () => { f(); Store(); Settings(); }); y += 98; };
            row("Ses", "%" + Mathf.RoundToInt(Save.vol * 100), () => Save.vol = Save.vol > 0.95f ? 0f : Mathf.Min(1f, Save.vol + 0.2f)); row("Müzik", "%" + Mathf.RoundToInt(Save.music * 100), () => Save.music = Save.music > 0.95f ? 0f : Mathf.Min(1f, Save.music + 0.2f));
            row("Görüntü", Save.full ? "Tam ekran" : "Televizyondan", () => { Save.full = !Save.full; ApplyFull(); }); row("Mikrofon", OnlineService.I != null && OnlineService.I.MicOn ? "Açık" : "Kapalı", ToggleMic);
            row("Hesap rengi", "değiştir", () => user.color = (user.color + 1) % Cols.Length); row("Bu hesabı sil", user.name, () => { }); items[items.Count - 1].go = () => Sure("Bu hesap ve oyun kayıtları silinsin mi?", () => { Save.users.Remove(user); user = null; Save.last = 0; Store(); Users(); }, Settings);
            row("Konsol", "WeeK Play 5 · yazılım 7.1 · " + Games.Count + " oyun", () => { }); Btn(page, "GERİ", 360, y + 20, 240, 70, Home); sel = Mathf.Min(keep, items.Count - 1);
        }
        void Sure(string q, Action yes, Action no) { Fresh("sure", no); Backdrop(new Color(0.5f, 0.15f, 0.2f), Ink); Txt(page, q, 0, 380, 1920, 90, 42, Color.white, TextAnchor.MiddleCenter); Btn(page, "EVET", 640, 560, 300, 84, yes, new Color(0.8f, 0.2f, 0.25f)); Btn(page, "VAZGEÇ", 980, 560, 300, 84, no); sel = 1; }

        // ------------------------------------------------------------------ games
        void StopGame() { grab = false; if (hum != null) hum.Stop(); if (game != null) { try { game.Quit(); } catch (Exception e) { Debug.LogException(e); } if (game.T != null) Destroy(game.T.gameObject); game = null; } ClearHud(); Look(new Color(0.55f, 0.7f, 0.9f), Ink, 0f, 1.2f, Color.white, new Vector3(48, 40, 0)); Cam.fieldOfView = 60f; }
        WpGame Create(WpInfo g) { StopGame(); game = g.make(); game.C = this; game.info = g; game.T = new GameObject("Wp_" + g.id).transform; game.T.SetParent(stage, false); game.names = new[] { UserName }; game.paused = true; return game; }
        public void Launch(WpInfo g, Action<WpGame> then = null)
        {
            Fresh("load", null); Tune(null, 0, 0, false); Image bg = UIFactory.Img(page, "B", UIFactory.Gradient(Color.Lerp(g.a, Color.black, 0.3f), Color.Lerp(g.b, Color.black, 0.3f)), Color.white); Art(page, g, 560, 190, 800, 450, false); Txt(page, g.name, 0, 680, 1920, 120, 88, Color.white, TextAnchor.MiddleCenter); Txt(page, g.how, 0, 800, 1920, 50, 25, new Color(1, 1, 1, 0.75f), TextAnchor.MiddleCenter, false); Text t = Txt(page, "Yükleniyor", 0, 900, 1920, 50, 24, new Color(1, 1, 1, 0.6f), TextAnchor.MiddleCenter, false); float k = 0f; bool made = false;
            tickPage = dt => { k += dt; t.text = "Yükleniyor" + new string('.', (int)(k * 3f) % 4); if (k > 0.9f && !made) { made = true; Create(g); Beat(); } if (k > 1.5f) { if (then != null) then(game); else game.Title(); } };
        }
        /// <summary>The game takes the whole screen (no menu).</summary>
        public void Play() { Fresh("game", null); backTo = null; if (game != null) game.paused = false; }
        /// <summary>A list of choices over the game's picture.</summary>
        public void Menu(string title, string sub, Action back, params object[] kv)
        {
            Fresh("menu", back); if (game != null) game.paused = true; Image sh = UIFactory.Img(page, "Sh", UIFactory.Gradient(new Color(0.01f, 0.015f, 0.04f, 0.92f), new Color(0.01f, 0.015f, 0.04f, 0f), false), Color.white); sh.rectTransform.anchorMax = new Vector2(0.8f, 1f);
            Color a = game != null ? game.info.a : Acc; Txt(page, title, 110, 120, 1300, 120, 80, Color.white); Pan(page, 114, 236, 120, 8, a, 0f); Txt(page, sub, 112, 252, 1100, 90, 26, new Color(1, 1, 1, 0.75f), TextAnchor.UpperLeft, false); int n = kv.Length / 2; float h = n > 8 ? 58 : 74, y = 350;
            for (int i = 0; i < n; i++) { Action go = kv[i * 2 + 1] as Action; string s = kv[i * 2].ToString(); if (go == null) { Txt(page, s, 116, y, 900, h, 23, new Color(1, 1, 1, 0.6f), TextAnchor.MiddleLeft, false); y += h * 0.8f; continue; } Btn(page, s, 110, y, 620, h - 10, go, new Color(0.13f, 0.16f, 0.24f, 0.88f), 27); y += h; }
        }
        public RectTransform PageRoot { get { return page; } }
        /// <summary>An empty page over a game, filled with Tile.</summary>
        public void Blank(string name, Action back) { Fresh(name, back); if (game != null) game.paused = true; }
        public void Tile(RectTransform p, float x, float y, float w, float h, Action go, string s = "", Color? c = null) { Btn(p, s, x, y, w, h, go, c, 22); }
        public void PageTick(Action<float> f) { tickPage = f; }
        public void Choose(int i) { sel = Mathf.Clamp(i, 0, Mathf.Max(0, items.Count - 1)); }
        void PauseMenu()
        {
            WpGame g = game; Snd("back"); bool was = grab; grab = false; Action cont = () => { Play(); grab = was; };
            Menu("DURAKLATILDI", g.online ? "Online maç devam ediyor." : g.info.name, cont, "DEVAM ET", cont, g.online ? "ODADAN ÇIK" : "OYUN MENÜSÜ", (Action)(() => { if (g.online) { SetRoom(0, ""); Launch(g.info); } else { Create(g.info); game.Title(); } }), "KONSOL ANA EKRANI", (Action)(() => { SetRoom(0, ""); Home(); Beat(); }), "KANEPEDEN KALK", (Action)(() => { cont(); Stand(); }));
        }
        /// <summary>The result screen every game ends with.</summary>
        public void Result(string title, string sub, Action again, string againText = "TEKRAR OYNA")
        {
            WpGame g = game; grab = false; if (again != null && !g.online) Menu(title, sub, () => { Create(g.info); game.Title(); }, againText, again, "OYUN MENÜSÜ", (Action)(() => { Create(g.info); game.Title(); }), "KONSOL ANA EKRANI", (Action)Home);
            else Menu(title, sub, null, g.online ? "ODAYA DÖN" : "OYUN MENÜSÜ", (Action)(() => { if (g.online) { WpInfo f = g.info; StopGame(); game = null; Create(f); Lobby(); } else { Create(g.info); game.Title(); } }), "KONSOL ANA EKRANI", (Action)(() => { SetRoom(0, ""); Home(); }));
            game.paused = true; if (g.online) Trophy("online", "Arkadaşınla oynadın");
        }

        // ------------------------------------------------------------------ friends: who is on the console, rooms, matches
        class Peer { public ulong id; public string name = "", game = ""; public ulong room; public float seen; public bool on; }
        readonly Dictionary<ulong, Peer> peers = new Dictionary<ulong, Peer>(); ulong room; string roomGame = ""; int roomMode; float beat; NetSession hooked;
        static bool Live { get { return NetSession.I != null && NetSession.I.IsLive; } }
        void SetRoom(ulong r, string g) { if (room == r && roomGame == g) return; room = r; roomGame = g; Beat(); }
        void Beat()
        {
            beat = 1.2f; if (!Live) return; using (System.IO.MemoryStream m = new System.IO.MemoryStream()) using (System.IO.BinaryWriter w = new System.IO.BinaryWriter(m)) { w.Write((byte)'P'); w.Write(on); w.Write(UserName); w.Write(game != null ? game.info.id : ""); w.Write(room); w.Flush(); NetSession.I.SendPlay(NetSession.Everyone, m.ToArray(), false); }
        }
        void NetTick(float dt)
        {
            if (NetSession.I != hooked) { hooked = NetSession.I; if (hooked != null) { hooked.PlayReceived -= OnPlay; hooked.PlayReceived += OnPlay; } }
            beat -= dt; if (beat <= 0f) Beat(); if (!Live && room != 0) { room = 0; if (game != null && game.online) { Toast("Bağlantı koptu", "Oda kapandı"); Home(); } return; }
            foreach (Peer p in peers.Values) if (p.on && Time.unscaledTime - p.seen > 5f) { p.on = false; Gone(p.id); }
        }
        void Gone(ulong id)
        {
            if (game == null || !game.online) { if (room == id + 1) { room = 0; Toast("Oda kapandı", ""); if (screen == "lobby") Friends(); } return; } int i = Array.IndexOf(game.ids, id); if (i < 0) return; Toast(game.names[i], "oyundan ayrıldı"); if (i == 0) { SetRoom(0, ""); Toast("Oda kapandı", "Kurucu ayrıldı"); Home(); } else game.Left(i);
        }
        void OnPlay(ulong from, byte[] d)
        {
            if (d == null || d.Length < 1) return;
            try
            {
                using (System.IO.BinaryReader r = new System.IO.BinaryReader(new System.IO.MemoryStream(d)))
                {
                    char k = (char)r.ReadByte(); Peer p; if (!peers.TryGetValue(from, out p)) peers[from] = p = new Peer { id = from }; p.seen = Time.unscaledTime;
                    if (k == 'P') { bool was = p.on; ulong old = p.room; p.on = r.ReadBoolean(); p.name = r.ReadString(); p.game = r.ReadString(); p.room = r.ReadUInt64(); if (!on) return; if (was && (!p.on || old != p.room && old != 0)) Gone(from); if (p.on && !was && user != null) Toast(p.name, "WeeK Play 5'te çevrimiçi"); if (p.room != old && p.room != 0 && p.room == Me + 1 && room == Me + 1) Toast(p.name, "odana katıldı"); }
                    else if (k == 'I') { string gid = r.ReadString(), nm = r.ReadString(); r.Close(); Called(from, gid); return; }
                    else if (k == 'N') { if (GameManager.I != null) GameManager.I.Notify(OnlineFun.Name(from) + " WeeK Play 5 davetini kabul etmedi.", UITheme.Muted); return; }
                    else if (!on) return;
                    else if (k == 'S')
                    {
                        string gid = r.ReadString(); int sd = r.ReadInt32(); int md = r.ReadByte(); int n = r.ReadByte(); ulong[] ids = new ulong[n]; string[] nm = new string[n]; int me = -1; for (int i = 0; i < n; i++) { ids[i] = r.ReadUInt64(); nm[i] = r.ReadString(); if (ids[i] == Me) me = i; }
                        if (me >= 0 && room == from + 1) StartOnline(Info(gid), sd, md, ids, nm, me);
                    }
                    else if (k == 'G' && game != null && game.online) { int i = Array.IndexOf(game.ids, from); if (i >= 0) game.Net(i, r); }
                }
            }
            catch (Exception e) { Debug.LogWarning("[WP5] " + e.Message); }
        }
        // 7.11: the invitation is a card, also when the own console is off
        ulong wantRoom; string wantGame = "";
        public void HookNet() { if (NetSession.I == hooked) return; hooked = NetSession.I; if (hooked != null) { hooked.PlayReceived -= OnPlay; hooked.PlayReceived += OnPlay; } }
        void Called(ulong from, string gid)
        {
            WpInfo g = Info(gid); if (g == null) return; InviteCard.Show("wp" + from, OnlineFun.Name(from) + " seni WeeK Play 5'e çağırıyor", g.name, () =>
            {
                wantRoom = from + 1; wantGame = gid; if (on && seated) { if (user != null) Home(); return; } string no = HomeManager.I == null ? "Şu an eve gidilemiyor." : HomeManager.I.GoPlay(); if (no != null) GameManager.I.Notify(no + " Evindeki konsola oturunca odaya kendin girersin.", UITheme.Amber);
            }, () => { if (Live) NetSession.I.SendPlay(from, new[] { (byte)'N' }, true); });
        }
        /// <summary>Straight into the friend's room after signing in to the console.</summary>
        bool Wanted()
        {
            if (wantRoom == 0 || user == null) return false; ulong r = wantRoom; wantRoom = 0; WpInfo g = Info(wantGame); if (g == null || !Live) return false; if (!Owned(g)) { Toast(g.name, "bu oyun sende yok"); Detail(g); return true; }
            Create(g); SetRoom(r, g.id); Lobby(); return true;
        }
        static ulong Me { get { return NetSession.I != null ? NetSession.I.MyId : 0; } }
        // a room is named after its owner's number + 1, so that 0 can mean "none"
        void StartOnline(WpInfo g, int sd, int md, ulong[] ids, string[] nm, int me)
        {
            Launch(g, w => { w.online = true; w.ids = ids; w.names = nm; w.me = me; w.seed = sd; w.rnd = new System.Random(sd); w.mode = md.ToString(); w.OnlineStart(); });
        }
        void Friends()
        {
            Fresh("friends", Home); Backdrop(new Color(0.15f, 0.5f, 0.45f), new Color(0.1f, 0.08f, 0.25f)); Bar("Arkadaşlar");
            if (!Live) { Txt(page, "Online bir oyunda değilsin.", 0, 380, 1920, 70, 42, Color.white, TextAnchor.MiddleCenter); Txt(page, "Ana menüden ONLINE'a gir, arkadaşların da gelsin. Herkes kendi evindeki konsoldan birlikte oynar.", 0, 460, 1920, 60, 26, new Color(1, 1, 1, 0.7f), TextAnchor.MiddleCenter, false); Btn(page, "GERİ", 810, 600, 300, 80, Home); return; }
            float y = 160; int n = 0; foreach (RemotePlayer rp in NetSession.I.Remotes)
            {
                ulong id = IdOf(rp); Peer p; peers.TryGetValue(id, out p); bool o = p != null && p.on; Image c = Pan(page, 70, y, 1200, 92, new Color(1, 1, 1, 0.08f), 1.4f); Txt(c.rectTransform, (o ? "● " : "○ ") + rp.DisplayName, 30, 0, 500, 92, 30, o ? UITheme.Good : new Color(1, 1, 1, 0.5f)); WpInfo gi = o ? Info(p.game) : null; Txt(c.rectTransform, !o ? "konsolu kapalı" : gi != null ? gi.name : "ana ekranda", 480, 0, 400, 92, 25, new Color(1, 1, 1, 0.75f), TextAnchor.MiddleLeft, false);
                if (o && p.room != 0 && gi != null) { Peer q = p; Btn(page, Owned(gi) ? "ODAYA KATIL" : "OYUN SENDE YOK", 1290, y + 6, 330, 80, () => { if (!Owned(gi)) { Detail(gi); return; } Create(gi); SetRoom(q.room, gi.id); Lobby(); }, Acc); } y += 104; n++;
            }
            if (n == 0) Txt(page, "Oyunda senden başka kimse yok.", 70, y, 1200, 70, 28, new Color(1, 1, 1, 0.7f), TextAnchor.MiddleLeft, false); Btn(page, "MİKROFON AÇ / KAPAT", 70, 880, 400, 76, ToggleMic); Btn(page, "YENİLE", 490, 880, 240, 76, Friends); Btn(page, "GERİ", 750, 880, 240, 76, Home); float t = 3f; tickPage = dt => { t -= dt; if (t < 0f) { int k = sel; Friends(); sel = Mathf.Min(k, items.Count - 1); } }; Hint("Oda kurmak için bir oyunu aç ve ARKADAŞLARLA OYNA'yı seç. V tuşu mikrofonu açar.");
        }
        static ulong IdOf(RemotePlayer rp) { return rp.Id; }
        /// <summary>Called by a game's menu: open a room for it.</summary>
        public void OpenRoom() { if (!Live) { Friends(); return; } SetRoom(Me + 1, game.info.id); roomMode = 0; Lobby(); }
        List<Peer> Members() { List<Peer> l = new List<Peer>(); foreach (Peer p in peers.Values) if (p.on && (p.room == room || p.id + 1 == room) && p.game == roomGame) l.Add(p); l.Sort((a, b) => a.id + 1 == room ? -1 : b.id + 1 == room ? 1 : a.id.CompareTo(b.id)); return l; }
        void Lobby()
        {
            int keep = screen == "lobby" ? sel : 0; WpInfo g = game.info; game.paused = true; Fresh("lobby", () => { SetRoom(0, ""); game.Title(); }); Backdrop(g.a, g.b); Bar(g.name + " · oda"); bool host = room == Me + 1; List<Peer> m = Members(); float y = 160;
            Action<string, bool> row = (nm, h) => { Image c = Pan(page, 70, y, 900, 80, new Color(0, 0, 0, 0.35f), 1.4f); Txt(c.rectTransform, nm, 30, 0, 600, 80, 30, Color.white); if (h) Txt(c.rectTransform, "KURUCU", 600, 0, 270, 80, 22, new Color(1f, 0.85f, 0.4f), TextAnchor.MiddleRight); y += 92; }; row(UserName + " (sen)", host); foreach (Peer p in m) row(p.name, p.id + 1 == room); int count = m.Count + 1;
            string[] modes = game.OnlineModes; if (host)
            {
                Txt(page, "Mod: " + modes[roomMode % modes.Length], 1050, 160, 800, 60, 30, Color.white); if (modes.Length > 1) Btn(page, "MODU DEĞİŞTİR", 1050, 230, 420, 70, () => { roomMode = (roomMode + 1) % modes.Length; Lobby(); });
                Btn(page, "BAŞLAT (" + count + " kişi)", 1050, 320, 420, 90, () => { List<Peer> q = Members(); int n = Mathf.Min(g.players, q.Count + 1); ulong[] ids = new ulong[n]; string[] nm = new string[n]; ids[0] = Me; nm[0] = UserName; for (int i = 1; i < n; i++) { ids[i] = q[i - 1].id; nm[i] = q[i - 1].name; } int sd = UnityEngine.Random.Range(1, 1 << 30); using (System.IO.MemoryStream s = new System.IO.MemoryStream()) using (System.IO.BinaryWriter w = new System.IO.BinaryWriter(s)) { w.Write((byte)'S'); w.Write(g.id); w.Write(sd); w.Write((byte)roomMode); w.Write((byte)n); for (int i = 0; i < n; i++) { w.Write(ids[i]); w.Write(nm[i]); } w.Flush(); byte[] d = s.ToArray(); for (int i = 1; i < n; i++) NetSession.I.SendPlay(ids[i], d, true); } StartOnline(g, sd, roomMode, ids, nm, 0); }, Acc, 30);
                Btn(page, "HERKESİ ÇAĞIR", 1050, 430, 420, 70, () => { using (System.IO.MemoryStream s = new System.IO.MemoryStream()) using (System.IO.BinaryWriter w = new System.IO.BinaryWriter(s)) { w.Write((byte)'I'); w.Write(g.id); w.Write(UserName); w.Flush(); NetSession.I.SendPlay(NetSession.Everyone, s.ToArray(), true); } Toast("Davet gönderildi", g.name); });
            }
            else Txt(page, "Kurucunun başlatması bekleniyor...", 1050, 180, 800, 60, 30, Color.white);
            Btn(page, "MİKROFON", 1050, 520, 420, 70, ToggleMic); Btn(page, "ODADAN ÇIK", 1050, 610, 420, 70, () => { SetRoom(0, ""); game.Title(); }); sel = Mathf.Min(keep, items.Count - 1); if (host && keep == 0 && modes.Length > 1) sel = 1;
            float t = 1f; tickPage = dt => { t -= dt; if (t < 0f) Lobby(); }; Hint("Arkadaşların ARKADAŞLAR ekranından odana katılır. Boş yerleri bilgisayar doldurur.");
        }
        // ------------------------------------------------------------------ QA
        public void QaFull() { ApplyFull(); } float hideUi;
        public static bool Auto; public void QaOpen(string what) { canvas.gameObject.SetActive(true); if (what.StartsWith("^")) { what = what.Substring(1); Auto = true; canvas.GetComponent<CanvasGroup>(); hideUi = 1.9f; } if (Save.users.Count == 0) Save.users.Add(new WpUser { name = "Taha" }); user = Save.users[0]; if (what == "home") Home(); else if (what == "shop") Shop(); else if (what == "set") Settings(); else if (what == "users") Users(); else if (what == "friends") Friends(); else { string[] p = what.Split(':'); WpInfo g = Info(p[0]); if (g != null) Launch(g, w => { w.Title(); if (p.Length > 1) w.Qa(p[1]); }); } }
    }

    // ---------------------------------------------------------------------------------- BULUT ADALARI
    public class WpSky : WpGame
    {
        class Pl { public Transform t; public Vector3 p, half, axis, at, last; public int kind; public float amp, ph, fall; public Transform flag; }
        class Foe { public Transform t; public Pl on; public float a; public bool dead; }
        class Pick { public Transform t; public bool star, gone; }
        class Other { public CharacterRig r; public Vector3 p; public float yaw, sp, fin = -1f; public bool ground; public Text tag; }
        readonly List<Pl> pls = new List<Pl>(); readonly List<Foe> foes = new List<Foe>(); readonly List<Pick> picks = new List<Pick>(); Other[] others; CharacterRig man; Vector3 p, v, save; float yaw, pitch = 18f, time, coyote, buffer, hurt, done = -1f, sendT, endT; int jumps, coins, stars, deaths, level; bool ground; Pl stand; Text tHud, tMid; float midT; float camD = 6f;
        static readonly string[] Themes = { "Çimen Adaları", "Gün Batımı", "Şeker Diyarı", "Buz Tepeleri", "Gece Yıldızları" };
        public override string[] OnlineModes { get { return new[] { "Kısa parkur", "Uzun parkur", "Zor parkur" }; } }

        public override void Title()
        {
            level = 1; Build(Mathf.Clamp((int)Get("ac", 1), 1, 20)); int open = Mathf.Clamp((int)Get("ac", 1), 1, 20); float tot = 0; for (int i = 1; i <= 20; i++) tot += Get("y" + i);
            C.Tune("sky", 5, 112, false); C.Menu("BULUT ADALARI", "Bölüm " + open + " / 20  ·  " + (int)tot + " / 60 yıldız", C.Home, "DEVAM ET · BÖLÜM " + open, (Action)(() => Begin(open)), "BÖLÜM SEÇ", (Action)(() => Pick0(0)), "ARKADAŞLARLA YARIŞ", (Action)C.OpenRoom, "KONSOL ANA EKRANI", (Action)C.Home); float a = 0f; Show(0f); C.PageTick(dt => { a += dt * 8f; Show(a); Move(dt); });
        }
        void Show(float a) { Vector3 c = pls[0].p; C.Cam.transform.position = T.position + c + Quaternion.Euler(18f, a + 30f, 0) * new Vector3(6f, 1f, -18f); C.Cam.transform.rotation = Quaternion.LookRotation(T.position + c + Vector3.up * 2f - C.Cam.transform.position) * Quaternion.Euler(0, -14f, 0); }
        void Pick0(int page)
        {
            List<object> o = new List<object>(); for (int i = page * 5 + 1; i <= page * 5 + 5; i++) { int k = i; bool op = i <= Get("ac", 1); o.Add("BÖLÜM " + i + "   " + (op ? new string('★', (int)Get("y" + i)) + new string('☆', 3 - (int)Get("y" + i)) : "kilitli")); o.Add((Action)(() => { if (op) Begin(k); else C.Snd("back"); })); }
            if (page < 3) { o.Add("SONRAKİ DÜNYA ▸"); o.Add((Action)(() => Pick0(page + 1))); } if (page > 0) { o.Add("◂ ÖNCEKİ DÜNYA"); o.Add((Action)(() => Pick0(page - 1))); } C.Menu(Themes[page], "Yıldızların hepsini bul", Title, o.ToArray());
        }
        public override void OnlineStart() { int m = int.Parse(mode); level = m == 0 ? 3 : m == 1 ? 9 : 16; Build(level, seed); Go(); others = new Other[ids.Length]; for (int i = 0; i < ids.Length; i++) if (i != me) { others[i] = new Other { r = WpB.Man(T, CharacterBuilder.RandomStyle(new System.Random(i * 77 + 5)), Vector3.up * 2f), p = Vector3.up * 2f, tag = C.Txt(C.Hud, names[i], 0, 0, 260, 34, 22, Color.white, TextAnchor.MiddleCenter) }; } p.x += (me % 4 - 1.5f) * 1.2f; Mid("İLK VARAN KAZANIR!"); }
        void Begin(int l) { level = l; Build(l); Go(); Mid("BÖLÜM " + l); }
        void Go() { C.Play(); C.grab = true; C.ClearHud(); tHud = C.Txt(C.Hud, "", 60, 40, 900, 60, 32, Color.white); tMid = C.Txt(C.Hud, "", 0, 300, 1920, 120, 76, Color.white, TextAnchor.MiddleCenter); man = WpB.Man(T, Me(), Vector3.up * 1f); p = save = new Vector3(0, 1f, 0); v = Vector3.zero; time = 0f; done = -1f; endT = 0f; deaths = coins = stars = 0; yaw = Mathf.Atan2(pls[1].p.x, pls[1].p.z) * Mathf.Rad2Deg; }
        static CharacterStyle Me() { PlayerController pc = GameManager.I != null ? GameManager.I.Player : null; return pc != null && pc.Avatar != null && pc.Avatar.style != null ? pc.Avatar.style : new CharacterStyle(); }
        void Mid(string s) { if (tMid != null) { tMid.text = s; midT = 2.2f; } }

        void Build(int l, int sd = 0)
        {
            Clear(); pls.Clear(); foes.Clear(); picks.Clear(); System.Random r = new System.Random(sd == 0 ? l * 7919 : sd); int th = (l - 1) / 5; if (sd != 0) th = r.Next(5); else th = Mathf.Min(3, th) + (l % 5 == 0 ? (l == 20 ? 1 : 0) : 0); float R(float a, float b) { return a + (b - a) * (float)r.NextDouble(); }
            Color[] top = { new Color(0.42f, 0.75f, 0.32f), new Color(0.9f, 0.55f, 0.35f), new Color(1f, 0.62f, 0.8f), new Color(0.9f, 0.96f, 1f), new Color(0.35f, 0.35f, 0.7f) }, soil = { new Color(0.5f, 0.36f, 0.24f), new Color(0.5f, 0.3f, 0.28f), new Color(0.6f, 0.36f, 0.5f), new Color(0.5f, 0.66f, 0.8f), new Color(0.2f, 0.18f, 0.36f) };
            if (th == 0) C.Look(new Color(0.6f, 0.78f, 1f), new Color(0.62f, 0.83f, 1f), 0.004f, 1.25f, new Color(1f, 0.97f, 0.9f), new Vector3(50, 40, 0)); else if (th == 1) C.Look(new Color(0.85f, 0.6f, 0.55f), new Color(1f, 0.68f, 0.48f), 0.005f, 1.2f, new Color(1f, 0.75f, 0.5f), new Vector3(22, 60, 0)); else if (th == 2) C.Look(new Color(0.95f, 0.75f, 0.95f), new Color(1f, 0.82f, 0.93f), 0.004f, 1.15f, Color.white, new Vector3(55, 20, 0)); else if (th == 3) C.Look(new Color(0.7f, 0.82f, 0.95f), new Color(0.8f, 0.9f, 0.98f), 0.006f, 1.1f, new Color(0.9f, 0.96f, 1f), new Vector3(40, -40, 0)); else C.Look(new Color(0.25f, 0.27f, 0.5f), new Color(0.07f, 0.07f, 0.2f), 0.005f, 0.75f, new Color(0.7f, 0.78f, 1f), new Vector3(45, 120, 0));
            Pl Put(Vector3 at, Vector3 size, int kind)
            {
                Pl q = new Pl { p = at, at = at, last = at, half = size * 0.5f, kind = kind, t = WpB.Group(T, "Ada"), ph = R(0, 6.28f) }; q.t.localPosition = at; Color c = kind == 2 ? new Color(0.85f, 0.45f, 0.3f) : kind == 3 ? new Color(1f, 0.85f, 0.2f) : kind == 1 ? new Color(0.35f, 0.7f, 1f) : top[th];
                WpB.Box(q.t, Vector3.zero, size, c); if (kind == 0) { WpB.Box(q.t, Vector3.down * (size.y * 0.5f + 0.5f), new Vector3(size.x * 0.86f, 1f, size.z * 0.86f), soil[th]); WpB.Box(q.t, Vector3.down * (size.y * 0.5f + 1.4f), new Vector3(size.x * 0.55f, 1.1f, size.z * 0.55f), soil[th] * 0.9f, 20f); WpB.Box(q.t, Vector3.down * (size.y * 0.5f + 2.2f), new Vector3(size.x * 0.28f, 1f, size.z * 0.28f), soil[th] * 0.8f, 45f); } else WpB.Box(q.t, Vector3.down * size.y * 0.6f, new Vector3(size.x * 0.8f, 0.15f, size.z * 0.8f), c * 0.7f); pls.Add(q); return q;
            }
            Put(new Vector3(0, 0, 0), new Vector3(10, 1, 10), 0); Vector3 at0 = Vector3.zero; float dir = R(-30, 30), half = 5f; int n = 12 + (int)(l * 1.1f), st = 0; float hard = Mathf.Clamp01(l / 20f);
            for (int i = 1; i <= n; i++)
            {
                dir += R(-38, 38); bool rest = i % 5 == 0; double k = r.NextDouble(); int kind = rest ? 0 : k < 0.18 + hard * 0.16 ? 1 : k < 0.28 + hard * 0.3 ? 2 : k < 0.36 + hard * 0.34 ? 3 : 0; float sz = rest ? 8f : kind == 0 ? R(3.6f, 6.5f) * (1f - hard * 0.3f) : R(2.8f, 3.8f) * (1f - hard * 0.22f); float gap = R(2.6f, 4f) + hard * 1.5f, dy = pls[pls.Count - 1].kind == 3 ? R(3.5f, 5f) : R(-1.4f, 1.5f); Vector3 d = Quaternion.Euler(0, dir, 0) * Vector3.forward; at0 += d * (half + gap + sz * 0.5f); at0.y += dy; half = sz * 0.5f; Pl q = Put(at0, new Vector3(sz, kind == 0 ? 1f : 0.6f, sz), kind);
                if (kind == 1) { q.axis = r.Next(3) == 0 ? Vector3.up : new Vector3(d.z, 0, -d.x); q.amp = q.axis.y > 0 ? 1.3f : R(1.6f, 2.6f) + hard; }
                int cn = kind == 0 ? 3 : 1; for (int c = 0; c < cn; c++) { Vector3 cp = new Vector3((c - (cn - 1) * 0.5f) * 1.1f, 1.5f, 0f); GameObject g = WpB.Prim(q.t, PrimitiveType.Cylinder, cp, new Vector3(0.6f, 0.06f, 0.6f), MaterialLibrary.Neon(new Color(0.75f, 0.55f, 0.1f), "wpcoin")); g.transform.localRotation = Quaternion.Euler(90, 0, 0); picks.Add(new Pick { t = g.transform }); }
                if (rest) { q.flag = WpB.Group(q.t, "Cp"); q.flag.localPosition = new Vector3(-2.5f, 0.5f, 0); WpB.Cyl(q.flag, Vector3.up * 1.3f, 0.12f, 2.6f, Color.white); WpB.Box(q.flag, new Vector3(0.55f, 2.2f, 0), new Vector3(1f, 0.7f, 0.06f), new Color(0.9f, 0.3f, 0.3f)); if (hard > 0.1f) { GameObject f = WpB.Ball(T, Vector3.zero, 1.1f, new Color(0.55f, 0.25f, 0.65f)); for (int e = 0; e < 8; e++) WpB.Box(f.transform, Quaternion.Euler(0, e * 45, 45) * Vector3.up * 0.5f, new Vector3(0.14f, 0.5f, 0.14f), new Color(0.95f, 0.9f, 0.8f), e * 45); WpB.Ball(f.transform, new Vector3(-0.18f, 0.12f, 0.42f), 0.24f, Color.white); WpB.Ball(f.transform, new Vector3(0.18f, 0.12f, 0.42f), 0.24f, Color.white); foes.Add(new Foe { t = f.transform, on = q, a = R(0, 6) }); } }
                if (st < 3 && (i == n / 4 || i == n / 2 || i == n * 3 / 4)) { st++; Vector3 s0 = new Vector3(d.z, 0, -d.x) * (r.Next(2) == 0 ? 1 : -1); Pl w = Put(at0 + s0 * (half + 5.2f + hard) + Vector3.up * R(0.4f, 1.6f), new Vector3(2.6f, 0.6f, 2.6f), 0); Transform g = WpB.Group(w.t, "Star"); g.localPosition = Vector3.up * 1.7f; for (int e = 0; e < 5; e++) { GameObject b = WpB.Glow(g, PrimitiveType.Cube, Quaternion.Euler(0, 0, e * 72) * Vector3.up * 0.32f, new Vector3(0.28f, 0.6f, 0.22f), new Color(1f, 0.75f, 0.15f)); b.transform.localRotation = Quaternion.Euler(0, 0, e * 72); } picks.Add(new Pick { t = g, star = true }); }
                if (kind == 0 && sz > 4.4f) { Color leaf = th == 2 ? new Color(0.6f, 0.9f, 0.85f) : th == 1 ? new Color(0.85f, 0.4f, 0.25f) : th == 4 ? new Color(0.3f, 0.5f, 0.75f) : new Color(0.25f, 0.6f, 0.28f); if (th == 3) WpB.Pine(q.t, new Vector3(sz * 0.36f, 0.5f, sz * 0.34f), 0.9f, new Color(0.75f, 0.88f, 0.92f)); else WpB.Tree(q.t, new Vector3(sz * 0.36f, 0.5f, sz * 0.34f), 0.9f, leaf); }
            }
            { Vector3 d = Quaternion.Euler(0, dir, 0) * Vector3.forward; Pl e = Put(at0 + d * (half + 4f + 6f), new Vector3(12, 1, 12), 0); e.kind = 9; Transform f = WpB.Group(e.t, "Goal"); f.localPosition = Vector3.up * 0.5f; WpB.Cyl(f, Vector3.up * 3f, 0.25f, 6f, Color.white); for (int i = 0; i < 8; i++) WpB.Box(f, new Vector3(0.45f + i % 4 * 0.6f, 4.6f + i / 4 * 0.6f, 0), new Vector3(0.6f, 0.6f, 0.08f), (i + i / 4) % 2 == 0 ? Color.white : new Color(0.1f, 0.1f, 0.12f)); WpB.Cyl(e.t, Vector3.up * 0.56f, 5f, 0.14f, new Color(1f, 0.85f, 0.3f)); }
            for (int i = 0; i < 46; i++) { Transform c = WpB.Group(T, "Cloud"); Vector3 a = pls[r.Next(pls.Count)].p + new Vector3(R(-70, 70), R(-26, -8), R(-70, 70)); if (i % 4 == 0) a.y += R(30, 50); c.localPosition = a; for (int k = 0; k < 4; k++) WpB.Ball(c, new Vector3(k * 3f - 4.5f, R(-0.6f, 0.8f), R(-1.5f, 1.5f)), R(4f, 7f), th == 4 ? new Color(0.3f, 0.32f, 0.55f) : Color.Lerp(Color.white, C.Cam.backgroundColor, 0.25f)); }
        }

        void Move(float dt)
        {
            time += dt; foreach (Pl q in pls)
            {
                q.last = q.p; if (q.kind == 1) q.p = q.at + q.axis * Mathf.Sin(time * 1.1f + q.ph) * q.amp; if (q.kind == 2) { if (q.fall > 0f) { q.fall += dt; if (q.fall > 0.7f) q.p += Vector3.down * dt * (q.fall - 0.7f) * 22f; else q.p = q.at + new Vector3(Mathf.Sin(time * 60f), 0, 0) * 0.05f; if (q.fall > 4f) { q.fall = 0f; q.p = q.last = q.at; } } }
                if (q.kind == 1 || q.kind == 2) q.t.localPosition = q.p;
            }
            foreach (Pick k in picks) if (!k.gone) k.t.Rotate(k.star ? Vector3.up : Vector3.forward, dt * 140f);
            foreach (Foe f in foes) if (!f.dead) { f.a += dt * 0.8f; float ra = f.on.half.x * 0.62f; Vector3 o = new Vector3(Mathf.Cos(f.a), 0, Mathf.Sin(f.a)) * ra; f.t.localPosition = f.on.p + o + Vector3.up * (f.on.half.y + 0.55f); f.t.localRotation = Quaternion.LookRotation(new Vector3(-o.z, 0, o.x)); }
        }
        public override void Tick(float dt)
        {
            Move(dt); if (midT > 0f) { midT -= dt; tMid.color = new Color(1, 1, 1, Mathf.Clamp01(midT * 2f)); }
            if (man == null) return; yaw += P.look.x * 1.6f; pitch = Mathf.Clamp(pitch - P.look.y * 1.3f, -12f, 60f); hurt -= dt;
            if (done < 0f)
            {
                Vector3 f = Quaternion.Euler(0, yaw, 0) * new Vector3(P.move.x, 0, P.move.y); float max = P.run ? 9.6f : 7.4f; Vector3 h = new Vector3(v.x, 0, v.z); h = Vector3.MoveTowards(h, f * max, dt * (ground ? 60f : 26f)); v.x = h.x; v.z = h.z;
                coyote = ground ? 0.13f : coyote - dt; buffer = P.aDown ? 0.14f : buffer - dt; if (ground) jumps = 0;
                if (buffer > 0f && (coyote > 0f || jumps < 2)) { bool dbl = coyote <= 0f; if (dbl && jumps == 0) jumps = 1; v.y = dbl ? 9.8f : 10.8f; jumps++; coyote = 0f; buffer = 0f; ground = false; stand = null; C.Snd("jump", 1f, dbl ? 1.25f : 1f); if (dbl && man.Cube != null) man.Cube.Play("jump_start", 1.6f); } if (!P.a && v.y > 4f) v.y -= dt * 30f;
                v.y = Mathf.Max(-26f, v.y - 27f * dt); if (stand != null) p += stand.p - stand.last; Vector3 was = p; p += v * dt; ground = false; Pl prev = stand; stand = null;
                foreach (Pl q in pls)
                {
                    Vector3 d = p - q.p; float tp = q.p.y + q.half.y; if (Mathf.Abs(d.x) > q.half.x + 0.3f || Mathf.Abs(d.z) > q.half.z + 0.3f) continue;
                    if (v.y <= 0.01f && p.y <= tp + 0.02f && was.y >= q.last.y + q.half.y - 0.45f) { if (q.kind == 3) { v.y = 17.5f; jumps = 1; C.Snd("jump", 1f, 0.7f); p.y = tp + 0.05f; continue; } if (v.y < -14f) C.Snd("kick", 0.4f); p.y = tp; v.y = 0f; ground = true; stand = q; if (q.kind == 2 && q.fall <= 0f) q.fall = 0.01f; if (q.flag != null && (save - q.p).sqrMagnitude > 4f) { save = q.p + Vector3.up * 1f; C.Snd("coin"); Mid("KAYIT NOKTASI"); q.flag.localScale = Vector3.one * 1.25f; } if (q.kind == 9 && new Vector2(d.x, d.z).magnitude < 3.2f) Finish(); }
                    else if (p.y < tp - 0.1f && p.y + 1.7f > q.p.y - q.half.y) { float px = q.half.x + 0.3f - Mathf.Abs(d.x), pz = q.half.z + 0.3f - Mathf.Abs(d.z), py = p.y + 1.7f - (q.p.y - q.half.y); if (py < px && py < pz && v.y > 0f) { v.y = 0f; p.y -= py; } else if (px < pz) p.x += Mathf.Sign(d.x) * px; else p.z += Mathf.Sign(d.z) * pz; }
                }
                foreach (Pick k in picks) { if (k.gone) continue; if ((T.InverseTransformPoint(k.t.position) - p - Vector3.up * 0.9f).sqrMagnitude < (k.star ? 2.2f : 1.3f)) { k.gone = true; k.t.gameObject.SetActive(false); if (k.star) { stars++; C.Snd("trophy", 0.7f); Mid(stars + " / 3 YILDIZ"); } else { coins++; C.Snd("coin", 0.8f); } } }
                foreach (Foe fo in foes) { if (fo.dead) continue; Vector3 d = p - fo.t.localPosition; if (d.y > 0.1f && d.y < 1f && new Vector2(d.x, d.z).magnitude < 0.95f && v.y < -1f) { fo.dead = true; fo.t.gameObject.SetActive(false); v.y = 10f; coins += 3; C.Snd("hit"); } else if ((d + Vector3.up * 0.8f).sqrMagnitude < 1.15f && hurt <= 0f) { hurt = 1.2f; v = new Vector3(d.x, 0, d.z).normalized * 9f + Vector3.up * 7f; ground = false; stand = null; C.Snd("hit"); } }
                float low = 1e9f; foreach (Pl q in pls) if ((q.p - p).sqrMagnitude < 900f) low = Mathf.Min(low, q.p.y); if (p.y < low - 14f || low > 1e8f && p.y < -60f) { p = save; v = Vector3.zero; deaths++; C.Snd("back"); }
                man.transform.localPosition = p; if (h.sqrMagnitude > 0.5f) man.transform.localRotation = Quaternion.Slerp(man.transform.localRotation, Quaternion.LookRotation(h), dt * 14f); man.anim.SetMove(h.magnitude, ground);
            }
            else { man.anim.SetMove(0f, true); endT += dt; if (!online && endT > 2.4f) End(); if (online && (endT > 30f || AllDone())) End(); }
            if (online) { sendT -= dt; if (sendT <= 0f) { sendT = 0.07f; Send(w => { w.Write((byte)0); W(w, p); w.Write(man.transform.localEulerAngles.y); w.Write(new Vector2(v.x, v.z).magnitude); w.Write(ground); w.Write(done); }); } foreach (Other o in others) if (o != null) { o.r.transform.localPosition = Vector3.Lerp(o.r.transform.localPosition, o.p, dt * 12f); o.r.transform.localRotation = Quaternion.Slerp(o.r.transform.localRotation, Quaternion.Euler(0, o.yaw, 0), dt * 12f); o.r.anim.SetMove(o.sp, o.ground); C.Over(o.tag, o.r.transform.position + Vector3.up * 2.3f); if (o.fin >= 0f && done < 0f) { endT += dt; if (endT > 45f) { done = -2f; } } } if (done == -2f) End(); }
            Vector3 eye = T.position + p + Vector3.up * 1.6f; Quaternion cr = Quaternion.Euler(pitch, yaw, 0); C.Cam.transform.position = Vector3.Lerp(C.Cam.transform.position, eye + cr * new Vector3(0, 0.6f, -camD), 1f - Mathf.Exp(-18f * dt)); C.Cam.transform.rotation = Quaternion.LookRotation(eye + Vector3.up * 0.3f - C.Cam.transform.position); C.Cam.fieldOfView = 62f;
            tHud.text = "★ " + stars + "/3     ● " + coins + "     " + T2(time) + (online ? "" : "     bölüm " + level);
        }
        static string T2(float t) { return (int)t / 60 + ":" + ((int)t % 60).ToString("00") + "." + (int)(t * 10) % 10; }
        bool AllDone() { for (int i = 0; i < others.Length; i++) if (others[i] != null && others[i].fin < 0f) return false; return true; }
        void Finish() { if (done >= 0f) return; done = time; endT = 0f; C.Snd("trophy"); Mid("BÖLÜM TAMAM!"); if (man.Cube != null) man.Cube.Play("wave"); }
        void End()
        {
            if (online) { int place = 1; string s = ""; List<KeyValuePair<float, string>> l = new List<KeyValuePair<float, string>>(); l.Add(new KeyValuePair<float, string>(done < 0f ? 9999f : done, C.UserName)); for (int i = 0; i < others.Length; i++) if (others[i] != null) { float f = others[i].fin < 0f ? 9999f : others[i].fin; l.Add(new KeyValuePair<float, string>(f, names[i])); if (f < (done < 0f ? 9999f : done)) place++; } l.Sort((a, b) => a.Key.CompareTo(b.Key)); for (int i = 0; i < l.Count; i++) s += (i + 1) + ". " + l[i].Value + "  " + (l[i].Key > 9000f ? "bitiremedi" : T2(l[i].Key)) + "\n"; C.Result(place + ". OLDUN", s, null); return; }
            if (stars > Get("y" + level)) Set("y" + level, stars); if (level + 1 > Get("ac", 1)) Set("ac", Mathf.Min(20, level + 1)); C.Trophy("bulut1", "İlk bulut bölümü"); if (level >= 10) C.Trophy("bulut10", "Bulutların efendisi: 10 bölüm"); if (level >= 20) C.Trophy("bulut20", "Gökyüzü senin: 20 bölüm"); int nx = Mathf.Min(20, level + 1); C.Result("BÖLÜM " + level + " TAMAM", new string('★', stars) + new string('☆', 3 - stars) + "    süre " + T2(done) + "    para " + coins + "    düşüş " + deaths, () => { Begin(nx); }, "SONRAKİ BÖLÜM");
        }
        static void W(System.IO.BinaryWriter w, Vector3 a) { w.Write(a.x); w.Write(a.y); w.Write(a.z); }
        public override void Net(int from, System.IO.BinaryReader r) { if (others == null || others[from] == null) return; r.ReadByte(); Other o = others[from]; o.p = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); o.yaw = r.ReadSingle(); o.sp = r.ReadSingle(); o.ground = r.ReadBoolean(); float f = r.ReadSingle(); if (f >= 0f && o.fin < 0f) { o.fin = f; Mid(names[from] + " vardı!"); } }
        public override void Left(int who) { if (others != null && others[who] != null) { UnityEngine.Object.Destroy(others[who].r.gameObject); others[who].tag.text = ""; others[who] = null; } }
        public override void Qa(string s) { Begin(int.Parse(s)); }
    }

    // ---------------------------------------------------------------------------------- TURBO LİGA
    public class WpRace : WpGame
    {
        class Kart { public Transform t; public string name; public int car, idx, lap, place = 1, pid = -1; public float yaw, vyaw, v, steer, boost, drift, nitro = 1f, fin = -1f, line, skill, top, acc, grip, lat, roll, stuck; public Vector3 p, np; public bool mine, human, sliding, boosting; public Text tag; public float prog { get { return lap * 10000f + idx; } } }
        static readonly string[] CarId = { "sedan", "coupe", "taxi", "suv", "pickup", "luxury", "sport", "motorcycle" }, CarName = { "Klasik", "Kuzgun", "Sarı Hız", "Dağcı", "Boğa", "Asil", "Şimşek", "Rüzgâr" };
        static readonly int[] CarPrice = { 0, 800, 1200, 1600, 2000, 3500, 6000, 9000 }; static readonly float[] Top = { 47f, 50f, 49f, 48f, 50f, 53f, 57f, 59f }, Acc = { 17f, 18f, 19f, 18f, 21f, 19f, 21f, 25f }, Grip = { 1f, 1.05f, 1.1f, 1.15f, 1.0f, 1.08f, 1.12f, 1.02f };
        static readonly string[] Track = { "SAHİL YOLU", "ÇÖL FIRTINASI", "KAR ZİRVESİ", "NEON ŞEHİR", "ORMAN YOLU", "ATEŞ DAĞI", "LİMAN", "GÖKKUŞAĞI" };
        readonly List<Kart> karts = new List<Kart>(); Kart my; Vector3[] pt, tg; int N; const float Half = 9f; int track, laps = 3, cupAt = -1; float clock, countT, sendT, endT; int lastBeep; bool racing; Text tPos, tLap, tSpd, tMid, tTime; Image nBar; RectTransform map; Image[] dots; float midT; readonly List<int> pads = new List<int>(); int[] cup = new int[8]; string[] cupName = new string[8]; float camYaw; Vector2 mapMin; float mapK;
        public override string[] OnlineModes { get { return new[] { "Rastgele pist", "Sahil Yolu", "Çöl Fırtınası", "Kar Zirvesi", "Neon Şehir", "Orman Yolu", "Ateş Dağı", "Liman", "Gökkuşağı" }; } }
        int Car { get { return (int)Get("car"); } } bool Has(int c) { return CarPrice[c] == 0 || Get("c" + c) > 0f; }

        public override void Title()
        {
            cupAt = -1; BuildTrack(UnityEngine.Random.Range(0, 8)); C.Tune("race", 9, 138, true); C.Menu("TURBO LİGA", "Liga parası: " + (int)Get("para") + "    Araç: " + CarName[Car], C.Home, "TEK YARIŞ", (Action)(() => Tracks(0)), "ŞAMPİYONA · 4 YARIŞ", (Action)(() => { cup = new int[8]; cupAt = 0; NextCup(); }), "GARAJ", (Action)(() => Garage(Car)), "ARKADAŞLARLA YARIŞ", (Action)C.OpenRoom, "KONSOL ANA EKRANI", (Action)C.Home);
            float a = UnityEngine.Random.value * N; C.PageTick(dt => { a += dt * 5f; int i = (int)a % N, j = (i + 12) % N; C.Cam.transform.position = T.position + Vector3.Lerp(pt[i], pt[(i + 1) % N], a % 1f) + Vector3.up * 7f; C.Cam.transform.rotation = Quaternion.Slerp(C.Cam.transform.rotation, Quaternion.LookRotation(T.position + pt[j] + Vector3.up * 2f - C.Cam.transform.position) * Quaternion.Euler(0, -16, 0), dt * 2f); });
        }
        void Tracks(int pg) { List<object> o = new List<object>(); for (int i = 0; i < 8; i++) { int k = i; float b = Get("rec" + i); o.Add(Track[i] + (b > 0f ? "    rekor " + T2(b) : "")); o.Add((Action)(() => { laps = 3; Begin(k); })); } C.Menu("PİST SEÇ", "Üç tur, sekiz araç", Title, o.ToArray()); }
        void Garage(int c)
        {
            Clear(); C.Look(new Color(0.55f, 0.58f, 0.65f), new Color(0.09f, 0.1f, 0.14f), 0f, 1.3f, Color.white, new Vector3(50, 30, 0)); WpB.Cyl(T, Vector3.down * 0.1f, 9f, 0.2f, new Color(0.2f, 0.21f, 0.25f)); WpB.Box(T, Vector3.down * 0.3f, new Vector3(80, 0.2f, 80), new Color(0.12f, 0.12f, 0.15f)); for (int i = -3; i <= 3; i++) WpB.Glow(T, PrimitiveType.Cube, new Vector3(i * 5f, 5f, 10f), new Vector3(3.6f, 0.15f, 0.3f), new Color(0.4f, 0.6f, 1f)); Transform k = MakeCar(c, T); bool h = Has(c);
            C.Menu("GARAJ", CarName[c] + "\nHız " + (int)(Top[c] * 4.2f) + " km/sa    Hızlanma " + (int)(Acc[c] * 4) + "    Yol tutuş " + (int)(Grip[c] * 80) + "\nLiga parası: " + (int)Get("para"), Title, h ? (c == Car ? "BU ARAÇ SEÇİLİ" : "BU ARACI SEÇ") : "SATIN AL · " + CarPrice[c], (Action)(() => { if (h) { Set("car", c); Title(); } else if (Get("para") >= CarPrice[c]) { Set("para", Get("para") - CarPrice[c]); Set("c" + c, 1f); Set("car", c); C.Snd("trophy"); bool all = true; for (int i = 0; i < 8; i++) all &= Has(i); if (all) C.Trophy("turboG", "Dolu garaj"); Garage(c); } else { C.Snd("back"); C.Toast("Yetersiz liga parası", "Yarış kazan"); } }), "SONRAKİ ARAÇ ▸", (Action)(() => { Garage((c + 1) % 8); C.Choose(1); }), "◂ ÖNCEKİ ARAÇ", (Action)(() => { Garage((c + 7) % 8); C.Choose(2); }), "GERİ", (Action)Title);
            C.Cam.transform.position = T.position + new Vector3(-3.6f, 2.2f, -7.6f); C.Cam.transform.rotation = Quaternion.LookRotation(new Vector3(1.6f, -1.4f, 7.6f)); C.PageTick(dt => k.Rotate(0, dt * 30f, 0));
        }
        static Transform MakeCar(int c, Transform p)
        {
            VehicleDef d = GameData.Vehicle(CarId[c]); Transform t = WpB.Group(p, "Kart"); Transform b = WpB.Group(t, "Body"); if (d != null) { VehicleFactory.BuildVisual(b, d); ModelLibrary.DressVehicle(b, d); foreach (Collider k in b.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.Destroy(k); foreach (Light l in b.GetComponentsInChildren<Light>(true)) l.enabled = false; } return t;
        }
        void NextCup() { int[] o = { 0, 4, 1, 5 }; if (Get("kupa1") > 0f) o = new[] { 6, 2, 3, 7 }; laps = 3; Begin(o[cupAt]); }
        public override void OnlineStart() { int m = int.Parse(mode); laps = 3; cupAt = -1; Begin(m == 0 ? rnd.Next(8) : m - 1); }

        void Begin(int tr)
        {
            BuildTrack(tr); C.Play(); karts.Clear(); int n = 8; my = null; System.Random r = new System.Random(online ? seed : Environment.TickCount); string[] bots = { "Rüzgâr", "Demir", "Kartal", "Bora", "Yıldız", "Poyraz", "Çelik", "Fırtına" };
            for (int i = 0; i < n; i++)
            {
                bool hum = online ? i < ids.Length : i == n - 1; bool mine = online ? i == me || !hum && me == 0 : true; Kart k = new Kart { pid = i, human = hum, mine = mine, name = hum ? (online ? names[i] : C.UserName) : bots[i] }; k.car = hum ? (!online || i == me ? Car : r.Next(8)) : r.Next(cupAt >= 0 ? 4 : 8); bool me2 = hum && (!online || i == me); k.t = MakeCar(k.car, T); if (!me2) { Color pc = Color.HSVToRGB(i / 8f, 0.75f, 0.9f); ModelLibrary.TintVehicle(k.t.gameObject, pc); }
                k.skill = hum ? 1f : Mathf.Lerp(0.86f, 0.99f, i / 7f) + (cupAt >= 0 ? cupAt * 0.008f : 0f); k.top = Top[k.car] * (hum ? 1f : k.skill); if (!hum) k.top = 52f * k.skill; k.acc = Acc[k.car]; k.grip = Grip[k.car]; int s = N - 4 - i * 3; k.idx = s; k.lap = -1; Vector3 sd = new Vector3(tg[s].z, 0, -tg[s].x); k.lat = i % 2 == 0 ? 3.4f : -3.4f; k.p = k.np = pt[s] + sd * k.lat; k.yaw = k.vyaw = Mathf.Atan2(tg[s].x, tg[s].z) * Mathf.Rad2Deg; k.line = (float)r.NextDouble() * 8f - 4f;
                karts.Add(k); if (me2) my = k; else k.tag = C.Txt(C.Hud, k.name, 0, 0, 240, 30, 20, hum ? new Color(0.6f, 0.9f, 1f) : new Color(1, 1, 1, 0.8f), TextAnchor.MiddleCenter); k.t.localPosition = k.p; k.t.localRotation = Quaternion.Euler(0, k.yaw, 0);
            }
            camYaw = my.yaw; tPos = C.Txt(C.Hud, "", 60, 40, 400, 130, 100, Color.white); tLap = C.Txt(C.Hud, "", 66, 160, 400, 50, 32, Color.white); tTime = C.Txt(C.Hud, "", 1460, 40, 400, 60, 38, Color.white, TextAnchor.MiddleRight); tSpd = C.Txt(C.Hud, "", 1400, 900, 460, 110, 88, Color.white, TextAnchor.MiddleRight); tMid = C.Txt(C.Hud, "", 0, 260, 1920, 240, 150, Color.white, TextAnchor.MiddleCenter); C.Pan(C.Hud, 1500, 1014, 360, 18, new Color(0, 0, 0, 0.5f), 3f); nBar = C.Pan(C.Hud, 1500, 1014, 360, 18, new Color(0.3f, 0.75f, 1f), 3f); C.Txt(C.Hud, "NİTRO", 1380, 1000, 110, 44, 22, new Color(1, 1, 1, 0.8f), TextAnchor.MiddleRight);
            map = C.Pan(C.Hud, 60, 780, 260, 260, new Color(0, 0, 0, 0.35f), 0.8f).rectTransform; mapMin = new Vector2(1e9f, 1e9f); Vector2 mx = -mapMin; foreach (Vector3 q in pt) { mapMin = Vector2.Min(mapMin, new Vector2(q.x, q.z)); mx = Vector2.Max(mx, new Vector2(q.x, q.z)); } mapK = 220f / Mathf.Max(mx.x - mapMin.x, mx.y - mapMin.y); for (int i = 0; i < N; i += 3) Dot(pt[i], new Color(1, 1, 1, 0.5f), 5f); dots = new Image[n]; for (int i = 0; i < n; i++) dots[i] = Dot(karts[i].p, karts[i] == my ? new Color(1f, 0.85f, 0.2f) : karts[i].human ? new Color(0.3f, 0.9f, 1f) : new Color(1f, 0.35f, 0.3f), karts[i] == my ? 16f : 11f);
            clock = 0f; countT = 4f; lastBeep = 4; racing = false; endT = 0f; C.Cam.transform.position = T.position + my.p - Quaternion.Euler(0, my.yaw, 0) * Vector3.forward * 9f + Vector3.up * 4f;
        }
        Image Dot(Vector3 w, Color c, float s) { Image d = UIFactory.Img(map, "D", UIFactory.Circle, c); WeeKPlay.At(d.rectTransform, 0, 0, s, s); Put(d, w); return d; }
        void Put(Image d, Vector3 w) { float s = d.rectTransform.sizeDelta.x; d.rectTransform.anchoredPosition = new Vector2(20f + (w.x - mapMin.x) * mapK - s * 0.5f, -240f + (w.z - mapMin.y) * mapK + s * 0.5f); }

        // ------------------------------------------------------------------ the track: a closed curve from a few waves
        void BuildTrack(int k)
        {
            Clear(); track = k; pads.Clear(); System.Random r = new System.Random(1000 + k * 37); float R(float a, float b) { return a + (b - a) * (float)r.NextDouble(); }
            int cp = 14 + k % 3 * 2; List<Vector3> c = new List<Vector3>(); float ph = R(0, 6), ph2 = R(0, 6), hi = k == 2 ? 26f : k == 5 ? 22f : k == 7 ? 30f : k == 0 || k == 6 ? 3f : 12f; for (int i = 0; i < cp; i++) { float a = i / (float)cp * Mathf.PI * 2f, rad = 165f + Mathf.Sin(a * 2f + ph) * 34f + Mathf.Sin(a * 3f + ph2) * 30f + R(-26, 26); c.Add(new Vector3(Mathf.Cos(a) * rad * 1.35f, hi * (0.5f + 0.5f * Mathf.Sin(a * 2f + ph2)), Mathf.Sin(a) * rad)); }
            List<Vector3> fine = new List<Vector3>(); for (int i = 0; i < cp; i++) { Vector3 a = c[(i + cp - 1) % cp], b = c[i], d = c[(i + 1) % cp], e = c[(i + 2) % cp]; for (int j = 0; j < 40; j++) { float t = j / 40f; fine.Add(0.5f * (2f * b + (d - a) * t + (2f * a - 5f * b + 4f * d - e) * t * t + (3f * b - a - 3f * d + e) * t * t * t)); } }
            float len = 0f; for (int i = 0; i < fine.Count; i++) len += Vector3.Distance(fine[i], fine[(i + 1) % fine.Count]); N = (int)(len / 4f); pt = new Vector3[N]; tg = new Vector3[N]; float step = len / N, acc = 0f; int at = 0; pt[0] = fine[0]; for (int i = 1, f = 0; i < N && f < fine.Count * 2; f++) { Vector3 a = fine[f % fine.Count], b = fine[(f + 1) % fine.Count]; float l = Vector3.Distance(a, b); while (i < N && acc + l >= i * step) { pt[i] = Vector3.Lerp(a, b, (i * step - acc) / l); i++; } acc += l; at = f; }
            for (int i = 0; i < N; i++) tg[i] = (pt[(i + 1) % N] - pt[(i + N - 1) % N]).normalized;
            Color road = k == 7 ? new Color(0.3f, 0.2f, 0.45f) : new Color(0.2f, 0.2f, 0.22f), land = new[] { new Color(0.9f, 0.8f, 0.55f), new Color(0.82f, 0.6f, 0.36f), new Color(0.93f, 0.95f, 1f), new Color(0.1f, 0.1f, 0.17f), new Color(0.28f, 0.5f, 0.22f), new Color(0.24f, 0.18f, 0.17f), new Color(0.42f, 0.44f, 0.46f), new Color(0.12f, 0.1f, 0.25f) }[k], k1 = k == 3 || k == 7 ? new Color(0.2f, 0.9f, 1f) : new Color(0.85f, 0.15f, 0.15f);
            Color[] sky = { new Color(0.5f, 0.78f, 1f), new Color(1f, 0.76f, 0.5f), new Color(0.78f, 0.87f, 0.97f), new Color(0.06f, 0.05f, 0.15f), new Color(0.6f, 0.8f, 0.9f), new Color(0.35f, 0.13f, 0.1f), new Color(0.62f, 0.7f, 0.78f), new Color(0.12f, 0.05f, 0.25f) }; bool night = k == 3 || k == 7; C.Look(night ? new Color(0.45f, 0.4f, 0.75f) : Color.Lerp(sky[k], Color.white, 0.2f), sky[k], k == 2 ? 0.005f : 0.0028f, night ? 0.6f : 1.35f, k == 1 || k == 5 ? new Color(1f, 0.78f, 0.55f) : Color.white, new Vector3(k == 1 ? 25 : 48, 50, 0));
            // ribbons: road, kerbs, verge down to the land
            void Band(float a, float b, float ya, float yb, Material m, int every, float tile) { List<Vector3> v = new List<Vector3>(); List<int> t = new List<int>(); List<Vector2> uv = new List<Vector2>(); for (int i = 0; i < N; i++) { if (every > 0 && i / 2 % 2 != every - 1) continue; int j = (i + 1) % N; Vector3 s0 = new Vector3(tg[i].z, 0, -tg[i].x).normalized, s1 = new Vector3(tg[j].z, 0, -tg[j].x).normalized; int o = v.Count; v.Add(pt[i] + s0 * a + Vector3.up * ya); v.Add(pt[i] + s0 * b + Vector3.up * yb); v.Add(pt[j] + s1 * a + Vector3.up * ya); v.Add(pt[j] + s1 * b + Vector3.up * yb); if (yb < -50f) { Vector3 q = v[o + 1]; q.y = -1.5f; v[o + 1] = q; q = v[o + 3]; q.y = -1.5f; v[o + 3] = q; } for (int u = 0; u < 4; u++) uv.Add(new Vector2(v[o + u].x / tile, v[o + u].z / tile)); t.AddRange(new[] { o, o + 2, o + 1, o + 1, o + 2, o + 3 }); } WpB.Solid(T, "Band", v, t, uv, m); }
            Material mr = k == 7 ? MaterialLibrary.Cloth(road) : MaterialLibrary.AsphaltPlain; Band(-Half, Half, 0f, 0f, mr, 0, 9f); Band(Half, Half + 1.2f, 0.03f, 0.1f, MaterialLibrary.Cloth(Color.white), 1, 4f); Band(Half, Half + 1.2f, 0.03f, 0.1f, night ? MaterialLibrary.Neon(k1) : MaterialLibrary.Cloth(k1), 2, 4f); Band(-Half - 1.2f, -Half, 0.1f, 0.03f, MaterialLibrary.Cloth(Color.white), 1, 4f); Band(-Half - 1.2f, -Half, 0.1f, 0.03f, night ? MaterialLibrary.Neon(k1) : MaterialLibrary.Cloth(k1), 2, 4f); Band(-0.16f, 0.16f, 0.03f, 0.03f, MaterialLibrary.Cloth(new Color(0.95f, 0.9f, 0.6f)), 1, 4f);
            Band(Half + 1.2f, Half + 7f, 0.08f, -0.3f, MaterialLibrary.Cloth(land), 0, 4f); Band(-Half - 7f, -Half - 1.2f, -0.3f, 0.08f, MaterialLibrary.Cloth(land), 0, 4f); Band(Half + 7f, Half + 22f, -0.3f, -99f, MaterialLibrary.Cloth(land * 0.92f), 0, 4f); { /* other side */ List<Vector3> v = new List<Vector3>(); List<int> t = new List<int>(); for (int i = 0; i < N; i++) { Vector3 s0 = new Vector3(tg[i].z, 0, -tg[i].x).normalized; Vector3 a = pt[i] - s0 * (Half + 7f) + Vector3.down * 0.3f, b = pt[i] - s0 * (Half + 22f); b.y = -1.5f; v.Add(b); v.Add(a); int j = (i + 1) % N; t.AddRange(new[] { i * 2, j * 2, i * 2 + 1, i * 2 + 1, j * 2, j * 2 + 1 }); } WpB.Solid(T, "Verge", v, t, null, MaterialLibrary.Cloth(land * 0.92f)); }
            WpB.Box(T, new Vector3(0, -2f, 0), new Vector3(1400, 1, 1400), k == 0 || k == 6 ? new Color(0.16f, 0.5f, 0.7f) : k == 5 ? new Color(0.14f, 0.1f, 0.1f) : land * 0.96f); if (k == 5) for (int i = 0; i < 26; i++) WpB.Glow(T, PrimitiveType.Cube, new Vector3(R(-330, 330), -1.45f, R(-260, 260)), new Vector3(R(10, 46), 0.1f, R(8, 30)), new Color(1f, 0.32f, 0.05f));
            // start arch, boards, boost pads
            { Transform g = WpB.Group(T, "Start"); g.localPosition = pt[0]; g.localRotation = Quaternion.LookRotation(new Vector3(tg[0].x, 0, tg[0].z)); WpB.Box(g, new Vector3(-Half - 1.5f, 4, 0), new Vector3(1, 8, 1), k1); WpB.Box(g, new Vector3(Half + 1.5f, 4, 0), new Vector3(1, 8, 1), k1); WpB.Box(g, new Vector3(0, 8.4f, 0), new Vector3(Half * 2 + 5, 2, 1.2f), new Color(0.08f, 0.08f, 0.1f)); for (int i = 0; i < 18; i++) for (int j = 0; j < 2; j++) WpB.Box(g, new Vector3(-8.5f + i, 0.04f, j), new Vector3(1, 0.04f, 1), (i + j) % 2 == 0 ? Color.white : new Color(0.06f, 0.06f, 0.07f)); }
            for (int i = 0; i < 7; i++) { int a = (int)((i + 0.6f) * N / 7f + R(-6, 6)) % N; float lat = R(-5f, 5f); pads.Add(a); pads.Add((int)(lat * 100f)); Transform g = WpB.Group(T, "Pad"); g.localPosition = pt[a] + new Vector3(tg[a].z, 0, -tg[a].x).normalized * lat + Vector3.up * 0.05f; g.localRotation = Quaternion.LookRotation(tg[a]); for (int j = 0; j < 3; j++) { GameObject q = WpB.Glow(g, PrimitiveType.Cube, new Vector3(-0.75f, 0, j * 1.5f - 1.5f), new Vector3(2.1f, 0.05f, 0.5f), new Color(0.1f, 0.8f, 1f)); q.transform.localRotation = Quaternion.Euler(0, -35, 0); q = WpB.Glow(g, PrimitiveType.Cube, new Vector3(0.75f, 0, j * 1.5f - 1.5f), new Vector3(2.1f, 0.05f, 0.5f), new Color(0.1f, 0.8f, 1f)); q.transform.localRotation = Quaternion.Euler(0, 35, 0); } }
            // what stands beside the road
            for (int i = 0; i < 230; i++)
            {
                int a = r.Next(N); float sd = r.Next(2) == 0 ? 1 : -1, far = Half + R(5f, 60f); Vector3 q = pt[a] + new Vector3(tg[a].z, 0, -tg[a].x).normalized * sd * far; bool clash = false; for (int j = 0; j < N; j += 2) if (new Vector2(pt[j].x - q.x, pt[j].z - q.z).sqrMagnitude < (Half + (k == 0 && i % 3 == 0 || k == 3 || k == 7 ? 15f : k == 1 || k == 5 || k == 6 ? 10f : 6f)) * (Half + (k == 0 && i % 3 == 0 || k == 3 || k == 7 ? 15f : k == 1 || k == 5 || k == 6 ? 10f : 6f))) { clash = true; break; } if (clash) continue; float y = far < Half + 7f ? pt[a].y - 0.2f : Mathf.Lerp(pt[a].y - 0.3f, -1.5f, Mathf.Clamp01((far - Half - 7f) / 15f)); q.y = y;
                if (k == 0) { if (i % 3 == 0) WpB.Box(T, q + Vector3.up * 3f, new Vector3(R(6, 10), R(6, 14), R(6, 10)), Color.HSVToRGB(R(0, 1), 0.25f, 0.95f), R(0, 90)); else MeshFactory.Palm(T, T.position + q, R(1f, 1.5f), i); } else if (k == 1) { if (i % 2 == 0) { Transform g = WpB.Group(T, "Cactus"); g.localPosition = q; float s = R(0.8f, 1.6f); Color cc = new Color(0.25f, 0.48f, 0.25f); WpB.Cyl(g, Vector3.up * 1.6f * s, 0.6f * s, 3.2f * s, cc); WpB.Box(g, new Vector3(0.7f, 1.8f, 0) * s, new Vector3(1f, 0.35f, 0.35f) * s, cc); WpB.Cyl(g, new Vector3(1.1f, 2.3f, 0) * s, 0.36f * s, 1.2f * s, cc); } else WpB.Box(T, q + Vector3.up, new Vector3(R(3, 12), R(3, 18), R(3, 12)), new Color(0.72f, 0.42f, 0.26f), R(0, 90)); }
                else if (k == 2) WpB.Pine(T, q, R(1.2f, 2.6f), i % 3 == 0 ? new Color(0.85f, 0.92f, 0.97f) : new Color(0.2f, 0.42f, 0.35f)); else if (k == 3 || k == 7) { float h = R(8, 46); WpB.Box(T, q + Vector3.up * h * 0.5f, new Vector3(R(7, 12), h, R(7, 12)), new Color(0.1f, 0.1f, 0.18f)); WpB.Glow(T, PrimitiveType.Cube, q + Vector3.up * h, new Vector3(R(7, 12), 0.4f, R(7, 12)), Color.HSVToRGB(R(0.5f, 1f), 0.8f, 1f)); } else if (k == 4) { if (i % 2 == 0) WpB.Tree(T, q, R(1.4f, 2.8f), Color.Lerp(new Color(0.2f, 0.5f, 0.2f), new Color(0.5f, 0.6f, 0.2f), R(0, 1))); else WpB.Pine(T, q, R(1.4f, 2.8f), new Color(0.15f, 0.38f, 0.2f)); } else if (k == 5) WpB.Box(T, q + Vector3.up, new Vector3(R(2, 9), R(2, 22), R(2, 9)), new Color(0.2f, 0.15f, 0.15f), R(0, 90)); else for (int j = 0; j < r.Next(1, 4); j++) WpB.Box(T, q + Vector3.up * (1.3f + j * 2.6f), new Vector3(2.5f, 2.5f, 7f), Color.HSVToRGB(R(0, 1), 0.65f, 0.75f), i * 30);
            }
            if (k == 2 || k == 5) for (int i = 0; i < 14; i++) { float a = i / 14f * 6.28f, h = R(60, 140); GameObject g = WpB.Box(T, new Vector3(Mathf.Cos(a) * 480f, h * 0.2f, Mathf.Sin(a) * 420f), new Vector3(h, h, h), k == 2 ? new Color(0.85f, 0.9f, 0.97f) : new Color(0.22f, 0.14f, 0.13f)); g.transform.localRotation = Quaternion.Euler(45, a * 57f, 45); }
            List<GameObject> st = new List<GameObject>(); foreach (MeshRenderer m in T.GetComponentsInChildren<MeshRenderer>()) if (m.GetComponent<MeshFilter>().sharedMesh.isReadable) st.Add(m.gameObject); try { StaticBatchingUtility.Combine(st.ToArray(), T.gameObject); } catch { }
        }

        // ------------------------------------------------------------------ driving
        void Drive(Kart k, float thr, float st, bool hand, bool nit, float dt)
        {
            float max = k.top; bool off = Mathf.Abs(k.lat) > Half + 1.2f; if (off) max *= 0.5f; k.boosting = false; if (nit && k.nitro > 0f && k.v > 5f) { k.nitro = Mathf.Max(0f, k.nitro - dt * 0.32f); k.boosting = true; } else k.nitro = Mathf.Min(1f, k.nitro + dt * 0.012f); if (k.boost > 0f) { k.boost -= dt; k.boosting = true; } if (k.boosting) max = max * 1.28f + 2f;
            if (thr > 0f) k.v += (k.v < 0f ? 40f : k.acc * (1f - Mathf.Clamp01(k.v / max)) * 1.6f + (k.boosting ? 14f : 0f)) * thr * dt; else if (thr < 0f) k.v += (k.v > 0f ? -34f : k.v > -11f ? -12f : 0f) * -thr * dt; else k.v = Mathf.MoveTowards(k.v, 0f, 5f * dt); if (k.v > max) k.v = Mathf.MoveTowards(k.v, max, (off ? 34f : 10f) * dt);
            k.steer = Mathf.MoveTowards(k.steer, st, dt * 5.5f); bool sl = hand && k.v > 15f && Mathf.Abs(k.steer) > 0.2f; if (sl) { k.sliding = true; k.drift += dt * Mathf.Abs(Mathf.DeltaAngle(k.yaw, k.vyaw)) * 0.05f; } else if (k.sliding && Mathf.Abs(Mathf.DeltaAngle(k.yaw, k.vyaw)) < 9f || k.v < 10f) { if (k.sliding && k.drift > 0.7f) { k.boost = Mathf.Min(1.6f, k.drift * 0.7f); k.nitro = Mathf.Min(1f, k.nitro + k.drift * 0.12f); if (k == my) C.Snd("jump", 0.7f, 0.6f); } k.sliding = false; k.drift = 0f; }
            float tr = 92f * Mathf.Clamp01(Mathf.Abs(k.v) / 9f) * Mathf.Lerp(1f, 0.5f, Mathf.Clamp01(k.v / 60f)) * k.grip * (sl ? 1.45f : 1f); k.yaw += k.steer * tr * dt * Mathf.Sign(k.v + 0.01f); k.vyaw = Mathf.LerpAngle(k.vyaw, k.yaw, 1f - Mathf.Exp(-(k.sliding ? 2.3f : 9f) * k.grip * dt)); k.p += Quaternion.Euler(0, k.vyaw, 0) * Vector3.forward * k.v * dt; Ground(k, dt, true);
        }
        void Ground(Kart k, float dt, bool wall)
        {
            float best = 1e9f; int bi = k.idx; for (int o = -6; o <= 10; o++) { int i = ((k.idx + o) % N + N) % N; float d = new Vector2(pt[i].x - k.p.x, pt[i].z - k.p.z).sqrMagnitude; if (d < best) { best = d; bi = i; } }
            if (k.idx > N - 30 && bi < 30) { k.lap++; if (k.mine) LapDone(k); } else if (k.idx < 30 && bi > N - 30) k.lap--; k.idx = bi; Vector3 sd = new Vector3(tg[bi].z, 0, -tg[bi].x).normalized; Vector3 rel = k.p - pt[bi]; k.lat = Vector3.Dot(rel, sd); float al = Vector3.Dot(new Vector3(rel.x, 0, rel.z), new Vector3(tg[bi].x, 0, tg[bi].z).normalized);
            float lim = Half + 5.6f; if (wall && Mathf.Abs(k.lat) > lim) { k.p -= sd * (k.lat - Mathf.Sign(k.lat) * lim); k.lat = Mathf.Sign(k.lat) * lim; float rya = Mathf.Atan2(tg[bi].x, tg[bi].z) * Mathf.Rad2Deg; if (Mathf.Abs(Mathf.DeltaAngle(k.vyaw, rya)) < 100f) k.vyaw = Mathf.LerpAngle(k.vyaw, rya, 0.4f); if (k.v > 14f) { k.v *= 1f - dt * 2.4f; } }
            Vector3 nx = pt[(bi + (al >= 0 ? 1 : N - 1)) % N]; float y = Mathf.Lerp(pt[bi].y, nx.y, Mathf.Clamp01(Mathf.Abs(al) / 4f)) - (Mathf.Abs(k.lat) > Half + 1.2f ? (Mathf.Abs(k.lat) - Half - 1.2f) * 0.065f : 0f); k.p.y = y; if (wall) for (int i = 0; i < pads.Count; i += 2) if (Mathf.Abs(bi - pads[i]) < 2 && Mathf.Abs(k.lat - pads[i + 1] / 100f) < 2.4f && k.boost < 0.8f) { k.boost = 1.3f; k.v += 5f; if (k == my) C.Snd("jump", 0.9f, 0.5f); }
        }
        void LapDone(Kart k) { if (k.lap >= laps && k.fin < 0f) { k.fin = clock; if (k == my) { C.Snd("trophy"); Mid("BİTTİ!"); } } else if (k == my && k.lap > 0) { C.Snd("ok"); Mid(k.lap == laps - 1 ? "SON TUR!" : (k.lap + 1) + ". TUR"); } }
        void Mid(string s) { tMid.text = s; midT = 1.6f; }
        void Brain(Kart k, float dt)
        {
            int look = 5 + (int)(k.v * 0.28f); int a = (k.idx + look) % N, b = (k.idx + look + 8) % N; float bend = Mathf.DeltaAngle(Mathf.Atan2(tg[k.idx].x, tg[k.idx].z) * 57.3f, Mathf.Atan2(tg[b].x, tg[b].z) * 57.3f); Vector3 sd = new Vector3(tg[a].z, 0, -tg[a].x).normalized; float want = Mathf.Clamp(k.line + bend * 0.11f, -6.5f, 6.5f);
            foreach (Kart o in karts) { if (o == k) continue; Vector3 d = o.p - k.p; float f = Vector3.Dot(d, tg[k.idx]); if (f > 0f && f < 13f && Mathf.Abs(o.lat - k.lat) < 2.6f && o.v < k.v + 1f) want = o.lat + (o.lat > 0 ? -4.4f : 4.4f); } Vector3 to = pt[a] + sd * want - k.p; float err = Mathf.DeltaAngle(k.yaw, Mathf.Atan2(to.x, to.z) * 57.3f); float lim = 62f - Mathf.Abs(bend) * 0.42f; float gap = my != null ? (my.prog - k.prog) : 0f; float rub = Mathf.Clamp(gap * 0.0016f, -0.07f, 0.1f); k.top = 52f * k.skill * (1f + rub);
            Drive(k, k.v > lim ? -0.6f : 1f, Mathf.Clamp(err / 16f, -1f, 1f), false, k.nitro > 0.6f && Mathf.Abs(bend) < 12f && k.idx % 60 < 20, dt); k.stuck = k.v < 3f ? k.stuck + dt : 0f; if (k.stuck > 2.5f) { k.stuck = 0f; k.p = pt[k.idx]; k.yaw = k.vyaw = Mathf.Atan2(tg[k.idx].x, tg[k.idx].z) * 57.3f; k.v = 10f; }
        }
        public override void Tick(float dt)
        {
            if (my == null) return; if (midT > 0f) { midT -= dt; if (midT <= 0f) tMid.text = ""; }
            if (countT > 0f) { countT -= dt; int c = Mathf.CeilToInt(countT); if (c != lastBeep && c <= 3) { lastBeep = c; if (c > 0) { C.Snd("beep"); tMid.text = c.ToString(); } else { C.Snd("go"); racing = true; Mid("BAŞLA!"); } } }
            else clock += dt;
            if (racing) foreach (Kart k in karts) { if (!k.mine) continue; if (k == my && k.fin < 0f && !WeeKPlay.Auto) Drive(k, P.move.y > 0.1f || P.fire ? 1f : P.move.y < -0.1f || P.aim ? -1f : 0f, P.move.x, P.a, P.run || P.x, dt); else { Brain(k, dt); } }
            foreach (Kart k in karts) if (!k.mine) { k.np += Quaternion.Euler(0, k.vyaw, 0) * Vector3.forward * k.v * dt; k.p = Vector3.Lerp(k.p, k.np, 1f - Mathf.Exp(-9f * dt)); int lp = k.lap; Ground(k, dt, false); k.lap = lp; }
            for (int i = 0; i < karts.Count; i++) for (int j = i + 1; j < karts.Count; j++) { Kart a = karts[i], b = karts[j]; Vector3 d = b.p - a.p; d.y = 0; float m = d.magnitude; if (m > 2.5f || m < 0.01f) continue; d /= m; float push = (2.5f - m) * 0.5f; if (a.mine) a.p -= d * push; if (b.mine) b.p += d * push; float rv = Vector3.Dot(Quaternion.Euler(0, a.vyaw, 0) * Vector3.forward * a.v - Quaternion.Euler(0, b.vyaw, 0) * Vector3.forward * b.v, d); if (rv > 4f) { if (a.mine) a.v *= 0.95f; if (b.mine) b.v += rv * 0.15f; if (a == my || b == my) C.Snd("hit", 0.5f); } }
            List<Kart> ord = new List<Kart>(karts); ord.Sort((a, b) => a.fin >= 0f && b.fin >= 0f ? a.fin.CompareTo(b.fin) : a.fin >= 0f ? -1 : b.fin >= 0f ? 1 : b.prog.CompareTo(a.prog)); for (int i = 0; i < ord.Count; i++) ord[i].place = i + 1;
            foreach (Kart k in karts)
            {
                k.roll = Mathf.Lerp(k.roll, -k.steer * Mathf.Clamp01(k.v / 30f) * (CarId[k.car] == "motorcycle" ? -26f : 3.5f), dt * 8f); int j = (k.idx + 1) % N; float pitch = -Mathf.Asin(Mathf.Clamp((pt[j].y - pt[k.idx].y) / 4f, -1f, 1f)) * 57.3f; float slip = Mathf.DeltaAngle(k.vyaw, k.yaw); k.t.localPosition = k.p; k.t.localRotation = Quaternion.Slerp(k.t.localRotation, Quaternion.Euler(pitch * Mathf.Cos((k.yaw - Mathf.Atan2(tg[k.idx].x, tg[k.idx].z) * 57.3f) * Mathf.Deg2Rad), k.yaw + slip * 0.35f, k.roll), 1f - Mathf.Exp(-16f * dt)); if (k.tag != null) C.Over(k.tag, T.position + k.p + Vector3.up * 2.4f); Put(dots[karts.IndexOf(k)], k.p);
            }
            float sp = Mathf.Abs(my.v); C.Hum("engine", 0.22f, 0.5f + sp / 34f % 1.1f + sp / 90f + (my.boosting ? 0.15f : 0f)); camYaw = Mathf.LerpAngle(camYaw, Mathf.LerpAngle(my.yaw, my.vyaw, 0.45f), 1f - Mathf.Exp(-7f * dt)); Vector3 back = Quaternion.Euler(0, camYaw, 0) * Vector3.forward; Vector3 cp = T.position + my.p - back * (7.4f + sp * 0.035f) + Vector3.up * 3.3f; C.Cam.transform.position = new Vector3(cp.x, Mathf.Lerp(C.Cam.transform.position.y, cp.y, 1f - Mathf.Exp(-10f * dt)), cp.z); C.Cam.transform.rotation = Quaternion.LookRotation(T.position + my.p + back * 7f + Vector3.up * 1.2f - C.Cam.transform.position); C.Cam.fieldOfView = Mathf.Lerp(C.Cam.fieldOfView, 62f + sp * 0.28f + (my.boosting ? 9f : 0f), dt * 5f);
            tPos.text = my.place + ".<size=44> / 8</size>"; tLap.text = "TUR " + Mathf.Clamp(my.lap + 1, 1, laps) + " / " + laps; tTime.text = T2(clock); tSpd.text = (int)(sp * 4.2f) + "<size=32> km/sa</size>"; nBar.rectTransform.sizeDelta = new Vector2(Mathf.Max(12f, 360f * my.nitro), 18); nBar.color = my.boosting ? new Color(1f, 0.6f, 0.2f) : new Color(0.3f, 0.75f, 1f);
            if (online) { sendT -= dt; if (sendT <= 0f) { sendT = 0.066f; Send(w => { foreach (Kart k in karts) if (k.mine) { w.Write((byte)(k.pid + 1)); w.Write((byte)k.car); w.Write(k.p.x); w.Write(k.p.z); w.Write(k.yaw); w.Write(k.vyaw); w.Write(k.v); w.Write((sbyte)k.lap); w.Write((short)k.idx); w.Write(k.fin); w.Write((sbyte)(k.steer * 100)); } w.Write((byte)0); }); } }
            if (my.fin >= 0f) { endT += dt; bool all = true; foreach (Kart k in karts) if (k.human && k.fin < 0f) all = false; if (endT > 4f && (all || endT > 40f)) End(ord); }
            else if (online) { bool any = false; foreach (Kart k in karts) any |= k.human && k.fin >= 0f; if (any) { endT += dt; if (endT > 60f) End(ord); } }
        }
        void End(List<Kart> o)
        {
            int pl = my.place; int[] pay = { 600, 420, 300, 220, 160, 120, 90, 60 }, pts = { 15, 12, 10, 8, 6, 4, 2, 1 }; string s = ""; int won = pay[pl - 1] + (online ? 200 : 0); Set("para", Get("para") + won); for (int i = 0; i < 8; i++) s += (i + 1) + ". " + o[i].name + "    " + (o[i].fin >= 0f ? T2(o[i].fin) : "") + "\n"; float rec = Get("rec" + track); if (my.fin > 0f && (rec <= 0f || my.fin < rec)) { Set("rec" + track, my.fin); C.Toast("Yeni rekor", Track[track]); } if (pl == 1) C.Trophy("turbo1", "İlk yarış zaferi"); C.Hum(null, 0, 1); my = null;
            int tr = track; if (cupAt < 0) { C.Result(pl + ". OLDUN", "+" + won + " liga parası", () => Begin(tr)); Board(s); return; }
            for (int i = 0; i < 8; i++) { cup[o[i].pid] += pts[i]; cupName[o[i].pid] = o[i].name; } List<int> ci = new List<int>(); for (int i = 0; i < 8; i++) ci.Add(i); ci.Sort((a, b) => cup[b].CompareTo(cup[a])); s = "PUAN DURUMU\n"; int mp = 0; for (int i = 0; i < 8; i++) { s += (i + 1) + ". " + cupName[ci[i]] + "    " + cup[ci[i]] + "\n"; if (ci[i] == 7) mp = i + 1; } cupAt++;
            if (cupAt < 4) { int keep = cupAt; C.Result("YARIŞ " + cupAt + " / 4", pl + ". oldun", () => { cupAt = keep; NextCup(); }, "SONRAKİ YARIŞ"); Board(s); } else { cupAt = -1; if (mp == 1) { Set("kupa1", Get("kupa1") + 1); Set("para", Get("para") + 3000); C.Trophy("turboS", "Liga şampiyonu"); } C.Result(mp == 1 ? "ŞAMPİYONSUN!" : "ŞAMPİYONADA " + mp + ".", mp == 1 ? "+3000 liga parası" : "Bir daha dene", () => { cup = new int[8]; cupAt = 0; NextCup(); }, "YENİ ŞAMPİYONA"); Board(s); }
        }
        void Board(string s) { C.Pan(C.PageRoot, 1180, 330, 620, 500, new Color(0, 0, 0, 0.45f), 1.1f); C.Txt(C.PageRoot, s, 1220, 350, 560, 460, 30, Color.white, TextAnchor.UpperLeft); }
        static string T2(float t) { return (int)t / 60 + ":" + ((int)t % 60).ToString("00") + "." + ((int)(t * 100) % 100).ToString("00"); }
        public override void Net(int from, System.IO.BinaryReader r)
        {
            for (int c = r.ReadByte(); c != 0; c = r.ReadByte())
            {
                int car = r.ReadByte(); Vector3 q = new Vector3(r.ReadSingle(), 0, r.ReadSingle()); float y = r.ReadSingle(), vy = r.ReadSingle(), v = r.ReadSingle(); int lap = r.ReadSByte(), idx = r.ReadInt16(); float fin = r.ReadSingle(), st = r.ReadSByte() / 100f; if (c - 1 >= karts.Count) continue; Kart k = karts[c - 1]; if (k.mine) continue; k.np = q; k.yaw = y; k.vyaw = vy; k.v = v; k.lap = lap; k.idx = idx; k.steer = st; if (fin >= 0f) k.fin = fin; if (k.car != car) { UnityEngine.Object.Destroy(k.t.gameObject); k.car = car; k.t = MakeCar(car, T); ModelLibrary.TintVehicle(k.t.gameObject, Color.HSVToRGB(k.pid / 8f, 0.75f, 0.9f)); }
            }
        }
        public override void Left(int who) { if (who < karts.Count) { karts[who].human = false; if (me == 0) { karts[who].mine = true; karts[who].skill = 0.92f; } } }
        public override void Qa(string s) { laps = 3; Begin(int.Parse(s)); }
        public override void Quit() { C.Hum(null, 0, 1); }
    }

    // ---------------------------------------------------------------------------------- HALI SAHA 27
    public class WpFoot : WpGame
    {
        class Pl { public CharacterRig r; public Vector3 p, v, np; public float yaw, wait, dive, stam = 1f; public int team, num, ctl = -1; public Vector2 home; public bool gk; public Transform ring; public Text tag; }
        class In { public Vector2 mv; public bool run; public float charge; public bool pass, shot, tackle, sw; public float power; }
        static readonly string[] Teams = { "İSTANBUL", "ANKARA", "İZMİR", "TRABZON", "ADANA", "BURSA", "ANTALYA", "SAMSUN", "KONYA", "ESKİŞEHİR", "GAZİANTEP", "SİVAS" };
        static readonly Color[] Kit = { new Color(0.9f, 0.75f, 0.1f), new Color(0.15f, 0.25f, 0.7f), new Color(0.95f, 0.95f, 0.95f), new Color(0.45f, 0.1f, 0.25f), new Color(0.2f, 0.6f, 0.85f), new Color(0.1f, 0.55f, 0.3f), new Color(0.85f, 0.15f, 0.15f), new Color(0.6f, 0.1f, 0.1f), new Color(0.05f, 0.45f, 0.2f), new Color(0.1f, 0.1f, 0.12f), new Color(0.75f, 0.1f, 0.35f), new Color(0.8f, 0.3f, 0.1f) };
        const float HX = 27f, HZ = 16f, GZ = 3f, GH = 2.4f; readonly List<Pl> pl = new List<Pl>(); readonly In[] ins = new In[10]; Vector3 b, bv, nb; Transform ball; Pl own; int lastTeam; float kickT, clock, sendT, ko, cel, stealT, half = 100f; int ga, gb, teamA, teamB = 1, diff = 1, per; bool over; Text tSc, tCl, tMid; Image pow; float midT; int[] goalsBy = new int[10]; int cupRound = -1; List<int> cup; int[] lig; int ligWeek = -1; float gkHold; Vector3 camP;
        static readonly string[] Dif = { "KOLAY", "NORMAL", "ZOR" };
        public override string[] OnlineModes { get { return new[] { "2 x 1,5 dakika", "2 x 3 dakika" }; } }

        public override void Title()
        {
            cupRound = ligWeek = -1; teamA = (int)Get("takim"); Pitch(); C.Tune("foot", 33, 120, false); C.Menu("HALI SAHA 27", "Takımın: " + Teams[teamA] + "    Zorluk: " + Dif[diff = (int)Get("zor", 1)] + "\nGalibiyet: " + (int)Get("gal") + "    Gol: " + (int)Get("gol"), C.Home, "HIZLI MAÇ", (Action)(() => { teamB = Other(); half = 100f; Begin(); }), "MAHALLE KUPASI", (Action)CupStart, "LİG", (Action)Lig, "ARKADAŞLARLA OYNA", (Action)C.OpenRoom, "TAKIM DEĞİŞTİR", (Action)(() => { Set("takim", (teamA + 1) % Teams.Length); Title(); C.Choose(4); }), "ZORLUK DEĞİŞTİR", (Action)(() => { Set("zor", (diff + 1) % 3); Title(); C.Choose(5); }), "KONSOL ANA EKRANI", (Action)C.Home);
            float a = 0f; C.PageTick(dt => { a += dt * 5f; C.Cam.transform.position = T.position + Quaternion.Euler(0, a, 0) * new Vector3(0, 13f, -36f); C.Cam.transform.rotation = Quaternion.LookRotation(T.position - C.Cam.transform.position + Vector3.up * 2f) * Quaternion.Euler(0, -14, 0); });
        }
        int Other() { int o = UnityEngine.Random.Range(0, Teams.Length); return o == teamA ? (o + 1) % Teams.Length : o; }
        void CupStart() { cup = new List<int> { teamA }; List<int> l = new List<int>(); for (int i = 0; i < Teams.Length; i++) if (i != teamA) l.Add(i); while (cup.Count < 8) { int k = UnityEngine.Random.Range(0, l.Count); cup.Add(l[k]); l.RemoveAt(k); } cupRound = 0; CupShow(); }
        void CupShow() { string s = new[] { "ÇEYREK FİNAL", "YARI FİNAL", "FİNAL" }[cupRound]; string m = ""; for (int i = 0; i + 1 < cup.Count; i += 2) m += Teams[cup[i]] + " - " + Teams[cup[i + 1]] + "\n"; C.Menu(s, "Rakibin " + Teams[cup[1]], Title, "MAÇA ÇIK", (Action)(() => { teamB = cup[1]; half = 90f; Begin(); }), "KUPAYI BIRAK", (Action)Title); C.Txt(C.PageRoot, m, 1150, 380, 700, 400, 38, Color.white, TextAnchor.UpperLeft); }
        void Lig() { ligWeek = (int)Get("ligh"); lig = new int[8]; for (int i = 0; i < 8; i++) lig[i] = (int)Get("ligp" + i); if (ligWeek >= 7) { LigEnd(); return; } int opp = LigTeam(ligWeek + 1); C.Menu("LİG · " + (ligWeek + 1) + ". HAFTA", "Rakip: " + Teams[opp], Title, "MAÇA ÇIK", (Action)(() => { teamB = opp; half = 90f; Begin(); }), "LİGİ SIFIRLA", (Action)(() => { Set("ligh", 0); for (int i = 0; i < 8; i++) Set("ligp" + i, 0); Lig(); }), "GERİ", (Action)Title); C.Txt(C.PageRoot, Table(), 1150, 340, 700, 500, 32, Color.white, TextAnchor.UpperLeft); }
        int LigTeam(int i) { return (teamA + i) % Teams.Length; }
        string Table() { List<int> o = new List<int>(); for (int i = 0; i < 8; i++) o.Add(i); o.Sort((a, c) => lig[c].CompareTo(lig[a])); string s = "PUAN DURUMU\n"; for (int i = 0; i < 8; i++) s += (i + 1) + ". " + (o[i] == 0 ? "<color=#FFD54A>" : "") + Teams[LigTeam(o[i])] + (o[i] == 0 ? "</color>" : "") + "    " + lig[o[i]] + "\n"; return s; }
        void LigEnd() { int rank = 1; for (int i = 1; i < 8; i++) if (lig[i] > lig[0]) rank++; string t = Table(); Set("ligh", 0); for (int i = 0; i < 8; i++) Set("ligp" + i, 0); C.Menu(rank == 1 ? "LİG ŞAMPİYONU!" : "LİGİ " + rank + ". BİTİRDİN", "", Title, "TAMAM", (Action)Title); C.Txt(C.PageRoot, t, 1150, 340, 700, 500, 32, Color.white, TextAnchor.UpperLeft); }
        public override void OnlineStart() { teamA = seed % Teams.Length; teamB = (teamA + 1 + seed / 100 % (Teams.Length - 1)) % Teams.Length; half = mode == "0" ? 90f : 180f; diff = 1; Begin(); }

        void Pitch()
        {
            Clear(); pl.Clear(); C.Look(new Color(0.42f, 0.48f, 0.68f), new Color(0.07f, 0.1f, 0.2f), 0.004f, 0.95f, new Color(0.95f, 0.97f, 1f), new Vector3(58, 30, 0)); for (int i = 0; i < 10; i++) WpB.Box(T, new Vector3(-HX + (i + 0.5f) * HX / 5f, -0.05f, 0), new Vector3(HX / 5f, 0.1f, HZ * 2), i % 2 == 0 ? new Color(0.16f, 0.48f, 0.2f) : new Color(0.19f, 0.54f, 0.23f)); WpB.Box(T, new Vector3(0, -0.2f, 0), new Vector3(160, 0.1f, 130), new Color(0.24f, 0.25f, 0.28f));
            Color w = new Color(0.95f, 0.95f, 0.95f); void L(float x, float z, float sx, float sz) { WpB.Box(T, new Vector3(x, 0.012f, z), new Vector3(sx, 0.02f, sz), w); } L(0, 0, 0.12f, HZ * 2); L(0, HZ - 0.06f, HX * 2, 0.12f); L(0, -HZ + 0.06f, HX * 2, 0.12f); L(HX - 0.06f, 0, 0.12f, HZ * 2); L(-HX + 0.06f, 0, 0.12f, HZ * 2); for (int s = -1; s <= 1; s += 2) { L(s * (HX - 6f), 0, 0.12f, 14f); L(s * (HX - 3f), 7f, 6f, 0.12f); L(s * (HX - 3f), -7f, 6f, 0.12f); } for (int i = 0; i < 40; i++) { float a = i / 40f * 6.283f; GameObject g = WpB.Box(T, new Vector3(Mathf.Cos(a) * 3.6f, 0.012f, Mathf.Sin(a) * 3.6f), new Vector3(0.12f, 0.02f, 0.6f), w, -a * 57.3f); }
            for (int s = -1; s <= 1; s += 2) { WpB.Cyl(T, new Vector3(s * HX, GH * 0.5f, GZ), 0.14f, GH, w); WpB.Cyl(T, new Vector3(s * HX, GH * 0.5f, -GZ), 0.14f, GH, w); WpB.Box(T, new Vector3(s * HX, GH, 0), new Vector3(0.14f, 0.14f, GZ * 2 + 0.14f), w); for (int i = 0; i <= 12; i++) WpB.Box(T, new Vector3(s * (HX + 1.4f), GH * 0.5f, -GZ + i * 0.5f), new Vector3(0.02f, GH, 0.02f), w * 0.8f); for (int i = 0; i <= 5; i++) WpB.Box(T, new Vector3(s * (HX + 1.4f), i * 0.48f, 0), new Vector3(0.02f, 0.02f, GZ * 2), w * 0.8f); for (int i = 0; i < 4; i++) for (int z = -1; z <= 1; z += 2) WpB.Box(T, new Vector3(s * (HX + 0.35f * i + 0.2f), GH * 0.5f, z * GZ), new Vector3(0.02f, GH, 0.02f), w * 0.8f); }
            Material net = MaterialLibrary.Glass("wpnet", new Color(0.7f, 0.8f, 0.85f, 0.12f), 0.1f); for (int s = -1; s <= 1; s += 2) { if (s > 0) WpB.Prim(T, PrimitiveType.Cube, new Vector3(0, 2.5f, s * (HZ + 0.6f)), new Vector3(HX * 2 + 4, 5f, 0.04f), net); WpB.Prim(T, PrimitiveType.Cube, new Vector3(s * (HX + 2f), 2.5f, 0), new Vector3(0.04f, 5f, HZ * 2 + 1), net); for (int i = -6; i <= 6; i++) WpB.Cyl(T, new Vector3(i * 4.7f, s > 0 ? 2.5f : 0.6f, s * (HZ + 0.6f)), 0.12f, s > 0 ? 5f : 1.2f, new Color(0.3f, 0.5f, 0.35f)); if (s > 0) for (int i = 0; i < 4; i++) { Vector3 q = new Vector3((i - 1.5f) * 17f, 0, s * (HZ + 1.6f)); WpB.Cyl(T, q + Vector3.up * 5f, 0.25f, 10f, new Color(0.5f, 0.52f, 0.55f)); WpB.Glow(T, PrimitiveType.Cube, q + new Vector3(0, 10f, -s * 0.4f), new Vector3(2.4f, 0.8f, 0.3f), new Color(1f, 1f, 0.9f)); } }
            // the stands and the neighbourhood behind
            System.Random r = new System.Random(4); for (int row = 0; row < 5; row++) { WpB.Box(T, new Vector3(0, 0.5f + row * 0.7f, HZ + 4f + row * 1.3f), new Vector3(46, 1f, 1.3f), new Color(0.4f, 0.42f, 0.46f)); for (int i = 0; i < 44; i++) if (r.NextDouble() < 0.7) { Color c = Color.HSVToRGB((float)r.NextDouble(), 0.6f, 0.85f); Vector3 q = new Vector3(-22f + i, 1.45f + row * 0.7f, HZ + 4f + row * 1.3f); WpB.Box(T, q, new Vector3(0.5f, 0.8f, 0.4f), c); WpB.Box(T, q + Vector3.up * 0.6f, Vector3.one * 0.36f, new Color(0.8f, 0.6f, 0.46f)); } }
            for (int i = 0; i < 26; i++) { float a = i / 26f * 6.283f, h = 12 + (float)r.NextDouble() * 22f; Vector3 q = new Vector3(Mathf.Cos(a) * 72f, h * 0.5f, Mathf.Sin(a) * 58f); WpB.Box(T, q, new Vector3(13, h, 13), Color.Lerp(new Color(0.55f, 0.45f, 0.4f), new Color(0.35f, 0.4f, 0.5f), (float)r.NextDouble()), -a * 57.3f); for (int j = 0; j < 7; j++) WpB.Glow(T, PrimitiveType.Cube, q + Quaternion.Euler(0, -a * 57.3f, 0) * new Vector3(-6.55f, (float)r.NextDouble() * h * 0.8f - h * 0.4f, (float)r.NextDouble() * 10f - 5f), new Vector3(0.1f, 1.2f, 1f), new Color(1f, 0.8f, 0.45f)); }
            List<GameObject> st = new List<GameObject>(); foreach (MeshRenderer m in T.GetComponentsInChildren<MeshRenderer>()) st.Add(m.gameObject); try { StaticBatchingUtility.Combine(st.ToArray(), T.gameObject); } catch { }
            ball = WpB.Ball(T, Vector3.up * 0.2f, 0.42f, Color.white).transform; for (int i = 0; i < 8; i++) { Vector3 d = new Vector3(i % 2 * 2 - 1, i / 2 % 2 * 2 - 1, i / 4 * 2 - 1).normalized; WpB.Ball(ball, d * 0.36f, 0.34f, new Color(0.08f, 0.08f, 0.1f)); }
        }
        void Begin()
        {
            Pitch(); C.Play(); ga = gb = 0; per = 0; clock = half; over = false; own = null; goalsBy = new int[10]; for (int i = 0; i < 10; i++) ins[i] = new In(); System.Random r = new System.Random(teamA * 31 + teamB); if (Kit[teamA].Equals(Kit[teamB])) teamB = (teamB + 1) % Teams.Length;
            Vector2[] f = { new Vector2(-25.5f, 0), new Vector2(-15, -6), new Vector2(-15, 6), new Vector2(-4, -5), new Vector2(-3, 6) }; for (int t = 0; t < 2; t++) for (int i = 0; i < 5; i++) { CharacterStyle s = CharacterBuilder.RandomStyle(r); s.female = false; s.jacket = false; s.backpack = false; s.hatOn = false; s.sunglasses = false; s.shorts = true; s.stripe = i == 0 ? false : t == 1; s.stripeColor = Color.white; s.shirt = i == 0 ? (t == 0 ? new Color(0.1f, 0.9f, 0.5f) : new Color(1f, 0.5f, 0.1f)) : Kit[t == 0 ? teamA : teamB]; s.pants = t == 0 ? new Color(0.1f, 0.1f, 0.12f) : new Color(0.92f, 0.92f, 0.92f); if (!online && t == 0 && i == 4) { PlayerController pc = GameManager.I != null ? GameManager.I.Player : null; if (pc != null && pc.Avatar != null && pc.Avatar.style != null) { s.skin = pc.Avatar.style.skin; s.hair = pc.Avatar.style.hair; s.hairStyle = pc.Avatar.style.hairStyle; s.female = pc.Avatar.style.female; } }
                    Pl p = new Pl { team = t, num = i, gk = i == 0, home = new Vector2(f[i].x * (t == 0 ? 1 : -1), f[i].y) }; p.r = WpB.Man(T, s, Vector3.zero); GameObject g = WpB.Prim(T, PrimitiveType.Cylinder, Vector3.zero, new Vector3(1.1f, 0.01f, 1.1f), MaterialLibrary.Neon(new Color(1f, 0.8f, 0.1f), "wpring")); p.ring = g.transform; p.tag = C.Txt(C.Hud, "", 0, 0, 240, 30, 20, Color.white, TextAnchor.MiddleCenter); pl.Add(p); }
            int n = Humans; for (int h = 0; h < n; h++) { int t = h % 2, k = 4 - h / 2; pl[t * 5 + Mathf.Max(1, k)].ctl = h; }
            C.Pan(C.Hud, 660, 30, 600, 74, new Color(0.03f, 0.04f, 0.08f, 0.85f), 1.2f); C.Pan(C.Hud, 672, 42, 14, 50, Kit[teamA], 0f); C.Pan(C.Hud, 1234, 42, 14, 50, Kit[teamB], 0f); C.Txt(C.Hud, Teams[teamA], 696, 30, 190, 74, 25, Color.white); C.Txt(C.Hud, Teams[teamB], 1034, 30, 190, 74, 25, Color.white, TextAnchor.MiddleRight); tSc = C.Txt(C.Hud, "0 - 0", 860, 30, 200, 74, 46, Color.white, TextAnchor.MiddleCenter); tCl = C.Txt(C.Hud, "", 860, 104, 200, 40, 25, Color.white, TextAnchor.MiddleCenter); tMid = C.Txt(C.Hud, "", 0, 330, 1920, 180, 130, Color.white, TextAnchor.MiddleCenter); C.Pan(C.Hud, 810, 1010, 300, 16, new Color(0, 0, 0, 0.5f), 3f); pow = C.Pan(C.Hud, 810, 1010, 12, 16, new Color(1f, 0.75f, 0.2f), 3f); C.Cam.transform.position = T.position + new Vector3(0, 16, -27);
            Kickoff(0); Mid("BAŞLA!"); C.Snd("whistle");
        }
        void Mid(string s) { tMid.text = s; midT = 2f; }
        void Kickoff(int t) { b = nb = Vector3.up * 0.21f; bv = Vector3.zero; own = null; ko = 1.2f; foreach (Pl p in pl) { Vector2 h = p.home; p.p = p.np = new Vector3(h.x, 0, h.y); if (p.team == t && p.num == 4) p.p = p.np = new Vector3(t == 0 ? -0.8f : 0.8f, 0, 0.3f); p.v = Vector3.zero; p.yaw = p.team == 0 ? 90 : -90; p.dive = p.wait = 0f; } }
        static float F(int t) { return t == 0 ? 1f : -1f; }

        Vector3 Want(Pl p, out bool run)
        {
            run = false; float s = F(p.team); Vector3 goal = new Vector3(s * HX, 0, 0), mine = new Vector3(-s * HX, 0, 0); if (p.gk) { if (own == p) { return p.p; } Vector3 d = b - mine; float out1 = Mathf.Clamp(d.magnitude * 0.13f, 0.7f, 3.2f); Vector3 g = mine + d.normalized * out1; g.z = Mathf.Clamp(g.z, -2.6f, 2.6f); bool mineBall = own == null && (b - mine).magnitude < 6f && Near(p.team) == p; if (mineBall) { run = true; return b; } return g; }
            if (own == null) { if (Near(p.team) == p) { run = true; return b + bv * 0.25f; } }
            else if (own.team != p.team) { if (Near(p.team) == p) { run = true; Vector3 q = b + (mine - b).normalized * 0.4f; return q; } }
            float push = Mathf.Clamp(b.x * s, -20f, 20f); bool att = own != null && own.team == p.team; Vector3 h = new Vector3((p.home.x * s + push * 0.75f + (att ? 8f : -1f)) * s, 0, p.home.y + b.z * 0.3f); h.x = Mathf.Clamp(h.x, -HX + 3f, HX - 2.5f); if (att) h += new Vector3(0, 0, Mathf.Sin(Time.unscaledTime * 0.7f + p.num * 2f) * 3f); else { Pl m = Mark(p); if (m != null && b.x * s < 4f) h = Vector3.Lerp(h, m.p + (mine - m.p).normalized * 1.4f, 0.6f); } h.z = Mathf.Clamp(h.z, -HZ + 1.5f, HZ - 1.5f); run = (h - p.p).magnitude > 6f; return h;
        }
        Pl Mark(Pl p) { Pl r = null; float bd = 12f; foreach (Pl o in pl) if (o.team != p.team && !o.gk) { float d = (o.p - new Vector3(p.home.x, 0, p.home.y)).magnitude; if (d < bd) { bd = d; r = o; } } return r; }
        Pl Near(int t) { Pl r = null; float bd = 1e9f; Vector3 q = b + bv * 0.3f; foreach (Pl o in pl) { if (o.team != t || o.wait > 0f) continue; if (o.gk && (b - new Vector3(-F(t) * HX, 0, 0)).magnitude > 6f) continue; float d = (o.p - q).sqrMagnitude - (o.ctl >= 0 ? 2f : 0f); if (d < bd) { bd = d; r = o; } } return r; }
        Pl Mate(Pl p, Vector3 dir, out float score) { Pl r = null; score = -1e9f; foreach (Pl o in pl) { if (o == p || o.team != p.team || o.gk && dir.sqrMagnitude < 0.1f) continue; Vector3 d = o.p - p.p; float m = d.magnitude; if (m < 2.5f) continue; float s = dir.sqrMagnitude > 0.1f ? Vector3.Dot(d / m, dir) * 14f - m * 0.25f : d.x * F(p.team) * 0.5f - m * 0.15f; foreach (Pl e in pl) if (e.team != p.team) { float u = Mathf.Clamp01(Vector3.Dot(e.p - p.p, d) / (m * m)); if ((p.p + d * u - e.p).magnitude < 1.6f) s -= 6f; if ((e.p - o.p).magnitude < 2.2f) s -= 2f; } if (s > score) { score = s; r = o; } } return r; }
        void Kick(Pl p, Vector3 vel) { own = null; b = p.p + Quaternion.Euler(0, p.yaw, 0) * Vector3.forward * 0.6f; b.y = 0.22f; bv = vel; kickT = 0.28f; lastTeam = p.team; last = p; p.wait = 0.35f; if (p.r.Cube != null) p.r.Cube.Play("jump_start", 2.4f); Snd(0); } Pl last;
        void Snd(int k) { C.Snd(k == 0 ? "kick" : k == 1 ? "whistle" : k == 2 ? "crowd" : "hit"); if (online && me == 0) Send(w => { w.Write((byte)3); w.Write((byte)k); }); }
        void Pass(Pl p, Vector3 dir) { float sc; Pl m = Mate(p, dir, out sc); Vector3 to = m != null ? m.p + m.v * 0.45f : p.p + (dir.sqrMagnitude > 0.1f ? dir : Quaternion.Euler(0, p.yaw, 0) * Vector3.forward) * 9f; Vector3 d = to - p.p; d.y = 0; float m2 = Mathf.Max(3f, d.magnitude); p.yaw = Mathf.Atan2(d.x, d.z) * 57.3f; Kick(p, d / m2 * (7f + m2 * 0.85f) + Vector3.up * (m2 > 15f ? 4.5f : 0.4f)); if (m != null && p.ctl >= 0 && m.ctl < 0 && !m.gk) { m.ctl = p.ctl; p.ctl = -1; } }
        void Shoot(Pl p, float pw, float aim, float err) { Vector3 g = new Vector3(F(p.team) * HX, 0, Mathf.Clamp(aim * (GZ - 0.5f), -GZ, GZ) + UnityEngine.Random.Range(-err, err)); Vector3 d = g - p.p; d.y = 0; float m = d.magnitude, sp = Mathf.Lerp(15f, 29f, pw), t = m / sp, hh = Mathf.Lerp(0.3f, 2.1f, pw) + UnityEngine.Random.Range(-0.2f, err * 0.5f); p.yaw = Mathf.Atan2(d.x, d.z) * 57.3f; Kick(p, d / m * sp + Vector3.up * Mathf.Min(9f, (hh + 0.5f * 13f * t * t) / Mathf.Max(0.15f, t))); }

        void Think(Pl p, float dt, out Vector3 mv, out bool run)
        {
            float s = F(p.team); float dk = online ? 1f : p.team == 1 ? diff : 1; if (own == p)
            {
                Vector3 goal = new Vector3(s * HX, 0, 0), to = goal - p.p; float press = 99f; Pl near = null; foreach (Pl o in pl) if (o.team != p.team) { float d = (o.p - p.p).magnitude; if (d < press) { press = d; near = o; } } run = press > 2.6f; mv = to.normalized; if (p.gk) { gkHold += dt; mv = Vector3.zero; if (gkHold > 1f) { gkHold = 0f; Pass(p, Vector3.zero); } return; }
                if (near != null && press < 3.2f) { Vector3 a = (p.p - near.p).normalized; mv = (mv + a * (3.2f - press) * 0.5f + new Vector3(0, 0, p.p.z > 0 ? -0.3f : 0.3f)).normalized; } p.stam -= 0f; float th = dt * (0.8f + dk * 0.5f); if (to.magnitude < 13f + dk * 1.5f && UnityEngine.Random.value < th * (to.magnitude < 8f ? 5f : 1.4f)) { Shoot(p, UnityEngine.Random.Range(0.35f, 0.9f), UnityEngine.Random.Range(-1f, 1f), 1.6f - dk * 0.45f); return; } float sc; Pl m = Mate(p, Vector3.zero, out sc); if (m != null && (press < 1.8f && UnityEngine.Random.value < th * 3.2f || sc > 4f && UnityEngine.Random.value < th * 0.9f)) Pass(p, (m.p - p.p).normalized); return;
            }
            Vector3 w = Want(p, out run) - p.p; w.y = 0; mv = w.magnitude > 0.35f ? Vector3.ClampMagnitude(w, 1f) : Vector3.zero; if (own != null && own.team != p.team && (own.p - p.p).magnitude < 1.35f && !p.gk && p.wait <= 0f && UnityEngine.Random.value < dt * (0.7f + dk * 0.8f)) Tackle(p);
        }
        void Tackle(Pl p)
        {
            if (p.wait > 0f) return; p.wait = 0.55f; if (p.r.Cube != null) p.r.Cube.Play("push", 1.8f); if (own == null || own.team == p.team || stealT > 0f || own.gk) return; float d = (own.p - p.p).magnitude; if (d > 1.9f) return; if (UnityEngine.Random.value < (p.ctl >= 0 ? 0.72f : 0.5f)) { own.wait = 0.7f; Pl was = own; own = p; lastTeam = p.team; stealT = 0.6f; Snd(3); Swap(p); was.r.Cube?.Play("hit_react", 1.4f); }
        }
        /// <summary>The human of a team always steers the one with the ball.</summary>
        void Swap(Pl p) { if (p.ctl >= 0 || p.gk) return; Pl c = null; float bd = -1f; foreach (Pl o in pl) if (o.team == p.team && o.ctl >= 0) { float d = (o.p - p.p).magnitude; if (d > bd) { bd = d; c = o; } } if (c != null) { p.ctl = c.ctl; c.ctl = -1; } }

        void Sim(float dt)
        {
            kickT -= dt; stealT -= dt; if (ko > 0f) ko -= dt; else if (!over && cel <= 0f) clock -= dt;
            if (cel > 0f) { cel -= dt; if (cel <= 0f) Kickoff(1 - lastTeam); }
            foreach (Pl p in pl)
            {
                p.wait -= dt; p.dive -= dt; Vector3 mv = Vector3.zero; bool run = false; if (ko <= 0f && !over && cel <= 0f)
                {
                    if (p.ctl >= 0 && !WeeKPlay.Auto) { In i = ins[p.ctl]; mv = new Vector3(i.mv.x, 0, i.mv.y); run = i.run && p.stam > 0.05f; if (own == p) { if (i.pass) Pass(p, mv); else if (i.shot) Shoot(p, i.power, mv.z, 0.35f + i.power * 0.8f); } else { if (i.tackle || i.shot) Tackle(p); if (i.pass || i.sw) { Pl n = null; float bd = 1e9f; foreach (Pl o in pl) if (o.team == p.team && o.ctl < 0 && !o.gk) { float d = (o.p - b).sqrMagnitude; if (d < bd) { bd = d; n = o; } } if (n != null) { n.ctl = p.ctl; p.ctl = -1; } } } i.pass = i.shot = i.tackle = i.sw = false; }
                    else Think(p, dt, out mv, out run);
                }
                float dk = !online && p.team == 1 ? 0.92f + diff * 0.06f : 1f; float sp = (run ? 7.6f : 5.4f) * dk * (own == p ? 0.9f : 1f) * (p.wait > 0f ? 0.35f : 1f); if (run && mv.sqrMagnitude > 0.2f && p.ctl >= 0) p.stam = Mathf.Max(0f, p.stam - dt * 0.16f); else p.stam = Mathf.Min(1f, p.stam + dt * 0.12f); p.v = Vector3.MoveTowards(p.v, mv * sp, dt * 30f); if (p.dive > 0f) p.v = Vector3.Lerp(p.v, Vector3.zero, dt); p.p += p.v * dt; p.p.x = Mathf.Clamp(p.p.x, -HX + 0.3f, HX - 0.3f); p.p.z = Mathf.Clamp(p.p.z, -HZ + 0.3f, HZ - 0.3f); if (p.v.sqrMagnitude > 0.6f) p.yaw = Mathf.MoveTowardsAngle(p.yaw, Mathf.Atan2(p.v.x, p.v.z) * 57.3f, dt * 760f); else if (own != p) { Vector3 f = b - p.p; p.yaw = Mathf.MoveTowardsAngle(p.yaw, Mathf.Atan2(f.x, f.z) * 57.3f, dt * 400f); }
            }
            for (int i = 0; i < pl.Count; i++) for (int j = i + 1; j < pl.Count; j++) { Vector3 d = pl[j].p - pl[i].p; float m = d.magnitude; if (m < 0.75f && m > 0.01f) { d *= (0.75f - m) * 0.5f / m; pl[i].p -= d; pl[j].p += d; } }
            if (cel > 0f) { b += bv * dt; bv *= 1f - dt * 3f; bv.y -= 13f * dt; if (b.y < 0.21f) { b.y = 0.21f; bv.y = -bv.y * 0.4f; } b.x = Mathf.Clamp(b.x, -HX - 1.1f, HX + 1.1f); return; }
            if (own != null) { Vector3 f = Quaternion.Euler(0, own.yaw, 0) * Vector3.forward; Vector3 t = own.p + f * (0.55f + own.v.magnitude * 0.035f); t.y = own.gk ? 1.1f : 0.21f; b = Vector3.Lerp(b, t, 1f - Mathf.Exp(-22f * dt)); bv = own.v; }
            else
            {
                bv.y -= 13f * dt; b += bv * dt; if (b.y < 0.21f) { b.y = 0.21f; bv.y = Mathf.Abs(bv.y) > 1f ? -bv.y * 0.55f : 0f; bv.x *= 1f - dt * 1.3f; bv.z *= 1f - dt * 1.3f; } Vector3 h = new Vector3(bv.x, 0, bv.z); h = Vector3.MoveTowards(h, Vector3.zero, dt * 1.5f); bv.x = h.x; bv.z = h.z; if (Mathf.Abs(b.z) > HZ + 0.3f) { b.z = Mathf.Sign(b.z) * (HZ + 0.3f); bv.z *= -0.6f; }
                if (Mathf.Abs(b.x) > HX) { if (Mathf.Abs(b.z) < GZ && b.y < GH) { Goal(b.x > 0 ? 0 : 1); return; } if (Mathf.Abs(b.x) > HX + 0.1f) { if (Mathf.Abs(b.z) < GZ + 0.3f && b.y < GH + 0.3f) Snd(3); b.x = Mathf.Sign(b.x) * HX; bv.x *= -0.55f; } }
                if (kickT <= 0f || bv.magnitude > 12f) foreach (Pl p in pl)
                {
                    if (p.wait > 0f && !p.gk || p == last && kickT > 0f) continue; Vector3 d = b - p.p; float y = d.y; d.y = 0; float m = d.magnitude; if (p.gk && p.dive <= 0f && p.team != lastTeam) { bool atGoal = bv.x * -F(p.team) > 9f; if (atGoal && m < 3.1f && m > 0.9f && y < GH) { p.dive = 0.9f; float q = 0.62f + (online ? 0f : p.team == 1 ? diff * 0.08f - 0.06f : 0f) - Mathf.Clamp01((bv.magnitude - 18f) / 22f) * 0.3f - m * 0.06f; if (UnityEngine.Random.value < q) { p.p += d * 0.8f; if (UnityEngine.Random.value < 0.55f) { own = p; gkHold = 0f; Snd(0); } else { bv = new Vector3(-bv.x * 0.35f, 3f, (d.z >= 0 ? 1 : -1) * 7f); kickT = 0.2f; Snd(0); } lastTeam = p.team; if (p.r.Cube != null) p.r.Cube.Play("hands_up", 2f); return; } } }
                    if (kickT <= 0f && m < (p.gk ? 1.1f : 0.85f) && y < (p.gk ? 2.2f : 1.2f)) { if (bv.magnitude > 17f && !p.gk && p.team != lastTeam) { bv = Vector3.Reflect(bv, d.normalized) * 0.3f; kickT = 0.2f; lastTeam = p.team; break; } own = p; lastTeam = p.team; gkHold = 0f; Swap(p); break; }
                }
            }
            if (clock <= 0f && !over && ko <= 0f) { if (per == 0) { per = 1; clock = half; Kickoff(1); Say("İKİNCİ YARI"); Snd(1); } else { over = true; cel = 0f; Snd(1); Say("MAÇ BİTTİ"); ko = 2.6f; } }
        }
        void Say(string s) { Mid(s); if (online && me == 0) Send(w => { w.Write((byte)2); w.Write(s); }, true); }
        void Goal(int t) { if (t == 0) ga++; else gb++; if (last != null && last.team == t && last.ctl >= 0) goalsBy[last.ctl]++; lastTeam = t; cel = 3.2f; own = null; Say("GOOOL!"); Snd(2); foreach (Pl p in pl) if (p.team == t && p.r.Cube != null) p.r.Cube.Play(p == last ? "hands_up" : "wave"); }

        public override void Tick(float dt)
        {
            if (pl.Count == 0) return; if (midT > 0f) { midT -= dt; if (midT <= 0f) tMid.text = ""; } In mi = ins[me]; mi.mv = P.move; mi.run = P.run; if (P.fire || P.x && Mine() == own) mi.charge = Mathf.Min(1f, mi.charge + dt * 1.15f); bool rel = !P.fire && !(P.x && Mine() == own) && mi.charge > 0f; bool ps = P.aDown, sh = rel, tk = P.xDown && Mine() != own, sw = P.yDown; float pw = mi.charge; if (rel) mi.charge = 0f;
            if (Host) { mi.pass |= ps; if (sh) { mi.shot = true; mi.power = pw; } mi.tackle |= tk; mi.sw |= sw; Sim(dt); }
            else { if (ps || sh || tk || sw) { byte bt = (byte)((ps ? 1 : 0) | (sh ? 2 : 0) | (tk ? 4 : 0) | (sw ? 8 : 0)); Send(w => { w.Write((byte)1); w.Write(P.move.x); w.Write(P.move.y); w.Write(P.run); w.Write(bt); w.Write(pw); }, true, 0); } foreach (Pl p in pl) { p.np += p.v * dt; p.p = Vector3.Lerp(p.p, p.np, 1f - Mathf.Exp(-14f * dt)); } nb += bv * dt; b = Vector3.Lerp(b, nb, 1f - Mathf.Exp(-18f * dt)); clock = Mathf.Max(0f, clock - (ko <= 0f ? dt : 0f)); }
            sendT -= dt; if (online && sendT <= 0f) { sendT = 0.05f; if (Host) Send(w => { w.Write((byte)0); w.Write(b.x); w.Write(b.y); w.Write(b.z); w.Write(bv.x); w.Write(bv.y); w.Write(bv.z); w.Write((byte)ga); w.Write((byte)gb); w.Write(clock); w.Write((byte)per); w.Write(over); w.Write((sbyte)(own != null ? pl.IndexOf(own) : -1)); foreach (Pl p in pl) { w.Write((short)(p.p.x * 100)); w.Write((short)(p.p.z * 100)); w.Write((short)(p.v.x * 100)); w.Write((short)(p.v.z * 100)); w.Write((short)p.yaw); w.Write((sbyte)p.ctl); } }); else Send(w => { w.Write((byte)1); w.Write(P.move.x); w.Write(P.move.y); w.Write(P.run); w.Write((byte)0); w.Write(0f); }, false, 0); }
            foreach (Pl p in pl)
            {
                p.r.transform.localPosition = p.p + (p.dive > 0.3f && p.gk ? Vector3.up * 0.25f : Vector3.zero); p.r.transform.localRotation = Quaternion.Slerp(p.r.transform.localRotation, Quaternion.Euler(0, p.yaw, p.dive > 0.2f && p.gk ? (b.z > p.p.z ? -55f : 55f) : 0f), 1f - Mathf.Exp(-16f * dt)); p.r.anim.SetMove(p.v.magnitude, true); bool m = p.ctl >= 0; if (p.ring.gameObject.activeSelf != m) p.ring.gameObject.SetActive(m); if (m) { p.ring.localPosition = p.p + Vector3.up * 0.03f; p.ring.localScale = new Vector3(1.1f, 0.01f, 1.1f) * (p.ctl == me ? 1f : 0.75f); p.tag.text = online ? names[p.ctl] : "▼"; p.tag.color = p.ctl == me ? new Color(1f, 0.85f, 0.2f) : new Color(0.6f, 0.9f, 1f); C.Over(p.tag, T.position + p.p + Vector3.up * 2.25f); } else p.tag.enabled = false;
            }
            ball.localPosition = b; Vector3 ax = new Vector3(bv.z, 0, -bv.x); if (ax.sqrMagnitude > 0.1f) ball.Rotate(ax.normalized, bv.magnitude * dt * 270f, Space.World); tSc.text = ga + " - " + gb; tCl.text = (per == 0 ? "1. yarı  " : "2. yarı  ") + (int)clock / 60 + ":" + ((int)clock % 60).ToString("00"); pow.rectTransform.sizeDelta = new Vector2(12 + 288 * mi.charge, 16); camP = Vector3.Lerp(camP, new Vector3(Mathf.Clamp(b.x * 0.82f, -17f, 17f), 0, b.z * 0.25f), 1f - Mathf.Exp(-3.2f * dt)); Vector3 cp = T.position + camP + new Vector3(0, cel > 0f ? 9f : 14.5f, cel > 0f ? -15f : -22f); C.Cam.transform.position = Vector3.Lerp(C.Cam.transform.position, cp, 1f - Mathf.Exp(-4f * dt)); C.Cam.transform.rotation = Quaternion.Slerp(C.Cam.transform.rotation, Quaternion.LookRotation(T.position + camP + Vector3.up * 0.5f + Vector3.forward * 1.5f - C.Cam.transform.position), 1f - Mathf.Exp(-6f * dt)); C.Cam.fieldOfView = 46f;
            if (over) { if (!Host) ko -= dt; if (ko <= 0f) End(); }
        }
        Pl Mine() { foreach (Pl p in pl) if (p.ctl == me) return p; return null; }
        void End()
        {
            int mt = me % 2; int my = mt == 0 ? ga : gb, op = mt == 0 ? gb : ga; pl.Clear(); string t = my > op ? "KAZANDIN!" : my < op ? "KAYBETTİN" : "BERABERE", s = Teams[teamA] + "  " + ga + " - " + gb + "  " + Teams[teamB]; Set("gol", Get("gol") + my); if (my > op) { Set("gal", Get("gal") + 1); C.Trophy("saha1", "İlk galibiyet"); } if (my >= 5) C.Trophy("sahaH", "Bir maçta 5 gol"); if (online) { C.Result(t, s, null); return; }
            if (cupRound >= 0) { bool win = my > op || my == op && UnityEngine.Random.value < 0.5f; if (my == op) s += win ? "   (penaltılarla kazandın)" : "   (penaltılarla elendin)"; if (!win) { cupRound = -1; C.Result("ELENDİN", s, CupStart, "YENİ KUPA"); return; } List<int> n = new List<int>(); n.Add(teamA); for (int i = 2; i + 1 < cup.Count; i += 2) n.Add(cup[i + UnityEngine.Random.Range(0, 2)]); cup = n; cupRound++; if (cup.Count == 1) { cupRound = -1; Set("kup", Get("kup") + 1); C.Trophy("sahaK", "Halı saha kupası"); C.Snd("crowd"); C.Result("KUPA SENİN!", s, CupStart, "YENİ KUPA"); } else C.Result("TUR ATLADIN", s, CupShow, "SONRAKİ TUR"); return; }
            if (ligWeek >= 0) { lig[0] += my > op ? 3 : my == op ? 1 : 0; lig[ligWeek + 1] += my < op ? 3 : my == op ? 1 : 0; for (int i = 1; i < 8; i++) if (i != ligWeek + 1) lig[i] += new[] { 0, 1, 3 }[UnityEngine.Random.Range(0, 3)]; for (int i = 0; i < 8; i++) Set("ligp" + i, lig[i]); Set("ligh", ligWeek + 1); C.Result(t, s, Lig, "LİGE DEVAM"); return; } C.Result(t, s, Begin);
        }
        public override void Net(int from, System.IO.BinaryReader r)
        {
            int k = r.ReadByte(); if (k == 1 && me == 0) { In i = ins[from]; if (i == null) return; i.mv = new Vector2(r.ReadSingle(), r.ReadSingle()); i.run = r.ReadBoolean(); int bt = r.ReadByte(); float pw = r.ReadSingle(); i.pass |= (bt & 1) != 0; if ((bt & 2) != 0) { i.shot = true; i.power = pw; } i.tackle |= (bt & 4) != 0; i.sw |= (bt & 8) != 0; }
            else if (from != 0 || pl.Count == 0) return; else if (k == 2) Mid(r.ReadString()); else if (k == 3) { int s = r.ReadByte(); C.Snd(s == 0 ? "kick" : s == 1 ? "whistle" : s == 2 ? "crowd" : "hit"); if (s == 2) cel = 3.2f; }
            else if (k == 0) { nb = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); bv = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); int a = r.ReadByte(), c = r.ReadByte(); if (a + c == ga + gb) cel = 0f; ga = a; gb = c; clock = r.ReadSingle(); per = r.ReadByte(); bool ov = r.ReadBoolean(); if (ov && !over) ko = 2.6f; over = ov; int o = r.ReadSByte(); own = o >= 0 ? pl[o] : null; foreach (Pl p in pl) { p.np = new Vector3(r.ReadInt16() / 100f, 0, r.ReadInt16() / 100f); p.v = new Vector3(r.ReadInt16() / 100f, 0, r.ReadInt16() / 100f); p.yaw = r.ReadInt16(); p.ctl = r.ReadSByte(); } }
        }
        public override void Left(int who) { foreach (Pl p in pl) if (p.ctl == who) p.ctl = -1; }
        public override void Qa(string s) { teamB = Other(); Begin(); }
    }

    // ---------------------------------------------------------------------------------- YUMRUK KRALI
    public class WpFight : WpGame
    {
        class Who { public string name; public CharacterStyle st; public float pow, spd, hp; public int sp; public Color c; }
        class Fi { public Who w; public CharacterRig r; public float x, y, vx, vy, hp, show, meter, t, stun, down, comboT, inv, nx; public int face = 1, atk = -1, combo, wins, anim, cnt, seen, hits; public bool hit, block, ai; }
        class In { public float mx; public bool block, jump, p, k, h, s; }
        class Shot { public Transform t; public int by; public float x, y, v, life; }
        struct At { public string clip; public float rate, a, b, end, dmg, reach, kb; public int kind; public At(string c, float r, float a0, float b0, float e, float d, float re, float k, int kd) { clip = c; rate = r; a = a0; b = b0; end = e; dmg = d; reach = re; kb = k; kind = kd; } }
        // kind: 0 normal, 1 launches, 2 knocks down
        static readonly At[] Ats = { new At("punch_jab", 1.7f, 0.08f, 0.16f, 0.27f, 5f, 1.35f, 2f, 0), new At("punch_cross", 1.7f, 0.09f, 0.18f, 0.3f, 6f, 1.45f, 2.4f, 0), new At("punch_hook", 1.6f, 0.11f, 0.2f, 0.36f, 7f, 1.45f, 3f, 0), new At("uppercut", 1.5f, 0.12f, 0.24f, 0.46f, 10f, 1.4f, 4f, 1), new At("kick_front", 1.5f, 0.16f, 0.28f, 0.48f, 9f, 1.75f, 5f, 0), new At("roundhouse", 1.45f, 0.28f, 0.42f, 0.74f, 16f, 1.8f, 7f, 2), new At("knee_strike", 1.5f, 0.12f, 0.24f, 0.4f, 9f, 1.2f, 4f, 0), new At("push", 1.2f, 0.2f, 0.3f, 0.6f, 0f, 0f, 0f, 0), new At("shove_back", 1.3f, 0.06f, 0.5f, 0.75f, 20f, 1.6f, 9f, 2), new At("uppercut", 0.9f, 0.1f, 0.45f, 0.9f, 22f, 1.7f, 6f, 1), new At("angry_shout", 1.6f, 0.4f, 0.55f, 0.95f, 24f, 3.4f, 8f, 2) };
        static readonly string[] Clips = { "punch_jab", "punch_cross", "punch_hook", "uppercut", "kick_front", "roundhouse", "knee_strike", "push", "shove_back", "uppercut", "angry_shout", "hit_head", "hit_gut", "stagger_back", "getup_back", "victory", "taunt", "land" };
        List<Who> who; readonly Fi[] f = { new Fi(), new Fi() }; readonly In[] ins = { new In(), new In() }; readonly List<Shot> shots = new List<Shot>(); int mine, foe, step = -1, round, phase, arena; float timer, pt, hitStop, shake, sendT, aiT; Text tTime, tMid, tCombo; float midT; Image[] bars = new Image[2], lag = new Image[2], mets = new Image[2]; Text[] winT = new Text[2]; bool busy; int[] pick = new int[2]; float aiMx; string say = "";
        public override string[] OnlineModes { get { return new[] { "3 raunt" }; } }

        void Roster()
        {
            if (who != null) return; who = new List<Who>(); void A(string n, Color c, Color pants, Color skin, Color hair, int hs, bool fem, float p, float s, float h, int sp, Action<CharacterStyle> x = null) { CharacterStyle t = new CharacterStyle { shirt = c, pants = pants, skin = skin, hair = hair, hairStyle = hs, female = fem, brows = 2 }; if (x != null) x(t); who.Add(new Who { name = n, st = t, pow = p, spd = s, hp = h, sp = sp, c = c }); } Color k = new Color(0.1f, 0.1f, 0.12f), sk = new Color(0.8f, 0.6f, 0.46f), sd = new Color(0.55f, 0.38f, 0.28f);
            A("DEMİR", new Color(0.85f, 0.2f, 0.2f), k, sk, k, 2, false, 1.05f, 1f, 105, 0, t => t.beard = true); A("ECE", new Color(0.2f, 0.7f, 0.8f), k, sk, new Color(0.45f, 0.2f, 0.1f), 1, true, 0.9f, 1.2f, 92, 2); A("BORA", new Color(0.95f, 0.65f, 0.1f), new Color(0.3f, 0.2f, 0.1f), sd, k, 3, false, 1.2f, 0.85f, 120, 3, t => t.height = 1.08f); A("LARA", new Color(0.6f, 0.25f, 0.8f), new Color(0.2f, 0.1f, 0.3f), sk, new Color(0.9f, 0.75f, 0.4f), 1, true, 0.95f, 1.15f, 95, 1);
            A("RÜZGÂR", new Color(0.9f, 0.9f, 0.95f), new Color(0.2f, 0.3f, 0.6f), sk, new Color(0.3f, 0.2f, 0.1f), 4, false, 0.95f, 1.2f, 94, 1); A("GECE", new Color(0.12f, 0.12f, 0.18f), k, sk, k, 0, false, 1f, 1.1f, 100, 0, t => { t.sunglasses = true; t.jacket = true; t.jacketColor = k; }); A("YAMAN", new Color(0.25f, 0.55f, 0.25f), new Color(0.35f, 0.3f, 0.2f), sd, k, 2, false, 1.15f, 0.92f, 112, 2, t => { t.beard = true; t.stripe = true; }); A("KRAL", new Color(0.95f, 0.8f, 0.25f), new Color(0.4f, 0.05f, 0.1f), sk, new Color(0.6f, 0.6f, 0.62f), 4, false, 1.25f, 1.05f, 130, 3, t => { t.height = 1.1f; t.mouth = 2; });
        }
        public override void Title()
        {
            Roster(); step = -1; mine = (int)Get("sec"); Stage(UnityEngine.Random.Range(0, 4)); C.Tune("fight", 77, 146, true); CharacterRig a = WpB.Man(T, who[mine].st, new Vector3(1.3f, 0, 0)); a.transform.localRotation = Quaternion.Euler(0, 200, 0); a.Cube.BaseOverride = "fight_stance"; bool king = Get("kral") > 0f;
            C.Menu("YUMRUK KRALI", "Dövüşçün: " + who[mine].name + "    Güç " + (int)(who[mine].pow * 80) + "  Hız " + (int)(who[mine].spd * 80) + "  Can " + (int)who[mine].hp + "\nNakavt: " + (int)Get("ko") + (king ? "    ♛ Yumruk kralı" : ""), C.Home, "KULE · 8 DÖVÜŞ", (Action)(() => { step = 0; Tower(); }), "HIZLI DÖVÜŞ", (Action)(() => { step = -1; foe = UnityEngine.Random.Range(0, 8); if (foe == mine) foe = (foe + 1) % 8; Begin(); }), "ARKADAŞLA DÖVÜŞ", (Action)C.OpenRoom, "DÖVÜŞÇÜ SEÇ ▸", (Action)(() => { int n = (mine + 1) % 8; if (n == 7 && !king) { n = 0; C.Toast("KRAL kilitli", "Kuleyi bitir"); } Set("sec", n); Title(); C.Choose(3); }), "KONSOL ANA EKRANI", (Action)C.Home);
            C.Cam.transform.position = T.position + new Vector3(-0.2f, 1.5f, -4.4f); C.Cam.transform.rotation = Quaternion.Euler(4, 0, 0); C.Cam.fieldOfView = 42f; C.PageTick(null);
        }
        void Tower() { int[] o = Order(); foe = o[step]; string s = ""; for (int i = 7; i >= 0; i--) s += (i == step ? "<color=#FFD54A>▶ " : i < step ? "<color=#777777>✓ " : "<color=#FFFFFF>   ") + who[o[i]].name + "</color>\n"; C.Menu("KULE", (step + 1) + ". kat  ·  rakip " + who[foe].name, Title, "DÖVÜŞE ÇIK", (Action)Begin, "KULEYİ BIRAK", (Action)Title); C.Txt(C.PageRoot, s, 1200, 260, 600, 620, 46, Color.white, TextAnchor.UpperLeft); }
        int[] Order() { List<int> l = new List<int>(); for (int i = 0; i < 7; i++) if (i != mine) l.Add(i); if (mine != 7) { l.Add(mine); } l.Add(7); while (l.Count < 8) l.Add(7); return l.ToArray(); }
        public override void OnlineStart() { Roster(); mine = (int)Get("sec"); pick[0] = seed % 7; pick[1] = seed / 7 % 7; pick[me] = mine; step = -1; Begin(); Send(w => { w.Write((byte)9); w.Write((byte)mine); }, true); }

        void Stage(int k)
        {
            Clear(); shots.Clear(); arena = k; System.Random r = new System.Random(k + 3); Color fl = new[] { new Color(0.36f, 0.37f, 0.4f), new Color(0.55f, 0.36f, 0.2f), new Color(0.3f, 0.33f, 0.36f), new Color(0.62f, 0.5f, 0.36f) }[k];
            if (k == 0) C.Look(new Color(0.5f, 0.45f, 0.75f), new Color(0.16f, 0.1f, 0.28f), 0.01f, 0.95f, new Color(1f, 0.85f, 0.8f), new Vector3(42, -30, 0)); else if (k == 1) C.Look(new Color(0.8f, 0.65f, 0.55f), new Color(0.25f, 0.12f, 0.1f), 0.01f, 1.1f, new Color(1f, 0.9f, 0.75f), new Vector3(45, 30, 0)); else if (k == 2) C.Look(new Color(0.55f, 0.65f, 0.8f), new Color(0.42f, 0.52f, 0.62f), 0.012f, 1f, Color.white, new Vector3(50, -40, 0)); else C.Look(new Color(0.9f, 0.7f, 0.6f), new Color(1f, 0.62f, 0.42f), 0.008f, 1.2f, new Color(1f, 0.8f, 0.6f), new Vector3(24, 40, 0));
            WpB.Box(T, new Vector3(0, -0.25f, 0), new Vector3(26, 0.5f, 10), fl); for (int i = -6; i <= 6; i++) WpB.Box(T, new Vector3(i * 2f, 0.005f, 0), new Vector3(0.05f, 0.02f, 10), fl * 0.8f); WpB.Box(T, new Vector3(0, -8.3f, 0), new Vector3(400, 0.5f, 400), k == 2 ? new Color(0.2f, 0.35f, 0.45f) : fl * 0.4f);
            if (k == 0) { for (int i = 0; i < 40; i++) { float h = 10 + (float)r.NextDouble() * 34; Vector3 q = new Vector3(-70 + i * 3.6f, h * 0.5f - 8, 22 + (float)r.NextDouble() * 34); WpB.Box(T, q, new Vector3(5, h, 5), new Color(0.12f, 0.11f, 0.2f)); for (int j = 0; j < 6; j++) WpB.Glow(T, PrimitiveType.Cube, q + new Vector3((float)r.NextDouble() * 4 - 2, (float)r.NextDouble() * h * 0.9f - h * 0.45f, -2.55f), new Vector3(0.6f, 0.8f, 0.05f), new Color(1f, 0.75f, 0.35f)); } WpB.Box(T, new Vector3(0, 0.5f, 5), new Vector3(26, 1f, 0.3f), fl * 0.8f); }
            else if (k == 1) { for (int s = -1; s <= 1; s += 2) for (int z = 0; z < 3; z++) { if (s > 0) WpB.Box(T, new Vector3(0, 0.6f + z * 0.5f, s * 4.6f), new Vector3(18, 0.07f, 0.07f), z == 1 ? Color.white : new Color(0.8f, 0.1f, 0.15f)); WpB.Cyl(T, new Vector3(s * 9f, 0.9f, 4.6f), 0.35f, 2f, new Color(0.15f, 0.15f, 0.18f)); } T.GetChild(0); for (int row = 0; row < 5; row++) for (int i = 0; i < 46; i++) if (r.NextDouble() < 0.75) { Vector3 q = new Vector3(-23 + i, -1.2f + row * 0.9f, 8 + row * 1.4f); WpB.Box(T, q, new Vector3(0.55f, 1.1f, 0.4f), Color.HSVToRGB((float)r.NextDouble(), 0.6f, 0.45f)); WpB.Box(T, q + Vector3.up * 0.75f, Vector3.one * 0.4f, new Color(0.6f, 0.44f, 0.34f)); } for (int i = -2; i <= 2; i++) WpB.Glow(T, PrimitiveType.Cube, new Vector3(i * 4.4f, 6.5f, 2), new Vector3(2.6f, 0.2f, 0.6f), new Color(1f, 0.9f, 0.7f)); }
            else if (k == 2) { for (int i = 0; i < 26; i++) for (int j = 0; j < 1 + r.Next(4); j++) WpB.Box(T, new Vector3(-32 + i * 2.7f, 1.2f + j * 2.5f - 0.4f, 9 + r.Next(3) * 3), new Vector3(2.6f, 2.4f, 5), Color.HSVToRGB((float)r.NextDouble(), 0.6f, 0.6f)); for (int i = -1; i <= 1; i++) { WpB.Box(T, new Vector3(i * 18, 10, 24), new Vector3(1.2f, 24, 1.2f), new Color(0.85f, 0.45f, 0.1f)); WpB.Box(T, new Vector3(i * 18 + 4, 21, 24), new Vector3(16, 1.2f, 1.2f), new Color(0.85f, 0.45f, 0.1f)); } }
            else { for (int i = -3; i <= 3; i++) { WpB.Cyl(T, new Vector3(i * 4, 2.6f, 5.2f), 0.6f, 5.4f, new Color(0.6f, 0.15f, 0.1f)); WpB.Box(T, new Vector3(i * 4, 5.4f, 5.2f), new Vector3(4.4f, 0.4f, 1.8f), new Color(0.25f, 0.12f, 0.08f)); } for (int i = 0; i < 22; i++) WpB.Tree(T, new Vector3(-40 + i * 4, -4, 14 + (i % 3) * 5), 2.6f, new Color(0.95f, 0.5f, 0.45f)); for (int i = 0; i < 5; i++) { GameObject m = WpB.Box(T, new Vector3(-80 + i * 40, 2, 100), new Vector3(50, 50, 50), new Color(0.5f, 0.3f, 0.4f)); m.transform.localRotation = Quaternion.Euler(45, 0, 45); } }
        }
        void Begin()
        {
            int a = online ? pick[0] : mine, b = online ? pick[1] : foe; Stage(online ? seed % 4 : UnityEngine.Random.Range(0, 4)); C.Play(); for (int i = 0; i < 2; i++) { f[i] = new Fi { w = who[i == 0 ? a : b], ai = !online && i == 1 }; ins[i] = new In(); Skin(i); }
            for (int i = 0; i < 2; i++) { float x = i == 0 ? 80 : 1060; C.Pan(C.Hud, x - 6, 44, 792, 48, new Color(0, 0, 0, 0.65f), 1.6f); lag[i] = C.Pan(C.Hud, x, 50, 780, 36, new Color(1f, 0.9f, 0.6f), 0f); bars[i] = C.Pan(C.Hud, x, 50, 780, 36, new Color(0.95f, 0.25f, 0.2f), 0f); C.Pan(C.Hud, i == 0 ? x : x + 380, 136, 400, 14, new Color(0, 0, 0, 0.6f), 0f); mets[i] = C.Pan(C.Hud, i == 0 ? x : x + 380, 136, 10, 14, new Color(0.25f, 0.75f, 1f), 0f); nameT[i] = C.Txt(C.Hud, "", x, 92, 780, 44, 30, Color.white, i == 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight); winT[i] = C.Txt(C.Hud, "", x, 92, 780, 44, 34, new Color(1f, 0.85f, 0.3f), i == 0 ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft); }
            Names(); tTime = C.Txt(C.Hud, "60", 860, 36, 200, 70, 58, Color.white, TextAnchor.MiddleCenter); tMid = C.Txt(C.Hud, "", 0, 340, 1920, 200, 140, Color.white, TextAnchor.MiddleCenter); tCombo = C.Txt(C.Hud, "", 90, 250, 600, 90, 52, new Color(1f, 0.8f, 0.2f)); busy = true; round = 0; NewRound();
        }
        readonly Text[] nameT = new Text[2];
        void Names() { for (int i = 0; i < 2; i++) if (nameT[i] != null) nameT[i].text = f[i].w.name + (online ? "  ·  " + names[Mathf.Min(i, names.Length - 1)] : ""); }
        void Skin(int i) { if (f[i].r != null) UnityEngine.Object.Destroy(f[i].r.gameObject); f[i].r = WpB.Man(T, f[i].w.st, Vector3.zero); if (f[i].r.Cube != null) f[i].r.Cube.BaseOverride = "fight_stance"; }
        void NewRound() { round++; phase = 0; pt = 2.4f; timer = 60f; for (int i = 0; i < 2; i++) { Fi q = f[i]; q.x = q.nx = i == 0 ? -2.4f : 2.4f; q.y = q.vx = q.vy = q.stun = q.down = q.inv = 0f; q.hp = q.show = q.w.hp * (q.ai ? 0.8f + 0.04f * Mathf.Max(0, step) : 1f); q.atk = -1; q.face = i == 0 ? 1 : -1; } foreach (Shot s in shots) if (s.t != null) UnityEngine.Object.Destroy(s.t.gameObject); shots.Clear(); Say(round == 3 ? "SON RAUNT" : "RAUNT " + round); }
        void Say(string s) { say = s; Mid(s); if (online && me == 0) Send(w => { w.Write((byte)2); w.Write(s); }, true); }
        void Mid(string s) { tMid.text = s; midT = 1.7f; if (s == "DÖVÜŞ!" || s == "NAKAVT!") C.Snd("go", 0.8f, s == "NAKAVT!" ? 0.6f : 1f); }
        void Anim(Fi q, int a) { q.anim = a; q.cnt = (q.cnt + 1) % 200; }

        void Act(Fi q, int a) { q.atk = a; q.t = 0f; q.hit = false; Anim(q, a); }
        void Sim(float dt)
        {
            if (hitStop > 0f) { hitStop -= dt; return; } if (phase == 0) { pt -= dt; if (pt <= 0f) { phase = 1; Say("DÖVÜŞ!"); } } else if (phase == 1) { timer -= dt; if (timer <= 0f) RoundEnd(f[0].hp / f[0].w.hp >= f[1].hp / f[1].w.hp ? 0 : 1, "SÜRE DOLDU"); } else { pt -= dt; if (pt <= 0f && phase == 2) { if (f[0].wins >= 2 || f[1].wins >= 2) phase = 3; else NewRound(); } }
            for (int i = 0; i < 2; i++)
            {
                Fi q = f[i], o = f[1 - i]; In n = ins[i]; if ((q.ai || WeeKPlay.Auto) && phase == 1) Brain(q, o, n, dt); q.comboT -= dt; if (q.comboT <= 0f) q.combo = 0; q.inv -= dt; if (phase != 1) { n.mx = 0; n.block = n.p = n.k = n.h = n.s = n.jump = false; }
                bool air = q.y > 0.01f; float des = 0f; q.block = false;
                if (q.down > 0f) { q.down -= dt; if (q.down <= 0f && q.hp > 0f) { q.inv = 0.7f; Anim(q, 14); } if (q.down <= 0f && q.hp <= 0f) q.down = 1f; }
                else if (q.stun > 0f) q.stun -= dt;
                else if (q.atk >= 0)
                {
                    At a = Ats[q.atk]; q.t += dt; float sp = q.w.spd; if (q.atk == 8 && q.t > 0.06f && q.t < 0.5f) q.vx = q.face * 13f; if (q.atk == 9 && q.t < 0.12f) { q.vy = 8f; q.vx = q.face * 4f; } if (q.atk == 7 && !q.hit && q.t > a.a) { q.hit = true; Fire(q, i); }
                    if (!q.hit && q.t * sp > a.a && q.t * sp < a.b && a.dmg > 0f) { float d = (o.x - q.x) * q.face; if (q.atk == 10) d = Mathf.Abs(d); if (d > -0.3f && d < a.reach && Mathf.Abs(o.y - q.y) < (q.atk == 10 ? 0.4f : 1.5f)) { q.hit = true; Hurt(q, o, a.dmg * q.w.pow * (1f + Mathf.Min(0.25f, q.combo * 0.03f)), a.kb, a.kind); } }
                    if (q.hit && (n.p || n.k || n.h || n.s) && q.atk < 7 && q.t * sp > a.b) Start(q, n, air); else if (q.t * sp > a.end) q.atk = -1;
                }
                else if (phase == 1) { if (!air) q.face = o.x >= q.x ? 1 : -1; q.block = n.block && !air; if (!q.block) { des = n.mx * 4.3f * q.w.spd * (n.mx * q.face < 0f ? 0.8f : 1f); if (n.jump && !air) { q.vy = 8.6f; Anim(q, 17); C.Snd("jump", 0.4f); Fx(3); } Start(q, n, air); } }
                n.p = n.k = n.h = n.s = n.jump = false; if (!air || q.atk < 0 && q.stun <= 0f && Mathf.Abs(des) > 0.1f) q.vx = Mathf.MoveTowards(q.vx, q.atk >= 0 && q.atk != 8 ? 0f : des, dt * (q.stun > 0f || q.down > 0f ? 14f : 46f)); q.x += q.vx * dt; q.vy -= 22f * dt; q.y += q.vy * dt; if (q.y <= 0f) { q.y = 0f; q.vy = 0f; } q.x = Mathf.Clamp(q.x, -8f, 8f);
            }
            float g = f[1].x - f[0].x; if (Mathf.Abs(g) < 0.8f && Mathf.Abs(f[0].y - f[1].y) < 1.3f && f[0].down <= 0f && f[1].down <= 0f) { float s = (0.8f - Mathf.Abs(g)) * 0.5f * (g >= 0 ? 1 : -1); f[0].x -= s; f[1].x += s; }
            for (int i = shots.Count - 1; i >= 0; i--) { Shot s = shots[i]; s.x += s.v * dt; s.life -= dt; Fi o = f[1 - s.by]; bool gone = s.life <= 0f; if (Mathf.Abs(o.x - s.x) < 0.7f && o.y < 1.3f && o.down <= 0f && o.inv <= 0f) { Hurt(f[s.by], o, 18f * f[s.by].w.pow, 6f, 2); gone = true; } if (gone) { if (s.t != null) UnityEngine.Object.Destroy(s.t.gameObject); shots.RemoveAt(i); } }
        }
        void Start(Fi q, In n, bool air)
        {
            if (n.s && q.meter >= 100f) { q.meter = 0f; Act(q, 7 + q.w.sp); Fx(4); return; } if (n.h) { Act(q, 5); return; } if (n.k) { Act(q, Mathf.Abs(f[0].x - f[1].x) < 1f ? 6 : 4); return; } if (n.p) { int a = q.combo > 0 && q.atk >= 0 && q.atk < 3 ? q.atk + 1 : 0; Act(q, a); }
        }
        void Fire(Fi q, int i) { Add(i, q.x + q.face * 0.8f, q.face * 11f); if (online) Send(w => { w.Write((byte)4); w.Write((byte)i); w.Write(q.x + q.face * 0.8f); w.Write(q.face * 11f); }, true); }
        void Add(int i, float x, float v) { Transform t = WpB.Group(T, "Shot"); WpB.Glow(t, PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.6f, f[i].w.c); WpB.Glow(t, PrimitiveType.Sphere, new Vector3(-0.35f * Mathf.Sign(v), 0, 0), Vector3.one * 0.4f, Color.white); shots.Add(new Shot { t = t, by = i, x = x, y = 1.2f, v = v, life = 1.6f }); }
        void Hurt(Fi q, Fi o, float d, float kb, int kind)
        {
            if (o.inv > 0f || o.down > 0f || phase != 1) return; bool facing = (q.x - o.x) * o.face >= 0f; if (o.block && facing) { o.hp -= d * 0.12f; o.vx = q.face * kb * 0.9f; o.stun = 0.12f; q.meter = Mathf.Min(100f, q.meter + 4f); o.meter = Mathf.Min(100f, o.meter + 7f); C.Snd("dig"); Fx(5); if (o.hp <= 0f) o.hp = 1f; return; }
            o.hp -= d; q.combo++; q.hits = q.combo; q.comboT = 1.1f; q.meter = Mathf.Min(100f, q.meter + d * 1.3f); o.meter = Mathf.Min(100f, o.meter + d * 0.9f); o.atk = -1; int dir = o.x >= q.x ? 1 : -1; o.vx = dir * kb; hitStop = kind > 0 ? 0.1f : 0.055f; shake = kind > 0 ? 0.25f : 0.1f; C.Snd("hit", 1f, kind > 0 ? 0.75f : 1.1f); Fx(kind > 0 ? 2 : 1); Spark(new Vector3((q.x + o.x) * 0.5f, 1.3f + o.y, -0.4f));
            if (o.hp <= 0f) { o.hp = 0f; o.down = 99f; o.vy = 4f; Anim(o, 13); RoundEnd(q == f[0] ? 0 : 1, "NAKAVT!"); if (q == f[me] || !online && q == f[0]) Set("ko", Get("ko") + 1); return; } if (kind == 2) { o.down = 1.1f; o.vy = 3.5f; Anim(o, 13); } else if (kind == 1) { o.vy = 6.5f; o.stun = 0.75f; Anim(o, 13); } else { o.stun = 0.34f; Anim(o, d > 8f ? 12 : 11); }
        }
        void Fx(int k) { if (online && me == 0) Send(w => { w.Write((byte)3); w.Write((byte)k); }); }
        class Sp { public Transform t; public Vector3 v; public float l; } readonly List<Sp> sps = new List<Sp>();
        void Spark(Vector3 p) { for (int i = 0; i < 7; i++) sps.Add(new Sp { t = WpB.Glow(T, PrimitiveType.Cube, p, Vector3.one * Rnd(0.06f, 0.16f), new Color(1f, 0.75f, 0.2f)).transform, v = new Vector3(Rnd(-4, 4), Rnd(-1, 5), Rnd(-2, 1)), l = 0.35f }); }
        void RoundEnd(int w, string s) { f[w].wins++; phase = 2; pt = 3.2f; Anim(f[w], 15); Say(s); if (online) { } }
        void Brain(Fi q, Fi o, In n, float dt)
        {
            float lv = step < 0 ? 0.5f : Mathf.Lerp(0.2f, 1f, step / 7f), d = Mathf.Abs(o.x - q.x); aiT -= dt; n.mx = aiMx; if (o.atk >= 0 && d < 2f && aiT > 0.05f && UnityEngine.Random.value < dt * (3f + lv * 9f)) { blockT = 0.35f; } blockT -= dt; n.block = blockT > 0f; if (n.block) { n.mx = 0; return; } if (aiT > 0f) return; aiT = Rnd(0.1f, 0.42f - lv * 0.26f); int tow = o.x > q.x ? 1 : -1; float r = UnityEngine.Random.value;
            if (o.down > 0f) { aiMx = d < 2f ? -tow : 0f; return; } if (q.meter >= 100f && (q.w.sp == 0 ? d > 1.5f : d < 2.6f) && r < 0.5f) { n.s = true; return; } if (d > 1.7f) { aiMx = r < 0.82f ? tow : r < 0.9f ? -tow : 0f; if (r > 0.97f) n.jump = true; if (d < 2.1f && r < 0.25f + lv * 0.2f) n.k = true; } else { aiMx = r < 0.2f ? -tow : 0f; if (r < 0.35f + lv * 0.3f) n.p = true; else if (r < 0.6f + lv * 0.2f) n.k = true; else if (r < 0.7f + lv * 0.2f) n.h = true; }
        } float blockT;

        public override void Tick(float dt)
        {
            if (!busy) return; if (midT > 0f) { midT -= dt; tMid.rectTransform.localScale = Vector3.one; if (midT <= 0f) tMid.text = ""; } int my = online ? me : 0; In n = my < 2 ? ins[my] : new In(); bool jp = P.aDown || Input.GetKeyDown(KeyCode.W) || P.navY > 0 && P.move.y > 0.7f; n.mx = Mathf.Abs(P.move.x) > 0.3f ? P.move.x : 0f; n.block = P.move.y < -0.5f; bool p = P.fireDown, k = P.aimDown || P.bDown && !P.start, h = P.xDown, s = P.yDown;
            if (Host) { n.p |= p; n.k |= k; n.h |= h; n.s |= s; n.jump |= jp; Sim(dt); } else { sendT -= dt; bool ev = p || k || h || s || jp; if (ev || sendT <= 0f) { sendT = 0.04f; byte b = (byte)((p ? 1 : 0) | (k ? 2 : 0) | (h ? 4 : 0) | (s ? 8 : 0) | (jp ? 16 : 0) | (n.block ? 32 : 0)); float mx = n.mx; Send(w => { w.Write((byte)1); w.Write(mx); w.Write(b); }, ev, 0); } foreach (Fi q in f) q.x = Mathf.Lerp(q.x, q.nx, 1f - Mathf.Exp(-25f * dt)); foreach (Shot q in shots) { q.x += q.v * dt; q.life -= dt; } shots.RemoveAll(q => { bool g = q.life <= 0f || Mathf.Abs(f[1 - q.by].x - q.x) < 0.6f && f[1 - q.by].y < 1.3f; if (g) UnityEngine.Object.Destroy(q.t.gameObject); return g; }); if (phase == 1) timer = Mathf.Max(0f, timer - dt); }
            if (online && me == 0) { sendT -= dt; if (sendT <= 0f) { sendT = 0.033f; Send(w => { w.Write((byte)0); w.Write((byte)phase); w.Write(timer); foreach (Fi q in f) { w.Write(q.x); w.Write(q.y); w.Write((sbyte)q.face); w.Write(q.hp); w.Write(q.meter); w.Write(q.block); w.Write(q.down > 0f); w.Write((byte)q.anim); w.Write((byte)q.cnt); w.Write((byte)q.wins); w.Write((byte)(q.comboT > 0f ? q.combo : 0)); w.Write(q.vx); } }); } }
            for (int i = 0; i < 2; i++)
            {
                Fi q = f[i]; if (q.seen != q.cnt) { q.seen = q.cnt; if (q.r.Cube != null) q.r.Cube.Play(Clips[q.anim], q.anim < Ats.Length ? Ats[q.anim].rate * q.w.spd : 1.4f); } Transform t = q.r.transform; bool dn = q.down > 0f; Quaternion look = Quaternion.Euler(0, q.face > 0 ? 100f : 260f, 0); t.localPosition = Vector3.Lerp(t.localPosition, new Vector3(q.x, q.y + (dn && q.y < 0.1f ? 0.18f : 0f), 0), 1f - Mathf.Exp(-40f * dt)); t.localRotation = Quaternion.Slerp(t.localRotation, dn ? look * Quaternion.Euler(-86f, 0, 0) : look, 1f - Mathf.Exp(-14f * dt)); q.r.anim.SetMove(dn ? 0f : Mathf.Abs(q.vx) > 0.6f && q.atk < 0 ? Mathf.Abs(q.vx) * 0.6f : 0f, q.y < 0.05f); if (q.r.Cube != null) q.r.Cube.BaseOverride = q.block ? "brace" : "fight_stance"; if (q.block && q.r.Cube != null && !q.r.Cube.Busy) q.r.Cube.Play("block", 0.6f);
                float mx = q.w.hp * (q.ai ? 0.8f + 0.04f * Mathf.Max(0, step) : 1f), hp = Mathf.Clamp01(q.hp / mx); q.show = Mathf.MoveTowards(q.show, q.hp, dt * 30f); Bar(bars[i], i, hp, 780, 80, 1060); Bar(lag[i], i, Mathf.Clamp01(q.show / mx), 780, 80, 1060); Bar(mets[i], i, q.meter / 100f, 400, 80, 1440); mets[i].color = q.meter >= 100f ? Color.Lerp(new Color(1f, 0.85f, 0.2f), Color.white, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 12f)) : new Color(0.25f, 0.75f, 1f); winT[i].text = new string('●', q.wins) + new string('○', Mathf.Max(0, 2 - q.wins));
            }
            foreach (Shot q in shots) if (q.t != null) q.t.localPosition = new Vector3(q.x, q.y, 0); for (int i = sps.Count - 1; i >= 0; i--) { Sp q = sps[i]; q.l -= dt; if (q.t == null || q.l <= 0f) { if (q.t != null) UnityEngine.Object.Destroy(q.t.gameObject); sps.RemoveAt(i); continue; } q.v.y -= 14f * dt; q.t.localPosition += q.v * dt; }
            tTime.text = Mathf.CeilToInt(timer).ToString(); Fi m = f[my < 2 ? my : 0]; tCombo.text = m.comboT > 0f && m.combo > 1 ? m.combo + " KOMBO!" : ""; shake = Mathf.Max(0f, shake - dt); float mid = (f[0].x + f[1].x) * 0.5f, gap = Mathf.Abs(f[0].x - f[1].x), hy = Mathf.Max(f[0].y, f[1].y); Vector3 cp = T.position + new Vector3(Mathf.Clamp(mid, -5f, 5f), 1.75f + hy * 0.35f, -Mathf.Clamp(4.9f + gap * 0.62f, 5.4f, 9.5f)) + new Vector3(Rnd(-1, 1), Rnd(-1, 1), 0) * shake * 0.35f; C.Cam.transform.position = Vector3.Lerp(C.Cam.transform.position, cp, 1f - Mathf.Exp(-9f * dt)); C.Cam.transform.rotation = Quaternion.Euler(5f, 0, 0); C.Cam.fieldOfView = 44f; if (phase == 3) { pt -= dt; if (pt < -0.4f) End(); }
        }
        void Bar(Image b, int i, float k, float w, float l, float r) { float y = b.rectTransform.anchoredPosition.y, h = b.rectTransform.sizeDelta.y; b.rectTransform.sizeDelta = new Vector2(w * k, h); b.rectTransform.anchoredPosition = new Vector2(i == 0 ? l + w * (1f - k) : r, y); if (w < 500) b.rectTransform.anchoredPosition = new Vector2(i == 0 ? l : r + w * (1f - k), y); }
        void End()
        {
            if (!busy) return; busy = false; int my = online ? me : 0; bool win = f[my].wins > f[1 - my].wins; string s = f[0].w.name + "  " + f[0].wins + " - " + f[1].wins + "  " + f[1].w.name; if (win) C.Trophy("yumruk1", "İlk nakavt"); if (online) { C.Result(win ? "KAZANDIN!" : "KAYBETTİN", s, null); return; }
            if (step >= 0) { if (!win) C.Result("YENİLDİN", s, Begin, "TEKRAR DENE"); else if (step == 7) { step = -1; Set("kral", 1f); C.Trophy("yumrukK", "Yumruk kralı"); C.Result("YUMRUK KRALI SENSİN!", "Kuleyi bitirdin. KRAL artık seçilebilir.", Title, "TAMAM"); } else { step++; C.Result("KAZANDIN!", s, Tower, "SONRAKİ KAT"); } return; } C.Result(win ? "KAZANDIN!" : "YENİLDİN", s, Begin);
        }
        public override void Net(int from, System.IO.BinaryReader r)
        {
            int k = r.ReadByte(); if (k == 9) { if (from < 2) { pick[from] = r.ReadByte() % 8; if (busy) { f[from].w = who[pick[from]]; f[from].hp = f[from].show = f[from].w.hp; Skin(from); Names(); } } return; } if (!busy) return;
            if (k == 1 && me == 0 && from == 1) { In n = ins[1]; n.mx = Mathf.Clamp(r.ReadSingle(), -1f, 1f); int b = r.ReadByte(); n.p |= (b & 1) != 0; n.k |= (b & 2) != 0; n.h |= (b & 4) != 0; n.s |= (b & 8) != 0; n.jump |= (b & 16) != 0; n.block = (b & 32) != 0; } else if (from != 0) return;
            else if (k == 0) { phase = r.ReadByte(); timer = r.ReadSingle(); foreach (Fi q in f) { q.nx = r.ReadSingle(); q.y = r.ReadSingle(); q.face = r.ReadSByte(); q.hp = r.ReadSingle(); q.meter = r.ReadSingle(); q.block = r.ReadBoolean(); q.down = r.ReadBoolean() ? 1f : 0f; q.anim = r.ReadByte(); q.cnt = r.ReadByte(); q.wins = r.ReadByte(); int c = r.ReadByte(); q.combo = c; q.comboT = c > 0 ? 1f : 0f; q.vx = r.ReadSingle(); q.atk = -1; } if (phase < 3) pt = 0f; }
            else if (k == 2) { string s = r.ReadString(); if (s.StartsWith("RAUNT") || s.StartsWith("SON")) foreach (Fi q in f) q.show = q.w.hp; Mid(s); } else if (k == 3) { int e = r.ReadByte(); C.Snd(e == 5 ? "dig" : e == 3 ? "jump" : "hit", 1f, e == 2 ? 0.75f : 1.1f); if (e < 3) { shake = e == 2 ? 0.25f : 0.1f; Spark(new Vector3((f[0].x + f[1].x) * 0.5f, 1.3f, -0.4f)); } } else if (k == 4) { int i = r.ReadByte() % 2; Add(i, r.ReadSingle(), r.ReadSingle()); }
        }
        public override void Left(int who1) { if (busy && who1 < 2) { f[who1].ai = me == 0; } }
        public override void Qa(string s) { step = int.Parse(s); mine = 0; foe = Order()[step]; Begin(); }
    }

    // ---------------------------------------------------------------------------------- SON KALE
    public class WpFort : WpGame
    {
        class Zo { public int id, type; public Transform t, aL, aR, lL, lR; public Vector3 p, np; public float yaw, hp, max, atk, ph, hurt, fuse, seen; public bool dead; public float deadT; public int last = -1; public Transform bar; }
        class St { public int id, type, lv = 1; public Vector3 p; public float yaw, hp, max, cd; public Transform t, head, bar; }
        class Pl { public CharacterRig r; public Vector3 p, np; public float yaw, hp = 100f, down, sp, shotT; public int gun; public bool on = true; public Text tag; public Transform w; }
        struct Gun { public string n; public int price, mag, pel; public float dmg, rate, spread, rel; public bool auto, boom; public Gun(string a, int pr, int m, int pe, float d, float r, float s, float re, bool au, bool b = false) { n = a; price = pr; mag = m; pel = pe; dmg = d; rate = r; spread = s; rel = re; auto = au; boom = b; } }
        static readonly Gun[] Guns = { new Gun("TABANCA", 0, 14, 1, 24, 0.17f, 0.6f, 1.1f, false), new Gun("POMPALI", 450, 7, 8, 15, 0.62f, 4.2f, 1.8f, false), new Gun("MAKİNELİ", 800, 36, 1, 20, 0.075f, 1.7f, 1.5f, true), new Gun("TÜFEK", 1300, 30, 1, 38, 0.11f, 0.8f, 1.7f, true), new Gun("ROKET", 2600, 4, 1, 220, 0.9f, 0.2f, 2.6f, false, true) };
        static readonly string[] Sn = { "BARİKAT", "TARET", "ATEŞ KULESİ", "MAYIN" }; static readonly int[] Sp = { 90, 350, 700, 60 }; static readonly float[] Sh = { 420, 260, 320, 1 };
        readonly List<Zo> zs = new List<Zo>(); readonly List<St> sts = new List<St>(); Pl[] pl; Pl my; float core = 1000f, coreMax = 1000f, money, waveT, spawnT, cd, rel, yaw, pitch = 8f, sendT, sendZ, shake, hurtA, midT; int wave, toSpawn, kills, nid, gun, placing = -1, sid; bool[] has = new bool[5]; int[] mag = new int[5]; bool live, night; Text tW, tM, tA, tMid, tH, tTip, tK; Image hpB, coreB, red; Transform ghost, core3; readonly List<Tr> trs = new List<Tr>(); Vector3 vel; float vy, py; bool boss;
        class Tr { public Transform t; public Vector3 v; public float l; public bool grow, rocket; public int by; }
        public override string[] OnlineModes { get { return new[] { "Normal", "Zor" }; } }
        float Hard { get { return (online ? mode == "1" : Get("zor") > 0f) ? 1.45f : 1f; } }

        public override void Title()
        {
            live = false; World(); C.Tune("fort", 52, 92, true); C.Menu("SON KALE", "En iyi gece: " + (int)Get("best") + "    Toplam leş: " + (int)Get("kill"), C.Home, "OYNA", (Action)(() => Begin(1)), "ARKADAŞLARLA KORU", (Action)C.OpenRoom, "ZORLUK: " + (Get("zor") > 0f ? "ZOR" : "NORMAL"), (Action)(() => { Set("zor", Get("zor") > 0f ? 0f : 1f); Title(); C.Choose(2); }), "KONSOL ANA EKRANI", (Action)C.Home); float a = 0f; for (int i = 0; i < 12; i++) { Zo z = Make(i % 3, Quaternion.Euler(0, i * 30, 0) * Vector3.forward * Rnd(13, 19)); z.yaw = i * 30 + 180; } C.PageTick(dt => { a += dt * 6f; C.Cam.transform.position = T.position + Quaternion.Euler(0, a, 0) * new Vector3(0, 8, -24); C.Cam.transform.rotation = Quaternion.LookRotation(T.position + Vector3.up * 3f - C.Cam.transform.position) * Quaternion.Euler(0, -15, 0); foreach (Zo z in zs) { z.ph += dt * 3f; Pose(z, 0.5f, dt); } });
        }
        public override void OnlineStart() { Begin(1); }

        void World()
        {
            Clear(); zs.Clear(); sts.Clear(); trs.Clear(); C.Look(new Color(0.4f, 0.47f, 0.7f), new Color(0.1f, 0.13f, 0.23f), 0.011f, 0.95f, new Color(0.7f, 0.8f, 1f), new Vector3(42, 35, 0)); System.Random r = new System.Random(11); float R(float a, float b) { return a + (b - a) * (float)r.NextDouble(); }
            WpB.Box(T, Vector3.down * 0.5f, new Vector3(260, 1, 260), new Color(0.17f, 0.22f, 0.15f)); for (int i = 0; i < 70; i++) WpB.Box(T, new Vector3(R(-60, 60), 0.005f, R(-60, 60)), new Vector3(R(2, 9), 0.02f, R(2, 9)), new Color(0.2f, R(0.2f, 0.27f), 0.14f), R(0, 90)); for (int i = 0; i < 4; i++) { Vector3 d = Quaternion.Euler(0, i * 90, 0) * Vector3.forward; WpB.Box(T, d * 38f + Vector3.up * 0.015f, new Vector3(5, 0.03f, 66), new Color(0.27f, 0.24f, 0.2f), i * 90); }
            core3 = WpB.Group(T, "Core"); Color s1 = new Color(0.45f, 0.45f, 0.5f), s2 = new Color(0.36f, 0.36f, 0.42f); WpB.Cyl(core3, Vector3.up * 0.3f, 9f, 0.6f, s2); WpB.Cyl(core3, Vector3.up * 3.2f, 5f, 5.4f, s1); WpB.Cyl(core3, Vector3.up * 6.2f, 5.9f, 0.7f, s2); for (int i = 0; i < 10; i++) { Vector3 d = Quaternion.Euler(0, i * 36, 0) * Vector3.forward; WpB.Box(core3, d * 2.6f + Vector3.up * 6.9f, new Vector3(0.8f, 0.8f, 0.5f), s1, i * 36); } for (int i = 0; i < 4; i++) { Vector3 d = Quaternion.Euler(0, i * 90, 0) * Vector3.forward; WpB.Glow(core3, PrimitiveType.Cube, d * 2.46f + Vector3.up * 3.6f, new Vector3(i % 2 == 0 ? 0.6f : 0.1f, 1.3f, i % 2 == 0 ? 0.1f : 0.6f), new Color(1f, 0.6f, 0.2f)); } WpB.Glow(core3, PrimitiveType.Sphere, Vector3.up * 8.4f, Vector3.one * 1.6f, new Color(0.2f, 0.8f, 1f)); WpB.Cyl(core3, Vector3.up * 8f, 0.16f, 3.4f, s2);
            for (int i = 0; i < 4; i++) { Vector3 d = Quaternion.Euler(0, i * 90 + 45, 0) * Vector3.forward; WpB.Cyl(T, d * 16 + Vector3.up * 1.6f, 0.25f, 3.2f, new Color(0.25f, 0.2f, 0.15f)); WpB.Glow(T, PrimitiveType.Sphere, d * 16 + Vector3.up * 3.4f, Vector3.one * 0.6f, new Color(1f, 0.55f, 0.15f)); GameObject l = new GameObject("Torch"); l.transform.SetParent(T, false); l.transform.localPosition = d * 16 + Vector3.up * 3.8f; Light li = l.AddComponent<Light>(); li.type = LightType.Point; li.range = 17; li.intensity = 14; li.color = new Color(1f, 0.6f, 0.3f); }
            for (int i = 0; i < 130; i++) { float a = R(0, 6.283f), d = R(34, 95); Vector3 q = new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d); if ((Mathf.Abs(q.x) < 4 || Mathf.Abs(q.z) < 4) && d < 70) continue; if (i % 4 == 0) { Transform g = WpB.Group(T, "Grave"); g.localPosition = q; g.localRotation = Quaternion.Euler(R(-8, 8), R(0, 360), R(-8, 8)); WpB.Box(g, Vector3.up * 0.6f, new Vector3(0.9f, 1.3f, 0.22f), new Color(0.42f, 0.43f, 0.47f)); } else if (i % 4 == 1) { Transform g = WpB.Group(T, "Dead"); g.localPosition = q; Color b = new Color(0.16f, 0.13f, 0.12f); float s = R(1f, 1.9f); WpB.Cyl(g, Vector3.up * 2 * s, 0.4f * s, 4 * s, b); for (int k = 0; k < 4; k++) { GameObject e = WpB.Box(g, Quaternion.Euler(0, k * 90 + i, 0) * new Vector3(0, 3f + k * 0.35f, 0.7f) * s, new Vector3(0.14f, 0.14f, 1.6f) * s, b, k * 90 + i); e.transform.localRotation *= Quaternion.Euler(-35, 0, 0); } } else WpB.Pine(T, q, R(1.3f, 2.6f), new Color(0.1f, 0.2f, 0.16f)); }
            for (int i = 0; i < 8; i++) { float a = i * 45 + 22; Vector3 q = Quaternion.Euler(0, a, 0) * Vector3.forward * 52f; float h = R(5, 8); WpB.Box(T, q + Vector3.up * h * 0.5f, new Vector3(8, h, 7), new Color(0.26f, 0.22f, 0.22f), a); GameObject ro = WpB.Box(T, q + Vector3.up * h, new Vector3(6f, 6f, 7.6f), new Color(0.2f, 0.12f, 0.12f), a); ro.transform.localRotation = Quaternion.Euler(0, a, 45); WpB.Glow(T, PrimitiveType.Cube, q - q.normalized * 3.55f + Vector3.up * 2.4f, new Vector3(1, 1.2f, 0.1f), new Color(0.9f, 0.5f, 0.15f)).transform.localRotation = Quaternion.Euler(0, a, 0); }
            WpB.Glow(T, PrimitiveType.Sphere, new Vector3(-120, 130, 260), Vector3.one * 30f, new Color(0.45f, 0.45f, 0.42f));
        }
        void Begin(int w)
        {
            World(); C.Play(); C.grab = true; C.ClearHud(); wave = w - 1; core = coreMax; money = 300 + (w - 1) * 400; kills = 0; live = true; night = false; waveT = 14f; toSpawn = 0; has = new bool[5]; has[0] = true; gun = 0; for (int i = 0; i < 5; i++) mag[i] = Guns[i].mag; placing = -1; cd = rel = 0f; ghost = null; pl = new Pl[online ? ids.Length : 1];
            for (int i = 0; i < pl.Length; i++) { Pl q = pl[i] = new Pl(); bool m = i == me || !online; PlayerController pc = GameManager.I != null ? GameManager.I.Player : null; CharacterStyle st = m && pc != null && pc.Avatar != null && pc.Avatar.style != null ? pc.Avatar.style : CharacterBuilder.RandomStyle(new System.Random(i * 53 + 9)); q.p = q.np = Quaternion.Euler(0, i * 90 + 180, 0) * Vector3.forward * 7f; q.r = WpB.Man(T, st, q.p); q.w = WpB.Group(q.r.handR != null ? q.r.handR : q.r.transform, "Gun"); q.w.localPosition = new Vector3(0, -0.05f, 0.1f); Arm(q, 0); if (m) my = q; else q.tag = C.Txt(C.Hud, names[i], 0, 0, 260, 34, 22, new Color(0.6f, 0.9f, 1f), TextAnchor.MiddleCenter); } yaw = Mathf.Atan2(my.p.x, my.p.z) * 57.3f; py = 0f; vy = 0f;
            red = UIFactory.Img(C.Hud, "Red", UIFactory.White, new Color(0.8f, 0, 0, 0)); tW = C.Txt(C.Hud, "", 0, 30, 1920, 60, 38, Color.white, TextAnchor.MiddleCenter); C.Pan(C.Hud, 660, 96, 600, 22, new Color(0, 0, 0, 0.6f), 3f); coreB = C.Pan(C.Hud, 660, 96, 600, 22, new Color(0.25f, 0.8f, 1f), 3f); C.Txt(C.Hud, "KALE", 560, 88, 90, 38, 22, Color.white, TextAnchor.MiddleRight); C.Pan(C.Hud, 60, 990, 420, 30, new Color(0, 0, 0, 0.6f), 2f); hpB = C.Pan(C.Hud, 60, 990, 420, 30, new Color(0.35f, 0.9f, 0.4f), 2f); tH = C.Txt(C.Hud, "", 74, 988, 300, 34, 22, Color.white); tM = C.Txt(C.Hud, "", 60, 920, 500, 60, 42, new Color(0.55f, 1f, 0.6f)); tK = C.Txt(C.Hud, "", 60, 40, 400, 50, 28, Color.white); tA = C.Txt(C.Hud, "", 1360, 930, 500, 100, 50, Color.white, TextAnchor.MiddleRight); tMid = C.Txt(C.Hud, "", 0, 260, 1920, 160, 110, Color.white, TextAnchor.MiddleCenter); tTip = C.Txt(C.Hud, "", 0, 900, 1920, 50, 26, new Color(1, 1, 1, 0.85f), TextAnchor.MiddleCenter);
            for (int i = 0; i < 4; i++) { Vector2 d = new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right }[i] * 14f; C.Pan(C.Hud, 960 + d.x - (d.x == 0 ? 1.5f : 6f), 540 - d.y - (d.x == 0 ? 6f : 1.5f), d.x == 0 ? 3 : 12, d.x == 0 ? 12 : 3, new Color(1, 1, 1, 0.85f), 0f); } Mid("KALEYİ KORU");
        }
        void Mid(string s) { if (tMid == null) return; tMid.text = s; midT = 2.4f; }
        void Say(string s) { Mid(s); if (online && me == 0) Send(w => { w.Write((byte)6); w.Write(s); }, true); }
        void Arm(Pl q, int g) { q.gun = g; for (int i = q.w.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(q.w.GetChild(i).gameObject); Color d = new Color(0.12f, 0.12f, 0.14f), w = new Color(0.35f, 0.22f, 0.12f); float l = new[] { 0.3f, 0.8f, 0.55f, 0.85f, 1.1f }[g], h = g == 4 ? 0.18f : 0.08f; GameObject b = WpB.Box(q.w, Vector3.down * l * 0.4f, new Vector3(h, l, h), g == 4 ? new Color(0.25f, 0.35f, 0.2f) : d); if (g > 0) WpB.Box(q.w, new Vector3(0, l * 0.1f, -0.04f), new Vector3(0.07f, 0.3f, 0.12f), w); }

        Zo Make(int type, Vector3 p)
        {
            Zo z = new Zo { type = type, p = p, np = p, ph = Rnd(0, 6) }; float s = type == 4 ? 3f : type == 2 ? 1.65f : type == 1 ? 0.92f : 1f; Color sk = type == 3 ? new Color(0.85f, 0.45f, 0.2f) : type == 4 ? new Color(0.5f, 0.2f, 0.3f) : type == 1 ? new Color(0.62f, 0.72f, 0.4f) : new Color(0.4f, 0.58f, 0.36f), cl = new[] { new Color(0.28f, 0.26f, 0.35f), new Color(0.4f, 0.2f, 0.2f), new Color(0.2f, 0.24f, 0.22f), new Color(0.3f, 0.2f, 0.12f), new Color(0.12f, 0.1f, 0.14f) }[type]; z.t = WpB.Group(T, "Zo"); z.t.localPosition = p; Transform b = WpB.Group(z.t, "B"); b.localScale = Vector3.one * s; float f = type == 2 || type == 4 ? 1.45f : type == 3 ? 1.35f : 1f; WpB.Box(b, Vector3.up * 1.12f, new Vector3(0.52f * f, 0.66f, 0.3f * f), cl); WpB.Box(b, Vector3.up * 1.64f, new Vector3(0.36f, 0.36f, 0.36f), sk); WpB.Glow(b, PrimitiveType.Cube, new Vector3(-0.09f, 1.68f, 0.185f), new Vector3(0.07f, 0.05f, 0.02f), new Color(1f, 0.25f, 0.1f)); WpB.Glow(b, PrimitiveType.Cube, new Vector3(0.09f, 1.68f, 0.185f), new Vector3(0.07f, 0.05f, 0.02f), new Color(1f, 0.25f, 0.1f)); if (type == 3) WpB.Glow(b, PrimitiveType.Sphere, new Vector3(0, 1.1f, 0.12f), Vector3.one * 0.5f, new Color(1f, 0.4f, 0.05f));
            Transform L(float x, float y, Vector3 sz, Color c) { Transform g = WpB.Group(b, "L"); g.localPosition = new Vector3(x, y, 0); WpB.Box(g, Vector3.down * sz.y * 0.5f, sz, c); return g; } z.aL = L(-0.34f * f, 1.4f, new Vector3(0.17f, 0.66f, 0.17f), sk); z.aR = L(0.34f * f, 1.4f, new Vector3(0.17f, 0.66f, 0.17f), sk); z.lL = L(-0.14f, 0.8f, new Vector3(0.2f, 0.8f, 0.2f), cl * 0.7f); z.lR = L(0.14f, 0.8f, new Vector3(0.2f, 0.8f, 0.2f), cl * 0.7f); float hp = new[] { 70f, 48f, 330f, 85f, 2600f }[type] * (1f + Mathf.Max(0, wave - 1) * 0.11f) * Hard; z.hp = z.max = hp; if (type == 2 || type == 4) z.bar = WpB.Glow(z.t, PrimitiveType.Cube, Vector3.up * 2.2f * s, new Vector3(1.4f, 0.1f, 0.05f), new Color(1f, 0.2f, 0.2f)).transform; zs.Add(z); return z;
        }
        static float Spd(int t) { return new[] { 2.1f, 4.9f, 1.7f, 3.4f, 1.9f }[t]; }
        void Pose(Zo z, float sp, float dt) { z.ph += dt * (2f + sp * 2.2f); float s = Mathf.Sin(z.ph) * Mathf.Min(45f, 12f + sp * 14f); z.lL.localRotation = Quaternion.Euler(s, 0, 0); z.lR.localRotation = Quaternion.Euler(-s, 0, 0); float a = z.atk > 0f ? -120f + z.atk * 80f : -82f; z.aL.localRotation = Quaternion.Euler(a + s * 0.2f, 8, 0); z.aR.localRotation = Quaternion.Euler(a - s * 0.2f, -8, 0); z.t.localRotation = Quaternion.Euler(0, z.yaw, Mathf.Sin(z.ph * 0.5f) * 5f); z.t.localPosition = z.p; z.hurt = Mathf.Max(0f, z.hurt - dt * 4f); z.t.GetChild(0).localPosition = new Vector3(0, 0, -z.hurt * 0.25f); if (z.bar != null) z.bar.localScale = new Vector3(1.4f * Mathf.Clamp01(z.hp / z.max), 0.1f, 0.05f); }

        // ------------------------------------------------------------------ host: waves, zombies, towers
        void HostTick(float dt)
        {
            int alive = 0; foreach (Zo z in zs) if (!z.dead) alive++; if (!night) { waveT -= dt; if (waveT <= 0f) { wave++; night = true; toSpawn = (int)((7 + wave * 4) * (1f + (pl.Length - 1) * 0.6f)); boss = wave % 5 == 0; Say(boss ? wave + ". GECE · DEV GELİYOR!" : wave + ". GECE"); C.Snd("boom"); } } else { spawnT -= dt; if (toSpawn > 0 && spawnT <= 0f && alive < 46) { spawnT = Mathf.Max(0.22f, 1.3f - wave * 0.07f); int t = 0; float r = UnityEngine.Random.value; if (boss) { t = 4; boss = false; } else if (wave >= 3 && r < 0.12f + wave * 0.012f) t = 1; else if (wave >= 4 && r > 0.93f - wave * 0.006f) t = 2; else if (wave >= 4 && r > 0.82f) t = 3; Vector3 d = Quaternion.Euler(0, UnityEngine.Random.Range(0, 4) * 90 + Rnd(-32, 32), 0) * Vector3.forward * Rnd(38, 47); Zo z = Make(t, d); z.id = ++nid & 0x7fff; toSpawn--; } if (toSpawn <= 0 && alive == 0) { night = false; waveT = 25f; float g = 220 + wave * 60; Pay(g); core = Mathf.Min(coreMax, core + 120f); Say("GECE BİTTİ  +" + (int)g); Wave(wave); } }
            foreach (Zo z in zs)
            {
                if (z.dead) continue; z.atk -= dt; Vector3 tgt = Vector3.zero; float bd = z.p.magnitude - 3.2f, reach = z.type == 4 ? 3.4f : z.type == 2 ? 1.9f : 1.35f; Pl tp = null; St ts = null; foreach (Pl q in pl) { if (!q.on || q.down > 0f) continue; float d = (q.p - z.p).magnitude; if (d < 13f && d < bd) { bd = d; tp = q; tgt = q.p; } } foreach (St s in sts) { if (s.type == 3) { if ((s.p - z.p).sqrMagnitude < 2.6f) { Blast(s.p, 4.5f, 260f, -1); s.hp = 0f; } continue; } float d = (s.p - z.p).magnitude - 0.9f; if (d < 3.4f && d < bd + 1.5f) { bd = d; ts = s; tp = null; tgt = s.p; } }
                Vector3 dir = tgt - z.p; dir.y = 0; dir.Normalize(); Vector3 sep = Vector3.zero; foreach (Zo o in zs) if (o != z && !o.dead) { Vector3 e = z.p - o.p; float m = e.sqrMagnitude; if (m < 1.1f && m > 0.0001f) sep += e / Mathf.Sqrt(m) * (1.05f - Mathf.Sqrt(m)); } if (bd > reach) z.p += (dir * Spd(z.type) * (1f + wave * 0.012f) * (z.hurt > 0.3f && z.type != 4 ? 0.35f : 1f) + sep * 3f) * dt; else if (z.type == 3) { z.fuse += dt; if (z.fuse > 0.5f) { z.hp = 0f; Kill(z, -1); Boom(z.p, 4f); foreach (Pl q in pl) if ((q.p - z.p).magnitude < 4f) Bite(q, 38f); foreach (St s in sts) if ((s.p - z.p).magnitude < 4f) s.hp -= 160f; if (z.p.magnitude < 7f) core -= 60f; } } else if (z.atk <= 0f) { z.atk = z.type == 4 ? 1.7f : 1f; float dm = new[] { 9f, 7f, 22f, 0f, 45f }[z.type] * (1f + wave * 0.04f); if (tp != null) Bite(tp, dm); else if (ts != null) ts.hp -= dm * 2f; else core -= dm; } z.yaw = Mathf.MoveTowardsAngle(z.yaw, Mathf.Atan2(dir.x, dir.z) * 57.3f, dt * 260f); if (z.p.magnitude < 3.3f) z.p = z.p.normalized * 3.3f;
            }
            for (int i = sts.Count - 1; i >= 0; i--) { St s = sts[i]; s.cd -= dt; if (s.hp <= 0f) { if (s.type != 3) Boom(s.p, 1.5f); int id = s.id; UnityEngine.Object.Destroy(s.t.gameObject); sts.RemoveAt(i); Send(w => { w.Write((byte)5); w.Write((short)id); }, true); continue; } if (s.type == 1 || s.type == 2) { float rg = (s.type == 1 ? 21f : 8f) + s.lv * 2f; Zo b = null; float bd = rg; foreach (Zo z in zs) if (!z.dead) { float d = (z.p - s.p).magnitude; if (d < bd) { bd = d; b = z; } } if (b != null) { s.yaw = Mathf.Atan2(b.p.x - s.p.x, b.p.z - s.p.z) * 57.3f; if (s.cd <= 0f) { if (s.type == 1) { s.cd = 0.28f / s.lv; Tracer(s.p + Vector3.up * 1.5f, b.p + Vector3.up * 1.2f, new Color(1f, 0.8f, 0.3f)); Hit(b, 17f, -1); C.Snd("shot", 0.18f, 1.5f); } else { s.cd = 0.12f; foreach (Zo z in zs) if (!z.dead && (z.p - s.p).magnitude < rg && Mathf.Abs(Mathf.DeltaAngle(s.yaw, Mathf.Atan2(z.p.x - s.p.x, z.p.z - s.p.z) * 57.3f)) < 28f) Hit(z, 6.5f * s.lv, -1); } } } } }
            if (core <= 0f) { core = 0f; Over(); } else if (Array.TrueForAll(pl, q => q.down > 0f || !q.on)) Over();
        }
        void Over() { if (!live) return; int w = wave; Send(x => { x.Write((byte)7); x.Write((byte)w); }, true); End(); }
        void Wave(int w) { if (w > Get("best")) Set("best", w); if (w >= 5) C.Trophy("kale5", "5 gece dayandın"); if (w >= 10) C.Trophy("kale10", "10 gece dayandın"); if (online && me == 0) Send(x => { x.Write((byte)8); x.Write((byte)w); }, true); }
        void Pay(float g) { money += g; if (online && me == 0) Send(w => { w.Write((byte)4); w.Write((sbyte)-1); w.Write(g); w.Write(false); }, true); }
        void Bite(Pl q, float d) { if (q == my) Hurt(d); else { int i = Array.IndexOf(pl, q); Send(w => { w.Write((byte)3); w.Write(d); }, true, i); } }
        void Hurt(float d) { if (my.down > 0f) return; my.hp -= d; hurtA = 0.5f; C.Snd("hit", 0.7f, 0.8f); if (my.hp <= 0f) { my.hp = 0f; my.down = 9f; Mid("YERE DÜŞTÜN"); } }
        void Hit(Zo z, float d, int by) { if (z.dead) return; z.hp -= d; z.hurt = 1f; if (z.hp <= 0f) Kill(z, by); }
        void Kill(Zo z, int by) { if (z.dead) return; z.dead = true; z.deadT = 0f; float g = new[] { 22f, 26f, 110f, 35f, 900f }[z.type]; if (by >= 0) { if (by == Mine) { money += g; kills++; } else if (by < pl.Length) Send(w => { w.Write((byte)4); w.Write((sbyte)by); w.Write(g); w.Write(true); }, true, by); } else money += g * 0.4f; if (z.type == 4) { C.Trophy("kaleB", "Dev zombiyi devirdin"); Boom(z.p, 5f); } }
        int Mine { get { return online ? me : 0; } }
        void Blast(Vector3 p, float r, float d, int by) { Boom(p, r); foreach (Zo z in zs) if (!z.dead) { float m = (z.p - p).magnitude; if (m < r + 0.6f) Hit(z, d * Mathf.Lerp(1f, 0.35f, m / r), by); } }
        void Boom(Vector3 p, float r) { C.Snd("boom", 0.7f); shake = Mathf.Max(shake, 0.3f); BoomFx(p, r); if (online && me == 0) Send(w => { w.Write((byte)9); w.Write(p.x); w.Write(p.z); w.Write(r); }); }
        void BoomFx(Vector3 p, float r) { trs.Add(new Tr { t = WpB.Glow(T, PrimitiveType.Sphere, p + Vector3.up, Vector3.one * 0.5f, new Color(1f, 0.5f, 0.1f)).transform, l = 0.3f, grow = true, v = Vector3.one * r * 1.6f }); for (int i = 0; i < 8; i++) trs.Add(new Tr { t = WpB.Glow(T, PrimitiveType.Cube, p + Vector3.up, Vector3.one * 0.2f, new Color(1f, 0.7f, 0.2f)).transform, l = 0.6f, v = new Vector3(Rnd(-8, 8), Rnd(3, 10), Rnd(-8, 8)) }); }
        void Tracer(Vector3 a, Vector3 b, Color c) { Vector3 d = b - a; GameObject g = WpB.Glow(T, PrimitiveType.Cube, (a + b) * 0.5f, new Vector3(0.035f, 0.035f, d.magnitude), c); if (d.sqrMagnitude > 0.01f) g.transform.localRotation = Quaternion.LookRotation(d); trs.Add(new Tr { t = g.transform, l = 0.05f }); }

        void Build(int id, int type, Vector3 p, float y, int lv = 1)
        {
            St s = new St { id = id, type = type, p = p, yaw = y, hp = Sh[type], max = Sh[type], lv = lv }; s.t = WpB.Group(T, "St"); s.t.localPosition = p; Model(s.t, type, out s.head); s.t.localRotation = Quaternion.Euler(0, type == 0 ? y : 0, 0); if (type != 3) s.bar = WpB.Glow(s.t, PrimitiveType.Cube, Vector3.up * (type == 0 ? 1.6f : 2.7f), new Vector3(1.2f, 0.07f, 0.05f), new Color(0.3f, 1f, 0.4f)).transform; sts.Add(s);
        }
        static void Model(Transform t, int type, out Transform head)
        {
            head = null; Color w = new Color(0.45f, 0.3f, 0.18f), m = new Color(0.35f, 0.37f, 0.42f); if (type == 0) { for (int i = 0; i < 5; i++) WpB.Box(t, new Vector3(-1.2f + i * 0.6f, 0.65f, 0), new Vector3(0.5f, 1.3f + i % 2 * 0.15f, 0.25f), w * (0.9f + i % 2 * 0.15f)); WpB.Box(t, new Vector3(0, 0.9f, -0.16f), new Vector3(3, 0.2f, 0.1f), m); } else if (type == 3) { WpB.Cyl(t, Vector3.up * 0.08f, 0.9f, 0.14f, m); WpB.Glow(t, PrimitiveType.Sphere, Vector3.up * 0.18f, Vector3.one * 0.2f, new Color(1f, 0.1f, 0.1f)); } else { WpB.Cyl(t, Vector3.up * 0.6f, 1.2f, 1.2f, m); head = WpB.Group(t, "H"); head.localPosition = Vector3.up * 1.5f; WpB.Box(head, Vector3.zero, new Vector3(0.7f, 0.55f, 0.8f), type == 1 ? new Color(0.25f, 0.45f, 0.3f) : new Color(0.6f, 0.25f, 0.12f)); for (int i = -1; i <= 1; i += 2) WpB.Box(head, new Vector3(i * 0.17f, 0, 0.8f), new Vector3(0.12f, 0.12f, 1f), new Color(0.12f, 0.12f, 0.14f)); if (type == 2) WpB.Glow(head, PrimitiveType.Sphere, new Vector3(0, 0, 1.35f), Vector3.one * 0.34f, new Color(1f, 0.45f, 0.1f)); }
        }

        // ------------------------------------------------------------------ me
        void ShopMenu()
        {
            C.grab = false; Action back = () => { C.Play(); C.grab = true; }; List<object> o = new List<object>(); o.Add("YAPILAR"); o.Add(null); for (int i = 0; i < 4; i++) { int k = i; o.Add(Sn[i] + "  ·  " + Sp[i]); o.Add((Action)(() => { if (money < Sp[k]) { C.Snd("back"); return; } placing = k; back(); })); } o.Add("SİLAHLAR"); o.Add(null); for (int i = 1; i < 5; i++) { int k = i; o.Add(Guns[i].n + (has[i] ? "  ·  sende" : "  ·  " + Guns[i].price)); o.Add((Action)(() => { if (!has[k]) { if (money < Guns[k].price) { C.Snd("back"); return; } money -= Guns[k].price; has[k] = true; C.Snd("coin"); } Use(k); back(); })); } o.Add("KALEYİ ONAR  ·  300"); o.Add((Action)(() => { if (money >= 300 && core < coreMax) { money -= 300; if (Host) core = Mathf.Min(coreMax, core + 250f); else Send(w => w.Write((byte)10), true, 0); C.Snd("ok"); } ShopMenu(); })); C.Menu("DEPO", "Para: " + (int)money + "    Yakındaki tarete E ile bakıp yükseltebilirsin (400)", back, o.ToArray());
        }
        void Use(int g) { if (!has[g]) { C.Snd("back"); return; } gun = g; rel = 0f; Arm(my, g); placing = -1; }
        public override void Tick(float dt)
        {
            if (!live) return; if (midT > 0f) { midT -= dt; if (midT <= 0f) tMid.text = ""; } bool up = my.down <= 0f; yaw += P.look.x * (P.aim ? 0.8f : 1.5f); pitch = Mathf.Clamp(pitch - P.look.y * (P.aim ? 0.7f : 1.2f), -30f, 50f);
            if (Host) HostTick(dt); if (!live) return;
            Quaternion fy = Quaternion.Euler(0, yaw, 0); if (up) { Vector3 f = fy * new Vector3(P.move.x, 0, P.move.y); vel = Vector3.MoveTowards(vel, f * (P.aim ? 3f : P.run ? 7.6f : 5.2f), dt * 45f); if (P.aDown && py <= 0f) vy = 6.5f; vy -= 18f * dt; py = Mathf.Max(0f, py + vy * dt); if (py <= 0f) vy = Mathf.Max(0f, vy); my.p += vel * dt; my.p = Vector3.ClampMagnitude(my.p, 60f); if (my.p.magnitude < 3.2f) my.p = my.p.normalized * 3.2f; foreach (St s in sts) if (s.type != 3) { Vector3 d = my.p - s.p; float m = d.magnitude, rr = s.type == 0 ? 0.9f : 1f; if (m < rr && m > 0.01f) my.p += d / m * (rr - m); } my.hp = Mathf.Min(100f, my.hp + dt * (night ? 1.6f : 9f)); } else { vel = Vector3.zero; my.down -= dt; tTip.text = "Kalkmana " + Mathf.CeilToInt(my.down) + " sn"; if (my.down <= 0f) { my.down = 0f; my.hp = 60f; my.p = fy * Vector3.back * 6f; } if (!online) { } }
            my.yaw = yaw; my.sp = vel.magnitude; cd -= dt; Gun g = Guns[gun];
            if (up)
            {
                if (P.num >= 1 && P.num <= 5) Use(P.num - 1); if (P.wheel != 0f) { int n = gun; for (int i = 0; i < 5; i++) { n = (n + (P.wheel > 0 ? 4 : 1)) % 5; if (has[n]) break; } Use(n); } if (P.yDown && GInput.Mobile) { int n = gun; do n = (n + 1) % 5; while (!has[n]); Use(n); }
                St near = null; foreach (St s in sts) if ((s.type == 1 || s.type == 2) && (s.p - my.p).magnitude < 2.6f) near = s; tTip.text = placing >= 0 ? Sn[placing] + ":  Sol tık koy  ·  Sağ tık vazgeç" : near != null && near.lv < 3 ? "E  taret yükselt (400)" : !night ? "E  depo: yapı ve silah al    ·    sıradaki gece " + Mathf.CeilToInt(Mathf.Max(0, waveT)) + " sn" : "E  depo";
                if (placing >= 0) { Vector3 at = my.p + fy * Vector3.forward * 3.4f; if (ghost == null) { ghost = WpB.Group(T, "Ghost"); Transform h; Model(ghost, placing, out h); } ghost.localPosition = at; ghost.localRotation = fy; bool ok = at.magnitude > 5.5f && at.magnitude < 45f; foreach (St s in sts) if ((s.p - at).magnitude < 1.5f) ok = false; ghost.localScale = Vector3.one * (ok ? 1f : 0.6f); if (P.fireDown && ok) { if (money >= Sp[placing]) { money -= Sp[placing]; int ty = placing; float y = yaw; if (Host) AddSt(ty, at, y); else Send(w => { w.Write((byte)2); w.Write((byte)ty); w.Write(at.x); w.Write(at.z); w.Write(y); }, true, 0); C.Snd("kick"); } if (money < Sp[placing]) Drop(); } if (P.aimDown || P.xDown) Drop(); cd = 0.2f; }
                else
                {
                    if (P.xDown) { if (near != null && near.lv < 3) { if (money >= 400) { money -= 400; int id = near.id; if (Host) Up(id); else Send(w => { w.Write((byte)11); w.Write((short)id); }, true, 0); C.Snd("trophy", 0.5f); } else C.Snd("back"); } else { ShopMenu(); return; } }
                    if (rel > 0f) { rel -= dt; if (rel <= 0f) mag[gun] = g.mag; } else if (mag[gun] <= 0 || Input.GetKeyDown(KeyCode.R) && mag[gun] < g.mag) { rel = g.rel; C.Snd("dig"); if (my.r.Cube != null) my.r.Cube.Play("reload", 1.4f / g.rel); } else if (cd <= 0f && (g.auto ? P.fire : P.fireDown)) Fire(g);
                }
            }
            for (int i = 0; i < pl.Length; i++) { Pl q = pl[i]; if (q != my) { q.p = Vector3.Lerp(q.p, q.np, 1f - Mathf.Exp(-12f * dt)); C.Over(q.tag, T.position + q.p + Vector3.up * 2.3f); } q.shotT -= dt; q.r.transform.localPosition = q.p + (q == my ? Vector3.up * py : Vector3.zero) + (q.down > 0f ? Vector3.up * 0.25f : Vector3.zero); q.r.transform.localRotation = Quaternion.Slerp(q.r.transform.localRotation, Quaternion.Euler(q.down > 0f ? -85f : 0f, q.yaw, 0), dt * 16f); q.r.anim.SetMove(q.sp, q != my || py < 0.05f, false, q.down <= 0f); }
            for (int i = zs.Count - 1; i >= 0; i--) { Zo z = zs[i]; if (z.dead) { z.deadT += dt; z.t.localRotation = Quaternion.Euler(-Mathf.Min(88f, z.deadT * 300f), z.yaw, 0); z.t.localPosition = z.p + Vector3.down * Mathf.Max(0f, z.deadT - 1.6f) * 1.2f + Vector3.up * 0.15f; if (z.deadT > 2.6f) { UnityEngine.Object.Destroy(z.t.gameObject); zs.RemoveAt(i); } continue; } if (!Host) { z.p = Vector3.Lerp(z.p, z.np, 1f - Mathf.Exp(-9f * dt)); z.atk -= dt; z.seen += dt; if (z.seen > 3f) z.dead = true; } Pose(z, Spd(z.type), dt); }
            foreach (St s in sts) { if (s.head != null) s.head.localRotation = Quaternion.Slerp(s.head.localRotation, Quaternion.Euler(0, s.yaw, 0), dt * 12f); if (s.bar != null) { s.bar.localScale = new Vector3(1.2f * Mathf.Clamp01(s.hp / s.max), 0.07f, 0.05f); if (s.bar.gameObject.activeSelf != s.hp < s.max - 1f) s.bar.gameObject.SetActive(s.hp < s.max - 1f); } }
            for (int i = trs.Count - 1; i >= 0; i--) { Tr q = trs[i]; q.l -= dt; if (q.rocket) { Vector3 a = q.t.localPosition; a += q.v * dt; q.t.localPosition = a; bool hit = a.y < 0.2f; foreach (Zo z in zs) if (!z.dead && (z.p + Vector3.up - a).sqrMagnitude < 2.2f) hit = true; if (hit || q.l <= 0f) { if (q.by == Mine) { a.y = 0; if (Host) Blast(a, 6f, Guns[4].dmg, q.by); else Send(w => { w.Write((byte)12); w.Write(a.x); w.Write(a.z); }, true, 0); } q.l = 0f; } } else if (q.grow) q.t.localScale = Vector3.Lerp(q.v, Vector3.one, q.l / 0.3f); else if (q.v != Vector3.zero) { q.v.y -= 20f * dt; q.t.localPosition += q.v * dt; } if (q.l <= 0f) { UnityEngine.Object.Destroy(q.t.gameObject); trs.RemoveAt(i); } }
            shake = Mathf.Max(0f, shake - dt); hurtA = Mathf.Max(0f, hurtA - dt); red.color = new Color(0.8f, 0f, 0f, hurtA * 0.5f + (my.hp < 30f ? 0.12f : 0f)); Vector3 eye = T.position + my.p + Vector3.up * (1.65f + py); Quaternion cr = Quaternion.Euler(pitch, yaw, 0); Vector3 cp = eye + cr * (P.aim ? new Vector3(0.6f, 0.15f, -1.7f) : new Vector3(0.75f, 0.35f, -3.6f)); cp.y = Mathf.Max(T.position.y + 0.4f, cp.y); C.Cam.transform.position = Vector3.Lerp(C.Cam.transform.position, cp, 1f - Mathf.Exp(-28f * dt)) + UnityEngine.Random.insideUnitSphere * shake * 0.2f; C.Cam.transform.rotation = cr; C.Cam.fieldOfView = Mathf.Lerp(C.Cam.fieldOfView, P.aim ? 42f : 64f, dt * 10f);
            int al = 0; foreach (Zo z in zs) if (!z.dead) al++; tW.text = wave == 0 ? "HAZIRLAN" : night ? wave + ". GECE  ·  kalan " + (al + (Host ? toSpawn : remote)) : wave + ". gece bitti"; tK.text = "☠ " + kills; tM.text = "◈ " + (int)money; tH.text = (int)my.hp + ""; hpB.rectTransform.sizeDelta = new Vector2(Mathf.Max(10, 420 * my.hp / 100f), 30); hpB.color = my.hp < 35 ? new Color(1f, 0.3f, 0.25f) : new Color(0.35f, 0.9f, 0.4f); coreB.rectTransform.sizeDelta = new Vector2(Mathf.Max(10, 600 * core / coreMax), 22); tA.text = rel > 0f ? "<size=32>dolduruyor</size>" : mag[gun] + "<size=30> / ∞   " + g.n + "</size>";
            if (online) { sendT -= dt; if (sendT <= 0f) { sendT = 0.07f; Send(w => { w.Write((byte)0); w.Write(my.p.x); w.Write(my.p.z); w.Write(yaw); w.Write(my.sp); w.Write((byte)gun); w.Write(my.down > 0f); }); } if (me == 0) { sendZ -= dt; if (sendZ <= 0f) { sendZ = 0.1f; SendZ(); } } }
        }
        int remote;
        void Drop() { placing = -1; if (ghost != null) UnityEngine.Object.Destroy(ghost.gameObject); ghost = null; }
        void AddSt(int ty, Vector3 at, float y) { int id = ++sid; Build(id, ty, at, y); Send(w => { w.Write((byte)13); w.Write((short)id); w.Write((byte)ty); w.Write(at.x); w.Write(at.z); w.Write(y); w.Write((byte)1); }, true); }
        void Up(int id) { foreach (St s in sts) if (s.id == id && s.lv < 3) { s.lv++; s.max += 150; s.hp = s.max; s.head.localScale = Vector3.one * (1f + (s.lv - 1) * 0.18f); if (online && me == 0) Send(w => { w.Write((byte)11); w.Write((short)id); }, true); } }
        void Fire(Gun g)
        {
            cd = g.rate; mag[gun]--; C.Snd("shot", gun == 1 ? 1f : 0.7f, gun == 1 ? 0.6f : gun == 4 ? 0.5f : gun == 0 ? 1.1f : 1f); pitch -= g.boom ? 2f : gun == 1 ? 1.6f : 0.35f; Vector3 mu = my.p + Quaternion.Euler(0, yaw, 0) * new Vector3(0.3f, 1.35f + py, 0.8f); Vector3 o = T.InverseTransformPoint(C.Cam.transform.position); if (g.boom) { Vector3 d = Quaternion.Euler(pitch, yaw, 0) * Vector3.forward; Rocket(mu, d, Mine); Send(w => { w.Write((byte)14); V(w, mu); V(w, d); }); return; }
            Vector3 end = mu; for (int i = 0; i < g.pel; i++) { float sp = g.spread * (P.aim ? 0.4f : 1f); Vector3 d = Quaternion.Euler(pitch + Rnd(-sp, sp), yaw + Rnd(-sp, sp), 0) * Vector3.forward; float best = 80f; if (d.y < -0.001f) best = Mathf.Min(best, o.y / -d.y); Zo hz = null; bool head = false; foreach (Zo z in zs) { if (z.dead) continue; float s = z.type == 4 ? 3f : z.type == 2 ? 1.65f : 1f; for (int k = 0; k < 2; k++) { Vector3 c = z.p + Vector3.up * (k == 0 ? 1.64f : 0.95f) * s - o; float t = Vector3.Dot(c, d); if (t < 1.5f || t > best) continue; float rr = (k == 0 ? 0.27f : 0.48f) * s; if ((c - d * t).sqrMagnitude < rr * rr) { best = t; hz = z; head = k == 0; } } } end = o + d * best; if (i < 4) Tracer(mu, end, new Color(1f, 0.85f, 0.45f)); if (hz != null) { float dm = g.dmg * (head ? 2.2f : 1f); if (Host) Hit(hz, dm, Mine); else { hz.hurt = 1f; int id = hz.id; Send(w => { w.Write((byte)1); w.Write((short)id); w.Write(dm); }, true, 0); } if (head) C.Snd("coin", 0.25f, 1.4f); } } Vector3 e0 = end; Send(w => { w.Write((byte)15); V(w, mu); V(w, e0); });
        }
        void Rocket(Vector3 a, Vector3 d, int by) { GameObject g = WpB.Glow(T, PrimitiveType.Cube, a, new Vector3(0.16f, 0.16f, 0.7f), new Color(1f, 0.6f, 0.2f)); g.transform.localRotation = Quaternion.LookRotation(d); trs.Add(new Tr { t = g.transform, v = d * 38f, l = 2.5f, rocket = true, by = by }); }
        void SendZ() { List<Zo> l = zs.FindAll(z => !z.dead); int n = l.Count, left = toSpawn; for (int o = 0; o == 0 || o < n; o += 60) { int a = o, c = Mathf.Min(60, n - o); Send(w => { w.Write((byte)16); w.Write(core); w.Write((byte)wave); w.Write(night); w.Write(waveT); w.Write((short)left); w.Write((byte)c); for (int i = 0; i < c; i++) { Zo z = l[a + i]; w.Write((short)z.id); w.Write((byte)z.type); w.Write((short)(z.p.x * 100)); w.Write((short)(z.p.z * 100)); w.Write((short)z.yaw); w.Write((byte)(Mathf.Clamp01(z.hp / z.max) * 255)); w.Write(z.atk > 0.5f); } w.Write((byte)sts.Count); if (sts.Count < 120) foreach (St s in sts) { w.Write((short)s.id); w.Write((byte)(Mathf.Clamp01(s.hp / s.max) * 255)); w.Write((short)s.yaw); } }); } }
        static void V(System.IO.BinaryWriter w, Vector3 a) { w.Write(a.x); w.Write(a.y); w.Write(a.z); } static Vector3 V(System.IO.BinaryReader r) { return new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); }
        void End() { live = false; C.grab = false; Set("kill", Get("kill") + kills); int w = Mathf.Max(0, night ? wave - 1 : wave); if (w > Get("best")) Set("best", w); C.Result(core <= 0f ? "KALE DÜŞTÜ" : "HERKES DÜŞTÜ", w + " gece dayandın    ☠ " + kills, () => Begin(1)); }
        public override void Net(int from, System.IO.BinaryReader r)
        {
            if (!live) return; int k = r.ReadByte(); Pl q = pl[from]; switch (k)
            {
                case 0: q.np = new Vector3(r.ReadSingle(), 0, r.ReadSingle()); q.yaw = r.ReadSingle(); q.sp = r.ReadSingle(); int g = r.ReadByte() % 5; if (g != q.gun) Arm(q, g); q.down = r.ReadBoolean() ? 1f : 0f; break;
                case 1: if (me == 0) { int id = r.ReadInt16(); float d = r.ReadSingle(); foreach (Zo z in zs) if (z.id == id) { Hit(z, d, from); break; } } break;
                case 2: if (me == 0) { int ty = r.ReadByte() % 4; Vector3 at = new Vector3(r.ReadSingle(), 0, r.ReadSingle()); AddSt(ty, at, r.ReadSingle()); } break;
                case 3: if (from == 0) Hurt(r.ReadSingle()); break;
                case 4: if (from == 0) { r.ReadSByte(); money += r.ReadSingle(); if (r.ReadBoolean()) kills++; } break;
                case 5: if (from == 0) { int id = r.ReadInt16(); for (int i = sts.Count - 1; i >= 0; i--) if (sts[i].id == id) { UnityEngine.Object.Destroy(sts[i].t.gameObject); sts.RemoveAt(i); } } break;
                case 6: if (from == 0) Mid(r.ReadString()); break;
                case 7: if (from == 0) { wave = r.ReadByte(); End(); } break;
                case 8: if (from == 0) Wave(r.ReadByte()); break;
                case 9: if (from == 0) { C.Snd("boom", 0.7f); BoomFx(new Vector3(r.ReadSingle(), 0, r.ReadSingle()), r.ReadSingle()); } break;
                case 10: if (me == 0) core = Mathf.Min(coreMax, core + 250f); break;
                case 11: Up(r.ReadInt16()); break;
                case 12: if (me == 0) Blast(new Vector3(r.ReadSingle(), 0, r.ReadSingle()), 6f, Guns[4].dmg, from); break;
                case 13: if (from == 0) { int id = r.ReadInt16(), ty = r.ReadByte(); Vector3 at = new Vector3(r.ReadSingle(), 0, r.ReadSingle()); float y = r.ReadSingle(); Build(id, ty, at, y, r.ReadByte()); } break;
                case 14: Rocket(V(r), V(r), from); break;
                case 15: Tracer(V(r), V(r), new Color(1f, 0.85f, 0.45f)); break;
                case 16: if (from == 0) { core = r.ReadSingle(); wave = r.ReadByte(); night = r.ReadBoolean(); waveT = r.ReadSingle(); remote = r.ReadInt16(); int n = r.ReadByte(); for (int i = 0; i < n; i++) { int id = r.ReadInt16(), ty = r.ReadByte(); Vector3 p = new Vector3(r.ReadInt16() / 100f, 0, r.ReadInt16() / 100f); float y = r.ReadInt16(), hp = r.ReadByte() / 255f; bool at = r.ReadBoolean(); Zo z = zs.Find(a => a.id == id); if (z == null) { z = Make(ty, p); z.id = id; } if (z.dead) continue; z.np = p; z.yaw = y; z.hp = z.max * hp; z.seen = 0f; if (at) z.atk = 0.6f; } int m = r.ReadByte(); if (m < 120) for (int i = 0; i < m; i++) { int id = r.ReadInt16(); float hp = r.ReadByte() / 255f, y = r.ReadInt16(); St s = sts.Find(a => a.id == id); if (s != null) { s.hp = s.max * hp; s.yaw = y; } } foreach (Zo z in zs) if (!z.dead && z.seen > 0.45f) z.dead = true; } break;
            }
        }
        public override void Left(int who) { if (pl != null && pl[who] != null) { pl[who].on = false; pl[who].r.gameObject.SetActive(false); if (pl[who].tag != null) pl[who].tag.text = ""; } }
        public override void Qa(string s) { Begin(int.Parse(s)); has[2] = has[3] = true; Use(3); money = 5000; waveT = 1f; for (int i = 0; i < 3; i++) { AddSt(1, my.p + new Vector3(i * 4 - 4, 0, -6), 0); AddSt(0, my.p + new Vector3(i * 4 - 4, 0, -9), 0); } }
    }

    // ---------------------------------------------------------------------------------- BLOK DİYARI
    public class WpBlok : WpGame
    {
        const int W = 128, H = 56, CS = 16, Sea = 20;
        [Serializable] class Sv { public int seed, tool, made; public bool creative; public float x, y, z, time, hp = 20f; public List<int> inv = new List<int>(), bar = new List<int>(); public string edits = ""; }
        struct Bl { public string n; public int top, side, bot, need; public float hard; public Bl(string a, int t, int s, int b, float h, int nd = 0) { n = a; top = t; side = s; bot = b; hard = h; need = nd; } }
        // tile numbers point into the 8x8 atlas
        static readonly Bl[] Bs = { new Bl("", 0, 0, 0, 0), new Bl("Çimen", 0, 1, 2, 0.7f), new Bl("Toprak", 2, 2, 2, 0.6f), new Bl("Taş", 3, 3, 3, 2.2f), new Bl("Kum", 4, 4, 4, 0.6f), new Bl("Su", 5, 5, 5, 99), new Bl("Kütük", 7, 6, 7, 1.6f), new Bl("Yaprak", 8, 8, 8, 0.25f), new Bl("Tahta", 9, 9, 9, 1.3f), new Bl("Kırık taş", 10, 10, 10, 2f), new Bl("Cam", 11, 11, 11, 0.3f), new Bl("Tuğla", 12, 12, 12, 2f),
            new Bl("Kömür", 13, 13, 13, 2.4f, 1), new Bl("Demir", 14, 14, 14, 2.8f, 2), new Bl("Altın", 15, 15, 15, 3f, 3), new Bl("Elmas", 16, 16, 16, 3.4f, 3), new Bl("Kar", 17, 18, 2, 0.6f), new Bl("Lamba", 19, 19, 19, 0.3f), new Bl("Ana kaya", 20, 20, 20, 999), new Bl("Kırmızı yün", 21, 21, 21, 0.6f), new Bl("Mavi yün", 22, 22, 22, 0.6f), new Bl("Sarı yün", 23, 23, 23, 0.6f), new Bl("Beyaz yün", 24, 24, 24, 0.6f), new Bl("Kitaplık", 9, 25, 9, 1.3f), new Bl("Dinamit", 27, 26, 27, 0.2f), new Bl("Mermer", 28, 28, 28, 2f), new Bl("Siyah yün", 29, 29, 29, 0.6f), new Bl("Yeşil yün", 30, 30, 30, 0.6f), new Bl("Kaktüs", 32, 31, 32, 0.4f) };
        static readonly string[] Tools = { "Yumruk", "Tahta kazma", "Taş kazma", "Demir kazma", "Elmas kazma" };
        byte[] B; readonly int[] hm = new int[W * W]; readonly Dictionary<int, byte> edits = new Dictionary<int, byte>(); readonly List<int> lamps = new List<int>(); readonly MeshFilter[] mesh = new MeshFilter[64]; readonly List<int> dirtyC = new List<int>(); static Texture2D atlas, glowT; static Material mat, water, glass;
        Vector3 p, v; float yaw, pitch, hp = 20f, time = 0.3f, dig, hurt, act, stepT, sendT, hello, saveT, fallY, flyTap, bob, swing, midT; bool ground, fly, creative, live, inWater; int slot, tool, sel, made; int[] inv = new int[40]; int[] bar = new int[9]; int digAt = -1; Transform frame, hand; GameObject handCube; Text tMid, tSel, tInfo; Image hpB, prog; RectTransform barUi; CharacterRig[] men; Vector3[] mp; float[] my; float[] ms; Text[] tags; bool ready; readonly List<int[]> fuses = new List<int[]>(); readonly List<float> fuseT = new List<float>(); readonly List<Mob> mobs = new List<Mob>(); readonly List<KeyValuePair<int, int>> sendQ = new List<KeyValuePair<int, int>>(); int[] snap; float mobT; GameObject sunBall;
        class Mob { public Transform t, a, b; public Vector3 p, v; public bool zombie; public float yaw, hp, walk, hit, atk, ph; }
        public override string[] OnlineModes { get { return new[] { "Yeni dünya · yaratıcı", "Yeni dünya · hayatta kalma", "Kayıtlı 1. dünyam", "Kayıtlı 2. dünyam" }; } }
        string File(int s) { return System.IO.Path.Combine(Application.persistentDataPath, "wpblok_" + C.UserKey + "_" + s + ".json"); }
        Sv Load(int s) { try { return System.IO.File.Exists(File(s)) ? JsonUtility.FromJson<Sv>(System.IO.File.ReadAllText(File(s))) : null; } catch { return null; } }

        public override void Title()
        {
            live = false; Clear(); Seed(UnityEngine.Random.Range(1, 99999)); Sky(0.32f); C.Tune("blok", 15, 74, false); List<object> o = new List<object>(); for (int i = 1; i <= 3; i++) { int k = i; Sv s = Load(i); o.Add("DÜNYA " + i + (s == null ? "  ·  boş, yeni kur" : s.creative ? "  ·  yaratıcı" : "  ·  hayatta kalma")); o.Add((Action)(() => { if (s != null) Enter(k, s); else NewWorld(k); })); } o.Add("ARKADAŞLARLA İNŞA ET"); o.Add((Action)C.OpenRoom); o.Add("DÜNYA SİL"); o.Add((Action)DelMenu); o.Add("KONSOL ANA EKRANI"); o.Add((Action)C.Home); C.Menu("BLOK DİYARI", "Koyduğun blok: " + (int)Get("koy"), C.Home, o.ToArray());
            float a = 40f; C.PageTick(dt => { Mesh1(3, new Vector3(64, 0, 64)); a += dt * 4f; Vector3 c = new Vector3(64, 30, 64); C.Cam.transform.position = T.position + c + Quaternion.Euler(0, a, 0) * new Vector3(0, 30, -64); C.Cam.transform.rotation = Quaternion.LookRotation(T.position + c - C.Cam.transform.position) * Quaternion.Euler(0, -14, 0); C.Cam.fieldOfView = 60f; });
        }
        void DelMenu() { List<object> o = new List<object>(); for (int i = 1; i <= 3; i++) { int k = i; if (Load(i) != null) { o.Add("DÜNYA " + i + " SİL"); o.Add((Action)(() => { try { System.IO.File.Delete(File(k)); } catch { } Title(); })); } } o.Add("VAZGEÇ"); o.Add((Action)Title); C.Menu("DÜNYA SİL", "Silinen dünya geri gelmez", Title, o.ToArray()); }
        void NewWorld(int k) { C.Menu("YENİ DÜNYA", "Yaratıcı: sınırsız blok, uçma.\nHayatta kalma: topla, üret, gece zombilerden korun.", Title, "YARATICI", (Action)(() => Enter(k, New(true))), "HAYATTA KALMA", (Action)(() => Enter(k, New(false))), "GERİ", (Action)Title); }
        static Sv New(bool c) { Sv s = new Sv { seed = UnityEngine.Random.Range(1, 999999), creative = c, time = 0.3f, y = -1 }; return s; }
        void Enter(int k, Sv s)
        {
            slot = k; live = true; ready = true; creative = s.creative; C.Play(); C.grab = true; Clear(); edits.Clear(); if (!string.IsNullOrEmpty(s.edits)) { byte[] d = Convert.FromBase64String(s.edits); for (int i = 0; i + 4 < d.Length; i += 5) edits[BitConverter.ToInt32(d, i)] = d[i + 4]; } Seed(s.seed); seed = s.seed; time = s.time; hp = s.hp; tool = s.tool; made = s.made; inv = new int[40]; for (int i = 0; i < s.inv.Count && i < 40; i++) inv[i] = s.inv[i]; bar = creative ? new[] { 1, 3, 8, 11, 10, 6, 17, 19, 24 } : new int[9]; for (int i = 0; i < s.bar.Count && i < 9; i++) bar[i] = s.bar[i];
            p = s.y > 0 ? new Vector3(s.x, s.y, s.z) : Spawn(); v = Vector3.zero; fly = false; fallY = p.y; Hud(); Mesh1(64, p); mobs.Clear(); Mid(creative ? "YARATICI MOD" : "HAYATTA KAL");
        }
        Vector3 Spawn() { for (int r = 0; r < 40; r++) for (int i = 0; i < 8; i++) { int x = 64 + (int)(Mathf.Cos(i * 0.785f) * r), z = 64 + (int)(Mathf.Sin(i * 0.785f) * r); int y = hm[x + z * W]; if (y >= Sea && y < H - 4 && At(x, y, z) != 7 && At(x, y, z) != 6) return new Vector3(x + 0.5f, y + 1.1f, z + 0.5f); } return new Vector3(64.5f, H - 3, 64.5f); }
        void SaveNow()
        {
            if (!live || slot <= 0 || !ready) return; Sv s = new Sv { seed = seed, creative = creative, x = p.x, y = p.y, z = p.z, time = time, hp = hp, tool = tool, made = made }; s.inv.AddRange(inv); s.bar.AddRange(bar); byte[] d = new byte[edits.Count * 5]; int i = 0; foreach (KeyValuePair<int, byte> e in edits) { BitConverter.GetBytes(e.Key).CopyTo(d, i); d[i + 4] = e.Value; i += 5; } s.edits = Convert.ToBase64String(d); try { System.IO.File.WriteAllText(File(slot), JsonUtility.ToJson(s)); } catch (Exception e) { Debug.LogWarning("[Blok] " + e.Message); }
        }
        public override void Quit() { SaveNow(); }

        public override void OnlineStart()
        {
            int m = int.Parse(mode); men = new CharacterRig[ids.Length]; mp = new Vector3[ids.Length]; my = new float[ids.Length]; ms = new float[ids.Length]; tags = new Text[ids.Length];
            if (me == 0) { Sv s = m >= 2 ? Load(m - 1) : null; if (s == null) { s = New(m != 1); s.seed = seed % 999999 + 1; } Enter(m >= 2 ? m - 1 : 0, s); Men(); }
            else { live = true; ready = false; creative = m != 1; C.Play(); Clear(); tMid = C.Txt(C.Hud, "Dünya alınıyor...", 0, 420, 1920, 120, 70, Color.white, TextAnchor.MiddleCenter); edits.Clear(); }
        }
        void Men() { for (int i = 0; i < ids.Length; i++) if (i != me) { men[i] = WpB.Man(T, CharacterBuilder.RandomStyle(new System.Random(i * 91 + 4)), p); mp[i] = p; tags[i] = C.Txt(C.Hud, names[i], 0, 0, 260, 34, 22, Color.white, TextAnchor.MiddleCenter); } }

        // ------------------------------------------------------------------ the land
        static int Ix(int x, int y, int z) { return x + z * W + y * W * W; }
        int At(int x, int y, int z) { return y < 0 ? 18 : y >= H ? 0 : x < 0 || z < 0 || x >= W || z >= W ? 18 : B[Ix(x, y, z)]; }
        void Seed(int sd)
        {
            B = new byte[W * W * H]; System.Random r = new System.Random(sd); float ox = r.Next(9000), oz = r.Next(9000), o2 = r.Next(9000), o3 = r.Next(9000);
            for (int z = 0; z < W; z++) for (int x = 0; x < W; x++)
            {
                float n = Mathf.PerlinNoise((x + ox) * 0.018f, (z + oz) * 0.018f), n2 = Mathf.PerlinNoise((x + oz) * 0.05f, (z + ox) * 0.05f), n3 = Mathf.PerlinNoise((x + o2) * 0.011f, (z + o3) * 0.011f), m = Mathf.Clamp01((Mathf.PerlinNoise((x + o3) * 0.014f, (z + o2) * 0.014f) - 0.52f) * 3.2f); int h = Mathf.Clamp((int)(13 + n * 15 + n2 * 4 + m * m * 22), 5, H - 10); bool des = n3 > 0.64f, snow = n3 < 0.33f || h > 39;
                for (int y = 0; y <= h; y++) { int b = y == 0 ? 18 : y < h - 3 ? 3 : y < h ? (des ? 4 : 2) : h <= Sea ? 4 : des ? 4 : snow ? 16 : h > 35 ? 3 : 1; if (b == 3) { double q = r.NextDouble(); if (q < 0.016) b = 12; else if (q < 0.026 && y < 30) b = 13; else if (q < 0.031 && y < 16) b = 14; else if (q < 0.034 && y < 10) b = 15; } if (y > 1 && y < h - (h <= Sea + 1 ? 5 : 0)) { float c = (Mathf.PerlinNoise((x + ox) * 0.075f, (y + o2) * 0.11f) + Mathf.PerlinNoise((z + oz) * 0.075f, (y + o3) * 0.11f) + Mathf.PerlinNoise((x + o3) * 0.075f, (z + o2) * 0.075f)) / 3f; if (c > 0.615f) b = 0; } B[Ix(x, y, z)] = (byte)b; } for (int y = h + 1; y <= Sea; y++) B[Ix(x, y, z)] = 5;
            }
            for (int i = 0; i < 260; i++) { int x = r.Next(4, W - 4), z = r.Next(4, W - 4), y = H - 1; while (y > 0 && B[Ix(x, y, z)] == 0) y--; int g = B[Ix(x, y, z)]; if (g == 4 && y > Sea + 1) { if (i % 3 == 0) for (int k = 1; k <= 2 + i % 2; k++) B[Ix(x, y + k, z)] = 28; continue; } if (g != 1 && g != 16 || y > H - 10) continue; int th = r.Next(4, 7); for (int k = 1; k <= th; k++) B[Ix(x, y + k, z)] = 6; for (int dy = th - 2; dy <= th + 1; dy++) { int q = dy >= th ? 1 : 2; for (int a = -q; a <= q; a++) for (int b = -q; b <= q; b++) { if (Mathf.Abs(a) == q && Mathf.Abs(b) == q && (q == 1 && dy > th || r.Next(2) == 0)) continue; int j = Ix(x + a, y + dy, z + b); if (B[j] == 0) B[j] = 7; } } }
            foreach (KeyValuePair<int, byte> e in edits) if (e.Key >= 0 && e.Key < B.Length) B[e.Key] = e.Value; lamps.Clear(); for (int i = 0; i < B.Length; i++) if (B[i] == 17) lamps.Add(i); for (int z = 0; z < W; z++) for (int x = 0; x < W; x++) Col(x, z);
            Mats(); dirtyC.Clear(); for (int i = 0; i < 64; i++) { GameObject g = new GameObject("Chunk"); g.transform.SetParent(T, false); mesh[i] = g.AddComponent<MeshFilter>(); g.AddComponent<MeshRenderer>().sharedMaterials = new[] { mat, water, glass }; dirtyC.Add(i); } for (int i = 0; i < 4; i++) { Vector3 d = Quaternion.Euler(0, i * 90, 0) * Vector3.forward; GameObject g = WpB.Prim(T, PrimitiveType.Cube, new Vector3(64, Sea + 0.3f, 64) + d * 264f, new Vector3(i % 2 == 0 ? 1000 : 400, 1, i % 2 == 0 ? 400 : 128), MaterialLibrary.Cloth(new Color(0.18f, 0.42f, 0.68f))); } sunBall = WpB.Glow(T, PrimitiveType.Cube, Vector3.up * 300, Vector3.one * 26f, new Color(1f, 0.9f, 0.6f));
            for (int i = 0; i < 18; i++) WpB.Box(T, new Vector3(r.Next(-60, 190), 62 + i % 3, r.Next(-60, 190)), new Vector3(r.Next(10, 30), 2f, r.Next(8, 20)), new Color(0.95f, 0.97f, 1f));
        }
        void Col(int x, int z) { int y = H - 1; while (y > 0) { int b = B[Ix(x, y, z)]; if (b != 0 && b != 10) break; y--; } hm[x + z * W] = y; }
        static void Mats()
        {
            if (mat != null) return; const int S = 16, N = 8, L = 5; atlas = new Texture2D(S * N, S * N * L, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, name = "WpAtlas" }; glowT = new Texture2D(S * N, S * N * L, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point }; System.Random r = new System.Random(3); Color[] px = new Color[S * N * S * N];
            Color C3(float a, float b, float c) { return new Color(a, b, c); } void Tile(int t, Func<int, int, Color> f, float noise) { int tx = t % N * S, ty = t / N * S; for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) { float k = 1f + ((float)r.NextDouble() - 0.5f) * noise; Color c = f(x, y) * k; c.a = 1f; px[(ty + y) * S * N + tx + x] = c; } }
            Color gr = C3(0.36f, 0.62f, 0.25f), di = C3(0.48f, 0.34f, 0.22f), st = C3(0.5f, 0.5f, 0.52f), wo = C3(0.68f, 0.5f, 0.3f), sn = C3(0.94f, 0.96f, 1f); Tile(0, (x, y) => gr, 0.3f); Tile(1, (x, y) => y > 12 - (x * 7 % 5) % 3 ? gr : di, 0.28f); Tile(2, (x, y) => di, 0.3f); Tile(3, (x, y) => st * ((x + y * 3) % 11 == 0 ? 0.85f : 1f), 0.16f); Tile(4, (x, y) => C3(0.88f, 0.8f, 0.58f), 0.12f); Tile(5, (x, y) => C3(0.2f, 0.45f, 0.75f), 0.1f); Tile(6, (x, y) => C3(0.4f, 0.28f, 0.17f) * (x % 4 == 0 ? 0.7f : 1f), 0.16f); Tile(7, (x, y) => { float d = Mathf.Max(Mathf.Abs(x - 7.5f), Mathf.Abs(y - 7.5f)); return d > 6.6f ? C3(0.38f, 0.27f, 0.16f) : wo * ((int)d % 3 == 0 ? 0.8f : 1f); }, 0.08f);
            Tile(8, (x, y) => C3(0.22f, 0.48f, 0.17f) * ((x * 5 + y * 3) % 7 < 2 ? 0.55f : 1f), 0.35f); Tile(9, (x, y) => wo * (y % 4 == 0 ? 0.62f : (x + y / 4 * 5) % 16 == 0 ? 0.7f : 1f), 0.1f); Tile(10, (x, y) => st * (((x + y / 5 * 4) % 8 == 0 || y % 5 == 0) ? 0.6f : 1.02f), 0.2f); Tile(11, (x, y) => C3(0.8f, 0.92f, 0.97f), 0f); Tile(12, (x, y) => y % 4 == 0 || (x + y / 4 % 2 * 4) % 8 == 0 ? C3(0.75f, 0.72f, 0.68f) : C3(0.66f, 0.28f, 0.22f), 0.12f);
            Func<int, int, bool> or = (x, y) => (x * 7 + y * 13 + x * y) % 11 < 3 && x > 1 && y > 1 && x < 14 && y < 14; Tile(13, (x, y) => or(x, y) ? C3(0.12f, 0.12f, 0.13f) : st, 0.14f); Tile(14, (x, y) => or(x, y) ? C3(0.85f, 0.65f, 0.5f) : st, 0.14f); Tile(15, (x, y) => or(x, y) ? C3(1f, 0.85f, 0.25f) : st, 0.14f); Tile(16, (x, y) => or(x, y) ? C3(0.4f, 0.95f, 0.95f) : st, 0.14f); Tile(17, (x, y) => sn, 0.05f); Tile(18, (x, y) => y > 11 - x % 3 ? sn : di, 0.15f); Tile(19, (x, y) => x == 0 || y == 0 || x == 15 || y == 15 ? C3(0.4f, 0.28f, 0.14f) : C3(1f, 0.86f, 0.5f), 0.06f); Tile(20, (x, y) => C3(0.2f, 0.2f, 0.22f), 0.7f);
            Color[] wl = { C3(0.78f, 0.2f, 0.2f), C3(0.22f, 0.35f, 0.8f), C3(0.95f, 0.8f, 0.25f), C3(0.92f, 0.92f, 0.92f) }; for (int i = 0; i < 4; i++) { Color q = wl[i]; Tile(21 + i, (x, y) => q * ((x + y) % 4 == 0 ? 0.9f : 1f), 0.08f); } Tile(25, (x, y) => y % 8 == 0 || y % 8 == 7 ? wo : Color.HSVToRGB(x * 0.37f % 1f, 0.6f, x % 3 == 0 ? 0.3f : 0.7f), 0.06f); Tile(26, (x, y) => y > 5 && y < 10 ? C3(0.95f, 0.95f, 0.95f) : C3(0.85f, 0.2f, 0.15f) * (x % 4 == 0 ? 0.75f : 1f), 0.06f); Tile(27, (x, y) => (x % 4 == 1 && y % 4 == 1) ? C3(0.2f, 0.2f, 0.2f) : C3(0.85f, 0.25f, 0.2f), 0.06f); Tile(28, (x, y) => C3(0.88f, 0.88f, 0.9f) * ((x + y * 2) % 13 == 0 ? 0.85f : 1f), 0.04f); Tile(29, (x, y) => C3(0.12f, 0.12f, 0.14f), 0.2f); Tile(30, (x, y) => C3(0.25f, 0.62f, 0.28f) * ((x + y) % 4 == 0 ? 0.9f : 1f), 0.08f); Tile(31, (x, y) => C3(0.28f, 0.55f, 0.25f) * (x % 4 == 1 ? 0.65f : 1f), 0.1f); Tile(32, (x, y) => C3(0.4f, 0.65f, 0.32f), 0.1f);
            float[] br = { 0.16f, 0.36f, 0.66f, 1f, 1f }; Color[] gl = new Color[px.Length]; for (int l = 0; l < L; l++) { Color[] q = new Color[px.Length]; for (int i = 0; i < px.Length; i++) { Color c = px[i] * br[l]; c.a = 1f; q[i] = c; Color e = l == 4 ? px[i] * 0.55f : Color.black; e.a = 1f; gl[i] = e; } atlas.SetPixels(0, l * S * N, S * N, S * N, q); glowT.SetPixels(0, l * S * N, S * N, S * N, gl); } atlas.Apply(); glowT.Apply();
            mat = new Material(MaterialLibrary.Neon(new Color(0.5f, 0.5f, 0.5f), "wpblok")) { name = "WpBlok" }; mat.SetColor("_BaseColor", Color.white); mat.SetTexture("_BaseMap", atlas); mat.SetColor("_EmissionColor", Color.white); mat.SetTexture("_EmissionMap", glowT); mat.SetFloat("_Smoothness", 0.02f); mat.SetFloat("_Metallic", 0f); water = MaterialLibrary.Glass("wpwater", new Color(0.16f, 0.42f, 0.75f, 0.68f), 0.75f); glass = MaterialLibrary.Glass("wpglass", new Color(0.82f, 0.94f, 1f, 0.22f), 0.8f);
        }
        static Rect Uv(int tile, int lev) { const float e = 0.02f / 8f; float s = 1f / 8f, sy = s / 5f; return new Rect(tile % 8 * s + e, lev / 5f + tile / 8 * sy + e / 5f, s - e * 2, sy - e * 0.4f); }
        int Light(int x, int y, int z)
        {
            foreach (int i in lamps) { int lx = i % W, lz = i / W % W, ly = i / (W * W); int d = Mathf.Abs(lx - x) + Mathf.Abs(ly - y) + Mathf.Abs(lz - z); if (d < 9) return 4; } if (x < 0 || z < 0 || x >= W || z >= W || y >= hm[x + z * W]) return 3; for (int r = 1; r <= 6; r++) for (int k = 0; k < r; k++) { if (Op(x + r - k, y, z + k) || Op(x - r + k, y, z - k) || Op(x - k, y, z + r - k) || Op(x + k, y, z - r + k)) return r < 4 ? 2 : 1; } return 0;
        }
        bool Op(int x, int y, int z) { return x < 0 || z < 0 || x >= W || z >= W || y >= hm[x + z * W]; }
        static readonly Vector3[] Fd = { Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
        static readonly Vector3[][] Fv = { new[] { new Vector3(0, 1, 0), new Vector3(0, 1, 1), new Vector3(1, 1, 1), new Vector3(1, 1, 0) }, new[] { new Vector3(0, 0, 1), new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(1, 0, 1) }, new[] { new Vector3(1, 0, 0), new Vector3(1, 1, 0), new Vector3(1, 1, 1), new Vector3(1, 0, 1) }, new[] { new Vector3(0, 0, 1), new Vector3(0, 1, 1), new Vector3(0, 1, 0), new Vector3(0, 0, 0) }, new[] { new Vector3(1, 0, 1), new Vector3(1, 1, 1), new Vector3(0, 1, 1), new Vector3(0, 0, 1) }, new[] { new Vector3(0, 0, 0), new Vector3(0, 1, 0), new Vector3(1, 1, 0), new Vector3(1, 0, 0) } };
        static bool See(int b) { return b == 0 || b == 5 || b == 10; }
        readonly List<Vector3> vs = new List<Vector3>(), ns = new List<Vector3>(); readonly List<Vector2> us = new List<Vector2>(); readonly List<int>[] ts = { new List<int>(), new List<int>(), new List<int>() };
        void Mesh1(int n, Vector3 near)
        {
            while (n-- > 0 && dirtyC.Count > 0)
            {
                int bi = 0; float bd = 1e9f; for (int i = 0; i < dirtyC.Count; i++) { float d = new Vector2(dirtyC[i] % 8 * CS + 8 - near.x, dirtyC[i] / 8 * CS + 8 - near.z).sqrMagnitude; if (d < bd) { bd = d; bi = i; } } int c = dirtyC[bi]; dirtyC.RemoveAt(bi); int cx = c % 8 * CS, cz = c / 8 * CS; vs.Clear(); ns.Clear(); us.Clear(); foreach (List<int> l in ts) l.Clear();
                for (int y = 0; y < H; y++) for (int z = cz; z < cz + CS; z++) for (int x = cx; x < cx + CS; x++)
                {
                    int b = B[Ix(x, y, z)]; if (b == 0) continue; for (int f = 0; f < 6; f++)
                    {
                        Vector3 d = Fd[f]; int nx = x + (int)d.x, ny = y + (int)d.y, nz = z + (int)d.z, o = At(nx, ny, nz); if (!See(o) || o == b) { if (!(b == 5 && f == 0 && o == 0)) if (!(nx < 0 || nz < 0 || nx >= W || nz >= W) || y < Sea || b == 5) continue; } if (b == 5 && o != 0) continue; int i0 = vs.Count; Rect u = Uv(f == 0 ? Bs[b].top : f == 1 ? Bs[b].bot : Bs[b].side, b == 17 ? 4 : Light(nx, ny, nz)); for (int k = 0; k < 4; k++) { Vector3 q = Fv[f][k]; if (b == 5 && q.y > 0.5f && At(x, y + 1, z) != 5) q.y = 0.86f; vs.Add(new Vector3(x, y, z) + q); ns.Add(d); } us.Add(new Vector2(u.xMin, u.yMin)); us.Add(new Vector2(u.xMin, u.yMax)); us.Add(new Vector2(u.xMax, u.yMax)); us.Add(new Vector2(u.xMax, u.yMin)); List<int> t = ts[b == 5 ? 1 : b == 10 ? 2 : 0]; t.Add(i0); t.Add(i0 + 1); t.Add(i0 + 2); t.Add(i0); t.Add(i0 + 2); t.Add(i0 + 3);
                    }
                }
                Mesh m = mesh[c].sharedMesh; if (m == null) { m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; mesh[c].sharedMesh = m; } m.Clear(); m.SetVertices(vs); m.SetNormals(ns); m.SetUVs(0, us); m.subMeshCount = 3; for (int i = 0; i < 3; i++) m.SetTriangles(ts[i], i); m.RecalculateBounds();
            }
        }
        void Dirty(int x, int z, int r) { for (int a = Mathf.Max(0, x - r) / CS; a <= Mathf.Min(W - 1, x + r) / CS; a++) for (int b = Mathf.Max(0, z - r) / CS; b <= Mathf.Min(W - 1, z + r) / CS; b++) { int c = a + b * 8; if (!dirtyC.Contains(c)) dirtyC.Add(c); } }
        void Put(int i, byte b, bool tell)
        {
            if (i < 0 || i >= B.Length) return; byte was = B[i]; if (was == b) return; B[i] = b; edits[i] = b; int x = i % W, z = i / W % W, y = i / (W * W); Col(x, z); if (b == 17) lamps.Add(i); if (was == 17) lamps.Remove(i); Dirty(x, z, b == 17 || was == 17 ? 9 : 1); if (b == 24) { fuses.Add(new[] { i }); fuseT.Add(3f); } if (was != 5 && b == 0) { int[] nb = { i - 1, i + 1, i - W, i + W, i + W * W }; foreach (int n in nb) if (n >= 0 && n < B.Length && B[n] == 5 && y <= Sea) { B[i] = 5; edits[i] = 5; Col(x, z); break; } } if (tell && online) { byte q = B[i]; Send(w => { w.Write((byte)2); w.Write(i); w.Write(q); }, true); }
        }

        // ------------------------------------------------------------------ playing
        void Hud()
        {
            C.ClearHud(); C.Pan(C.Hud, 958, 528, 4, 24, new Color(1, 1, 1, 0.8f), 0f); C.Pan(C.Hud, 948, 538, 24, 4, new Color(1, 1, 1, 0.8f), 0f); prog = C.Pan(C.Hud, 900, 570, 2, 8, Color.white, 0f); tMid = C.Txt(C.Hud, "", 0, 300, 1920, 120, 80, Color.white, TextAnchor.MiddleCenter); tSel = C.Txt(C.Hud, "", 0, 876, 1920, 44, 28, Color.white, TextAnchor.MiddleCenter); tInfo = C.Txt(C.Hud, "", 50, 36, 900, 44, 25, Color.white); barUi = UIFactory.Full(C.Hud, "Bar"); if (!creative) { C.Pan(C.Hud, 582, 852, 320, 20, new Color(0, 0, 0, 0.6f), 3f); hpB = C.Pan(C.Hud, 582, 852, 320, 20, new Color(0.9f, 0.25f, 0.25f), 3f); } else hpB = null;
            frame = WpB.Group(T, "Frame"); Material k = MaterialLibrary.Cloth(new Color(0.04f, 0.04f, 0.04f)); for (int a = -1; a <= 1; a += 2) for (int b = -1; b <= 1; b += 2) { WpB.Prim(frame, PrimitiveType.Cube, new Vector3(0, a, b) * 0.505f, new Vector3(1.02f, 0.018f, 0.018f), k); WpB.Prim(frame, PrimitiveType.Cube, new Vector3(a, 0, b) * 0.505f, new Vector3(0.018f, 1.02f, 0.018f), k); WpB.Prim(frame, PrimitiveType.Cube, new Vector3(a, b, 0) * 0.505f, new Vector3(0.018f, 0.018f, 1.02f), k); } frame.gameObject.SetActive(false); hand = WpB.Group(T, "Hand"); DrawBar();
        }
        void DrawBar()
        {
            if (barUi == null) return; for (int i = barUi.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(barUi.GetChild(i).gameObject); for (int i = 0; i < 9; i++) { float x = 582 + i * 84; C.Pan(barUi, x, 928, 80, 80, i == sel ? new Color(1, 1, 1, 0.75f) : new Color(0, 0, 0, 0.5f), 2f); C.Pan(barUi, x + 5, 933, 70, 70, new Color(0.1f, 0.1f, 0.12f, 0.85f), 2f); int b = bar[i]; if (b > 0) { Icon(barUi, b, x + 14, 942, 52); if (!creative) C.Txt(barUi, inv[b].ToString(), x + 20, 976, 54, 28, 19, Color.white, TextAnchor.MiddleRight); } }
            tSel.text = bar[sel] > 0 ? Bs[bar[sel]].n : creative ? "" : Tools[tool]; if (handCube != null) UnityEngine.Object.Destroy(handCube); if (bar[sel] > 0) { handCube = Cube(hand, bar[sel], 0.34f); } else { handCube = WpB.Box(hand, Vector3.zero, new Vector3(0.16f, 0.16f, 0.5f), new Color(0.75f, 0.55f, 0.42f)); if (tool > 0 && !creative) { Color c = new[] { Color.white, new Color(0.6f, 0.42f, 0.25f), new Color(0.5f, 0.5f, 0.52f), new Color(0.88f, 0.88f, 0.92f), new Color(0.4f, 0.95f, 0.95f) }[tool]; GameObject g = WpB.Box(handCube.transform, new Vector3(0, 1.9f, 0.4f), new Vector3(0.35f, 4.4f, 0.14f), new Color(0.45f, 0.3f, 0.18f)); g = WpB.Box(handCube.transform, new Vector3(0, 4f, 0.4f), new Vector3(0.4f, 0.6f, 1.5f), c); } }
        }
        static void Icon(RectTransform p, int b, float x, float y, float s) { RawImage r = UIFactory.Raw(p, "I", Color.white); r.texture = atlas; r.uvRect = Uv(Bs[b].side, 3); WeeKPlay.At(r.rectTransform, x, y, s, s); }
        static GameObject Cube(Transform p, int b, float s) { List<Vector3> v = new List<Vector3>(); List<int> t = new List<int>(); List<Vector2> uv = new List<Vector2>(); for (int f = 0; f < 6; f++) { Rect u = Uv(f == 0 ? Bs[b].top : f == 1 ? Bs[b].bot : Bs[b].side, 3); int i = v.Count; for (int k = 0; k < 4; k++) v.Add((Fv[f][k] - Vector3.one * 0.5f) * s); uv.Add(new Vector2(u.xMin, u.yMin)); uv.Add(new Vector2(u.xMin, u.yMax)); uv.Add(new Vector2(u.xMax, u.yMax)); uv.Add(new Vector2(u.xMax, u.yMin)); t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 }); } return WpB.Solid(p, "Cube", v, t, uv, mat); }
        void Mid(string s) { tMid.text = s; midT = 2f; }
        void Give(int b, int n) { if (creative || b <= 0) return; inv[b] += n; if (Array.IndexOf(bar, b) < 0) { int e = Array.IndexOf(bar, 0); if (e == sel && e < 8 && bar[e + 1] == 0) e++; if (e >= 0) bar[e] = b; } if (b == 14) C.Trophy("blokG", "Altın buldun"); DrawBar(); }

        void Bag()
        {
            C.grab = false; Action back = () => { C.Play(); C.grab = true; DrawBar(); }; C.Blank("bag", back); RectTransform r = C.PageRoot; C.Pan(r, 260, 90, 1400, 900, new Color(0.05f, 0.06f, 0.09f, 0.95f), 0.8f); C.Txt(r, creative ? "BLOKLAR" : "ÇANTA", 310, 110, 600, 70, 44, Color.white); C.Txt(r, "Seçtiğin blok eldeki yuvaya gelir (" + (sel + 1) + ")", 310, 170, 800, 40, 22, new Color(1, 1, 1, 0.6f)); int n = 0; for (int b = 1; b < Bs.Length; b++) { if (b == 5 || b == 18 || !creative && inv[b] <= 0) continue; int k = b; float x = 310 + n % 9 * 92, y = 220 + n / 9 * 112; n++; C.Tile(r, x, y, 84, 84, () => { bar[sel] = k; back(); }); Icon(r, b, x + 14, y + 8, 56); C.Txt(r, creative ? Bs[b].n : inv[b] + " " + Bs[b].n, x - 4, y + 64, 92, 22, 13, Color.white, TextAnchor.MiddleCenter); }
            C.Tile(r, 310, 880, 240, 70, () => { bar[sel] = 0; back(); }, creative ? "YUVAYI BOŞALT" : "EL BOŞ"); C.Tile(r, 570, 880, 200, 70, back, "KAPAT"); if (creative) { C.Tile(r, 1180, 220, 430, 70, () => { time = time > 0.25f && time < 0.7f ? 0.85f : 0.35f; Bag(); }, "GECE / GÜNDÜZ"); C.Tile(r, 1180, 300, 430, 70, () => { fly = !fly; back(); }, fly ? "UÇMAYI BIRAK" : "UÇ"); return; }
            C.Txt(r, "ÜRET", 1180, 150, 400, 50, 34, Color.white); float cy = 210; void Cr(string nm, int a, int an, int b, int bn, Action go) { bool ok = inv[a] >= an && (b == 0 || inv[b] >= bn); C.Tile(r, 1180, cy, 430, 62, () => { if (!ok) { C.Snd("back"); return; } inv[a] -= an; if (b > 0) inv[b] -= bn; go(); C.Snd("coin"); Bag(); }, "<size=21>" + nm + "</size>\n<size=15>" + an + " " + Bs[a].n + (b > 0 ? " + " + bn + " " + Bs[b].n : "") + "</size>", ok ? new Color(0.2f, 0.55f, 0.3f, 0.8f) : new Color(1, 1, 1, 0.07f)); cy += 70; }
            Cr("4 tahta", 6, 1, 0, 0, () => Give(8, 4)); if (tool < 1) Cr("Tahta kazma", 8, 5, 0, 0, () => tool = 1); else if (tool < 2) Cr("Taş kazma", 9, 5, 8, 2, () => tool = 2); else if (tool < 3) Cr("Demir kazma", 13, 4, 12, 2, () => tool = 3); else if (tool < 4) Cr("Elmas kazma", 15, 3, 8, 2, () => tool = 4); Cr("4 lamba", 12, 1, 8, 1, () => Give(17, 4)); Cr("4 cam", 4, 4, 12, 1, () => Give(10, 4)); Cr("4 tuğla", 9, 4, 12, 1, () => Give(11, 4)); Cr("2 kitaplık", 8, 6, 0, 0, () => Give(23, 2)); Cr("Dinamit", 4, 4, 12, 2, () => Give(24, 1)); Cr("4 mermer", 9, 4, 22, 1, () => Give(25, 4)); C.Txt(r, "Elindeki alet: " + Tools[tool], 1180, cy + 4, 430, 40, 21, new Color(1f, 0.85f, 0.4f));
        }

        bool SolidAt(float x, float y, float z) { int b = At(Mathf.FloorToInt(x), Mathf.FloorToInt(y), Mathf.FloorToInt(z)); return b != 0 && b != 5; }
        bool Hits(Vector3 a, float w, float h) { for (int i = 0; i < 4; i++) for (float y = 0.02f; ; y += 0.85f) { float q = Mathf.Min(y, h); if (SolidAt(a.x + (i % 2 == 0 ? -w : w), a.y + q, a.z + (i < 2 ? -w : w))) return true; if (y >= h) break; } return false; }
        Vector3 Slide(Vector3 a, ref Vector3 vel, float dt, float w, float h, out bool gr)
        {
            gr = false; Vector3 d = vel * dt; int n = Mathf.Max(1, Mathf.CeilToInt(d.magnitude / 0.3f)); d /= n; for (int s = 0; s < n; s++) { Vector3 q = a + new Vector3(d.x, 0, 0); if (!Hits(q, w, h)) a = q; else vel.x = d.x = 0; q = a + new Vector3(0, 0, d.z); if (!Hits(q, w, h)) a = q; else vel.z = d.z = 0; q = a + new Vector3(0, d.y, 0); if (!Hits(q, w, h)) a = q; else { if (d.y < 0) { gr = true; a.y = Mathf.Floor(a.y + 0.02f) + (SolidAt(a.x, a.y - 0.05f, a.z) ? 0f : 0f); if (Hits(a, w, h)) a.y += 1f; } vel.y = d.y = 0; } } return a;
        }
        bool Ray(Vector3 o, Vector3 d, float max, out int x, out int y, out int z, out int px, out int py, out int pz)
        {
            x = px = Mathf.FloorToInt(o.x); y = py = Mathf.FloorToInt(o.y); z = pz = Mathf.FloorToInt(o.z); for (float t = 0; t < max; t += 0.03f) { Vector3 q = o + d * t; int a = Mathf.FloorToInt(q.x), b = Mathf.FloorToInt(q.y), c = Mathf.FloorToInt(q.z); if (a == x && b == y && c == z) continue; px = x; py = y; pz = z; x = a; y = b; z = c; int k = At(x, y, z); if (k != 0 && k != 5) return x >= 0 && z >= 0 && x < W && z < W && y >= 0; } return false;
        }
        void Sky(float t)
        {
            float a = (t - 0.25f) * 360f, s = Mathf.Sin(a * Mathf.Deg2Rad), day = Mathf.Clamp01(s * 3f + 0.35f), dusk = Mathf.Clamp01(1f - Mathf.Abs(s) * 4f); Color h = Color.Lerp(new Color(0.03f, 0.04f, 0.1f), new Color(0.58f, 0.78f, 1f), day); h = Color.Lerp(h, new Color(1f, 0.55f, 0.3f), dusk * 0.5f); if (inWater) h = new Color(0.08f, 0.25f, 0.45f) * (0.3f + day); C.Look(Color.Lerp(new Color(0.14f, 0.17f, 0.3f), new Color(0.75f, 0.83f, 0.95f), day), h, inWater ? 0.07f : 0.009f, Mathf.Lerp(0.12f, 1.35f, day), Color.Lerp(new Color(1f, 0.7f, 0.5f), Color.white, 1f - dusk), new Vector3(s > 0 ? Mathf.Clamp(Mathf.Abs(Mathf.Asin(Mathf.Clamp(s, -1f, 1f))) * 57.3f, 12f, 78f) : 45f, t > 0.5f ? 220f : 40f, 0), Color.Lerp(new Color(0.08f, 0.08f, 0.12f), new Color(0.5f, 0.48f, 0.44f), day)); if (sunBall != null) { Vector3 c = live ? p : new Vector3(64, 20, 64); sunBall.transform.localPosition = c + Quaternion.Euler(0, 40, 0) * new Vector3(0, s, -Mathf.Cos(a * Mathf.Deg2Rad)) * 420f; }
        }
        public override void Tick(float dt)
        {
            if (!live) return; if (!ready) { hello -= dt; if (hello <= 0f) { hello = 1f; Send(w => w.Write((byte)1), true, 0); } return; } if (midT > 0f) { midT -= dt; if (midT <= 0f) tMid.text = ""; } Mesh1(2, p); time = (time + dt / 600f) % 1f; Sky(time); saveT += dt; if (saveT > 45f) { saveT = 0f; SaveNow(); }
            for (int n = 0; n < 4 && sendQ.Count > 0; n++) { KeyValuePair<int, int> q = sendQ[0]; sendQ.RemoveAt(0); int a = q.Value, c = Mathf.Min(900, snap.Length / 2 - a); bool last = a + c >= snap.Length / 2; Send(w => { w.Write((byte)3); w.Write(seed); w.Write(creative); w.Write(time); w.Write(a); w.Write((short)c); w.Write(last); for (int i = 0; i < c; i++) { w.Write(snap[(a + i) * 2]); w.Write((byte)snap[(a + i) * 2 + 1]); } }, true, q.Key); }
            yaw += P.look.x * 1.7f; pitch = Mathf.Clamp(pitch - P.look.y * 1.5f, -88f, 88f); Quaternion fy = Quaternion.Euler(0, yaw, 0); Vector3 f = fy * new Vector3(P.move.x, 0, P.move.y); inWater = At(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y + 1.5f), Mathf.FloorToInt(p.z)) == 5; bool wet = At(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y + 0.5f), Mathf.FloorToInt(p.z)) == 5; flyTap -= dt;
            if (creative && (Input.GetKeyDown(KeyCode.F) || P.yDown || P.aDown && flyTap > 0f)) { fly = !fly; v.y = 0; flyTap = 0f; } else if (P.aDown) flyTap = 0.3f; if (!ready) return;
            float sp = fly ? (P.run ? 16f : 9f) : wet ? 3.2f : P.run ? 6.6f : 4.6f; v.x = Mathf.MoveTowards(v.x, f.x * sp, dt * (ground || fly ? 60f : 22f)); v.z = Mathf.MoveTowards(v.z, f.z * sp, dt * (ground || fly ? 60f : 22f)); if (fly) v.y = Mathf.MoveTowards(v.y, (P.a ? 8f : 0f) - (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C) ? 8f : 0f), dt * 60f); else if (wet) v.y = Mathf.MoveTowards(v.y, P.a ? 4.2f : -2f, dt * 18f); else { if (P.a && ground) { v.y = 8.3f; } v.y = Mathf.Max(-32f, v.y - 25f * dt); }
            bool was = ground; float vy0 = v.y; if (float.IsNaN(p.x)) p = Spawn(); p = Slide(p, ref v, dt, 0.29f, 1.72f, out ground); if (ground || wet || fly) { if (!was && !fly && !creative && fallY - p.y > 4.2f && !wet) Harm((fallY - p.y - 3.2f) * 1.2f); fallY = p.y; } else fallY = Mathf.Max(fallY, p.y); if (p.y < -8f) p = Spawn(); float hs = new Vector2(v.x, v.z).magnitude; if (ground && hs > 1f) { stepT -= dt * hs; if (stepT < 0f) { stepT = 2.3f; C.Snd("dig", 0.2f, 0.8f); } bob += dt * hs * 1.6f; }
            Vector3 eye = p + Vector3.up * (1.6f + Mathf.Sin(bob) * 0.035f); Quaternion cr = Quaternion.Euler(pitch, yaw, 0); C.Cam.transform.position = T.position + eye; C.Cam.transform.rotation = cr; C.Cam.fieldOfView = Mathf.Lerp(C.Cam.fieldOfView, P.run && hs > 5f ? 80f : 72f, dt * 8f);
            swing = Mathf.Max(0f, swing - dt * 4f); hand.localPosition = eye + cr * new Vector3(0.52f, -0.42f + Mathf.Sin(bob) * 0.02f + Mathf.Sin(swing * Mathf.PI) * 0.12f, 0.8f + Mathf.Sin(swing * Mathf.PI) * 0.14f); hand.localRotation = cr * Quaternion.Euler(Mathf.Sin(swing * Mathf.PI) * 50f, 30f, 0);
            if (P.num > 0) { sel = P.num - 1; DrawBar(); } else if (P.wheel != 0f) { sel = (sel + (P.wheel > 0 ? 8 : 1)) % 9; DrawBar(); } if (P.xDown) { Bag(); return; } act -= dt;
            int x, y, z, px, py, pz; Vector3 dir = cr * Vector3.forward; bool h = Ray(eye, dir, 5.5f, out x, out y, out z, out px, out py, out pz); frame.gameObject.SetActive(h); if (h) frame.localPosition = new Vector3(x + 0.5f, y + 0.5f, z + 0.5f); bool place = P.aimDown || P.aim && act <= -0.12f || GInput.Mobile && P.run && act <= 0f;
            if (P.fireDown || P.fire && act <= 0f) { Mob m = null; float md = 3.4f; foreach (Mob q in mobs) { Vector3 c = q.p + Vector3.up * (q.zombie ? 1f : 0.6f) - eye; float t = Vector3.Dot(c, dir); if (t > 0 && t < md && (c - dir * t).magnitude < 0.75f) { md = t; m = q; } } if (m != null) { swing = 1f; act = 0.35f; m.hp -= 3f + tool * 2.5f; m.hit = 0.3f; m.v = new Vector3(dir.x, 0, dir.z).normalized * 6f + Vector3.up * 4f; C.Snd("hit", 0.7f); digAt = -1; h = false; if (m.hp <= 0f) { if (!m.zombie) { Give(22, 2); hp = Mathf.Min(20f, hp + 4f); Mid("+2 yün, biraz et"); } else Set("zom", Get("zom") + 1); UnityEngine.Object.Destroy(m.t.gameObject); mobs.Remove(m); } } }
            if (P.fire && h && act <= 0f) { int i = Ix(x, y, z), b = B[i]; if (digAt != i) { digAt = i; dig = 0f; } bool can = tool >= Bs[b].need; dig += dt / Mathf.Max(0.04f, creative ? 0.04f : Bs[b].hard * (can ? 1f : 2.6f) / (1f + tool * 1.3f)); if (swing <= 0f) { swing = 1f; C.Snd("dig", 0.5f); } if (dig >= 1f && b != 18) { dig = 0f; digAt = -1; act = creative ? 0.2f : 0.05f; C.Snd("kick", 0.4f, 1.6f); Crumbs(new Vector3(x, y, z), b); Put(i, 0, true); if (can) Give(b == 3 ? 9 : b == 1 || b == 16 ? 2 : b == 7 ? (UnityEngine.Random.value < 0.2f ? 27 : 0) : b, 1); int up = At(x, y + 1, z); if (up == 4) Fall(x, y + 1, z); } } else if (!P.fire) { dig = 0f; digAt = -1; }
            if (place && h) { act = 0.13f; int b = bar[sel]; if (b > 0 && (creative || inv[b] > 0) && px >= 0 && pz >= 0 && px < W && pz < W && py >= 0 && py < H - 1 && See(At(px, py, pz)) && At(px, py, pz) != 10) { Bounds bb = new Bounds(new Vector3(px + 0.5f, py + 0.5f, pz + 0.5f), Vector3.one), me1 = new Bounds(p + Vector3.up * 0.87f, new Vector3(0.56f, 1.7f, 0.56f)); if (!bb.Intersects(me1)) { Put(Ix(px, py, pz), (byte)b, true); swing = 1f; C.Snd("kick", 0.4f, 1.2f); made++; float k = Get("koy") + 1; Set("koy", k); if (k >= 100) C.Trophy("blok1", "İlk evin: 100 blok"); if (!creative) { inv[b]--; if (inv[b] <= 0) bar[sel] = 0; } DrawBar(); } } }
            prog.rectTransform.sizeDelta = new Vector2(digAt >= 0 && !creative ? 120 * Mathf.Clamp01(dig) : 0, 8); for (int i = fuses.Count - 1; i >= 0; i--) { fuseT[i] -= dt; if (fuseT[i] <= 0f) { int c = fuses[i][0]; fuses.RemoveAt(i); fuseT.RemoveAt(i); Bang(c); } } for (int i = bits.Count - 1; i >= 0; i--) { Bit q = bits[i]; q.l -= dt; q.v.y -= 18f * dt; q.t.localPosition += q.v * dt; if (q.l <= 0f) { UnityEngine.Object.Destroy(q.t.gameObject); bits.RemoveAt(i); } }
            if (!creative) { hurt -= dt; hp = Mathf.Min(20f, hp + dt * 0.12f); hpB.rectTransform.sizeDelta = new Vector2(Mathf.Max(8, 320 * hp / 20f), 20); } if (!online) Mobs(dt); tInfo.text = (time > 0.25f && time < 0.75f ? "☀ " : "☾ ") + UIFactory.Clock(time * 24f) + (creative ? "    " + (fly ? "uçuyorsun" : "F: uç") + "    E: bloklar" : "    E: çanta ve üretim");
            if (online) { sendT -= dt; if (sendT <= 0f) { sendT = 0.08f; Send(w => { w.Write((byte)0); w.Write(p.x); w.Write(p.y); w.Write(p.z); w.Write(yaw); w.Write(hs); }); } for (int i = 0; i < men.Length; i++) if (men[i] != null) { men[i].transform.localPosition = Vector3.Lerp(men[i].transform.localPosition, mp[i], dt * 12f); men[i].transform.localRotation = Quaternion.Slerp(men[i].transform.localRotation, Quaternion.Euler(0, my[i], 0), dt * 12f); men[i].anim.SetMove(ms[i], true); C.Over(tags[i], men[i].transform.position + Vector3.up * 2.2f); } }
        }
        class Bit { public Transform t; public Vector3 v; public float l; } readonly List<Bit> bits = new List<Bit>();
        void Crumbs(Vector3 a, int b) { for (int i = 0; i < 6; i++) { Transform t = Cube(T, b, 0.13f).transform; t.localPosition = a + new Vector3(Rnd(0.2f, 0.8f), Rnd(0.2f, 0.8f), Rnd(0.2f, 0.8f)); bits.Add(new Bit { t = t, v = new Vector3(Rnd(-2, 2), Rnd(1, 4), Rnd(-2, 2)), l = 0.6f }); } }
        void Fall(int x, int y, int z) { int d = y; while (d > 0 && At(x, d - 1, z) == 0) d--; while (At(x, y, z) == 4 && d < y) { Put(Ix(x, y, z), 0, true); Put(Ix(x, d, z), 4, true); y++; d++; } }
        void Bang(int c) { if (B[c] != 24) return; int x = c % W, z = c / W % W, y = c / (W * W); C.Snd("boom"); Vector3 m = new Vector3(x, y, z); for (int a = -4; a <= 4; a++) for (int b = -4; b <= 4; b++) for (int e = -4; e <= 4; e++) { if (a * a + b * b + e * e > 14 + UnityEngine.Random.Range(0, 4)) continue; int k = At(x + a, y + b, z + e); if (k == 0 || k == 5 || k == 18) continue; int i = Ix(x + a, y + b, z + e); if (k == 24 && i != c) { fuses.Add(new[] { i }); fuseT.Add(0.25f); continue; } if (UnityEngine.Random.value < 0.07f) Crumbs(m + new Vector3(a, b, e), k); Put(i, 0, false); } float d = (p - m).magnitude; if (d < 6f) { v += (p - m).normalized * (14f - d * 2f) + Vector3.up * 4f; Harm(12f - d * 2f); } foreach (Mob q in mobs) if ((q.p - m).magnitude < 6f) q.hp -= 15f; }
        void Harm(float d) { if (creative || d <= 0f || hurt > 0f) return; hurt = 0.5f; hp -= d; C.Snd("hit", 0.8f, 0.8f); if (hp <= 0f) { hp = 20f; p = Spawn(); v = Vector3.zero; fallY = p.y; Mid("ÖLDÜN, EVE DÖNDÜN"); foreach (Mob m in mobs) if (m.t != null) UnityEngine.Object.Destroy(m.t.gameObject); mobs.Clear(); } }

        void Mobs(float dt)
        {
            bool dark = time < 0.22f || time > 0.8f; mobT -= dt; if (mobT <= 0f) { mobT = 2.5f; int s = 0, z = 0; foreach (Mob m in mobs) if (m.zombie) z++; else s++; bool zo = dark && !creative && z < 7; if (zo || s < 6) { float a = Rnd(0, 6.28f), d = Rnd(14, 26); int x = Mathf.Clamp((int)(p.x + Mathf.Cos(a) * d), 2, W - 3), q = Mathf.Clamp((int)(p.z + Mathf.Sin(a) * d), 2, W - 3), y = hm[x + q * W]; int b = At(x, y, q); if (y >= Sea && y < H - 3 && b != 5 && (zo || b == 1) && Light(x, y + 1, q) != 4) Spawn1(zo, new Vector3(x + 0.5f, y + 1.1f, q + 0.5f)); } }
            for (int i = mobs.Count - 1; i >= 0; i--)
            {
                Mob m = mobs[i]; Vector3 to = p - m.p; float d = new Vector2(to.x, to.z).magnitude; if (d > 48f || m.hp <= 0f || m.zombie && !dark && UnityEngine.Random.value < dt * 0.4f) { UnityEngine.Object.Destroy(m.t.gameObject); mobs.RemoveAt(i); continue; } m.hit -= dt; m.atk -= dt; m.walk -= dt; float sp = 0f; if (m.zombie) { if (d < 18f) { m.yaw = Mathf.Atan2(to.x, to.z) * 57.3f; sp = 2.7f; } if (d < 1.2f && Mathf.Abs(to.y) < 1.6f && m.atk <= 0f) { m.atk = 1f; Harm(3f); v += to.normalized * 4f + Vector3.up * 2f; } } else { if (m.walk <= 0f) { m.walk = Rnd(2f, 5f); if (UnityEngine.Random.value < 0.6f) m.yaw = Rnd(0, 360); } sp = m.walk > 2f ? 1.2f : 0f; }
                Vector3 f = Quaternion.Euler(0, m.yaw, 0) * Vector3.forward * sp; if (m.hit <= 0f) { m.v.x = f.x; m.v.z = f.z; } m.v.y -= 24f * dt; bool gr; Vector3 wv = m.v; m.p = Slide(m.p, ref m.v, dt, 0.32f, m.zombie ? 1.7f : 1f, out gr); if (At(Mathf.FloorToInt(m.p.x), Mathf.FloorToInt(m.p.y + 0.4f), Mathf.FloorToInt(m.p.z)) == 5) m.v.y = 2f; else if (gr && sp > 0f && (Mathf.Abs(m.v.x - wv.x) > 0.1f || Mathf.Abs(m.v.z - wv.z) > 0.1f)) m.v.y = 8.2f; if (m.p.y < -5) m.hp = 0f; m.ph += dt * sp * 4f; float s = Mathf.Sin(m.ph) * 32f; m.a.localRotation = Quaternion.Euler(s, 0, 0); m.b.localRotation = Quaternion.Euler(-s, 0, 0); m.t.localPosition = m.p; m.t.localRotation = Quaternion.Slerp(m.t.localRotation, Quaternion.Euler(0, m.yaw, m.hit > 0f ? 14f : 0f), dt * 8f);
            }
        }
        void Spawn1(bool z, Vector3 at)
        {
            Mob m = new Mob { zombie = z, p = at, hp = z ? 12 : 7, yaw = Rnd(0, 360), t = WpB.Group(T, "Mob") }; Transform L(float x, float y, float zz, Vector3 s, Color c, Transform par) { Transform g = WpB.Group(par, "L"); g.localPosition = new Vector3(x, y, zz); WpB.Box(g, Vector3.down * s.y * 0.5f, s, c); return g; } if (z) { Color sk = new Color(0.35f, 0.6f, 0.35f), cl = new Color(0.2f, 0.4f, 0.6f); WpB.Box(m.t, Vector3.up * 1.1f, new Vector3(0.5f, 0.7f, 0.26f), cl); WpB.Box(m.t, Vector3.up * 1.68f, Vector3.one * 0.46f, sk); WpB.Box(m.t, new Vector3(-0.11f, 1.72f, 0.235f), new Vector3(0.1f, 0.06f, 0.02f), Color.black); WpB.Box(m.t, new Vector3(0.11f, 1.72f, 0.235f), new Vector3(0.1f, 0.06f, 0.02f), Color.black); WpB.Box(m.t, new Vector3(-0.35f, 1.34f, 0.3f), new Vector3(0.2f, 0.2f, 0.7f), sk); WpB.Box(m.t, new Vector3(0.35f, 1.34f, 0.3f), new Vector3(0.2f, 0.2f, 0.7f), sk); m.a = L(-0.13f, 0.75f, 0, new Vector3(0.23f, 0.75f, 0.23f), new Color(0.2f, 0.2f, 0.4f), m.t); m.b = L(0.13f, 0.75f, 0, new Vector3(0.23f, 0.75f, 0.23f), new Color(0.2f, 0.2f, 0.4f), m.t); } else { Color w = new Color(0.93f, 0.92f, 0.88f), sk = new Color(0.85f, 0.7f, 0.58f); WpB.Box(m.t, Vector3.up * 0.8f, new Vector3(0.7f, 0.62f, 1.1f), w); WpB.Box(m.t, new Vector3(0, 1.05f, 0.7f), new Vector3(0.36f, 0.38f, 0.42f), sk); WpB.Box(m.t, new Vector3(0, 1.2f, 0.62f), new Vector3(0.42f, 0.2f, 0.34f), w); m.a = WpB.Group(m.t, "A"); m.b = WpB.Group(m.t, "B"); m.a.localPosition = m.b.localPosition = Vector3.up * 0.5f; L(-0.2f, 0, 0.35f, new Vector3(0.18f, 0.5f, 0.18f), sk, m.a); L(0.2f, 0, -0.35f, new Vector3(0.18f, 0.5f, 0.18f), sk, m.a); L(0.2f, 0, 0.35f, new Vector3(0.18f, 0.5f, 0.18f), sk, m.b); L(-0.2f, 0, -0.35f, new Vector3(0.18f, 0.5f, 0.18f), sk, m.b); } m.t.localPosition = at; mobs.Add(m);
        }

        public override void Net(int from, System.IO.BinaryReader r)
        {
            int k = r.ReadByte(); if (k == 0) { if (mp == null) return; mp[from] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); my[from] = r.ReadSingle(); ms[from] = r.ReadSingle(); }
            else if (k == 1 && me == 0 && ready) { sendQ.RemoveAll(q => q.Key == from); snap = new int[edits.Count * 2]; int i = 0; foreach (KeyValuePair<int, byte> e in edits) { snap[i++] = e.Key; snap[i++] = e.Value; } int n = edits.Count; for (int a = 0; a == 0 || a < n; a += 900) sendQ.Add(new KeyValuePair<int, int>(from, a)); }
            else if (k == 2) { int i = r.ReadInt32(); byte b = r.ReadByte(); if (!ready) edits[i] = b; else if (i >= 0 && i < B.Length && b < Bs.Length) Put(i, b, false); }
            else if (k == 3 && from == 0 && !ready) { hello = 6f; int sd = r.ReadInt32(); bool cr = r.ReadBoolean(); float t = r.ReadSingle(); r.ReadInt32(); int c = r.ReadInt16(); bool last = r.ReadBoolean(); for (int i = 0; i < c; i++) { int a = r.ReadInt32(); edits[a] = r.ReadByte(); } if (last) { Sv s = New(cr); s.seed = sd; s.time = t; byte[] d = new byte[edits.Count * 5]; int j = 0; foreach (KeyValuePair<int, byte> e in edits) { BitConverter.GetBytes(e.Key).CopyTo(d, j); d[j + 4] = e.Value; j += 5; } s.edits = Convert.ToBase64String(d); Enter(0, s); Men(); } }
        }
        public override void Left(int who) { if (men != null && men[who] != null) { UnityEngine.Object.Destroy(men[who].gameObject); men[who] = null; tags[who].text = ""; } }
        public override void Qa(string s) { Sv q = New(s != "2"); q.seed = 4242; if (s == "2") q.time = 0.4f; Enter(0, q); pitch = 12f; if (s == "3") { live = true; Bag(); } }
    }

}
