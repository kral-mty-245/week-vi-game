using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>
    /// Central owner for every screen in the game. Builds the canvas stack and
    /// instantiates each UI view, which exposes its own <c>Build(Transform)</c>.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        public Canvas WorldCanvas;      // HUD, always visible while playing
        public Canvas ModalCanvas;      // phone, shop, map, pause, death
        public Canvas ScreenCanvas;     // menu, loading, cutscene, video, ending

        public HudUI Hud;
        public PhoneUI Phone;
        public ShopUI Shop;
        public PauseUI Pause;
        public MapUI Map;
        public CutsceneUI Cine;
        public LoadingScreen Loading;
        public DeathUI Death;
        public MainMenuUI Menu;
        public VideoScreen Video;
        public RadioWheelUI Radio;
        public WeaponWheelUI Weapons;
        public ChatUI Chat;

        private GameObject endingPanel;
        private Text endingStats;
        private bool built;

        public void Build()
        {
            if (built) return;
            built = true;
            UIFactory.EnsureEventSystem();

            WorldCanvas = UIFactory.CreateCanvas("Canvas_World", 0);
            WorldCanvas.transform.SetParent(transform, false);

            ModalCanvas = UIFactory.CreateCanvas("Canvas_Modal", 20);
            ModalCanvas.transform.SetParent(transform, false);

            ScreenCanvas = UIFactory.CreateCanvas("Canvas_Screens", 40);
            ScreenCanvas.transform.SetParent(transform, false);

            Hud = Attach<HudUI>("Hud", WorldCanvas.transform);
            Phone = Attach<PhoneUI>("Phone", ModalCanvas.transform);
            Shop = Attach<ShopUI>("Shop", ModalCanvas.transform);
            Map = Attach<MapUI>("Map", ModalCanvas.transform);
            Pause = Attach<PauseUI>("Pause", ModalCanvas.transform);
            Radio = Attach<RadioWheelUI>("RadioWheel", ModalCanvas.transform);
            Weapons = Attach<WeaponWheelUI>("WeaponWheel", ModalCanvas.transform);
            Death = Attach<DeathUI>("Death", ModalCanvas.transform);
            Chat = Attach<ChatUI>("Chat", ModalCanvas.transform);

            Menu = Attach<MainMenuUI>("Menu", ScreenCanvas.transform);
            Loading = Attach<LoadingScreen>("Loading", ScreenCanvas.transform);
            Cine = Attach<CutsceneUI>("Cutscene", ScreenCanvas.transform);
            Video = Attach<VideoScreen>("Video", ScreenCanvas.transform);
            // The video sits BEHIND the other screens so it can play under the loading screen.
            // Full-screen clips run while the menu and loading screen are hidden.
            Video.transform.SetSiblingIndex(0);

            BuildEnding();
            TouchControls.Create(transform);
        }

        static T Attach<T>(string name, Transform canvas) where T : MonoBehaviour
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(canvas, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            // Fill the canvas, otherwise every screen is laid out inside a 100x100 box.
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            rt.anchoredPosition = Vector2.zero;
            T view = go.AddComponent<T>();
            MethodInfo build = typeof(T).GetMethod("Build", BindingFlags.Public | BindingFlags.Instance);
            // Each view builds its widgets under its OWN GameObject so that
            // gameObject.SetActive(...) really shows/hides the whole screen.
            if (build != null) build.Invoke(view, new object[] { go.transform });
            return view;
        }

        void BuildEnding()
        {
            RectTransform root = UIFactory.Full(ScreenCanvas.transform, "Ending");
            Image dim = root.gameObject.AddComponent<Image>();
            dim.sprite = UIFactory.White;
            dim.color = new Color(0.01f, 0.015f, 0.03f, 0.94f);

            Image glow = UIFactory.Img(root, "Glow", UIFactory.Gradient(new Color(0.05f, 0.35f, 0.55f, 0.6f), new Color(0f, 0f, 0f, 0f)), Color.white);
            glow.rectTransform.anchorMin = new Vector2(0, 0.45f);
            glow.rectTransform.anchorMax = Vector2.one;
            glow.rectTransform.offsetMin = Vector2.zero;
            glow.rectTransform.offsetMax = Vector2.zero;

            Text kicker = UIFactory.Label(root, "Kicker", "WeeK VII", 22, UITheme.Cyan, TextAnchor.UpperCenter, UITheme.Display);
            kicker.rectTransform.anchorMin = new Vector2(0, 0.72f);
            kicker.rectTransform.anchorMax = new Vector2(1, 0.72f);
            kicker.rectTransform.offsetMin = new Vector2(0, 0);
            kicker.rectTransform.offsetMax = new Vector2(0, 40);

            Text title = UIFactory.Label(root, "Title", "İMPARATORLUK SENİN", 78, UITheme.White, TextAnchor.UpperCenter, UITheme.Display);
            title.rectTransform.anchorMin = new Vector2(0, 0.66f);
            title.rectTransform.anchorMax = new Vector2(1, 0.66f);
            title.rectTransform.offsetMin = new Vector2(0, -70);
            title.rectTransform.offsetMax = new Vector2(0, 20);

            endingStats = UIFactory.Label(root, "Stats", "", 24, UITheme.Muted, TextAnchor.UpperCenter);
            endingStats.rectTransform.anchorMin = new Vector2(0, 0.45f);
            endingStats.rectTransform.anchorMax = new Vector2(1, 0.45f);
            endingStats.rectTransform.offsetMin = new Vector2(0, -120);
            endingStats.rectTransform.offsetMax = new Vector2(0, 40);
            endingStats.lineSpacing = 1.35f;

            Button stay = UIFactory.Button(root, "Stay", "OYUNDA KAL", OnStay, UITheme.Cyan, 24);
            RectTransform sr = stay.GetComponent<RectTransform>();
            sr.anchorMin = new Vector2(0.5f, 0.24f);
            sr.anchorMax = new Vector2(0.5f, 0.24f);
            sr.pivot = new Vector2(0.5f, 0.5f);
            sr.sizeDelta = new Vector2(400, 62);
            sr.anchoredPosition = new Vector2(-220, 0);

            Button menu = UIFactory.Button(root, "Menu", "ANA MENÜ", OnMenu, UITheme.Pink, 24);
            RectTransform mr = menu.GetComponent<RectTransform>();
            mr.anchorMin = new Vector2(0.5f, 0.24f);
            mr.anchorMax = new Vector2(0.5f, 0.24f);
            mr.pivot = new Vector2(0.5f, 0.5f);
            mr.sizeDelta = new Vector2(400, 62);
            mr.anchoredPosition = new Vector2(220, 0);

            endingPanel = root.gameObject;
            endingPanel.SetActive(false);
        }

        void OnStay()
        {
            if (endingPanel != null) endingPanel.SetActive(false);
            if (GameManager.I != null)
            {
                GameManager.I.SetPhase(GamePhase.Playing);
                GameManager.I.UpdateCursor();
            }
        }

        void OnMenu()
        {
            if (endingPanel != null) endingPanel.SetActive(false);
            if (ViceCityBootstrap.I != null) ViceCityBootstrap.I.ReturnToMenu();
        }

        public void ShowEnding()
        {
            if (endingPanel == null) return;
            GameManager g = GameManager.I;
            endingPanel.SetActive(true);
            if (endingStats != null && g != null)
            {
                int minutes = Mathf.FloorToInt(g.PlayTime / 60f);
                endingStats.text =
                    "<color=#4EE38E>" + UIFactory.Money(g.Money) + "</color>  kazanç\n" +
                    "<color=#00E5FF>" + g.TotalMissions + "</color> görev tamamlandı\n" +
                    "<color=#FFBB40>" + g.TotalKills + "</color> çatışma\n" +
                    "<color=#A948FF>" + (g.Level) + "</color>. seviye  ·  " + minutes + " dakika";
            }
            if (GameManager.I != null) GameManager.I.UpdateCursor();
            if (AudioManager.I != null) AudioManager.I.StartMusic(3, 0.5f);
        }

        public void ShowLoadingSimple(string title, string subtitle)
        {
            if (Loading == null) return;
            Loading.Show(title, subtitle);
            Loading.SetProgress(0.35f, subtitle);
        }

        public void HideLoadingSimple()
        {
            if (Loading != null) Loading.Hide();
        }

        /// <summary>Hides every modal panel at once (phone, shop, map, pause).</summary>
        public void CloseAllModals()
        {
            if (Phone != null) Phone.Close();
            if (Shop != null) Shop.Close();
            if (Map != null) Map.Close();
            if (Pause != null) Pause.Hide();
            if (GameManager.I != null) GameManager.I.CloseModal();
        }
    }
}
