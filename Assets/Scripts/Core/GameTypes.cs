using System;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    [Serializable]
    public class ShopInstance
    {
        public ShopKind kind;
        public string name;
        public string zone;
        public Vector3 entrance;
        public Vector3 center;
        public int seed;
        public bool landmark;
        [System.NonSerialized] public Color tint;   // brand colour of the real shops (Ortaköy)
        public GameObject building;
    }

    [Serializable]
    public class StockHolding
    {
        public string id;
        public int shares;
        public float averageCost;
    }

    [Serializable]
    public class PropertyState
    {
        public string id;
        public bool owned;
        public int upgrades;
    }

    [Serializable]
    public class CareerProgress
    {
        public string id;
        public int level = 1;
        public int xp;
        public int shifts;
        public int totalEarned;
    }

    [Serializable]
    public class MessageEntry
    {
        public string from;
        public string body;
        public string time;
        public bool read;
        public MessageEntry(string from, string body, string time, bool read = false)
        {
            this.from = from; this.body = body; this.time = time; this.read = read;
        }
    }

    [Serializable]
    public class GameSave
    {
        public string profileName = "Leo";
        public int map;   // 0 = Vice City, 1 = Ortaköy (a game stays in the city it was started in)
        public int slot = 1;
        public long savedAtTicks;
        public float money = 5000;
        public int xp;
        public int level = 1;
        public int health = 100;
        public int armor;
        public float playerX = 30f;
        public float playerY = 0.2f;
        public float playerZ = 9f;
        public float playerYaw;
        public int missionIndex;
        /// <summary>Id of the current mission (3.5.0+): survives missions being inserted into the story.</summary>
        public string missionId;
        public int objectiveIndex;
        public bool missionActive;
        public int wanted;
        public float timeOfDay = 17.5f;
        public float bankBalance;
        public float debt;
        public List<string> ownedWeapons = new List<string>();
        public List<string> weaponAmmoKeys = new List<string>();
        public List<int> weaponAmmoValues = new List<int>();
        public string equippedWeapon = "pistol";
        public List<string> properties = new List<string>();
        public List<StockHolding> stocks = new List<StockHolding>();
        public List<string> clothing = new List<string>();
        public List<CareerProgress> careers = new List<CareerProgress>();
        public List<MessageEntry> messages = new List<MessageEntry>();
        public int totalKills;
        public int totalMissions;
        public float totalDistance;
        public bool introSeen;
        public int hairStyle;
        public int hairColor;
        // 6.0: story mode
        public bool storyMode, storyDone;
        public List<string> storyIds = new List<string>();      // finished missions
        public string storyMission; public int storyStep;        // checkpoint inside a running mission
        public int activeChar;                                   // 0 Kaan, 1 NOMI
        // 7.7: everything that used to leak between the slots (SlotPrefs), and the player's own cars
        public bool progressOwn;
        public List<string> progressKeys = new List<string>(), progressValues = new List<string>();
        public List<OwnedCar> cars = new List<OwnedCar>();
        public float playTime;
    }

    public static class GameSettings
    {
        public const string KeyProfile = "vc_profile";
        public const string KeyMaster = "vc_master";
        public const string KeyMusic = "vc_music";
        public const string KeySfx = "vc_sfx";
        public const string KeySensitivity = "vc_sens";
        public const string KeyInvertY = "vc_invert";
        public const string KeyQuality = "vc_quality";
        public const string KeyFullscreen = "vc_fullscreen";
        public const string KeySubtitles = "vc_subs";
        public const string KeyFov = "vc_fov";

        public static string ProfileName
        {
            get { return PlayerPrefs.GetString(KeyProfile, ""); }
            set { PlayerPrefs.SetString(KeyProfile, value); PlayerPrefs.Save(); }
        }

        public static float MasterVolume { get { return PlayerPrefs.GetFloat(KeyMaster, 0.85f); } set { PlayerPrefs.SetFloat(KeyMaster, value); } }
        public static float MusicVolume { get { return PlayerPrefs.GetFloat(KeyMusic, 0.65f); } set { PlayerPrefs.SetFloat(KeyMusic, value); } }
        public static float SfxVolume { get { return PlayerPrefs.GetFloat(KeySfx, 0.9f); } set { PlayerPrefs.SetFloat(KeySfx, value); } }
        public static float Sensitivity { get { return PlayerPrefs.GetFloat(KeySensitivity, 1.6f); } set { PlayerPrefs.SetFloat(KeySensitivity, value); } }
        public static bool InvertY { get { return PlayerPrefs.GetInt(KeyInvertY, 0) == 1; } set { PlayerPrefs.SetInt(KeyInvertY, value ? 1 : 0); } }
        /// <summary>The player's choice: -1 = automatic (from the device), 0..3 = fixed tier. New key, so old saves start on auto.</summary>
        public const string KeyQualityChoice = "vc_quality_choice";
        public static int QualityChoice
        {
            get { return Mathf.Clamp(PlayerPrefs.GetInt(KeyQualityChoice, -1), -1, 3); }
            set { PlayerPrefs.SetInt(KeyQualityChoice, Mathf.Clamp(value, -1, 3)); }
        }

        /// <summary>The tier actually used (0 DÜŞÜK .. 3 ULTRA).</summary>
        public static int Quality
        {
            get { int c = QualityChoice; return c < 0 ? DeviceProfile.Detected : c; }
            set { QualityChoice = value; }
        }

        public static string QualityLabel
        {
            get { return QualityChoice < 0 ? "OTO (" + DeviceProfile.Names[Quality] + ")" : DeviceProfile.Names[Quality]; }
        }

        /// <summary>OTO → DÜŞÜK → ORTA → YÜKSEK → ULTRA → OTO.</summary>
        public static void CycleQuality()
        {
            int c = QualityChoice + 1;
            QualityChoice = c > 3 ? -1 : c;
            Apply();
        }
        public static bool Fullscreen { get { return PlayerPrefs.GetInt(KeyFullscreen, 1) == 1; } set { PlayerPrefs.SetInt(KeyFullscreen, value ? 1 : 0); } }
        public static bool Vibration { get { return PlayerPrefs.GetInt("vc_vibe", 1) == 1; } set { PlayerPrefs.SetInt("vc_vibe", value ? 1 : 0); } }
        public static float PadVibe { get { return PlayerPrefs.GetFloat("vc_padvibe", 1f); } set { PlayerPrefs.SetFloat("vc_padvibe", value); } }
        public static float PadLook { get { return PlayerPrefs.GetFloat("vc_padlook", 1f); } set { PlayerPrefs.SetFloat("vc_padlook", value); } }
        public static float PadCursor { get { return PlayerPrefs.GetFloat("vc_padcursor", 1f); } set { PlayerPrefs.SetFloat("vc_padcursor", value); } }
        public static bool PadInvertY { get { return PlayerPrefs.GetInt("vc_padinv", 0) == 1; } set { PlayerPrefs.SetInt("vc_padinv", value ? 1 : 0); } }
        public static bool PadLightBar { get { return PlayerPrefs.GetInt("vc_padlight", 1) == 1; } set { PlayerPrefs.SetInt("vc_padlight", value ? 1 : 0); } }
        /// <summary>4.15: the new curved city (true) or the classic 60 m grid (false). Takes effect when the world is built.</summary>
        public static bool NewCity { get { return PlayerPrefs.GetInt("vc_new_city", 1) == 1; } set { PlayerPrefs.SetInt("vc_new_city", value ? 1 : 0); PlayerPrefs.Save(); } }
        /// <summary>7.1: saving by itself (every 75 seconds, at checkpoints and after missions).</summary>
        public static bool AutoSave { get { return PlayerPrefs.GetInt("vc_autosave", 1) == 1; } set { PlayerPrefs.SetInt("vc_autosave", value ? 1 : 0); PlayerPrefs.Save(); } }
        public static bool Notifications { get { return PlayerPrefs.GetInt("vc_notify", 1) == 1; } set { PlayerPrefs.SetInt("vc_notify", value ? 1 : 0); } }
        public static bool Subtitles { get { return PlayerPrefs.GetInt(KeySubtitles, 1) == 1; } set { PlayerPrefs.SetInt(KeySubtitles, value ? 1 : 0); } }
        public static float FieldOfView { get { return PlayerPrefs.GetFloat(KeyFov, 62f); } set { PlayerPrefs.SetFloat(KeyFov, value); } }

        public static void Apply()
        {
            AudioListener.volume = MasterVolume;
            DeviceProfile.Apply(Quality);
            QualitySettings.anisotropicFiltering = GInput.Light ? AnisotropicFiltering.Enable : AnisotropicFiltering.ForceEnable;   // sharp road markings and facades at grazing angles
            if (GraphicsOptions.Has(GraphicsOptions.Aniso)) { int a = GraphicsOptions.Int(GraphicsOptions.Aniso); QualitySettings.anisotropicFiltering = a == 0 ? AnisotropicFiltering.Disable : a == 1 ? AnisotropicFiltering.Enable : AnisotropicFiltering.ForceEnable; }
            if (!GInput.Mobile && Screen.fullScreen != Fullscreen)
            {
                Screen.fullScreen = Fullscreen;
            }
            PlayerPrefs.Save();
        }
    }

    public static class SaveSystem
    {
        public const string FileName = "vicecity_save.json";

        /// <summary>6.0: several save slots. Slot 1 keeps the old file name, so older saves are still found.</summary>
        public static int Slot = 1;
        public const int MaxSlots = 40;
        static string PathOf(int slot) { return System.IO.Path.Combine(Application.persistentDataPath, slot <= 1 ? FileName : "vicecity_save_" + slot + ".json"); }
        public static string SavePath { get { return PathOf(Slot); } }
        public static bool Exists(int slot) { return System.IO.File.Exists(PathOf(slot)); }
        public static List<int> Slots()
        {
            List<int> l = new List<int>();
            for (int i = 1; i <= MaxSlots; i++) if (Exists(i)) l.Add(i);
            l.Sort((a, b) => System.IO.File.GetLastWriteTimeUtc(PathOf(b)).CompareTo(System.IO.File.GetLastWriteTimeUtc(PathOf(a))));   // newest first
            return l;
        }
        public static int Latest() { List<int> l = Slots(); return l.Count > 0 ? l[0] : 1; }
        /// <summary>An unused slot for a new game (when all are taken: the one with the least playing time, never a long game).</summary>
        public static int FreeSlot()
        {
            for (int i = 1; i <= MaxSlots; i++) if (!Exists(i)) return i;
            int best = 1; float least = float.MaxValue; foreach (int i in Slots()) { GameSave g = Peek(i); float t = g != null ? g.storyDone ? 1e8f : g.playTime : 0f; if (t <= least) { least = t; best = i; } } return best;
        }
        public static GameSave Peek(int slot) { int s = Slot; Slot = slot; GameSave g = Load(); Slot = s; return g; }
        public static void Delete(int slot) { int s = Slot; Slot = slot; Delete(); Slot = s; }

        public static bool HasSave
        {
            get { for (int i = 1; i <= MaxSlots; i++) if (Exists(i)) return true; return false; }
        }

        public static GameSave Load()
        {
            try
            {
                if (!Exists(Slot)) return null;
                string json = System.IO.File.ReadAllText(SavePath);
                GameSave s = JsonUtility.FromJson<GameSave>(json);
                if (s != null) return s;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Save] Load failed: " + e.Message);
            }
            // main save unreadable: fall back to the backup
            try
            {
                string bak = SavePath + ".bak";
                if (System.IO.File.Exists(bak)) return JsonUtility.FromJson<GameSave>(System.IO.File.ReadAllText(bak));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Save] Backup load failed: " + e.Message);
            }
            return null;
        }

        public static bool Save(GameSave data)
        {
            try
            {
                data.savedAtTicks = DateTime.UtcNow.Ticks;
                string json = JsonUtility.ToJson(data, true);
                // write to a temp file first so a crash mid-save can never corrupt the real save,
                // and keep the previous save as a backup
                string tmp = SavePath + ".tmp";
                System.IO.File.WriteAllText(tmp, json);
                if (System.IO.File.Exists(SavePath))
                {
                    System.IO.File.Copy(SavePath, SavePath + ".bak", true);
                    System.IO.File.Delete(SavePath);
                }
                System.IO.File.Move(tmp, SavePath);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Save] Write failed: " + e.Message);
                return false;
            }
        }

        public static void Delete()
        {
            try { if (Exists(Slot)) System.IO.File.Delete(SavePath); if (System.IO.File.Exists(SavePath + ".bak")) System.IO.File.Delete(SavePath + ".bak"); } catch { }
        }
    }
}
