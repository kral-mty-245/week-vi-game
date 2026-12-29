using UnityEngine;

namespace ViceCity
{
    /// <summary>The people of the quarter: aunties with headscarves, white-haired shopkeepers, children in football shirts.</summary>
    public static class Folk
    {
        static Color C(float r, float g, float b) { return new Color(r, g, b); }
        static Material Cloth(Color c) { return MaterialLibrary.Cloth(c); }
        static GameObject Piece(CharacterRig rig, Transform t, string n, Vector3 p, Vector3 s, Color c)
        {
            if (rig.human != null) return null;   // the real bodies have their own clothes
            GameObject g = MeshFactory.Box(t, n, p, s, Cloth(c), false);
            Renderer r = g.GetComponent<Renderer>(); if (r != null) rig.renderers.Add(r);
            g.layer = rig.gameObject.layer; return g;
        }

        static readonly Color[] Scarf = { new Color(0.75f, 0.22f, 0.28f), new Color(0.2f, 0.42f, 0.62f), new Color(0.86f, 0.74f, 0.5f), new Color(0.45f, 0.28f, 0.5f), new Color(0.25f, 0.5f, 0.38f), new Color(0.88f, 0.86f, 0.82f) };
        static readonly Color[] Knit = { new Color(0.42f, 0.2f, 0.26f), new Color(0.22f, 0.32f, 0.42f), new Color(0.5f, 0.42f, 0.3f), new Color(0.3f, 0.4f, 0.32f), new Color(0.48f, 0.34f, 0.5f) };

        public static CharacterRig Teyze(Transform parent, int seed)
        {
            System.Random r = new System.Random(seed);
            CharacterStyle s = new CharacterStyle
            {
                skin = C(0.92f, 0.74f, 0.62f), shirt = C(0.85f, 0.82f, 0.76f), pants = C(0.2f, 0.18f, 0.22f), shoes = C(0.35f, 0.2f, 0.16f), hair = C(0.8f, 0.8f, 0.8f),
                height = 0.88f + (float)r.NextDouble() * 0.05f, female = false, jacket = true, jacketColor = Knit[r.Next(Knit.Length)], brows = 1, mouth = 1, eyeColor = C(0.12f, 0.08f, 0.05f)
            };
            CharacterRig rig = CharacterBuilder.Build(parent, s, false, "Teyze");
            Color k = Scarf[r.Next(Scarf.Length)], d = k * 0.8f; d.a = 1f;
            Piece(rig, rig.head, "ScarfTop", new Vector3(0f, 0.325f, -0.015f), new Vector3(0.31f, 0.09f, 0.31f), k);
            Piece(rig, rig.head, "ScarfBack", new Vector3(0f, 0.12f, -0.14f), new Vector3(0.31f, 0.42f, 0.07f), k);
            for (int q = -1; q <= 1; q += 2) Piece(rig, rig.head, "ScarfSide", new Vector3(q * 0.145f, 0.14f, -0.02f), new Vector3(0.04f, 0.36f, 0.26f), k);
            Piece(rig, rig.head, "ScarfChin", new Vector3(0f, -0.02f, 0.06f), new Vector3(0.28f, 0.06f, 0.18f), d);
            Piece(rig, rig.torso, "ScarfTail", new Vector3(0f, 0.5f, 0.165f), new Vector3(0.26f, 0.16f, 0.03f), d);
            if (r.Next(2) == 0) Glasses(rig, C(0.25f, 0.2f, 0.18f));
            // a wide skirt over the lap
            for (int q = -1; q <= 1; q += 2) Piece(rig, q < 0 ? rig.legL : rig.legR, "Skirt", new Vector3(q * -0.02f, -0.24f, 0f), new Vector3(0.25f, 0.5f, 0.26f), s.pants);
            return rig;
        }

        static void Glasses(CharacterRig rig, Color c)
        {
            for (int q = -1; q <= 1; q += 2)
            {
                Piece(rig, rig.head, "Rim", new Vector3(q * 0.062f, 0.215f, 0.142f), new Vector3(0.085f, 0.01f, 0.01f), c); Piece(rig, rig.head, "Rim", new Vector3(q * 0.062f, 0.147f, 0.142f), new Vector3(0.085f, 0.01f, 0.01f), c);
                Piece(rig, rig.head, "Rim", new Vector3(q * 0.1f, 0.18f, 0.142f), new Vector3(0.01f, 0.07f, 0.01f), c); Piece(rig, rig.head, "Temple", new Vector3(q * 0.13f, 0.195f, 0.07f), new Vector3(0.01f, 0.012f, 0.14f), c);
            }
            Piece(rig, rig.head, "Bridge", new Vector3(0f, 0.19f, 0.145f), new Vector3(0.04f, 0.01f, 0.01f), c);
        }

        /// <summary>An old gentleman; apron = the shopkeeper's (clear = none).</summary>
        public static CharacterRig Amca(Transform parent, int seed, Color apron, bool cap)
        {
            System.Random r = new System.Random(seed);
            Color[] shirts = { C(0.88f, 0.88f, 0.84f), C(0.6f, 0.7f, 0.8f), C(0.72f, 0.62f, 0.5f), C(0.55f, 0.62f, 0.5f) };
            CharacterStyle s = new CharacterStyle
            {
                skin = C(0.9f, 0.7f, 0.57f), shirt = shirts[r.Next(shirts.Length)], pants = C(0.24f, 0.22f, 0.22f), shoes = C(0.12f, 0.08f, 0.06f), hair = C(0.86f, 0.86f, 0.85f), height = 0.94f + (float)r.NextDouble() * 0.06f,
                hatOn = cap, hat = C(0.36f, 0.34f, 0.32f), brows = 1, mouth = 2, hairStyle = r.Next(2) == 0 ? 2 : 4, beard = r.Next(3) == 0, eyeColor = C(0.12f, 0.08f, 0.05f),
                jacket = apron.a < 0.5f, jacketColor = Knit[r.Next(Knit.Length)]
            };
            CharacterRig rig = CharacterBuilder.Build(parent, s, false, "Amca");
            Glasses(rig, C(0.2f, 0.18f, 0.16f));
            Piece(rig, rig.head, "Smile", new Vector3(-0.045f, 0.088f, 0.13f), new Vector3(0.018f, 0.016f, 0.018f), C(0.6f, 0.35f, 0.3f)); Piece(rig, rig.head, "Smile", new Vector3(0.045f, 0.088f, 0.13f), new Vector3(0.018f, 0.016f, 0.018f), C(0.6f, 0.35f, 0.3f));
            if (apron.a > 0.5f)
            {
                Piece(rig, rig.torso, "Apron", new Vector3(0f, 0.22f, 0.145f), new Vector3(0.4f, 0.52f, 0.02f), apron); Piece(rig, rig.hips, "ApronSkirt", new Vector3(0f, -0.16f, 0.135f), new Vector3(0.42f, 0.36f, 0.02f), apron);
                for (int q = -1; q <= 1; q += 2) Piece(rig, rig.torso, "Strap", new Vector3(q * 0.15f, 0.53f, 0.142f), new Vector3(0.04f, 0.16f, 0.02f), apron);
            }
            return rig;
        }

        public static CharacterRig Child(Transform parent, int seed, Color jersey)
        {
            System.Random r = new System.Random(seed);
            Color[] hair = { C(0.08f, 0.06f, 0.05f), C(0.2f, 0.12f, 0.07f), C(0.4f, 0.27f, 0.14f) };
            CharacterStyle s = new CharacterStyle
            {
                skin = Color.Lerp(C(0.95f, 0.77f, 0.64f), C(0.75f, 0.54f, 0.42f), (float)r.NextDouble()), shirt = jersey, pants = C(0.95f, 0.95f, 0.95f), shoes = r.Next(2) == 0 ? C(0.95f, 0.4f, 0.1f) : C(0.1f, 0.1f, 0.12f),
                hair = hair[r.Next(hair.Length)], hairStyle = r.Next(5), shorts = true, stripe = true, stripeColor = C(0.97f, 0.97f, 0.97f), height = 0.72f + (float)r.NextDouble() * 0.06f, brows = 1, mouth = 1, eyeColor = C(0.1f, 0.07f, 0.05f)
            };
            return CharacterBuilder.Build(parent, s, false, "Cocuk");
        }

        /// <summary>A slim waisted tea glass on its saucer.</summary>
        public static GameObject TeaGlass(Transform parent, Vector3 p)
        {
            GameObject g = new GameObject("Tea"); g.transform.SetParent(parent, false); g.transform.localPosition = p;
            Cyl(g.transform, new Vector3(0f, 0.006f, 0f), 0.06f, 0.006f, C(0.95f, 0.95f, 0.95f)); Cyl(g.transform, new Vector3(0f, 0.045f, 0f), 0.026f, 0.035f, C(0.62f, 0.16f, 0.05f)); Cyl(g.transform, new Vector3(0f, 0.09f, 0f), 0.03f, 0.012f, C(0.75f, 0.28f, 0.1f));
            return g;
        }
        public static GameObject Cyl(Transform parent, Vector3 p, float rad, float half, Color c, string name = "Cyl")
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Object.Destroy(g.GetComponent<Collider>()); g.name = name;
            g.transform.SetParent(parent, false); g.transform.localPosition = p; g.transform.localScale = new Vector3(rad * 2f, half, rad * 2f); g.GetComponent<Renderer>().sharedMaterial = Cloth(c); return g;
        }
        public static GameObject Ball(Transform parent, Vector3 p, Vector3 size, Color c, string name = "Ball")
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.Destroy(g.GetComponent<Collider>()); g.name = name;
            g.transform.SetParent(parent, false); g.transform.localPosition = p; g.transform.localScale = size; g.GetComponent<Renderer>().sharedMaterial = Cloth(c); return g;
        }
    }
}
