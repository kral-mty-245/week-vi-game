using UnityEngine;

namespace ViceCity
{
    /// <summary>First-time tips, shown once each, a few seconds apart, the first time the player is in the city.</summary>
    public class Tutorial : MonoBehaviour
    {
        static Tutorial I;
        static bool done;
        public static void Ensure()
        {
            if (done || I != null) return;
            if (PlayerPrefs.GetInt("vc_tut", 0) >= Tips.Length) { done = true; return; }
            I = new GameObject("Tutorial").AddComponent<Tutorial>();
        }

        static readonly string[] Tips =
        {
            "Hoş geldin! Şehir tamamen serbest: gez, iş yap, soygun planla.",
            "Araca binmek için yanına git ve [E]. Taksi ya da ambulansa binince iş kendiliğinden başlar.",
            "Dükkânlara girebilirsin. Kapıdaki yıldızlar güvenlik seviyesi: ne kadar çok yıldız, o kadar büyük iş.",
            "Parayla dükkân satın alabilirsin. Girişteki köşede 'İşletmeyi satın al' yazar, her 5 dakikada gelir getirir.",
            "[M] harita: mekanlara dokun, rota çizilir. Telefon: Ctrl+O ya da farenin orta tekerleği (kolda yön aşağı).",
            "Denize girip yüzebilirsin. Hava durumu herkes için aynı; yağmurda yollar kaygan!",
        };

        float next = 6f;

        void Update()
        {
            GameManager g = GameManager.I;
            if (g == null || g.Phase != GamePhase.Playing) return;
            next -= Time.deltaTime;
            if (next > 0f) return;
            int i = PlayerPrefs.GetInt("vc_tut", 0);
            if (i >= Tips.Length) { done = true; Destroy(gameObject); I = null; return; }
            g.Notify("İPUCU  ·  " + PadSupport.Label(Tips[i]), UITheme.Cyan);
            PlayerPrefs.SetInt("vc_tut", i + 1);
            next = 14f;
        }
    }
}
