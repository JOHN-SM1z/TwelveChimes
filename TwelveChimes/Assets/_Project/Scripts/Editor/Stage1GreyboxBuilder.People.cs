using System.Linq;
using TwelveChimes.Watchers;
using TwelveChimes.World;
using UnityEditor;
using UnityEngine;

namespace TwelveChimes.EditorTools
{
    // Phase 9, item 6: the family and Mosh. The plain shapes keep standing where the rules put them, only unseen;
    // PersonLook and CatLook draw real figures over them when the scene opens.
    public static partial class Stage1GreyboxBuilder
    {
        private static void DressPeople()
        {
            Material skin = Finish("RM_Skin", new Color(0.95f, 0.74f, 0.6f), 0.34f), oldSkin = Finish("RM_SkinOld", new Color(0.9f, 0.7f, 0.58f), 0.3f), youngSkin = Finish("RM_SkinYoung", new Color(0.98f, 0.78f, 0.65f), 0.36f);
            Material white = Finish("RM_WhiteCloth", new Color(0.86f, 0.84f, 0.8f), 0.25f), eye = Finish("RM_Pupil", new Color(0.045f, 0.025f, 0.018f), 0.9f), wool = Finish("RM_DarkWool", new Color(0.05f, 0.05f, 0.06f), 0.12f);
            Material lips = Finish("RM_Lips", new Color(0.55f, 0.17f, 0.15f), 0.45f), yarn = Finish("RM_RedYarn", new Color(0.6f, 0.05f, 0.06f), 0.08f), gold = Finish("RM_Brass", new Color(0.83f, 0.62f, 0.3f), 0.72f, 1f), leather = Finish("RM_Leather", new Color(0.1f, 0.055f, 0.035f), 0.62f);
            Material black = Hair("RM_HairBlack", new Color(0.05f, 0.035f, 0.03f)), brown = Hair("RM_HairBrown", new Color(0.12f, 0.06f, 0.035f)), grey = Hair("RM_HairGrey", new Color(0.62f, 0.6f, 0.58f));
            Texture2D weave = TextureLab.Bumps("Weave_Bumps", 256, 256, 1.2f, (u, v) => 0.5f + 0.25f * Mathf.Sin(u * Mathf.PI * 128f) * Mathf.Sin(v * Mathf.PI * 128f) + 0.35f * TextureLab.Rough(u, v, 6, 6, 41));

            Material momDress = Textured("RM_IkatMom", Color.white, 0.42f, Ikat("IkatMom", 3, new Color(0.02f, 0.25f, 0.27f), new Color(0.85f, 0.78f, 0.62f), new Color(0.72f, 0.1f, 0.12f), new Color(0.88f, 0.55f, 0.1f)), weave, 0.5f);
            Material auntDress = Textured("RM_IkatAunt", Color.white, 0.42f, Ikat("IkatAunt", 5, new Color(0.3f, 0.04f, 0.16f), new Color(0.88f, 0.7f, 0.3f), new Color(0.1f, 0.28f, 0.16f), new Color(0.9f, 0.86f, 0.76f)), weave, 0.5f);
            Material girlDress = Textured("RM_IkatLaylo", Color.white, 0.4f, Ikat("IkatLaylo", 8, new Color(0.75f, 0.2f, 0.32f), new Color(0.95f, 0.88f, 0.74f), new Color(0.95f, 0.62f, 0.14f), new Color(0.25f, 0.36f, 0.62f)), weave, 0.5f);
            Material oldDress = Textured("RM_FlowerDress", Color.white, 0.2f, TextureLab.Paint("FlowerDress", 256, 256, (u, v) => Flowers(u, v)), weave, 0.5f);
            Material cardigan = Textured("RM_Cardigan", new Color(0.44f, 0.3f, 0.42f), 0.08f, null, TextureLab.Bumps("Knit_Bumps", 256, 256, 3f, (u, v) => Knit(u, v)), 1f);
            Material coat = Textured("RM_Coat", new Color(0.1f, 0.12f, 0.17f), 0.1f, null, weave, 1f), scarf = Textured("RM_Scarf", new Color(0.5f, 0.09f, 0.08f), 0.08f, null, TextureLab.Bumps("Knit_Bumps", 256, 256, 3f, (u, v) => Knit(u, v)), 1f);
            Material apron = Textured("RM_Apron", new Color(0.84f, 0.8f, 0.72f), 0.15f, null, weave, 0.6f), slipper = Finish("RM_Slippers", new Color(0.42f, 0.12f, 0.12f), 0.2f);

            Person("Grandma", PersonLook.Kind.Grandma, 48f, 0f, oldSkin, grey, oldDress, cardigan, slipper, white, eye, Finish("RM_LipsOld", new Color(0.6f, 0.33f, 0.28f), 0.35f), gold, yarn);
            GameObject mom = Person("Mom", PersonLook.Kind.Mom, 90f, 0f, skin, black, momDress, apron, slipper, white, eye, lips, gold);
            Person("Guest", PersonLook.Kind.Aunt, 90f, 22f, skin, brown, auntDress, auntDress, leather, white, eye, lips, gold);
            Person("Laylo", PersonLook.Kind.Laylo, 68f, 0f, youngSkin, black, girlDress, white, slipper, white, eye, lips, gold);
            Person("Laylo_7PM", PersonLook.Kind.Laylo, 68f, 0f, youngSkin, black, girlDress, white, slipper, white, eye, lips, gold);
            var dad = new SerializedObject(Person("Dad", PersonLook.Kind.Dad, 99f, 0f, skin, black, coat, scarf, leather, white, wool, lips, gold).GetComponent<PersonLook>());
            Material jumper = Textured("RM_Jumper", new Color(0.6f, 0.5f, 0.36f), 0.08f, null, TextureLab.Bumps("Knit_Bumps", 256, 256, 3f, (u, v) => Knit(u, v)), 1f);
            Materials(dad, new[] { skin, black, jumper, jumper, slipper, white, wool, lips, gold }, "otherClothes");
            dad.ApplyModifiedPropertiesWithoutUndo();

            // What Mom carries: a real plate of samsa, and a phone with a lit screen.
            Transform dish = mom.transform.Find("Dish"), phone = mom.transform.Find("Phone");
            dish.GetComponent<Renderer>().enabled = false;
            var pastry = new MeshLab { UvSize = 6f };
            for (int i = 0; i < 9; i++)
            {
                float a = i * 0.785f, far = i == 8 ? 0f : 4.6f;
                pastry.At(new Vector3(Mathf.Cos(a) * far, i == 8 ? 2.3f : 1.1f, Mathf.Sin(a) * far), Quaternion.Euler(0f, i * 53f, 0f));
                pastry.Lathe(new[] { new Vector2(0f, 0f), new Vector2(2.2f, 0.1f), new Vector2(2.1f, 0.9f), new Vector2(1f, 1.9f), new Vector2(0.05f, 2.1f) }, 3, false);
            }
            Held(dish, "Plate", PlateMesh(), China(), 1.35f);
            Held(dish, "Samsa", pastry.Fill(MeshAsset("Look_Samsa")), Finish("RM_Samsa", new Color(0.66f, 0.36f, 0.12f), 0.5f), 1f);
            phone.GetComponent<Renderer>().sharedMaterial = Finish("RM_Phone", new Color(0.02f, 0.02f, 0.025f), 0.9f);
            var screen = new MeshLab();
            screen.Quad(new Vector3(0f, 0f, -0.45f), Vector3.right, Vector3.up, 3.5f, 7.2f);
            Material glow = Finish("RM_PhoneScreen", new Color(0.1f, 0.14f, 0.2f), 0.9f);
            glow.EnableKeyword("_EMISSION");
            glow.SetColor("_EmissionColor", new Color(0.5f, 0.75f, 1.1f));
            Held(phone, "Screen", screen.Fill(MeshAsset("Look_PhoneScreen")), glow, 1f);

            new GameObject("PeopleReady").AddComponent<PeopleReady>();
            DressMosh();
        }

        private static GameObject Person(string name, PersonLook.Kind kind, float headHeight, float sitDrop, params Material[] materials)
        {
            GameObject person = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .First(t => t.name == name && t.Find("Head") != null).gameObject;
            foreach (string plain in new[] { "Body", "Head/HeadMesh", "ArmL/Mesh", "ArmR/Mesh", "HandL", "HandR" })
            {
                Transform t = person.transform.Find(plain);
                if (t != null) t.GetComponent<Renderer>().enabled = false;
            }
            var look = person.AddComponent<PersonLook>();
            var so = new SerializedObject(look);
            so.FindProperty("kind").enumValueIndex = (int)kind;
            so.FindProperty("headHeight").floatValue = headHeight;
            so.FindProperty("sitDrop").floatValue = sitDrop;
            so.FindProperty("head").objectReferenceValue = person.transform.Find("Head");
            so.FindProperty("leftArm").objectReferenceValue = person.transform.Find("ArmL");
            so.FindProperty("rightArm").objectReferenceValue = person.transform.Find("ArmR");
            so.FindProperty("leftClap").objectReferenceValue = person.transform.Find("HandL");
            so.FindProperty("rightClap").objectReferenceValue = person.transform.Find("HandR");
            so.FindProperty("dish").objectReferenceValue = person.transform.Find("Dish");
            so.FindProperty("phone").objectReferenceValue = person.transform.Find("Phone");
            so.FindProperty("faceTuning").objectReferenceValue = LoadOrCreate<FaceTuning>(SettingsDir + "/FaceTuning.asset");
            Materials(so, materials);
            so.ApplyModifiedPropertiesWithoutUndo();
            return person;
        }

        private static void Materials(SerializedObject so, Material[] materials, string field = "materials")
        {
            SerializedProperty list = so.FindProperty(field);
            list.arraySize = materials.Length;
            for (int i = 0; i < materials.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = materials[i];
        }

        // Something real in the place of a plain shape: switched on and off with it, but not stretched like it.
        private static void Held(Transform holder, string name, Mesh mesh, Material mat, float size)
        {
            var go = new GameObject(name) { layer = LayerWatcher }; // like the people: not in the picture that glass reflects
            go.transform.SetParent(holder, false);
            Vector3 s = holder.localScale;
            go.transform.localScale = new Vector3(size / s.x, size / s.y, size / s.z);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.renderingLayerMask = RoomLight.OnPeople;
        }

        private static void DressMosh()
        {
            CatBehaviour mosh = Object.FindFirstObjectByType<CatBehaviour>(FindObjectsInactive.Include);
            foreach (Renderer plain in mosh.GetComponentsInChildren<Renderer>(true)) plain.enabled = false;
            Texture2D hairs = TextureLab.Bumps("Fur_Bumps", 512, 512, 2.6f, (u, v) => TextureLab.Rough(u, v, 48, 10, 61, 3));
            // A grey tabby: dark bands round the body, broken up like real ones.
            Material fur = Textured("RM_Fur", Color.white, 0.16f, TextureLab.Paint("Fur", 512, 512, (u, v) =>
            {
                float wave = TextureLab.Rough(u, v, 4, 4, 62) - 0.5f, hair = TextureLab.Rough(u, v, 64, 12, 63, 3), band = 0.5f + 0.5f * Mathf.Sin((v * 6f + wave * 1.1f) * Mathf.PI * 2f);
                float dark = TextureLab.Step(0.5f, 0.82f, band) * (0.55f + 0.45f * TextureLab.Rough(u, v, 8, 6, 64));
                return Opaque(Color.Lerp(new Color(0.47f, 0.44f, 0.4f), new Color(0.12f, 0.11f, 0.1f), dark) * (0.7f + 0.6f * hair));
            }), hairs, 0.9f);
            Material white = Textured("RM_FurWhite", new Color(0.86f, 0.83f, 0.78f), 0.12f, null, hairs, 0.8f);
            Material eyes = Finish("RM_CatEyes", new Color(0.42f, 0.55f, 0.08f), 0.95f);
            eyes.EnableKeyword("_EMISSION"); // a cat's eyes catch the light
            eyes.SetColor("_EmissionColor", new Color(0.16f, 0.22f, 0.02f));
            var look = mosh.gameObject.AddComponent<CatLook>();
            SetRef(look, "cat", mosh);
            SetRef(look, "body", mosh.transform.Find("Body"));
            SetRef(look, "head", mosh.transform.Find("Head"));
            SetRef(look, "tail", mosh.transform.Find("Body/TailPivot"));
            SetRef(look, "trunk", GameObject.Find("Trunk").transform);
            var so = new SerializedObject(look);
            Materials(so, new[] { fur, white, Finish("RM_CatPink", new Color(0.72f, 0.36f, 0.34f), 0.35f), eyes, Finish("RM_Pupil", new Color(0.045f, 0.025f, 0.018f), 0.9f) });
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------------- Cloth ----------------

        private static Material Hair(string name, Color color) => Textured(name, color, 0.45f, null, TextureLab.Bumps("Hair_Bumps", 256, 256, 2f, (u, v) => TextureLab.Rough(u, v, 40, 3, 71, 3)), 0.8f);

        // Ikat silk (atlas): columns of almonds and rings whose edges run in fine streaks, because the threads are dyed before weaving.
        private static Texture2D Ikat(string name, int seed, Color ground, Color light, Color strong, Color accent) => TextureLab.Paint(name, 512, 512, (u, v) =>
        {
            float streak = (TextureLab.Hills(u, v, 128, 3, seed) - 0.5f) * 0.16f + (TextureLab.Hills(u, v, 48, 2, seed + 1) - 0.5f) * 0.1f;
            int column = Mathf.FloorToInt(u * 4f) % 4;
            float x = Mathf.Abs(Mathf.Repeat(u * 4f, 1f) - 0.5f) * 2f, y = Mathf.Abs(Mathf.Repeat(v * 3f + streak * 3f + (column % 2) * 0.5f, 1f) - 0.5f) * 2f;
            float almond = Mathf.Pow(x * 1.15f, 1.6f) + Mathf.Pow(y * 1.05f, 1.6f);
            Color c = ground;
            if (almond < 0.95f) c = light;
            if (almond < 0.78f) c = column % 2 == 0 ? strong : accent;
            if (almond < 0.42f) c = light;
            if (almond < 0.26f) c = column % 2 == 0 ? accent : strong;
            if (x > 0.9f) c = Color.Lerp(light, ground, 0.35f); // the line between two columns
            else if (almond > 1.25f && Mathf.Repeat(v * 24f + streak * 20f, 1f) < 0.35f && x > 0.45f) c = strong;
            return Opaque(c * (0.86f + 0.28f * TextureLab.Hills(u, v, 170, 6, seed + 2)));
        });

        // Small flowers on dark blue.
        private static Color Flowers(float u, float v)
        {
            Color c = new Color(0.055f, 0.07f, 0.16f);
            for (int i = 0; i < 26; i++)
            {
                float dx = Mathf.Abs(u - TextureLab.Random(i, 1, 81)), dy = Mathf.Abs(v - TextureLab.Random(i, 2, 81));
                dx = Mathf.Min(dx, 1f - dx);
                dy = Mathf.Min(dy, 1f - dy);
                float d = Mathf.Sqrt(dx * dx + dy * dy), size = 0.03f + 0.02f * TextureLab.Random(i, 3, 81), petals = size * (0.72f + 0.28f * Mathf.Cos(Mathf.Atan2(dy, dx) * 5f));
                if (d < petals) c = i % 3 == 0 ? new Color(0.75f, 0.68f, 0.8f) : new Color(0.55f, 0.35f, 0.62f);
                if (d < size * 0.3f) c = new Color(0.9f, 0.7f, 0.3f);
            }
            return Opaque(c);
        }

        // Rows of knitted V shapes.
        private static float Knit(float u, float v)
        {
            float x = Mathf.Repeat(u * 14f, 1f) - 0.5f, y = Mathf.Repeat(v * 20f - Mathf.Abs(x) * 1.3f, 1f) - 0.5f;
            return Mathf.Clamp01(1f - Mathf.Abs(y) * 1.7f) * Mathf.Clamp01(1.1f - Mathf.Abs(Mathf.Abs(x) - 0.25f) * 2.6f);
        }
    }
}
