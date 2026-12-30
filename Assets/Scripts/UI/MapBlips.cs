using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ViceCity
{
    public enum BlipKind { Police, PoliceOnFoot, Heli, Gang, Target, Friend, Thief, Other, Checkpoint, Ferry, Shop, Mine }

    public struct Blip
    {
        public Vector3 pos;
        public BlipKind kind;
        public ShopKind shop;
    }

    /// <summary>
    /// Live markers for the map and the minimap: police cars are blinking red/blue dots, helicopters blinking red/blue
    /// rectangles, gang members red dots, plus the current chase target.
    /// </summary>
    public static class MapBlips
    {
        private static readonly List<Blip> list = new List<Blip>(64);
        private static readonly List<Vector3> heliPos = new List<Vector3>(8);

        public static List<Blip> Gather(float shopsWithin = 0f)
        {
            list.Clear();
            GameManager g = GameManager.I;
            if (g == null) return list;
            if (shopsWithin > 0f && (NomiCity.On || OrtakoyMap.PlayerInside) && g.Player != null)
            {
                Vector3 me = MapPos(g.Player.transform.position, true);
                foreach (ShopInstance s in NomiCity.On ? NomiCity.MapPlaces : OrtakoyMap.I.MapPlaces) if (Mathf.Abs(s.entrance.x - me.x) < shopsWithin && Mathf.Abs(s.entrance.z - me.z) < shopsWithin) list.Add(new Blip { pos = s.entrance, kind = BlipKind.Shop, shop = s.kind });
            }
            if (g.Traffic != null)
            {
                for (int i = 0; i < g.Traffic.police.Count; i++)
                {
                    Vehicle v = g.Traffic.police[i];
                    if (v != null && v.IsAlive) list.Add(new Blip { pos = v.transform.position, kind = BlipKind.Police });
                }
            }
            if (g.Npcs != null)
            {
                for (int i = 0; i < g.Npcs.police.Count; i++)
                {
                    Pedestrian p = g.Npcs.police[i];
                    if (p != null && !p.IsDead) list.Add(new Blip { pos = p.transform.position, kind = BlipKind.PoliceOnFoot });
                }
                for (int i = 0; i < g.Npcs.hostiles.Count; i++)
                {
                    Pedestrian p = g.Npcs.hostiles[i];
                    if (p != null && !p.IsDead && p.isGang) list.Add(new Blip { pos = p.transform.position, kind = BlipKind.Gang });
                }
            }
            if (AirSupport.I != null)
            {
                heliPos.Clear();
                AirSupport.I.GetPositions(heliPos);
                for (int i = 0; i < heliPos.Count; i++) list.Add(new Blip { pos = heliPos[i], kind = BlipKind.Heli });
            }
            // online: the other players (big green dots)
            if (g.OnlineMode && NetSession.I != null && NetSession.I.Status == NetSession.State.InSession)
            {
                foreach (RemotePlayer rp in NetSession.I.Remotes)
                {
                    if (rp == null || !rp.HasState || rp.Watching) continue; Vector3 seen = rp.transform.position; if (OnlineFun.Hidden(rp.Id) && !OnlineFun.Ping(rp.Id, out seen)) continue;
                    list.Add(new Blip { pos = MapPos(seen), kind = BlipKind.Friend });
                }
            }
            // 6.0: the story goal (blinking target) and the side missions
            Vector3 sm;
            if (StoryMode.MarkerPos(out sm)) list.Add(new Blip { pos = MapPos(sm, true), kind = BlipKind.Target });
            if (StoryMode.On && !StoryMode.InMission) foreach (Vector3 q in StoryMode.SideSpots) list.Add(new Blip { pos = q, kind = BlipKind.Checkpoint });
            // the other playable character (Kaan / Elif) standing somewhere in the city
            Vector3 other;
            if (CharacterSwitch.OtherVisible(out other)) list.Add(new Blip { pos = other, kind = BlipKind.Other });
            Ferry dock = NomiCity.On ? null : OrtakoyMap.PlayerInside ? Ferry.InOrtakoy : Ferry.InLosAngeles;
            if (dock != null) list.Add(new Blip { pos = dock.transform.position, kind = BlipKind.Ferry });
            if (PoliceCheckpoint.Active(out other)) list.Add(new Blip { pos = other, kind = BlipKind.Checkpoint });
            // 4.10: the thief who failed to steal the player''s car
            Pedestrian thief = Pedestrian.MarkedThief;
            if (thief != null && !thief.IsDead) list.Add(new Blip { pos = thief.transform.position, kind = BlipKind.Thief });
            foreach (MyPlaces.Place mp in MyPlaces.Here()) list.Add(new Blip { pos = mp.pos, kind = BlipKind.Mine, shop = mp.car > 0 ? mp.car == 1 ? ShopKind.CarDealer : ShopKind.Mechanic : mp.by.Length > 0 ? ShopKind.Bank : ShopKind.Market });
            if (g.Missions != null)
            {
                Vehicle tv = g.Missions.TargetVehicle;
                if (tv != null) list.Add(new Blip { pos = tv.transform.position, kind = BlipKind.Target });
                List<Vehicle> chase = g.Missions.ChaseCars;
                for (int i = 0; i < chase.Count; i++)
                    if (chase[i] != null && chase[i].IsAlive) list.Add(new Blip { pos = chase[i].transform.position, kind = BlipKind.Gang });
            }
            return list;
        }

        /// <summary>
        /// Interiors (flats, shops) are built far from the city (x around 2400). On the maps, somebody inside one is drawn
        /// at its street door instead of out at sea: the local player at the door they came in through, other players
        /// inside the Sahil Apartmanı at its entrance.
        /// </summary>
        public static Vector3 MapPos(Vector3 p, bool local = false)
        {
            if (p.x < 1500f) return p;
            if (local && InteriorManager.I != null && InteriorManager.I.Inside) return InteriorManager.I.ReturnPosition;
            if (HomeManager.I != null && p.z > 2950f && p.z < 3450f && HomeManager.I.EntrancePos != Vector3.zero) return HomeManager.I.EntrancePos;
            if (InteriorManager.I != null && InteriorManager.I.Inside) return InteriorManager.I.ReturnPosition;
            return p;
        }

        public static Color Blink(float rate = 4f)
        {
            return Mathf.Repeat(Time.unscaledTime * rate, 2f) < 1f ? new Color(1f, 0.12f, 0.15f, 1f) : new Color(0.15f, 0.4f, 1f, 1f);
        }
    }

    /// <summary>A pool of little UI images that follow the blips. The caller turns a world position into a local position.</summary>
    public class BlipPool
    {
        private readonly RectTransform parent;
        private readonly List<Image> items = new List<Image>();
        private int used;

        public BlipPool(RectTransform parent) { this.parent = parent; }

        Image Get(int i)
        {
            while (items.Count <= i)
            {
                Image img = UIFactory.Img(parent, "Blip", UIFactory.Circle, Color.white);
                img.raycastTarget = false;
                img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                items.Add(img);
            }
            return items[i];
        }

        /// <summary>Colour-blind marks: every kind has a shape of its own, in colours that also differ in brightness.</summary>
        static void Shape(Image img, BlipKind k, float size)
        {
            string s; Color c; float z = 1.7f;
            switch (k)
            {
                case BlipKind.Police: s = "ucgen"; c = new Color(0.35f, 0.65f, 1f); break;
                case BlipKind.PoliceOnFoot: s = "ucgen"; c = new Color(0.35f, 0.65f, 1f); z = 1.2f; break;
                case BlipKind.Heli: s = "halka"; c = new Color(0.35f, 0.65f, 1f); z = 2f; break;
                case BlipKind.Gang: s = "arti"; c = new Color(0.95f, 0.45f, 0.1f); z = 1.5f; img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f); break;
                case BlipKind.Thief: s = "arti"; c = new Color(1f, 0.9f, 0.25f); z = 1.9f; break;
                case BlipKind.Target: s = "elmas"; c = new Color(1f, 0.9f, 0.25f); z = 2f; break;
                case BlipKind.Checkpoint: s = "kare"; c = new Color(1f, 0.9f, 0.25f); break;
                case BlipKind.Friend: s = "halka"; c = Color.white; z = 1.9f; break;
                case BlipKind.Other: s = "elmas"; c = Color.white; break;
                default: return;
            }
            if (k != BlipKind.Gang) img.rectTransform.localRotation = Quaternion.identity;
            img.sprite = Comfort.Shape(s); img.color = c; img.rectTransform.sizeDelta = new Vector2(size * z, size * z);
        }

        /// <param name="place">world position -> position inside the parent (pixels from its centre); return false to hide</param>
        public void Update(List<Blip> blips, Func<Vector3, Vector2?> place, float size)
        {
            used = 0;
            Color blink = MapBlips.Blink();
            for (int i = 0; i < blips.Count; i++)
            {
                Vector2? lp = place(blips[i].pos);
                if (!lp.HasValue) continue;
                Image img = Get(used++);
                img.gameObject.SetActive(true);
                RectTransform rt = img.rectTransform;
                rt.anchoredPosition = lp.Value; if (rt.localRotation != Quaternion.identity) rt.localRotation = Quaternion.identity;
                switch (blips[i].kind)
                {
                    case BlipKind.Police:
                        img.sprite = UIFactory.Circle; img.color = blink; rt.sizeDelta = new Vector2(size * 1.15f, size * 1.15f);
                        break;
                    case BlipKind.PoliceOnFoot:
                        img.sprite = UIFactory.Circle; img.color = blink; rt.sizeDelta = new Vector2(size * 0.7f, size * 0.7f);
                        break;
                    case BlipKind.Shop:
                        img.sprite = PixelIcons.Get(MapUI.KindIcon(blips[i].shop)); img.color = MapUI.KindColor(blips[i].shop); rt.sizeDelta = new Vector2(size * 1.5f, size * 1.5f);
                        break;
                    case BlipKind.Heli:
                        img.sprite = UIFactory.White; img.color = blink; rt.sizeDelta = new Vector2(size * 1.7f, size * 0.95f);
                        break;
                    case BlipKind.Ferry:
                        img.sprite = UIFactory.White; img.color = new Color(1f, 0.82f, 0.2f, 1f); rt.sizeDelta = new Vector2(size * 1.9f, size * 0.8f);
                        break;
                    case BlipKind.Friend:
                        img.sprite = UIFactory.Circle; img.color = new Color(0.3f, 1f, 0.45f, 1f); rt.sizeDelta = new Vector2(size * 1.5f, size * 1.5f);
                        break;
                    case BlipKind.Thief:
                    {
                        float pulse = 1.3f + 0.35f * Mathf.Sin(Time.unscaledTime * 7f);
                        img.sprite = UIFactory.Circle; img.color = Mathf.Repeat(Time.unscaledTime * 3f, 2f) < 1f ? new Color(1f, 0.55f, 0.05f, 1f) : new Color(1f, 0.9f, 0.2f, 1f);
                        rt.sizeDelta = new Vector2(size * pulse, size * pulse);
                        break;
                    }
                    case BlipKind.Other:
                        img.sprite = UIFactory.Circle; img.color = CharacterSwitch.ActiveIndex == 0 ? new Color(1f, 0.35f, 0.65f, 1f) : new Color(0.2f, 0.85f, 1f, 1f); rt.sizeDelta = new Vector2(size * 1.5f, size * 1.5f);
                        break;
                    case BlipKind.Checkpoint:
                        img.sprite = UIFactory.White; img.color = blink; rt.sizeDelta = new Vector2(size * 1.6f, size * 0.6f);
                        break;
                    case BlipKind.Gang:
                        img.sprite = UIFactory.Circle; img.color = new Color(1f, 0.1f, 0.1f, 1f); rt.sizeDelta = new Vector2(size, size);
                        break;
                    case BlipKind.Mine:
                        bool cr = blips[i].shop == ShopKind.CarDealer || blips[i].shop == ShopKind.Mechanic; img.sprite = PixelIcons.Get(cr ? "car" : "star"); img.color = cr ? blips[i].shop == ShopKind.CarDealer ? new Color(0.35f, 0.9f, 1f, 1f) : new Color(1f, 0.6f, 0.25f, 1f) : blips[i].shop == ShopKind.Bank ? new Color(0.45f, 1f, 0.6f, 1f) : new Color(1f, 0.85f, 0.25f, 1f); rt.sizeDelta = new Vector2(size * 1.8f, size * 1.55f);
                        break;
                    default:
                        img.sprite = UIFactory.Circle; img.color = new Color(1f, 0.3f, 0.75f, 1f); rt.sizeDelta = new Vector2(size * 1.4f, size * 1.4f);
                        break;
                }
                if (Comfort.ColorBlind) Shape(img, blips[i].kind, size);
            }
            for (int i = used; i < items.Count; i++) if (items[i].gameObject.activeSelf) items[i].gameObject.SetActive(false);
        }
    }
}
