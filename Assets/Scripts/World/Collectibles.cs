using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// Hidden neon packages scattered around Vice City. Each one pays cash + XP and
    /// the last one triggers a completion bonus.
    /// </summary>
    public class CollectibleSystem : MonoBehaviour
    {
        public static CollectibleSystem I;

        public int Total;
        public int Collected;
        public float Reward = 500f;
        public int XpReward = 60;

        private class Package
        {
            public GameObject go;
            public Transform spin;
            public Vector3 pos; public int id;
        }

        int seen = -1; string found = "";   // 7.7: ",3,17," the numbers this save already has
        void Recall()
        {
            seen = SlotPrefs.Version; found = SlotPrefs.GetString("paket", ","); Collected = 0;
            foreach (Package p in packages) { bool has = found.Contains("," + p.id + ","); if (has) Collected++; if (p.go != null) p.go.SetActive(!has); }
        }

        private readonly List<Package> packages = new List<Package>();
        private readonly System.Random rng = new System.Random(90210);

        void Awake() { I = this; }

        public void SpawnAll(CityGenerator city, int count)
        {
            Clear();
            if (city == null) return;
            Material neonA = MaterialLibrary.Neon(new Color(1f, 0.35f, 0.8f));
            Material neonB = MaterialLibrary.Neon(new Color(0.2f, 1f, 0.75f));

            for (int i = 0; i < count; i++)
            {
                Vector3 pos;
                if (city.ParkingSpots.Count > 0)
                {
                    int pick = rng.Next(city.ParkingSpots.Count);
                    pos = city.ParkingSpots[pick];
                    pos += new Vector3((float)rng.NextDouble() * 8f - 4f, 0f, (float)rng.NextDouble() * 8f - 4f);
                }
                else
                {
                    pos = new Vector3((float)rng.NextDouble() * 900f - 450f, 0.2f, (float)rng.NextDouble() * 900f - 450f);
                }
                RaycastHit hit;
                if (Physics.Raycast(pos + Vector3.up * 6f, Vector3.down, out hit, 12f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                    pos.y = hit.point.y + 1.1f;
                else pos.y = 1.1f;

                GameObject go = new GameObject("HiddenPackage");
                go.transform.SetParent(transform, false);
                go.transform.position = pos;

                GameObject box = MeshFactory.Box(go.transform, "Case", Vector3.zero, new Vector3(0.62f, 0.62f, 0.62f), i % 2 == 0 ? neonA : neonB);
                box.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
                MeshFactory.Box(go.transform, "Band", Vector3.zero, new Vector3(0.66f, 0.18f, 0.66f), MaterialLibrary.Metal);

                // (the big glowing sphere around it read as a floating ball: removed)
                packages.Add(new Package { go = go, spin = go.transform, pos = pos, id = i });
            }
            Total = packages.Count;
            Recall();
            Debug.Log("[Collectibles] " + Total + " paket yerleştirildi.");
        }

        public void Clear()
        {
            for (int i = 0; i < packages.Count; i++) if (packages[i].go != null) Destroy(packages[i].go);
            packages.Clear();
            Total = 0;
            Collected = 0;
        }

        void Update()
        {
            GameManager g = GameManager.I;
            if (g == null || g.Player == null || g.Phase != GamePhase.Playing) return;
            Vector3 p = g.Player.transform.position;
            float dt = Time.deltaTime; if (seen != SlotPrefs.Version) Recall(); if (g.OnlineMode) return;

            for (int i = packages.Count - 1; i >= 0; i--)
            {
                Package pk = packages[i];
                if (pk.go == null) { packages.RemoveAt(i); continue; }
                if (!pk.go.activeSelf) continue;
                pk.spin.Rotate(0f, 90f * dt, 0f, Space.World);
                float bob = Mathf.Sin(Time.time * 2.2f + pk.pos.x) * 0.14f;
                pk.go.transform.position = new Vector3(pk.pos.x, pk.pos.y + bob, pk.pos.z);

                if (Vector3.Distance(p, pk.go.transform.position) < 2.2f)
                {
                    Collect(pk, i);
                }
            }
        }

        void Collect(Package pk, int index)
        {
            GameManager g = GameManager.I;
            if (pk.go != null) pk.go.SetActive(false);
            Collected++; found += pk.id + ","; SlotPrefs.SetString("paket", found);
            if (g != null)
            {
                g.AddMoney(Reward);
                g.AddXp(XpReward);
                g.Notify("Gizli paket  " + Collected + " / " + Total + "   +" + UIFactory.Money(Reward), UITheme.Pink);
                VFX.Impact(pk.pos, Vector3.up, new Color(1f, 0.4f, 0.85f));
            }
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Pickup, 0.8f, 1.15f);

            if (Collected >= Total && Total > 0 && g != null)
            {
                g.AddMoney(25000f, true);
                g.AddXp(1500);
                g.Notify("TÜM PAKETLER TOPLANDI!  +" + UIFactory.Money(25000f), UITheme.Good);
                if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Success, 1f);
            }
        }
    }
}
