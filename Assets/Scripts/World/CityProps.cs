using UnityEngine;

namespace ViceCity
{
    /// <summary>Extra street furniture: dumpsters, road signs, parking meters, mailboxes, beach gear.</summary>
    public static class CityProps
    {
        static GameObject Text(Transform parent, string text, Color color, Vector3 localPos, Vector2 target)
        {
            if (string.IsNullOrEmpty(text) || UITheme.Display == null) return null;
            GameObject tg = new GameObject("Text");
            tg.transform.SetParent(parent, false);
            tg.transform.localPosition = localPos;
            TextMesh tm = tg.AddComponent<TextMesh>();
            tm.font = UITheme.Display;
            tm.fontSize = 96;
            tm.characterSize = 1f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            tm.text = text;
            MeshRenderer mr = tg.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = MeshFactory.SignTextMaterial(tm.font);
            WorldTextFit fit = tg.AddComponent<WorldTextFit>();
            fit.Target = target;
            return tg;
        }

        public static GameObject Dumpster(Transform parent, Vector3 pos, float rotY, int seed)
        {
            System.Random r = new System.Random(seed);
            Color[] cols = { new Color(0.1f, 0.36f, 0.2f), new Color(0.14f, 0.24f, 0.5f), new Color(0.34f, 0.35f, 0.37f), new Color(0.45f, 0.1f, 0.1f) };
            Material body = MaterialLibrary.Cloth(cols[r.Next(cols.Length)]);
            GameObject root = MeshFactory.Empty(parent, "Dumpster", pos);
            root.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
            MeshFactory.Box(root.transform, "Body", new Vector3(0f, 0.72f, 0f), new Vector3(2.1f, 1.05f, 1.1f), body, true);
            MeshFactory.Box(root.transform, "Rim", new Vector3(0f, 1.27f, 0f), new Vector3(2.2f, 0.07f, 1.2f), MaterialLibrary.Metal);
            GameObject lidL = MeshFactory.Box(root.transform, "LidL", new Vector3(-0.55f, 1.4f, -0.05f), new Vector3(1.0f, 0.06f, 1.15f), MaterialLibrary.Plastic);
            lidL.transform.localRotation = Quaternion.Euler(0f, 0f, 16f);
            GameObject lidR = MeshFactory.Box(root.transform, "LidR", new Vector3(0.55f, 1.34f, -0.05f), new Vector3(1.0f, 0.06f, 1.15f), MaterialLibrary.Plastic);
            lidR.transform.localRotation = Quaternion.Euler(0f, 0f, -4f);
            MeshFactory.Box(root.transform, "FootL", new Vector3(-0.85f, 0.12f, 0.4f), new Vector3(0.14f, 0.24f, 0.14f), MaterialLibrary.Rubber);
            MeshFactory.Box(root.transform, "FootR", new Vector3(0.85f, 0.12f, 0.4f), new Vector3(0.14f, 0.24f, 0.14f), MaterialLibrary.Rubber);
            for (int i = 0; i < 3; i++)   // rubbish bags next to it
            {
                Color bag = i == 0 ? new Color(0.05f, 0.05f, 0.06f) : new Color(0.2f + (float)r.NextDouble() * 0.2f, 0.2f, 0.22f);
                MeshFactory.Sphere(root.transform, "Bag", new Vector3(-1.5f + i * 0.45f, 0.22f, -0.8f + (float)r.NextDouble() * 0.3f), new Vector3(0.5f, 0.42f, 0.5f), MaterialLibrary.Cloth(bag));
            }
            ModelLibrary.DressProp(root, "dumpster", new Vector3(2.2f, 1.5f, 1.2f), 180f, 0.015f, Vector3.zero, 1);
            return root;
        }

        /// <summary>kind 0 = STOP, 1 = speed limit, 2 = street names, 3 = parking. The plate faces -Z at rotY 0.</summary>
        public static GameObject RoadSign(Transform parent, Vector3 pos, float rotY, int kind, string text, string text2 = null)
        {
            GameObject root = MeshFactory.Empty(parent, "RoadSign", pos);
            root.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
            MeshFactory.Cylinder(root.transform, "Pole", new Vector3(0f, 1.4f, 0f), 0.045f, 2.8f, MaterialLibrary.Metal, 6, true);
            if (kind == 0)
            {
                GameObject oct = MeshFactory.Cylinder(root.transform, "Stop", new Vector3(0f, 2.55f, -0.07f), 0.4f, 0.04f, MaterialLibrary.Cloth(new Color(0.8f, 0.05f, 0.06f)), 8);
                oct.transform.localRotation = Quaternion.Euler(90f, 22.5f, 0f);
                Text(root.transform, "DUR", Color.white, new Vector3(0f, 2.55f, -0.1f), new Vector2(0.5f, 0.2f));
            }
            else if (kind == 1)
            {
                GameObject ring = MeshFactory.Cylinder(root.transform, "Ring", new Vector3(0f, 2.5f, -0.06f), 0.4f, 0.04f, MaterialLibrary.Cloth(new Color(0.82f, 0.06f, 0.08f)), 18);
                ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                GameObject face = MeshFactory.Cylinder(root.transform, "Face", new Vector3(0f, 2.5f, -0.085f), 0.31f, 0.04f, MaterialLibrary.Cloth(new Color(0.96f, 0.96f, 0.94f)), 18);
                face.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                Text(root.transform, string.IsNullOrEmpty(text) ? "50" : text, new Color(0.05f, 0.05f, 0.06f), new Vector3(0f, 2.5f, -0.11f), new Vector2(0.4f, 0.26f));
            }
            else if (kind == 2)
            {
                MeshFactory.Box(root.transform, "Plate", new Vector3(0f, 2.62f, -0.05f), new Vector3(1.5f, 0.3f, 0.05f), MaterialLibrary.Cloth(new Color(0.05f, 0.42f, 0.22f)));
                Text(root.transform, text, Color.white, new Vector3(0f, 2.62f, -0.09f), new Vector2(1.38f, 0.22f));
                if (!string.IsNullOrEmpty(text2))
                {
                    GameObject p2 = MeshFactory.Empty(root.transform, "Plate2", new Vector3(0f, 2.28f, 0f));
                    p2.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    MeshFactory.Box(p2.transform, "Plate", new Vector3(0f, 0f, -0.05f), new Vector3(1.5f, 0.3f, 0.05f), MaterialLibrary.Cloth(new Color(0.05f, 0.42f, 0.22f)));
                    Text(p2.transform, text2, Color.white, new Vector3(0f, 0f, -0.09f), new Vector2(1.38f, 0.22f));
                }
            }
            else
            {
                MeshFactory.Box(root.transform, "Plate", new Vector3(0f, 2.5f, -0.05f), new Vector3(0.62f, 0.62f, 0.05f), MaterialLibrary.Cloth(new Color(0.1f, 0.3f, 0.85f)));
                Text(root.transform, "P", Color.white, new Vector3(0f, 2.5f, -0.09f), new Vector2(0.4f, 0.4f));
            }
            BreakableProp.Attach(root, BreakableProp.Kind.Sign, () => RoadSign(parent, pos, rotY, kind, text, text2));
            return root;
        }

        public static GameObject ParkingMeter(Transform parent, Vector3 pos)
        {
            GameObject root = MeshFactory.Empty(parent, "ParkingMeter", pos);
            MeshFactory.Cylinder(root.transform, "Pole", new Vector3(0f, 0.55f, 0f), 0.035f, 1.1f, MaterialLibrary.Metal, 6);
            MeshFactory.Box(root.transform, "Head", new Vector3(0f, 1.2f, 0f), new Vector3(0.22f, 0.3f, 0.12f), MaterialLibrary.Cloth(new Color(0.25f, 0.27f, 0.3f)));
            MeshFactory.Box(root.transform, "Dial", new Vector3(0f, 1.24f, -0.065f), new Vector3(0.14f, 0.1f, 0.02f), MaterialLibrary.Neon(new Color(0.4f, 1f, 0.6f), "meterdial"));
            BreakableProp.Attach(root, BreakableProp.Kind.Meter, () => ParkingMeter(parent, pos));
            return root;
        }

        public static GameObject Mailbox(Transform parent, Vector3 pos, float rotY)
        {
            GameObject root = MeshFactory.Empty(parent, "Mailbox", pos);
            root.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
            MeshFactory.Box(root.transform, "Body", new Vector3(0f, 0.55f, 0f), new Vector3(0.55f, 0.9f, 0.5f), MaterialLibrary.Cloth(new Color(0.1f, 0.25f, 0.7f)), true);
            MeshFactory.Cylinder(root.transform, "Top", new Vector3(0f, 1.0f, 0f), 0.27f, 0.12f, MaterialLibrary.Cloth(new Color(0.1f, 0.25f, 0.7f)), 10);
            MeshFactory.Box(root.transform, "Slot", new Vector3(0f, 0.8f, -0.255f), new Vector3(0.34f, 0.05f, 0.02f), MaterialLibrary.Plastic);
            ModelLibrary.DressProp(root, "mailbox", new Vector3(0.6f, 1.2f, 0.6f), 180f, 0.012f, Vector3.zero, 1);
            BreakableProp.Attach(root, BreakableProp.Kind.Mailbox, () => Mailbox(parent, pos, rotY));
            return root;
        }

        public static GameObject Lounger(Transform parent, Vector3 pos, float rotY, Color towel)
        {
            GameObject root = MeshFactory.Empty(parent, "Lounger", pos);
            root.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
            MeshFactory.Box(root.transform, "Seat", new Vector3(0f, 0.28f, 0.3f), new Vector3(0.7f, 0.08f, 1.15f), MaterialLibrary.Wood);
            GameObject back = MeshFactory.Box(root.transform, "Back", new Vector3(0f, 0.55f, -0.55f), new Vector3(0.7f, 0.08f, 0.8f), MaterialLibrary.Wood);
            back.transform.localRotation = Quaternion.Euler(-35f, 0f, 0f);
            MeshFactory.Box(root.transform, "Towel", new Vector3(0f, 0.335f, 0.3f), new Vector3(0.62f, 0.02f, 1.0f), MaterialLibrary.Cloth(towel));
            MeshFactory.Box(root.transform, "LegA", new Vector3(-0.3f, 0.12f, 0.75f), new Vector3(0.06f, 0.24f, 0.06f), MaterialLibrary.Metal);
            MeshFactory.Box(root.transform, "LegB", new Vector3(0.3f, 0.12f, 0.75f), new Vector3(0.06f, 0.24f, 0.06f), MaterialLibrary.Metal);
            ModelLibrary.DressProp(root, "lounger", new Vector3(0.75f, 1.0f, 2.0f), 0f, 0.012f, new Vector3(0f, 0f, 0.05f));
            return root;
        }

        public static GameObject VolleyNet(Transform parent, Vector3 pos, float rotY)
        {
            GameObject root = MeshFactory.Empty(parent, "VolleyNet", pos);
            root.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
            MeshFactory.Cylinder(root.transform, "PostL", new Vector3(-4.2f, 1.2f, 0f), 0.06f, 2.4f, MaterialLibrary.Metal, 6);
            MeshFactory.Cylinder(root.transform, "PostR", new Vector3(4.2f, 1.2f, 0f), 0.06f, 2.4f, MaterialLibrary.Metal, 6);
            MeshFactory.Box(root.transform, "Net", new Vector3(0f, 1.9f, 0f), new Vector3(8.4f, 0.95f, 0.02f), MaterialLibrary.Cloth(new Color(0.92f, 0.92f, 0.92f)));
            MeshFactory.Box(root.transform, "Tape", new Vector3(0f, 2.38f, 0f), new Vector3(8.4f, 0.07f, 0.03f), MaterialLibrary.PaintWhite);
            MeshFactory.Box(root.transform, "CourtLineA", new Vector3(0f, 0.045f, -4.5f), new Vector3(9f, 0.01f, 0.08f), MaterialLibrary.PaintWhite);
            MeshFactory.Box(root.transform, "CourtLineB", new Vector3(0f, 0.045f, 4.5f), new Vector3(9f, 0.01f, 0.08f), MaterialLibrary.PaintWhite);
            MeshFactory.Box(root.transform, "CourtLineC", new Vector3(-4.5f, 0.045f, 0f), new Vector3(0.08f, 0.01f, 9f), MaterialLibrary.PaintWhite);
            MeshFactory.Box(root.transform, "CourtLineD", new Vector3(4.5f, 0.045f, 0f), new Vector3(0.08f, 0.01f, 9f), MaterialLibrary.PaintWhite);
            return root;
        }

        /// <summary>A small beach/market kiosk: counter, awning and a neon sign. Faces -Z at rotY 0.</summary>
        public static GameObject Kiosk(Transform parent, Vector3 pos, float rotY, Color color, string sign)
        {
            GameObject root = MeshFactory.Empty(parent, "Kiosk", pos);
            root.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
            Material wall = MaterialLibrary.Cloth(color);
            MeshFactory.Box(root.transform, "Floor", new Vector3(0f, 0.12f, 0f), new Vector3(7.4f, 0.24f, 5.4f), MaterialLibrary.Wood, true);
            MeshFactory.Box(root.transform, "Back", new Vector3(0f, 1.9f, 2.5f), new Vector3(7f, 3.3f, 0.3f), wall, true);
            MeshFactory.Box(root.transform, "SideL", new Vector3(-3.35f, 1.9f, 0.3f), new Vector3(0.3f, 3.3f, 4.6f), wall, true);
            MeshFactory.Box(root.transform, "SideR", new Vector3(3.35f, 1.9f, 0.3f), new Vector3(0.3f, 3.3f, 4.6f), wall, true);
            MeshFactory.Box(root.transform, "Counter", new Vector3(0f, 0.85f, -1.9f), new Vector3(6.4f, 1.05f, 0.7f), MaterialLibrary.Cloth(color * 0.7f), true);
            MeshFactory.Box(root.transform, "CounterTop", new Vector3(0f, 1.42f, -1.9f), new Vector3(6.6f, 0.08f, 0.95f), MaterialLibrary.Wood);
            MeshFactory.Box(root.transform, "Roof", new Vector3(0f, 3.65f, -0.1f), new Vector3(8.2f, 0.25f, 6.4f), MaterialLibrary.Cloth(color * 0.55f));
            MeshFactory.Awning(root.transform, "Awning", new Vector3(0f, 3.3f, -3.4f), 7.4f, Color.Lerp(color, Color.white, 0.5f));
            MeshFactory.NeonSign(root.transform, "Sign", sign, Color.Lerp(color, Color.white, 0.25f), new Vector3(0f, 4.5f, -3.2f), 6f, 1.1f);
            for (int i = 0; i < 4; i++)
                MeshFactory.Box(root.transform, "Bottle", new Vector3(-1.5f + i * 1.0f, 1.62f, -1.9f), new Vector3(0.14f, 0.34f, 0.14f), MaterialLibrary.Cloth(Color.HSVToRGB(i * 0.22f, 0.7f, 0.9f)));
            ModelLibrary.DressProp(root, "kiosk", new Vector3(7.6f, 4.2f, 6.2f), 180f);
            return root;
        }
    }
}
