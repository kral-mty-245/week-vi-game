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
        /// <summary>7.11: which day of the game it is (0 = a save from before: worked out from the playing time).</summary>
        public int day;
        public int Day { get { return day > 0 ? day : 1 + Mathf.FloorToInt(playTime / 900f); } }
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
        /// <summary>7.11: speech, the radio in the car, and the mouse while aiming (a part of the normal speed) have their own settings.</summary>
        public static float VoiceVolume { get { return PlayerPrefs.GetFloat("vc_voice", 1f); } set { PlayerPrefs.SetFloat("vc_voice", value); } }
        public static float RadioVolume { get { return PlayerPrefs.GetFloat("vc_radio", 1f); } set { PlayerPrefs.SetFloat("vc_radio", value); } }
        public static float AimSpeed { get { return PlayerPrefs.GetFloat("vc_aimsens", 0.8f); } set { PlayerPrefs.SetFloat("vc_aimsens", value); } }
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

        /// <summary>7.11: sound, controls, picture and game settings as on the first day. Saves, name and friends stay.</summary>
        public static void ResetAll()
        {
            foreach (string k in new[] { KeyMaster, KeyMusic, KeySfx, "vc_voice", "vc_radio", "vc_aimsens", KeySensitivity, KeyInvertY, KeyQuality, KeyQualityChoice, KeyFullscreen, KeySubtitles, KeyFov, "vc_vibe", "vc_padvibe", "vc_padlook", "vc_padcursor", "vc_padinv", "vc_padlight", "vc_new_city", "vc_autosave", "vc_notify" }) PlayerPrefs.DeleteKey(k);
            GraphicsOptions.ResetAll(); Apply(); if (AudioManager.I != null) AudioManager.I.SetVolumes();
        }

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

    /// <summary>7.11: two games are kept, the story and the sandbox. The numbered files of older versions stay where they are and can be taken over from the save screen.</summary>
    public static class SaveSystem
    {
        public const string FileName = "vicecity_save.json";
        public const int StorySlot = 101, SandboxSlot = 102;
        /// <summary>The last old number; the tests use it.</summary>
        public const int MaxSlots = 40;

        static int slot = SandboxSlot;
        public static int Slot { get { return slot; } set { slot = value; } }
        static int qa = -1;
        /// <summary>Any test flag on the command line: the tests write to files of their own and never touch the player's games.</summary>
        public static bool Qa { get { if (qa < 0) { qa = 0; foreach (string a in Environment.GetCommandLineArgs()) if (a.StartsWith("-vc")) qa = 1; } return qa == 1; } }
        static string PathOf(int s) { return System.IO.Path.Combine(Application.persistentDataPath, (Qa ? "qa_" : "") + (s == StorySlot ? "weekvii_hikaye.json" : s == SandboxSlot ? "weekvii_sandbox.json" : s <= 1 ? FileName : "vicecity_save_" + s + ".json")); }
        public static string SavePath { get { return PathOf(Slot); } }
        /// <summary>A save whose main file was lost while it was being written still counts: its copy is read.</summary>
        public static bool Exists(int s) { string p = PathOf(s); return System.IO.File.Exists(p) || System.IO.File.Exists(p + ".bak"); }
        static DateTime TimeOf(int s) { string p = PathOf(s); return System.IO.File.GetLastWriteTimeUtc(System.IO.File.Exists(p) ? p : p + ".bak"); }

        /// <summary>The saves of older versions, the newest first.</summary>
        public static List<int> OldSlots()
        {
            List<int> l = new List<int>();
            for (int i = 1; i < MaxSlots; i++) if (Exists(i)) l.Add(i);
            l.Sort((a, b) => TimeOf(b).CompareTo(TimeOf(a)));
            return l;
        }

        /// <summary>The first start of 7.11: the newest story and the newest sandbox game become the two saves. The old files are only copied.</summary>
        static bool taken;
        static void TakeOver()
        {
            if (taken) return; taken = true; if (Qa || PlayerPrefs.GetInt("vc_two_saves", 0) == 1) return;
            try
            {
                foreach (int i in OldSlots()) { GameSave g = Peek(i); if (g == null) continue; int to = g.storyMode ? StorySlot : SandboxSlot; if (!Exists(to)) CopySlot(i, to); }
                PlayerPrefs.SetInt("vc_two_saves", 1); PlayerPrefs.Save(); Debug.Log("[Save] iki kayit: hikaye=" + Exists(StorySlot) + " sandbox=" + Exists(SandboxSlot));
            }
            catch (Exception e) { Debug.LogWarning("[Save] take over: " + e.Message); }
        }
        public static void CopySlot(int from, int to)
        {
            string p = PathOf(from); if (!System.IO.File.Exists(p)) p += ".bak"; if (!System.IO.File.Exists(p)) return;
            Keep(to); DateTime w = System.IO.File.GetLastWriteTimeUtc(p); System.IO.File.Copy(p, PathOf(to), true); System.IO.File.SetLastWriteTimeUtc(PathOf(to), w);
        }
        /// <summary>Before a game is written over from outside, it is put aside once, so a wrong click can be taken back.</summary>
        static void Keep(int s) { string p = PathOf(s); if (!System.IO.File.Exists(p)) p += ".bak"; if (System.IO.File.Exists(p)) System.IO.File.Copy(p, PathOf(s) + ".onceki", true); }
        public static bool HasPrevious(int s) { return System.IO.File.Exists(PathOf(s) + ".onceki"); }
        /// <summary>The game before the last reset comes back; the present one takes its place.</summary>
        public static void BringBack(int s)
        {
            string p = PathOf(s), o = p + ".onceki", t = p + ".degis"; if (!System.IO.File.Exists(o)) return;
            try { System.IO.File.Copy(o, t, true); if (Exists(s)) Keep(s); else System.IO.File.Delete(o); System.IO.File.Copy(t, p, true); System.IO.File.Delete(t); System.IO.File.SetLastWriteTimeUtc(p, DateTime.UtcNow); } catch (Exception e) { Debug.LogWarning("[Save] bring back: " + e.Message); }
        }
        /// <summary>Empties the story or the sandbox save for a game from the start.</summary>
        public static void Reset(int s) { try { Keep(s); } catch (Exception e) { Debug.LogWarning("[Save] keep: " + e.Message); return; } Delete(s); }

        public static int Latest() { TakeOver(); bool a = Exists(StorySlot), b = Exists(SandboxSlot); return a && (!b || TimeOf(StorySlot) >= TimeOf(SandboxSlot)) ? StorySlot : SandboxSlot; }
        public static GameSave Peek(int s) { if (s > MaxSlots) TakeOver(); int k = slot; slot = s; GameSave g = Load(); slot = k; return g; }
        public static void Delete(int s) { int k = slot; slot = s; Delete(); slot = k; }
        public static bool HasSave { get { TakeOver(); return Exists(StorySlot) || Exists(SandboxSlot); } }

        /// <summary>The main file could not be read and its copy was opened.</summary>
        public static bool FromCopy;

        public static GameSave Load()
        {
            FromCopy = false;
            for (int i = 0; i < 2; i++)
            {
                string p = SavePath + (i == 0 ? "" : ".bak");
                try
                {
                    if (!System.IO.File.Exists(p)) continue; string json = System.IO.File.ReadAllText(p); if (string.IsNullOrEmpty(json) || json[0] == '\0') continue;
                    GameSave s = JsonUtility.FromJson<GameSave>(json); if (s != null) { FromCopy = i == 1; return s; }
                }
                catch (Exception e) { Debug.LogWarning("[Save] Load failed (" + i + "): " + e.Message); }
            }
            return null;
        }

        public static bool Save(GameSave data)
        {
            try
            {
                data.savedAtTicks = DateTime.UtcNow.Ticks; data.slot = slot;
                byte[] json = new System.Text.UTF8Encoding(false).GetBytes(JsonUtility.ToJson(data, true));
                // to a temporary file first, really on the disk, then it takes the place of the save in one step: at no moment is there no save
                string p = SavePath, tmp = p + ".tmp";
                using (System.IO.FileStream f = new System.IO.FileStream(tmp, System.IO.FileMode.Create, System.IO.FileAccess.Write)) { f.Write(json, 0, json.Length); f.Flush(true); }
                if (!System.IO.File.Exists(p)) { System.IO.File.Move(tmp, p); return true; }
                try { System.IO.File.Replace(tmp, p, p + ".bak"); }
                catch (Exception e)
                {
                    Debug.LogWarning("[Save] replace: " + e.Message); System.IO.File.Copy(p, p + ".bak", true); System.IO.File.Copy(tmp, p, true); System.IO.File.Delete(tmp);
                }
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
            try { foreach (string e in new[] { "", ".bak", ".tmp" }) if (System.IO.File.Exists(SavePath + e)) System.IO.File.Delete(SavePath + e); } catch { }
        }
    }
}
