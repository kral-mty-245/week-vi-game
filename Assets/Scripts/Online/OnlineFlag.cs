using System;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>7.11: capture the flag. Role 0 is the blue team, role 1 the red one; two bases, two flags, and a flag may travel by car.</summary>
    public partial class OnlineFun
    {
        class Flag { public ulong by = NetSession.Everyone; public Vector3 at; public bool home = true; public Transform go; public float still; }
        readonly Flag[] flags = { new Flag(), new Flag() }; readonly int[] score = new int[2]; const int Goals = 3; static readonly string[] TeamName = { "MAVİ", "KIRMIZI" }; static readonly Color[] TeamColor = { new Color(0.2f, 0.5f, 1f), new Color(1f, 0.22f, 0.2f) };
        float flagTouch;
        bool Held(int k) { return flags[k].by != NetSession.Everyone; }

        void FlagSetup(Man me)
        {
            score[0] = score[1] = 0; flagTouch = 0f; for (int k = 0; k < 2; k++) { flags[k] = new Flag { at = drops[k] }; }
            Vector3 at; float yaw; Vector3 want = drops[me.role]; if (!StreetSpot.Find(want, 6f + me.order * 4f, 34f + me.order * 5f, true, out at, out yaw)) { at = want + Vector3.right * 4f; yaw = 0f; } Drive(me.order % 2 == 0 ? "suv" : "sport", at + Vector3.up * 0.35f, yaw); if (car != null) car.Repaint(TeamColor[me.role]); G.RaceLock = true;
        }
        void FlagMarks()
        {
            for (int k = 0; k < 2; k++)
            {
                marks.Add(Pillar(drops[k], TeamColor[k], 6f)); Transform t = new GameObject("Bayrak").transform; t.position = drops[k]; MeshFactory.Cylinder(t, "Direk", new Vector3(0f, 1.5f, 0f), 0.05f, 3f, MaterialLibrary.Metal, 8); MeshFactory.Box(t, "Kumas", new Vector3(0.62f, 2.45f, 0f), new Vector3(1.2f, 0.8f, 0.04f), MaterialLibrary.Neon(TeamColor[k], "takim" + k), false); Clean(t.gameObject); flags[k].go = t; marks.Add(t.gameObject);
            }
        }
        void Flagging(float t, Man me)
        {
            if (t < 0f) return; if (G.RaceLock && told.Add(ulong.MaxValue)) G.RaceLock = false; Vector3 pos = P.CurrentVehicle != null ? P.CurrentVehicle.transform.position : P.transform.position; float reach = P.CurrentVehicle != null ? 6.5f : 3.2f; int mine = me.role & 1, his = 1 - mine;
            for (int k = 0; k < 2; k++)
            {
                Flag f = flags[k]; if (Held(k)) { if (f.by == Me) f.at = pos; else { RemotePlayer r = N.Find(f.by); if (r != null) f.at = r.transform.position; else { Say0(k, 'd', f.at); } } }
                if (f.go != null) { f.go.position = f.at + Vector3.up * (Held(k) ? P.CurrentVehicle != null || f.by != Me ? 1.6f : 1.1f : 0f); f.go.rotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 2.2f + k) * 14f, 0f); }
                // a flag that lies around goes home by itself
                if (!Held(k) && !f.home) { f.still += Time.deltaTime; if (f.still > 45f && N.IsHost) Say0(k, 'r', drops[k]); } else f.still = 0f;
            }
            Flag own = flags[mine], other = flags[his]; bool carry = other.by == Me;
            if (!carry && !Held(his) && FlatD(other.at, pos) < reach) Say0(his, 't', pos);
            else if (carry && own.home && !Held(mine) && FlatD(drops[mine], pos) < 9f) Say0(his, 's', drops[his]);
            if (!Held(mine) && !own.home && FlatD(own.at, pos) < reach) Say0(mine, 'r', drops[mine]);
            // an enemy with our flag: stay close for a moment and it falls
            if (Held(mine) && own.by != Me) { Man m = Get(own.by); if (m != null && Near(m, P.CurrentVehicle != null ? 8f : 4.5f)) { flagTouch += Time.deltaTime; if (flagTouch > 1.4f) { flagTouch = 0f; RemotePlayer r = N.Find(own.by); Say0(mine, 'd', r != null ? r.transform.position : own.at); } } else flagTouch = 0f; } else flagTouch = 0f;
            Vector3 way = carry ? drops[mine] : Held(mine) ? own.at : other.at; if (FlatD(way, wayAt) > 25f || !Waypoint.HasTarget) { wayAt = way; Waypoint.Set(way); }
            line.text = carry ? own.home ? "Bayrak sende! Kendi üssüne götür." : "Bayrak sende, ama önce kendi bayrağın eve dönmeli!" : Held(mine) ? "Bayrağını kaçırıyorlar! Yanaş, düşür." : Held(his) ? "Takım arkadaşın bayrağı taşıyor, onu koru." : "Rakip bayrağı kap.";
            int a = 0, b = 0; foreach (Man m in men) if (!m.gone) { if (m.role == 0) a++; else b++; } bool end = score[0] >= Goals || score[1] >= Goals || t > limit || !Solo && (a == 0 || b == 0); if (!end) return;
            int win = a == 0 ? 1 : b == 0 ? 0 : score[0] == score[1] ? -1 : score[0] > score[1] ? 0 : 1; string res = score[0] + " - " + score[1]; if (win < 0) Finish("Berabere! " + res, false, 1000); else Finish(TeamName[win] + " TAKIM KAZANDI!  " + res, win == mine, win == mine ? 4000 : 700);
        }
        Vector3 wayAt;
        void Say0(int k, char what, Vector3 at) { Send("Y|" + k + "|" + what + "|" + V(at)); FlagGot(Me, k, what, at); }
        void FlagGot(ulong from, int k, char what, Vector3 at)
        {
            if (mode != Mode.Flag || k < 0 || k > 1 || endAt > 0f) return; Flag f = flags[k]; Man m = Get(from); if (m == null) return; string who = from == Me ? "Sen" : Name(from), s = null; Color c = m.role == 0 ? UITheme.Cyan : UITheme.Pink;
            if (what == 't') { if (Held(k) || (m.role & 1) == k) return; f.by = from; f.home = false; s = from == Me ? TeamName[k] + " bayrağı kaptın!" : who + " " + TeamName[k] + " bayrağı kaptı!"; }
            else if (what == 'd') { if (!Held(k)) return; f.by = NetSession.Everyone; f.at = Land(at); f.home = false; s = TeamName[k] + " bayrak yere düştü!"; }
            else if (what == 'r') { if (Held(k) || f.home) return; f.home = true; f.at = drops[k]; s = TeamName[k] + " bayrak üssüne döndü."; }
            else if (what == 's') { if (f.by != from) return; f.by = NetSession.Everyone; f.home = true; f.at = drops[k]; score[1 - k]++; s = TeamName[1 - k] + " SAYI!  " + score[0] + " - " + score[1]; }
            else return;
            Big(s, 2.4f); Note(s, c); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(what == 's' ? Sfx.Success : what == 'd' ? Sfx.Pump : Sfx.Pickup, 0.7f); Debug.Log("[Eglence] bayrak " + k + " " + what + " " + from + " skor " + score[0] + "-" + score[1]);
        }
        static Vector3 Land(Vector3 p) { RaycastHit h; if (Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out h, 60f, ~((1 << 2) | (1 << Pedestrian.VehicleLayer) | (1 << Pedestrian.PedestrianLayer)), QueryTriggerInteraction.Ignore)) p.y = h.point.y; return p; }
        string FlagTitle(Man me) { return "BAYRAK KAPMACA  ·  <color=#4C9BFF>" + score[0] + "</color> - <color=#FF5A50>" + score[1] + "</color>  ·  " + TeamName[me.role & 1]; }
        string FlagRow(Man m) { bool c = flags[0].by == m.id || flags[1].by == m.id; return (m.role == 0 ? "<color=#4C9BFF>mavi</color>" : "<color=#FF5A50>kırmızı</color>") + (c ? "  ⚑" : ""); }
    }
}
