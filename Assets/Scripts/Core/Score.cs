using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace ViceCity
{
    /// <summary>
    /// 7.11: short composed musics under the game (StreamingAssets/Sesler): a calm one for cutscenes, a tense one for scenes with trouble,
    /// a fast one for chases. The radio wins in the car, only a chase of the story is louder than it.
    /// </summary>
    public class Score : MonoBehaviour
    {
        public static Score I;
        /// <summary>How much of the radio is left while a scene has its own music.</summary>
        public static float Duck = 1f;
        /// <summary>A scene of the story can ask for the tense music.</summary>
        public static bool Tense;
        static readonly string[] Files = { "sahne.ogg", "gerilim.ogg", "aksiyon.ogg" };
        static readonly float[] Loud = { 0.5f, 0.55f, 0.42f };
        readonly AudioClip[] clips = new AudioClip[3]; readonly bool[] asked = new bool[3];
        AudioSource a, b; int now = -1; float look, hold;

        public static void Ensure() { if (I == null && AudioManager.I != null) I = AudioManager.I.gameObject.AddComponent<Score>(); }
        void Awake() { a = Source(); b = Source(); }
        AudioSource Source() { AudioSource s = gameObject.AddComponent<AudioSource>(); s.playOnAwake = false; s.loop = true; s.spatialBlend = 0f; s.volume = 0f; s.ignoreListenerPause = true; s.priority = 10; return s; }
        void OnDisable() { Duck = 1f; Tense = false; }

        static int Want(out bool story)
        {
            story = false; GameManager g = GameManager.I; if (g == null || g.Phase == GamePhase.Menu || g.Player == null) return -1;
            bool chase = StoryChaser.Alive > 0;
            if (g.InCutscene || g.Phase == GamePhase.Cutscene) { story = true; return Tense || chase || g.Wanted > 0 ? 1 : 0; }
            if (g.Phase != GamePhase.Playing) return g.Phase == GamePhase.Dead ? -1 : -2;   // paused: leave it as it is
            if (chase) { story = true; return 2; }
            return g.Wanted >= 3 && !(g.InVehicle && AudioManager.I.RadioOn) ? 2 : -1;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime; look -= dt; hold -= dt;
            if (look <= 0f)
            {
                look = 0.3f; bool story; int w = Want(out story);
                if (w != -2)
                {
                    if (w == now) { if (w == 2) hold = 5f; } else if (now != 2 || hold <= 0f || w >= 0 || GameManager.I == null || GameManager.I.Phase != GamePhase.Playing) Go(w);
                    Duck = now >= 0 && (story || now != 2) ? 0.15f : 1f;
                }
            }
            float loud = now >= 0 ? GameSettings.MusicVolume * Loud[now] : 0f;
            a.volume = Mathf.MoveTowards(a.volume, a.clip != null && now >= 0 ? loud : 0f, dt * (now >= 0 ? 0.35f : 0.22f)); b.volume = Mathf.MoveTowards(b.volume, 0f, dt * 0.35f);
            if (a.isPlaying && a.volume <= 0f && now < 0) a.Stop(); if (b.isPlaying && b.volume <= 0f) b.Stop();
        }

        void Go(int w)
        {
            now = w; if (w == 2) hold = 5f; if (w < 0) return; if (clips[w] == null) { if (!asked[w]) { asked[w] = true; StartCoroutine(Load(w)); } return; } Play(w);
        }
        void Play(int w) { if (a.clip == clips[w] && a.isPlaying) return; AudioSource t = a; a = b; b = t; a.clip = clips[w]; a.volume = 0f; a.time = 0f; a.Play(); Debug.Log("[Muzik] " + Files[w]); }
        IEnumerator Load(int w)
        {
            string p = System.IO.Path.Combine(Application.streamingAssetsPath, "Sesler/" + Files[w]).Replace('\\', '/'), url = p.Contains("://") ? p : new System.Uri(p).AbsoluteUri;
            using (UnityWebRequest req = UnityWebRequestMultimedia.GetAudioClip(url, AudioType.OGGVORBIS))
            {
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success) clips[w] = DownloadHandlerAudioClip.GetContent(req); else Debug.LogWarning("[Muzik] " + Files[w] + ": " + req.error);
            }
            if (clips[w] != null && now == w) Play(w);
        }
    }
}
