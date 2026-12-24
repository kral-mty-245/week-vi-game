using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    public class CharacterStyle
    {
        public Color skin = new Color(0.72f, 0.52f, 0.38f);
        public Color shirt = new Color(0.92f, 0.92f, 0.9f);
        public Color pants = new Color(0.12f, 0.16f, 0.24f);
        public Color shoes = new Color(0.06f, 0.06f, 0.07f);
        public Color hair = new Color(0.06f, 0.05f, 0.04f);
        public Color hat = Color.clear;
        public bool sunglasses;
        public bool hatOn;
        public float height = 1f;
        public bool female;
        public bool jacket;
        public Color jacketColor = new Color(0.2f, 0.3f, 0.4f);
        // faces and clothes variety (4.8)
        public int hairStyle;          // 0 short, 1 tall/quiff, 2 shaved, 3 curly puff, 4 side part
        public int brows;              // 0 none, 1 flat, 2 angry, 3 raised
        public int mouth;              // 0 neutral, 1 smile, 2 moustache
        public bool beard;
        public bool shorts;
        public bool stripe;            // a band across the shirt
        public Color stripeColor = Color.white;
        public bool backpack;
        public Color eyeColor = new Color(0.03f, 0.03f, 0.03f);
    }

    public class CharacterRig : MonoBehaviour
    { [System.NonSerialized] public CharacterStyle style; CubeAnimator cube; public CubeAnimator Cube { get { if (cube == null) cube = GetComponentInChildren<CubeAnimator>(); return cube; } }
        public Transform hips;
        public Transform torso;
        public Transform head;
        public Transform armL;
        public Transform armR;
        public Transform elbowL;
        public Transform elbowR;
        public Transform legL;
        public Transform legR;
        public Transform kneeL;
        public Transform kneeR;
        public Transform handR;
        public Transform handL;
        public CharacterAnimator anim;
        public List<Renderer> renderers = new List<Renderer>();
        public List<Renderer> headRenderers = new List<Renderer>();
        public Renderer shirtRenderer;
        public Renderer pantsRenderer;
        public GameObject finger;
        /// <summary>The realistic body that hangs on this rig (NOMI City), or null for the box body.</summary>
        public NomiInsan human;
        public NomiDoll doll;

        public void SetVisible(bool v)
        {
            for (int i = 0; i < renderers.Count; i++) if (renderers[i] != null) renderers[i].enabled = v;
        }

        readonly Dictionary<Renderer, UnityEngine.Rendering.ShadowCastingMode> hidden = new Dictionary<Renderer, UnityEngine.Rendering.ShadowCastingMode>(); bool fp, fpArms; int fpCount;
        /// <summary>Seen from the own eyes: head, chest and arms only leave a shadow (the legs stay). withArms: only the head goes (phone in the hand).</summary>
        public void SetFirstPerson(bool first, bool withArms = false)
        {
            if (torso == null || head == null) return;
            int n = first ? torso.childCount + (handR != null ? handR.childCount * 100 : 0) + head.childCount * 10000 : 0;
            if (first == fp && withArms == fpArms && n == fpCount) return;
            fp = first; fpArms = withArms; fpCount = n;
            foreach (KeyValuePair<Renderer, UnityEngine.Rendering.ShadowCastingMode> k in hidden) if (k.Key != null) k.Key.shadowCastingMode = k.Value;
            hidden.Clear(); if (!first) return;
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                Transform t = r.transform; if (legL != null && t.IsChildOf(legL) || legR != null && t.IsChildOf(legR) || withArms && !t.IsChildOf(head)) { if (human == null || !t.IsChildOf(human.transform)) continue; }
                hidden[r] = r.shadowCastingMode; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            }
        }

        public void SetLayerRecursive(int layer)
        {
            Transform[] all = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++) all[i].gameObject.layer = layer;
        }

        public void SetShirt(Color c)
        {
            if (shirtRenderer != null) shirtRenderer.sharedMaterial = MaterialLibrary.Cloth(c); if (human != null) human.Tint("_Ust", c);
        }

        public void SetPants(Color c)
        {
            if (pantsRenderer != null) pantsRenderer.sharedMaterial = MaterialLibrary.Cloth(c); if (human != null) human.Tint("_Alt", c);
        }
    }

    public static class CharacterBuilder
    {
        public static CharacterStyle RandomStyle(System.Random rng, bool gang = false, bool police = false)
        {
            CharacterStyle s = new CharacterStyle();
            float skinTone = (float)rng.NextDouble();
            s.skin = Color.Lerp(new Color(0.95f, 0.76f, 0.62f), new Color(0.35f, 0.22f, 0.15f), skinTone);
            Color[] shirts = { new Color(0.9f, 0.9f, 0.86f), new Color(0.9f, 0.3f, 0.35f), new Color(0.25f, 0.6f, 0.9f), new Color(0.2f, 0.75f, 0.5f), new Color(0.95f, 0.7f, 0.25f), new Color(0.6f, 0.35f, 0.8f), new Color(0.15f, 0.15f, 0.2f) };
            s.shirt = shirts[rng.Next(shirts.Length)];
            s.pants = rng.NextDouble() > 0.5 ? new Color(0.13f, 0.16f, 0.22f) : new Color(0.35f, 0.38f, 0.45f);
            s.shoes = new Color(0.05f, 0.05f, 0.06f);
            s.hair = Color.Lerp(new Color(0.03f, 0.03f, 0.03f), new Color(0.45f, 0.28f, 0.12f), (float)rng.NextDouble());
            s.sunglasses = rng.NextDouble() < 0.3;
            s.hatOn = rng.NextDouble() < 0.22;
            s.hat = Color.HSVToRGB((float)rng.NextDouble(), 0.55f, 0.9f);
            s.female = rng.NextDouble() < 0.45;
            s.height = 0.92f + (float)rng.NextDouble() * 0.14f;
            System.Random v = new System.Random(rng.Next());
            s.hairStyle = v.Next(5);
            s.brows = v.Next(4);
            s.mouth = v.Next(3);
            if (s.female && s.mouth == 2) s.mouth = 1;
            s.beard = !s.female && v.NextDouble() < 0.25;
            s.shorts = v.NextDouble() < 0.3;
            s.stripe = v.NextDouble() < 0.3;
            s.stripeColor = Color.HSVToRGB((float)v.NextDouble(), 0.5f, 0.95f);
            s.backpack = v.NextDouble() < 0.15;
            float eye = (float)v.NextDouble();
            s.eyeColor = eye < 0.6f ? new Color(0.03f, 0.03f, 0.03f) : eye < 0.85f ? new Color(0.2f, 0.12f, 0.05f) : new Color(0.1f, 0.3f, 0.45f);
            if (rng.NextDouble() < 0.12) s.hair = new Color(0.85f, 0.75f, 0.5f);                    // blond
            Color[] pants = { new Color(0.13f, 0.16f, 0.22f), new Color(0.35f, 0.38f, 0.45f), new Color(0.55f, 0.48f, 0.35f), new Color(0.12f, 0.12f, 0.13f), new Color(0.2f, 0.3f, 0.5f) };
            s.pants = pants[v.Next(pants.Length)];
            Color[] shoes = { new Color(0.05f, 0.05f, 0.06f), new Color(0.92f, 0.92f, 0.9f), new Color(0.45f, 0.28f, 0.15f), new Color(0.8f, 0.2f, 0.2f) };
            s.shoes = shoes[v.Next(shoes.Length)];
            if (gang)
            {
                s.shirt = rng.NextDouble() < 0.5 ? new Color(0.75f, 0.1f, 0.12f) : new Color(0.12f, 0.12f, 0.14f);
                s.pants = new Color(0.14f, 0.14f, 0.16f);
                s.sunglasses = true;
            }
            if (police)
            {
                s.shirt = new Color(0.1f, 0.16f, 0.3f);
                s.pants = new Color(0.07f, 0.09f, 0.15f);
                s.hatOn = true; s.hat = new Color(0.08f, 0.1f, 0.18f);
                s.shorts = false; s.stripe = false; s.backpack = false; s.shoes = new Color(0.05f, 0.05f, 0.06f);
                s.sunglasses = rng.NextDouble() < 0.5;
            }
            return s;
        }

        public static CharacterRig Build(Transform parent, CharacterStyle style, bool withCollider = true, string name = "Character")
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localScale = Vector3.one * style.height;
            CharacterRig rig = root.AddComponent<CharacterRig>(); rig.style = style;
            rig.renderers.Clear();
            rig.headRenderers.Clear();

            Transform hips = new GameObject("Hips").transform; hips.SetParent(root.transform, false); hips.localPosition = new Vector3(0, 0.98f, 0); rig.hips = hips;
            Box(hips, "Pelvis", new Vector3(0, 0.02f, 0), new Vector3(0.34f, 0.24f, 0.24f), MaterialLibrary.Cloth(style.pants), rig);
            Transform torso = new GameObject("Torso").transform; torso.SetParent(hips, false); torso.localPosition = new Vector3(0, 0.16f, 0); rig.torso = torso;
            rig.shirtRenderer = Box(torso, "Shirt", new Vector3(0, 0.3f, 0), new Vector3(0.48f, 0.62f, 0.27f), MaterialLibrary.Cloth(style.shirt), rig);
            if (style.jacket)
            {
                Box(torso, "Jacket", new Vector3(0, 0.3f, 0.015f), new Vector3(0.52f, 0.64f, 0.29f), MaterialLibrary.Cloth(style.jacketColor), rig);
            }
            if (style.stripe && !style.jacket) Box(torso, "Stripe", new Vector3(0, 0.38f, 0), new Vector3(0.49f, 0.09f, 0.28f), MaterialLibrary.Cloth(style.stripeColor), rig);
            if (style.backpack)
            {
                Box(torso, "Backpack", new Vector3(0, 0.32f, -0.2f), new Vector3(0.36f, 0.42f, 0.14f), MaterialLibrary.Cloth(style.stripeColor * 0.6f), rig);
                Box(torso, "StrapL", new Vector3(-0.14f, 0.36f, 0.14f), new Vector3(0.04f, 0.5f, 0.02f), MaterialLibrary.Cloth(new Color(0.1f, 0.1f, 0.1f)), rig);
                Box(torso, "StrapR", new Vector3(0.14f, 0.36f, 0.14f), new Vector3(0.04f, 0.5f, 0.02f), MaterialLibrary.Cloth(new Color(0.1f, 0.1f, 0.1f)), rig);
            }
            Box(torso, "Belt", new Vector3(0, -0.02f, 0), new Vector3(0.4f, 0.08f, 0.26f), MaterialLibrary.Cloth(style.shoes), rig);
            Transform neck = new GameObject("Neck").transform; neck.SetParent(torso, false); neck.localPosition = new Vector3(0, 0.64f, 0);
            Box(neck, "NeckBox", new Vector3(0, 0.03f, 0), new Vector3(0.12f, 0.1f, 0.12f), MaterialLibrary.Skin(style.skin), rig);
            Transform head = new GameObject("Head").transform; head.SetParent(torso, false); head.localPosition = new Vector3(0, 0.64f, 0); rig.head = head;
            Renderer headSkin = Box(head, "HeadBox", new Vector3(0, 0.17f, 0), new Vector3(0.25f, 0.3f, 0.25f), MaterialLibrary.Skin(style.skin), rig);
            rig.renderers.Add(headSkin); rig.headRenderers.Add(headSkin);
            Material hairM = MaterialLibrary.Cloth(style.hair);
            switch (style.hatOn ? 0 : style.hairStyle)
            {
                case 1: Box(head, "Hair", new Vector3(0, 0.33f, 0.01f), new Vector3(0.27f, 0.14f, 0.27f), hairM, rig); Box(head, "Quiff", new Vector3(0, 0.38f, 0.08f), new Vector3(0.22f, 0.08f, 0.12f), hairM, rig); break;
                case 2: Box(head, "Hair", new Vector3(0, 0.315f, -0.01f), new Vector3(0.255f, 0.03f, 0.255f), hairM, rig); break;
                case 3: Box(head, "Hair", new Vector3(0, 0.34f, -0.01f), new Vector3(0.33f, 0.16f, 0.33f), hairM, rig); break;
                case 4: Box(head, "Hair", new Vector3(0, 0.3f, -0.005f), new Vector3(0.27f, 0.1f, 0.28f), hairM, rig); Box(head, "Part", new Vector3(-0.08f, 0.33f, 0.02f), new Vector3(0.12f, 0.06f, 0.24f), hairM, rig); break;
                default: Box(head, "Hair", new Vector3(0, 0.3f, -0.005f), new Vector3(0.27f, 0.1f, 0.28f), hairM, rig); break;
            }
            if (!style.hatOn && style.hairStyle != 2) Box(head, "HairBack", new Vector3(0, 0.22f, -0.12f), new Vector3(0.265f, 0.16f, 0.04f), hairM, rig);
            Material eyeM = MaterialLibrary.Cloth(style.eyeColor);
            Box(head, "EyeL", new Vector3(-0.06f, 0.18f, 0.128f), new Vector3(0.055f, 0.045f, 0.02f), eyeM, rig);
            Box(head, "EyeR", new Vector3(0.06f, 0.18f, 0.128f), new Vector3(0.055f, 0.045f, 0.02f), eyeM, rig);
            if (style.brows > 0)
            {
                float tilt = style.brows == 2 ? 14f : style.brows == 3 ? -10f : 0f;
                float by = style.brows == 3 ? 0.225f : 0.215f;
                Box(head, "BrowL", new Vector3(-0.06f, by, 0.129f), new Vector3(0.065f, 0.016f, 0.02f), hairM, rig).transform.localRotation = Quaternion.Euler(0f, 0f, -tilt);
                Box(head, "BrowR", new Vector3(0.06f, by, 0.129f), new Vector3(0.065f, 0.016f, 0.02f), hairM, rig).transform.localRotation = Quaternion.Euler(0f, 0f, tilt);
            }
            Material lipM = MaterialLibrary.Cloth(Color.Lerp(style.skin, new Color(0.45f, 0.15f, 0.15f), 0.55f));
            if (style.mouth == 1)
            {
                Box(head, "Mouth", new Vector3(0, 0.085f, 0.128f), new Vector3(0.08f, 0.018f, 0.02f), lipM, rig);
                Box(head, "SmileL", new Vector3(-0.045f, 0.093f, 0.128f), new Vector3(0.018f, 0.018f, 0.02f), lipM, rig);
                Box(head, "SmileR", new Vector3(0.045f, 0.093f, 0.128f), new Vector3(0.018f, 0.018f, 0.02f), lipM, rig);
            }
            else Box(head, "Mouth", new Vector3(0, 0.085f, 0.128f), new Vector3(0.07f, 0.016f, 0.02f), lipM, rig);
            if (style.mouth == 2) Box(head, "Moustache", new Vector3(0, 0.108f, 0.132f), new Vector3(0.11f, 0.025f, 0.02f), hairM, rig);
            if (style.beard)
            {
                Box(head, "Beard", new Vector3(0, 0.05f, 0.11f), new Vector3(0.24f, 0.08f, 0.06f), hairM, rig);
                Box(head, "BeardL", new Vector3(-0.115f, 0.1f, 0.06f), new Vector3(0.03f, 0.12f, 0.1f), hairM, rig);
                Box(head, "BeardR", new Vector3(0.115f, 0.1f, 0.06f), new Vector3(0.03f, 0.12f, 0.1f), hairM, rig);
            }
            Box(head, "Nose", new Vector3(0, 0.14f, 0.14f), new Vector3(0.04f, 0.06f, 0.04f), MaterialLibrary.Skin(style.skin), rig);
            if (style.sunglasses)
            {
                Box(head, "Shades", new Vector3(0, 0.19f, 0.135f), new Vector3(0.23f, 0.07f, 0.025f), MaterialLibrary.Cloth(new Color(0.02f, 0.02f, 0.03f)), rig);
            }
            if (style.hatOn)
            {
                Box(head, "HatBrim", new Vector3(0, 0.32f, 0.03f), new Vector3(0.34f, 0.04f, 0.36f), MaterialLibrary.Cloth(style.hat), rig);
                Box(head, "HatTop", new Vector3(0, 0.39f, 0), new Vector3(0.26f, 0.14f, 0.26f), MaterialLibrary.Cloth(style.hat), rig);
            }
            if (style.female)
            {
                Box(head, "HairLong", new Vector3(0, 0.18f, -0.13f), new Vector3(0.26f, 0.4f, 0.08f), MaterialLibrary.Cloth(style.hair), rig);
            }

            rig.armL = MakeArm(torso, -0.31f, 0.54f, style, rig, true);
            rig.armR = MakeArm(torso, 0.31f, 0.54f, style, rig, false);
            rig.legL = MakeLeg(hips, -0.15f, -0.02f, style, rig, true);
            rig.legR = MakeLeg(hips, 0.15f, -0.02f, style, rig, false);

            NomiInsan.Apply(rig);
            rig.anim = root.AddComponent<CharacterAnimator>();
            rig.anim.Init(rig);
            CubeAnimator.Attach(rig);   // Blender-made clips on top of the procedural layer
            if (withCollider)
            {
                CapsuleCollider cap = root.AddComponent<CapsuleCollider>();
                cap.center = new Vector3(0, 0.95f, 0);
                cap.height = 1.85f;
                cap.radius = 0.28f;
            }
            rig.SetLayerRecursive(root.layer);
            return rig;
        }

        static Transform MakeArm(Transform torso, float x, float y, CharacterStyle style, CharacterRig rig, bool left)
        {
            Transform shoulder = new GameObject(left ? "ArmL" : "ArmR").transform;
            shoulder.SetParent(torso, false);
            shoulder.localPosition = new Vector3(x, y, 0);
            Box(shoulder, "UpperArm", new Vector3(0, -0.19f, 0), new Vector3(0.13f, 0.38f, 0.16f), MaterialLibrary.Cloth(style.shirt), rig);
            Transform elbow = new GameObject("Elbow").transform; elbow.SetParent(shoulder, false); elbow.localPosition = new Vector3(0, -0.38f, 0);
            Box(elbow, "Forearm", new Vector3(0, -0.18f, 0), new Vector3(0.115f, 0.36f, 0.14f), MaterialLibrary.Skin(style.skin), rig);
            Transform hand = new GameObject(left ? "HandL" : "HandR").transform; hand.SetParent(elbow, false); hand.localPosition = new Vector3(0, -0.39f, 0);
            Box(hand, "HandBox", new Vector3(0, -0.04f, 0), new Vector3(0.13f, 0.14f, 0.16f), MaterialLibrary.Skin(style.skin), rig);
            if (left) { rig.elbowL = elbow; rig.handL = hand; }
            else
            {
                rig.elbowR = elbow; rig.handR = hand;
                // the middle finger: only visible while the rude gesture is shown (it points up when the arm is held forward)
                GameObject f = MeshFactory.Box(hand, "Finger", new Vector3(0, -0.07f, 0.13f), new Vector3(0.035f, 0.04f, 0.15f), MaterialLibrary.Skin(style.skin), false);
                Renderer fr = f.GetComponent<Renderer>();
                if (fr != null) rig.renderers.Add(fr);
                f.SetActive(false);
                rig.finger = f;
            }
            return shoulder;
        }

        static Transform MakeLeg(Transform hips, float x, float y, CharacterStyle style, CharacterRig rig, bool left)
        {
            Transform thigh = new GameObject(left ? "LegL" : "LegR").transform;
            thigh.SetParent(hips, false);
            thigh.localPosition = new Vector3(x, y, 0);
            Renderer r = Box(thigh, "Thigh", new Vector3(0, -0.24f, 0), new Vector3(0.18f, 0.46f, 0.2f), MaterialLibrary.Cloth(style.pants), rig);
            rig.pantsRenderer = r;
            Transform knee = new GameObject("Knee").transform; knee.SetParent(thigh, false); knee.localPosition = new Vector3(0, -0.47f, 0);
            Box(knee, "Shin", new Vector3(0, -0.22f, 0), new Vector3(0.16f, 0.44f, 0.18f), style.shorts ? MaterialLibrary.Skin(style.skin) : MaterialLibrary.Cloth(style.pants), rig);
            Box(knee, "Shoe", new Vector3(0, -0.48f, 0.05f), new Vector3(0.2f, 0.12f, 0.33f), MaterialLibrary.Cloth(style.shoes), rig);
            if (left) rig.kneeL = knee; else rig.kneeR = knee;
            return thigh;
        }

        static Renderer Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, CharacterRig rig)
        {
            GameObject go = MeshFactory.Box(parent, name, pos, size, mat, false);
            Renderer r = go.GetComponent<Renderer>();
            if (r != null) rig.renderers.Add(r);
            return r;
        }
    }

    public class CharacterAnimator : MonoBehaviour
    {
        /// <summary>Set by the mover each frame while in deep water: CubeAnimator then plays a front-crawl.</summary>
        public bool Swimming;
        public enum Gesture { None, Wave, Point, Talk, Drink, Shrug, Lean, Hurt, Aim, RifleReload, Shove, Panic }

        private CharacterRig rig;
        private float phase;
        private float speed;
        private bool grounded = true;
        private bool crouch;
        private bool aiming;
        private bool talking;
        private bool dead;
        private float gestureTimer;
        private bool seated, flip;
        private float seatLean, leanOut;
        private Gesture gesture;
        private Vector3 baseHips;
        private float breathe;
        private Transform lookTarget;
        private float air, idleLook, idleLookTimer, fall;
        private float seed;

        public void Init(CharacterRig r)
        {
            rig = r;
            baseHips = rig.hips.localPosition;
            seed = UnityEngine.Random.value * 10f;
        }

        public void SetMove(float s, bool g, bool c = false, bool a = false)
        {
            speed = s; grounded = g; crouch = c; aiming = a;
        }

        public float Speed { get { return speed; } }
        public bool Grounded { get { return grounded; } }
        public bool Crouching { get { return crouch; } }
        public bool Aiming { get { return aiming; } }
        public float SeatLean { get { return seatLean; } }
        public bool Seated { get { return seated; } }
        public bool Talking { get { return talking; } }
        public bool Flipping { get { return flip; } }
        public bool Dead { get { return dead || fall > 0.01f; } }
        public Gesture CurrentGesture { get { return gestureTimer > 0f ? gesture : Gesture.None; } }

        public void SetAiming(bool a) { aiming = a; }
        /// <summary>World direction the gun should point in while aiming (zero = the plain pose).</summary>
        public Vector3 AimDir;
        /// <summary>Sitting on a bike: hands on the handlebars.</summary>
        public bool Riding { get { return seated && seatLean > 1f; } }
        public void SetTalking(bool t) { talking = t; }
        public void SetLookTarget(Transform t) { lookTarget = t; }
        public Transform LookTarget { get { return lookTarget; } }
        public void SetDead(bool d) { dead = d; }
        public void SetSeated(bool s, float lean = 0f) { seated = s; seatLean = lean; }
        public void SetFlip(bool f) { flip = f; if (rig != null && rig.finger != null) rig.finger.SetActive(f); }
        public void SetLeanOut(float deg) { leanOut = deg; }

        public void PlayGesture(Gesture g, float duration = 1.4f)
        {
            gesture = g;
            gestureTimer = duration;
        }

        void Update()
        {
            if (rig == null) return;
            float dt = Time.deltaTime;
            if (dead)
            {
                // fall over smoothly instead of snapping into the pose
                if (fall < 1f)
                {
                    fall = Mathf.Min(1f, fall + dt * 3.2f);
                    float f = 1f - (1f - fall) * (1f - fall);
                    rig.hips.localRotation = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(80f, 0, 20f), f);
                    rig.hips.localPosition = Vector3.Lerp(baseHips, baseHips + Vector3.down * 0.55f, f);
                }
                return;
            }
            air = Mathf.MoveTowards(air, grounded || seated ? 0f : 1f, dt * 6f);
            breathe += dt * 1.6f;
            phase += dt * (2.4f + Mathf.Clamp(speed, 0f, 12f) * 1.35f);
            float move01 = Mathf.Clamp01(speed / 6.5f);
            float swing = Mathf.Sin(phase) * (10f + move01 * 32f);

            Vector3 hips = baseHips;
            if (crouch) hips.y -= 0.34f;
            hips.y += Mathf.Sin(breathe) * 0.008f;
            // step bounce: the body dips on each footfall, more when running
            hips.y -= Mathf.Abs(Mathf.Sin(phase)) * 0.045f * move01 * (1f - air);
            // idle weight shift from foot to foot
            hips.x += Mathf.Sin(breathe * 0.35f + seed) * 0.018f * (1f - move01);
            rig.hips.localPosition = Vector3.Lerp(rig.hips.localPosition, hips, dt * 9f);

            if (seated) { move01 = 0f; swing = 0f; hips.y -= 0.0f; }
            float legSwing = swing * move01;
            // in the air: knees up, legs together
            legSwing = Mathf.Lerp(legSwing, 0f, air);
            float thighBase = seated ? -82f : 0f;
            float kneeBase = seated ? 86f : 0f;
            rig.legL.localRotation = Quaternion.Slerp(rig.legL.localRotation, Quaternion.Euler(legSwing + thighBase, 0, seated ? -6f : 0f), dt * 14f);
            rig.legR.localRotation = Quaternion.Slerp(rig.legR.localRotation, Quaternion.Euler(-legSwing + thighBase, 0, seated ? 6f : 0f), dt * 14f);
            float kneeL = Mathf.Max(0, -Mathf.Sin(phase)) * 38f * move01 + (crouch ? 32f : 0f) + kneeBase + air * 55f;
            float kneeR = Mathf.Max(0, Mathf.Sin(phase)) * 38f * move01 + (crouch ? 32f : 0f) + kneeBase + air * 40f;
            if (air > 0.01f)
            {
                rig.legL.localRotation = Quaternion.Slerp(rig.legL.localRotation, Quaternion.Euler(-35f * air, 0, -4f), dt * 14f);
                rig.legR.localRotation = Quaternion.Slerp(rig.legR.localRotation, Quaternion.Euler(-20f * air, 0, 4f), dt * 14f);
            }
            rig.kneeL.localRotation = Quaternion.Slerp(rig.kneeL.localRotation, Quaternion.Euler(kneeL, 0, 0), dt * 12f);
            rig.kneeR.localRotation = Quaternion.Slerp(rig.kneeR.localRotation, Quaternion.Euler(kneeR, 0, 0), dt * 12f);

            Quaternion armLTarget;
            Quaternion armRTarget;
            if (aiming)
            {
                armLTarget = Quaternion.Euler(-68f, 12f, -8f);
                armRTarget = Quaternion.Euler(-74f, -12f, 8f);
            }
            else
            {
                armLTarget = Quaternion.Euler(-swing * move01, 0, -4f - air * 50f);
                armRTarget = Quaternion.Euler(swing * move01, 0, 4f + air * 50f);
            }
            if (seated && !aiming)
            {
                // hands on the handlebars / wheel
                float reach = seatLean > 20f ? -98f : seatLean > 1f ? -82f : -58f;   // leaning forward turns the arms down with the chest
                armLTarget = Quaternion.Euler(reach, 6f, -6f);
                armRTarget = Quaternion.Euler(reach, -6f, 6f);
            }
            if (flip)
            {
                // the middle finger: right arm straight out in front
                armRTarget = Quaternion.Euler(-96f, 0f, 4f);
            }
            if (talking && gesture == Gesture.None)
            {
                armRTarget = Quaternion.Euler(-38f + Mathf.Sin(phase * 2.1f) * 16f, -8f, 18f + Mathf.Cos(phase * 1.4f) * 9f);
            }

            if (gestureTimer > 0)
            {
                gestureTimer -= dt;
                float e = Mathf.Clamp01(gestureTimer);
                switch (gesture)
                {
                    case Gesture.Wave:
                        armRTarget = Quaternion.Euler(-110f, 0, -38f + Mathf.Sin(Time.time * 12f) * 22f);
                        break;
                    case Gesture.Point:
                        armRTarget = Quaternion.Euler(-82f, 0, -8f);
                        break;
                    case Gesture.Talk:
                        armRTarget = Quaternion.Euler(-45f + Mathf.Sin(Time.time * 6f) * 12f, 0, 20f);
                        armLTarget = Quaternion.Euler(-28f + Mathf.Cos(Time.time * 5f) * 9f, 0, -14f);
                        break;
                    case Gesture.Drink:
                        armRTarget = Quaternion.Euler(-115f, 0, -18f);
                        break;
                    case Gesture.Shrug:
                        armLTarget = Quaternion.Euler(-30f, 0, -52f);
                        armRTarget = Quaternion.Euler(-30f, 0, 52f);
                        break;
                    case Gesture.Lean:
                        rig.torso.localRotation = Quaternion.Slerp(rig.torso.localRotation, Quaternion.Euler(8f, 0, 0), dt * 4f);
                        break;
                    case Gesture.Hurt:
                        rig.torso.localRotation = Quaternion.Slerp(rig.torso.localRotation, Quaternion.Euler(-12f, 0, 0), dt * 8f);
                        break;
                    case Gesture.Aim:
                        armLTarget = Quaternion.Euler(-72f, 12f, -8f);
                        armRTarget = Quaternion.Euler(-78f, -12f, 8f);
                        break;
                    case Gesture.Shove:
                        // grab and heave: both arms reach out and the body leans in
                        armLTarget = Quaternion.Euler(-88f, 6f, -12f);
                        armRTarget = Quaternion.Euler(-96f + Mathf.Sin(Time.time * 18f) * 6f, -6f, 12f);
                        rig.torso.localRotation = Quaternion.Slerp(rig.torso.localRotation, Quaternion.Euler(16f, 0, 0), dt * 12f);
                        break;
                    case Gesture.Panic:
                        armLTarget = Quaternion.Euler(-150f + Mathf.Sin(Time.time * 16f) * 18f, 0, -20f);
                        armRTarget = Quaternion.Euler(-150f + Mathf.Cos(Time.time * 16f) * 18f, 0, 20f);
                        break;
                    case Gesture.RifleReload:
                        // Magazine swap: support hand pulls down and back up while the weapon hand holds.
                        armLTarget = Quaternion.Euler(-50f + Mathf.Sin(Time.time * 10f) * 18f, 18f, -22f);
                        armRTarget = Quaternion.Euler(-62f, -8f, 6f);
                        break;
                }
                if (gestureTimer <= 0) gesture = Gesture.None;
            }
            else if (!talking)
            {
                rig.torso.localRotation = Quaternion.Slerp(rig.torso.localRotation, Quaternion.Euler(0, 0, 0), dt * 6f);
            }

            rig.armL.localRotation = Quaternion.Slerp(rig.armL.localRotation, armLTarget, dt * 10f);
            rig.armR.localRotation = Quaternion.Slerp(rig.armR.localRotation, armRTarget, dt * 10f);
            rig.elbowL.localRotation = Quaternion.Slerp(rig.elbowL.localRotation, Quaternion.Euler(aiming ? -25f : -12f, 0, 0), dt * 10f);
            rig.elbowR.localRotation = Quaternion.Slerp(rig.elbowR.localRotation, Quaternion.Euler(flip ? 0f : aiming ? -15f : -8f, 0, 0), dt * 10f);

            if (lookTarget != null)
            {
                Vector3 dir = lookTarget.position - rig.head.position;
                Quaternion look = Quaternion.LookRotation(dir, Vector3.up);
                Vector3 e = look.eulerAngles;
                float yaw = Mathf.DeltaAngle(rig.torso.eulerAngles.y, e.y);
                rig.head.localRotation = Quaternion.Slerp(rig.head.localRotation, Quaternion.Euler(0, Mathf.Clamp(yaw, -55f, 55f), 0), dt * 6f);
            }
            else
            {
                // standing still, people glance around now and then
                idleLookTimer -= dt;
                if (idleLookTimer <= 0f) { idleLookTimer = 2.5f + UnityEngine.Random.value * 4f; idleLook = move01 < 0.1f && UnityEngine.Random.value < 0.6f ? UnityEngine.Random.Range(-40f, 40f) : 0f; }
                float look = move01 < 0.1f ? idleLook : 0f;
                rig.head.localRotation = Quaternion.Slerp(rig.head.localRotation, Quaternion.Euler(0, look, 0), dt * 3f);
            }

            // running leans forward and twists the shoulders against the hips
            float lean = crouch ? 12f : seatLean + move01 * move01 * 9f;
            float twist = Mathf.Sin(phase) * move01 * 7f;
            rig.torso.localRotation = Quaternion.Slerp(rig.torso.localRotation, Quaternion.Euler(lean, twist, Mathf.Sin(phase) * move01 * 3f + leanOut), dt * 8f);
        }

        /// <summary>Undo DeathPose (a knocked-down character gets back on their feet).</summary>
        public void Recover()
        {
            dead = false;
            fall = 0f;
            if (rig != null)
            {
                rig.hips.localRotation = Quaternion.identity;
                rig.hips.localPosition = baseHips;
            }
        }

        public void DeathPose()
        {
            dead = true;
            fall = 0f;   // Update() animates the fall
            if (rig != null && !enabled)
            {
                rig.hips.localRotation = Quaternion.Euler(80f, 0, 20f);
                rig.hips.localPosition = baseHips + Vector3.down * 0.55f;
                fall = 1f;
            }
        }
    }
}
