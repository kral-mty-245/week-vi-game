using System.Collections;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 7.7: a driver who cannot get past the player. First the horn, then a shout from the window, and now and then somebody gets
    /// out to settle it. Afterwards the driver gets back in and drives on.
    /// </summary>
    public class RoadRage : MonoBehaviour
    {
        static readonly string[] Window = { "Çeksene şunu yoldan!", "Yolun ortası park yeri mi?", "Uyudun mu orada, yürü!", "Kardeşim ilerlesene, işimiz var!", "Ehliyeti bakkaldan mı aldın?", "Hadi be, bütün gün seni mi bekleyeceğiz!", "Kenara çek de konuş telefonunla!" };
        static readonly string[] Out = { "Gel bakalım buraya, sana yol nasıl kesilir göstereyim!", "Yeter artık, indiriyorum seni o arabadan!", "Sen kimsin de yolu kapatıyorsun?" };
        static float nextShout, nextFight; static int last = -1;

        /// <summary>The car stands behind the player and honked for the n-th time.</summary>
        public static void Honked(Vehicle v, Vehicle blocker, int n)
        {
            GameManager g = GameManager.I; if (g == null || g.Player == null || v == null || v.crew == null || !v.crew.HasDriver || v.crew.DriverDead || StoryMode.InMission || g.Wanted > 0) return;
            if (blocker == null || g.Player.CurrentVehicle != blocker && Vehicle.LastPlayerCar != blocker) return;
            if ((v.transform.position - g.Player.transform.position).sqrMagnitude > 26f * 26f || v.def.siren) return;
            if (n >= 3 && Time.time > nextFight && !g.OnlineMode && Random.value < 0.3f && v.def.cls != VehicleClass.Bike) { nextFight = Time.time + 150f; (v.GetComponent<RoadRage>() ?? v.gameObject.AddComponent<RoadRage>()).StartCoroutine("GetOut", v); return; }
            if (n < 2 || Time.time < nextShout) return; nextShout = Time.time + 9f; int i = Random.Range(0, Window.Length); if (i == last) i = (i + 1) % Window.Length; last = i;
            Subtitles.Say("Sürücü", Window[i], UITheme.Bad); Debug.Log("[Ofke] cam " + n);
        }

        IEnumerator GetOut(Vehicle v)
        {
            GameManager g = GameManager.I; Vector3 side = v.transform.TransformPoint(new Vector3(-v.def.width * 0.5f - 0.8f, 0.2f, 0.2f)); RaycastHit h;
            if (Physics.Raycast(side + Vector3.up * 2f, Vector3.down, out h, 6f, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)), QueryTriggerInteraction.Ignore)) side.y = h.point.y;
            int look = v.crew.StepOut(); if (look < 0) yield break; v.hold = true; if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.CarDoor, side, 0.9f);
            Pedestrian p = g.Npcs != null ? g.Npcs.SpawnStyled(side, CrewLook.Style(look)) : null; if (p == null) { v.crew.StepIn(look); v.hold = false; yield break; }
            Debug.Log("[Ofke] indi"); g.Notify("Sürücü arabasından indi!", UITheme.Amber); p.Attack(Out[Random.Range(0, Out.Length)]);
            float t = 0f; while (t < 26f && v != null && v.IsAlive && p != null && !p.IsDead && v.driver == null && g.Player != null && (g.Player.transform.position - v.transform.position).sqrMagnitude < 55f * 55f) { t += Time.deltaTime; yield return null; }
            if (v == null || !v.IsAlive || v.driver != null || p == null || p.IsDead) { if (v != null) v.hold = false; yield break; }   // the car was taken, or its owner lies in the road: it stays empty
            // back to the car
            p.Stay(12f, side); for (t = 0f; t < 9f && p != null && !p.IsDead && v != null && v.driver == null && (p.transform.position - side).sqrMagnitude > 2.2f * 2.2f; t += Time.deltaTime) yield return null;
            if (v == null) yield break; if (p != null && !p.IsDead && v.driver == null && v.crew != null) { p.Despawn(); if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.CarDoor, side, 0.8f); v.crew.StepIn(look); }
            v.hold = false;
        }
    }

    /// <summary>7.7: the street mix: every model we have in turn, in many paints, so the same white car does not come by all the time.</summary>
    public static class TrafficLook
    {
        static readonly string[] Street = { "sedan", "sedan", "suv", "suv", "coupe", "luxury", "pickup", "pickup", "minivan", "minivan", "sport", "taxi", "taxi", "truck", "motorcycle", "sportbike", "chopper", "sedan", "suv", "coupe", "ambulance", "minivan", "luxury", "super", "firetruck" };
        static readonly string[] Kerb = { "sedan", "suv", "coupe", "luxury", "taxi", "pickup", "minivan", "sport", "motorcycle", "sportbike", "chopper", "atv", "sedan", "super", "suv", "minivan" };
        static readonly Color32[] Paints =
        {
            new Color32(226, 228, 230, 255), new Color32(150, 155, 162, 255), new Color32(82, 87, 94, 255), new Color32(24, 25, 29, 255), new Color32(150, 24, 28, 255), new Color32(196, 60, 34, 255), new Color32(28, 58, 118, 255),
            new Color32(58, 112, 178, 255), new Color32(28, 78, 58, 255), new Color32(112, 132, 104, 255), new Color32(196, 178, 142, 255), new Color32(104, 70, 46, 255), new Color32(214, 160, 40, 255), new Color32(86, 36, 74, 255), new Color32(60, 130, 132, 255), new Color32(240, 236, 220, 255)
        };
        static readonly System.Random dice = new System.Random(); static string[] bag, bag2; static int at, at2;
        static string Next(string[] all, ref string[] b, ref int i)
        {
            if (b == null || i >= b.Length) { b = (string[])all.Clone(); i = 0; for (int k = b.Length - 1; k > 0; k--) { int j = dice.Next(k + 1); string t = b[k]; b[k] = b[j]; b[j] = t; } }
            return b[i++];
        }
        public static string Id(bool parked) { return parked ? Next(Kerb, ref bag2, ref at2) : Next(Street, ref bag, ref at); }
        static int last = -1;
        /// <summary>A paint of its own (services and taxis keep theirs).</summary>
        public static void Dress(Vehicle v)
        {
            if (v == null || v.def == null || v.def.siren || v.def.boat || v.def.id == "taxi" || v.def.id == "truck" && dice.Next(3) == 0 || v.def.cls == VehicleClass.Bike && dice.Next(2) == 0) return;
            int i = dice.Next(Paints.Length); if (i == last) i = (i + 5) % Paints.Length; last = i; v.Repaint(Paints[i]);
        }
    }
}
