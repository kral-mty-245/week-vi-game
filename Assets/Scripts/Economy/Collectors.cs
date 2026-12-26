using System.Collections;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 7.7: a loan that is not paid back. The bank writes twice; from the third day the bailiffs take what is in the account, and
    /// then a car: two men in suits come and it leaves on a truck.
    /// </summary>
    public class Collectors : MonoBehaviour
    {
        static Collectors I;
        static GameManager G { get { return GameManager.I; } }
        static int Days { get { return SlotPrefs.GetInt("borc.gun", 0); } set { SlotPrefs.SetInt("borc.gun", value); } }

        /// <summary>The player paid: a real part of the debt buys time.</summary>
        public static void Paid(float amount, float before) { if (amount >= Mathf.Min(500f, before * 0.05f)) Days = 0; }

        /// <summary>Once per day in the game.</summary>
        public static void NewDay(EconomySystem e)
        {
            if (e == null || G == null || G.OnlineMode) return;
            if (e.Debt < 50f) { Days = 0; return; }
            int d = Days + 1; Days = d; string owe = UIFactory.Money(e.Debt); Debug.Log("[Haciz] gun " + d + " borc " + e.Debt.ToString("0"));
            if (d == 1) { Tell("Borcunuz " + owe + ". Bugün ödeme görmedik. Banka uygulamasından ödeyebilirsiniz."); return; }
            if (d == 2) { Tell("SON UYARI: " + owe + " borcunuz için yarın haciz başlayacak. En az 500$ ödeyin."); return; }
            if (StoryMode.InMission) { Days = 2; return; }
            float take = Mathf.Min(e.BankBalance, e.Debt); if (take > 0f) { e.Seize(take); Tell("Hesabınızdan " + UIFactory.Money(take) + " haczedildi. Kalan borç: " + UIFactory.Money(e.Debt)); }
            if (e.Debt < 50f) { Days = 0; return; }
            OwnedCar c = Choose(e.Debt); if (c == null) { float cash = Mathf.Min(G.Money, Mathf.Max(0f, G.Money * 0.35f)); if (cash > 1f) { G.Money -= cash; G.AddMoney(0f, false); e.Cut(cash); Tell("Nakdinizin bir kısmı haczedildi: " + UIFactory.Money(cash)); } return; }
            if (I == null) { I = new GameObject("Collectors").AddComponent<Collectors>(); DontDestroyOnLoad(I.gameObject); }
            I.StartCoroutine(I.Tow(c, e));
        }
        static void Tell(string s) { if (G.Phone != null) G.Phone.AddMessage("Bank of L.A.", s); G.Notify("Banka: " + s, UITheme.Amber); }

        /// <summary>The cheapest car that covers the debt, or else the most expensive one.</summary>
        static OwnedCar Choose(float debt)
        {
            OwnedCar best = null; float bv = 0f;
            foreach (OwnedCar c in Garage.Cars)
            {
                if (c.wrecked || c.Def == null || G.Player != null && c.live != null && G.Player.CurrentVehicle == c.live) continue; float v = Garage.SellPrice(c);
                bool ok = v >= debt, bestOk = best != null && bv >= debt; if (best == null || ok && (!bestOk || v < bv) || !ok && !bestOk && v > bv) { best = c; bv = v; }
            }
            return best;
        }

        static void Take(OwnedCar c, EconomySystem e)
        {
            float v = Garage.SellPrice(c); Garage.Cars.Remove(c); float back = Mathf.Max(0f, v - e.Debt); e.Cut(Mathf.Min(v, e.Debt)); if (back > 0f) e.PayIn(back); if (e.Debt < 50f) Days = 0;
            Tell(c.Def.name + " haczedildi, " + UIFactory.Money(v) + " sayıldı. Kalan borç: " + UIFactory.Money(e.Debt));
        }

        IEnumerator Tow(OwnedCar c, EconomySystem e)
        {
            Vehicle v = c.live; bool near = v != null && G.Player != null && (v.transform.position - G.Player.transform.position).sqrMagnitude < 140f * 140f && !WeatherSystem.PlayerIndoors;
            if (!near) { if (v != null) Destroy(v.gameObject); Take(c, e); yield break; }
            G.Notify("Haciz memurları " + v.def.name + " için geldi!", UITheme.Bad); Waypoint.Set(v.transform.position); v.hold = true;
            Vector3 f = v.transform.forward, r = v.transform.right; f.y = 0f; f.Normalize(); Vector3 at = v.transform.position; float len = v.def.length;
            Vehicle truck = VehicleFactory.Spawn("truck", Floor(at + f * (len * 0.5f + 5.2f)) + Vector3.up * 0.25f, v.transform.eulerAngles.y, false, false); if (truck != null) { truck.hold = true; truck.claimed = true; }
            Pedestrian[] men = new Pedestrian[2];
            for (int i = 0; i < 2; i++) { men[i] = G.Npcs != null ? G.Npcs.SpawnStyled(Floor(at + r * ((i == 0 ? -1f : 1f) * (v.def.width * 0.5f + 0.9f)) + f * 0.6f), Suit(i)) : null; if (men[i] != null) { men[i].Stay(16f, at); } }
            yield return new WaitForSeconds(2f); if (men[0] != null) men[0].Shout("Haciz! Borcunu ödemedin, araba bizde.");
            for (float t = 0f; t < 7f; t += Time.deltaTime)
            {
                if (v == null || !v.IsAlive || truck == null || !truck.IsAlive || G.Player != null && G.Player.CurrentVehicle == v) { Off(v, truck, men); if (v != null && v.driver != null) { G.Notify("Arabayı kaçırdın. Yarın yine gelecekler.", UITheme.Amber); } yield break; }
                yield return null;
            }
            // the car's nose goes up behind the truck, and off they go
            Rigidbody rb = v.GetComponent<Rigidbody>(), tb = truck.GetComponent<Rigidbody>(); foreach (Collider k in v.GetComponentsInChildren<Collider>()) k.enabled = false; rb.isKinematic = true; tb.isKinematic = true; v.enabled = false; truck.enabled = false;
            v.transform.SetParent(truck.transform, true); Vector3 p0 = v.transform.localPosition, p1 = new Vector3(0f, 0.55f, -truck.def.length * 0.5f - len * 0.5f + 0.35f); Quaternion q0 = v.transform.localRotation, q1 = Quaternion.Euler(-9f, 0f, 0f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 1.8f) { if (v == null) yield break; float s = Mathf.SmoothStep(0f, 1f, t); v.transform.localPosition = Vector3.Lerp(p0, p1, s); v.transform.localRotation = Quaternion.Slerp(q0, q1, s); yield return null; }
            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Horn, truck.transform.position, 0.7f, 0.8f); Take(c, e); foreach (Pedestrian m in men) if (m != null) m.Stay(0f, at);
            float sp = 0f; for (float t = 0f; t < 9f; t += Time.deltaTime)
            {
                if (truck == null) yield break; sp = Mathf.Min(13f, sp + 3f * Time.deltaTime); Vector3 n = truck.transform.position + truck.transform.forward * (sp * Time.deltaTime); Vector3 g = Floor(n); n.y = Mathf.Lerp(n.y, g.y + 0.1f, 6f * Time.deltaTime);
                if (Physics.Raycast(truck.transform.position + Vector3.up * 1.4f, truck.transform.forward, truck.def.length * 0.5f + 3f, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)), QueryTriggerInteraction.Ignore)) break;
                truck.transform.position = n; yield return null;
            }
            if (truck != null) Destroy(truck.gameObject);
        }
        static void Off(Vehicle v, Vehicle truck, Pedestrian[] men) { if (v != null) v.hold = false; if (truck != null) { truck.hold = false; Destroy(truck.gameObject, 12f); } foreach (Pedestrian m in men) if (m != null) m.Stay(0f, m.transform.position); }
        static CharacterStyle Suit(int i) { CharacterStyle s = CharacterBuilder.RandomStyle(new System.Random(77 + i * 13), false, false); s.shirt = new Color(0.09f, 0.1f, 0.13f); s.pants = new Color(0.07f, 0.07f, 0.09f); return s; }
        static Vector3 Floor(Vector3 p)
        {
            RaycastHit h; if (Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out h, 9f, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)), QueryTriggerInteraction.Ignore)) p.y = h.point.y; return p;
        }
    }
}
