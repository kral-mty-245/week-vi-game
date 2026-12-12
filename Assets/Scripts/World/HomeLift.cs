using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 5.0: the apartment's real lift. A cabin that travels between the lobby and the 5th floor with the player standing
    /// in it: sliding doors on the cabin and on each landing, a lit panel, a mirror and a floor display.
    /// </summary>
    public class HomeLift : MonoBehaviour
    {
        public const float DoorW = 1.9f, DoorH = 2.3f;
        const float W = 2.3f, D = 2.2f, H = 2.45f, Ride = 5f;

        Transform cabin;
        readonly Transform[,] landing = new Transform[2, 2];
        readonly Transform[] cabDoor = new Transform[2];
        readonly TextMesh[] display = new TextMesh[3];
        Renderer[] buttons = new Renderer[2];
        Vector3 bottom; float rise;
        int floor, target; float open, t, hold;
        bool moving;

        /// <summary>origin: the middle of the door opening on the outer face of the lobby's back wall.</summary>
        public void Build(Vector3 origin, float height)
        {
            bottom = origin; rise = height;
            Material steel = MaterialLibrary.CarPaint(new Color(0.62f, 0.64f, 0.67f)), dark = MaterialLibrary.CarPaint(new Color(0.16f, 0.16f, 0.18f));
            Material wood = MaterialLibrary.Cloth(new Color(0.45f, 0.3f, 0.2f)), floorM = MaterialLibrary.Cloth(new Color(0.25f, 0.25f, 0.28f));
            for (int f = 0; f < 2; f++)
            {
                Vector3 o = origin + Vector3.up * (f * rise);
                // frame round the opening, on the room side (the wall is 0.3 thick)
                for (int s = -1; s <= 1; s += 2) MeshFactory.Box(transform, "LiftJamb", o + new Vector3(s * (DoorW * 0.5f + 0.06f), DoorH * 0.5f, -0.17f), new Vector3(0.12f, DoorH, 0.4f), dark, true);
                MeshFactory.Box(transform, "LiftLintel", o + new Vector3(0f, DoorH + 0.06f, -0.17f), new Vector3(DoorW + 0.24f, 0.12f, 0.4f), dark, true);
                MeshFactory.Box(transform, "LiftSill", o + new Vector3(0f, -0.045f, 0.06f), new Vector3(DoorW, 0.1f, 0.4f), dark, true);
                for (int k = 0; k < 2; k++) landing[f, k] = Leaf(transform, o, k, 0.02f, steel);
                MeshFactory.Box(transform, "CallPlate", o + new Vector3(DoorW * 0.5f + 0.38f, 1.15f, -0.32f), new Vector3(0.16f, 0.32f, 0.03f), steel);
                MeshFactory.Box(transform, "CallButton", o + new Vector3(DoorW * 0.5f + 0.38f, 1.15f, -0.345f), new Vector3(0.07f, 0.07f, 0.03f), MaterialLibrary.Neon(new Color(1f, 0.7f, 0.2f), "liftbtn"));
                display[f] = Sign(transform, o + new Vector3(0f, DoorH + 0.32f, -0.36f), 0f);
            }
            cabin = new GameObject("Cabin").transform;
            cabin.SetParent(transform, false);
            cabin.position = origin + new Vector3(0f, 0f, 0.3f);
            Rigidbody rb = cabin.gameObject.AddComponent<Rigidbody>(); rb.isKinematic = true;
            MeshFactory.Box(cabin, "Floor", new Vector3(0f, -0.06f, D * 0.5f), new Vector3(W, 0.12f, D), floorM, true);
            MeshFactory.Box(cabin, "Ceiling", new Vector3(0f, H + 0.05f, D * 0.5f), new Vector3(W, 0.1f, D), steel, true);
            MeshFactory.Box(cabin, "Back", new Vector3(0f, H * 0.5f, D), new Vector3(W, H, 0.08f), wood, true);
            MeshFactory.Box(cabin, "Mirror", new Vector3(0f, 1.5f, D - 0.05f), new Vector3(W - 0.5f, 1.4f, 0.02f), MaterialLibrary.Glass("LiftMirror", new Color(0.75f, 0.82f, 0.88f, 0.95f), 0.98f));
            for (int s = -1; s <= 1; s += 2)
            {
                MeshFactory.Box(cabin, "Side", new Vector3(s * W * 0.5f, H * 0.5f, D * 0.5f), new Vector3(0.08f, H, D), wood, true);
                MeshFactory.Box(cabin, "Rail", new Vector3(s * (W * 0.5f - 0.1f), 0.95f, D * 0.5f), new Vector3(0.05f, 0.06f, D - 0.5f), steel);
                MeshFactory.Box(cabin, "Post", new Vector3(s * (DoorW * 0.5f + 0.1f), H * 0.5f, 0.04f), new Vector3(0.2f, H, 0.08f), steel, true);
            }
            MeshFactory.Box(cabin, "Top", new Vector3(0f, (DoorH + H) * 0.5f, 0.04f), new Vector3(DoorW, H - DoorH, 0.08f), steel);
            MeshFactory.Box(cabin, "Light", new Vector3(0f, H - 0.01f, D * 0.5f), new Vector3(1.1f, 0.03f, 1.1f), MaterialLibrary.Neon(new Color(1f, 0.96f, 0.88f), "liftlight"));
            MeshFactory.Box(cabin, "Panel", new Vector3(W * 0.5f - 0.06f, 1.25f, 0.45f), new Vector3(0.04f, 0.6f, 0.26f), steel);
            for (int f = 0; f < 2; f++) buttons[f] = MeshFactory.Box(cabin, "Btn" + f, new Vector3(W * 0.5f - 0.085f, 1.15f + f * 0.2f, 0.45f), new Vector3(0.03f, 0.09f, 0.09f), MaterialLibrary.Neon(new Color(0.9f, 0.9f, 0.85f), "liftoff")).GetComponent<Renderer>();
            for (int k = 0; k < 2; k++) cabDoor[k] = Leaf(cabin, cabin.position, k, 0.0f, steel);
            display[2] = Sign(cabin, cabin.position + new Vector3(0f, DoorH + 0.08f, 0.1f), 180f);
            display[2].transform.localScale *= 0.5f;
            GameObject lg = new GameObject("CabinLight");
            lg.transform.SetParent(cabin, false); lg.transform.localPosition = new Vector3(0f, H - 0.3f, D * 0.5f);
            Light l = lg.AddComponent<Light>(); l.type = LightType.Point; l.range = 5f; l.intensity = 1.8f; l.color = new Color(1f, 0.95f, 0.85f);
            Show();
        }

        Transform Leaf(Transform parent, Vector3 o, int k, float z, Material m)
        {
            Transform h = new GameObject("LiftLeaf" + k).transform;
            h.SetParent(parent, false);
            h.position = o + new Vector3(0f, 0f, z);
            float s = k == 0 ? -1f : 1f;
            GameObject g = MeshFactory.Box(h, "Leaf", new Vector3(s * DoorW * 0.25f, DoorH * 0.5f, 0f), new Vector3(DoorW * 0.5f - 0.005f, DoorH, 0.05f), m, true);
            MeshFactory.Box(h, "Seam", new Vector3(s * 0.02f, DoorH * 0.5f, -0.03f), new Vector3(0.02f, DoorH, 0.01f), MaterialLibrary.Plastic);
            return h;
        }

        static TextMesh Sign(Transform parent, Vector3 pos, float yaw)
        {
            GameObject g = MeshFactory.NeonSign(parent, "LiftDisplay", "Z", new Color(1f, 0.55f, 0.15f), Vector3.zero, 0.5f, 0.3f, yaw);
            g.transform.position = pos;
            return g.GetComponentInChildren<TextMesh>();
        }

        bool InCabin(Vector3 p)
        {
            Vector3 l = p - cabin.position;
            return Mathf.Abs(l.x) < W * 0.5f && l.z > 0.05f && l.z < D && l.y > -0.6f && l.y < 1.5f;
        }

        /// <summary>Where the player stands at a landing (0 lobby, 1 fifth floor), or -1.</summary>
        int AtLanding(Vector3 p)
        {
            for (int f = 0; f < 2; f++)
            {
                Vector3 l = p - (bottom + Vector3.up * (f * rise));
                if (Mathf.Abs(l.x) < 1.9f && l.z < 0.35f && l.z > -2.6f && Mathf.Abs(l.y) < 2f) return f;
            }
            return -1;
        }

        public string Prompt(Vector3 p, bool e)
        {
            if (moving) return InCabin(p) ? "" : null;
            if (InCabin(p))
            {
                int to = 1 - floor;
                if (e) { Go(to); return ""; }
                return to == 1 ? "[E]  5. kat" : "[E]  Zemin kat  ·  lobi";
            }
            int f = AtLanding(p);
            if (f < 0) return null;
            if (f == floor) return "Asansör burada  ·  bin";
            if (e) { Go(f); return ""; }
            return "[E]  Asansörü çağır";
        }

        public void Go(int f)
        {
            if (moving || f == floor) return;
            target = f; moving = true; t = 0f;
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Click, 0.6f);
            Show();
        }

        void Show()
        {
            string s = (moving ? (target == 1 ? "▲ " : "▼ ") : "") + (cabin.position.y - bottom.y < 1f ? "Z" : Mathf.Clamp(Mathf.RoundToInt(1f + (cabin.position.y - bottom.y) / rise * 4f), 1, 5).ToString());
            foreach (TextMesh d in display) if (d != null && d.text != s) d.text = s;
            for (int f = 0; f < 2; f++) buttons[f].sharedMaterial = (moving ? target : floor) == f ? MaterialLibrary.Neon(new Color(1f, 0.55f, 0.15f), "lifton") : MaterialLibrary.Neon(new Color(0.9f, 0.9f, 0.85f), "liftoff");
        }

        void Update()
        {
            PlayerController pl = GameManager.I != null ? GameManager.I.Player : null;
            if (pl == null || cabin == null) return;
            Vector3 p = pl.transform.position;
            if ((p - cabin.position).sqrMagnitude > 3600f) return;
            bool riding = InCabin(p);
            bool want = !moving && (riding || AtLanding(p) == floor);
            hold = want ? 1.2f : hold - Time.deltaTime;
            float before = open;
            open = Mathf.MoveTowards(open, !moving && hold > 0f ? 1f : 0f, Time.deltaTime * 1.5f);
            if (before <= 0f && open > 0f && AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Pickup, 0.35f, 0.75f);
            for (int k = 0; k < 2; k++)
            {
                float off = (k == 0 ? -1f : 1f) * Mathf.SmoothStep(0f, 1f, open) * DoorW * 0.49f;
                Slide(cabDoor[k], off);
                for (int f = 0; f < 2; f++) Slide(landing[f, k], f == floor && !(moving && t > 0f) ? off : 0f);
            }
            if (!moving || open > 0f) return;
            t = Mathf.Min(1f, t + Time.deltaTime / Ride);
            float y = bottom.y + Mathf.Lerp(floor * rise, target * rise, Mathf.SmoothStep(0f, 1f, t));
            float dy = y - cabin.position.y;
            cabin.position += new Vector3(0f, dy, 0f);
            if (riding)
            {
                // the passenger and the view travel with the cabin
                CharacterController cc = pl.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                Vector3 np = pl.transform.position + new Vector3(0f, dy, 0f);
                if (np.y < cabin.position.y + 0.02f) np.y = cabin.position.y + 0.02f;
                pl.transform.position = np;
                if (cc != null) cc.enabled = true;
                if (pl.Cam != null) pl.Cam.PortalShift(Matrix4x4.Translate(new Vector3(0f, dy, 0f)));
            }
            Physics.SyncTransforms();
            if (t >= 1f)
            {
                floor = target; moving = false; hold = 1.5f;
                if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Phone, 0.35f, 1.8f);
            }
            Show();
        }

        static void Slide(Transform leaf, float off)
        {
            Vector3 p = leaf.localPosition;
            float x = off + (leaf.parent.name == "Cabin" ? 0f : Base(leaf));
            if (Mathf.Abs(p.x - x) > 0.0005f) leaf.localPosition = new Vector3(x, p.y, p.z);
        }
        static float Base(Transform leaf) { return leaf.parent.GetComponent<HomeLift>().bottom.x - leaf.parent.position.x; }
    }
}
