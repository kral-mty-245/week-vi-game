using UnityEngine;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>6.0: the film layer of the story: black bars, subtitles, chapter cards, fades, the skip button and the credits.</summary>
    public class StoryUI : MonoBehaviour
    {
        static StoryUI I;
        RectTransform top, bottom; Image black; Text sub, main, small; GameObject skip; CanvasGroup card;
        float bars, barsTo, blackTo, blackSpeed = 99f, cardUntil = -1f;

        public static StoryUI Get
        {
            get
            {
                if (I != null) return I;
                Canvas c = UIFactory.CreateCanvas("StoryUI", 300);
                I = c.gameObject.AddComponent<StoryUI>(); I.Build(c.transform);
                return I;
            }
        }
        public static void Remove() { if (I != null) Destroy(I.gameObject); I = null; }

        RectTransform Bar(Transform c, string n, float y)
        {
            Image i = UIFactory.Img(c, n, UIFactory.White, Color.black); i.raycastTarget = false;
            RectTransform r = i.rectTransform; r.anchorMin = new Vector2(0, y); r.anchorMax = new Vector2(1, y); r.pivot = new Vector2(0.5f, y); r.sizeDelta = Vector2.zero; r.anchoredPosition = Vector2.zero;
            return r;
        }

        void Build(Transform c)
        {
            black = UIFactory.Img(c, "Black", UIFactory.White, new Color(0, 0, 0, 0)); black.raycastTarget = false;
            RectTransform br = black.rectTransform; br.anchorMin = Vector2.zero; br.anchorMax = Vector2.one; br.offsetMin = br.offsetMax = Vector2.zero;
            top = Bar(c, "Top", 1f); bottom = Bar(c, "Bottom", 0f);
            sub = UIFactory.Label(c, "Sub", "", Mathf.RoundToInt(32 * Comfort.Text), Color.white, TextAnchor.LowerCenter);
            sub.supportRichText = true; sub.fontStyle = FontStyle.Bold; sub.raycastTarget = false;
            sub.rectTransform.anchorMin = new Vector2(0.14f, 0f); sub.rectTransform.anchorMax = new Vector2(0.86f, 0f); sub.rectTransform.offsetMin = new Vector2(0, 134); sub.rectTransform.offsetMax = new Vector2(0, 290);
            Outline o = sub.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, 0.9f); o.effectDistance = new Vector2(2, -2);
            RectTransform cr = UIFactory.Rect(c, "Card", new Vector2(0, 0.36f), new Vector2(1, 0.64f), Vector2.zero, Vector2.zero);
            card = cr.gameObject.AddComponent<CanvasGroup>(); card.alpha = 0f; card.blocksRaycasts = false;
            main = UIFactory.Label(cr, "Main", "", 84, Color.white, TextAnchor.LowerCenter, UITheme.Display);
            main.rectTransform.anchorMin = new Vector2(0, 0.42f); main.rectTransform.anchorMax = Vector2.one; main.rectTransform.offsetMin = main.rectTransform.offsetMax = Vector2.zero;
            small = UIFactory.Label(cr, "Small", "", 28, UITheme.Amber, TextAnchor.UpperCenter, UITheme.Display);
            small.rectTransform.anchorMin = Vector2.zero; small.rectTransform.anchorMax = new Vector2(1, 0.4f); small.rectTransform.offsetMin = small.rectTransform.offsetMax = Vector2.zero;
            foreach (Text t in new[] { main, small }) { Outline q = t.gameObject.AddComponent<Outline>(); q.effectColor = new Color(0, 0, 0, 0.75f); q.effectDistance = new Vector2(3, -3); t.raycastTarget = false; }
            Button b = UIFactory.Button(c, "Skip", GInput.Mobile ? "ATLA  ▶▶" : "[ENTER]  SAHNEYİ ATLA", () => StoryMode.RequestSkip(), UITheme.Cyan, 18);
            RectTransform r = b.GetComponent<RectTransform>(); r.anchorMin = r.anchorMax = new Vector2(1, 0); r.pivot = new Vector2(1, 0); r.anchoredPosition = new Vector2(-30, 34); r.sizeDelta = new Vector2(GInput.Mobile ? 210 : 300, 54);
            skip = b.gameObject; skip.SetActive(false);
        }

        public bool Bars { set { barsTo = value ? 118f : 0f; skip.SetActive(value); } }
        public bool SkipShown { set { skip.SetActive(value); } }
        public string Sub { set { sub.text = value ?? ""; } }
        /// <summary>Goes towards black (1) or clear (0) over some seconds; unscaled, so it also works while the game is frozen.</summary>
        public void Fade(float to, float secs) { blackTo = to; blackSpeed = secs <= 0f ? 9999f : 1f / secs; if (secs <= 0f) black.color = new Color(0, 0, 0, to); }
        public float Black { get { return black.color.a; } }
        public void Card(string a, string b, float secs) { main.text = a; small.text = b; cardUntil = Time.unscaledTime + secs; }

        // ---------------------------------------------------------------- credits: film style, upwards, with one quiet line in a corner
        RectTransform roll; float rollY, rollEnd; Text secret;
        public bool CreditsRolling { get { return roll != null && rollY < rollEnd; } }
        public void Credits(string[] lines, string corner)
        {
            if (roll != null) Destroy(roll.gameObject); if (secret != null) Destroy(secret.gameObject); roll = null; secret = null;
            if (lines == null) return;
            roll = UIFactory.Rect(transform, "Credits", new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, Vector2.zero); float y = 0f;
            foreach (string s in lines)
            {
                bool head = s.StartsWith("#"); float h = s == "" ? 60f : head ? 74f : 48f;
                if (s != "")
                {
                    Text t = UIFactory.Label(roll, "Line", head ? s.Substring(1) : s, head ? 38 : 28, head ? UITheme.Amber : Color.white, TextAnchor.MiddleCenter, head ? UITheme.Display : null); t.raycastTarget = false;
                    RectTransform r = t.rectTransform; r.anchorMin = new Vector2(0.1f, 0f); r.anchorMax = new Vector2(0.9f, 0f); r.pivot = new Vector2(0.5f, 1f); r.sizeDelta = new Vector2(0f, h); r.anchoredPosition = new Vector2(0f, -y);
                }
                y += h;
            }
            rollY = 0f; rollEnd = y + 1150f;
            secret = UIFactory.Label(transform, "Secret", corner, 19, new Color(1f, 1f, 1f, 0f), TextAnchor.LowerLeft); secret.fontStyle = FontStyle.Italic; secret.raycastTarget = false;
            RectTransform q = secret.rectTransform; q.anchorMin = q.anchorMax = new Vector2(0f, 0f); q.pivot = Vector2.zero; q.sizeDelta = new Vector2(520f, 40f); q.anchoredPosition = new Vector2(40f, 34f);
        }

        void Update()
        {
            float dt = Mathf.Min(0.05f, Time.unscaledDeltaTime);
            if (roll != null) { rollY += dt * 62f; roll.anchoredPosition = new Vector2(0f, rollY); secret.color = new Color(1f, 1f, 1f, Mathf.Clamp01((rollY / rollEnd - 0.55f) * 4f) * 0.6f); }
            bars = Mathf.MoveTowards(bars, barsTo, dt * 420f);
            top.sizeDelta = bottom.sizeDelta = new Vector2(0, bars);
            black.color = new Color(0, 0, 0, Mathf.MoveTowards(black.color.a, blackTo, dt * blackSpeed));
            card.alpha = Mathf.MoveTowards(card.alpha, Time.unscaledTime < cardUntil ? 1f : 0f, dt * 2.2f);
        }
    }

    /// <summary>
    /// 7.9: the big hint of a story step: which button, press or HOLD, what for, and a ring that fills up. Whoever shows it calls Show every frame;
    /// while a button is asked for, no other system writes a prompt or answers to that button.
    /// </summary>
    public class StoryGuide : MonoBehaviour
    {
        static StoryGuide I; static int at = -9, askAt = -9; CanvasGroup g; Image ring; Text key, head, what; RectTransform box; float beat;
        /// <summary>A story step waits for the button right here.</summary>
        public static bool Asking { get { return Time.frameCount - askAt <= 1; } }
        /// <summary>prompt as everywhere: "[E]  basılı tut: kilidi aç". progress below 0 = a single press.</summary>
        public static void Show(string prompt, float progress)
        {
            bool hold = progress >= 0f; string k = "[E]", w = prompt ?? ""; int a = w.IndexOf('['), b = w.IndexOf(']'); if (a >= 0 && b > a) { k = w.Substring(a, b - a + 1); w = w.Substring(b + 1); }
            w = w.Trim(); foreach (string s in new[] { "basılı tut:", "Basılı tut:" }) if (w.StartsWith(s)) w = w.Substring(s.Length).Trim();
            askAt = Time.frameCount; Put(PadSupport.Label(k).Trim('[', ']', ' '), hold ? "BASILI TUT" + (progress > 0.01f ? "   %" + Mathf.FloorToInt(Mathf.Clamp01(progress) * 100f) : "") : "BAS", w, progress);
            if (GameManager.I != null && GameManager.I.Hud != null) GameManager.I.Hud.SetPrompt("");
        }
        /// <summary>What to do before the button makes sense ("Sarı işaretin yanına yürü").</summary>
        public static void Tell(string head, string text) { if (!Asking) Put("!", head, text, -1f); }
        static void Put(string k, string h, string w, float p)
        {
            if (I == null) { Canvas c = UIFactory.CreateCanvas("StoryGuide", 290); I = c.gameObject.AddComponent<StoryGuide>(); I.Build(c.transform); }
            at = Time.frameCount; w = w.Length > 0 ? char.ToUpper(w[0], new System.Globalization.CultureInfo("tr-TR")) + w.Substring(1) : w;
            if (I.key.text != k) { I.key.text = k; I.key.fontSize = k.Length <= 2 ? ("□△○".IndexOf(k[0]) >= 0 ? 84 : 48) : k.Length <= 6 ? 22 : 15; } if (I.head.text != h) I.head.text = h; if (I.what.text != w) I.what.text = w; I.ring.fillAmount = p < 0f ? 0f : Mathf.Clamp01(p);
        }
        void Build(Transform c)
        {
            box = UIFactory.Panel(c, "Guide", new Color(0.02f, 0.03f, 0.05f, 0.86f), 26f); box.anchorMin = box.anchorMax = new Vector2(0.5f, 0f); box.pivot = new Vector2(0.5f, 0f); box.anchoredPosition = new Vector2(0f, 268f); box.sizeDelta = new Vector2(660f, 132f); g = box.gameObject.AddComponent<CanvasGroup>(); g.alpha = 0f; g.blocksRaycasts = false;
            Image a = Disc("Back", 108f, new Color(1f, 1f, 1f, 0.16f)); ring = Disc("Ring", 108f, UITheme.Amber); ring.type = Image.Type.Filled; ring.fillMethod = Image.FillMethod.Radial360; ring.fillOrigin = 2; ring.fillAmount = 0f; Disc("Face", 86f, new Color(0.96f, 0.96f, 0.98f, 1f));
            key = Line("Key", 44, new Color(0.05f, 0.06f, 0.09f), TextAnchor.MiddleCenter, UITheme.Display, new Vector2(14f, 12f), new Vector2(122f, -12f), true); head = Line("Head", 32, UITheme.Amber, TextAnchor.LowerLeft, UITheme.Display, new Vector2(142f, 64f), new Vector2(-18f, -10f), false); what = Line("What", Mathf.RoundToInt(26 * Mathf.Min(1.2f, Comfort.Text)), Color.white, TextAnchor.UpperLeft, null, new Vector2(142f, 8f), new Vector2(-18f, -70f), false); a.raycastTarget = false;
        }
        Image Disc(string n, float size, Color c) { Image i = UIFactory.Img(box, n, UIFactory.Circle, c); i.raycastTarget = false; RectTransform r = i.rectTransform; r.anchorMin = r.anchorMax = new Vector2(0f, 0.5f); r.pivot = new Vector2(0.5f, 0.5f); r.anchoredPosition = new Vector2(68f, 0f); r.sizeDelta = new Vector2(size, size); return i; }
        Text Line(string n, int size, Color c, TextAnchor an, Font f, Vector2 lo, Vector2 hi, bool left) { Text t = UIFactory.Label(box, n, "", size, c, an, f); t.raycastTarget = false; RectTransform r = t.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = left ? new Vector2(0f, 1f) : Vector2.one; r.offsetMin = lo; r.offsetMax = hi; t.horizontalOverflow = HorizontalWrapMode.Wrap; return t; }
        void LateUpdate()
        {
            bool on = Time.frameCount - at <= 1 && !StoryMode.InScene; g.alpha = Mathf.MoveTowards(g.alpha, on ? 1f : 0f, Time.unscaledDeltaTime * 7f); beat += Time.unscaledDeltaTime;
            box.localScale = Vector3.one * (1f + (on && ring.fillAmount < 0.01f ? 0.018f * Mathf.Sin(beat * 5f) : 0f));
        }
    }

    /// <summary>The camera of the story scenes: position and look point as functions, smoothed, with hand-held shake.</summary>
    public class StoryCam : MonoBehaviour
    {
        static StoryCam I;
        System.Func<Vector3> pos, look; float fov = 50f, shake = 1f, jolt, smooth; bool on, cut; Vector3 p, l; float seed;
        Transform subject;   // walls between this one and the camera pull the camera in

        public static bool Active { get { return I != null && I.on; } }

        public static void Set(System.Func<Vector3> pos, System.Func<Vector3> look, float fov = 50f, float shake = 1f, bool cut = true, Transform subject = null)
        {
            if (I == null) { I = new GameObject("StoryCam").AddComponent<StoryCam>(); DontDestroyOnLoad(I.gameObject); }
            I.pos = pos; I.look = look; I.fov = fov; I.shake = shake; I.cut = cut; I.on = true; I.subject = subject; I.smooth = cut ? 0f : 1f;
            if (cut) I.seed = Random.value * 50f;
            if (CameraRig.Instance != null) CameraRig.Instance.SetCinematic(true);
        }
        /// <summary>A moving shot: glides from a to b in the given time.</summary>
        public static void Move(Vector3 a, Vector3 b, System.Func<Vector3> look, float secs, float fov = 50f, float shake = 1f)
        {
            float t0 = Time.time;
            Set(() => { float k = Mathf.Clamp01((Time.time - t0) / Mathf.Max(0.01f, secs)); return Vector3.Lerp(a, b, k * k * (3f - 2f * k)); }, look, fov, shake);
        }
        public static void Jolt(float a) { if (I != null) I.jolt = Mathf.Max(I.jolt, a); }
        public static void Off()
        {
            if (I == null || !I.on) return;
            I.on = false; I.ShowAll(); if (I.fill != null) I.fill.enabled = false;
            CameraRig r = CameraRig.Instance;
            if (r == null) return;
            r.SetCinematic(false);
            if (r.Cam != null) r.Cam.fieldOfView = r.BaseFov;
            r.SnapBehind();
        }

        // passers-by who stand right in front of the lens are not drawn while the shot lasts
        readonly System.Collections.Generic.List<Renderer> hidden = new System.Collections.Generic.List<Renderer>(); CharacterRig[] folk; float folkAt;
        // a soft lamp beside the lens, so faces can be read at night
        Light fill;
        void Fill(Vector3 at, Vector3 target)
        {
            if (fill == null) { fill = new GameObject("StoryFill").AddComponent<Light>(); fill.transform.SetParent(transform, false); fill.type = LightType.Spot; fill.spotAngle = 70f; fill.innerSpotAngle = 35f; fill.range = 11f; fill.color = new Color(1f, 0.93f, 0.84f); fill.shadows = LightShadows.None; }
            float h = GameManager.I != null && GameManager.I.DayNight != null ? GameManager.I.DayNight.TimeOfDay : 12f; bool dark = (h < 7.4f || h > 18.2f) && at.x < 1500f;
            fill.enabled = true; fill.intensity = dark ? 7f : 1.6f; fill.transform.position = at + Vector3.up * 0.5f; fill.transform.rotation = Quaternion.LookRotation(target - fill.transform.position);
        }
        void ShowAll() { foreach (Renderer r in hidden) if (r != null) r.enabled = true; hidden.Clear(); folk = null; }
        void ClearView(Vector3 eye)
        {
            if (folk == null || Time.unscaledTime > folkAt) { ShowAll(); folkAt = Time.unscaledTime + 0.5f; folk = Object.FindObjectsByType<CharacterRig>(); }
            Vector3 d = l - eye; d.y = 0f; float far = Mathf.Max(0f, d.magnitude - 0.6f); d.Normalize();
            foreach (CharacterRig r in folk)
            {
                if (r == null) continue;
                Vector3 q = r.transform.position - eye; if (q.y > 1f || q.y < -4f) continue;
                q.y = 0f; float on = Vector3.Dot(q, d), side = (q - d * on).magnitude;
                bool near = on > -0.3f && on < Mathf.Min(far, 7f) && side < 0.35f + on * 0.16f || q.magnitude < 1.5f || new Vector2(r.transform.position.x - l.x, r.transform.position.z - l.z).magnitude < 1.1f;
                if (!near || StoryMode.IsActor(r)) continue;
                foreach (Renderer x in r.GetComponentsInChildren<Renderer>()) if (x.enabled) { x.enabled = false; hidden.Add(x); }
            }
        }

        void LateUpdate()
        {
            if (!on || pos == null || CameraRig.Instance == null || CameraRig.Instance.Cam == null) return;
            Transform c = CameraRig.Instance.Cam.transform; float dt = Time.deltaTime;
            Vector3 wp, wl;
            try { wp = pos(); wl = look(); } catch (System.Exception) { return; }   // an actor was removed meanwhile
            if (subject != null)
            {
                Vector3 from = subject.position + Vector3.up * 1.6f, d = wp - from; RaycastHit h;
                if (d.magnitude > 0.5f && Physics.SphereCast(from, 0.16f, d.normalized, out h, d.magnitude, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer)), QueryTriggerInteraction.Ignore)
                    && h.collider.GetComponentInParent<PlayerController>() == null && h.distance > 0.7f) wp = from + d.normalized * (h.distance - 0.1f);
            }
            if (cut) { p = wp; l = wl; cut = false; }
            else { float k = 1f - Mathf.Exp(-dt * (smooth > 0f ? 4.5f : 9f)); p = Vector3.Lerp(p, wp, k); l = Vector3.Lerp(l, wl, k); }
            jolt = Mathf.MoveTowards(jolt, 0f, dt * 1.4f);
            float t = Time.time * 0.9f + seed, s = shake;
            Vector3 hand = new Vector3(Mathf.PerlinNoise(t, 1.3f) - 0.5f, Mathf.PerlinNoise(2.7f, t) - 0.5f, Mathf.PerlinNoise(t, 9.1f) - 0.5f) * 0.14f * s;
            Vector3 q = new Vector3(Mathf.PerlinNoise(t * 1.6f, 4.4f) - 0.5f, Mathf.PerlinNoise(7.7f, t * 1.5f) - 0.5f, Mathf.PerlinNoise(t * 1.1f, 3.1f) - 0.5f) * 3.4f * s;
            float f = Time.time * 23f;
            q += new Vector3(Mathf.PerlinNoise(f, 0f) - 0.5f, Mathf.PerlinNoise(0f, f) - 0.5f, Mathf.PerlinNoise(f, f) - 0.5f) * (5f * jolt + 0.5f * s);
            c.position = p + hand; ClearView(c.position); Fill(c.position, l);
            if ((l - p).sqrMagnitude > 0.001f) c.rotation = Quaternion.LookRotation(l - p) * Quaternion.Euler(q);
            CameraRig.Instance.Cam.fieldOfView = fov;
        }
    }
}
