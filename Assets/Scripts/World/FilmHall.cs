using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Video;

namespace ViceCity
{
    /// <summary>7.7: real films on the cinema screen: the trailer and the short films of the game.</summary>
    public class FilmHall : MonoBehaviour
    {
        static FilmHall I; VideoPlayer vp; RenderTexture rt; Material mat; AudioSource snd; Transform seat; float t; bool on; string title; static Transform lastRoom;
        static readonly string[] Files = { "3.mp4", "1.mp4", "2.mp4" }, Titles = { "WeeK VII  ·  FRAGMAN", "KISA FİLM 1", "KISA FİLM 2" };
        public static string State { get { return I == null ? "yok" : I.title + " oynuyor=" + I.vp.isPlaying + " t=" + I.vp.time.ToString("0.0") + "/" + I.vp.length.ToString("0") + " kare=" + I.vp.frame; } }
        static bool Has(int i) { if (Application.platform == RuntimePlatform.Android) return i > 0; return System.IO.File.Exists(System.IO.Path.Combine(System.IO.Path.Combine(Application.streamingAssetsPath, "Videos"), Files[i])); }
        public static void Choose(Transform room)
        {
            lastRoom = room; InteriorManager im = InteriorManager.I; List<InteriorManager.ChoiceOption> o = new List<InteriorManager.ChoiceOption>(); for (int i = 0; i < Files.Length; i++) { int k = i; if (Has(i)) o.Add(new InteriorManager.ChoiceOption(Titles[i], () => { im.CloseChoice(); Play(room, k); }, i == 0 ? UITheme.Amber : UITheme.Cyan)); } o.Add(new InteriorManager.ChoiceOption("VAZGEÇ", im.CloseChoice, UITheme.Muted)); im.ShowChoice("SALON 1", "Hangi filmi izleyelim?", o);
        }
        public static void QaPlay(int k) { Transform r = lastRoom; if (r == null) { Transform[] all = FindObjectsByType<Transform>(FindObjectsInactive.Exclude); foreach (Transform q in all) if (q.name == "Popcorn") r = q.parent; } if (r != null) Play(r, k); }
        static void Play(Transform room, int k)
        {
            if (I != null) I.Stop(); GameManager g = GameManager.I; I = new GameObject("Film").AddComponent<FilmHall>(); I.transform.SetParent(room, false); I.transform.localPosition = new Vector3(0f, 3.4f, 21.72f); I.title = Titles[k]; GameObject back = MeshFactory.Box(I.transform, "Perde", new Vector3(0f, 0f, 0.03f), new Vector3(14f, 5f, 0.02f), MaterialLibrary.Cloth(new Color(0.01f, 0.01f, 0.012f))); back.name = "Perde"; GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>()); q.transform.SetParent(I.transform, false); q.transform.localScale = new Vector3(8.88f, 5f, 1f);
            I.rt = new RenderTexture(1280, 720, 0); I.rt.Create(); I.mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); I.mat.SetTexture("_BaseMap", I.rt); q.GetComponent<MeshRenderer>().sharedMaterial = I.mat; I.snd = I.gameObject.AddComponent<AudioSource>(); I.snd.spatialBlend = 0.4f; I.snd.minDistance = 8f; I.snd.maxDistance = 60f; I.snd.volume = Mathf.Clamp01(GameSettings.MasterVolume * GameSettings.SfxVolume);
            VideoPlayer v = I.vp = I.gameObject.AddComponent<VideoPlayer>(); v.playOnAwake = false; v.source = VideoSource.Url; v.url = MediaPack.Url(MediaPack.Pack.Tv, Files[k]); v.renderMode = VideoRenderMode.RenderTexture; v.targetTexture = I.rt; v.aspectRatio = VideoAspectRatio.FitInside; v.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime; v.skipOnDrop = true; v.audioOutputMode = VideoAudioOutputMode.AudioSource; v.controlledAudioTrackCount = 1; v.EnableAudioTrack(0, true); v.SetTargetAudioSource(0, I.snd); v.loopPointReached += x => I.Finish(); v.errorReceived += (x, m) => { Debug.LogWarning("[Film] " + m); g.Notify("Makinist filmi bulamadı.", UITheme.Muted); I.Stop(); }; v.prepareCompleted += x => x.Play(); v.Prepare();
            I.seat = new GameObject("Koltuk").transform; I.seat.SetParent(room, false); I.seat.localPosition = new Vector3(0.8f, 1.05f + 0.47f, 14.5f); PlayerController p = g.Player; p.FunSeat = I.seat; p.FunTilt = false; p.FunWalk = -1f; p.RidePrompt = "[E]  Salondan kalk"; CameraRig.RideEye = 1.27f; CameraRig.Ride(I.seat, null, 0f, 0f); if (Companions.FriendBody != null) Subtitles.Say(Companions.FriendState, "Patlamış mısırı bana uzatsana!", UITheme.Cyan); I.on = true;
        }
        void Update() { if (!on) return; t += Time.unscaledDeltaTime; if (t > 1f && GInput.GetKeyDown(KeyCode.E) || !InteriorManager.I.Inside) Stop(); }
        void Finish() { GameManager g = GameManager.I; g.HealPlayer(20); g.AddXp(Companions.FriendBody != null ? 60 : 30); g.Notify("Film bitti. Işıklar yandı!", UITheme.Good); Stop(); }
        void Stop()
        {
            if (!on) return; on = false; CameraRig.Ride(null, null, 0f, 0f); PlayerController p = GameManager.I.Player; p.FunWalk = -1f; p.RidePrompt = ""; if (InteriorManager.I.Inside) p.EndRide(transform.parent.TransformPoint(new Vector3(-5.6f, 0.1f, 7.2f)), 0f); else p.FunSeat = null; if (seat != null) Destroy(seat.gameObject); Destroy(gameObject);
        }
        void OnDestroy() { if (rt != null) rt.Release(); if (mat != null) Destroy(mat); if (I == this) I = null; }
    }
}
