using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    public enum Tune7 { Concert, Wedding, Fans }

    /// <summary>Short loops made by the game itself (own melodies).</summary>
    public static class StreetTunes
    {
        static readonly Dictionary<Tune7, AudioClip> made = new Dictionary<Tune7, AudioClip>();
        public static AudioClip Get(Tune7 t) { AudioClip c; if (made.TryGetValue(t, out c) && c != null) return c; return made[t] = Make(t); }
        static AudioClip Make(Tune7 t)
        {
            const int R = 22050; int[] mel = t == Tune7.Wedding ? new[] { 0, 1, 4, 5, 4, 1, 0, -1, 0, 4, 5, 7, 8, 7, 5, 4, 5, 4, 1, 0, 1, 4, 1, 0, -4, 0, 1, 4, 1, 0, 0, -99 } : t == Tune7.Concert ? new[] { 0, 3, 7, 10, 7, 3, 5, 7, -2, 2, 5, 9, 5, 2, 3, 5, -4, 0, 3, 7, 3, 0, 2, 3, -5, -1, 2, 5, 7, 5, 2, -1 } : new[] { 0, 0, 4, 4, 7, 7, 7, -99, 5, 5, 4, 4, 2, 2, 0, -99 };
            float step = t == Tune7.Wedding ? 0.19f : t == Tune7.Concert ? 0.25f : 0.27f, len = mel.Length * step, root = t == Tune7.Wedding ? 440f : t == Tune7.Concert ? 220f : 165f; int n = (int)(len * R); float[] d = new float[n]; System.Random r = new System.Random(7); float ph = 0f, bp = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float x = (float)i / R, k = x / step; int s = Mathf.Min((int)k, mel.Length - 1); float u = k - s, o = 0f, noise = (float)r.NextDouble() * 2f - 1f;
                if (mel[s] > -50) { float f = root * Mathf.Pow(2f, mel[s] / 12f) * (1f + (t == Tune7.Wedding ? 0.012f * Mathf.Sin(x * 38f) : 0f)); ph = (ph + f / R) % 1f; float w = t == Tune7.Fans ? Mathf.Sin(ph * 6.2832f) + 0.5f * Mathf.Sin(ph * 12.566f) + 0.35f * Mathf.Sin(ph * 6.2832f * 1.01f * 3f) : ph * 2f - 1f + (ph < 0.3f ? 0.6f : -0.3f); o += w * Mathf.Min(1f, u * 18f) * Mathf.Min(1f, (1f - u) * 7f) * (t == Tune7.Wedding ? 0.2f : 0.17f); }
                // drum: 9/8-ish dance beat, four on the floor, claps of the fans
                int[] big = t == Tune7.Wedding ? new[] { 0, 3, 6, 8, 11, 14 } : t == Tune7.Concert ? new[] { 0, 2, 4, 6, 8, 10, 12, 14 } : new[] { 0, 2, 4, 5, 6 }; int beat = s % (t == Tune7.Fans ? 8 : 16); float e = u * step; if (Array.IndexOf(big, beat) >= 0) { bp += (95f * Mathf.Exp(-e * 16f) + 48f) / R; o += Mathf.Sin(bp * 6.2832f) * Mathf.Exp(-e * 11f) * 0.55f; } else bp = 0f; if (beat % 4 == 2 || t == Tune7.Wedding && beat % 2 == 1) o += noise * Mathf.Exp(-e * 42f) * 0.2f;
                if (t == Tune7.Concert) { float bf = root * 0.25f * Mathf.Pow(2f, mel[s / 8 * 8] / 12f); o += Mathf.Sin(x * bf * 6.2832f) * 0.22f; } if (t == Tune7.Fans) o += noise * 0.035f;
                lp += (o - lp) * 0.55f; d[i] = Mathf.Clamp(lp, -0.95f, 0.95f);
            }
            for (int i = 0; i < 200; i++) { d[i] *= i / 200f; d[n - 1 - i] *= i / 200f; } AudioClip c = AudioClip.Create("sokak " + t, n, 1, R, false); c.SetData(d, 0); return c;
        }
    }

    public partial class CityPlus
    {
        // ------------------------------------------------------------------ 93 wedding, match night, street market
        float nextEvent; string ev = ""; float evEnd, honk, think; Transform evRoot; readonly List<Man> crowd = new List<Man>(); readonly List<Vehicle> convoy = new List<Vehicle>(); Vector3 evAt; float evYaw; int spotsBefore = -1; Vector3 convoyTo; bool gift; int marketDay = -1; Color club;
        public static string Event { get { return I != null ? I.ev : ""; } }
        void TickEvent(float dt)
        {
            if (ev.Length == 0)
            {
                if (Time.time < nextEvent || !Calm || G.Wanted > 0 || RealJobs.Busy || InteriorManager.I.Inside) return; float h = Hour; nextEvent = Time.time + 60f; int day = Mathf.FloorToInt(Time.time / 900f);
                if (h > 8f && h < 14.5f && marketDay != day && dice.Next(3) > 0) { marketDay = day; StartEvent("pazar"); } else if (h > 18.5f && h < 22.5f && dice.Next(2) == 0) StartEvent("mac"); else if (h > 11f && h < 22f) StartEvent("dugun"); return;
            }
            float far = (evAt - Me).magnitude; if (Time.time > evEnd || far > 260f || ev == "pazar" && Hour > 17f || place < 0) { EndEvent(); return; }
            for (int i = 0; i < crowd.Count; i++)
            {
                Man k = crowd[i]; if (k.t == null) continue; float x = Time.time;
                if (ev == "dugun" && i >= 3) { int row = crowd.Count - 3; float a = (i - 3) / (float)row * 3.9f + x * 0.16f; Vector3 p = evAt + new Vector3(Mathf.Cos(a) * 3.3f, 0f, Mathf.Sin(a) * 3.3f); p.y = k.to.y; float hop = Mathf.Abs(Mathf.Sin(x * 5.2f)); k.t.position = p; k.t.rotation = Quaternion.LookRotation(evAt - new Vector3(p.x, evAt.y, p.z) + Vector3.Cross(Vector3.up, p - evAt) * 0.3f); k.r.transform.localPosition = Vector3.up * hop * 0.07f; k.r.anim.SetMove(0.9f, true); if (Time.frameCount % 70 == i * 4) k.r.anim.PlayGesture(CharacterAnimator.Gesture.Panic, 1.3f); }
                else if (ev == "mac") { k.r.transform.localPosition = Vector3.up * Mathf.Abs(Mathf.Sin(x * 4.4f + i * 0.15f)) * 0.2f; if (Time.frameCount % 100 == i * 7 % 100) k.r.anim.PlayGesture(CharacterAnimator.Gesture.Wave, 1.4f); }
            }
            honk -= dt; if (convoy.Count > 0) Drive(); if (honk < 0f) { honk = ev == "pazar" ? 5f + (float)dice.NextDouble() * 5f : 0.5f + (float)dice.NextDouble() * 1.6f; if (ev == "pazar") { if (far < 45f && !InteriorManager.I.Inside) Say("Pazarcı", One(new[] { "Domatese gel domatese! Kilosu iki dolar!", "Gel abla gel, bunlar bahçeden bu sabah!", "Karpuz kesmece, tatlı çıkmazsa para yok!", "Batan geminin malları bunlar!", "Ye de bak, ye de bak! Parayla değil sırayla!", "Limon limon! Sulu limon!" }), 3f); } else if (convoy.Count > 0) { Vehicle v = convoy[dice.Next(convoy.Count)]; if (v != null) Sound(Sfx.Horn, v.transform.position, 0.6f, 0.9f + (float)dice.NextDouble() * 0.3f); } }
        }
        void Drive()
        {
            think -= Time.deltaTime; if (think > 0f) return; think = 0.4f; Vehicle a = null; for (int i = 0; i < convoy.Count; i++) { Vehicle v = convoy[i]; if (v == null || v.driver != null || v.body == null && v.def == null) { convoy.RemoveAt(i--); continue; } if (a == null) { if ((v.transform.position - convoyTo).magnitude < 20f || convoyTo == Vector3.zero) { Vector3 q; float y; if (StreetSpot.Lane(v.transform.position + v.transform.forward * 70f + UnityEngine.Random.insideUnitSphere * 30f, out q, out y)) convoyTo = q; } v.aiTarget = convoyTo; v.aiSpeed = 7f; } else { float d = (a.transform.position - v.transform.position).magnitude; v.aiTarget = a.transform.position - a.transform.forward * 5f; v.aiSpeed = d < 10f ? 2f : d > 24f ? 11f : 7f; } a = v; }
        }
        public void StartEvent(string what)
        {
            EndEvent(); Vector3 c = Me; if (!Plot(c, 14f, 170f, what == "pazar" ? 8f : 4.5f, what == "pazar" ? 5f : 4.5f, out evAt, out evYaw, 500)) { Debug.Log("[Sehir+] " + what + " icin yer yok"); return; } ev = what; evEnd = Time.time + (what == "pazar" ? 420f : 170f); spotsBefore = spots.Count; evRoot = new GameObject("SokakOlayi").transform; evRoot.SetParent(root, false); convoyTo = Vector3.zero; honk = 1f; gift = false;
            if (what == "dugun")
            {
                CharacterStyle bride = CharacterBuilder.RandomStyle(new System.Random(5)); bride.female = true; bride.shirt = bride.pants = Color.white; CharacterStyle groom = CharacterBuilder.RandomStyle(new System.Random(8)); groom.female = false; groom.shirt = groom.pants = C(0.06f, 0.06f, 0.08f); crowd.Add(Person(Feet(evAt + new Vector3(-0.5f, 0f, 0f)), 180f, groom, evRoot)); crowd.Add(Person(Feet(evAt + new Vector3(0.5f, 0f, 0f)), 180f, bride, evRoot)); Transform sk = new GameObject("Gelinlik").transform; sk.SetParent(crowd[1].t, false); MeshFactory.Cylinder(sk, "Etek", new Vector3(0f, 0.5f, 0f), 0.36f, 0.95f, M(Color.white), 14, false); Man dav = Person(Feet(evAt + new Vector3(0f, 0f, 1.7f)), 180f, null, evRoot); crowd.Add(dav); GameObject dr = MeshFactory.Cylinder(dav.r.torso, "Davul", new Vector3(0f, 0.1f, 0.34f), 0.32f, 0.36f, M(C(0.7f, 0.15f, 0.12f)), 16, false); dr.transform.localRotation = Quaternion.Euler(0f, 0f, 90f); dav.r.anim.PlayGesture(CharacterAnimator.Gesture.Point, 3f);
                for (int i = 0; i < 11; i++) crowd.Add(Person(Feet(evAt + Quaternion.Euler(0f, i * 32f, 0f) * Vector3.forward * 3.3f), 0f, null, evRoot)); Music(crowd[2].t, Tune7.Wedding, 0.85f, 70f); Convoy(5, C(1f, 1f, 1f), true); Add(evAt + new Vector3(0f, 0f, -1f), 5.6f, () => gift ? "Halaydasın!  ·  tebrikler" : "[E]  Takı tak ve halaya gir  ·  $50", () => { if (gift) return; if (!G.SpendMoney(50)) { G.Notify("Takı takacak paran yok, yine de alkışla.", UITheme.Muted); return; } gift = true; G.AddXp(35); Say("Damat", "Allah razı olsun kardeşim! Gel, halayın başına geç!"); Sound(Sfx.Success); if (Pl.Avatar != null) Pl.Avatar.anim.PlayGesture(CharacterAnimator.Gesture.Panic, 4f); G.HealPlayer(20); }); G.Notify("Yakında düğün var! Davul zurna sesini takip et.", UITheme.Amber);
            }
            else if (what == "mac")
            {
                club = One(new[] { C(0.85f, 0.1f, 0.12f), C(0.1f, 0.35f, 0.85f), C(0.95f, 0.75f, 0.1f), C(0.1f, 0.6f, 0.25f) }); for (int i = 0; i < 16; i++) { CharacterStyle s = CharacterBuilder.RandomStyle(new System.Random(dice.Next())); s.shirt = i % 3 == 0 ? Color.white : club; Man k = Person(Feet(evAt + new Vector3((i % 4 - 1.5f) * 1.5f + (float)dice.NextDouble() * 0.5f, 0f, (i / 4 - 1.5f) * 1.5f)), (float)dice.NextDouble() * 60f + 150f, s, evRoot); crowd.Add(k); if (i % 4 == 0 && k.r.handR != null) { Transform f = new GameObject("Bayrak").transform; f.SetParent(k.t, false); f.localPosition = new Vector3(0.35f, 1.3f, 0.2f); B(f, "Sopa", 0f, 0.7f, 0f, 0.04f, 2.2f, 0.04f, MaterialLibrary.Wood); B(f, "Bez", 0.55f, 1.4f, 0f, 1.1f, 0.35f, 0.02f, M(club)); B(f, "Bez", 0.55f, 1.05f, 0f, 1.1f, 0.35f, 0.02f, M(Color.white)); } }
                for (int i = 0; i < 2; i++) { GameObject m = new GameObject("Mesale"); m.transform.SetParent(evRoot, false); m.transform.position = evAt + new Vector3(i * 5f - 2.5f, 0.2f, -2.8f); VFX.Emitter(m.transform, Vector3.zero, new Color(1f, 0.35f, 0.25f, 0.7f), new Color(0.6f, 0.3f, 0.3f, 0.1f), 16f, 0.9f, 1.6f, 2.6f); Light l = m.AddComponent<Light>(); l.type = LightType.Point; l.color = C(1f, 0.3f, 0.2f); l.range = 13f; l.intensity = 14f; } Music(evRoot, Tune7.Fans, 0.8f, 75f).transform.position = evAt + Vector3.up; Convoy(4, club, false);
                Add(evAt, 5f, () => gift ? "ŞAMPİYON! ŞAMPİYON!" : "[E]  Tezahürata katıl", () => { if (gift) return; gift = true; G.AddXp(25); Say("Taraftar", "En büyük biziz! Sen de mi bizdensin? Zıpla zıpla!"); if (Pl.Avatar != null) Pl.Avatar.anim.PlayGesture(CharacterAnimator.Gesture.Panic, 4f); G.HealPlayer(10); }); G.Notify("Maç bitti! Taraftarlar sokakta kutlama yapıyor.", UITheme.Amber);
            }
            else
            {
                Transform t = new GameObject("Pazar").transform; t.SetParent(evRoot, false); t.SetPositionAndRotation(evAt, Quaternion.Euler(0f, evYaw, 0f)); string[] n = { "Domates", "Karpuz", "Limon", "Peynir", "Zeytin", "Çilek", "Balık", "Çiçek" }; Color[] c2 = { C(0.85f, 0.15f, 0.1f), C(0.15f, 0.45f, 0.15f), C(0.98f, 0.88f, 0.2f), C(0.96f, 0.93f, 0.82f), C(0.2f, 0.24f, 0.1f), C(0.9f, 0.1f, 0.2f), C(0.6f, 0.68f, 0.75f), C(0.95f, 0.4f, 0.7f) }; int[] price = { 2, 6, 2, 7, 4, 5, 9, 8 };
                for (int i = 0; i < 8; i++)
                {
                    int k = i; float x = -5.7f + (i % 4) * 3.8f, z = i < 4 ? 3.1f : -3.1f, s = i < 4 ? -1f : 1f; B(t, "Tezgah", x, 0.42f, z, 2.9f, 0.84f, 1.1f, MaterialLibrary.Wood, true); foreach (float q in new[] { -1.45f, 1.45f }) { B(t, "Direk", x + q, 1.2f, z + 0.75f * -s, 0.06f, 2.4f, 0.06f, MaterialLibrary.Metal); B(t, "Direk", x + q, 1.35f, z + 0.9f * s, 0.06f, 2.7f, 0.06f, MaterialLibrary.Metal); } GameObject te = B(t, "Tente", x, 2.52f, z + 0.1f * s, 3.5f, 0.05f, 2.5f, M(Color.HSVToRGB(i * 0.21f % 1f, 0.6f, 0.9f))); te.transform.localRotation = Quaternion.Euler(-8f * s, 0f, 0f); for (int g = 0; g < 15; g++) MeshFactory.Sphere(t, "Mal", new Vector3(x - 1.1f + (g % 5) * 0.55f, 0.94f + (g / 5) * 0.05f, z + (g / 5 - 1) * 0.32f), Vector3.one * (k == 1 ? 0.42f : 0.27f), M(Color.Lerp(c2[k], Color.black, (g * 7 % 5) * 0.05f)));
                    Man p = Person(Feet(t.TransformPoint(new Vector3(x, 0f, z - 1.05f * s))), evYaw + (s > 0f ? 0f : 180f), null, evRoot); p.r.anim.SetTalking(true); crowd.Add(p); Vector3 at = Feet(t.TransformPoint(new Vector3(x, 0.1f, z + 1.2f * s))); Add(at, 1.7f, () => "[E]  " + n[k] + " al  ·  $" + price[k], () => { if (!G.SpendMoney(price[k])) { G.Notify("Paran yetmiyor.", UITheme.Bad); return; } Sound(Sfx.Cash, 0.5f); if (k == 7) { G.AddXp(12); G.Notify("Bir demet çiçek aldın, mis gibi.", UITheme.Good); } else { G.HealPlayer(3 + price[k] * 2); G.Notify(n[k] + " aldın  ·  can +" + (3 + price[k] * 2), UITheme.Good); } if (dice.Next(4) == 0) Say("Pazarcı", "Bu da benden olsun, yine beklerim!"); });
                }
                for (int i = 0; i < 7; i++) crowd.Add(Person(Feet(t.TransformPoint(new Vector3((float)dice.NextDouble() * 12f - 6f, 0f, (float)dice.NextDouble() * 2.4f - 1.2f))), dice.Next(360), null, evRoot)); G.Notify("Semt pazarı kuruldu! Yakında, haritada işaretli.", UITheme.Amber); if (!Waypoint.HasTarget) Waypoint.Set(evAt);
            }
            Debug.Log("[Sehir+] olay " + ev + " " + evAt + " kisi " + crowd.Count + " konvoy " + convoy.Count);
        }
        void Convoy(int n, Color ribbon, bool wedding)
        {
            Vector3 at; float yaw; if (!StreetSpot.Lane(evAt, out at, out yaw)) return; Vector3 f = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward; for (int i = 0; i < n; i++)
            {
                Vector3 p; float y; if (!StreetSpot.Lane(at - f * (9f * i), out p, out y)) continue; if (Physics.CheckSphere(p + Vector3.up * 1.2f, 2f, 1 << Pedestrian.VehicleLayer)) continue; Vehicle v = VehicleFactory.Spawn(wedding && i == 0 ? "sport" : One(new[] { "sedan", "coupe", "suv" }), p + Vector3.up * 0.4f, y, false, true); if (v == null) continue; v.aiTarget = p + f * 60f; v.aiSpeed = 6f; convoy.Add(v); float w = v.def.width, l = v.def.length; Transform t = v.transform; Material m = M(ribbon); for (int s = -1; s <= 1; s += 2) { GameObject b = B(t, "Serit", s * w * 0.2f, 0.72f, l * 0.33f, 0.07f, 0.03f, l * 0.3f, m); b.transform.localRotation = Quaternion.Euler(4f, -s * 24f, 0f); } if (wedding && i == 0) for (int k = 0; k < 7; k++) MeshFactory.Sphere(t, "Cicek", new Vector3((k % 4 - 1.5f) * 0.18f, 0.86f, l * 0.3f + (k / 4) * 0.16f), Vector3.one * 0.17f, M(k % 2 == 0 ? Color.white : C(0.95f, 0.4f, 0.6f))); if (!wedding) { B(t, "Sopa", w * 0.45f, 1.7f, -0.3f, 0.03f, 1.1f, 0.03f, MaterialLibrary.Wood); B(t, "Bayrak", w * 0.45f, 2.05f, -0.75f, 0.02f, 0.5f, 0.85f, m); }
            }
        }
        void EndEvent()
        {
            if (ev.Length == 0) return; if (spotsBefore >= 0 && spots.Count > spotsBefore) spots.RemoveRange(spotsBefore, spots.Count - spotsBefore); spotsBefore = -1; crowd.Clear(); if (evRoot != null) Destroy(evRoot.gameObject); foreach (Vehicle v in convoy) if (v != null && v.driver == null) Destroy(v.gameObject, (v.transform.position - Me).magnitude < 60f ? 25f : 0f); convoy.Clear(); ev = ""; nextEvent = Time.time + 200f + dice.Next(160);
        }

        // ------------------------------------------------------------------ 95 opening hours: shutters at night
        class Shutter { public GameObject g; public Transform p; public ShopInstance s; public float k, h; } readonly List<Shutter> shutters = new List<Shutter>(); float shutT; public static bool QaOpen;
        static readonly HashSet<ShopKind> Always = new HashSet<ShopKind> { ShopKind.Pharmacy, ShopKind.Gas, ShopKind.Hospital, ShopKind.Police, ShopKind.Market, ShopKind.Airport, ShopKind.Hotel, ShopKind.Apartment, ShopKind.Casino, ShopKind.Bar, ShopKind.Marina, ShopKind.Arcade, ShopKind.Bowling, ShopKind.Cinema };
        static bool Night { get { float h = Hour; return h >= 23f || h < 7f; } }
        public static bool Closed(ShopInstance s) { return s != null && I != null && I.place >= 0 && !QaOpen && G != null && !G.OnlineMode && !StoryMode.On && !RealJobs.Busy && Night && !Always.Contains(s.kind); }
        public static string ClosedText(ShopInstance s) { return s.name + "  ·  KAPALI  ·  07:00'de açılır"; }
        void TickShutters(float dt)
        {
            foreach (Shutter s in shutters) { if (s.g == null) continue; float want = Closed(s.s) ? 1f : 0f; if (s.k == want) continue; s.k = Mathf.MoveTowards(s.k, want, dt * 0.7f); Pose(s); } shutT -= dt; if (shutT > 0f) return; shutT = 1.1f;
            for (int i = shutters.Count - 1; i >= 0; i--) { Shutter s = shutters[i]; if (s.g == null || s.k <= 0f && !Closed(s.s) || (s.g.transform.position - Me).sqrMagnitude > 130f * 130f) { if (s.g != null) Destroy(s.g); shutters.RemoveAt(i); } }
            if (!Night || InteriorManager.I.Inside) return; List<ShopInstance> all = place == 2 ? NomiCity.MapPlaces : place == 1 ? OrtakoyMap.I.shops : G.City.Shops; int made = 0; foreach (ShopInstance s in all) { if (!Closed(s) || (s.entrance - Me).sqrMagnitude > 90f * 90f || shutters.Exists(q => q.s == s)) continue; if (Put(s)) if (++made > 3) return; }
        }
        bool Put(ShopInstance s)
        {
            Transform bay; float w; Vector3 at, n; if (ShopPortals.Bay(s, out bay, out w)) { at = bay.TransformPoint(new Vector3(0f, 0f, -0.18f)); n = -bay.forward; w += 0.1f; } else { Vector3 d = s.center - s.entrance; d.y = 0f; if (d.sqrMagnitude < 0.2f) return false; d.Normalize(); RaycastHit h; Vector3 o = Feet(s.entrance + Vector3.up * 0.2f, 1.5f) + Vector3.up * 1.2f; if (!Physics.Raycast(o - d * 0.6f, d, out h, 9f, GroundMask, QueryTriggerInteraction.Ignore) || Mathf.Abs(h.normal.y) > 0.3f) { shutters.Add(new Shutter { s = s, g = new GameObject("KepenkYok"), k = 1f }); shutters[shutters.Count - 1].g.transform.SetParent(root, false); shutters[shutters.Count - 1].g.transform.position = s.entrance; return false; } n = new Vector3(h.normal.x, 0f, h.normal.z).normalized; at = new Vector3(h.point.x, o.y - 1.2f, h.point.z) + n * 0.14f; w = 2.6f; }
            Transform t = Group("Kepenk", at, Mathf.Atan2(-n.x, -n.z) * Mathf.Rad2Deg); Material steel = MaterialLibrary.CarPaint(C(0.5f, 0.52f, 0.55f)), dark = MaterialLibrary.CarPaint(C(0.32f, 0.34f, 0.37f)); const float H = 2.75f; Transform p = new GameObject("Panel").transform; p.SetParent(t, false); p.localPosition = new Vector3(0f, H, 0f); GameObject bx = B(p, "Sac", 0f, -H * 0.5f, 0f, w, H, 0.05f, steel, true); bx.layer = 0; for (int i = 0; i < 17; i++) B(p, "Dilim", 0f, -0.1f - i * 0.16f, -0.035f, w, 0.05f, 0.03f, dark); B(t, "Kutu", 0f, H + 0.1f, 0f, w + 0.1f, 0.26f, 0.26f, dark); Shutter u = new Shutter { g = t.gameObject, p = p, s = s, h = H }; bool now = (at - Me).magnitude > 25f; u.k = now ? 1f : 0f; Pose(u); shutters.Add(u); return true;
        }
        static void Pose(Shutter s) { if (s.p != null) s.p.localScale = new Vector3(1f, Mathf.Max(0.03f, s.k), 1f); }

        // ------------------------------------------------------------------ 125 the sounds of the quarters
        readonly List<KeyValuePair<Vector3, int>> horns = new List<KeyValuePair<Vector3, int>>(); float hornT = 20f;
        void Horns()
        {
            hornT = 12f; if (place == 0) { if (Ferry.InLosAngeles != null) horns.Add(new KeyValuePair<Vector3, int>(Ferry.InLosAngeles.transform.position, 0)); horns.Add(new KeyValuePair<Vector3, int>(FunZone.KartStart, 1)); } else if (place == 1) { if (Ferry.InOrtakoy != null) horns.Add(new KeyValuePair<Vector3, int>(Ferry.InOrtakoy.transform.position, 0)); } else if (place == 2) { horns.Add(new KeyValuePair<Vector3, int>(new Vector3(60f, 0f, 10340f), 0)); horns.Add(new KeyValuePair<Vector3, int>(NomiCity.Spawn, 2)); }
        }
        int bellHour = -1;
        void TickSounds(float dt)
        {
            int h = Mathf.FloorToInt(Hour); if (h != bellHour) { bool first = bellHour < 0; bellHour = h; if (!first && place == 2 && h >= 8 && h <= 21 && !InteriorManager.I.Inside) StartCoroutine(Clock((h - 1) % 12 + 1)); }
            hornT -= dt; if (hornT > 0f || horns.Count == 0 || InteriorManager.I.Inside) return; hornT = 14f + (float)dice.NextDouble() * 26f; KeyValuePair<Vector3, int> b = horns[dice.Next(horns.Count)]; float d = (b.Key - Me).magnitude; if (d > (b.Value == 0 ? 420f : 170f)) return; Vector3 at = Vector3.MoveTowards(Me, b.Key, Mathf.Min(d, 34f)) + Vector3.up * 4f; float v = Mathf.Lerp(0.85f, 0.12f, d / (b.Value == 0 ? 420f : 170f));
            if (b.Value == 0) Sound(Sfx.Horn, at, v, 0.38f + (float)dice.NextDouble() * 0.1f); else if (b.Value == 1 && Hour > 9f && Hour < 23f) StartCoroutine(Fun(at, v));
        }
        IEnumerator Fun(Vector3 at, float v) { for (int i = 0; i < 4; i++) { Sound(Sfx.Scream, at + UnityEngine.Random.insideUnitSphere * 5f, v * 0.4f, 1.1f + (float)dice.NextDouble() * 0.6f); yield return new WaitForSeconds(0.12f + (float)dice.NextDouble() * 0.3f); } }
        IEnumerator Clock(int n) { Vector3 at = NomiCity.Spawn + Vector3.up * 30f; float v = Mathf.Lerp(0.6f, 0.05f, (at - Me).magnitude / 420f); if (v < 0.07f) yield break; for (int i = 0; i < n; i++) { Sound(Sfx.MetalPing, Vector3.MoveTowards(Me, at, 25f), v, 0.32f); yield return new WaitForSeconds(1.5f); } }

        // ------------------------------------------------------------------ 90 the shopkeepers know you
        static string Key(ShopInstance s) { return "esnaf" + s.name; }
        public static void Visit(ShopInstance s)
        {
            if (s == null || G == null || G.OnlineMode || StoryMode.InMission) return; string k = Key(s); int n = SlotPrefs.GetInt(k); if (n < 0) { Say("Esnaf", One(new[] { "Sen... Beni soyan sen değil miydin?! Gözüm üstünde!", "Ellerini göreyim! Geçen seferi unutmadım.", "Bir daha kasaya yaklaşırsan polisi ararım!" })); SlotPrefs.SetInt(k, n + 1); return; }
            SlotPrefs.SetInt(k, n + 1); if (n == 2) Say("Esnaf", "Hoş geldin! Yavaş yavaş müdavim oluyorsun ha."); else if (n > 2 && n % 5 == 4) { Say("Esnaf", CharacterSwitch.ActiveName + ", hoş geldin! Çayın benden, otur soluklan."); G.HealPlayer(20); } else if (n > 2 && dice.Next(2) == 0) Say("Esnaf", One(new[] { "Ooo, kimler gelmiş! Her zamankinden mi?", "Hoş geldin " + CharacterSwitch.ActiveName + ", gözümüz yollarda kaldı!", "Selam komşu! Bugün iyi gördüm seni." }));
        }
        public static void Robbed(ShopInstance s) { if (s != null) SlotPrefs.SetInt(Key(s), -4); }

        // ------------------------------------------------------------------ tests: komut sehirarti ...
        public IEnumerator Qa(string[] q)
        {
            string a = q.Length > 2 ? q[2] : "", rest = q.Length > 3 ? string.Join(" ", q, 3, q.Length - 3) : ""; if (a == "olay") { yield return null; StartEvent(rest); if (ev.Length > 0) Pl.Teleport(evAt + Quaternion.Euler(0f, 0f, 0f) * new Vector3(0f, 0.4f, ev == "pazar" ? -0.5f : -8f), 0f); }
            else if (a == "git") { bool ok = false; foreach (Spot s in spots) { string t = s.say(); if (t != null && t.IndexOf(rest, StringComparison.OrdinalIgnoreCase) >= 0) { Pl.Teleport(s.p + Vector3.up * 0.3f, 0f); ok = true; break; } } Debug.Log("[Senaryo] sehir nokta " + rest + " " + ok); }
            else if (a == "e") { Spot b = null; float best = 1e9f; foreach (Spot s in spots) { float d = (s.p - Me).sqrMagnitude; if (d < best) { best = d; b = s; } } if (b != null) { Debug.Log("[Senaryo] sehir e " + b.say()); b.act(); } }
            else if (a == "oyun") yield return QaFun(rest); else if (a == "gemi") ShipCome(); else if (a == "fener") MarchStart(); else if (a == "karanlik") BlackoutStart(); else if (a == "firtina") StormStart(); else if (a == "dondur") FreezeStart(); else if (a == "seyyar") SellerStart(0); else if (a == "turist") tour7 = 0f; else if (a == "kurye") courier7 = 0f;
            else if (a == "park") Pl.Teleport(park + Quaternion.Euler(0f, parkYaw, 0f) * new Vector3(0f, 0.4f, 8f), parkYaw + 180f); else if (a == "set") Pl.Teleport(S(0f, 0.4f, -12f), setYaw); else if (a == "figuran") StartCoroutine(Extra()); else if (a == "dublor") StartCoroutine(Stunt()); else if (a == "nokta") Pl.Teleport(S(float.Parse(q[3], System.Globalization.CultureInfo.InvariantCulture), float.Parse(q[4], System.Globalization.CultureInfo.InvariantCulture), float.Parse(q[5], System.Globalization.CultureInfo.InvariantCulture)), setYaw);
            else if (AptQa(a, rest)) yield return new WaitForSecondsRealtime(a == "tirman" ? 0f : 0.6f); else if (a == "ders") EnterSchool(); else if (a == "teneffus") { sStage = 2; Post(); Pl.Teleport(SchoolAt + new Vector3(-6.5f, 0.1f, 0f), 90f); } else if (a == "zil") { StartCoroutine(Bell7(schoolDoor)); StartCoroutine(Exit7()); Pl.Teleport(schoolOut + (schoolOut - schoolDoor).normalized + new Vector3(0f, 0.3f, 0f), 0f); } else if (a == "lobi") Pl.Teleport(LobbyAt + new Vector3(float.Parse(q[3], System.Globalization.CultureInfo.InvariantCulture), float.Parse(q[4], System.Globalization.CultureInfo.InvariantCulture), float.Parse(q[5], System.Globalization.CultureInfo.InvariantCulture)), 0f); else if (a == "konser") Pl.Teleport(concertAt + Vector3.up * 0.4f, 0f); else if (a == "dost") yield return Companions.I.Qa(q); else if (a == "dukkan") { foreach (ShopInstance s in place == 1 ? OrtakoyMap.I.shops : G.City.Shops) if (!Always.Contains(s.kind)) { Pl.Teleport(s.entrance + (s.entrance - s.center).normalized * 5f + Vector3.up * 0.4f, Mathf.Atan2(s.center.x - s.entrance.x, s.center.z - s.entrance.z) * Mathf.Rad2Deg); Debug.Log("[Senaryo] dukkan " + s.name + " kapali=" + Closed(s)); break; } }
            yield return new WaitForSecondsRealtime(0.4f); Debug.Log("[Senaryo] sehirarti " + a + " yer=" + place + " olay=" + ev + " kepenk=" + shutters.Count + " cocuk=" + kids.Count + " ogrenci=" + pupils.Count + " ben=" + Me);
        }
    }

    // ==================================================================== 91 a pet, 92 a friend
    /// <summary>7.7: the adopted dog or cat and the friend you called: they follow, ride along, and the friend eats, races and comes to the cinema.</summary>
    public class Companions : MonoBehaviour
    {
        public static Companions I; static GameManager G { get { return GameManager.I; } } static PlayerController Pl { get { return GameManager.I.Player; } } static Vector3 Me { get { return GameManager.I.Player.transform.position; } }
        public static readonly string[] Friends = { "Kaan", "Elif", "Deniz", "Mert" }; static readonly System.Random dice = new System.Random(); const int GroundMask = ~((1 << 2) | (1 << Pedestrian.VehicleLayer) | (1 << Pedestrian.PedestrianLayer));
        void Awake() { I = this; }

        // ---- pet
        Animal pet; string petName { get { return SlotPrefs.GetString("petAd", ""); } } float petT, petBack; bool petInCar; int ver = -1;
        public static bool HasPet { get { return SlotPrefs.GetInt("pet") > 0; } } public static string PetName { get { return SlotPrefs.GetString("petAd", ""); } }
        static readonly string[] DogNames = { "Karabaş", "Paşa", "Fındık", "Zeytin" }, CatNames = { "Pamuk", "Tekir", "Mırnav", "Duman" };
        void MakePet(Vector3 at) { if (pet != null) Destroy(pet.gameObject); bool dog = SlotPrefs.GetInt("pet") == 1; pet = Animal.Create(dog ? Animal.Kind.Dog : Animal.Kind.Cat, at, SlotPrefs.GetInt("petTohum", 7)); pet.name = "Evcil"; pet.owned = true; Transform r = pet.transform.Find("Body"); if (r != null) MeshFactory.Box(r, "Tasma", new Vector3(0f, dog ? 0.58f : 0.34f, dog ? 0.27f : 0.17f), new Vector3(dog ? 0.22f : 0.14f, dog ? 0.2f : 0.12f, 0.05f), MaterialLibrary.CarPaint(new Color(0.85f, 0.1f, 0.15f))); }
        void Adopt(Animal a) { bool dog = a.kind == Animal.Kind.Dog; SlotPrefs.SetInt("pet", dog ? 1 : 2); SlotPrefs.SetInt("petTohum", a.seed); SlotPrefs.SetString("petAd", (dog ? DogNames : CatNames)[dice.Next(4)]); Vector3 p = a.transform.position; Destroy(a.gameObject); MakePet(p); G.AddXp(40); G.Notify(PetName + " artık senin! Peşinden gelecek, arabaya da binecek.", UITheme.Good); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(dog ? Sfx.DogBark : Sfx.Meow, 0.8f); }
        public static void Release() { SlotPrefs.SetInt("pet", 0); if (I != null && I.pet != null) { I.pet.owned = false; I.pet = null; } }
        void TickPet(float dt, bool free)
        {
            if (ver != SlotPrefs.Version) { ver = SlotPrefs.Version; if (pet != null) Destroy(pet.gameObject); pet = null; }
            if (!HasPet) { if (!free) return; Animal b = null; float best = 2.4f; foreach (Animal a in Animal.All) if (a != null && !a.IsDead && a.kind != Animal.Kind.Pigeon) { float d = (a.transform.position - Me).magnitude; if (d < best) { best = d; b = a; } } if (b != null && !Pl.IsSprinting) { b.Calm(); G.Hud.SetPrompt("[E]  Sahiplen  ·  " + (b.kind == Animal.Kind.Dog ? "sokak köpeği" : "sokak kedisi")); if (GInput.GetKeyDown(KeyCode.E)) Adopt(b); } return; }
            if (InteriorManager.I.Inside) return; if (pet == null) { if (petBack > 0f) { petBack -= dt; return; } RaycastHit h; Vector3 p = Me - Pl.transform.forward * 2.5f; if (G.InVehicle) return; if (Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out h, 6f, GroundMask, QueryTriggerInteraction.Ignore)) p = h.point; MakePet(p); return; }
            if (pet.IsDead) { G.Notify(PetName + " yaralandı, veteriner ilgileniyor. Birazdan döner.", UITheme.Bad); pet = null; petBack = 60f; return; }
            Vehicle v = Pl.CurrentVehicle; if (v != null) { if (!petInCar) { bool room = v.def.cls != VehicleClass.Bike && !v.isTank; pet.Ride(v.transform, room ? new Vector3(v.def.width * 0.2f, 0.35f, -v.def.length * 0.2f) : Vector3.zero, room); petInCar = true; } return; }
            if (petInCar) { petInCar = false; pet.Ride(null, Vector3.zero, true); pet.transform.position = Me + Pl.transform.right * 1.6f; }
            Vector3 to = Me - pet.transform.position; if (to.magnitude > 45f) { pet.transform.position = Me - Pl.transform.forward * 3f; } pet.Follow(Me - Pl.transform.forward * 1.2f + Pl.transform.right * 1f, Pl.IsSprinting ? 6.6f : to.magnitude > 6f ? 5f : 2.4f);
            if (free && to.magnitude < 1.7f && !Pl.IsSprinting && Pl.StandingStill && Time.time > petT) { G.Hud.SetPrompt("[E]  " + PetName + " ile ilgilen"); if (GInput.GetKeyDown(KeyCode.E)) { petT = Time.time + 8f; bool dog = SlotPrefs.GetInt("pet") == 1; if (AudioManager.I != null) AudioManager.I.PlaySfx(dog ? Sfx.DogBark : Sfx.Meow, pet.transform.position, 0.7f, 1.15f); G.HealPlayer(3); G.Notify(PetName + (dog ? " kuyruğunu sallıyor!" : " mırıldanıyor!"), UITheme.Good); } }
        }

        // ---- friend
        class Buddy { public string name; public Transform t; public CharacterRig r; public bool inCar; public float lines; } Buddy bud; int racing; Vector3 raceTo; float coming = -1f; string who = ""; GameObject mark; Vector3 lastPos;
        public static string FriendState { get { return I == null ? "" : I.bud != null ? I.bud.name : I.coming > 0f ? "?" : ""; } } public static Transform FriendBody { get { return I != null && I.bud != null ? I.bud.t : null; } }
        public static void Call(string name) { if (I == null) return; if (I.bud != null || I.coming > 0f) { G.Notify("Bir arkadaşın zaten yanında.", UITheme.Muted); return; } I.who = name; I.coming = 9f; Subtitles.Say(name, "Alo? Tamam, hemen geliyorum, bekle beni!", UITheme.Cyan, 4f); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Phone, 0.5f); }
        static CharacterStyle Look(string n) { CharacterStyle s = CharacterBuilder.RandomStyle(new System.Random(n.GetHashCode() & 0xffff)); s.female = n == "Elif" || n == "Deniz"; s.shirt = n == "Kaan" ? new Color(0.15f, 0.35f, 0.75f) : n == "Elif" ? new Color(0.85f, 0.35f, 0.5f) : n == "Deniz" ? new Color(0.2f, 0.65f, 0.55f) : new Color(0.85f, 0.55f, 0.15f); s.skin = new Color(0.86f, 0.67f, 0.54f); return s; }
        void Arrive() { Vector3 at; float yaw; if (!StreetSpot.Find(Me, 14f, 45f, false, out at, out yaw)) at = Me - Pl.transform.forward * 6f; GameObject g = new GameObject("Arkadas"); g.transform.position = at; CharacterRig r = CharacterBuilder.Build(g.transform, Look(who), false, "IsKisi"); r.transform.localPosition = Vector3.zero; bud = new Buddy { name = who, t = g.transform, r = r, lines = Time.time + 25f }; lastPos = at; Subtitles.Say(who, "Geldim! Ne yapıyoruz bakalım?", UITheme.Cyan); }
        public static void Bye(bool say = true) { if (I == null || I.bud == null) return; Buddy b = I.bud; I.bud = null; I.racing = 0; if (I.mark != null) Destroy(I.mark); if (say) Subtitles.Say(b.name, "Ben kaçtım, görüşürüz! Ararsın yine.", UITheme.Cyan); b.t.SetParent(null, true); Destroy(b.t.gameObject, 0.4f); }
        static readonly string[] Chat = { "Bu şehirde hep trafik var ya.", "Acıktım, bir şeyler mi yesek?", "Geçen gün maçta üç gol attım, inanmazsan sor.", "Şu binaya bak, ne kadar yüksek!", "Sinemaya gidelim mi bir ara?", "Hadi yarışalım, bu sefer kesin geçerim seni!" }, Drive = { "Yavaş be! Kemerimi takayım!", "Müziği aç, müziği!", "Sağdan git, orası boş olur.", "Ehliyetin var değil mi senin?" };
        void TickFriend(float dt, bool free)
        {
            if (coming > 0f) { coming -= dt; if (coming <= 0f) { if (InteriorManager.I.Inside || G.InVehicle) coming = 3f; else Arrive(); } return; } if (bud == null) return; if (bud.t == null || G.OnlineMode || StoryMode.InMission) { Bye(false); return; } if (InteriorManager.I.Inside) return;
            Vehicle v = Pl.CurrentVehicle; Transform t = bud.t; if (v != null)
            {
                if (!bud.inCar) { float d = (t.position - v.transform.position).magnitude; if (v.def.cls == VehicleClass.Bike || v.isTank || v.air != null) { t.gameObject.SetActive(false); bud.inCar = true; t.SetParent(null, true); return; } if (d > 6f && d < 60f && v.SpeedKmh < 12f) { Go(v.transform.position, 6f, dt); return; } bud.inCar = true; bool seat = v.body != null && v.body.HasSeat; float k = seat ? v.body.SeatScale : 1f; t.SetParent(seat ? v.body.Car : v.transform, false); t.localRotation = Quaternion.identity; t.localScale = Vector3.one * k; t.localPosition = seat ? v.body.SeatLocal(1) - Vector3.up * 0.98f * k : RemotePlayer.SeatLocal(v.def, 1); bud.r.anim.SetSeated(true, 8f); Subtitles.Say(bud.name, "Bindim, bas gaza!", UITheme.Cyan, 3f); }
                if (Time.time > bud.lines) { bud.lines = Time.time + 35f + dice.Next(25); Subtitles.Say(bud.name, Drive[dice.Next(Drive.Length)], UITheme.Cyan, 3f); } Talk(v); return;
            }
            if (bud.inCar) { bud.inCar = false; t.gameObject.SetActive(true); t.SetParent(null, true); t.localScale = Vector3.one; t.rotation = Quaternion.identity; t.position = Me + Pl.transform.right * 1.8f; bud.r.anim.SetSeated(false); }
            if (racing > 0)
            {
                Vector3 a = raceTo - Me, b = raceTo - t.position; a.y = b.y = 0f; Go(raceTo, 5.6f, dt); if (a.magnitude < 3f || b.magnitude < 2f) { bool win = a.magnitude < 3f; racing = 0; Waypoint.Clear(); if (mark != null) Destroy(mark); Subtitles.Say(bud.name, win ? "Tamam tamam, kazandın! Ayakkabım kaydı sadece." : "Kazandım! Bir çay borcun var!", UITheme.Cyan); if (win) { G.AddMoney(100); G.AddXp(25); G.Notify("Yarışı kazandın  ·  +$100", UITheme.Good); } } return;
            }
            Vector3 to = Me - t.position; to.y = 0f; if (to.magnitude > 60f) t.position = Me - Pl.transform.forward * 4f; else if (to.magnitude > 2.4f) Go(Me, to.magnitude > 9f ? 6.4f : to.magnitude > 5f ? 4.2f : 1.7f, dt); else { bud.r.anim.SetMove(0f, true); if (to.sqrMagnitude > 0.1f) t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(to), dt * 4f); }
            if (Time.time > bud.lines) { bud.lines = Time.time + 40f + dice.Next(30); Subtitles.Say(bud.name, Chat[dice.Next(Chat.Length)], UITheme.Cyan, 3.5f); }
            if (free && to.magnitude < 2.6f && Pl.StandingStill) { G.Hud.SetPrompt("[E]  " + bud.name + " ile konuş"); if (GInput.GetKeyDown(KeyCode.E)) Menu(); }
        }
        // 7.10: the passenger talks about how you drive
        float talkAt, fast; float lastV; static readonly string[] Fast = { "Oğlum uçuyoruz, yavaşla biraz!", "Hızımız kaç? Yok yok, söyleme!", "Annem beni böyle görse eve almaz!" }, Bump = { "Ay! Dikkat etsene!", "Arabayı da yamulttun be!", "Kemer hayat kurtarır, gördün mü?" }, Slow = { "Yürüsek daha hızlı varırdık.", "Bu manzaraya bak, iyi ki çıkmışız.", "Ne güzel sürüyorsun, uykum geldi." }, Rain = { "Yağmurda yavaş git, yol kayıyor.", "Silecekleri açtın mı? Hah, tamam." };
        void Talk(Vehicle v)
        {
            float k = v.SpeedKmh, drop = lastV - k; lastV = k; if (Time.time < talkAt) return; string[] l = null; if (drop > 28f) l = Bump; else if (k > 135f) { fast += Time.deltaTime; if (fast > 2.5f) l = Fast; } else { fast = 0f; if (WeatherSystem.I != null && WeatherSystem.I.RainIntensity > 0.3f && k > 20f && dice.Next(900) == 0) l = Rain; else if (k > 12f && k < 45f && dice.Next(2400) == 0) l = Slow; }
            if (l == null) return; fast = 0f; talkAt = Time.time + 14f; bud.lines = Mathf.Max(bud.lines, Time.time + 12f); Subtitles.Say(bud.name, l[dice.Next(l.Length)], UITheme.Cyan, 3.5f);
        }
        void Go(Vector3 at, float s, float dt) { Transform t = bud.t; Vector3 d = at - t.position; d.y = 0f; if (d.magnitude < 0.2f) return; d.Normalize(); RaycastHit h; if (Physics.Raycast(t.position + Vector3.up * 0.6f, d, out h, 1f, GroundMask, QueryTriggerInteraction.Ignore)) d = Vector3.Cross(Vector3.up, h.normal) * (Vector3.Dot(Vector3.Cross(Vector3.up, h.normal), d) >= 0f ? 1f : -1f); Vector3 p = t.position + d * s * dt; if (Physics.Raycast(p + Vector3.up * 1.4f, Vector3.down, out h, 5f, GroundMask, QueryTriggerInteraction.Ignore)) p.y = h.point.y; t.position = p; t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(new Vector3(d.x, 0f, d.z)), dt * 9f); bud.r.anim.SetMove(s, true); }
        static InteriorManager.ChoiceOption O(string s, Action a, Color c) { return new InteriorManager.ChoiceOption(s, () => { InteriorManager.I.CloseChoice(); a(); }, c); }
        void Menu()
        {
            InteriorManager.I.ShowChoice(bud.name.ToUpperInvariant(), "Ne yapalım?", new List<InteriorManager.ChoiceOption> { O("YEMEK ISMARLA  ·  $25", Eat, UITheme.Good), O("SİNEMAYA GİDELİM", Cinema, UITheme.Violet), O("KOŞU YARIŞI  ·  $100", Race, UITheme.Amber), O("GÖRÜŞÜRÜZ", () => Bye(), UITheme.Muted) });
        }
        void Eat() { if (bud == null) return; if (!G.SpendMoney(25)) { Subtitles.Say(bud.name, "Paran yok mu? Neyse, bu seferlik ben ısmarlarım.", UITheme.Cyan); G.HealPlayer(20); return; } if (Pl.Avatar != null) Pl.Avatar.anim.PlayGesture(CharacterAnimator.Gesture.Drink, 3f); bud.r.anim.PlayGesture(CharacterAnimator.Gesture.Drink, 3f); G.HealPlayer(40); G.AddXp(12); Subtitles.Say(bud.name, "Eline sağlık! Dürüm efsaneymiş, bir dahakine benden.", UITheme.Cyan); }
        void Cinema() { ShopInstance s = RealJobs.Nearest(ShopKind.Cinema); if (s == null) { Subtitles.Say(bud.name, "Buralarda sinema yok ki!", UITheme.Cyan); return; } Waypoint.Set(s.entrance); Subtitles.Say(bud.name, "Süper! En yakın sinemayı haritada işaretledim.", UITheme.Cyan); }
        void Race() { Vector3 at; float yaw; if (!StreetSpot.Find(Me, 70f, 130f, false, out at, out yaw)) { Subtitles.Say(bud.name, "Burada yarışacak yer yok.", UITheme.Cyan); return; } raceTo = at; racing = 1; Waypoint.Set(at); mark = MeshFactory.Beacon(null, "Bitis", UITheme.Amber, 1.6f, 6f); mark.transform.position = at; foreach (Collider c in mark.GetComponentsInChildren<Collider>()) Destroy(c); Subtitles.Say(bud.name, "Işığa ilk varan kazanır. Üç, iki, bir... KOŞ!", UITheme.Cyan); }

        void LateUpdate()
        {
            if (G == null || G.Player == null || G.Phase != GamePhase.Playing || G.City == null || CityPlus.Place < 0) return; float dt = Time.deltaTime; bool free = G.CanControl && !G.IsModalOpen && !G.InVehicle && Pl.FunSeat == null && !InteriorManager.I.Inside && !StoryMode.InMission && G.Hud != null; if (G.OnlineMode) { if (pet != null) { Destroy(pet.gameObject); pet = null; } if (bud != null) Bye(false); return; } TickPet(dt, free); TickFriend(dt, free);
        }
        public IEnumerator Qa(string[] q)
        {
            string a = q.Length > 3 ? q[3] : ""; if (a == "pet") { Animal n = Animal.Create(q.Length > 4 && q[4] == "kedi" ? Animal.Kind.Cat : Animal.Kind.Dog, Me + Pl.transform.forward * 2f, 11); yield return new WaitForSecondsRealtime(0.3f); Adopt(n); } else if (a == "cagir") { Call("Kaan"); coming = 0.2f; yield return new WaitForSecondsRealtime(1f); if (bud != null) bud.t.position = Me + Pl.transform.right * 3f; } else if (a == "yaris") Race(); else if (a == "yemek") Eat(); else if (a == "bye") Bye();
            yield return new WaitForSecondsRealtime(0.4f); Debug.Log("[Senaryo] dost " + a + " pet=" + PetName + " petD=" + (pet != null ? (pet.transform.position - Me).magnitude.ToString("0.0") : "-") + " arkadas=" + FriendState + " d=" + (bud != null ? (bud.t.position - Me).magnitude.ToString("0.0") : "-") + " aracta=" + (bud != null && bud.inCar));
        }
    }
}
