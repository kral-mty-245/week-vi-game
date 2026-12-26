using System.Collections;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 7.7: an expensive car parked in the street is locked. The player breaks the window (the alarm goes off) or works on the
    /// lock for a few seconds (quiet, but it can go wrong).
    /// </summary>
    public class CarLock : MonoBehaviour
    {
        const int Expensive = 50000;
        static GameManager G { get { return GameManager.I; } }
        float alarm; float beep; Vehicle v;

        public static bool Locked(Vehicle v)
        {
            if (v == null || v.def == null || !v.parked || v.claimed || v.unlocked || v.driver != null || v.crew != null || v.missionTarget || v.def.siren || v.def.boat || v.air != null || v.isTank) return false;
            if (v.def.price < Expensive || !CarJack.HasDoor(v) || Garage.Of(v) != null) return false;
            return G != null && !G.OnlineMode && !StoryMode.On && !Cheats.Blocked;
        }

        static bool working;
        /// <summary>The player stands at the locked door and presses the key.</summary>
        public static void Try(PlayerController p, Vehicle v)
        {
            if (working || ReplyPrompt.Open) return;
            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.CarDoor, v.transform.position, 0.5f, 1.5f);
            ReplyPrompt.Offer(v, "Camı kır  (alarm çalar)", "Kilidi aç  (5 saniye)", "Vazgeç", i =>
            {
                if (v == null || p == null || i > 1) return;
                CarLock c = v.GetComponent<CarLock>(); if (c == null) c = v.gameObject.AddComponent<CarLock>(); c.v = v;
                if (i == 0) c.StartCoroutine(c.Smash(p)); else c.StartCoroutine(c.Pick(p));
            }, 7f);
        }

        Vector3 Window { get { return v.transform.TransformPoint(new Vector3(-v.def.width * 0.5f, v.def.height * 0.75f, 0.1f)); } }
        bool Near(PlayerController p) { return p != null && v != null && (p.transform.position - v.transform.position).sqrMagnitude < 6f * 6f && G.Phase == GamePhase.Playing && G.CanControl; }

        IEnumerator Smash(PlayerController p)
        {
            working = true; CubeAnimator a = p.Avatar != null ? p.Avatar.GetComponent<CubeAnimator>() : null; if (a != null) a.Play("punch_cross"); yield return new WaitForSeconds(0.32f); working = false;
            if (!Near(p)) yield break;
            bool gone = v.body != null ? v.body.HitGlass(Window, 21f, v.transform.right * 3f) : v.OldGlassShot(); if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.GlassBreak, Window, 1f);
            Debug.Log("[Kilit] cam " + gone); v.unlocked = true; Ring(20f); Witness(0.75f); p.BeginEnterVehicle(v);
        }

        IEnumerator Pick(PlayerController p)
        {
            working = true; CubeAnimator a = p.Avatar != null ? p.Avatar.GetComponent<CubeAnimator>() : null; Vector3 at = p.transform.position; int hp = G.Health; float t = 0f;
            while (t < 5f)
            {
                t += Time.deltaTime; if (!Near(p) || (p.transform.position - at).sqrMagnitude > 0.7f || G.Health < hp) { if (a != null) a.BaseOverride = null; working = false; if (G != null) G.Notify("Kilidi bıraktın.", UITheme.Muted); yield break; }
                if (a != null) a.BaseOverride = "lockpick"; if (G.Hud != null) G.Hud.SetPrompt("Kilit açılıyor  %" + Mathf.RoundToInt(t / 5f * 100f)); yield return null;
            }
            if (a != null) a.BaseOverride = null; working = false; bool ok = Random.value < 0.8f; Debug.Log("[Kilit] maymuncuk " + ok);
            v.unlocked = true; if (!ok) { G.Notify("Alarm çaldı!", UITheme.Bad); Ring(20f); Witness(0.6f); } else if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Click, v.transform.position, 1f);
            p.BeginEnterVehicle(v);
        }

        void Ring(float secs) { alarm = secs; beep = 0f; Pedestrian.AlertBystanders(v.transform.position, 24f, null, false); }
        /// <summary>Somebody who hears it calls the police, or a policeman stands near.</summary>
        void Witness(float chance)
        {
            bool cop = false; if (G.Npcs != null) foreach (Pedestrian c in G.Npcs.police) if (c != null && !c.IsDead && (c.transform.position - v.transform.position).sqrMagnitude < 60f * 60f) cop = true;
            if (cop || Random.value < chance) G.ReportCrime(1, "Araba alarmı çalıyor!");
        }

        void Update()
        {
            if (alarm <= 0f || v == null) return; alarm -= Time.deltaTime; if (!v.IsAlive) { alarm = 0f; return; }
            if ((beep -= Time.deltaTime) > 0f) return; beep = 0.62f; if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Horn, v.transform.position, 0.75f, 1.22f);
        }
    }
}
