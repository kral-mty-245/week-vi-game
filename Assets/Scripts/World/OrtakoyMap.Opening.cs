using System.Collections;
using UnityEngine;

namespace ViceCity
{
    /// <summary>5.0: a new game in Ortaköy opens on a random street: sitting on a bench with the phone, putting it away, getting up.</summary>
    public partial class OrtakoyMap
    {
        /// <summary>A free piece of pavement for a bench; n points away from the street.</summary>
        bool BenchSpot(System.Random r, out Vector3 pos, out float yaw)
        {
            for (int t = 0; t < 1500; t++)
            {
                Seg s = segs[r.Next(segs.Count)];
                if (s.r.kind < 1 || s.r.kind > 3 || s.r.bridge || s.r.name == "" || (s.b - s.a).magnitude < 8f) continue;
                Vector2 d = (s.b - s.a).normalized, n = new Vector2(d.y, -d.x) * (r.Next(2) == 0 ? 1f : -1f);
                Vector2 p = Vector2.Lerp(s.a, s.b, 0.25f + 0.5f * (float)r.NextDouble()) + n * (s.r.w * 0.5f + 1.05f);
                if ((p - SpawnXZ).magnitude > 420f || OnRoad(p, s.r, 1.6f) || Mathf.Abs(Land(p.x + d.x, p.y + d.y) - Land(p.x - d.x, p.y - d.y)) > 0.12f) continue;
                if (spots.Exists(q => (q.p - p).magnitude < q.w * 0.5f + 2.5f) || lamps.Exists(l => (new Vector2(l.x, l.z) - p).sqrMagnitude < 6f)) continue;
                yaw = Mathf.Atan2(n.x, n.y) * Mathf.Rad2Deg;
                Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
                RaycastHit hit;
                if (!Physics.Raycast(Ground(p.x, p.y, 2f), Vector3.down, out hit, 4f, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
                pos = hit.point;
                // the seat, and the open side where the camera stands
                if (Physics.CheckBox(pos + Vector3.up * 1.1f, new Vector3(1.2f, 0.6f, 0.45f), rot, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
                if (Physics.CheckBox(pos + rot * new Vector3(0.6f, 1.5f, -1.9f), new Vector3(1.7f, 0.7f, 1.4f), rot, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
                return true;
            }
            pos = SpawnPoint; yaw = 0f;
            return false;
        }

        public static void PlayOpening() { I.StartCoroutine(I.Opening()); }

        IEnumerator Opening()
        {
            GameManager g = GameManager.I; PlayerController pl = g.Player; CameraRig cam = CameraRig.Instance;
            Vector3 pos; float yaw;
            bool found = BenchSpot(new System.Random(), out pos, out yaw);
            Debug.Log("[Ortakoy] opening bench=" + found + " at " + (pos - Offset));
            GameObject bench = MeshFactory.Bench(null, pos, yaw);
            bench.transform.SetParent(root, true);
            if (StreetSpots.All.Count > 0) StreetSpots.All.RemoveAt(StreetSpots.All.Count - 1);   // our seat: nobody else sits down here
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 seat = pos + rot * new Vector3(-0.35f, 0.04f, 0.04f), stand = pos + rot * new Vector3(-0.35f, 0.05f, -0.85f), face = rot * Vector3.back;
            CubeAnimator cube = pl.Avatar.GetComponentInChildren<CubeAnimator>();
            IntroSkip ui = IntroSkip.Show(1f);
            Transform ct = Camera.main.transform;
            g.InCutscene = true;
            pl.SetScripted(true);
            if (cam != null) cam.SetCinematic(true);
            if (g.Hud != null) g.Hud.SetPrompt("");
            pl.Combat.SetVisible(false);
            pl.Avatar.anim.SetSeated(true); pl.Avatar.anim.SetMove(0f, true);
            if (cube != null) cube.BaseOverride = "sit_phone";
            GameObject phone = pl.Avatar.handR != null ? MeshFactory.Box(pl.Avatar.handR, "IntroPhone", new Vector3(0f, -0.12f, 0.06f), new Vector3(0.075f, 0.15f, 0.014f), MaterialLibrary.DarkGlass) : null;
            // wait under black until the loading screen is gone
            float t = 0f; int stage = 0;
            const float Away = 5.8f, Up = 7.5f, End = 8.8f;
            while (t < End && !ui.Pressed)
            {
                t += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                ui.Black = 1f - (t - 0.9f) / 1f;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Up, End - 0.3f, t));
                pl.transform.position = Vector3.Lerp(seat, stand, k);
                pl.transform.rotation = Quaternion.LookRotation(face);
                float q = Mathf.Clamp01(t / Up);
                ct.position = pos + rot * Vector3.Lerp(new Vector3(1.5f, 1.35f, -1.7f), new Vector3(0.9f, 1.65f, -3f), Mathf.SmoothStep(0f, 1f, q));
                ct.LookAt(pl.transform.position + Vector3.up * Mathf.Lerp(0.95f, 1.2f, k));
                if (stage == 0 && t > Away)
                {
                    stage = 1;   // lowers the phone and looks up at the street
                    if (cube != null) { cube.BaseOverride = "sit_relax"; cube.LookAt(pos + face * 8f + Vector3.up * 1.6f, 2f); }
                    if (phone != null) Destroy(phone, 0.35f);
                    if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Click, 0.5f);
                }
                if (stage == 1 && t > Up)
                {
                    stage = 2;
                    pl.Avatar.anim.SetSeated(false);
                    if (cube != null) { cube.BaseOverride = null; cube.Play("stand_up", 1f); }
                }
                yield return null;
            }
            // same ending whether it was watched or skipped
            if (phone != null) Destroy(phone);
            pl.Avatar.anim.SetSeated(false);
            if (cube != null) { cube.BaseOverride = null; cube.StopLook(); }
            pl.Combat.SetVisible(true);
            pl.SetScripted(false);
            pl.Teleport(stand + Vector3.up * 0.08f, yaw + 180f);
            g.LastSafePosition = stand;
            if (cam != null) { cam.SetCinematic(false); cam.SetTarget(pl.transform, false); cam.Yaw = yaw + 180f; cam.SnapBehind(); }
            ui.Close();
            g.InCutscene = false;
            g.Notify("Ortaköy  ·  Mecidiye Mahallesi", UITheme.Amber);
            Debug.Log("[Ortakoy] opening done " + (pl.transform.position - Offset) + " t=" + t.ToString("0.0"));
        }
    }
}
