using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>
    /// 7.7: the player's own places on the map: saved with the game, with a name, and sent to the friends of an online game.
    /// </summary>
    public static class MyPlaces
    {
        public class Place { public string name; public Vector3 pos; public int map; public string by = ""; public int car; }
        public const int Max = 20;
        static readonly List<Place> all = new List<Place>(); static int seen = -1;
        /// <summary>From friends; gone when the game ends.</summary>
        static readonly List<Place> shared = new List<Place>();

        public static List<Place> Own { get { if (seen != SlotPrefs.Version) Read(); return all; } }
        public static IEnumerable<Place> Here()
        {
            Vector3 home; if (BigHome.DoorNow(out home)) yield return new Place { name = "EVİM", pos = home, map = Garage.MapNow };
            int m = Garage.MapNow; string dn; if (CityPlus.DealerNow(out home, out dn)) yield return new Place { name = dn + "  ·  ARABA GALERİSİ", pos = home, map = m, car = 2 };
            Vehicle drive = GameManager.I != null && GameManager.I.Player != null ? GameManager.I.Player.CurrentVehicle : null; foreach (OwnedCar c in Garage.Cars) if (c.live != null && c.live != drive) yield return new Place { name = "ARACIM  ·  " + c.Def.name, pos = c.live.transform.position, map = m, car = 1 };
            Vehicle lc = Vehicle.LastPlayerCar; if (lc != null && lc != drive && lc.IsAlive && lc.def != null && Garage.Of(lc) == null) yield return new Place { name = "SON BIRAKTIĞIN  ·  " + lc.def.name, pos = lc.transform.position, map = m, car = 1 };
            foreach (Place p in Own) if (p.map == m) yield return p;
            if (GameManager.I != null && GameManager.I.OnlineMode) foreach (Place p in shared) if (p.map == m) yield return p;
        }

        static void Read()
        {
            seen = SlotPrefs.Version; all.Clear(); shared.Clear();
            foreach (string s in SlotPrefs.GetString("isaret").Split('\n'))
            {
                string[] q = s.Split('|'); float x, y, z; int m; if (q.Length < 5) continue;
                if (int.TryParse(q[0], out m) && F(q[1], out x) && F(q[2], out y) && F(q[3], out z)) all.Add(new Place { map = m, pos = new Vector3(x, y, z), name = q[4] });
            }
        }
        static bool F(string s, out float v) { return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v); }
        static void Write()
        {
            string s = ""; foreach (Place p in all) s += p.map + "|" + p.pos.x.ToString("0.0", CultureInfo.InvariantCulture) + "|" + p.pos.y.ToString("0.0", CultureInfo.InvariantCulture) + "|" + p.pos.z.ToString("0.0", CultureInfo.InvariantCulture) + "|" + p.name + "\n";
            SlotPrefs.SetString("isaret", s);
        }
        public static string Clean(string n) { n = (n ?? "").Replace("|", "").Replace("\n", " ").Replace("<", "").Replace(">", "").Trim(); return n.Length > 24 ? n.Substring(0, 24) : n; }

        public static Place Add(Vector3 at, string name)
        {
            if (Own.Count >= Max) { GameManager.I.Notify("En fazla " + Max + " işaret kaydedilir. Önce birini sil.", UITheme.Bad); return null; }
            name = Clean(name); int n = 1; foreach (Place q in all) if (q.map == Garage.MapNow) n++; Place p = new Place { map = Garage.MapNow, pos = at, name = name.Length > 0 ? name : "İşaret " + n }; all.Add(p); Write(); return p;
        }
        public static void Rename(Place p, string name) { name = Clean(name); if (name.Length > 0) { p.name = name; Write(); } }
        public static void Delete(Place p) { if (all.Remove(p)) Write(); else shared.Remove(p); }

        public static void Share(Place p) { if (NetSession.Playing) { NetSession.World(NetSession.WorldEv.Marker, p.pos, new Vector3(p.map, 0f, 0f), 0f, p.name); GameManager.I.Notify("\"" + p.name + "\" arkadaşlarına gönderildi.", UITheme.Good); } }
        /// <summary>A friend sent one.</summary>
        public static void Received(Vector3 at, int map, string name, string who)
        {
            name = Clean(name); if (name.Length == 0 || !(Mathf.Abs(at.x) < 40000f && Mathf.Abs(at.y) < 4000f && Mathf.Abs(at.z) < 40000f)) return;
            who = who.Split('#')[0]; shared.RemoveAll(q => q.by == who && (q.pos - at).sqrMagnitude < 9f); while (shared.Count >= 20) shared.RemoveAt(0);
            shared.Add(new Place { name = name, pos = at, map = map, by = who }); GameManager.I.Notify(who + " bir yer paylaştı: " + name + (map == Garage.MapNow ? ". Haritada görünüyor." : " (başka şehirde)"), UITheme.Good);
        }
    }

    /// <summary>The small box over the map: name of the place, save, share, delete.</summary>
    public class PlaceBox : MonoBehaviour
    {
        public static PlaceBox I; GameObject root; InputField field; Text title; Button share, del; MyPlaces.Place place; Vector3 at;
        public static bool Open { get { return I != null && I.root != null && I.root.activeSelf; } }
        /// <summary>place null = a new one at that point.</summary>
        public static void Show(Transform canvas, MyPlaces.Place place, Vector3 at)
        {
            if (I == null || I.root == null) { if (I != null) Destroy(I.gameObject); I = new GameObject("PlaceBox").AddComponent<PlaceBox>(); I.Build(canvas); }
            I.ask = null; I.place = place; I.at = at; I.root.SetActive(true); I.root.transform.SetAsLastSibling(); I.title.text = place == null ? "YENİ İŞARET" : place.by.Length > 0 ? place.by.ToUpperInvariant() + " PAYLAŞTI" : "İŞARETİM";
            I.field.text = place != null ? place.name : ""; I.del.gameObject.SetActive(place != null); I.share.gameObject.SetActive(NetSession.Playing && (place == null || place.by.Length == 0)); UIFactory.Focus(I.field);
        }
        System.Action<string> ask;
        /// <summary>The same box for any short text.</summary>
        public static void Ask(string head, string text, System.Action<string> done)
        {
            Canvas c = null; foreach (Canvas q in FindObjectsByType<Canvas>()) if (q.isRootCanvas && q.renderMode != RenderMode.WorldSpace && (c == null || q.sortingOrder > c.sortingOrder) && q.GetComponent<GraphicRaycaster>() != null) c = q; if (c == null) return;
            Show(c.transform, null, Vector3.zero); I.ask = done; I.title.text = head; I.field.text = text; I.share.gameObject.SetActive(false);
        }
        public static void Hide() { if (Open) I.root.SetActive(false); }

        void Build(Transform canvas)
        {
            RectTransform veil = UIFactory.Full(canvas, "PlaceBox"); root = veil.gameObject; Image dim = root.AddComponent<Image>(); dim.color = new Color(0f, 0f, 0f, 0.45f);
            RectTransform c = UIFactory.Panel(veil, "Card", new Color(0.04f, 0.05f, 0.08f, 0.98f), 14f); c.anchorMin = c.anchorMax = c.pivot = new Vector2(0.5f, 0.5f); c.sizeDelta = new Vector2(620, 292); c.anchoredPosition = new Vector2(0f, GInput.Mobile ? 150f : 0f);
            title = UIFactory.Label(c, "T", "", 26, UITheme.Cyan, TextAnchor.UpperLeft, UITheme.Display); Set(title.rectTransform, 0f, 1f, 28f, -64f, -28f, -20f);
            RectTransform fr = UIFactory.Rect(c, "F", new Vector2(0, 1), Vector2.one, new Vector2(28, -146), new Vector2(-28, -78)); field = UIFactory.Input(fr, "Name", "İsim yaz (örneğin: Bizim ev)", "", 24); field.onSubmit.AddListener(_ => Save(false));
            Btn(c, "KAYDET", 0f, 0.5f, 88f, UITheme.Good, () => Save(false)); share = Btn(c, "KAYDET VE PAYLAŞ", 0.5f, 1f, 88f, UITheme.Violet, () => Save(true));
            del = Btn(c, "SİL", 0f, 0.5f, 18f, UITheme.Bad, () => { MyPlaces.Delete(place); Done(); }); Btn(c, "VAZGEÇ", 0.5f, 1f, 18f, UITheme.Muted, Done);
        }
        static void Set(RectTransform r, float ax, float bx, float l, float b, float rr, float t) { r.anchorMin = new Vector2(ax, 1f); r.anchorMax = new Vector2(bx, 1f); r.offsetMin = new Vector2(l, b); r.offsetMax = new Vector2(rr, t); }
        Button Btn(RectTransform c, string s, float a, float b, float y, Color k, System.Action act)
        {
            RectTransform r = UIFactory.Rect(c, s, new Vector2(a, 0), new Vector2(b, 0), new Vector2(a > 0f ? 8 : 28, y), new Vector2(a > 0f ? -28 : -8, y + 58f)); Button q = UIFactory.Button(r, "B", s, act, k, 20); RectTransform br = (RectTransform)q.transform; br.anchorMin = Vector2.zero; br.anchorMax = Vector2.one; br.offsetMin = br.offsetMax = Vector2.zero; return r.GetComponentInChildren<Button>();
        }
        void Save(bool send)
        {
            if (!root.activeSelf) return; if (ask != null) { System.Action<string> a = ask; ask = null; root.SetActive(false); a(field.text); return; } MyPlaces.Place p = place; if (p == null || p.by.Length > 0) p = MyPlaces.Add(p != null ? p.pos : at, field.text); else MyPlaces.Rename(p, field.text);
            if (p != null && send) MyPlaces.Share(p); if (place != null && place.by.Length > 0 && p != null) MyPlaces.Delete(place); Done();
        }
        void Done() { root.SetActive(false); if (ViceCityBootstrap.I != null && ViceCityBootstrap.I.UI.Map != null) ViceCityBootstrap.I.UI.Map.PlacesChanged(); }
        void Update() { if (Open && GInput.GetKeyDown(KeyCode.Escape)) Done(); }
    }
}
