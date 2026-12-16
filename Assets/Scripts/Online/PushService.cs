using System;
using System.Collections.Generic;
using Unity.Services.CloudCode;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// Phone push notifications for private messages while the game is closed.
    ///
    /// Android: Firebase Cloud Messaging, started by Plugins/Android/WeekPush.java with the public client settings read
    /// from Resources/google-services.json (the file Firebase gives for the app). The device token is registered for
    /// the signed-in player through the Cloud Code script RegisterPushToken; a private message calls SendPushToPlayer,
    /// which looks the receiver's token up and sends the notification server-side (the Firebase key stays on the server).
    /// Without the config file, on PC, or before Cloud Code is deployed, everything here quietly does nothing.
    /// </summary>
    public class PushService : MonoBehaviour
    {
        public static PushService I;
        const string PrefToken = "vc_push_token";
        const string PrefRegisteredFor = "vc_push_player";

        bool started;
        string token;

        public bool Ready { get { return !string.IsNullOrEmpty(token); } }

        public static PushService Ensure()
        {
            if (I != null) return I;
            GameObject go = new GameObject("PushService");   // the Java side talks to this exact object name
            DontDestroyOnLoad(go);
            I = go.AddComponent<PushService>();
            return I;
        }

        /// <summary>Called once the player is signed in (OnlineService). Asks for the notification permission and fetches the token.</summary>
        public void Begin()
        {
            if (started) return;
            started = true;
            StartCoroutine(BeginWhenFree());
        }

        /// <summary>Android shows one permission dialog at a time: wait until the microphone question is answered.</summary>
        System.Collections.IEnumerator BeginWhenFree()
        {
            yield return new WaitForSecondsRealtime(1.5f);
            float t = 0f;
            while (!Application.isFocused && t < 60f) { t += Time.unscaledDeltaTime; yield return null; }
            yield return new WaitForSecondsRealtime(0.5f);
            Start2();
        }

        void Start2()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            Config c;
            if (!LoadConfig(out c)) { Debug.Log("[Push] no Resources/google-services.json: push notifications off"); return; }
            const string perm = "android.permission.POST_NOTIFICATIONS";   // Android 13+
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(perm))
                UnityEngine.Android.Permission.RequestUserPermission(perm);
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var push = new AndroidJavaClass("com.week.vi.push.WeekPush"))
                {
                    push.CallStatic("init", activity, c.apiKey, c.appId, c.projectId, c.senderId, gameObject.name, "OnToken");
                }
            }
            catch (Exception e) { Debug.LogWarning("[Push] init failed: " + e.Message); }
#endif
        }

        /// <summary>From Java: the FCM device token ("" when Firebase could not start).</summary>
        public async void OnToken(string t)
        {
            if (string.IsNullOrEmpty(t)) { Debug.LogWarning("[Push] no device token"); return; }
            token = t;
            string me = OnlineService.I != null ? OnlineService.I.MyId : "";
            // register again when the token or the signed-in player changed
            if (PlayerPrefs.GetString(PrefToken, "") == t && PlayerPrefs.GetString(PrefRegisteredFor, "") == me) return;
            try
            {
                await CloudCodeService.Instance.CallEndpointAsync("RegisterPushToken", new Dictionary<string, object> { { "token", t } });
                PlayerPrefs.SetString(PrefToken, t);
                PlayerPrefs.SetString(PrefRegisteredFor, me);
                PlayerPrefs.Save();
                Debug.Log("[Push] device registered");
            }
            catch (Exception e) { Debug.LogWarning("[Push] register failed (Cloud Code deployed?): " + e.Message); }
        }

        /// <summary>Notifies another player's phone about a private message (no-op if they never opened the game on a phone).</summary>
        public async void NotifyPrivate(string targetPlayerId, string fromName, string text)
        {
            if (string.IsNullOrEmpty(targetPlayerId)) return;
            try
            {
                string body = text.Length > 120 ? text.Substring(0, 120) + "..." : text;
                await CloudCodeService.Instance.CallEndpointAsync("SendPushToPlayer", new Dictionary<string, object>
                {
                    { "target", targetPlayerId },
                    { "title", "WeeK VII · " + fromName },
                    { "body", body },
                });
            }
            catch (Exception e) { Debug.Log("[Push] notify skipped: " + e.Message); }
        }

        // ------------------------------------------------------------------ config

        struct Config { public string apiKey, appId, projectId, senderId; }

        /// <summary>Reads the client settings from the google-services.json Firebase hands out for the Android app.</summary>
        static bool LoadConfig(out Config c)
        {
            c = new Config();
            TextAsset ta = Resources.Load<TextAsset>("google-services");
            if (ta == null) return false;
            try
            {
                var root = Newtonsoft.Json.Linq.JObject.Parse(ta.text);
                c.projectId = (string)root["project_info"]["project_id"];
                c.senderId = (string)root["project_info"]["project_number"];
                var clients = (Newtonsoft.Json.Linq.JArray)root["client"];
                foreach (var client in clients)
                {
                    string pkg = (string)client["client_info"]["android_client_info"]["package_name"];
                    if (pkg != Application.identifier && clients.Count > 1) continue;
                    c.appId = (string)client["client_info"]["mobilesdk_app_id"];
                    c.apiKey = (string)client["api_key"][0]["current_key"];
                    break;
                }
                return !string.IsNullOrEmpty(c.appId) && !string.IsNullOrEmpty(c.apiKey) && !string.IsNullOrEmpty(c.projectId);
            }
            catch (Exception e) { Debug.LogWarning("[Push] bad google-services.json: " + e.Message); return false; }
        }
    }
}
