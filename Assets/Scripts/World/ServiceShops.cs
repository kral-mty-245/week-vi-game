using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>Builds hairstyles from boxes on a character's head (used by the barber and by save/load).</summary>
    public static class HairStyler
    {
        public static readonly string[] StyleNames = { "Kısa Kesim", "Fade (yan sıfır)", "Mohawk", "Uzun Saç", "Topuz", "Kel", "Afro", "Kabarık Perçem" };
        public static readonly int[] StylePrice = { 25, 40, 45, 50, 45, 30, 55, 45 };
        public static readonly string[] ColorNames = { "Siyah", "Kahve", "Sarı", "Kızıl", "Gümüş", "Mavi", "Pembe" };
        public static readonly Color[] Colors =
        {
            new Color(0.04f, 0.035f, 0.03f), new Color(0.3f, 0.18f, 0.08f), new Color(0.9f, 0.75f, 0.35f), new Color(0.7f, 0.25f, 0.1f),
            new Color(0.8f, 0.8f, 0.82f), new Color(0.2f, 0.4f, 0.95f), new Color(0.95f, 0.4f, 0.7f)
        };

        /// <summary>The colour from the barber on a body that was just made.</summary>
        public static void Again(CharacterRig rig) { ServiceShops s = ServiceShops.I; if (s != null && s.HairColor != 0) Apply(rig, s.HairStyle, s.HairColor); }
        public static void Apply(CharacterRig rig, int style, int colorIdx)
        {
            if (rig == null || rig.head == null) return;
            style = Mathf.Clamp(style, 0, StyleNames.Length - 1);
            colorIdx = Mathf.Clamp(colorIdx, 0, Colors.Length - 1);
            if (rig.human != null) { rig.human.Tint("_Sac", Colors[colorIdx] * 0.8f); return; }   // a real head: only the colour changes
            for (int i = rig.head.childCount - 1; i >= 0; i--)
            {
                Transform c = rig.head.GetChild(i);
                if (!c.name.StartsWith("Hair")) continue;
                Renderer r = c.GetComponent<Renderer>();
                if (r != null) rig.renderers.Remove(r);
                UnityEngine.Object.Destroy(c.gameObject);
            }
            Material m = MaterialLibrary.Cloth(Colors[colorIdx]);
            Material dark = MaterialLibrary.Cloth(Colors[colorIdx] * 0.55f);
            Transform h = rig.head;
            switch (style)
            {
                case 0: Part(rig, h, new Vector3(0, 0.3f, -0.005f), new Vector3(0.27f, 0.1f, 0.28f), m); break;
                case 1:
                    Part(rig, h, new Vector3(0, 0.315f, 0f), new Vector3(0.2f, 0.05f, 0.24f), m);
                    Part(rig, h, new Vector3(-0.127f, 0.26f, 0f), new Vector3(0.012f, 0.08f, 0.2f), dark);
                    Part(rig, h, new Vector3(0.127f, 0.26f, 0f), new Vector3(0.012f, 0.08f, 0.2f), dark);
                    break;
                case 2: Part(rig, h, new Vector3(0, 0.38f, 0f), new Vector3(0.06f, 0.15f, 0.27f), m); break;
                case 3:
                    Part(rig, h, new Vector3(0, 0.3f, -0.005f), new Vector3(0.27f, 0.1f, 0.28f), m);
                    Part(rig, h, new Vector3(0, 0.13f, -0.14f), new Vector3(0.27f, 0.38f, 0.06f), m);
                    Part(rig, h, new Vector3(-0.135f, 0.18f, -0.03f), new Vector3(0.03f, 0.3f, 0.2f), m);
                    Part(rig, h, new Vector3(0.135f, 0.18f, -0.03f), new Vector3(0.03f, 0.3f, 0.2f), m);
                    break;
                case 4:
                    Part(rig, h, new Vector3(0, 0.3f, -0.005f), new Vector3(0.27f, 0.1f, 0.28f), m);
                    Part(rig, h, new Vector3(0, 0.42f, -0.08f), new Vector3(0.13f, 0.13f, 0.13f), m);
                    break;
                case 5: break;
                case 6:
                    Part(rig, h, new Vector3(0, 0.36f, -0.02f), new Vector3(0.4f, 0.28f, 0.38f), m);
                    Part(rig, h, new Vector3(0, 0.26f, -0.1f), new Vector3(0.38f, 0.2f, 0.2f), m);
                    break;
                case 7:
                    Part(rig, h, new Vector3(0, 0.3f, -0.005f), new Vector3(0.27f, 0.1f, 0.28f), m);
                    Part(rig, h, new Vector3(0, 0.38f, 0.08f), new Vector3(0.2f, 0.11f, 0.15f), m);
                    break;
            }
        }

        static void Part(CharacterRig rig, Transform head, Vector3 pos, Vector3 size, Material m)
        {
            GameObject go = MeshFactory.Box(head, "Hair", pos, size, m, false);
            Renderer r = go.GetComponent<Renderer>();
            if (r != null) rig.renderers.Add(r);
        }
    }

    /// <summary>Walk-in service shops: the barber (live hairstyle preview, cut animation, pay or run) and the greengrocer.</summary>
    public class ServiceShops : MonoBehaviour
    {
        public static ServiceShops I;
        static readonly Vector3 BarberBase = new Vector3(2400f, 0f, 2600f);
        static readonly Vector3 GrocerBase = new Vector3(2400f, 0f, 2800f);

        enum Where { None, Barber, Grocer }
        private Where where;
        private Transform root;
        private bool barberBuilt, grocerBuilt;
        private ShopInstance current;
        private System.Random rng = new System.Random(321);
        private InteriorNpc barberNpc, grocerCashier;
        private readonly List<InteriorNpc> people = new List<InteriorNpc>();
        private bool busy;

        // barber state
        public int HairStyle, HairColor;
        private int prevStyle, prevColor, selStyle, selColor;
        private RectTransform barberRoot;
        private Text barberTitle, barberStyleText, barberColorText, barberPriceText;

        // greengrocer state
        struct Item { public string name; public float price; public int heal; public Color color; public Vector3 pos; }
        private readonly List<Item> picks = new List<Item>();
        private readonly List<Item> basket = new List<Item>();
        private bool robbed;

        void Awake() { I = this; }

        // ------------------------------------------------------------------ entering

        bool entered; Vector3 roomAt;
        public bool Entered { get { return entered; } }

        /// <summary>5.0: builds and fills the room without going in (it is seen through the shop's glass first).</summary>
        public bool Prepare(ShopInstance shop, out Vector3 b, out float w)
        {
            b = Vector3.zero; w = 14f;
            if (entered || busy || shop == null) return false;
            Release();
            current = shop;
            if (shop.kind == ShopKind.Salon) { if (!barberBuilt) BuildBarber(); where = Where.Barber; b = BarberBase; w = 12f; }
            else { if (!grocerBuilt) BuildGrocer(); where = Where.Grocer; basket.Clear(); robbed = false; b = GrocerBase; w = 20f; }
            Spawn(b);
            roomAt = b;
            return true;
        }

        public void Release()
        {
            if (entered) return;
            where = Where.None;
            ClearPeople();
        }

        public void Enter(ShopInstance shop)
        {
            if (entered || busy || GameManager.I == null || GameManager.I.Player == null) return;
            Vector3 b = roomAt; float pw;
            if ((where == Where.None || current != shop) && !Prepare(shop, out b, out pw)) return;
            entered = true;
            InteriorManager.I.BeginExternal(shop.entrance, Interact);
            if (!ShopPortals.Crossing) GameManager.I.Player.Teleport(b + new Vector3(0f, 0.1f, 2.2f), 0f);
            GameManager.I.Notify(shop.name, UITheme.Cyan);
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Door, 0.6f);
        }

        public void Leave()
        {
            if (!entered) return;
            entered = false;
            InteriorManager.I.EndExternal();
            if (!ShopPortals.Live) Release();
            if (!ShopPortals.Crossing) GameManager.I.Player.Teleport(current.entrance, 180f);
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Door, 0.6f);
        }

        void ClearPeople()
        {
            for (int i = 0; i < people.Count; i++) if (people[i] != null) Destroy(people[i].gameObject);
            people.Clear();
            barberNpc = null; grocerCashier = null;
        }

        void Spawn(Vector3 b)
        {
            ClearPeople();
            if (where == Where.Barber)
            {
                barberNpc = InteriorNpc.Create(b + new Vector3(0.9f, 0f, 6.0f), rng, InteriorNpc.Role.Cashier, InteriorManager.I, true);
                barberNpc.SnapFacing(Vector3.forward);
                people.Add(barberNpc);
                // a customer waiting on the sofa-side and one being served at the left chair
                InteriorNpc w = InteriorNpc.Create(b + new Vector3(5.2f, 0f, 2.6f), rng, InteriorNpc.Role.Queue, InteriorManager.I, false);
                w.SnapFacing(Vector3.left); people.Add(w);
                InteriorNpc c = InteriorNpc.Create(b + new Vector3(-3.6f, 0f, 5.2f), rng, InteriorNpc.Role.Queue, InteriorManager.I, false);
                c.SnapFacing(Vector3.forward); people.Add(c);
            }
            else
            {
                grocerCashier = InteriorNpc.Create(b + new Vector3(6.5f, 0f, 9.4f), rng, InteriorNpc.Role.Cashier, InteriorManager.I, true);
                grocerCashier.SnapFacing(Vector3.left);
                people.Add(grocerCashier);
                for (int i = 0; i < 4; i++)
                {
                    InteriorNpc n = InteriorNpc.Create(b + GrocerSpot(), rng, InteriorNpc.Role.Shopper, InteriorManager.I, false);
                    n.Wander = () => b + GrocerSpot();
                    people.Add(n);
                }
                InteriorNpc q = InteriorNpc.Create(b + new Vector3(4.2f, 0f, 9.4f), rng, InteriorNpc.Role.Queue, InteriorManager.I, false);
                q.SnapFacing(Vector3.right); people.Add(q);
            }
        }

        Vector3 GrocerSpot() { return new Vector3(UnityEngine.Random.Range(-7f, 4f), 0f, UnityEngine.Random.Range(4f, 12f)); }

        // ------------------------------------------------------------------ interaction

        string Interact(bool can, Vector3 pos)
        {
            if (!can || busy || where == Where.None) return "";
            bool e = GInput.GetKeyDown(KeyCode.E);
            Vector3 b = where == Where.Barber ? BarberBase : GrocerBase;
            Vector3 l = pos - b;
            if (l.z < 3.4f && Mathf.Abs(l.x) < 3.2f) { if (e) { Leave(); return ""; } return "[E]  Dışarı çık"; }

            if (where == Where.Barber)
            {
                if (Vector2.Distance(new Vector2(l.x, l.z), new Vector2(0f, 5.2f)) < 2.2f)
                {
                    if (e) { OpenBarber(); return ""; }
                    return "[E]  Berber koltuğu  ·  saçını yaptır";
                }
            }
            else
            {
                if (Vector2.Distance(new Vector2(l.x, l.z), new Vector2(5.0f, 8.6f)) < 2.6f)
                {
                    if (e) { OpenGrocerCheckout(); return ""; }
                    return "[E]  Kasa / Tartı";
                }
                int best = -1; float bd = 2.2f;
                for (int i = 0; i < picks.Count; i++)
                {
                    float d = Vector2.Distance(new Vector2(l.x, l.z), new Vector2(picks[i].pos.x, picks[i].pos.z));
                    if (d < bd) { bd = d; best = i; }
                }
                if (best >= 0)
                {
                    Item it = picks[best];
                    if (e)
                    {
                        basket.Add(it);
                        if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Pickup, 0.5f, UnityEngine.Random.Range(0.9f, 1.3f));
                        GameManager.I.Notify("1 kg " + it.name + " sepette  ·  " + UIFactory.Money(BasketTotal()), UITheme.Cyan);
                    }
                    return "[E]  " + it.name + "  ·  <color=#4EE38E>$" + it.price + "/kg</color>   (sepet: " + basket.Count + ")";
                }
            }
            return "";
        }

        // ------------------------------------------------------------------ barber UI

        void EnsureBarberUI()
        {
            if (barberRoot != null) return;
            Transform canvas = GameManager.I.UI.ModalCanvas.transform;
            barberRoot = UIFactory.Panel(canvas, "BarberPanel", UITheme.Panel, 18f);
            barberRoot.anchorMin = barberRoot.anchorMax = new Vector2(1f, 0.5f);
            barberRoot.pivot = new Vector2(1f, 0.5f);
            barberRoot.anchoredPosition = new Vector2(-50f, 0f);
            barberRoot.sizeDelta = new Vector2(520f, 520f);
            barberTitle = UIFactory.Label(barberRoot, "T", "BERBER  ·  SAÇ MODELİ", 26, UITheme.Cyan, TextAnchor.UpperLeft, UITheme.Display);
            Anchor(barberTitle.rectTransform, 0, 1, 1, 1, 24, -64, -24, -18);
            Row("STİL", 0.72f, out barberStyleText, () => Step(-1, 0), () => Step(1, 0));
            Row("RENK", 0.52f, out barberColorText, () => Step(0, -1), () => Step(0, 1));
            barberPriceText = UIFactory.Label(barberRoot, "Price", "", 22, UITheme.Amber, TextAnchor.MiddleCenter, UITheme.Display);
            Anchor(barberPriceText.rectTransform, 0, 0.32f, 1, 0.44f, 20, 0, -20, 0);
            Button cut = UIFactory.Button(barberRoot, "Cut", "SAÇIMI KES", StartCut, UITheme.Good, 22);
            Anchor(cut.GetComponent<RectTransform>(), 0.05f, 0.12f, 0.52f, 0.26f, 0, 0, 0, 0);
            Button cancel = UIFactory.Button(barberRoot, "Cancel", "Vazgeç", CancelBarber, UITheme.Muted, 20);
            Anchor(cancel.GetComponent<RectTransform>(), 0.56f, 0.12f, 0.95f, 0.26f, 0, 0, 0, 0);
            barberRoot.gameObject.SetActive(false);
        }

        void Row(string label, float y, out Text value, Action left, Action right)
        {
            Text l = UIFactory.Label(barberRoot, "L" + label, label, 15, UITheme.Muted, TextAnchor.MiddleLeft, UITheme.Display);
            Anchor(l.rectTransform, 0, y + 0.07f, 1, y + 0.13f, 28, 0, -28, 0);
            Button lb = UIFactory.Button(barberRoot, "Left" + label, "◀", left, UITheme.Cyan, 26);
            Anchor(lb.GetComponent<RectTransform>(), 0.05f, y - 0.07f, 0.2f, y + 0.07f, 0, 0, 0, 0);
            value = UIFactory.Label(barberRoot, "V" + label, "", 24, UITheme.White, TextAnchor.MiddleCenter, UITheme.Display);
            Anchor(value.rectTransform, 0.21f, y - 0.07f, 0.79f, y + 0.07f, 0, 0, 0, 0);
            Button rb = UIFactory.Button(barberRoot, "Right" + label, "▶", right, UITheme.Cyan, 26);
            Anchor(rb.GetComponent<RectTransform>(), 0.8f, y - 0.07f, 0.95f, y + 0.07f, 0, 0, 0, 0);
        }

        static void Anchor(RectTransform r, float ax, float ay, float bx, float by, float l, float b, float rr, float t)
        {
            r.anchorMin = new Vector2(ax, ay); r.anchorMax = new Vector2(bx, by);
            r.offsetMin = new Vector2(l, b); r.offsetMax = new Vector2(rr, t);
        }

        void OpenBarber()
        {
            EnsureBarberUI();
            prevStyle = selStyle = HairStyle; prevColor = selColor = HairColor;
            RefreshBarber();
            barberRoot.gameObject.SetActive(true);
            GameManager.I.OpenModal("choice");
            InteriorManager.I.ExtraClose = CancelBarberSilent;
            // mirror view: camera in front of the face
            PlayerController pl = GameManager.I.Player;
            pl.transform.rotation = Quaternion.identity;
            CameraRig cam = CameraRig.Instance;
            if (cam != null)
            {
                cam.SetCinematic(true);
                Camera.main.transform.position = pl.transform.position + new Vector3(0.35f, 1.7f, 1.7f);
                Camera.main.transform.LookAt(pl.transform.position + Vector3.up * 1.62f);
            }
            if (barberNpc != null) barberNpc.Gesture(CharacterAnimator.Gesture.Wave, 1.5f);
        }

        /// <summary>QA helper: opens the barber panel with a preview style selected.</summary>
        public void QaBarber() { OpenBarber(); Step(3, 4); }

        void Step(int ds, int dc)
        {
            selStyle = (selStyle + ds + HairStyler.StyleNames.Length) % HairStyler.StyleNames.Length;
            selColor = (selColor + dc + HairStyler.Colors.Length) % HairStyler.Colors.Length;
            HairStyler.Apply(GameManager.I.Player.Avatar, selStyle, selColor);   // live preview
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Click, 0.4f);
            RefreshBarber();
        }

        int BarberPrice() { return HairStyler.StylePrice[selStyle] + (selColor != HairColor ? 15 : 0); }

        void RefreshBarber()
        {
            barberStyleText.text = HairStyler.StyleNames[selStyle];
            barberColorText.text = HairStyler.ColorNames[selColor];
            bool same = selStyle == HairStyle && selColor == HairColor;
            barberPriceText.text = same ? "Aynı saç — değişiklik yok" : "Ücret:  " + UIFactory.Money(BarberPrice());
        }

        void CloseBarberUI()
        {
            if (barberRoot != null) barberRoot.gameObject.SetActive(false);
            if (InteriorManager.I != null) InteriorManager.I.ExtraClose = null;
            if (GameManager.I != null) GameManager.I.CloseModal();
            RestoreCamera();
        }

        void RestoreCamera()
        {
            CameraRig cam = CameraRig.Instance;
            if (cam != null && GameManager.I != null && GameManager.I.Player != null)
            {
                cam.SetCinematic(false);
                cam.SetTarget(GameManager.I.Player.transform, false);
                cam.SnapBehind();
            }
        }

        void CancelBarberSilent()
        {
            HairStyler.Apply(GameManager.I.Player.Avatar, HairStyle, HairColor);
            if (barberRoot != null) barberRoot.gameObject.SetActive(false);
            RestoreCamera();
        }

        void CancelBarber()
        {
            HairStyler.Apply(GameManager.I.Player.Avatar, HairStyle, HairColor);
            CloseBarberUI();
        }

        void StartCut()
        {
            if (selStyle == HairStyle && selColor == HairColor) { CancelBarber(); return; }
            CloseBarberUI();
            // the camera stays on the face while the barber works
            CameraRig cam = CameraRig.Instance;
            if (cam != null) cam.SetCinematic(true);
            StartCoroutine(CutRoutine());
        }

        IEnumerator CutRoutine()
        {
            busy = true;
            PlayerController pl = GameManager.I.Player;
            pl.SetScripted(true);
            HairStyler.Apply(pl.Avatar, HairStyle, HairColor);     // old hair while the barber works
            Camera.main.transform.position = pl.transform.position + new Vector3(0.9f, 1.75f, 1.5f);
            GameManager.I.Notify("Berber saçını kesiyor...", UITheme.Amber);
            for (int i = 0; i < 8; i++)
            {
                if (barberNpc != null) barberNpc.Gesture(i % 2 == 0 ? CharacterAnimator.Gesture.Point : CharacterAnimator.Gesture.Drink, 0.5f);
                if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Click, 0.5f, UnityEngine.Random.Range(1.6f, 2.3f));   // scissor snips
                Camera.main.transform.LookAt(pl.transform.position + Vector3.up * 1.6f);
                yield return new WaitForSecondsRealtime(0.45f);
            }
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Pickup, 0.7f, 1.4f);
            prevStyle = HairStyle; prevColor = HairColor;
            HairStyler.Apply(pl.Avatar, selStyle, selColor);
            pl.SetScripted(false);
            busy = false;
            RestoreCamera();
            GameManager.I.Notify("Hazır! Yepyeni bir görünüm.", UITheme.Good);
            // payment
            int price = BarberPrice();
            List<InteriorManager.ChoiceOption> opts = new List<InteriorManager.ChoiceOption>();
            string body = "Yeni görünüm: <color=#00E5FF>" + HairStyler.StyleNames[selStyle] + " · " + HairStyler.ColorNames[selColor] + "</color>\n\nÜcret:  <color=#FFBB40>" + UIFactory.Money(price) + "</color>      NAKİT  " + UIFactory.Money(GameManager.I.Money);
            if (GameManager.I.Money >= price) opts.Add(new InteriorManager.ChoiceOption("Öde  (" + UIFactory.Money(price) + ")", PayBarber, UITheme.Good));
            else
            {
                body += "\n\n<color=#FF4A5C>Paran yetmiyor.</color>";
                opts.Add(new InteriorManager.ChoiceOption("Eski saça dön (ücretsiz)", RevertHair, UITheme.Muted));
            }
            opts.Add(new InteriorManager.ChoiceOption("Ödemeden kaç!", RunAway, UITheme.Bad));
            InteriorManager.I.ShowChoice("BERBER  ·  ÖDEME", body, opts);
        }

        void PayBarber()
        {
            if (!GameManager.I.SpendMoney(BarberPrice())) return;
            HairStyle = selStyle; HairColor = selColor;
            GameManager.I.Notify("Teşekkürler, yine bekleriz!", UITheme.Good);
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Cash, 0.7f);
            InteriorManager.I.CloseChoice();
        }

        void RevertHair()
        {
            HairStyler.Apply(GameManager.I.Player.Avatar, HairStyle, HairColor);
            GameManager.I.Notify("Saçın eski haline getirildi.", UITheme.Muted);
            InteriorManager.I.CloseChoice();
        }

        void RunAway()
        {
            // keep the new hair, skip the bill: the barber phones the police
            HairStyle = selStyle; HairColor = selColor;
            InteriorManager.I.CloseChoice();
            GameManager.I.ReportCrime(1, "Berber seni ihbar etti: ödemeden kaçtın!");
            if (barberNpc != null) barberNpc.Gesture(CharacterAnimator.Gesture.Point, 3f);
        }

        /// <summary>Applies a saved hairstyle (called after loading a game).</summary>
        public void SetSaved(int style, int color)
        {
            HairStyle = style; HairColor = color;
            if (GameManager.I != null && GameManager.I.Player != null && (style != 0 || color != 0)) HairStyler.Apply(GameManager.I.Player.Avatar, style, color);
        }

        // ------------------------------------------------------------------ greengrocer checkout

        float BasketTotal() { float t = 0; for (int i = 0; i < basket.Count; i++) t += basket[i].price; return t; }

        void OpenGrocerCheckout()
        {
            float total = BasketTotal();
            Dictionary<string, int> counts = new Dictionary<string, int>();
            for (int i = 0; i < basket.Count; i++) { int c; counts.TryGetValue(basket[i].name, out c); counts[basket[i].name] = c + 1; }
            string body = basket.Count == 0 ? "Sepetin boş.\n" : "";
            foreach (KeyValuePair<string, int> kv in counts) body += kv.Value + " kg  " + kv.Key + "\n";
            body += "\n<color=#FFBB40>TOPLAM  " + UIFactory.Money(total) + "</color>      NAKİT  " + UIFactory.Money(GameManager.I.Money);
            List<InteriorManager.ChoiceOption> opts = new List<InteriorManager.ChoiceOption>();
            bool afford = GameManager.I.Money >= total;
            if (basket.Count > 0 && afford) opts.Add(new InteriorManager.ChoiceOption("Öde  (" + UIFactory.Money(total) + ")", GrocerPay, UITheme.Good));
            if (basket.Count > 0 && !afford)
            {
                body += "\n\n<color=#FF4A5C>Paran yetmiyor.</color>";
                if (!Calm.On) opts.Add(new InteriorManager.ChoiceOption("Meyveleri kap ve kaç (çal)", GrocerSteal, UITheme.Bad));
                opts.Add(new InteriorManager.ChoiceOption("Bırak ve git", GrocerAbandon, UITheme.Muted));
            }
            WeaponDef w = GameManager.I.Player.Combat != null ? GameManager.I.Player.Combat.Equipped : null;
            if (w != null && w.cls != WeaponClass.Melee && !robbed) opts.Add(new InteriorManager.ChoiceOption("Silah çek: \"Kasayı boşalt!\"", GrocerRob, UITheme.Pink));
            opts.Add(new InteriorManager.ChoiceOption("Vazgeç", InteriorManager.I.CloseChoice, UITheme.Muted));
            InteriorManager.I.ShowChoice("MANAV  ·  KASA", body, opts);
            if (grocerCashier != null) grocerCashier.Gesture(CharacterAnimator.Gesture.Talk, 2f);
        }

        void EatBasket()
        {
            int heal = 0;
            for (int i = 0; i < basket.Count; i++) heal += basket[i].heal;
            if (heal > 0) GameManager.I.HealPlayer(heal);
            basket.Clear();
        }

        void GrocerPay()
        {
            if (!GameManager.I.SpendMoney(BasketTotal())) return;
            EatBasket();
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Cash, 0.7f);
            GameManager.I.Notify("Afiyet olsun!", UITheme.Good);
            InteriorManager.I.CloseChoice();
        }

        void GrocerSteal()
        {
            EatBasket();
            InteriorManager.I.CloseChoice();
            GameManager.I.ReportCrime(2, "Manav bağırıyor: HIRSIZ!");
        }

        void GrocerAbandon() { basket.Clear(); InteriorManager.I.CloseChoice(); GameManager.I.Notify("Sepeti bıraktın.", UITheme.Muted); }

        void GrocerRob()
        {
            if (Justice.I != null) Justice.I.Witnessed();
            robbed = true;
            int loot = UnityEngine.Random.Range(150, 500);
            GameManager.I.AddMoney(loot);
            InteriorManager.I.CloseChoice();
            GameManager.I.Notify("Manav kasayı boşalttı: +" + UIFactory.Money(loot), UITheme.Amber);
            GameManager.I.ReportCrime(2, "Silahlı soygun!");
            if (grocerCashier != null) grocerCashier.Gesture(CharacterAnimator.Gesture.Shrug, 10f);
            for (int i = 0; i < people.Count; i++) if (people[i] != null) people[i].Panic();
        }

        // ------------------------------------------------------------------ building

        GameObject B(Vector3 b, string name, Vector3 local, Vector3 size, Material m, bool collider = false)
        {
            return MeshFactory.Box(root, name, b + local, size, m, collider);
        }

        GameObject Prim(Vector3 b, PrimitiveType t, Vector3 local, Vector3 scale, Material m)
        {
            GameObject go = GameObject.CreatePrimitive(t);
            go.transform.SetParent(root, false);
            go.transform.position = b + local; go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            Destroy(go.GetComponent<Collider>());
            return go;
        }

        void Lamp(Vector3 pos, float range, float intensity, Color c)
        {
            GameObject g = new GameObject("ShopLight");
            g.transform.SetParent(root, false); g.transform.position = pos;
            Light l = g.AddComponent<Light>();
            l.type = LightType.Point; l.range = range; l.intensity = intensity; l.color = c; l.shadows = LightShadows.None;
        }

        void Shell(Vector3 b, float w, float d, float h, Material wall, Material floor, Material ceil)
        {
            float cx = 0f, cz = d / 2f;
            B(b, "Floor", new Vector3(cx, -0.1f, cz), new Vector3(w + 1f, 0.2f, d + 1f), floor, true);
            B(b, "Ceiling", new Vector3(cx, h + 0.1f, cz), new Vector3(w + 1f, 0.2f, d + 1f), ceil, true);
            B(b, "WallBack", new Vector3(cx, h / 2f, d + 0.15f), new Vector3(w + 0.6f, h, 0.3f), wall, true);
            B(b, "WallL", new Vector3(-w / 2f - 0.15f, h / 2f, cz), new Vector3(0.3f, h, d), wall, true);
            B(b, "WallR", new Vector3(w / 2f + 0.15f, h / 2f, cz), new Vector3(0.3f, h, d), wall, true);
            float seg = w / 2f - 1.5f;
            B(b, "FrontL", new Vector3(-(1.5f + seg / 2f), h / 2f, -0.15f), new Vector3(seg, h, 0.3f), wall, true);
            B(b, "FrontR", new Vector3(1.5f + seg / 2f, h / 2f, -0.15f), new Vector3(seg, h, 0.3f), wall, true);
            B(b, "DoorHeader", new Vector3(0, h - 0.5f, -0.15f), new Vector3(3f, 1f, 0.3f), wall);
            B(b, "DoorStop", new Vector3(0, 1.5f, -0.4f), new Vector3(3f, 3f, 0.2f), wall, true).GetComponent<MeshRenderer>().enabled = false;
            MeshFactory.ExitDoor(root, b + new Vector3(0f, 0f, -0.2f), 3f, h - 1f);
            B(b, "DoorMat", new Vector3(0, 0.02f, 1.1f), new Vector3(2.6f, 0.03f, 1.4f), MaterialLibrary.Plastic);
            MeshFactory.NeonSign(root, "ExitSign", "ÇIKIŞ", new Color(0.3f, 1f, 0.4f), b + new Vector3(0, h - 0.4f, 0.1f), 2.2f, 0.55f, 180f);
        }

        void Batch()
        {
            List<GameObject> list = new List<GameObject>();
            MeshRenderer[] rs = root.GetComponentsInChildren<MeshRenderer>();
            for (int i = 0; i < rs.Length; i++)
            {
                MeshFilter mf = rs[i].GetComponent<MeshFilter>();
                if (rs[i].sharedMaterial == null || mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable || rs[i].GetComponent<TextMesh>() != null) continue;
                list.Add(rs[i].gameObject);
            }
            try { if (list.Count > 1) StaticBatchingUtility.Combine(list.ToArray(), root.gameObject); } catch (Exception) { }
        }

        void BuildBarber()
        {
            barberBuilt = true;
            root = new GameObject("BarberInterior").transform; root.SetParent(transform, false);
            Vector3 b = BarberBase;
            Material wall = MaterialLibrary.Cloth(new Color(0.15f, 0.2f, 0.32f));
            Material floor = MaterialLibrary.Cloth(new Color(0.9f, 0.9f, 0.92f));
            Shell(b, 12f, 10f, 3.4f, wall, floor, MaterialLibrary.Cloth(new Color(0.95f, 0.95f, 0.95f)));
            for (int x = 0; x < 6; x++) for (int z = 0; z < 5; z++)
                    B(b, "Tile", new Vector3(-5f + x * 2f, 0.005f, 1f + z * 2f), new Vector3(2f, 0.01f, 2f), ((x + z) & 1) == 0 ? floor : MaterialLibrary.Cloth(new Color(0.15f, 0.15f, 0.18f)));
            Material chrome = MaterialLibrary.Metal;
            Material leather = MaterialLibrary.Cloth(new Color(0.75f, 0.1f, 0.15f));
            // mirrors along the back wall with a chair in front of each
            Material mirror = MaterialLibrary.Neon(new Color(0.7f, 0.85f, 1f), "mirror");
            for (int i = -1; i <= 1; i++)
            {
                float x = i * 3.6f;
                B(b, "MirrorFrame", new Vector3(x, 1.75f, 9.78f), new Vector3(2.4f, 1.8f, 0.1f), MaterialLibrary.Cloth(new Color(0.8f, 0.65f, 0.2f)));
                B(b, "Mirror", new Vector3(x, 1.75f, 9.72f), new Vector3(2.2f, 1.6f, 0.05f), mirror);
                B(b, "Counter", new Vector3(x, 0.45f, 9.4f), new Vector3(2.4f, 0.9f, 0.5f), MaterialLibrary.Cloth(new Color(0.1f, 0.1f, 0.12f)), true);
                for (int k = 0; k < 4; k++) B(b, "Bottle", new Vector3(x - 0.8f + k * 0.5f, 1.05f, 9.4f), new Vector3(0.1f, 0.25f, 0.1f), MaterialLibrary.Cloth(ProductColor(k + i)));
                // chair
                B(b, "ChairBase", new Vector3(x, 0.2f, 6.4f), new Vector3(0.7f, 0.12f, 0.7f), chrome, true);
                B(b, "ChairPost", new Vector3(x, 0.4f, 6.4f), new Vector3(0.12f, 0.4f, 0.12f), chrome);
                B(b, "ChairSeat", new Vector3(x, 0.62f, 6.4f), new Vector3(0.8f, 0.18f, 0.8f), leather);
                B(b, "ChairBack", new Vector3(x, 1.15f, 6.78f), new Vector3(0.8f, 0.95f, 0.15f), leather);
                B(b, "Footrest", new Vector3(x, 0.2f, 5.85f), new Vector3(0.6f, 0.06f, 0.3f), chrome);
            }
            // barber pole + sign
            Prim(b, PrimitiveType.Cylinder, new Vector3(-5.3f, 1.0f, 2f), new Vector3(0.3f, 0.7f, 0.3f), MaterialLibrary.Cloth(Color.white));
            Prim(b, PrimitiveType.Cylinder, new Vector3(-5.3f, 1.0f, 2f), new Vector3(0.31f, 0.1f, 0.31f), MaterialLibrary.Cloth(new Color(0.85f, 0.1f, 0.15f)));
            Prim(b, PrimitiveType.Cylinder, new Vector3(-5.3f, 1.4f, 2f), new Vector3(0.31f, 0.1f, 0.31f), MaterialLibrary.Cloth(new Color(0.15f, 0.25f, 0.8f)));
            Prim(b, PrimitiveType.Cylinder, new Vector3(-5.3f, 0.6f, 2f), new Vector3(0.31f, 0.1f, 0.31f), MaterialLibrary.Cloth(new Color(0.15f, 0.25f, 0.8f)));
            MeshFactory.NeonSign(root, "BarberSign", "BERBER", new Color(1f, 0.3f, 0.35f), b + new Vector3(0, 3.0f, 9.7f), 4.5f, 0.8f);
            // waiting area
            B(b, "Sofa", new Vector3(5.2f, 0.35f, 3.4f), new Vector3(0.9f, 0.7f, 2.6f), MaterialLibrary.Cloth(new Color(0.2f, 0.3f, 0.45f)), true);
            B(b, "SofaBack", new Vector3(5.6f, 0.8f, 3.4f), new Vector3(0.2f, 0.6f, 2.6f), MaterialLibrary.Cloth(new Color(0.2f, 0.3f, 0.45f)));
            B(b, "MagTable", new Vector3(3.6f, 0.25f, 3.4f), new Vector3(0.7f, 0.5f, 1.2f), MaterialLibrary.Wood, true);
            // hairstyle posters
            for (int i = 0; i < 4; i++)
                B(b, "Poster", new Vector3(-5.93f, 1.9f, 3.0f + i * 1.5f), new Vector3(0.04f, 1.0f, 0.8f), MaterialLibrary.Neon(HairStyler.Colors[(i * 2) % HairStyler.Colors.Length] + new Color(0.2f, 0.2f, 0.2f), "poster" + i));
            Lamp(b + new Vector3(-3f, 3f, 5f), 11f, 2.6f, new Color(1f, 0.97f, 0.9f));
            Lamp(b + new Vector3(3f, 3f, 5f), 11f, 2.6f, new Color(1f, 0.97f, 0.9f));
            Lamp(b + new Vector3(0f, 3f, 2f), 9f, 1.8f, new Color(1f, 0.9f, 0.8f));
            Batch();
        }

        Color ProductColor(int i)
        {
            Color[] pal = { new Color(0.9f, 0.2f, 0.2f), new Color(0.2f, 0.5f, 0.9f), new Color(0.95f, 0.8f, 0.15f), new Color(0.2f, 0.75f, 0.4f), new Color(0.7f, 0.35f, 0.85f) };
            return pal[Mathf.Abs(i) % pal.Length];
        }

        void BuildGrocer()
        {
            grocerBuilt = true;
            root = new GameObject("GrocerInterior").transform; root.SetParent(transform, false);
            Vector3 b = GrocerBase;
            Material wall = MaterialLibrary.Cloth(new Color(0.93f, 0.9f, 0.78f));
            Material floor = MaterialLibrary.Cloth(new Color(0.55f, 0.4f, 0.28f));
            Shell(b, 20f, 14f, 3.6f, wall, floor, MaterialLibrary.Cloth(new Color(0.95f, 0.95f, 0.92f)));
            Material wood = MaterialLibrary.Wood;
            Material green = MaterialLibrary.Cloth(new Color(0.2f, 0.6f, 0.25f));
            B(b, "BandL", new Vector3(-9.98f, 2.9f, 7f), new Vector3(0.05f, 0.5f, 14f), green);
            B(b, "BandR", new Vector3(9.98f, 2.9f, 7f), new Vector3(0.05f, 0.5f, 14f), green);
            B(b, "BandBack", new Vector3(0, 2.9f, 13.98f), new Vector3(20f, 0.5f, 0.05f), green);
            MeshFactory.NeonSign(root, "ManavSign", "MANAV", new Color(0.5f, 1f, 0.3f), b + new Vector3(0, 3.0f, 13.7f), 5f, 0.9f);

            // produce stands: three long rows of crates
            string[] names = { "Elma", "Armut", "Muz", "Portakal", "Domates", "Salatalık", "Biber", "Patlıcan", "Havuç", "Limon", "Üzüm", "Çilek" };
            Color[] cols = { new Color(0.85f, 0.12f, 0.1f), new Color(0.7f, 0.8f, 0.25f), new Color(0.98f, 0.85f, 0.15f), new Color(0.98f, 0.55f, 0.1f),
                             new Color(0.9f, 0.15f, 0.1f), new Color(0.3f, 0.65f, 0.2f), new Color(0.2f, 0.7f, 0.2f), new Color(0.35f, 0.12f, 0.4f),
                             new Color(0.95f, 0.5f, 0.1f), new Color(0.98f, 0.9f, 0.2f), new Color(0.45f, 0.15f, 0.5f), new Color(0.95f, 0.15f, 0.25f) };
            float[] price = { 2, 3, 2, 3, 4, 3, 5, 3, 2, 3, 6, 7 };
            int idx = 0;
            for (int row = 0; row < 3; row++)
            {
                float x = -6.5f + row * 4.2f;
                for (int s = 0; s < 4 && idx < names.Length; s++, idx++)
                {
                    float z = 4.2f + s * 2.4f;
                    B(b, "Crate", new Vector3(x, 0.4f, z), new Vector3(1.7f, 0.8f, 2.0f), wood, true);
                    B(b, "CrateSlope", new Vector3(x, 0.85f, z - 0.1f), new Vector3(1.6f, 0.1f, 1.9f), MaterialLibrary.Cloth(new Color(0.35f, 0.25f, 0.15f)));
                    Material fm = MaterialLibrary.Cloth(cols[idx]);
                    bool round = idx != 5 && idx != 6 && idx != 8;
                    for (int a = 0; a < 5; a++)
                        for (int c = 0; c < 6; c++)
                            for (int lay = 0; lay < 2; lay++)
                            {
                                Vector3 p = new Vector3(x + (a - 2) * 0.3f, 0.95f + lay * 0.14f + (c * 0.01f), z - 0.8f + c * 0.3f);
                                if (round) Prim(b, PrimitiveType.Sphere, p, Vector3.one * 0.22f, fm);
                                else Prim(b, PrimitiveType.Cube, p, new Vector3(0.12f, 0.12f, 0.3f), fm);
                            }
                    // price tag
                    B(b, "Tag", new Vector3(x, 1.18f, z - 1.05f), new Vector3(0.5f, 0.2f, 0.04f), MaterialLibrary.Cloth(new Color(1f, 0.95f, 0.5f)));
                    Item it = new Item();
                    it.name = names[idx]; it.price = price[idx]; it.heal = 3 + (int)price[idx] / 2; it.color = cols[idx]; it.pos = new Vector3(x + 1.5f, 0, z);
                    if (row == 2) it.pos = new Vector3(x - 1.5f, 0, z);
                    picks.Add(it);
                }
            }
            // wall shelves with jars + hanging garlic/onion nets
            B(b, "WallShelf", new Vector3(-9.5f, 1.2f, 7f), new Vector3(0.9f, 2.4f, 10f), wood, true);
            for (int t = 0; t < 4; t++)
                for (int k = 0; k < 14; k++)
                    Prim(b, PrimitiveType.Cylinder, new Vector3(-9.05f, 0.4f + t * 0.55f, 2.4f + k * 0.7f), new Vector3(0.28f, 0.15f, 0.28f), MaterialLibrary.Cloth(ProductColor(k + t)));
            // counter + scale + register
            B(b, "Counter", new Vector3(6.5f, 0.5f, 8.2f), new Vector3(1.4f, 1.0f, 4.4f), MaterialLibrary.Cloth(new Color(0.2f, 0.55f, 0.25f)), true);
            B(b, "CounterTop", new Vector3(6.5f, 1.02f, 8.2f), new Vector3(1.55f, 0.06f, 4.55f), MaterialLibrary.Cloth(new Color(0.92f, 0.92f, 0.88f)));
            B(b, "ScaleBase", new Vector3(6.4f, 1.12f, 7.2f), new Vector3(0.5f, 0.12f, 0.5f), MaterialLibrary.Metal);
            B(b, "ScaleScreen", new Vector3(6.4f, 1.3f, 7.0f), new Vector3(0.3f, 0.2f, 0.04f), MaterialLibrary.Neon(new Color(0.4f, 1f, 0.5f), "scalescreen"));
            B(b, "Register", new Vector3(6.4f, 1.25f, 9.4f), new Vector3(0.5f, 0.4f, 0.45f), MaterialLibrary.Plastic);
            B(b, "Awning", new Vector3(0, 3.25f, 1.0f), new Vector3(5f, 0.1f, 2f), MaterialLibrary.Cloth(new Color(0.9f, 0.25f, 0.2f)));
            Lamp(b + new Vector3(-4f, 3.2f, 5f), 13f, 2.5f, new Color(1f, 0.97f, 0.85f));
            Lamp(b + new Vector3(3f, 3.2f, 5f), 13f, 2.5f, new Color(1f, 0.97f, 0.85f));
            Lamp(b + new Vector3(0f, 3.2f, 11f), 13f, 2.5f, new Color(1f, 0.97f, 0.85f));
            Batch();
        }
    }
}
