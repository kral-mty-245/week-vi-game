using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 7.7: hats, glasses, coats, scarves, bags and shoes for the two playable characters, sized to the head and body they are
    /// put on (NOMI's are round and much bigger). What is worn is saved per character and shown to the others online.
    /// </summary>
    public static class Outfit
    {
        public static readonly string[] Slots = { "sapka", "gozluk", "mont", "atki", "canta", "ayak" };
        public class Item { public string id, name, cat; public int slot, value, price; public Color c; }
        public static readonly List<Item> All = new List<Item>();
        static Color C(float r, float g, float b) { return new Color(r, g, b); }
        static void A(int slot, int v, string name, int price, Color c) { All.Add(new Item { id = Slots[slot] + v, name = name, cat = new[] { "ŞAPKA", "GÖZLÜK", "MONT / TAKIM", "ATKI", "ÇANTA", "AYAKKABI" }[slot], slot = slot, value = v, price = price, c = c }); }
        static Outfit()
        {
            A(0, 1, "Beyzbol Şapkası · Pembe", 180, C(0.95f, 0.2f, 0.5f)); A(0, 2, "Beyzbol Şapkası · Siyah", 180, C(0.07f, 0.07f, 0.09f)); A(0, 3, "Bere · Turuncu", 140, C(0.95f, 0.42f, 0.1f)); A(0, 4, "Bere · Lacivert", 140, C(0.1f, 0.16f, 0.4f));
            A(0, 5, "Kovboy Şapkası", 420, C(0.45f, 0.28f, 0.14f)); A(0, 6, "Fötr Şapka", 380, C(0.16f, 0.16f, 0.18f)); A(0, 7, "Hasır Şapka", 220, C(0.88f, 0.74f, 0.45f)); A(0, 8, "Noel Şapkası", 90, C(0.8f, 0.06f, 0.08f)); A(0, 9, "Altın Taç", 15000, C(1f, 0.76f, 0.2f)); A(0, 10, "Kulaklık", 650, C(0.1f, 0.1f, 0.12f));
            A(1, 1, "Güneş Gözlüğü · Siyah", 200, C(0.02f, 0.02f, 0.03f)); A(1, 2, "Pilot Gözlüğü · Altın", 480, C(0.95f, 0.72f, 0.25f)); A(1, 3, "Yuvarlak Gözlük", 260, C(0.12f, 0.1f, 0.1f)); A(1, 4, "Neon Gözlük", 550, C(0.1f, 0.95f, 1f)); A(1, 5, "Kayak Gözlüğü", 600, C(1f, 0.45f, 0.1f));
            A(2, 1, "Deri Ceket", 1200, C(0.06f, 0.05f, 0.05f)); A(2, 2, "Kışlık Mont · Kırmızı", 950, C(0.72f, 0.1f, 0.1f)); A(2, 3, "Kışlık Mont · Haki", 950, C(0.3f, 0.33f, 0.2f)); A(2, 4, "Takım Elbise · Siyah", 3500, C(0.05f, 0.05f, 0.065f)); A(2, 5, "Takım Elbise · Beyaz", 3900, C(0.93f, 0.92f, 0.88f)); A(2, 6, "Fosforlu Yelek", 160, C(0.85f, 1f, 0.15f)); A(2, 7, "Kapüşonlu · Mor", 520, C(0.36f, 0.2f, 0.6f));
            A(3, 1, "Atkı · Kırmızı", 120, C(0.8f, 0.1f, 0.12f)); A(3, 2, "Atkı · Çizgili", 160, C(0.15f, 0.35f, 0.75f)); A(3, 3, "Altın Zincir", 5200, C(1f, 0.76f, 0.22f)); A(3, 4, "Papyon", 210, C(0.75f, 0.08f, 0.12f));
            A(4, 1, "Sırt Çantası · Mavi", 320, C(0.12f, 0.3f, 0.62f)); A(4, 2, "Sırt Çantası · Siyah", 320, C(0.08f, 0.08f, 0.1f)); A(4, 3, "Kanatlar", 7500, C(0.96f, 0.96f, 1f)); A(4, 4, "Pelerin", 1800, C(0.6f, 0.05f, 0.1f));
            A(5, 1, "Spor Ayakkabı · Beyaz", 260, C(0.93f, 0.93f, 0.92f)); A(5, 2, "Spor Ayakkabı · Kırmızı", 290, C(0.8f, 0.12f, 0.12f)); A(5, 3, "Bot · Kahve", 340, C(0.36f, 0.22f, 0.12f)); A(5, 4, "Altın Ayakkabı", 4200, C(1f, 0.75f, 0.25f)); A(5, 5, "Neon Ayakkabı", 700, C(0.2f, 1f, 0.5f));
        }
        public static Item Of(int slot, int v) { foreach (Item i in All) if (i.slot == slot && i.value == v) return i; return null; }

        // ---- what is worn
        static string Key(int ch, int slot) { return "kiyafet" + ch + "." + Slots[slot]; }
        public static int Worn(int ch, int slot) { return SlotPrefs.GetInt(Key(ch, slot)); }
        public static bool Owned(Item i) { return SlotPrefs.GetInt("sahip." + i.id) == 1; }
        public static void Put(int slot, int v)
        {
            Item i = Of(slot, v); if (i != null) SlotPrefs.SetInt("sahip." + i.id, 1); int ch = CharacterSwitch.ActiveIndex; SlotPrefs.SetInt(Key(ch, slot), v); if (GameManager.I != null && GameManager.I.Player != null) Dress(GameManager.I.Player.Avatar, Saved(ch));
        }
        public static string Saved(int ch) { string s = ""; for (int i = 0; i < Slots.Length; i++) s += (i > 0 ? "," : "") + Worn(ch, i); return s; }
        /// <summary>What the others see: the six slots and whether this player is NOMI at the moment.</summary>
        public static string Mine { get { PlayerController p = GameManager.I != null ? GameManager.I.Player : null; return p == null || p.Avatar == null ? "" : (StoryMode.On || !CharacterSwitch.Bound ? "0,0,0,0,0,0" : Saved(CharacterSwitch.ActiveIndex)) + (NomiSkin.Is(p.Avatar) ? ",1" : ",0"); } }

        /// <summary>Takes the old things off and puts on what the text says ("sapka,gozluk,ust,atki,canta,ayak").</summary>
        public static void Dress(CharacterRig rig, string code)
        {
            if (rig == null) return; int[] w = new int[6]; string[] p = (code ?? "").Split(','); for (int i = 0; i < 6 && i < p.Length; i++) int.TryParse(p[i], out w[i]);
            foreach (OutfitPart o in rig.GetComponentsInChildren<OutfitPart>(true)) { foreach (Renderer r in o.GetComponentsInChildren<Renderer>(true)) { rig.renderers.Remove(r); rig.headRenderers.Remove(r); } o.gameObject.SetActive(false); Object.Destroy(o.gameObject); }
            Fit f = Fit.Of(rig); if (f == null) return; if (f.man) rig.human.Tint("_Ust", rig.human.baseUst); foreach (Renderer r in f.shades) if (r != null) r.gameObject.SetActive(w[1] == 0);
            foreach (Renderer r in f.hair) if (r != null) r.gameObject.SetActive(w[0] == 0 || w[0] == 9 || w[0] == 10);
            if (f.man && w[1] == 0) w[1] = 1;   // Kaan always wears his sunglasses
            for (int s = 0; s < 6; s++) { Item i = Of(s, w[s]); if (i != null) Make(f, i); }
            if (w[5] == 0 && f.shoe != null) foreach (Renderer r in f.shoes) if (r != null) r.sharedMaterial = f.shoe;
        }

        // ---- the body it goes on, in the standing pose with the feet at the origin
        class Fit
        {
            public CharacterRig rig; public bool nomi, man; public Transform head, body; public Bounds h, b; public readonly List<Renderer> shades = new List<Renderer>(), hair = new List<Renderer>(), shoes = new List<Renderer>(); public Material shoe;
            public static Fit Of(CharacterRig rig)
            {
                if (rig.head == null || rig.torso == null) return null; if (rig.human != null) return rig.human.HeadAt == null ? null : new Fit { rig = rig, man = true, head = rig.human.HeadAt, body = rig.human.BodyAt, h = new Bounds(new Vector3(0f, 0.06f, 0.012f), new Vector3(0.175f, 0.24f, 0.215f)), b = new Bounds(new Vector3(0f, 0.3f, 0.005f), new Vector3(0.4f, 0.62f, 0.23f)) }; Fit f = new Fit { rig = rig, nomi = NomiSkin.Is(rig) };
                foreach (Transform t in rig.GetComponentsInChildren<Transform>(true))
                {
                    Renderer r = t.GetComponent<Renderer>(); if (r == null) { if (t.name == "NOMI_Head" || t.name == "NOMI_Body") { } }
                    if (t.name == "Shades") f.shades.Add(r); else if (t.name == "Hair" || t.name == "Quiff" || t.name == "Part" || t.name == "HatTop" || t.name == "HatBrim") f.hair.Add(r); else if (t.name == "Shoe") f.shoes.Add(r);
                }
                if (f.shoes.Count > 0) { CharacterStyle st = rig.style; f.shoe = MaterialLibrary.Cloth(st != null ? st.shoes : Color.black); }
                if (!f.nomi) { f.head = rig.head; f.body = rig.torso; f.h = new Bounds(new Vector3(0f, 0.17f, 0f), new Vector3(0.25f, 0.3f, 0.25f)); f.b = new Bounds(new Vector3(0f, 0.3f, 0f), new Vector3(0.48f, 0.62f, 0.27f)); return f; }
                f.shades.Clear(); f.hair.Clear(); f.shoes.Clear(); f.shoe = null; f.head = NomiSkin.Frame(rig, "NOMI_Head", out f.h); f.body = NomiSkin.Frame(rig, "NOMI_Body", out f.b); return f.head == null || f.body == null ? null : f;
            }
        }

        static GameObject Piece(Fit f, Transform on, string n, CarMesh m, bool head)
        {
            GameObject g = new GameObject(n); g.layer = f.rig.gameObject.layer; g.transform.SetParent(on, false); g.AddComponent<MeshFilter>().sharedMesh = m.Make(n); MeshRenderer r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = CarModels.Paint(Color.white); g.AddComponent<OutfitPart>(); f.rig.renderers.Add(r); if (head) f.rig.headRenderers.Add(r); return g;
        }

        /// <summary>A dome of rings around y: radius and height given per ring, slightly squarish for the box heads.</summary>
        static void Lathe(CarMesh m, Vector3 at, float rx, float rz, bool square, params float[] rh) { m.Lathe(at, rx, rz, square, rh); }

        static void Make(Fit f, Item i)
        {
            CarMesh m = new CarMesh(); Color c = i.c, dark = c * 0.6f; Vector3 e = f.h.extents, k = f.h.center; bool sq = !f.nomi && !f.man; float top = k.y + e.y, rx = e.x * (sq ? 1.1f : 1.02f), rz = e.z * (sq ? 1.14f : 1.02f), band = f.nomi ? k.y + e.y * 0.42f : top - 0.06f, H = f.nomi ? e.y * 0.72f : 0.13f; Vector3 at = new Vector3(k.x, band, k.z); m.Look(c, 0f, 0f, 0.25f);
            switch (i.slot)
            {
                case 0:
                    if (f.nomi) { rx *= 0.94f; rz *= 0.94f; }
                    if (i.value <= 2) { Lathe(m, at, rx, rz, sq, 1f, 0f, 1f, H * 0.45f, 0.86f, H * 0.82f, 0.5f, H, 0f, H * 1.03f); m.Look(dark, 0f, 0f, 0.3f).Box(at + new Vector3(0f, H * 0.1f, rz * 1.35f), new Vector3(rx * 1.5f, H * 0.1f, rz * 0.9f), Quaternion.Euler(9f, 0f, 0f)); }
                    else if (i.value <= 4) { Lathe(m, at, rx, rz, sq, 1.03f, -H * 0.25f, 1.05f, H * 0.5f, 0.8f, H * 0.95f, 0.4f, H * 1.15f, 0f, H * 1.18f); m.Look(dark, 0f, 0f, 0.15f); Lathe(m, at, rx, rz, sq, 1.1f, -H * 0.3f, 1.12f, H * 0.15f, 1.03f, H * 0.17f); m.Look(Color.white, 0f, 0f, 0.1f); m.Lathe(at + Vector3.up * H * 1.16f, rx * 0.26f, rx * 0.26f, false, 0f, 0f, 0.7f, rx * 0.06f, 1f, rx * 0.22f, 0.7f, rx * 0.4f, 0f, rx * 0.46f); }
                    else if (i.value <= 7) { float br = i.value == 6 ? 1.45f : 1.85f; Lathe(m, at, rx, rz, sq, 0f, 0f, br, H * (i.value == 5 ? 0.18f : 0.02f), br, H * (i.value == 5 ? 0.24f : 0.08f), 1f, H * 0.12f, 0.98f, H * 0.95f, 0.7f, H * 1.12f, 0f, H * (i.value == 7 ? 1.12f : 0.98f)); m.Look(i.value == 7 ? C(0.7f, 0.15f, 0.15f) : C(0.05f, 0.04f, 0.04f), 0f, 0f, 0.4f); Lathe(m, at, rx, rz, sq, 1.03f, H * 0.14f, 1.03f, H * 0.38f, 0.98f, H * 0.39f); }
                    else if (i.value == 8) { Lathe(m, at, rx, rz, sq, 1f, 0f, 0.92f, H * 0.6f, 0.62f, H * 1.4f); m.Box(at + new Vector3(rx * 0.35f, H * 1.55f, -rz * 0.1f), new Vector3(rx * 1.2f, H * 0.5f, rz * 0.8f), Quaternion.Euler(0f, 0f, -35f)); m.Look(Color.white, 0f, 0f, 0.1f); Lathe(m, at, rx, rz, sq, 1.06f, -H * 0.16f, 1.13f, H * 0.03f, 1.06f, H * 0.24f, 0.98f, H * 0.25f); m.Lathe(at + new Vector3(rx * 1.0f, H * 1.0f, -rz * 0.1f), rx * 0.24f, rx * 0.24f, false, 0f, 0f, 0.8f, rx * 0.08f, 1f, rx * 0.22f, 0.7f, rx * 0.38f, 0f, rx * 0.44f); }
                    else if (i.value == 9) { m.Look(c, 0f, 0.95f, 0.88f); Lathe(m, at, rx * 0.95f, rz * 0.95f, false, 1f, 0f, 1.05f, H * 0.5f, 1f, H * 0.5f, 0.97f, 0f); for (int q = 0; q < 8; q++) { Vector3 d = Quaternion.Euler(0f, q * 45f, 0f) * Vector3.forward; m.Box(at + new Vector3(d.x * rx, H * 0.62f, d.z * rz), new Vector3(rx * 0.24f, H * 0.5f, rx * 0.08f), Quaternion.Euler(0f, q * 45f, 0f) * Quaternion.Euler(0f, 0f, 45f)); } }
                    else { float w = e.x * (sq ? 1.08f : 1.0f), y = k.y + (f.nomi ? 0f : 0.0f); for (int q = 0; q < 12; q++) { float a = Mathf.Lerp(-90f, 90f, q / 11f) * Mathf.Deg2Rad; m.Box(new Vector3(k.x + Mathf.Sin(a) * w * 1.03f, y + Mathf.Cos(a) * (e.y * 1.08f), k.z), new Vector3(w * 0.32f, e.y * 0.09f, e.z * 0.24f), Quaternion.Euler(0f, 0f, -a * Mathf.Rad2Deg)); } m.Look(C(0.1f, 0.9f, 1f), 0f, 0.2f, 0.6f); foreach (float s in new[] { -1f, 1f }) m.Box(new Vector3(k.x + s * w * 1.1f, y, k.z), new Vector3(e.x * 0.26f, e.y * 0.62f, e.z * 0.62f)); }
                    Piece(f, f.head, "Sapka", m, true); break;
                case 1:
                {
                    float y = f.nomi ? NomiSkin.EyeY : f.man ? 0.037f : 0.19f, z = f.nomi ? NomiSkin.EyeZ + 0.012f : f.man ? 0.104f : 0.146f, w = f.nomi ? NomiSkin.EyeW : f.man ? 0.0315f : 0.062f, r = f.nomi ? w * 0.95f : f.man ? 0.0255f : 0.05f; Color frame = i.value == 2 ? c : i.value == 4 ? c : C(0.03f, 0.03f, 0.03f), lens = i.value == 3 ? C(0.6f, 0.72f, 0.78f) : i.value == 5 ? c : i.value == 4 ? C(0.9f, 0.15f, 0.8f) : C(0.02f, 0.02f, 0.03f); bool round = i.value == 2 || i.value == 3; float lm = f.man ? 0f : 0.6f, lg = f.man ? 0.68f : 0.92f, fm = f.man ? 0.25f : 0.8f, fg = f.man ? 0.5f : 0.8f;   // flat glass on a real face: no mirror of the sun
                    if (i.value == 5) { m.Look(C(0.05f, 0.05f, 0.06f), 0f, 0f, 0.3f).Box(new Vector3(k.x, y, z), new Vector3((w + r) * 2.25f, r * 2.1f, 0.03f)); m.Look(lens, 0f, f.man ? 0.1f : 0.8f, lg).Box(new Vector3(k.x, y, z + 0.012f), new Vector3((w + r) * 2.05f, r * 1.75f, 0.02f)); }
                    else foreach (float s in new[] { -1f, 1f })
                    {
                        Vector3 q = new Vector3(k.x + s * w, y, z); if (round) { m.Look(frame, 0f, fm, fg).Disc(q, r * 1.12f, 0.012f); m.Look(lens, 0f, lm, lg).Disc(q + Vector3.forward * 0.004f, r * 0.95f, 0.014f); }
                        else { m.Look(frame, 0f, 0f, 0.6f).Box(q, new Vector3(r * 2.1f, r * 1.5f, 0.016f)); m.Look(lens, 0f, lm, lg).Box(q + Vector3.forward * 0.003f, new Vector3(r * 1.8f, r * 1.2f, 0.016f)); }
                    }
                    m.Look(frame, 0f, 0.5f, 0.6f).Box(new Vector3(k.x, y + r * 0.25f, z), new Vector3(w * 0.9f, r * 0.18f, 0.012f)); float side = f.nomi ? e.x * 0.97f : f.man ? 0.078f : 0.128f; foreach (float s in new[] { -1f, 1f }) { Vector3 a = new Vector3(k.x + s * (w + r), y + r * 0.2f, z), b = new Vector3(k.x + s * side, y + r * 0.2f, f.nomi ? k.z + e.z * 0.25f : -0.03f); m.Tube(a, b, r * 0.09f, 5); }
                    Piece(f, f.head, "Gozluk", m, true); break;
                }
                case 2: if (f.man) f.rig.human.Tint("_Ust", i.c); else Coat(f, i, m); break;
                case 3: Neck(f, i, m); break;
                case 4: Back(f, i, m); break;
                case 5:
                    if (f.shoes.Count > 0) { foreach (Renderer r in f.shoes) if (r != null) r.sharedMaterial = i.value == 4 ? MaterialLibrary.CarPaint(c) : i.value == 5 ? MaterialLibrary.Neon(c, "neonayak") : MaterialLibrary.Cloth(c); }
                    else foreach (string n in new[] { "NOMI_FootL", "NOMI_FootR" }) { Bounds b; Transform t = NomiSkin.Frame(f.rig, n, out b); if (t == null) continue; CarMesh q = new CarMesh().Look(c, 0f, i.value == 4 ? 0.9f : 0f, i.value == 4 ? 0.85f : 0.4f); q.Lathe(new Vector3(b.center.x, b.min.y, b.center.z), b.extents.x * 1.09f, b.extents.z * 1.07f, false, 0f, -0.004f, 1f, -0.004f, 1.04f, b.size.y * 0.3f, 1f, b.size.y * 0.55f, 0.86f, b.size.y * 0.74f, 0.7f, b.size.y * 0.74f); q.Look(Color.white, 0f, 0f, 0.3f).Lathe(new Vector3(b.center.x, b.min.y, b.center.z), b.extents.x * 1.13f, b.extents.z * 1.11f, false, 1f, -0.006f, 1.02f, b.size.y * 0.13f, 0.95f, b.size.y * 0.14f); Piece(f, t, "Ayakkabi", q, false); }
                    break;
            }
        }

        static void Coat(Fit f, Item i, CarMesh m)
        {
            Vector3 k = f.b.center, e = f.b.extents; Color c = i.c; bool suit = i.value == 4 || i.value == 5, puff = i.value == 2 || i.value == 3; float gloss = i.value == 1 ? 0.62f : 0.22f; m.Look(c, 0f, 0f, gloss);
            if (f.nomi)
            {
                float t = f.b.size.y, y0 = f.b.min.y; if (puff) for (int r = 0; r < 4; r++) m.Lathe(new Vector3(k.x, y0 + t * (0.16f + r * 0.18f), k.z), e.x * 1.1f, e.z * 1.1f, false, 0.98f, 0f, 1.06f, t * 0.09f, 0.98f, t * 0.18f);
                else m.Lathe(new Vector3(k.x, y0, k.z), e.x * 1.06f, e.z * 1.06f, false, 0.97f, t * 0.14f, 1f, t * 0.35f, 1f, t * 0.62f, 0.9f, t * 0.8f, 0.84f, t * 0.8f);
                float z = k.z + e.z * 1.07f; if (suit) { m.Look(i.value == 4 ? Color.white : C(0.08f, 0.08f, 0.1f), 0f, 0f, 0.3f).Box(new Vector3(k.x, y0 + t * 0.52f, z), new Vector3(e.x * 0.34f, t * 0.4f, 0.012f)); m.Look(C(0.7f, 0.05f, 0.1f), 0f, 0f, 0.4f).Box(new Vector3(k.x, y0 + t * 0.5f, z + 0.008f), new Vector3(e.x * 0.12f, t * 0.36f, 0.012f)); }
                else if (i.value == 6) { m.Look(C(0.9f, 0.92f, 0.95f), 0f, 0.5f, 0.7f); m.Lathe(new Vector3(k.x, y0, k.z), e.x * 1.09f, e.z * 1.09f, false, 0.98f, t * 0.4f, 1f, t * 0.41f, 1f, t * 0.49f, 0.98f, t * 0.5f); }
                else m.Look(c * 0.35f, 0f, 0.5f, 0.5f).Box(new Vector3(k.x, y0 + t * 0.48f, z), new Vector3(0.014f, t * 0.62f, 0.014f));
                Piece(f, f.body, "Ust", m, false); return;
            }
            float w = puff ? 0.57f : 0.515f, d = puff ? 0.36f : 0.305f; if (puff) for (int r = 0; r < 5; r++) m.Box(new Vector3(0f, 0.04f + r * 0.128f, 0f), new Vector3(w, 0.118f, d)); else m.Box(new Vector3(0f, 0.3f, -0.002f), new Vector3(w, suit || i.value == 1 ? 0.72f : 0.62f, d));
            if (i.value == 7) m.Box(new Vector3(0f, 0.6f, -0.13f), new Vector3(0.32f, 0.16f, 0.16f)); float zf = d * 0.5f;
            if (suit)
            {
                m.Look(i.value == 4 ? Color.white : C(0.08f, 0.08f, 0.1f), 0f, 0f, 0.3f).Box(new Vector3(0f, 0.45f, zf), new Vector3(0.13f, 0.34f, 0.012f)); m.Look(C(0.7f, 0.05f, 0.1f), 0f, 0f, 0.4f).Box(new Vector3(0f, 0.42f, zf + 0.008f), new Vector3(0.05f, 0.34f, 0.012f)); m.Look(c * 1.25f, 0f, 0f, 0.35f);
                foreach (float s in new[] { -1f, 1f }) m.Box(new Vector3(s * 0.09f, 0.45f, zf + 0.004f), new Vector3(0.06f, 0.36f, 0.012f), Quaternion.Euler(0f, 0f, s * -11f));
            }
            else if (i.value == 6) { m.Look(C(0.9f, 0.92f, 0.95f), 0f, 0.5f, 0.7f); foreach (float y in new[] { 0.18f, 0.34f }) m.Box(new Vector3(0f, y, -0.002f), new Vector3(w + 0.006f, 0.05f, d + 0.006f)); }
            else m.Look(c * 0.35f, 0f, 0.5f, 0.5f).Box(new Vector3(0f, 0.3f, zf + 0.002f), new Vector3(0.016f, 0.6f, 0.01f));
            Piece(f, f.body, "Ust", m, false); if (i.value == 6) return;
            foreach (Transform arm in new[] { f.rig.armL, f.rig.armR }) if (arm != null) { CarMesh q = new CarMesh().Look(c, 0f, 0f, gloss).Box(new Vector3(0f, -0.19f, 0f), new Vector3(puff ? 0.19f : 0.148f, 0.4f, puff ? 0.22f : 0.18f)); Piece(f, arm, "Kol", q, false); }
            foreach (Transform el in new[] { f.rig.elbowL, f.rig.elbowR }) if (el != null) { CarMesh q = new CarMesh().Look(c, 0f, 0f, gloss).Box(new Vector3(0f, -0.17f, 0f), new Vector3(puff ? 0.17f : 0.136f, 0.35f, puff ? 0.2f : 0.165f)); Piece(f, el, "Kol", q, false); }
        }

        static void Neck(Fit f, Item i, CarMesh m)
        {
            float y = f.nomi ? f.b.max.y - f.b.size.y * 0.16f : 0.6f, rx = f.nomi ? f.b.extents.x * 0.82f : f.man ? 0.085f : 0.15f, rz = f.nomi ? f.b.extents.z * 0.9f : f.man ? 0.09f : 0.14f, t = f.nomi ? f.b.size.y * 0.13f : 0.045f, z = f.b.center.z, zf = f.nomi ? z + f.b.extents.z : f.man ? 0.125f : 0.15f; Vector3 at = new Vector3(f.b.center.x, y, z); m.Look(i.c, 0f, 0f, 0.15f);
            if (i.value <= 2)
            {
                m.Lathe(at, rx, rz, false, 0.8f, -t, 1.15f, -t * 0.7f, 1.25f, 0f, 1.15f, t * 0.7f, 0.8f, t); if (i.value == 2) { m.Look(Color.white, 0f, 0f, 0.15f); m.Lathe(at, rx, rz, false, 1.24f, -t * 0.3f, 1.275f, 0f, 1.24f, t * 0.3f); m.Look(i.c, 0f, 0f, 0.15f); }
                for (int q = 0; q < 4; q++) { m.Look(i.value == 2 && q % 2 == 1 ? Color.white : i.c, 0f, 0f, 0.15f).Box(new Vector3(at.x + rx * 0.45f, y - t * (1.2f + q * 1.35f), zf + 0.025f), new Vector3(t * 2.2f, t * 1.36f, 0.03f), Quaternion.Euler(0f, 0f, 4f)); }
            }
            else if (i.value == 3) { m.Look(i.c, 0f, 0.95f, 0.9f); for (int q = 0; q < 22; q++) { float a = q * Mathf.PI * 2f / 22f; Vector3 d = new Vector3(Mathf.Sin(a) * rx * 1.12f, 0f, Mathf.Cos(a) * (zf - z + 0.012f)); d.y = -Mathf.Max(0f, Mathf.Cos(a)) * t * 2.6f; m.Box(at + d, new Vector3(0.026f, 0.02f, 0.02f), Quaternion.Euler(0f, a * Mathf.Rad2Deg, q % 2 * 45f)); } m.Disc(at + new Vector3(0f, -t * 3.3f, zf - z + 0.02f), t * 0.8f, 0.014f); }
            else { Vector3 q = new Vector3(at.x, f.nomi ? y - t * 0.4f : 0.565f, zf + (f.nomi ? 0f : 0.01f)); foreach (float s in new[] { -1f, 1f }) m.Box(q + new Vector3(s * t * 0.95f, 0f, 0.01f), new Vector3(t * 1.5f, t * 1.2f, 0.03f), Quaternion.Euler(0f, 0f, s * 12f)); m.Look(i.c * 0.6f, 0f, 0f, 0.2f).Box(q + Vector3.forward * 0.016f, new Vector3(t * 0.55f, t * 0.7f, 0.03f)); }
            Piece(f, f.body, "Atki", m, false);
        }

        static void Back(Fit f, Item i, CarMesh m)
        {
            Vector3 k = f.b.center, e = f.b.extents; float s = f.nomi ? f.b.size.y / 0.62f : 1f, z = k.z - e.z, y = k.y; m.Look(i.c, 0f, 0f, 0.25f);
            if (i.value <= 2) { m.Box(new Vector3(k.x, y, z - 0.09f * s), new Vector3(0.36f, 0.44f, 0.18f) * s); m.Look(i.c * 0.7f, 0f, 0f, 0.25f).Box(new Vector3(k.x, y - 0.08f * s, z - 0.2f * s), new Vector3(0.26f, 0.2f, 0.06f) * s).Box(new Vector3(k.x, y + 0.235f * s, z - 0.09f * s), new Vector3(0.1f, 0.04f, 0.03f) * s); if (!f.nomi) foreach (float q in new[] { -1f, 1f }) m.Box(new Vector3(q * (f.man ? 0.12f : 0.15f), f.man ? 0.31f : 0.34f, 0f), new Vector3(0.045f, f.man ? 0.44f : 0.56f, f.man ? 0.27f : 0.33f)); }
            else if (i.value == 3) foreach (float q in new[] { -1f, 1f }) for (int n = 0; n < 6; n++) { Quaternion r = Quaternion.Euler(0f, q * 24f, q * (38f - n * 21f)); m.Look(Color.Lerp(i.c, C(0.72f, 0.82f, 1f), n * 0.12f), 0f, 0f, 0.4f).Box(new Vector3(k.x, y + 0.1f * s, z - 0.03f - n * 0.006f) + r * new Vector3(q * (0.36f - n * 0.03f) * s, 0f, 0f), new Vector3((0.66f - n * 0.07f) * s, 0.12f * s, 0.014f), r); }
            else for (int n = 0; n < 6; n++) m.Look(Color.Lerp(i.c, i.c * 0.6f, n % 2 * 0.5f), 0f, 0f, 0.35f).Box(new Vector3(k.x, k.y + e.y * 0.85f - (n + 0.5f) * 0.17f * s, z - 0.03f - n * n * 0.007f * s), new Vector3((0.44f + n * 0.035f) * s, 0.18f * s, 0.018f), Quaternion.Euler(n * 3.4f, 0f, 0f));
            Piece(f, f.body, "Sirt", m, false);
        }
    }

    /// <summary>Marks what Outfit has put on somebody.</summary>
    public class OutfitPart : MonoBehaviour { void OnDestroy() { MeshFilter f = GetComponent<MeshFilter>(); if (f != null && f.sharedMesh != null) Destroy(f.sharedMesh); } }
}
