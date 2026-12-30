using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>7.11: the small games of the city share one bar on the screen: press [E] while the needle is in the bright part.</summary>
    public static class Mini
    {
        static GameObject ui; static Text title, line, side; static RectTransform bar, zone, needle; static readonly List<RectTransform> notes = new List<RectTransform>(); const float W = 640f;
        /// <summary>How the last round went: 1 = the very middle, 0 = the edge, below 0 = missed.</summary>
        public static float Hit; public static bool Left; public static bool Qa;
        static void Ui()
        {
            if (ui != null) return; ui = new GameObject("KucukOyun"); UnityEngine.Object.DontDestroyOnLoad(ui); Canvas c = ui.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 44; CanvasScaler s = ui.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920f, 1080f); s.matchWidthOrHeight = 0.5f;
            RectTransform p = UIFactory.Place(ui.transform, "Kart", new Vector2(0.5f, 0f), new Vector2(0f, 250f), new Vector2(760f, 150f)); Tabela.Board(p, "Z", Tabela.Navy, false); title = Tabela.Txt(p, "", 32, Tabela.YellowC, TextAnchor.UpperLeft); Tabela.Fit(Tabela.Box(title), 28f, 12f, 28f, 12f); side = Tabela.Txt(p, "", 30, Color.white, TextAnchor.UpperRight); Tabela.Fit(Tabela.Box(side), 28f, 12f, 28f, 12f);
            line = UIFactory.Label(p, "S", "", 22, Tabela.Soft, TextAnchor.LowerLeft); Tabela.Fit(line.rectTransform, 28f, 14f, 28f, 12f); bar = UIFactory.Place(p, "Cubuk", new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(W, 30f)); Image b = UIFactory.Img(bar, "Zemin", UIFactory.White, new Color(0.02f, 0.04f, 0.08f, 0.95f)); b.raycastTarget = false;
            Image z = UIFactory.Img(bar, "Bolge", UIFactory.White, new Color(1f, 0.76f, 0.1f, 0.9f)); zone = z.rectTransform; Image n = UIFactory.Img(bar, "Igne", UIFactory.White, Color.white); needle = n.rectTransform; foreach (RectTransform r in new[] { zone, needle }) { r.anchorMin = r.anchorMax = new Vector2(0f, 0.5f); r.pivot = new Vector2(0.5f, 0.5f); }
        }
        static void At(RectTransform r, float x01, float w, float h) { r.sizeDelta = new Vector2(w, h); r.anchoredPosition = new Vector2(Mathf.Clamp01(x01) * W, 0f); }
        public static void Show(string t, string l, string right = "", bool withBar = false) { Ui(); ui.SetActive(true); title.text = t; line.text = l; side.text = right; bar.gameObject.SetActive(withBar); }
        public static void Hide() { if (ui != null) ui.SetActive(false); foreach (RectTransform r in notes) if (r != null) UnityEngine.Object.Destroy(r.gameObject); notes.Clear(); }
        public static bool Quit { get { return GInput.GetKeyDown(KeyCode.Space) || GameManager.I == null || GameManager.I.Player == null || GameManager.I.Player.FunSeat == null; } }
        /// <summary>One press. speed: how often per second the needle crosses the bar; width: the bright part (0..1).</summary>
        public static IEnumerator Bar(string t, string l, float speed, float width, string right = "")
        {
            Show(t, l, right, true); float mid = 0.2f + UnityEngine.Random.value * 0.6f, x = UnityEngine.Random.value * 2f, wait = 0.25f; Hit = -1f; Left = false; At(zone, mid, width * W, 30f); PlayerController p = GameManager.I.Player; p.RidePrompt = "[E]  " + l + "   ·   [Boşluk]  bırak";
            while (true)
            {
                yield return null; if (GameManager.I.IsModalOpen || Time.timeScale < 0.01f) continue; wait -= Time.deltaTime; x += Time.deltaTime * speed; float k = Mathf.PingPong(x, 1f); At(needle, k, 7f, 46f); if (Quit) { Left = true; yield break; }
                bool press = GInput.GetKeyDown(KeyCode.E) || Qa && Mathf.Abs(k - mid) < width * 0.3f; if (wait > 0f || !press) continue; float d = Mathf.Abs(k - mid) / (width * 0.5f); Hit = 1f - d; if (d > 1f) Hit = -1f; if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Hit >= 0f ? Sfx.Pickup : Sfx.Pump, 0.5f, Hit > 0.75f ? 1.3f : 1f); yield return new WaitForSeconds(0.18f); yield break;
            }
        }
        /// <summary>Notes that come from the right; press when one is on the mark. Every note sounds when it is hit. Result: hits / notes in Hit.</summary>
        public static IEnumerator Song(string t, int[] tune, float step)
        {
            Show(t, "Nota sarı çizgiye gelince [E]", "", true); Left = false; Hit = 0f; At(zone, 0.12f, 12f, 54f); At(needle, 0f, 0f, 0f); GameManager.I.Player.RidePrompt = "[E]  nota   ·   [Boşluk]  bırak"; List<float> when = new List<float>(); List<int> pitch = new List<int>(); for (int i = 0; i < tune.Length; i++) if (tune[i] > -50) { when.Add(2f + i * step); pitch.Add(tune[i]); }
            foreach (RectTransform r in notes) if (r != null) UnityEngine.Object.Destroy(r.gameObject); notes.Clear(); for (int i = 0; i < when.Count; i++) { Image g = UIFactory.Img(bar, "Nota", UIFactory.Circle, new Color(0.45f, 0.9f, 1f)); g.rectTransform.anchorMin = g.rectTransform.anchorMax = new Vector2(0f, 0.5f); notes.Add(g.rectTransform); }
            float now = 0f; int at = 0, good = 0; const float Ahead = 2.2f; while (at < when.Count)
            {
                yield return null; if (Quit) { Left = true; Hide(); yield break; } if (GameManager.I.IsModalOpen) continue; now += Time.deltaTime; for (int i = at; i < when.Count; i++) { float x = 0.12f + (when[i] - now) / Ahead * 0.88f; notes[i].gameObject.SetActive(x < 1f && x > 0f); At(notes[i], x, 26f, 26f); }
                bool press = GInput.GetKeyDown(KeyCode.E) || Qa && Mathf.Abs(when[at] - now) < 0.04f; if (press) { float d = Mathf.Abs(when[at] - now); if (d < 0.16f) { good++; Tone(pitch[at], d < 0.07f ? 0.55f : 0.4f); notes[at].gameObject.SetActive(false); at++; side.text = d < 0.07f ? "Tam!" : "İyi"; } else if (d < 0.4f) { Tone(pitch[at] + 1, 0.25f); notes[at].gameObject.SetActive(false); at++; side.text = "Kaçtı"; } }
                else if (now - when[at] > 0.17f) { notes[at].gameObject.SetActive(false); at++; side.text = "Kaçtı"; }
            }
            Hit = when.Count > 0 ? good / (float)when.Count : 0f; yield return new WaitForSeconds(0.6f); Hide();
        }
        static AudioSource voice; static AudioClip tone;
        /// <summary>A soft bell-like tone; 0 = A above the middle.</summary>
        public static void Tone(int semi, float v)
        {
            if (GameManager.Hidden) return; if (tone == null) { const int R = 22050; float[] d = new float[R * 6 / 10]; for (int i = 0; i < d.Length; i++) { float x = i / (float)R, e = Mathf.Exp(-x * 5.5f) * Mathf.Min(1f, x * 200f); d[i] = e * (Mathf.Sin(x * 440f * 6.2832f) * 0.6f + Mathf.Sin(x * 880f * 6.2832f) * 0.22f * Mathf.Exp(-x * 9f) + Mathf.Sin(x * 1320f * 6.2832f) * 0.1f * Mathf.Exp(-x * 14f)); } tone = AudioClip.Create("nota", d.Length, 1, R, false); tone.SetData(d, 0); }
            if (voice == null) { voice = new GameObject("NotaSesi").AddComponent<AudioSource>(); UnityEngine.Object.DontDestroyOnLoad(voice.gameObject); voice.spatialBlend = 0f; } voice.pitch = Mathf.Pow(2f, semi / 12f); voice.PlayOneShot(tone, v * GameSettings.SfxVolume);
        }
    }

    /// <summary>7.11: what one can do in the cities. This file holds what all of it needs; the games themselves are in the files next to it.</summary>
    public partial class CityPlus
    {
        // ------------------------------------------------------------------ the list in the phone
        readonly List<KeyValuePair<string, Vector3>> fun = new List<KeyValuePair<string, Vector3>>(); public static List<KeyValuePair<string, Vector3>> FunPlaces { get { return I != null && I.place >= 0 ? I.fun : null; } }
        void Listed(string n, Vector3 at) { fun.Add(new KeyValuePair<string, Vector3>(n, at)); }
        Vector3 Centre { get { return place == 0 ? new Vector3(40f, 0f, 120f) : place == 1 ? OrtakoyMap.I.PitchMiddle : NomiCity.Spawn; } }
        /// <summary>A free plot with a name: where it is, as a transform, or null.</summary>
        Transform Lot(string n, string show, float r0, float r1, float hw, float hd, float edge = 0f, float reach = 110f)
        {
            Vector3 at; float yaw; Physics.SyncTransforms(); Vector3 c7 = Centre + new Vector3(n.Length * 1.7f, 0f, n[0] % 7); clutter = 0; bool ok7 = Plot(c7, r0, r1, hw, hd, out at, out yaw, 420, edge); if (!ok7 && place != 1) { clutter = 6; ok7 = Plot(c7, r0, r1, hw, hd, out at, out yaw, 420, edge); } clutter = -1; if (ok7 && place == 2 && NomiCity.I != null) NomiCity.I.Things7(at, Quaternion.Euler(0f, yaw, 0f), hw, hd, true); if (!ok7) { Debug.Log("[Eglence+] yer yok: " + n + " sehir " + place); return null; } Transform t = Group(n, at, yaw); if (show != null) Listed(show, at); culls.Add(new KeyValuePair<Transform, float>(t, reach)); return t;
        }
        int clutter = -1; List<Vector3> stuff; Transform stuffOf;
        /// <summary>Trees, lamps, benches and parked cars that stand inside a piece of ground.</summary>
        int Clutter(Vector3 p, Quaternion q, float hw, float hd)
        {
            if (place == 2) return NomiCity.I != null ? NomiCity.I.Things7(p, q, hw, hd, false) : 0; if (place != 0 || G.City == null || G.City.StaticRoot == null) return 0;
            if (stuff == null || stuffOf != G.City.StaticRoot) { stuffOf = G.City.StaticRoot; stuff = new List<Vector3>(8000); foreach (MeshRenderer r in stuffOf.GetComponentsInChildren<MeshRenderer>(false)) { Bounds b = r.bounds; Vector3 s = b.size; if (s.y > 0.45f && s.x < 14f && s.z < 14f && b.min.y < 9f) stuff.Add(b.center); } }
            int n = 0; Quaternion back = Quaternion.Inverse(q); foreach (Vector3 s in stuff) { Vector3 d = back * (s - p); if (Mathf.Abs(d.x) < hw + 0.9f && Mathf.Abs(d.z) < hd + 0.9f && Mathf.Abs(d.y) < 14f) n++; } return n;
        }
        readonly List<KeyValuePair<Transform, float>> culls = new List<KeyValuePair<Transform, float>>();
        void BuildFun()
        {
            fun.Clear(); culls.Clear(); if (parkOk) Listed("Çocuk parkı", park); if (lotOk) Listed("Araba galerisi", lot);
            foreach (Action a in place == 0 ? new Action[] { Golf, WaterPark, Karaoke, Circus, Auction, Seller, Track, Scaffold, Archery, Scrap, Rainbow } : place == 1 ? new Action[] { OldThings, Building, Carpets, Seller, Theatre, Track, Sea, Scrap, Republic, Rainbow } : new Action[] { Golf, Archery, Maze, Rink, RobotCafe, LostThings, Turbines, Fountain, Theatre, Karaoke, Seller, Track, Scaffold, Auction, BridgeRun, Scrap, Rainbow, SignalCount })
            { try { a(); } catch (Exception e) { Debug.LogError("[Eglence+] " + a.Method.Name + ": " + e); } }
            foreach (KeyValuePair<Transform, float> k in culls) if (k.Key != null) SmartBoard.Cull(k.Key.gameObject, k.Value); Debug.Log("[Eglence+] yer " + place + " liste " + fun.Count);
        }
        void LeaveFun() { StopFun(); fun.Clear(); culls.Clear(); foreach (Action a in new Action[] { SellerEnd, CourierEnd, TouristEnd, SeaEnd, RepublicEnd, FreezeEnd, BlackoutEnd }) try { a(); } catch (Exception e) { Debug.LogWarning("[Eglence+] " + e.Message); } }
        void TickFun(float dt) { TickSeller(dt); TickCouriers(dt); TickTourist(dt); TickSea(dt); TickRepublic(dt); TickBlackout(dt); TickRainbow(dt); TickFountain(dt); TickRobot(dt); TickCount(); TickTea(); TickRink(dt); TickTurbines(dt); }

        // ------------------------------------------------------------------ the player stays in one place for a while
        Transform holdSeat; Vector3 holdBack; float holdYaw; bool playing; Coroutine playRun;
        /// <summary>The player stands (or sits) here and looks this way until Release. dist 0 = through the eyes.</summary>
        Transform Hold(Vector3 at, float yaw, float dist = 4.6f, float up = 1.7f, bool sit = false)
        {
            if (holdSeat != null) Destroy(holdSeat.gameObject); holdBack = Me; holdYaw = Pl.transform.eulerAngles.y; holdSeat = new GameObject("OyunYeri").transform; if (root != null) holdSeat.SetParent(root, false); holdSeat.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f)); Transform body = new GameObject("Govde").transform; body.SetParent(holdSeat, false);
            Pl.FunSeat = holdSeat; Pl.FunTilt = false; Pl.FunWalk = sit ? -1f : 0f; Pl.RidePrompt = ""; CameraRig.RideEye = sit ? 1.27f : 1.58f; CameraRig.RideOut = dist > 0f; CameraRig.Ride(holdSeat, dist > 0f ? body : holdSeat, dist, up); if (dist <= 0f && Pl.Avatar != null) Pl.Avatar.SetFirstPerson(true); return holdSeat;
        }
        void Release(bool back = true) { Release(back ? holdBack : Feet(Me, 2f), back ? holdYaw : Pl.transform.eulerAngles.y); }
        void Release(Vector3 at, float yaw)
        {
            Mini.Hide(); CameraRig.RideOut = false; CameraRig.RideEye = 1.27f; if (Pl != null && holdSeat != null && Pl.FunSeat == holdSeat) { CameraRig.Ride(null, null, 0f, 0f); Pl.FunTilt = false; Pl.FunWalk = -1f; Pl.RidePrompt = ""; Pl.EndRide(at + Vector3.up * 0.08f, yaw); if (Pl.Avatar != null) { Pl.Avatar.transform.localPosition = Vector3.zero; Pl.Avatar.SetFirstPerson(CameraRig.Instance != null && CameraRig.Instance.FirstPerson); } } if (holdSeat != null) Destroy(holdSeat.gameObject); holdSeat = null; playing = false;
        }
        bool Holding { get { return holdSeat != null && Pl != null && Pl.FunSeat == holdSeat; } }
        void Play(IEnumerator e) { if (playing) return; if (G.Wanted > 0) { G.Notify("Önce polisi atlat.", UITheme.Bad); return; } playing = true; playRun = StartCoroutine(Run(e)); }
        IEnumerator Run(IEnumerator e) { yield return e; playing = false; playRun = null; if (holdSeat != null) Release(); Mini.Hide(); }
        void StopFun() { if (playRun != null) StopCoroutine(playRun); playRun = null; playing = false; if (holdSeat != null) Release(); Mini.Hide(); if (golfBall != null) Destroy(golfBall.gameObject); }
        void Pay(int money, int xp, string why) { if (money > 0) G.AddMoney(money, true); if (xp > 0) G.AddXp(xp); G.Notify(why + (money > 0 ? "  ·  +" + UIFactory.Money(money) : ""), money > 0 ? UITheme.Good : UITheme.Cyan); Sound(money > 0 ? Sfx.Cash : Sfx.Pickup, 0.6f); }
        bool Cost(int m) { if (G.SpendMoney(m)) { Sound(Sfx.Cash, 0.5f); return true; } G.Notify("Paran yetmiyor: " + UIFactory.Money(m), UITheme.Bad); return false; }
        /// <summary>Once in so many game days.</summary>
        static bool Due(string key, int days) { int d = SlotPrefs.GetInt(key, -999); return G.Day - d >= days || G.Day < d; }
        static void Done(string key) { SlotPrefs.SetInt(key, G.Day); }
        static bool Best(string key, float v, bool less) { float o = SlotPrefs.GetFloat(key, less ? 1e9f : -1f); if (less ? v >= o : v <= o) return false; SlotPrefs.SetFloat(key, v); return true; }
        static string Clock7(float s) { return (int)(s / 60f) + ":" + (s % 60f).ToString("00.0", System.Globalization.CultureInfo.InvariantCulture); }
        /// <summary>A choice that waits; picked: -1 = closed or out of time.</summary>
        int picked; IEnumerator Choose(string title, string body, float limit, params string[] o)
        {
            picked = -9; List<InteriorManager.ChoiceOption> l = new List<InteriorManager.ChoiceOption>(); Color[] c = { UITheme.Cyan, UITheme.Violet, UITheme.Amber, UITheme.Good, UITheme.Pink, UITheme.Muted }; for (int i = 0; i < o.Length; i++) { int k = i; l.Add(O(o[i], () => picked = k, c[i % c.Length])); } InteriorManager.I.ShowChoice(title, body, l); yield return null;
            float t = 0f; while (picked == -9 && G.ChoiceOpen) { if (Mini.Qa && t > 0.4f) { picked = 0; InteriorManager.I.CloseChoice(); break; } t += Time.unscaledDeltaTime; if (limit > 0f && t > limit) { InteriorManager.I.CloseChoice(); picked = -1; } yield return null; } if (picked == -9) picked = -1;
        }
        static AudioSource songs; static void Tune(Tune7 t, Vector3 at, float v) { if (songs == null) { songs = new GameObject("MeydanSesi").AddComponent<AudioSource>(); DontDestroyOnLoad(songs.gameObject); songs.spatialBlend = 1f; songs.rolloffMode = AudioRolloffMode.Linear; songs.minDistance = 8f; songs.maxDistance = 75f; songs.loop = true; } songs.transform.position = at; songs.clip = StreetTunes.Get(t); songs.volume = GameManager.Hidden ? 0f : v * GameSettings.MusicVolume; songs.Play(); }
        static void TuneOff() { if (songs != null) songs.Stop(); }
        public static void PhoneExtras(Action<string, Action> add) { if (I == null || I.place < 0) return; if (G.OnlineMode || StoryMode.InMission) return; add(I.FreezeLabel, I.FreezeStart); }
    }
}
