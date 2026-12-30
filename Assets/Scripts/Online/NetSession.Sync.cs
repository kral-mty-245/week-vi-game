using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// Host-authoritative city: the host runs every civilian and every traffic / police car, around ALL players,
    /// and streams compact snapshots to each client (10 per second, only what is near that client). A client stops
    /// spawning its own crowd and traffic and shows mirrored copies (PedProxy / CarProxy) instead, so everyone sees
    /// the same people walking and the same cars driving. Shots and run-overs on a copy go to the host; getting
    /// into a mirrored car "claims" it (the host lets go of it and the client drives it for real).
    /// </summary>
    public partial class NetSession
    {
        const string MsgPeds = "vc.np", MsgCars = "vc.nc", MsgPedHit = "vc.ph", MsgClaim = "vc.cl";
        const float PedRange = 150f, CarRange = 230f, SyncRate = 10f;
        const int Chunk = 40;

        float syncTimer;
        uint syncTick;
        float lastSnapshotAt = -100f;
        readonly Dictionary<ushort, PedProxy> pedProxies = new Dictionary<ushort, PedProxy>();
        readonly Dictionary<ushort, CarProxy> carProxies = new Dictionary<ushort, CarProxy>();
        readonly Dictionary<ushort, uint> lastTickOf = new Dictionary<ushort, uint>();
        static ushort nextNetId = 1;

        public static ushort NewNetId() { ushort id = nextNetId++; if (nextNetId == 0) nextNetId = 1; return id; }

        /// <summary>True on a client while the host is streaming the city: no local crowd or traffic then.</summary>
        public static bool Mirroring { get { return I != null && I.Live && !I.nm.IsServer && Time.unscaledTime - I.lastSnapshotAt < 3f; } }

        /// <summary>True on the host while other players are connected (the city must live around them too).</summary>
        public static bool HostingOthers { get { return I != null && I.Live && I.nm.IsServer && I.remotes.Count > 0; } }

        static int focusIndex;

        /// <summary>Where the next crowd / traffic spawn should happen: the local player, or (when hosting) each player in turn.</summary>
        public static Vector3 SpawnFocus(Vector3 local)
        {
            if (!HostingOthers) return local;
            int n = I.remotes.Count + 1;
            focusIndex = (focusIndex + 1) % n;
            if (focusIndex == 0) return local;
            int k = 1;
            foreach (RemotePlayer rp in I.remotes.Values) { if (k == focusIndex) return rp != null ? rp.transform.position : local; k++; }
            return local;
        }

        /// <summary>Distance from a point to the closest player (only the local player unless hosting others).</summary>
        public static float NearestPlayerDist(Vector3 p, Vector3 local)
        {
            float d = Vector3.Distance(p, local);
            if (!HostingOthers) return d;
            foreach (RemotePlayer rp in I.remotes.Values) if (rp != null) d = Mathf.Min(d, Vector3.Distance(p, rp.transform.position));
            return d;
        }

        public static int CityPlayers { get { return HostingOthers ? I.remotes.Count + 1 : 1; } }

        void RegisterSync(CustomMessagingManager cm)
        {
            cm.RegisterNamedMessageHandler(MsgPeds, OnPeds);
            cm.RegisterNamedMessageHandler(MsgCars, OnCars);
            cm.RegisterNamedMessageHandler(MsgPedHit, OnPedHit);
            cm.RegisterNamedMessageHandler(MsgClaim, OnClaim);
        }

        static readonly string[] SyncMsgs = { MsgPeds, MsgCars, MsgPedHit, MsgClaim };

        void ClearProxies()
        {
            foreach (PedProxy p in pedProxies.Values) if (p != null) Destroy(p.gameObject);
            foreach (CarProxy c in carProxies.Values) if (c != null && c.IsProxy) Destroy(c.gameObject);
            pedProxies.Clear(); carProxies.Clear(); lastTickOf.Clear();
            lastSnapshotAt = -100f;
        }

        // ------------------------------------------------------------------ host: send

        void TickSync()
        {
            if (!nm.IsServer || remotes.Count == 0) return;
            syncTimer -= Time.unscaledDeltaTime;
            if (syncTimer > 0f) return;
            syncTimer = 1f / SyncRate;
            syncTick++;
            GameManager g = GameManager.I;
            if (g == null || g.Npcs == null || g.Phase == GamePhase.Boot) return;
            foreach (KeyValuePair<ulong, RemotePlayer> kv in remotes)
            {
                if (kv.Value == null) continue;
                Vector3 at = kv.Value.transform.position;
                SendPedsTo(kv.Key, at, g.Npcs.pedestrians);
                if (TrafficSystem.I != null) SendCarsTo(kv.Key, at);
            }
        }

        /// <summary>NOMI City lies 9 km away, more than the short numbers of a snapshot can hold: places are told from its middle.</summary>
        static float MapZ { get { return NomiCity.On ? NomiCity.Offset.z : 0f; } }
        static short Q(float v, float scale) { return (short)Mathf.Clamp(Mathf.RoundToInt(v * scale), short.MinValue, short.MaxValue); }

        readonly List<Pedestrian> pedBuf = new List<Pedestrian>();
        readonly List<Vehicle> carBuf = new List<Vehicle>();

        void SendPedsTo(ulong to, Vector3 at, List<Pedestrian> peds)
        {
            pedBuf.Clear();
            float r2 = PedRange * PedRange;
            for (int i = 0; i < peds.Count; i++)
            {
                Pedestrian p = peds[i];
                if (p == null || p.netId == 0 || p.hostile || p.isPolice) continue;
                if ((p.transform.position - at).sqrMagnitude > r2) continue;
                pedBuf.Add(p);
            }
            for (int start = 0; start < pedBuf.Count; start += Chunk)
            {
                int n = Mathf.Min(Chunk, pedBuf.Count - start);
                using (var w = new FastBufferWriter(16 + n * 16, Allocator.Temp))
                {
                    w.WriteValueSafe(syncTick); w.WriteValueSafe((byte)n);
                    for (int k = 0; k < n; k++)
                    {
                        Pedestrian p = pedBuf[start + k];
                        Vector3 pos = p.Ragdolled && p.rig != null && p.rig.hips != null ? p.rig.hips.position - Vector3.up * 0.9f : p.transform.position;
                        byte flags = 0;
                        if (p.IsDead) flags |= 1;
                        if (p.Ragdolled) flags |= 2;
                        float sp = p.NetSpeed;
                        w.WriteValueSafe(p.netId); w.WriteValueSafe(p.styleSeed);
                        w.WriteValueSafe(Q(pos.x, 20f)); w.WriteValueSafe(Q(pos.y, 100f)); w.WriteValueSafe(Q(pos.z - MapZ, 20f));
                        w.WriteValueSafe((byte)Mathf.RoundToInt(Mathf.Repeat(p.transform.eulerAngles.y, 360f) / 360f * 255f));
                        w.WriteValueSafe((byte)Mathf.Clamp(Mathf.RoundToInt(sp * 20f), 0, 255));
                        w.WriteValueSafe(flags);
                    }
                    nm.CustomMessagingManager.SendNamedMessage(MsgPeds, to, w, NetworkDelivery.Unreliable);
                }
            }
        }

        void SendCarsTo(ulong to, Vector3 at)
        {
            carBuf.Clear();
            float r2 = CarRange * CarRange;
            TrafficSystem ts = TrafficSystem.I;
            for (int l = 0; l < 2; l++)
            {
                List<Vehicle> list = l == 0 ? ts.traffic : ts.police;
                for (int i = 0; i < list.Count; i++)
                {
                    Vehicle v = list[i];
                    if (v == null || v.netId == 0 || v.driver != null) continue;
                    if ((v.transform.position - at).sqrMagnitude > r2) continue;
                    carBuf.Add(v);
                }
            }
            for (int start = 0; start < carBuf.Count; start += Chunk)
            {
                int n = Mathf.Min(Chunk, carBuf.Count - start);
                using (var w = new FastBufferWriter(16 + n * 16, Allocator.Temp))
                {
                    w.WriteValueSafe(syncTick); w.WriteValueSafe((byte)n);
                    for (int k = 0; k < n; k++)
                    {
                        Vehicle v = carBuf[start + k];
                        Vector3 pos = v.transform.position;
                        int di = GameData.Vehicles.IndexOf(v.def);
                        float fwd = v.rb != null ? Vector3.Dot(v.rb.linearVelocity, v.transform.forward) : 0f;
                        byte flags = 0;
                        if (!v.IsAlive) flags |= 1;
                        if (ts.police.Contains(v) || (v.def != null && v.def.siren)) flags |= 2;
                        Vector3 e = v.transform.eulerAngles;
                        w.WriteValueSafe(v.netId); w.WriteValueSafe((byte)Mathf.Clamp(di, 0, 255));
                        w.WriteValueSafe(Q(pos.x, 20f)); w.WriteValueSafe(Q(pos.y, 100f)); w.WriteValueSafe(Q(pos.z - MapZ, 20f));
                        w.WriteValueSafe((ushort)Mathf.RoundToInt(Mathf.Repeat(e.y, 360f) / 360f * 65535f));
                        w.WriteValueSafe((sbyte)Mathf.Clamp(Mathf.RoundToInt(Mathf.DeltaAngle(0f, e.x)), -127, 127));
                        w.WriteValueSafe((sbyte)Mathf.Clamp(Mathf.RoundToInt(Mathf.DeltaAngle(0f, e.z)), -127, 127));
                        w.WriteValueSafe(Q(fwd, 10f));
                        w.WriteValueSafe(flags);
                    }
                    nm.CustomMessagingManager.SendNamedMessage(MsgCars, to, w, NetworkDelivery.Unreliable);
                }
            }
        }

        // ------------------------------------------------------------------ client: receive

        bool Fresh(ushort key, uint tick)
        {
            uint last;
            if (lastTickOf.TryGetValue(key, out last) && tick < last) return false;
            lastTickOf[key] = tick;
            return true;
        }

        void OnPeds(ulong sender, FastBufferReader r)
        {
            if (nm.IsServer || sender != NetworkManager.ServerClientId) return;
            r.ReadValueSafe(out uint tick); r.ReadValueSafe(out byte n);
            if (GameManager.I == null || GameManager.I.Phase == GamePhase.Boot) return;
            lastSnapshotAt = Time.unscaledTime;
            for (int k = 0; k < n; k++)
            {
                r.ReadValueSafe(out ushort id); r.ReadValueSafe(out int seed);
                r.ReadValueSafe(out short x); r.ReadValueSafe(out short y); r.ReadValueSafe(out short z);
                r.ReadValueSafe(out byte yaw); r.ReadValueSafe(out byte sp); r.ReadValueSafe(out byte flags);
                if (!Fresh(id, tick)) continue;
                PedProxy p;
                if (!pedProxies.TryGetValue(id, out p) || p == null)
                {
                    p = PedProxy.Create(id, seed, new Vector3(x / 20f, y / 100f, z / 20f + MapZ));
                    pedProxies[id] = p;
                }
                p.Push(new Vector3(x / 20f, y / 100f, z / 20f + MapZ), yaw / 255f * 360f, sp / 20f, flags);
            }
        }

        void OnCars(ulong sender, FastBufferReader r)
        {
            if (nm.IsServer || sender != NetworkManager.ServerClientId) return;
            r.ReadValueSafe(out uint tick); r.ReadValueSafe(out byte n);
            if (GameManager.I == null || GameManager.I.Phase == GamePhase.Boot) return;
            lastSnapshotAt = Time.unscaledTime;
            for (int k = 0; k < n; k++)
            {
                r.ReadValueSafe(out ushort id); r.ReadValueSafe(out byte di);
                r.ReadValueSafe(out short x); r.ReadValueSafe(out short y); r.ReadValueSafe(out short z);
                r.ReadValueSafe(out ushort yaw); r.ReadValueSafe(out sbyte pitch); r.ReadValueSafe(out sbyte roll);
                r.ReadValueSafe(out short fwd); r.ReadValueSafe(out byte flags);
                ushort key = (ushort)(id ^ 0x8000);   // cars and people share the freshness table
                if (!Fresh(key, tick)) continue;
                Vector3 pos = new Vector3(x / 20f, y / 100f, z / 20f + MapZ);
                Quaternion rot = Quaternion.Euler(pitch, yaw / 65535f * 360f, roll);
                CarProxy c;
                if (!carProxies.TryGetValue(id, out c) || c == null)
                {
                    if (di >= GameData.Vehicles.Count) continue;
                    c = CarProxy.Create(id, GameData.Vehicles[di].id, pos, rot);
                    if (c == null) continue;
                    carProxies[id] = c;
                }
                if (c.IsProxy) c.Push(pos, rot, fwd / 10f, flags);
            }
        }

        public void ForgetPedProxy(ushort id) { pedProxies.Remove(id); }
        public void ForgetCarProxy(ushort id) { carProxies.Remove(id); }

        // ------------------------------------------------------------------ client → host: hits and claims

        /// <summary>The local player shot / ran over a mirrored person: the host applies it to the real one.</summary>
        public void SendPedHit(ushort id, float amount, Vector3 dir, bool byCar)
        {
            if (!Live || nm.IsServer) return;
            using (var w = new FastBufferWriter(32, Allocator.Temp))
            {
                w.WriteValueSafe(id); w.WriteValueSafe(amount); w.WriteValueSafe(dir); w.WriteValueSafe(byCar);
                nm.CustomMessagingManager.SendNamedMessage(MsgPedHit, NetworkManager.ServerClientId, w, NetworkDelivery.Reliable);
            }
        }

        void OnPedHit(ulong sender, FastBufferReader r)
        {
            if (!nm.IsServer) return;
            r.ReadValueSafe(out ushort id); r.ReadValueSafe(out float amount); r.ReadValueSafe(out Vector3 dir); r.ReadValueSafe(out bool byCar);
            GameManager g = GameManager.I;
            if (g == null || g.Npcs == null) return;
            foreach (Pedestrian p in g.Npcs.pedestrians)
            {
                if (p == null || p.netId != id || p.IsDead) continue;
                p.remoteHit = true;
                amount = Mathf.Clamp(amount, 0f, 400f);
                if (byCar)
                {
                    p.killedByTraffic = false;
                    p.Knockdown(Vector3.ClampMagnitude(dir, 18f) + Vector3.up * 2.5f, Vector3.Cross(Vector3.up, dir.normalized) * 6f);
                }
                p.TakeDamage(amount, p.transform.position + Vector3.up, -dir.normalized, false, remotes.ContainsKey(sender) ? remotes[sender].gameObject : null);
                break;
            }
        }

        /// <summary>The local player got into a mirrored car: the host stops driving it and lets this device own it.</summary>
        public void SendClaim(ushort id)
        {
            if (!Live || nm.IsServer) return;
            carProxies.Remove(id);
            using (var w = new FastBufferWriter(8, Allocator.Temp))
            {
                w.WriteValueSafe(id);
                nm.CustomMessagingManager.SendNamedMessage(MsgClaim, NetworkManager.ServerClientId, w, NetworkDelivery.Reliable);
            }
        }

        void OnClaim(ulong sender, FastBufferReader r)
        {
            if (!nm.IsServer) return;
            r.ReadValueSafe(out ushort id);
            TrafficSystem ts = TrafficSystem.I;
            if (ts == null) return;
            for (int l = 0; l < 2; l++)
            {
                List<Vehicle> list = l == 0 ? ts.traffic : ts.police;
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    Vehicle v = list[i];
                    if (v == null || v.netId != id || v.driver != null) continue;
                    list.RemoveAt(i);
                    Destroy(v.gameObject);   // the client's car shows up here through its player state instead
                    return;
                }
            }
        }
    }
}
