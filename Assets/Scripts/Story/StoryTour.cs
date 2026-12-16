using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>QA only (-vcTour=dir): walks through the menu, a story save in each city, both phones, the save slots and loading again. Uses slot 40.</summary>
    public class StoryTour : MonoBehaviour
    {
        string dir; int n;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            foreach (string a in Environment.GetCommandLineArgs())
                if (a.StartsWith("-vcTour=")) { GameObject g = new GameObject("StoryTour"); DontDestroyOnLoad(g); g.AddComponent<StoryTour>().dir = a.Substring(8); }
        }
        static ViceCityBootstrap B { get { return ViceCityBootstrap.I; } }
        static GameManager G { get { return GameManager.I; } }
        IEnumerator Shot(string name)
        {
            yield return new WaitForSecondsRealtime(1.3f);
            ScreenCapture.CaptureScreenshot(dir + "/" + (n++).ToString("000") + "_" + name + ".png"); yield return new WaitForSecondsRealtime(0.4f);
        }
        static void Check(string what, bool ok) { Debug.Log("[Tour] " + (ok ? "OK   " : "FAIL ") + what); }
        IEnumerator Playing()
        {
            yield return new WaitForSecondsRealtime(1f);
            while (G == null || G.Player == null || G.Phase != GamePhase.Playing) yield return null;
            yield return new WaitForSecondsRealtime(5f);
        }
        static GameSave Make(string upTo, int map)
        {
            GameSave s = new GameSave(); s.map = map; s.money = 12345f; s.timeOfDay = 11f; s.introSeen = true; s.storyMode = upTo != null; s.playTime = 4000f;
            if (upTo != null) foreach (StoryMission m in StoryMode.AllMissions) { if (m.kind != "YAN") s.storyIds.Add(m.id); if (m.id == upTo) break; }
            return s;
        }
        IEnumerator Start()
        {
            while (B == null || G == null || G.Phase != GamePhase.Menu) yield return null;
            MainMenuUI menu = B.UI.Menu;
            yield return Shot("menu");
            menu.SendMessage("OnPlay"); yield return Shot("oyna"); SaveSlotsUI.Hide();
            SaveSystem.Slot = SaveSystem.MaxSlots; SaveSystem.Save(Make("siparis", 0));
            SaveSlotsUI.Show(false, null, null); yield return Shot("kayitlar"); SaveSlotsUI.Hide();
            yield return Place("la", "siparis", 0); yield return Place("ortakoy", "kasap", 2); yield return Place("bitti", "vapur", 2); yield return Place("sandbox", null, 0);
            SaveSystem.Slot = SaveSystem.MaxSlots; SaveSystem.Delete();
            Debug.Log("[Tour] done"); Application.Quit();
        }
        IEnumerator Place(string name, string upTo, int map)
        {
            SaveSystem.Slot = SaveSystem.MaxSlots; GameSave s = Make(upTo, map); s.storyDone = upTo == "vapur"; SaveSystem.Save(s);
            B.LoadSlot(SaveSystem.MaxSlots); yield return Playing(); yield return Shot(name);
            Check(name + " city", OrtakoyMap.GameMode == (map == 2)); Check(name + " money " + G.Money, Mathf.Abs(G.Money - 12345f) < 400f);
            Check(name + " story " + StoryMode.On, StoryMode.On == (upTo != null)); Check(name + " cheats blocked " + Cheats.Blocked, Cheats.Blocked == (upTo != null && upTo != "vapur"));
            for (int who = 0; who < 2; who++)
            {
                if (upTo == null && who == 1 || upTo == "vapur" && who == 1) break;
                CharacterSwitch.StorySet(who); B.UI.Phone.Open(); yield return Shot(name + "_telefon" + who);
                B.UI.Phone.QaOpen("cheats"); yield return Shot(name + "_hile" + who); B.UI.Phone.Close();
            }
            PlayerController p = G.Player; Vector3 at = p.transform.position + Vector3.up * 0.3f + p.transform.right * 2f; p.Teleport(at, p.transform.eulerAngles.y); G.Money = 12999f; yield return new WaitForSecondsRealtime(1f); at = p.transform.position;
            G.SaveGame(true); yield return Shot(name + "_kaydet");
            G.OpenModal("pc"); SaveSlotsUI.Show(true, null, null); yield return Shot(name + "_uyku"); SaveSlotsUI.Hide(); G.CloseModal();
            int done = StoryMode.On && StoryMode.I != null ? StoryMode.I.DoneCount : 0;
            B.LoadSlot(SaveSystem.MaxSlots); yield return Playing(); yield return Shot(name + "_tekrar");
            Check(name + " place again, off by " + Vector3.Distance(at, G.Player.transform.position).ToString("0.0"), Vector3.Distance(at, G.Player.transform.position) < 3f);
            Check(name + " money again " + G.Money, Mathf.Abs(G.Money - 12999f) < 400f); Check(name + " missions again " + done, !StoryMode.On || StoryMode.I.DoneCount == done);
        }
    }
}
