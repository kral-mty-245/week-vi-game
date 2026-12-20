using System.Collections;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// QA/trailer tool: -vcRec=&lt;folder&gt; -vcRecSecs=N -vcRecDelay=N records N seconds as a 30 fps PNG sequence
    /// (Time.captureFramerate keeps it smooth whatever the real frame rate). Optional camera move:
    /// -vcFly=x,y,z:x,y,z (start:end position) with -vcFlyLook=x,y,z:x,y,z (look target start:end),
    /// -vcNoHud hides every canvas. Quits when done.
    /// </summary>
    public class TrailerRecorder : MonoBehaviour
    {
        public static void TryStart()
        {
            if (string.IsNullOrEmpty(Arg("-vcRec"))) return;
            new GameObject("TrailerRecorder").AddComponent<TrailerRecorder>();
        }

        static string Arg(string name)
        {
            foreach (string a in System.Environment.GetCommandLineArgs()) if (a.StartsWith(name + "=")) return a.Substring(name.Length + 1);
            return null;
        }

        static Vector3 V(string s)
        {
            string[] p = s.Split(',');
            System.Globalization.CultureInfo c = System.Globalization.CultureInfo.InvariantCulture;
            return new Vector3(float.Parse(p[0], c), float.Parse(p[1], c), float.Parse(p[2], c));
        }

        IEnumerator Start()
        {
            DontDestroyOnLoad(gameObject);
            string dir = Arg("-vcRec");
            System.IO.Directory.CreateDirectory(dir);
            float secs = 6f, delay = 20f; float.TryParse(Arg("-vcRecSecs") ?? "6", System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out secs);
            float.TryParse(Arg("-vcRecDelay") ?? "20", System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out delay);
            yield return new WaitForSecondsRealtime(delay);
            string rt = Arg("-vcRecTime"); float hour;
            if (rt != null && float.TryParse(rt, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out hour) && GameManager.I != null && GameManager.I.DayNight != null) GameManager.I.DayNight.SetTime(hour);
            string fly = Arg("-vcFly"), look = Arg("-vcFlyLook");
            Vector3 a0 = Vector3.zero, a1 = Vector3.zero, l0 = Vector3.zero, l1 = Vector3.zero;
            if (fly != null)
            {
                string[] f = fly.Split(':'); a0 = V(f[0]); a1 = f.Length > 1 ? V(f[1]) : a0;
                string[] l = (look ?? "0,0,0").Split(':'); l0 = V(l[0]); l1 = l.Length > 1 ? V(l[1]) : l0;
                if (CameraRig.Instance != null) { CameraRig.Instance.SetCinematic(true); CameraRig.Instance.enabled = false; }
            }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-vcNoHud") >= 0)
                foreach (Canvas cv in FindObjectsByType<Canvas>(FindObjectsInactive.Include)) cv.enabled = false;
            int frames = Mathf.RoundToInt(secs * 30f);
            Time.captureFramerate = 30;
            for (int i = 0; i < frames; i++)
            {
                if (fly != null && Camera.main != null)
                {
                    float t = Mathf.SmoothStep(0f, 1f, i / (float)Mathf.Max(1, frames - 1));
                    Camera.main.transform.position = Vector3.Lerp(a0, a1, t);
                    Camera.main.transform.LookAt(Vector3.Lerp(l0, l1, t));
                }
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "f" + i.ToString("0000") + ".png"));
            }
            Time.captureFramerate = 0;
            yield return new WaitForSecondsRealtime(2f);
            Debug.Log("[Rec] done " + frames + " frames -> " + dir);
            Application.Quit();
        }
    }

    // ==================================================================== 7.3.1: the trailer shoot
    /// <summary>
    /// Writes the picture of the game camera (without any screen text) and the sound of the game into an .avi (MJPEG + PCM), 30 fps.
    /// While it runs the camera draws into a texture; a raw image under every canvas shows that texture to the player.
    /// </summary>
    public class FilmRecorder : MonoBehaviour
    {
        public const int W = 1920, H = 1080, Fps = 30;
        public static FilmRecorder I;
        public bool On { get; private set; }
        public float Seconds { get { return On ? Time.realtimeSinceStartup - t0 : 0f; } }
        public int Late; public string Path;

        class Frame { public byte[] px, jpg; public int repeat; public volatile bool done; }
        readonly System.Collections.Generic.Queue<Frame> order = new System.Collections.Generic.Queue<Frame>();
        readonly System.Collections.Generic.Stack<byte[]> pool = new System.Collections.Generic.Stack<byte[]>();
        readonly System.Collections.Generic.Queue<short[]> sound = new System.Collections.Generic.Queue<short[]>();
        readonly System.Collections.Generic.List<uint[]> index = new System.Collections.Generic.List<uint[]>();
        RenderTexture view, small; Camera cam, blank; Canvas screen; UnityEngine.UI.RawImage img; Ear ear;
        System.IO.FileStream file; System.IO.BinaryWriter w; float t0; int slot, frames, rate; long samples, movi; uint maxJpg; bool closing; byte[] last;

        /// <summary>Sits beside the AudioListener and hears the final mix.</summary>
        class Ear : MonoBehaviour
        {
            public FilmRecorder rec;
            void OnAudioFilterRead(float[] d, int ch)
            {
                if (ReferenceEquals(rec, null) || !rec.On || ch < 1) return;
                int n = d.Length / ch; short[] s = new short[n * 2];
                for (int i = 0; i < n; i++) for (int c = 0; c < 2; c++) { float v = d[i * ch + (ch > 1 ? c : 0)]; s[i * 2 + c] = (short)((v > 1f ? 1f : v < -1f ? -1f : v) * 32767f); }
                lock (rec.sound) rec.sound.Enqueue(s);
            }
        }

        public static FilmRecorder Ensure() { if (I == null) { GameObject g = new GameObject("FilmRecorder"); DontDestroyOnLoad(g); I = g.AddComponent<FilmRecorder>(); } return I; }

        public bool Begin(string path)
        {
            if (On || closing) return false;
            Path = path; System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            view = new RenderTexture(Screen.width, Screen.height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); view.Create();
            small = new RenderTexture(W, H, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); small.Create();
            GameObject c = new GameObject("FilmScreen", typeof(Canvas)); DontDestroyOnLoad(c); screen = c.GetComponent<Canvas>(); screen.renderMode = RenderMode.ScreenSpaceOverlay; screen.sortingOrder = -32000;
            GameObject r = new GameObject("View", typeof(RectTransform)); r.transform.SetParent(c.transform, false); img = r.AddComponent<UnityEngine.UI.RawImage>(); img.texture = view; img.raycastTarget = false;
            RectTransform rt = img.rectTransform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            blank = new GameObject("FilmBlank").AddComponent<Camera>(); DontDestroyOnLoad(blank.gameObject); blank.cullingMask = 0; blank.clearFlags = CameraClearFlags.SolidColor; blank.backgroundColor = Color.black; blank.depth = 100f;
            rate = AudioSettings.outputSampleRate; slot = frames = Late = 0; samples = 0; maxJpg = 0; index.Clear(); lock (sound) sound.Clear();
            file = new System.IO.FileStream(path, System.IO.FileMode.Create, System.IO.FileAccess.ReadWrite, System.IO.FileShare.Read, 1 << 20); w = new System.IO.BinaryWriter(file); Header();
            AudioListener l = FindAnyObjectByType<AudioListener>(); if (l != null) { ear = l.gameObject.AddComponent<Ear>(); ear.rec = this; }
            t0 = Time.realtimeSinceStartup; On = true; Attach(); StartCoroutine(Loop()); return true;
        }

        void Attach()
        {
            Camera m = Camera.main; if (m == cam) return;
            if (cam != null && cam.targetTexture == view) cam.targetTexture = null;
            cam = m; if (cam != null) cam.targetTexture = view;
        }
        void LateUpdate() { if (On) Attach(); Drain(); }

        IEnumerator Loop()
        {
            WaitForEndOfFrame end = new WaitForEndOfFrame();
            while (On)
            {
                yield return end; if (!On) break;
                int want = (int)(Seconds * Fps) + 1; if (want <= slot) continue;
                int n = want - slot; slot = want; if (n > 1) Late += n - 1;
                Frame f = new Frame { repeat = n };
                order.Enqueue(f); if (order.Count > 60) { Late++; f.done = true; continue; }   // the encoder is behind: the last picture stays
                Graphics.Blit(view, small);
                UnityEngine.Rendering.AsyncGPUReadback.Request(small, 0, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_SRGB, q =>
                {
                    if (q.hasError) { f.done = true; return; }
                    Unity.Collections.NativeArray<byte> d = q.GetData<byte>(); byte[] b; lock (pool) b = pool.Count > 0 ? pool.Pop() : null;
                    if (b == null || b.Length != d.Length) b = new byte[d.Length]; d.CopyTo(b); f.px = b;
                    System.Threading.ThreadPool.QueueUserWorkItem(_ =>
                    {
                        try { f.jpg = ImageConversion.EncodeArrayToJPG(f.px, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_SRGB, (uint)W, (uint)H, 0, 92); } catch (System.Exception e) { Debug.LogException(e); }
                        lock (pool) pool.Push(f.px); f.px = null; f.done = true;
                    });
                });
            }
        }

        void Drain()
        {
            if (w == null) return;
            while (order.Count > 0 && order.Peek().done)
            {
                Frame f = order.Dequeue(); if (f.jpg != null) last = f.jpg; if (last == null) continue;
                for (int i = 0; i < f.repeat; i++) { Chunk(0x63643030, last, last.Length); frames++; }
                if (last.Length > maxJpg) maxJpg = (uint)last.Length;
            }
            while (true)
            {
                short[] s; lock (sound) { if (sound.Count == 0) break; s = sound.Dequeue(); }
                byte[] b = new byte[s.Length * 2]; System.Buffer.BlockCopy(s, 0, b, 0, b.Length); Chunk(0x62773130, b, b.Length); samples += s.Length / 2;
            }
        }

        void Chunk(uint id, byte[] b, int n) { index.Add(new[] { id, (uint)(file.Position - movi), (uint)n }); w.Write(id); w.Write(n); w.Write(b, 0, n); if ((n & 1) == 1) w.Write((byte)0); }
        void Tag(string s) { for (int i = 0; i < 4; i++) w.Write((byte)s[i]); }
        void Zero(int n) { for (int i = 0; i < n; i++) w.Write(0); }
        void Header()
        {
            const int V = 4 + 64 + 48, A = 4 + 64 + 24;   // the two stream lists
            Tag("RIFF"); w.Write(0); Tag("AVI "); Tag("LIST"); w.Write(4 + 64 + 8 + V + 8 + A); Tag("hdrl");
            Tag("avih"); w.Write(56); w.Write(1000000 / Fps); w.Write(40000000); w.Write(0); w.Write(0x110); w.Write(frames); w.Write(0); w.Write(2); w.Write((int)maxJpg); w.Write(W); w.Write(H); Zero(4);
            Tag("LIST"); w.Write(V); Tag("strl"); Tag("strh"); w.Write(56); Tag("vids"); Tag("MJPG"); Zero(3); w.Write(1); w.Write(Fps); w.Write(0); w.Write(frames); w.Write((int)maxJpg); w.Write(-1); w.Write(0);
            w.Write((short)0); w.Write((short)0); w.Write((short)W); w.Write((short)H);
            Tag("strf"); w.Write(40); w.Write(40); w.Write(W); w.Write(H); w.Write((short)1); w.Write((short)24); Tag("MJPG"); w.Write(W * H * 3); Zero(4);
            Tag("LIST"); w.Write(A); Tag("strl"); Tag("strh"); w.Write(56); Tag("auds"); Zero(4); w.Write(4); w.Write(rate * 4); w.Write(0); w.Write((int)samples); w.Write(rate); w.Write(-1); w.Write(4); Zero(2);
            Tag("strf"); w.Write(16); w.Write((short)1); w.Write((short)2); w.Write(rate); w.Write(rate * 4); w.Write((short)4); w.Write((short)16);
            Tag("LIST"); w.Write(0); movi = file.Position; Tag("movi");
        }

        public void End() { if (On) StartCoroutine(Finish()); }
        IEnumerator Finish()
        {
            float secs = Seconds; On = false; closing = true;
            if (cam != null && cam.targetTexture == view) cam.targetTexture = null; cam = null;
            if (screen != null) Destroy(screen.gameObject); if (blank != null) Destroy(blank.gameObject); if (ear != null) Destroy(ear);
            float t = Time.realtimeSinceStartup; while (order.Count > 0 && Time.realtimeSinceStartup - t < 20f) yield return null;
            Close(); view.Release(); small.Release(); Destroy(view); Destroy(small); closing = false;
            Debug.Log("[Cekim] kayit " + Path + " sn=" + secs.ToString("0.0") + " kare=" + frames + " ses=" + (samples / (float)rate).ToString("0.0") + " tekrar=" + Late);
        }
        void Close()
        {
            if (w == null) return;
            Drain(); long end = file.Position; Tag("idx1"); w.Write(index.Count * 16);
            foreach (uint[] e in index) { w.Write(e[0]); w.Write(0x10); w.Write(e[1]); w.Write(e[2]); }
            long size = file.Position; file.Position = 0; Header(); file.Position = movi - 4; w.Write((int)(end - movi)); file.Position = 4; w.Write((int)(size - 8));
            w.Close(); w = null; file = null; last = null; order.Clear();
        }
        void OnApplicationQuit() { On = false; Close(); }   // a recording that was running stays playable
    }

    /// <summary>
    /// Trailer shoot (-vcCekim, offline only). The game puts the player, the vehicle, the hour and the weather in place and then keeps
    /// its hands off: the player plays. Top of the screen: on the left what happens in the scene, beside it the state of the recording.
    /// F6 record / stop, F7 next scene, F3 previous scene, F10 the same scene again.
    /// </summary>
    public class FilmSet : MonoBehaviour
    {
        class Scene { public string id, text; public float hour; public System.Func<IEnumerator> go; public System.Action roll; }
        readonly System.Collections.Generic.List<Scene> all = new System.Collections.Generic.List<Scene>();
        public static FilmSet I; public static bool Active { get { return I != null; } }
        int at; bool busy, wait = true; float count, saved = -99f; UnityEngine.UI.Text what, state, hint; UnityEngine.UI.Image dot, black; GameObject bar; Vehicle prop;
        const int Solid = ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer));
        static GameManager G { get { return GameManager.I; } }
        static PlayerController P { get { return G.Player; } }

        public static void TryStart()
        {
            if (I != null || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-vcCekim") < 0) return;
            GameObject g = new GameObject("FilmSet"); DontDestroyOnLoad(g); I = g.AddComponent<FilmSet>();
        }
        static string Arg(string k) { foreach (string a in System.Environment.GetCommandLineArgs()) if (a.StartsWith(k)) return a.Substring(k.Length); return null; }

        void Add(string id, float hour, string text, System.Func<IEnumerator> go, System.Action roll = null) { all.Add(new Scene { id = id, hour = hour, text = text, go = go, roll = roll }); }

        void Awake()
        {
            Add("mahalle", 8.5f, "Ortaköy'de karlı sabah: mahallede yürü", () => Ort());
            Add("dukkan", 11f, "Manava gir, alışveriş yap", () => Shop(ShopKind.Greengrocer));
            Add("ekmek", 10.5f, "Teyzeyle konuş [E], ONAYLA, ekmeğini getir", () => Aunt(0));
            Add("terlik", 16f, "Teyzeyle konuş [E], REDDET, terliği ye", () => Aunt(0));
            Add("muge", 15f, "Teyzenin evine çık [E], Müge Abla izleyin", () => Aunt(1));
            Add("kasap", 12f, "Kasaba gir", () => Shop(ShopKind.Butcher));
            Add("cami", 13f, "Camiye gir, içini gez", () => Mosque());
            Add("sahil", 16.2f, "Ortaköy sahilinde yürü, martılar, balık ekmek", () => Shore());
            Add("vapur", 15.8f, "İskeleden vapura bin", () => Pier());
            Add("kopru", 17f, "Köprüden arabayla geç", () => Bridge());
            Add("havalimani", 12f, "Havalimanına gir, uçağa yürü", () => Airport());
            Add("gt", 15.5f, "L.A. GT ile şehirde istediğin gibi sür", () => Car("sport", 30f, 30f, 0f, true));
            Add("gt_icerden", 16f, "[B] birinci şahsa geç ve sür", () => Car("sport", 30f, 60f, 180f, true));
            Add("sahil_yolu", 17.2f, "Karlı sahilde sür", () => Car("super", 600f, -380f, 0f));
            Add("rampa", 16f, "Motosikletle öndeki rampadan atla", () => Car("sportbike", 560f, -225f, 0f));
            Add("lunapark", 20.2f, "Luna Park: dönme dolaba ya da atlıkarıncaya bin", () => La(635f, 100f, 50f));
            Add("ada", 16.5f, "Jet ski ile denizde adaya doğru git", () => Sea("jetski"));
            Add("catalina", 12.5f, "Catalina Adası'nda gez", () => La(G.City.IslandCenter.x, G.City.IslandCenter.z, 0f));
            Add("helikopter", 16.8f, "Helikopterle gökdelenlerin arasından uç", () => Car("helicopter", 640f, -300f, 270f));
            Add("gece", 22.5f, "Gece neon ışıklarda sür", () => Car("coupe", 30f, 30f, 0f, true));
            Add("banka", 14f, "Maskeyi tak, bankaya gir", () => Bank());
            Add("soygun", 14.2f, "Soygun: silahı doğrult, çantaya para doldur", () => Bank());
            Add("catisma", 15f, "Polisle çatış: [B] birinci şahıs, sağ tık nişan", () => Guns("m4", 30f, 60f), () => G.SetWanted(3, false));
            Add("cam", 15.5f, "Arabanın camını kır, lastiğini patlat", () => Target());
            Add("kacis", 16f, "Polisten arabayla kaç", () => Car("super", 30f, 30f, 90f, true), () => G.SetWanted(4, false));
            Add("kaza", 16f, "Hızlan ve çarp, camdan fırla", () => Car("sedan", 30f, 60f, 0f, true));
            Add("sniper", 16f, "Keskin nişancı dürbünüyle bak, ateş et", () => Guns("sniper", 30f, -30f));
            Add("tank", 15f, "Tankla ortalığı dağıt", () => Car("tank", 30f, 60f, 0f, true));
            Add("jet", 16.5f, "Jetle alçaktan uç", () => Car("jet", 615f, -420f, 0f));
            Add("serbest", -1f, "SERBEST ÇEKİM: ne istersen (hikâye, Kaan ve NOMI)", null);
            at = Mathf.Clamp(PlayerPrefs.GetInt("cekim_sahne", 0), 0, all.Count - 1);
            Build(); StartCoroutine(Run());
        }

        // ------------------------------------------------------------------ the screen text
        void Build()
        {
            Canvas c = UIFactory.CreateCanvas("FilmCanvas", 950); DontDestroyOnLoad(c.gameObject); bar = c.gameObject;
            UnityEngine.UI.GraphicRaycaster gr = c.GetComponent<UnityEngine.UI.GraphicRaycaster>(); if (gr != null) gr.enabled = false;
            RectTransform cover = UIFactory.Rect(c.transform, "Cover", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); black = cover.gameObject.AddComponent<UnityEngine.UI.Image>(); black.color = Color.black; black.raycastTarget = false;
            RectTransform b = UIFactory.Place(c.transform, "Bar", new Vector2(0.5f, 1f), new Vector2(0f, -92f), new Vector2(1180f, 62f)); UIFactory.Panel(b, "Bg", new Color(0f, 0f, 0f, 0.72f), 14);
            what = UIFactory.Label(UIFactory.Rect(b, "W", Vector2.zero, new Vector2(0.66f, 1f), new Vector2(20f, 0f), Vector2.zero), "T", "", 22, Color.white, TextAnchor.MiddleLeft);
            RectTransform d = UIFactory.Rect(b, "Dot", new Vector2(0.68f, 0.5f), new Vector2(0.68f, 0.5f), new Vector2(-10f, -10f), new Vector2(10f, 10f)); dot = d.gameObject.AddComponent<UnityEngine.UI.Image>(); dot.raycastTarget = false;
            state = UIFactory.Label(UIFactory.Rect(b, "S", new Vector2(0.7f, 0f), Vector2.one, Vector2.zero, new Vector2(-12f, 0f)), "T", "", 24, Color.white, TextAnchor.MiddleLeft);
            hint = UIFactory.Label(UIFactory.Place(c.transform, "Hint", new Vector2(0.5f, 1f), new Vector2(0f, -160f), new Vector2(1180f, 28f)), "T", "", 16, new Color(1f, 1f, 1f, 0.8f), TextAnchor.MiddleCenter);
        }

        static bool Rec { get { return FilmRecorder.I != null && FilmRecorder.I.On; } }

        void Draw()
        {
            if (G == null) return; bar.SetActive(G.Phase != GamePhase.Menu && G.Phase != GamePhase.Boot && G.Phase != GamePhase.Loading);
            // the teleport itself stays hidden: black until the scene stands
            bool hide = (wait && !StoryMode.On && G.Phase == GamePhase.Playing) || busy; Color k = black.color; k.a = hide ? 1f : Mathf.MoveTowards(k.a, 0f, Time.unscaledDeltaTime * 2.5f); black.color = k; black.enabled = k.a > 0f;
            what.text = "<b>SAHNE " + (at + 1) + "/" + all.Count + "</b>  ·  " + all[at].text; Color c = Rec ? new Color(1f, 0.16f, 0.16f) : new Color(1f, 0.78f, 0.2f);
            if (Rec) { int s = (int)FilmRecorder.I.Seconds; state.text = "<b>KAYIT AÇIK</b>  " + s / 60 + ":" + (s % 60).ToString("00"); }
            else if (black.color.a > 0.5f) state.text = "<b>SAHNE KURULUYOR...</b>";
            else if (count > 0f) state.text = "<b>KAYIT BAŞLIYOR  " + Mathf.CeilToInt(count) + "</b>";
            else if (Time.unscaledTime - saved < 3f) { state.text = "<b>KAYDEDİLDİ</b>"; c = new Color(0.3f, 0.9f, 0.5f); }
            else state.text = "<b>KAYIT BAŞLAYACAK</b>";
            state.color = c; if (Rec && Mathf.Repeat(Time.unscaledTime, 1f) > 0.6f) c.a = 0.25f; dot.color = c;
            hint.text = Rec ? "F6 kaydı bitir" : "F6 kaydı başlat   ·   F7 sonraki sahne   ·   F3 önceki sahne   ·   F10 sahneyi baştan kur";
        }

        // ------------------------------------------------------------------ keys
        IEnumerator Run()
        {
            while (G == null || G.Player == null || G.Phase != GamePhase.Playing || G.InCutscene) yield return null;
            yield return new WaitForSeconds(1.5f); wait = false;
            string qa = Arg("-vcCekimQa="); if (qa != null) { yield return Qa(qa); yield break; }
            if (!StoryMode.On) yield return Setup();
        }

        void Update()
        {
            Draw(); if (wait || G == null) return;
            if (G.OnlineMode) { if (Rec) FilmRecorder.I.End(); I = null; Destroy(bar); Destroy(gameObject); return; }
            AudioManager au = AudioManager.I; if (au != null && !au.RadioMuted) au.RadioOff();   // the trailer gets its own music
            if (Rec && FilmRecorder.I.Seconds > 100f) { Stop(); return; }
            if (count > 0f) { count -= Time.unscaledDeltaTime; if (count <= 0f) { count = 0f; Roll(); } return; }
            if (GInput.GetKeyDown(KeyCode.F6)) { if (Rec) Stop(); else if (!busy) count = 3f; return; }
            if (Rec || busy) return;
            if (GInput.GetKeyDown(KeyCode.F7)) Go(1); else if (GInput.GetKeyDown(KeyCode.F3)) Go(-1); else if (GInput.GetKeyDown(KeyCode.F10)) Go(0);
        }

        void Go(int d) { at = (at + d + all.Count) % all.Count; PlayerPrefs.SetInt("cekim_sahne", at); PlayerPrefs.Save(); if (!StoryMode.On) StartCoroutine(Setup()); }
        void Roll()
        {
            string dir = System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyVideos), "WeeK VII Fragman");
            if (FilmRecorder.Ensure().Begin(System.IO.Path.Combine(dir, (at + 1).ToString("00") + "_" + all[at].id + "_" + System.DateTime.Now.ToString("HHmmss") + ".avi")) && all[at].roll != null && !StoryMode.On) all[at].roll();
        }
        void Stop() { FilmRecorder.I.End(); saved = Time.unscaledTime; }

        // ------------------------------------------------------------------ putting a scene in place
        IEnumerator Setup()
        {
            busy = true; Scene s = all[at]; float t = Time.unscaledTime;
            while (G.Phase != GamePhase.Playing && Time.unscaledTime - t < 20f) yield return null;
            if (s.go != null)
            {
                for (t = Time.unscaledTime + 9f; P.Flying && Time.unscaledTime < t;) yield return null;   // still rolling on the ground after a crash
                if (G.IsModalOpen) G.CloseModal(); Waypoint.Clear(); G.ClearWanted(); G.HealPlayer(100); G.HealPlayer(100, true); P.ForceExitVehicle();
                if (InteriorManager.I != null && InteriorManager.I.Inside) { InteriorManager.I.ForceLeave(); yield return null; }
                if (prop != null) { Destroy(prop.gameObject); prop = null; }
                if (P.Combat != null) P.Combat.Equip("fist");
                if (G.DayNight != null) G.DayNight.SetTime(s.hour); if (G.Weather != null) G.Weather.Force(WeatherSystem.Winter ? WeatherType.Snow : WeatherType.Clear);
                yield return s.go(); G.LastSafePosition = P.transform.position; if (P.Cam != null) P.Cam.SnapBehind();
                yield return new WaitForSeconds(0.6f);
            }
            busy = false;
        }

        IEnumerator La(float x, float z, float yaw)
        {
            if (OrtakoyMap.GameMode) { OrtakoyMap.ToLosAngeles(); yield return null; yield return null; }
            Cheats.TeleportTo(new Vector3(x, 0f, z), yaw); yield return new WaitForSeconds(0.4f);
        }
        IEnumerator Ort()
        {
            if (OrtakoyMap.PlayerInside && OrtakoyMap.GameMode) P.Teleport(OrtakoyMap.SpawnPoint, 126f); else { OrtakoyMap.Activate(true); yield return new WaitForSeconds(0.5f); }
            yield return new WaitForSeconds(0.5f);
        }
        IEnumerator Put(Vector3 p, float yaw)
        {
            RaycastHit h; if (Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out h, 20f, Solid, QueryTriggerInteraction.Ignore)) p = h.point + Vector3.up * 0.3f;
            P.Teleport(p, yaw); yield return new WaitForSeconds(0.5f);
        }
        static float Yaw(Vector3 d) { return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; }
        IEnumerator Face(ShopInstance s, float back)
        {
            Vector3 d = s.center - s.entrance; d.y = 0f; d = d.sqrMagnitude < 0.2f ? Vector3.forward : d.normalized; yield return Put(s.entrance - d * back, Yaw(d));
        }
        IEnumerator Shop(ShopKind k)
        {
            yield return Ort(); ShopInstance s = OrtakoyMap.I.shops.Find(q => q.kind == k);
            if (s == null) { Debug.Log("[Cekim] dukkan yok " + k); yield break; } yield return Face(s, 5f);
        }
        IEnumerator Shore() { yield return Ort(); yield return Put(OrtakoyMap.At(336f, -396f), 151f); }
        IEnumerator Mosque()
        {
            yield return Ort(); ShopInstance s = OrtakoyMap.I.MapPlaces.Find(q => q.name.StartsWith("Teşrifatçı")); if (s == null) { Debug.Log("[Cekim] cami yok"); yield break; }
            Vector3 d = new Vector3(0.555f, 0f, -0.832f); yield return Put(s.entrance, Yaw(d));   // towards the mihrab: the front door
        }
        IEnumerator Pier()
        {
            yield return Ort(); Ferry f = Ferry.InOrtakoy; if (f == null) { Debug.Log("[Cekim] vapur yok"); yield break; }
            Vector3 d = f.transform.right * -1f; yield return Put(f.Pier - d * 4f, Yaw(d));
        }
        IEnumerator Airport() { yield return Ort(); float yaw; Vector3 p = OrtakoyMap.AirportDoor(out yaw); yield return Put(p, yaw); }
        IEnumerator Aunt(int mode) { yield return Ort(); if (Neighbours.I != null) yield return Neighbours.I.Film(mode); }
        IEnumerator Bridge()
        {
            yield return Ort(); Vector3 p; float yaw; if (!OrtakoyMap.I.BridgeStart(out p, out yaw)) yield break;
            P.Teleport(p + Vector3.up * 0.5f, yaw); yield return new WaitForSeconds(0.3f); Sit(VehicleFactory.Spawn("sport", p + Vector3.up * 0.6f, yaw, false, false));
        }
        void Sit(Vehicle v) { prop = v; if (v != null) P.EnterVehicle(v); }
        IEnumerator Car(string id, float x, float z, float yaw, bool street = false)
        {
            yield return La(x, z, yaw); Vector3 p = P.transform.position, lane, dir;
            if (street && CityGenerator.LaneNear(p, Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, out lane, out dir)) { yaw = Yaw(dir); yield return Put(lane, yaw); p = P.transform.position; } Sit(VehicleFactory.Spawn(id, p + Vector3.up * 0.4f, yaw, false, false));
        }
        IEnumerator Sea(string id)
        {
            yield return La(690f, -200f, 90f); Vector3 p = new Vector3(820f, 0.4f, -120f); P.Teleport(p + Vector3.up, 90f); Sit(VehicleFactory.Spawn(id, p, 90f, false, false));
        }
        IEnumerator Bank()
        {
            yield return La(30f, 30f, 0f); ShopInstance s = G.City.ShopOfKind(ShopKind.Bank); if (s != null) yield return Face(s, 7f);
            if (P.Combat != null) { P.Combat.AddWeapon("m4", 300, false); P.Combat.AddWeapon("pistol", 120, true); }
        }
        IEnumerator Guns(string id, float x, float z) { yield return La(x, z, 0f); if (P.Combat != null) P.Combat.AddWeapon(id, 300, true); }
        IEnumerator Target()
        {
            yield return Guns("pistol", 30f, 60f); Transform t = P.transform; prop = VehicleFactory.Spawn("sedan", t.position + t.forward * 8f + Vector3.up * 0.3f, t.eulerAngles.y + 65f, true, false);
        }

        // ------------------------------------------------------------------ bird's-eye shots
        static Vector3 V3(string s) { string[] c = s.Split(','); System.Globalization.CultureInfo k = System.Globalization.CultureInfo.InvariantCulture; return new Vector3(float.Parse(c[0], k), float.Parse(c[1], k), float.Parse(c[2], k)); }
        static Vector3 Along(Vector3[] p, float t)
        {
            if (p.Length == 1) return p[0]; float f = Mathf.Clamp01(t) * (p.Length - 1); int i = Mathf.Min((int)f, p.Length - 2); f -= i;
            Vector3 b = p[i], c = p[i + 1], a = i > 0 ? p[i - 1] : 2f * b - c, d = i + 2 < p.Length ? p[i + 2] : 2f * c - b;
            return 0.5f * (2f * b + (c - a) * f + (2f * a - 5f * b + 4f * c - d) * f * f + (3f * b - a - 3f * c + d) * f * f * f);
        }
        /// <summary>
        /// -vcDrone=file, one shot a line: name|L or O (map)|hour|seconds|x,y,z of the player|x,y,z x,y,z ... (flight)|x,y,z ... (what it looks at). Ortaköy points leave the map offset out.
        /// "name|L|map|x0,z0,x1,z1,step" writes the height of everything on a grid instead. -vcDroneStep=N keeps every Nth picture only.
        /// </summary>
        IEnumerator Drone(string file, string dir)
        {
            int step = 1; int.TryParse(Arg("-vcDroneStep=") ?? "1", out step); step = Mathf.Max(1, step); System.Globalization.CultureInfo k = System.Globalization.CultureInfo.InvariantCulture;
            RenderTexture rt = new RenderTexture(FilmRecorder.W, FilmRecorder.H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); rt.Create(); Texture2D tex = new Texture2D(FilmRecorder.W, FilmRecorder.H, TextureFormat.RGB24, false);
            foreach (string raw in System.IO.File.ReadAllLines(file))
            {
                string[] f = raw.Trim().Split('|'); if (f.Length < 4 || raw.StartsWith("#")) continue; Vector3 o = f[1] == "O" ? OrtakoyMap.Offset : Vector3.zero; busy = true;
                if (f[1] == "O") yield return Ort(); else yield return La(30f, 30f, 0f);
                if (f[2] == "map")
                {
                    string[] g = f[3].Split(','); float x0 = float.Parse(g[0], k), z0 = float.Parse(g[1], k), x1 = float.Parse(g[2], k), z1 = float.Parse(g[3], k), st = float.Parse(g[4], k); System.Text.StringBuilder sb = new System.Text.StringBuilder(); RaycastHit h;
                    for (float z = z0; z <= z1; z += st) { for (float x = x0; x <= x1; x += st) sb.Append(Physics.Raycast(o + new Vector3(x, 900f, z), Vector3.down, out h, 1200f, Solid, QueryTriggerInteraction.Ignore) ? Mathf.RoundToInt(h.point.y - o.y) : -99).Append(' '); sb.Append('\n'); }
                    System.IO.File.WriteAllText(System.IO.Path.Combine(dir, f[0] + ".txt"), sb.ToString()); Debug.Log("[Cekim] harita " + f[0]); continue;
                }
                G.DayNight.SetTime(float.Parse(f[2], k)); G.Weather.Force(WeatherSystem.Winter ? WeatherType.Snow : WeatherType.Clear); yield return Put(o + V3(f[4]), 0f);
                string[] a = f[5].Split(' '), b = f[6].Split(' '); Vector3[] pa = new Vector3[a.Length], pb = new Vector3[b.Length]; for (int i = 0; i < a.Length; i++) pa[i] = o + V3(a[i]); for (int i = 0; i < b.Length; i++) pb[i] = o + V3(b[i]);
                float[] len = new float[401]; for (int i = 1; i <= 400; i++) len[i] = len[i - 1] + Vector3.Distance(Along(pa, (i - 1) / 400f), Along(pa, i / 400f));
                CameraRig rig = CameraRig.Instance; Camera cam = rig.Cam; rig.SetCinematic(true); rig.enabled = false; foreach (Renderer q in P.GetComponentsInChildren<Renderer>()) q.forceRenderingOff = true;
                float lod = QualitySettings.lodBias; QualitySettings.lodBias = 6f; RenderTexture old = cam.targetTexture; cam.targetTexture = rt; float fov = cam.fieldOfView; cam.fieldOfView = 58f;
                string to = System.IO.Path.Combine(dir, f[0]); System.IO.Directory.CreateDirectory(to); int n = Mathf.RoundToInt(float.Parse(f[3], k) * 30f), hits = 0, at2 = 0; string where = ""; Time.captureFramerate = 30;
                for (int i = -60; i < n; i++)   // the first two seconds only warm up people, traffic and shadows
                {
                    float u = Mathf.Clamp01(i / (float)Mathf.Max(1, n - 1)), s = u * len[400]; if (i <= 0) at2 = 0; while (at2 < 399 && len[at2 + 1] < s) at2++;
                    float t = len[400] < 0.01f ? u : (at2 + Mathf.InverseLerp(len[at2], len[at2 + 1], s)) / 400f; Vector3 pos = Along(pa, t); cam.layerCullDistances = new float[32];
                    cam.transform.position = pos; cam.transform.rotation = Quaternion.LookRotation(Along(pb, t) - pos);
                    yield return new WaitForEndOfFrame(); if (i < 0) continue; if (Physics.CheckSphere(pos, 3f, Solid, QueryTriggerInteraction.Ignore)) { hits++; if (where.Length < 60) where += " " + i; }
                    if (i % step != 0) continue; RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); RenderTexture.active = null; System.IO.File.WriteAllBytes(System.IO.Path.Combine(to, i.ToString("0000") + ".jpg"), tex.EncodeToJPG(94));
                }
                Time.captureFramerate = 0; cam.targetTexture = old; cam.fieldOfView = fov; QualitySettings.lodBias = lod; rig.enabled = true; rig.SetCinematic(false);
                Debug.Log("[Cekim] drone " + f[0] + " kare=" + n + " yol=" + len[400].ToString("0") + " m carpma=" + hits + where);
            }
            Debug.Log("[Cekim] DONE"); Application.Quit();
        }

        // ------------------------------------------------------------------ QA: every scene once, one real recording
        IEnumerator Qa(string dir)
        {
            System.IO.Directory.CreateDirectory(dir); string only = Arg("-vcCekimOnly="), drone = Arg("-vcDrone="); if (drone != null) { yield return Drone(drone, dir); yield break; }
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].go == null || only != null && ("," + only + ",").IndexOf("," + all[i].id + ",") < 0) continue;
                at = i; yield return Setup(); yield return new WaitForSeconds(2f); bool film = all[i].id == "gt" || all[i].id == only;
                Debug.Log("[Cekim] " + (i + 1) + " " + all[i].id + " pos=" + P.transform.position + " arac=" + (P.CurrentVehicle != null ? P.CurrentVehicle.name : "-") + " evre=" + G.Phase + " ortakoy=" + OrtakoyMap.GameMode);
                if (film) { FilmRecorder.Ensure().Begin(System.IO.Path.Combine(dir, "deneme.avi")); Vehicle.QaThrottle = P.CurrentVehicle != null ? 0.7f : 0f; yield return new WaitForSecondsRealtime(4f); }
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "c_" + all[i].id + ".png")); yield return new WaitForSecondsRealtime(0.4f);
                if (film) { yield return new WaitForSecondsRealtime(3.6f); Vehicle.QaThrottle = 0f; FilmRecorder.I.End(); yield return new WaitForSecondsRealtime(2f); }
            }
            Debug.Log("[Cekim] DONE"); Application.Quit();
        }
    }
}
