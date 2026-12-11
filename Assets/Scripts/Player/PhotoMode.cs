using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>
    /// Free-camera photo mode. Freezes the simulation, hides the HUD, exposes a few
    /// film looks and writes full-resolution PNGs to the player's Photos folder.
    /// </summary>
    public class PhotoMode : MonoBehaviour
    {
        public static PhotoMode I;

        public bool Active { get; private set; }

        private Camera cam;
        private CameraRig rig;
        private PostFXController fx;
        private Transform hud;
        private GameObject overlay;
        private GameObject grid;
        private Text hintText;
        private Text presetText;
        private Text flashText;

        private float yaw;
        private float pitch;
        private float fov = 55f;
        private float speed = 8f;
        private bool frozen;
        private bool savedTimescale;
        private float savedTimescaleValue = 1f;

        private float exposure;
        private float saturation = 0.55f;
        private float vignette = 0.45f;
        private float bloom = 0.5f;
        private float grain = 0.25f;
        private float warmth = 0.55f;
        private int preset = 1;
        private static readonly string[] PresetNames = { "NEON", "L.A.", "NOIR", "SICAK", "TEMIZ" };

        public void Init(Camera camera, PostFXController postFx, Transform hudTransform, Transform canvas)
        {
            I = this;
            cam = camera;
            fx = postFx;
            hud = hudTransform;
            rig = cam != null ? cam.GetComponent<CameraRig>() : null;
            BuildOverlay(canvas);
            gameObject.SetActive(true);
        }

        void BuildOverlay(Transform canvas)
        {
            if (canvas == null) return;
            RectTransform root = UIFactory.Full(canvas, "PhotoMode");
            CanvasGroup g = root.gameObject.AddComponent<CanvasGroup>();
            g.blocksRaycasts = false;
            g.interactable = false;
            overlay = root.gameObject;

            // Cinematic letterbox.
            Image top = UIFactory.Img(root, "BarTop", UIFactory.White, new Color(0, 0, 0, 0.92f));
            top.rectTransform.anchorMin = new Vector2(0, 0.93f);
            top.rectTransform.anchorMax = Vector2.one;
            top.rectTransform.offsetMin = Vector2.zero;
            top.rectTransform.offsetMax = Vector2.zero;
            Image bottom = UIFactory.Img(root, "BarBottom", UIFactory.White, new Color(0, 0, 0, 0.92f));
            bottom.rectTransform.anchorMin = Vector2.zero;
            bottom.rectTransform.anchorMax = new Vector2(1, 0.07f);
            bottom.rectTransform.offsetMin = Vector2.zero;
            bottom.rectTransform.offsetMax = Vector2.zero;

            Text tag = UIFactory.Label(root, "Tag", "FOTOĞRAF MODU", 16, UITheme.Cyan, TextAnchor.MiddleCenter, UITheme.Display);
            tag.rectTransform.anchorMin = new Vector2(0, 0.955f);
            tag.rectTransform.anchorMax = new Vector2(1, 0.99f);
            tag.rectTransform.offsetMin = Vector2.zero;
            tag.rectTransform.offsetMax = Vector2.zero;

            presetText = UIFactory.Label(root, "Preset", "L.A.", 15, UITheme.White, TextAnchor.LowerLeft, UITheme.Display);
            presetText.rectTransform.anchorMin = new Vector2(0.03f, 0.02f);
            presetText.rectTransform.anchorMax = new Vector2(0.3f, 0.06f);
            presetText.rectTransform.offsetMin = Vector2.zero;
            presetText.rectTransform.offsetMax = Vector2.zero;

            hintText = UIFactory.Label(root, "Hints",
                "[WASD] uç   [Space/Ctrl] yüksel/alçal   [Shift] hız   [Tekerlek] FOV   [1-5] filtre   [G] ızgara   [T] zaman   [Enter] çek   [H] arayüz   [Esc] çık",
                13, UITheme.Muted, TextAnchor.MiddleCenter);
            hintText.rectTransform.anchorMin = new Vector2(0.03f, 0.02f);
            hintText.rectTransform.anchorMax = new Vector2(0.97f, 0.055f);
            hintText.rectTransform.offsetMin = Vector2.zero;
            hintText.rectTransform.offsetMax = Vector2.zero;

            flashText = UIFactory.Label(root, "Flash", "", 17, UITheme.Good, TextAnchor.MiddleCenter, UITheme.Display);
            flashText.rectTransform.anchorMin = new Vector2(0.1f, 0.6f);
            flashText.rectTransform.anchorMax = new Vector2(0.9f, 0.65f);
            flashText.rectTransform.offsetMin = Vector2.zero;
            flashText.rectTransform.offsetMax = Vector2.zero;

            // Rule-of-thirds guides.
            RectTransform gridRoot = UIFactory.Full(root, "Grid");
            grid = gridRoot.gameObject;
            for (int i = 1; i <= 2; i++)
            {
                Image v = UIFactory.Img(gridRoot, "V" + i, UIFactory.White, new Color(1, 1, 1, 0.16f));
                v.rectTransform.anchorMin = new Vector2(i / 3f, 0f);
                v.rectTransform.anchorMax = new Vector2(i / 3f, 1f);
                v.rectTransform.sizeDelta = new Vector2(1.2f, 0f);
                Image h = UIFactory.Img(gridRoot, "H" + i, UIFactory.White, new Color(1, 1, 1, 0.16f));
                h.rectTransform.anchorMin = new Vector2(0f, i / 3f);
                h.rectTransform.anchorMax = new Vector2(1f, i / 3f);
                h.rectTransform.sizeDelta = new Vector2(0f, 1.2f);
            }
            grid.SetActive(false);
            overlay.SetActive(false);
        }

        public bool Toggle()
        {
            if (Active) Close();
            else Open();
            return Active;
        }

        public void Open()
        {
            if (Active || cam == null) return;
            if (GameManager.I != null && (GameManager.I.InCutscene || GameManager.I.Phase != GamePhase.Playing)) return;
            Active = true;
            if (GameManager.I != null) GameManager.I.PhotoModeOpen = true;
            if (rig != null)
            {
                yaw = rig.Yaw;
                pitch = rig.Pitch;
                rig.Cinematic = true;
            }
            fov = cam.fieldOfView;
            ApplyPreset(preset);
            if (hud != null) hud.gameObject.SetActive(false);
            if (overlay != null) overlay.SetActive(true);
            if (hintText != null) hintText.gameObject.SetActive(true);
            if (flashText != null) flashText.text = "";
            StartCoroutine(ShowPathHint());
        }

        IEnumerator ShowPathHint()
        {
            yield return new WaitForSecondsRealtime(0.3f);
            if (!Active || flashText == null) yield break;
            flashText.text = "Fotoğraflar: " + PhotosFolder();
            flashText.color = UITheme.Muted;
            yield return new WaitForSecondsRealtime(3f);
            if (Active && flashText != null) flashText.text = "";
        }

        public void Close()
        {
            if (!Active) return;
            Active = false;
            if (frozen) SetFrozen(false);
            if (overlay != null) overlay.SetActive(false);
            if (hud != null) hud.gameObject.SetActive(true);
            if (GameManager.I != null) GameManager.I.PhotoModeOpen = false;
            if (rig != null) rig.Cinematic = false;
            if (fx != null) fx.ResetPhotoFilter();
            cam.fieldOfView = 62f;
        }

        void Update()
        {
            if (!Active) return;
            if (cam == null) { Close(); return; }
            float dt = Time.unscaledDeltaTime;

            if (GInput.GetKeyDown(KeyCode.Escape)) { Close(); return; }
            if (GInput.GetKeyDown(KeyCode.H))
            {
                bool show = overlay != null && overlay.activeSelf;
                if (overlay != null) overlay.SetActive(!show);
                return;
            }
            if (GInput.GetKeyDown(KeyCode.G) && grid != null) grid.SetActive(!grid.activeSelf);
            if (GInput.GetKeyDown(KeyCode.T)) SetFrozen(!frozen);
            if (GInput.GetKeyDown(KeyCode.R)) { preset = 1; ApplyPreset(preset); }

            for (int i = 0; i < 5; i++)
            {
                if (GInput.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + i)))
                {
                    preset = i;
                    ApplyPreset(preset);
                }
            }

            if (GInput.GetKeyDown(KeyCode.Return) || GInput.GetKeyDown(KeyCode.KeypadEnter))
            {
                StartCoroutine(Capture());
                return;
            }

            // Mouse look.
            yaw += GInput.GetAxis("Mouse X") * 2.1f;
            pitch = Mathf.Clamp(pitch - GInput.GetAxis("Mouse Y") * 2.1f, -88f, 88f);
            cam.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);

            // Free flight.
            bool fast = GInput.GetKey(KeyCode.LeftShift);
            speed = Mathf.Lerp(speed, fast ? 34f : 9f, dt * 8f);
            Vector3 move = Vector3.zero;
            if (GInput.GetKey(KeyCode.W)) move += Vector3.forward;
            if (GInput.GetKey(KeyCode.S)) move += Vector3.back;
            if (GInput.GetKey(KeyCode.A)) move += Vector3.left;
            if (GInput.GetKey(KeyCode.D)) move += Vector3.right;
            if (GInput.GetKey(KeyCode.Space)) move += Vector3.up;
            if (GInput.GetKey(KeyCode.LeftControl) || GInput.GetKey(KeyCode.C)) move += Vector3.down;
            if (move.sqrMagnitude > 0.01f)
            {
                Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * move.normalized;
                if (Mathf.Abs(move.y) > 0.01f) dir += Vector3.up * Mathf.Sign(move.y) * 0.6f;
                cam.transform.position += dir * speed * dt;
            }

            float scroll = GInput.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                fov = Mathf.Clamp(fov - scroll * 3f, 16f, 110f);
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fov, 0.6f);
            }
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fov, dt * 10f);

            // Fine grading with brackets.
            if (GInput.GetKey(KeyCode.LeftBracket)) AdjustExposure(-dt * 0.7f);
            if (GInput.GetKey(KeyCode.RightBracket)) AdjustExposure(dt * 0.7f);
            if (GInput.GetKey(KeyCode.Comma)) AdjustSaturation(-dt * 0.6f);
            if (GInput.GetKey(KeyCode.Period)) AdjustSaturation(dt * 0.6f);

            if (fx != null) fx.SetPhotoFilter(exposure, saturation, vignette, bloom, grain, warmth);
        }

        void AdjustExposure(float d)
        {
            exposure = Mathf.Clamp(exposure + d, -3f, 3f);
            preset = -1;
            UpdatePresetLabel();
        }

        void AdjustSaturation(float d)
        {
            saturation = Mathf.Clamp01(saturation + d);
            preset = -1;
            UpdatePresetLabel();
        }

        void ApplyPreset(int index)
        {
            switch (index)
            {
                case 0: exposure = 0.15f; saturation = 0.78f; vignette = 0.4f; bloom = 0.85f; grain = 0.18f; warmth = 0.35f; break;
                case 1: exposure = 0.05f; saturation = 0.7f; vignette = 0.5f; bloom = 0.65f; grain = 0.28f; warmth = 0.78f; break;
                case 2: exposure = -0.25f; saturation = 0.02f; vignette = 0.72f; bloom = 0.3f; grain = 0.55f; warmth = 0.1f; break;
                case 3: exposure = 0.3f; saturation = 0.6f; vignette = 0.3f; bloom = 0.6f; grain = 0.12f; warmth = 0.95f; break;
                case 4: exposure = 0.0f; saturation = 0.5f; vignette = 0.2f; bloom = 0.35f; grain = 0.05f; warmth = 0.5f; break;
            }
            UpdatePresetLabel();
        }

        void UpdatePresetLabel()
        {
            if (presetText == null) return;
            string name = preset >= 0 && preset < PresetNames.Length ? PresetNames[preset] : "ÖZEL";
            presetText.text = "FİLTRE: " + name;
        }

        void SetFrozen(bool value)
        {
            frozen = value;
            if (value)
            {
                savedTimescaleValue = Time.timeScale;
                Time.timeScale = 0f;
            }
            else
            {
                Time.timeScale = savedTimescaleValue <= 0.001f ? 1f : savedTimescaleValue;
            }
            if (flashText != null)
            {
                flashText.text = value ? "ZAMAN DURDU" : "";
                flashText.color = UITheme.Cyan;
            }
        }

        IEnumerator Capture()
        {
            if (overlay != null) overlay.SetActive(false);
            yield return new WaitForEndOfFrame();
            string folder = PhotosFolder();
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, "vicecity_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png");
            ScreenCapture.CaptureScreenshot(file);
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            if (overlay != null) overlay.SetActive(true);
            if (flashText != null)
            {
                flashText.text = "KAYDEDİLDİ · " + Path.GetFileName(file);
                flashText.color = UITheme.Good;
            }
            if (GameManager.I != null) GameManager.I.Notify("Fotoğraf kaydedildi.", UITheme.Good);
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Click, 0.6f);
        }

        public static string PhotosFolder()
        {
            return Path.Combine(Application.persistentDataPath, "Photos");
        }
    }
}
