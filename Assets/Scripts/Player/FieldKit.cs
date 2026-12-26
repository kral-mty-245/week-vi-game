using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 7.7: things from the pocket: the torch (L), the binoculars (N) and the wheel of gestures (hold X). On a phone they are in
    /// the "Çantam" app of the in-game phone.
    /// </summary>
    public class FieldKit : MonoBehaviour
    {
        public static FieldKit I;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { if (I != null) return; GameObject g = new GameObject("FieldKit"); DontDestroyOnLoad(g); I = g.AddComponent<FieldKit>(); }

        static GameManager G { get { return GameManager.I; } }
        static PlayerController P { get { return G != null ? G.Player : null; } }
        static bool Free { get { return G != null && P != null && G.Phase == GamePhase.Playing && G.CanControl && !G.InVehicle && !G.InCutscene && !Justice.PlayerLocked && !P.Scripted && !P.IsSwimming && !FilmSet.Active; } }

        // ------------------------------------------------------------------ torch
        public static bool Torch { get; private set; }
        Light lamp;
        public void ToggleTorch()
        {
            if (!Torch && !Free) return;
            Torch = !Torch; if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Click, 0.7f);
            if (Torch && GInput.Mobile && GameSettings.Quality == 0) G.Notify("Grafik DÜŞÜK iken fener zayıf görünür.", UITheme.Muted);
        }
        void TickTorch()
        {
            bool on = Torch && P != null && G.Phase == GamePhase.Playing && !G.InVehicle && G.Health > 0;
            if (Torch && G != null && G.InVehicle) Torch = false;
            if (on && lamp == null)
            {
                lamp = new GameObject("Fener").AddComponent<Light>(); lamp.transform.SetParent(transform, false); lamp.type = LightType.Spot; lamp.range = 45f; lamp.spotAngle = 58f; lamp.innerSpotAngle = 22f;
                lamp.color = new Color(1f, 0.96f, 0.88f); lamp.shadows = LightShadows.None; lamp.renderMode = LightRenderMode.ForcePixel;
            }
            if (lamp == null) return; if (lamp.enabled != on) lamp.enabled = on; if (!on) return;
            Camera c = Camera.main; Vector3 f = c != null ? c.transform.forward : P.transform.forward; f.y = Mathf.Clamp(f.y + 0.12f, -0.4f, 0.75f); f.Normalize();
            lamp.intensity = NomiCity.On ? 40f : 11f; lamp.transform.SetPositionAndRotation(P.transform.position + Vector3.up * (P.IsCrouching ? 0.95f : 1.4f) + f * 0.45f, Quaternion.LookRotation(f));
        }

        // ------------------------------------------------------------------ binoculars
        public static bool Looking { get; private set; }
        static float zoom = 6f; bool hadFirst; Texture2D mask; GUIStyle small, big; string seen = ""; float nextLook;
        public void ToggleBinoculars()
        {
            if (Looking) { Lower(); return; }
            if (!Free) { if (G != null && G.InVehicle) G.Notify("Dürbün için araçtan in.", UITheme.Muted); return; }
            CameraRig r = CameraRig.Instance; if (r == null) return;
            Looking = true; hadFirst = r.FirstPerson; r.FirstPerson = true; if (P.Avatar != null) P.Avatar.SetFirstPerson(true); CameraRig.Glass = 60f / zoom; seen = "";
        }
        void Lower()
        {
            if (!Looking) return; Looking = false; CameraRig.Glass = 0f; CameraRig r = CameraRig.Instance;
            if (r != null) { r.FirstPerson = hadFirst; if (!hadFirst && P != null && P.Avatar != null) P.Avatar.SetFirstPerson(false); }
        }
        public static void Zoom(float d) { zoom = Mathf.Clamp(zoom + d, 3f, 14f); if (Looking) CameraRig.Glass = 60f / zoom; }
        void TickBinoculars()
        {
            if (!Looking) return;
            if (!Free || GInput.GetKeyDown(KeyCode.E) || G.Health <= 0) { Lower(); return; }
            float s = GInput.mouseScrollDelta.y; if (Mathf.Abs(s) > 0.01f) Zoom(s * 0.8f);
            if ((nextLook -= Time.unscaledDeltaTime) > 0f) return; nextLook = 0.2f; seen = Describe();
        }
        /// <summary>What is in the middle of the glass: how far, which place, whose car, what kind of person.</summary>
        static string Describe()
        {
            Camera c = Camera.main; if (c == null) return ""; Ray ray = c.ViewportPointToRay(new Vector3(0.5f, 0.5f)); RaycastHit h; string what = ""; float d = 0f;
            if (Physics.Raycast(ray, out h, 900f, ~(1 << 2), QueryTriggerInteraction.Ignore))
            {
                d = h.distance; Pedestrian p = h.collider.GetComponentInParent<Pedestrian>(); Vehicle v = h.collider.GetComponentInParent<Vehicle>(); RemotePlayer o = h.collider.GetComponentInParent<RemotePlayer>();
                if (o != null) what = o.DisplayName.Split('#')[0]; else if (p != null) what = p.isPolice ? "Polis" : p.isGang ? "Çete" : "Yaya"; else if (v != null && v.def != null) what = v.def.name + (CarLock.Locked(v) ? "  ·  kilitli" : "");
            }
            if (what.Length == 0)
            {
                List<ShopInstance> l = NomiCity.On ? NomiCity.MapPlaces : OrtakoyMap.PlayerInside && OrtakoyMap.I != null ? OrtakoyMap.I.MapPlaces : G.City != null ? G.City.Shops : null; float best = 4.5f;
                if (l != null) foreach (ShopInstance s in l)
                {
                    Vector3 to = s.entrance + Vector3.up * 2f - ray.origin; float m = to.magnitude; if (m > 700f || d > 0f && Mathf.Abs(m - d) > 45f) continue;
                    float a = Vector3.Angle(ray.direction, to); if (a < best) { best = a; what = s.name; if (d <= 0f) d = m; }
                }
            }
            return (d > 0f ? Mathf.RoundToInt(d) + " m" : "") + (what.Length > 0 ? "   " + what : "");
        }

        // ------------------------------------------------------------------ gestures
        static readonly string[] Clips = { "wave", "clap", "dance1", "dance3", "taunt", "laugh", "salute", "victory" };
        static readonly string[] Names = { "SELAM", "ALKIŞ", "DANS", "DANS 2", "DALGA GEÇ", "KAHKAHA", "ASKER SELAMI", "ZAFER" };
        public static bool Known(string clip) { return System.Array.IndexOf(Clips, clip) >= 0; }
        public static bool Wheel { get; private set; }
        Vector2 cur; int pick = -1; bool byTouch; string loop; float loopTill;
        public void OpenWheel(bool touch) { if (!Free) return; Wheel = true; byTouch = touch; cur = Vector2.zero; pick = -1; if (!touch) GInput.LookBlocked = true; }
        void CloseWheel(int i) { Wheel = false; GInput.LookBlocked = false; if (i >= 0) Do(i); }
        public static void Do(int i)
        {
            if (I == null || i < 0 || i >= Clips.Length || P == null || P.Avatar == null) return;
            CubeAnimator a = P.Avatar.GetComponent<CubeAnimator>(); if (a == null) return;
            I.Act(a, Clips[i]); NetSession.World(NetSession.WorldEv.Emote, P.transform.position, P.transform.forward, 0f, Clips[i]); Debug.Log("[Hareket] " + Clips[i]);
        }
        void Act(CubeAnimator a, string clip) { if (clip.StartsWith("dance")) { loop = clip; loopTill = Time.time + 20f; } else { loop = null; a.BaseOverride = null; a.Play(clip); } }
        void TickWheel()
        {
            if (!Wheel && GInput.GetKeyDown(KeyCode.X) && Free && !Looking) OpenWheel(false);
            if (Wheel)
            {
                if (!Free) { CloseWheel(-1); return; }
                if (!byTouch)
                {
                    cur = Vector2.ClampMagnitude(cur + GInput.LookDelta() * 9f, 170f); pick = cur.magnitude < 45f ? -1 : Mathf.RoundToInt(Mathf.Repeat(90f - Mathf.Atan2(cur.y, cur.x) * Mathf.Rad2Deg, 360f) / 45f) % 8;
                    if (!GInput.GetKey(KeyCode.X)) CloseWheel(pick);
                }
            }
            if (loop == null || P == null || P.Avatar == null) return;
            CubeAnimator an = P.Avatar.GetComponent<CubeAnimator>(); if (an == null) { loop = null; return; }
            Vector2 go = new Vector2(GInput.GetAxisRaw("Horizontal"), GInput.GetAxisRaw("Vertical"));
            if (Time.time > loopTill || go.sqrMagnitude > 0.1f || !Free || P.IsAiming) { an.BaseOverride = null; loop = null; } else an.BaseOverride = loop;
        }

        void Update()
        {
            if (G == null) return;
            if (Free && !G.IsModalOpen) { if (GInput.GetKeyDown(KeyCode.L)) ToggleTorch(); if (GInput.GetKeyDown(KeyCode.N)) ToggleBinoculars(); }
            TickWheel(); TickBinoculars();
        }
        void LateUpdate() { if (G != null) TickTorch(); }

        // ------------------------------------------------------------------ drawing
        void OnGUI()
        {
            if (!Looking && !Wheel) return; UITheme.GuiFont();
            float W = Screen.width, H = Screen.height, u = H / 1080f;
            if (small == null) { small = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold }; small.normal.textColor = Color.white; big = new GUIStyle(small); }
            small.fontSize = Mathf.RoundToInt(24f * u * Comfort.Text); big.fontSize = Mathf.RoundToInt(34f * u * Comfort.Text);
            if (Looking) DrawGlass(W, H, u);
            if (!Wheel) return;
            GUI.color = new Color(0f, 0f, 0f, 0.35f); GUI.DrawTexture(new Rect(0, 0, W, H), Texture2D.whiteTexture); GUI.color = Color.white;
            for (int i = 0; i < 8; i++)
            {
                float a = (90f - i * 45f) * Mathf.Deg2Rad; Rect r = new Rect(W * 0.5f + Mathf.Cos(a) * 330f * u - 120f * u, H * 0.5f - Mathf.Sin(a) * 270f * u - 36f * u, 240f * u, 72f * u);
                GUI.color = i == pick ? new Color(1f, 0.17f, 0.5f, 0.95f) : new Color(0.05f, 0.07f, 0.11f, 0.9f); GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = Color.white;
                if (byTouch) { if (ReplyPrompt.TapButton(r, new GUIContent(Names[i]), small)) { CloseWheel(i); return; } } else GUI.Label(r, Names[i], small);
            }
            Rect mid = new Rect(W * 0.5f - 130f * u, H * 0.5f - 40f * u, 260f * u, 80f * u);
            if (byTouch) { if (ReplyPrompt.TapButton(mid, new GUIContent("KAPAT"), big)) CloseWheel(-1); } else GUI.Label(mid, pick >= 0 ? Names[pick] : "HAREKET SEÇ", big);
        }
        void DrawGlass(float W, float H, float u)
        {
            if (mask == null)
            {
                const int w = 512, h = 288; mask = new Texture2D(w, h, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp }; Color32[] px = new Color32[w * h];
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                {
                    float fx = (x - w * 0.5f) / h, fy = (y - h * 0.5f) / h, d = Mathf.Min(new Vector2(fx - 0.33f, fy).magnitude, new Vector2(fx + 0.33f, fy).magnitude);
                    px[y * w + x] = new Color32(0, 0, 0, (byte)(255f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.435f, 0.47f, d))));
                }
                mask.SetPixels32(px); mask.Apply(false, true);
            }
            float mw = H * 512f / 288f; Rect m = new Rect((W - mw) * 0.5f, 0f, mw, H); GUI.DrawTexture(m, mask); GUI.color = Color.black;
            if (mw < W) { GUI.DrawTexture(new Rect(0, 0, m.x + 1f, H), Texture2D.whiteTexture); GUI.DrawTexture(new Rect(m.xMax - 1f, 0, m.x + 2f, H), Texture2D.whiteTexture); }
            GUI.color = new Color(1f, 1f, 1f, 0.75f); GUI.DrawTexture(new Rect(W * 0.5f - 16f * u, H * 0.5f - 1f, 32f * u, 2f), Texture2D.whiteTexture); GUI.DrawTexture(new Rect(W * 0.5f - 1f, H * 0.5f - 16f * u, 2f, 32f * u), Texture2D.whiteTexture); GUI.color = Color.white;
            GUI.Label(new Rect(0, H * 0.77f, W, 50f * u * Comfort.Text), zoom.ToString("0") + "x   " + seen, big);
            if (!GInput.Mobile) { GUI.Label(new Rect(0, H * 0.94f, W, 44f * u), "Tekerlek: yakınlaştır     [N] indir", small); return; }
            if (ReplyPrompt.TapButton(new Rect(W * 0.5f - 230f * u, H * 0.86f, 120f * u, 90f * u), new GUIContent("−"), big)) Zoom(-2f);
            if (ReplyPrompt.TapButton(new Rect(W * 0.5f - 90f * u, H * 0.86f, 180f * u, 90f * u), new GUIContent("İNDİR"), big)) Lower();
            if (ReplyPrompt.TapButton(new Rect(W * 0.5f + 110f * u, H * 0.86f, 120f * u, 90f * u), new GUIContent("+"), big)) Zoom(2f);
        }
    }
}
