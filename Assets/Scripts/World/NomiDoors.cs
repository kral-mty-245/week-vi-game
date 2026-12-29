using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 7.9, NOMI City: every shop front, house door and lobby of the centre can be entered. The places of the doors come from the scripts that
    /// drew the buildings (Resources/NomiSehir/kapilar.txt). Many shops carry a known name; their sign boards exist only near the player.
    /// </summary>
    public class NomiDoors : MonoBehaviour
    {
        class Door { public Vector3 p, n, sign; public float w; public char what; public string type, name; public ShopInstance shop; public Color back; public bool brand; public int floors, id; public GameObject board; }
        struct Raw { public char what; public string name; public Vector3 sign, p, n; public float w; }
        class Brand { public string name; public ShopKind kind; public Color c; public Brand(string n, ShopKind k, float r, float g, float b) { name = n; kind = k; c = new Color(r, g, b); } }
        public static NomiDoors I; readonly Dictionary<long, List<Door>> cells = new Dictionary<long, List<Door>>(); readonly List<Door> all = new List<Door>(), shown = new List<Door>(); float next;
        const float Size = 24f; static long Key(int x, int z) { return ((long)x << 32) ^ (uint)z; } static int C(float v) { return Mathf.FloorToInt(v / Size); }

        /// <summary>What the names on the drawn signs are.</summary>
        static readonly Dictionary<string, ShopKind> plain = new Dictionary<string, ShopKind>
        {
            { "SİS KAHVE", ShopKind.Cafe }, { "NOMI FIRIN", ShopKind.Bakery }, { "LİMAN KİTAP", ShopKind.Library }, { "MARTI ECZANE", ShopKind.Pharmacy }, { "DEMİR SAAT", ShopKind.Jeweler }, { "KUZEY BİSİKLET", ShopKind.Clothing }, { "YOSUN ÇİÇEK", ShopKind.Florist },
            { "PUSULA SEYAHAT", ShopKind.Office }, { "TURKUAZ BERBER", ShopKind.Salon }, { "FENER OPTİK", ShopKind.Clothing }, { "7/24 MARKET", ShopKind.Market }, { "DALGA PLAK", ShopKind.Music }, { "ANKA GİYİM", ShopKind.Clothing }, { "KÖRFEZ BALIK", ShopKind.Restaurant },
            { "MERCAN KIRTASİYE", ShopKind.Library }, { "TEPE SPOR", ShopKind.Clothing }, { "İNCİ PASTANE", ShopKind.Bakery }, { "RÜZGAR TELEFON", ShopKind.Tech }, { "ÇINAR LOKANTA", ShopKind.Restaurant }, { "GÜMÜŞ KUYUMCU", ShopKind.Jeweler },
        };
        static Brand B(string n, ShopKind k, float r, float g, float b) { return new Brand(n, k, r, g, b); }
        /// <summary>Known names that fit a shop window (plain lettering, no logos).</summary>
        static readonly Dictionary<string, Brand[]> brands = new Dictionary<string, Brand[]>
        {
            { "SİS KAHVE", new[] { B("STARBUCKS", ShopKind.Cafe, 0f, 0.29f, 0.18f), B("KAHVE DÜNYASI", ShopKind.Cafe, 0.30f, 0.14f, 0.08f), B("ESPRESSOLAB", ShopKind.Cafe, 0.04f, 0.04f, 0.04f), B("GLORIA JEAN'S", ShopKind.Cafe, 0.35f, 0.10f, 0.08f) } },
            { "NOMI FIRIN", new[] { B("SİMİT SARAYI", ShopKind.Bakery, 0.62f, 0.05f, 0.08f), B("BURGER KING", ShopKind.Burger, 0.70f, 0.15f, 0.04f) } },
            { "LİMAN KİTAP", new[] { B("D&R", ShopKind.Library, 0.02f, 0.18f, 0.45f), B("NEZİH", ShopKind.Library, 0.65f, 0.05f, 0.06f) } },
            { "MARTI ECZANE", new[] { B("GRATİS", ShopKind.Pharmacy, 0.36f, 0.08f, 0.42f), B("WATSONS", ShopKind.Pharmacy, 0f, 0.42f, 0.45f) } },
            { "DEMİR SAAT", new[] { B("SWATCH", ShopKind.Jeweler, 0.65f, 0.04f, 0.06f), B("SAAT & SAAT", ShopKind.Jeweler, 0.05f, 0.05f, 0.07f) } },
            { "KUZEY BİSİKLET", new[] { B("DECATHLON", ShopKind.Clothing, 0f, 0.28f, 0.60f) } },
            { "PUSULA SEYAHAT", new[] { B("GARANTİ BBVA", ShopKind.Bank, 0f, 0.27f, 0.24f), B("İŞ BANKASI", ShopKind.Bank, 0.05f, 0.14f, 0.45f), B("AKBANK", ShopKind.Bank, 0.68f, 0.03f, 0.06f), B("YAPI KREDİ", ShopKind.Bank, 0f, 0.20f, 0.42f), B("ZİRAAT BANKASI", ShopKind.Bank, 0.66f, 0.04f, 0.07f) } },
            { "FENER OPTİK", new[] { B("ATASUN OPTİK", ShopKind.Clothing, 0.75f, 0.22f, 0.02f), B("FLO", ShopKind.Clothing, 0.78f, 0.28f, 0.02f) } },
            { "7/24 MARKET", new[] { B("MİGROS", ShopKind.Market, 0.80f, 0.32f, 0f), B("BİM", ShopKind.Market, 0.70f, 0.04f, 0.06f), B("A101", ShopKind.Market, 0f, 0.42f, 0.55f), B("ŞOK", ShopKind.Market, 0.80f, 0.55f, 0f), B("CARREFOURSA", ShopKind.Market, 0.02f, 0.16f, 0.45f) } },
            { "DALGA PLAK", new[] { B("MEDIAMARKT", ShopKind.Tech, 0.68f, 0.02f, 0.04f), B("ARÇELİK", ShopKind.Tech, 0.70f, 0.04f, 0.06f) } },
            { "ANKA GİYİM", new[] { B("LC WAIKIKI", ShopKind.Clothing, 0f, 0.24f, 0.58f), B("KOTON", ShopKind.Clothing, 0.05f, 0.05f, 0.05f), B("ZARA", ShopKind.Clothing, 0.03f, 0.03f, 0.03f), B("H&M", ShopKind.Clothing, 0.66f, 0.02f, 0.05f), B("MAVİ", ShopKind.Clothing, 0.05f, 0.16f, 0.45f), B("DEFACTO", ShopKind.Clothing, 0.10f, 0.10f, 0.12f) } },
            { "KÖRFEZ BALIK", new[] { B("POPEYES", ShopKind.Burger, 0.78f, 0.28f, 0f), B("KÖFTECİ YUSUF", ShopKind.Restaurant, 0.60f, 0.05f, 0.05f) } },
            { "MERCAN KIRTASİYE", new[] { B("PTT", ShopKind.Office, 0.78f, 0.55f, 0f) } },
            { "TEPE SPOR", new[] { B("NIKE", ShopKind.Clothing, 0.04f, 0.04f, 0.04f), B("ADIDAS", ShopKind.Clothing, 0.02f, 0.02f, 0.02f), B("PUMA", ShopKind.Clothing, 0.12f, 0.12f, 0.12f), B("MACFIT", ShopKind.Gym, 0.72f, 0.05f, 0.05f) } },
            { "İNCİ PASTANE", new[] { B("MADO", ShopKind.Bakery, 0.50f, 0.03f, 0.08f), B("DIVAN", ShopKind.Bakery, 0.28f, 0.06f, 0.10f) } },
            { "RÜZGAR TELEFON", new[] { B("APPLE", ShopKind.Tech, 0.16f, 0.16f, 0.17f), B("SAMSUNG", ShopKind.Tech, 0.04f, 0.12f, 0.45f), B("TURKCELL", ShopKind.Tech, 0.80f, 0.55f, 0f), B("VODAFONE", ShopKind.Tech, 0.72f, 0f, 0f), B("TEKNOSA", ShopKind.Tech, 0.80f, 0.36f, 0f) } },
            { "ÇINAR LOKANTA", new[] { B("McDONALD'S", ShopKind.Burger, 0.68f, 0.03f, 0.02f), B("KFC", ShopKind.Burger, 0.66f, 0.02f, 0.05f), B("DOMINO'S PIZZA", ShopKind.Pizza, 0f, 0.26f, 0.50f) } },
            { "GÜMÜŞ KUYUMCU", new[] { B("ATASAY", ShopKind.Jeweler, 0.20f, 0.05f, 0.25f), B("ALTINBAŞ", ShopKind.Jeweler, 0.10f, 0.10f, 0.12f) } },
        };

        public static void Attach(NomiCity city)
        {
            TextAsset ta = Resources.Load<TextAsset>("NomiSehir/kapilar"); Transform root = city.transform.Find("Binalar"); if (ta == null || root == null) { Debug.Log("[Nomi+] kapi listesi yok"); return; }
            float t0 = Time.realtimeSinceStartup; GameObject g = new GameObject("NomiKapilar"); g.transform.SetParent(city.transform, false); I = g.AddComponent<NomiDoors>(); I.Read(ta.text, root); Debug.Log("[Nomi+] kapi " + I.all.Count + " (dukkan " + I.all.FindAll(d => d.what == 'D').Count + ", marka " + I.all.FindAll(d => d.brand).Count + ", ev " + I.all.FindAll(d => d.what == 'E').Count + "), " + ((Time.realtimeSinceStartup - t0) * 1000f).ToString("0") + " ms");
        }
        static bool Flat(string type) { return type.StartsWith("eski") || type.StartsWith("konut"); }
        void Read(string text, Transform root)
        {
            Dictionary<string, List<Raw>> kinds = new Dictionary<string, List<Raw>>(); foreach (string line in text.Split('\n'))
            {
                string[] q = line.Trim().Split('|'); if (q.Length < 12 || q[0].StartsWith("#")) continue; Func<int, float> f = i => float.Parse(q[i], CultureInfo.InvariantCulture); List<Raw> l; if (!kinds.TryGetValue(q[0], out l)) kinds[q[0]] = l = new List<Raw>();
                l.Add(new Raw { what = q[1][0], name = q[2], sign = new Vector3(-f(3), f(5), -f(4)), p = new Vector3(-f(6), f(8), -f(7)), n = new Vector3(-f(9), 0f, -f(10)), w = f(11) });
            }
            List<string> keys = new List<string>(kinds.Keys); keys.Sort((a, b) => b.Length.CompareTo(a.Length)); HashSet<string> onMap = new HashSet<string>(); int no = 0;
            foreach (Transform b in root)
            {
                if (!b.name.StartsWith("bina_")) continue; string type = b.name.Substring(5); List<Raw> l; if (!kinds.TryGetValue(type, out l)) { type = keys.Find(k => b.name.StartsWith("bina_" + k)); if (type == null) continue; l = kinds[type]; }
                int floors = 3; Renderer r = b.GetComponentInChildren<Renderer>(); if (r != null) floors = Mathf.Max(2, Mathf.RoundToInt(r.bounds.size.y / 3.3f));
                foreach (Raw k in l)
                {
                    Door d = new Door { what = k.what, type = type, p = b.TransformPoint(k.p), sign = b.TransformPoint(k.sign), n = b.TransformDirection(k.n).normalized, w = k.w * b.lossyScale.x, floors = floors, id = ++no * 7919 }; uint h = (uint)(Mathf.RoundToInt(d.p.x * 3f) * 73856093 ^ Mathf.RoundToInt(d.p.z * 3f) * 19349663); h ^= h >> 13; h *= 1274126177u; h ^= h >> 16;
                    d.p += d.n * 0.75f; ShopKind kind = ShopKind.Office; d.name = k.name;
                    if (d.what == 'D')
                    {
                        plain.TryGetValue(k.name, out kind); Brand[] bs; if (h % 100 < 62 && brands.TryGetValue(k.name, out bs)) { Brand m = bs[(h >> 8) % (uint)bs.Length]; d.name = m.name; d.back = m.c; d.brand = true; kind = m.kind; }
                    }
                    else if (d.what == 'L' && !Flat(type)) { bool hotel = type == "otel"; kind = hotel ? ShopKind.Hotel : ShopKind.Office; d.name = hotel ? "SİS PALAS OTEL" : Tower[(b.GetSiblingIndex() * 7) % Tower.Length]; }
                    else d.what = 'E';
                    if (d.what != 'E') d.shop = new ShopInstance { kind = kind, name = d.name, zone = "NOMI City", center = d.p, entrance = d.p, seed = (int)(h & 0xffff), tint = d.brand ? d.back : default(Color) };
                    if (d.brand && onMap.Add(d.name)) { ShopInstance s = d.shop; NomiCity.MapPlaces.Add(s); }
                    all.Add(d); long c = Key(C(d.p.x), C(d.p.z)); List<Door> cl; if (!cells.TryGetValue(c, out cl)) cells[c] = cl = new List<Door>(); cl.Add(d);
                }
            }
        }
        static readonly string[] Tower = { "KÖRFEZ PLAZA", "SİS KULE", "MAVİ İŞ MERKEZİ", "KUZEY HOLDİNG", "LİMAN SİGORTA", "TEPE MEDYA", "DEMİR YAZILIM", "NOMI RADYO", "ANKA MİMARLIK", "PUSULA HUKUK" };

        Door Near(Vector3 me, float reach)
        {
            Door b = null; float best = reach * reach; int cx = C(me.x), cz = C(me.z); for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++) { List<Door> l; if (!cells.TryGetValue(Key(cx + x, cz + z), out l)) continue; foreach (Door d in l) { Vector3 v = d.p - me; if (Mathf.Abs(v.y) > 2.2f) continue; v.y = 0f; if (v.sqrMagnitude < best) { best = v.sqrMagnitude; b = d; } } } return b;
        }
        public static void Each(Action<Vector3, Vector3, int, string> f) { if (I != null) foreach (Door d in I.all) if (d.what == 'E') f(d.p, d.n, d.floors, d.type); }
        /// <summary>Called when nothing else is in reach: the door the player stands at.</summary>
        public static void Tick() { if (I != null) I.Prompt(); }
        void Prompt()
        {
            GameManager g = GameManager.I; Door d = Near(g.Player.transform.position, 1.9f); if (d == null) return; if (g.Hud != null) g.Hud.SetPrompt(d.what == 'E' ? BigHome.IsDoor(d.p) ? "[E]  Evine gir" : "[E]  Apartmana gir" : "[E]  " + d.name + "  ·  içeri gir"); if (GInput.GetKeyDown(KeyCode.E)) Go(d);
        }
        void Go(Door d)
        {
            if (d.what == 'E') { if (CityPlus.I != null) CityPlus.I.EnterLobby(d.p, Mathf.Atan2(d.n.x, d.n.z) * Mathf.Rad2Deg, d.id, d.floors); return; }
            if (InteriorManager.I != null) InteriorManager.I.EnterAny(d.shop);
        }

        void Update()
        {
            if (!NomiCity.On || Time.time < next || GameManager.I == null || GameManager.I.Player == null) return; next = Time.time + 0.35f; Camera cam = Camera.main; Vector3 me = cam != null ? cam.transform.position : GameManager.I.Player.transform.position; float far = NomiCity.Lite ? 45f : 85f;
            for (int i = shown.Count - 1; i >= 0; i--) if ((shown[i].sign - me).sqrMagnitude > (far + 12f) * (far + 12f)) { Destroy(shown[i].board); shown[i].board = null; shown.RemoveAt(i); }
            int made = 0, r = Mathf.CeilToInt(far / Size), cx = C(me.x), cz = C(me.z); for (int ring = 0; ring <= r && made < 6; ring++) for (int x = -ring; x <= ring; x++) for (int z = -ring; z <= ring; z++)
            {
                if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != ring) continue; List<Door> l; if (!cells.TryGetValue(Key(cx + x, cz + z), out l)) continue; foreach (Door d in l) if (d.brand && d.board == null && made < 6 && (d.sign - me).sqrMagnitude < far * far) { Board(d); shown.Add(d); made++; }
            }
        }
        void Board(Door d)
        {
            GameObject g = new GameObject("Marka"); g.transform.SetParent(transform, false); g.transform.SetPositionAndRotation(d.sign, Quaternion.LookRotation(-d.n)); float w = d.w;
            GameObject b = MeshFactory.Box(g.transform, "Pano", new Vector3(0f, 0f, 0.03f), new Vector3(w, 0.78f, 0.17f), MaterialLibrary.Cloth(d.back)); Renderer br = b.GetComponent<Renderer>(); if (br != null) br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            GameObject t = new GameObject("Yazi"); t.transform.SetParent(g.transform, false); t.transform.localPosition = new Vector3(0f, 0f, -0.066f); TextMesh m = t.AddComponent<TextMesh>(); m.font = UITheme.Display; m.fontSize = 96; m.characterSize = 1f; m.anchor = TextAnchor.MiddleCenter; m.alignment = TextAlignment.Center; m.color = Color.white; m.text = d.name;
            MeshRenderer mr = t.GetComponent<MeshRenderer>(); mr.sharedMaterial = MeshFactory.SignTextMaterial(m.font); t.AddComponent<WorldTextFit>().Target = new Vector2(w * 0.86f, 0.5f); d.board = g;
        }
        /// <summary>Tests: stand in front of a door with this name; enter it when "gir".</summary>
        public static string Qa(string what, bool enter, float back)
        {
            if (I == null) return "yok"; Vector3 me = GameManager.I.Player.transform.position; Door b = null; float best = 1e12f; foreach (Door d in I.all) { if ((d.what == 'E' ? "APARTMAN" : d.name).IndexOf(what, StringComparison.OrdinalIgnoreCase) < 0) continue; float m = (d.p - me).sqrMagnitude; if (m < best) { best = m; b = d; } } if (b == null) return "yok " + what;
            if (enter) { I.Go(b); return "gir " + b.name; } GameManager.I.Player.Teleport(b.p + b.n * back + Vector3.up * 0.4f, Mathf.Atan2(-b.n.x, -b.n.z) * Mathf.Rad2Deg); if (CameraRig.Instance != null) CameraRig.Instance.Yaw = Mathf.Atan2(-b.n.x, -b.n.z) * Mathf.Rad2Deg; return b.type + " " + b.name + " " + b.p;
        }
        /// <summary>A free place on the pavement near a point: between two shop doors, never on the road.</summary>
        public static Vector3 Kerbside(Vector3 c, Vector3 fallback)
        {
            if (I == null) return fallback; Vector3 b = fallback; float best = 1e12f; foreach (Door d in I.all) { if (d.what != 'D') continue; Vector3 p = d.p + Vector3.Cross(Vector3.up, d.n) * (d.w * 0.5f) + d.n * 0.7f; float m = (new Vector2(p.x - c.x, p.z - c.z)).sqrMagnitude; if (m >= best || Physics.CheckCapsule(p + Vector3.up * 0.7f, p + Vector3.up * 3f, 0.35f, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue; best = m; b = p; } return b;
        }
        /// <summary>How many doors have free ground in front of them.</summary>
        public static string QaCount() { int free = 0, wall = 0; foreach (Door d in I.all) { if (!Physics.CheckCapsule(d.p + Vector3.up * 0.6f, d.p + Vector3.up * 1.5f, 0.3f, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer)), QueryTriggerInteraction.Ignore)) free++; RaycastHit h; if (Physics.Raycast(d.p + Vector3.up * 1.6f + d.n * 0.5f, -d.n, out h, 3f, ~(1 << 2), QueryTriggerInteraction.Ignore)) wall++; } return "kapi " + I.all.Count + " onu bos " + free + " duvar var " + wall; }
    }
}
