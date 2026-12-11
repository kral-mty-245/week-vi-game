using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ViceCity
{
    public class PostFXController : MonoBehaviour
    {
        public Volume volume;
        public Bloom bloom;
        public Vignette vignette;
        public ColorAdjustments grading;
        public ChromaticAberration chromatic;
        public FilmGrain grain;
        public Tonemapping tonemapping;
        public SplitToning splitToning;
        public WhiteBalance whiteBalance;
        public float night;
        public MotionBlur motionBlur;
        float kick;

        private float baseExposure = 0.12f;
        private float baseSaturation = 14f;
        private float baseVignette = 0.33f;
        private float baseBloom = 1.15f;
        private float baseGrain = 0.12f;
        private bool photoFilter;

        void Awake()
        {
            if (GetComponent<CityReflections>() == null) gameObject.AddComponent<CityReflections>();   // 4.15
            Setup();
        }

        public void Setup()
        {
            if (volume == null)
            {
                GameObject go = new GameObject("GlobalPostFX");
                go.transform.SetParent(transform, false);
                volume = go.AddComponent<Volume>();
                volume.isGlobal = true;
                volume.priority = 10;
            }
            if (volume.profile == null)
            {
                VolumeProfile p = ScriptableObject.CreateInstance<VolumeProfile>();
                p.name = "ViceCityProfile";
                bloom = p.Add<Bloom>(true);
                bloom.threshold.Override(0.85f);
                bloom.intensity.Override(1.15f);
                bloom.scatter.Override(0.72f);
                bloom.tint.Override(new Color(1f, 0.92f, 0.86f));
                bloom.highQualityFiltering.Override(true);

                vignette = p.Add<Vignette>(true);
                vignette.color.Override(new Color(0.01f, 0.01f, 0.03f));
                vignette.intensity.Override(0.33f);
                vignette.smoothness.Override(0.45f);
                vignette.rounded.Override(false);

                grading = p.Add<ColorAdjustments>(true);
                grading.postExposure.Override(baseExposure);
                grading.contrast.Override(17f);
                grading.saturation.Override(baseSaturation);
                grading.colorFilter.Override(new Color(1f, 0.98f, 0.96f));

                chromatic = p.Add<ChromaticAberration>(true);
                chromatic.intensity.Override(0.12f);

                grain = p.Add<FilmGrain>(true);
                grain.type.Override(FilmGrainLookup.Thin1);
                grain.intensity.Override(baseGrain);
                grain.response.Override(0.7f);

                tonemapping = p.Add<Tonemapping>(true);
                tonemapping.mode.Override(TonemappingMode.ACES);

                // Miami look: warm highlights, teal shadows, slightly cool white balance.
                splitToning = p.Add<SplitToning>(true);
                splitToning.shadows.Override(new Color(0.16f, 0.30f, 0.42f));
                splitToning.highlights.Override(new Color(0.95f, 0.72f, 0.48f));
                splitToning.balance.Override(-12f);

                whiteBalance = p.Add<WhiteBalance>(true);
                whiteBalance.temperature.Override(6f);
                whiteBalance.tint.Override(4f);

                motionBlur = p.Add<MotionBlur>(true);
                motionBlur.quality.Override(MotionBlurQuality.Low);
                motionBlur.intensity.Override(0f);
                motionBlur.active = false;

                volume.profile = p;
            }
            if (Camera.main != null)
            {
                UniversalAdditionalCameraData data = Camera.main.GetUniversalAdditionalCameraData();
                if (data != null)
                {
                    data.renderPostProcessing = true;
                }
                DeviceProfile.ApplyCamera(Camera.main);   // AA / HDR / draw distance follow the quality tier
            }
        }

        /// <summary>A short punch for crashes and explosions: colour split and a darker vignette that fade out.</summary>
        public void Kick(float amount) { kick = Mathf.Max(kick, Mathf.Clamp01(amount)); }

        void Update()
        {
            if (photoFilter) return;
            kick = Mathf.MoveTowards(kick, 0f, Time.unscaledDeltaTime * 2.5f);
            if (chromatic != null) chromatic.intensity.Override(0.12f + kick * 0.7f);
            if (vignette != null) vignette.intensity.Override(baseVignette + kick * 0.2f);
            // light speed blur while driving fast (PC, high and ultra only)
            if (motionBlur != null)
            {
                float speed = 0f;
                GameManager g = GameManager.I;
                if (g != null && g.Player != null && g.Player.CurrentVehicle != null) speed = g.Player.CurrentVehicle.SpeedKmh;
                float mb = (!GInput.Mobile && GameSettings.Quality >= 2) ? Mathf.InverseLerp(80f, 220f, speed) * 0.3f : 0f;
                motionBlur.intensity.Override(mb);
                motionBlur.active = mb > 0.01f;
            }
        }

        public void SetNight(float n)
        {
            night = Mathf.Clamp01(n);
            if (photoFilter) return;
            if (bloom != null) bloom.intensity.Override(Mathf.Lerp(0.95f, 1.55f, night));
            if (grading != null) grading.colorFilter.Override(Color.Lerp(new Color(1f, 0.98f, 0.95f), new Color(0.9f, 0.92f, 1f), night));
            if (whiteBalance != null) whiteBalance.temperature.Override(Mathf.Lerp(6f, -4f, night));
        }

        /// <summary>Photo mode grading: exposure in stops, the rest 0..1.</summary>
        public void SetPhotoFilter(float exposure, float saturation01, float vignette01, float bloom01, float grain01, float warmth01)
        {
            photoFilter = true;
            if (grading != null)
            {
                grading.postExposure.Override(baseExposure + exposure);
                grading.saturation.Override(Mathf.Lerp(-40f, 55f, saturation01));
                grading.contrast.Override(Mathf.Lerp(8f, 30f, saturation01));
            }
            if (vignette != null) vignette.intensity.Override(Mathf.Lerp(0f, 0.7f, vignette01));
            if (bloom != null) bloom.intensity.Override(Mathf.Lerp(0.4f, 2.1f, bloom01));
            if (grain != null) grain.intensity.Override(Mathf.Lerp(0f, 0.55f, grain01));
            if (whiteBalance != null)
            {
                whiteBalance.temperature.Override(Mathf.Lerp(-25f, 35f, warmth01));
                whiteBalance.tint.Override(Mathf.Lerp(-10f, 18f, warmth01));
            }
            if (splitToning != null)
            {
                splitToning.shadows.Override(Color.Lerp(new Color(0.35f, 0.45f, 0.6f), new Color(0.55f, 0.38f, 0.3f), warmth01));
                splitToning.highlights.Override(Color.Lerp(new Color(0.7f, 0.85f, 1f), new Color(1f, 0.8f, 0.5f), warmth01));
            }
        }

        public void ResetPhotoFilter()
        {
            photoFilter = false;
            if (grading != null)
            {
                grading.postExposure.Override(baseExposure);
                grading.saturation.Override(baseSaturation);
                grading.contrast.Override(17f);
            }
            if (vignette != null) vignette.intensity.Override(baseVignette);
            if (bloom != null) bloom.intensity.Override(baseBloom);
            if (grain != null) grain.intensity.Override(baseGrain);
            if (whiteBalance != null) { whiteBalance.temperature.Override(6f); whiteBalance.tint.Override(4f); }
            if (splitToning != null)
            {
                splitToning.shadows.Override(new Color(0.16f, 0.30f, 0.42f));
                splitToning.highlights.Override(new Color(0.95f, 0.72f, 0.48f));
            }
            SetNight(night);
        }
    }
}
