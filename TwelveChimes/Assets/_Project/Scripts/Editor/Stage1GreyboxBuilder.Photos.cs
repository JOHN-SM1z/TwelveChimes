using System.Collections.Generic;
using System.IO;
using TwelveChimes.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Film = TwelveChimes.EditorTools.PhotoLab.Film;
using Kind = TwelveChimes.World.PersonLook.Kind;

namespace TwelveChimes.EditorTools
{
    /// <summary>
    /// Phase 9: a photograph for each of the twelve memories, taken in the game's own room with younger versions of the
    /// family. They are saved as Art/Photographs/Memory(year).jpg and only taken when a file is missing, so a painted picture
    /// can replace any of them. Places repeat on purpose: 1968 and 2025 are taken from the same corner, and so are 1980 and
    /// 2021 (from the tree, as Momiq saw them: a man with snow on his shoulders in the door).
    /// </summary>
    public static partial class Stage1GreyboxBuilder
    {
        private static readonly int[] PhotoYears = { 1968, 1972, 1979, 1980, 1986, 1992, 1997, 2000, 2008, 2018, 2021, 2025 };
        private const float PhotoMomiq = 9f; // five times as tall as in the game, or nobody would find him

        [MenuItem("Tools/Twelve Chimes/Take the Family Photographs")]
        private static void TakePhotosFromMenu()
        {
            string why = WhyNoPhotos();
            if (why != null) { EditorUtility.DisplayDialog("Family photographs", why, "OK"); return; }
            if (!EditorUtility.DisplayDialog("Family photographs", "Takes all twelve photographs of the memories again and replaces the pictures in Art/Photographs.", "Take them", "Cancel")) return;
            foreach (int year in PhotoYears) TakePhoto(year);
            HangPhotos();
        }

        /// <summary>Called by the builder: takes what is missing and puts every photograph on its memory.</summary>
        private static void HangPhotos()
        {
            foreach (int year in PhotoYears)
            {
                var story = AssetDatabase.LoadAssetAtPath<MemoryStory>($"{SettingsDir}/Dialogue/Memory{year}.asset");
                if (story == null || story.picture != null) continue; // it has its photograph, or somebody has chosen another picture
                if (!File.Exists(PhotoLab.PathOf(year)))
                {
                    string why = WhyNoPhotos();
                    if (why != null) { Debug.LogWarning($"The photograph of {year} is missing and can't be taken: {why}"); continue; }
                    TakePhoto(year);
                }
                var picture = AssetDatabase.LoadAssetAtPath<Sprite>(PhotoLab.PathOf(year));
                if (picture == null) continue;
                story.picture = picture;
                story.paper = PhotoLab.Border;
                EditorUtility.SetDirty(story);
            }
            AssetDatabase.SaveAssets();
        }

        // A photograph needs the finished room and Momiq himself. Null when both are there.
        private static string WhyNoPhotos()
        {
            if (Application.isPlaying) return "Stop the game first.";
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != ScenePath) return $"Open the scene {ScenePath} first.";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(MomiqModelSetup.ModelPath) == null) return "Momiq's model files are not on this computer (see Art/Characters/README.md).";
            return null;
        }

        public static string TakePhoto(int year)
        {
            string why = WhyNoPhotos();
            if (why != null) throw new System.Exception(why);
            using (var stage = new PhotoStage()) Shoot(year, stage);
            return PhotoLab.PathOf(year);
        }

        // Everything that came later than the photograph.
        private static readonly string[] NewTelevision = { "Television", "TvCabinet", "TvStand", "TvFoot", "TvKnobs" }, Tinsel = { "Tinsel_*" },
            WholeCabinet = { "GlassCabinet", "CabinetWood", "ShelfGlass", "ShelfEdges", "CabinetBrass", "Covers_*", "Pages", "BookGold", "ShownPlate", "ShownCrystal", "RoomLook/Teapot", "Memory_1992" },
            WallThings = { "WallCarpetCloth", "WallCarpetFringe", "WallCarpetRows", "Print_Registan", "Frame_Registan", "WallPlate" }, Gifts = { "Gifts", "Gift_*" },
            Table = { "TableWood", "Tablecloth", "TableclothTop", "Plate", "TableGlass", "RoomLook/Piala", "Bowl", "Olivier", "Beet", "Tangerines", "Stalks", "Grapes", "Bread", "Bottle", "BottleFoil" },
            Chairs = { "Armchair*", "FloorLamp", "FloorLampShade" }, Carpet = { "Rug", "RugFringe" };

        private static void Shoot(int year, PhotoStage s)
        {
            // Who they are and what they wear. For black and white only light and dark count.
            Material skin = s.Own("RM_Skin"), oldSkin = s.Own("RM_SkinOld"), young = s.Own("RM_SkinYoung"), black = s.Own("RM_HairBlack"), grey = s.Dye("RM_HairBlack", new Color(0.2f, 0.18f, 0.17f)), white = s.Own("RM_WhiteCloth");
            Material eye = s.Own("RM_Pupil"), wool = s.Own("RM_DarkWool"), lips = s.Own("RM_Lips"), gold = s.Own("RM_Brass"), leather = s.Own("RM_Leather"), slipper = s.Own("RM_Slippers"), fur = s.Dye("RM_FurWhite", new Color(0.16f, 0.1f, 0.07f));
            Material Knitted(float r, float g, float b) => s.Dye("RM_Jumper", new Color(r, g, b));
            Material Cloth(string name, float r, float g, float b) => s.Dye(name, new Color(r, g, b));
            Pose Man(Material jumper, Material hair = null) => new Pose { kind = Kind.Husband, tall = 98f, wear = new[] { skin, hair != null ? hair : black, jumper, jumper, leather, white, wool, lips, gold } };
            Pose Traveller() => new Pose { kind = Kind.Traveller, tall = 98f, wear = new[] { skin, black, s.Own("RM_Coat"), Cloth("RM_Scarf", 0.45f, 0.42f, 0.38f), leather, white, wool, lips, fur } };
            Pose Girl(Material dress) => new Pose { kind = Kind.Zulfiya20, tall = 90f, wear = new[] { skin, black, dress, white, leather, white, eye, lips, gold } };
            Pose Mother(Material dress, Material kerchief, Material hair = null) => new Pose { kind = Kind.Zulfiya40, tall = 90f, wear = new[] { skin, hair != null ? hair : black, dress, kerchief, slipper, white, eye, lips, gold } };
            Pose Guest(Material dress) => new Pose { kind = Kind.Aunt, tall = 90f, wear = new[] { skin, s.Own("RM_HairBrown"), dress, dress, leather, white, eye, lips, gold } };
            Pose Boy(float tall, Material jumper) => new Pose { kind = Kind.Boy, tall = tall, wear = new[] { young, black, jumper, jumper, slipper, white, wool, lips, gold } };
            Pose Rustam() => new Pose { kind = Kind.DadAtHome, tall = 99f, wear = new[] { skin, black, s.Own("RM_Jumper"), s.Own("RM_Jumper"), slipper, white, wool, lips, gold } };
            Pose Nodira() => new Pose { kind = Kind.Mom, tall = 90f, wear = new[] { skin, black, s.Own("RM_IkatMom"), s.Own("RM_Apron"), slipper, white, eye, lips, gold } };
            Pose Laylo(float tall) => new Pose { kind = Kind.Laylo, tall = tall, wear = new[] { young, black, s.Own("RM_IkatLaylo"), white, slipper, white, eye, lips, gold } };
            Pose Grandma() => new Pose { kind = Kind.Grandma, tall = 48f, at = new Vector3(0f, 24f, -150f), wear = new[] { oldSkin, s.Own("RM_HairGrey"), s.Own("RM_FlowerDress"), s.Own("RM_Cardigan"), slipper, white, eye, s.Own("RM_LipsOld"), gold, s.Own("RM_RedYarn") } };
            void Place(Pose p, Vector3 at, float yaw, Vector3 looks, Vector3? left = null, Vector3? right = null, float smile = 0f, float sad = 0f, float talk = 0f, float shut = 0f, bool kneels = false, bool sits = false)
            {
                if (p.kind != Kind.Grandma) p.at = at + (kneels ? Vector3.down * p.tall * 0.265f : Vector3.zero);
                p.yaw = yaw; p.looks = looks; p.left = left; p.right = right; p.smile = smile; p.sad = sad; p.talk = talk; p.shut = shut; p.sit = sits ? 22f : 0f;
                s.Person(p);
            }
            Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
            Quaternion Turned(float x, float y, float z) => Quaternion.Euler(x, y, z);
            void Print(Vector3 eyeAt, Vector3 at, float fov, Film film, float tilt = 0f, float brighter = 0f, string date = "") => PhotoLab.Take(eyeAt, at, fov, tilt, film, brighter, date, year, PhotoLab.PathOf(year));
            Vector3 corner = V(136f, 78f, -74f), fromTheTree = V(4f, 46f, -62f), door = V(118f, 52f, 94f);
            s.Hide(year < 2010 ? NewTelevision : new[] { "none" });
            s.Hide("Memory_*", "Yaltiroq"); // Yaltiroq is new this year
            s.Hide(Tinsel); // Laylo has only strung it this year
            if (year != 2025) s.Hide(Gifts);
            if (year != 1980) s.Hide("Soat");
            s.Hide("Star", "WallCarpetRows"); // the rows are there for climbing

            switch (year)
            {
                case 1968: // An empty flat that smells of paint, a tree on a stool, and one box of ornaments.
                    s.Hide(WholeCabinet); s.Hide(WallThings); s.Hide(Table); s.Hide(Chairs); s.Hide(Carpet);
                    s.Hide("Curtains", "CurtainRail", "CeilingLamp", "Shade_*", "Bauble_*", "Candy_*", "Kosmonavt*", "GuestChair");
                    s.Tree(V(0f, 0f, 0f), 0.45f);
                    s.Lamps(0.3f, 5000f, new Color(0.34f, 0.35f, 0.38f), 0f, day: true);
                    s.Shine(V(12f, 100f, 172f), V(0f, 20f, -20f), 26000f, 7000f, cone: 80f);
                    s.Shine(V(110f, 110f, -110f), V(0f, 30f, -20f), 9000f, 6500f); // the light from the open door
                    Place(Girl(Cloth("RM_IkatLaylo", 1f, 0.96f, 0.9f)), V(-12f, 0f, -36f), 40f, V(12f, 26f, -18f), V(4f, 31f, -19f), V(14f, 26f, -24f), smile: 0.6f, kneels: true);
                    s.Momiq(V(11f, 20.5f, -17f), Turned(0f, 118f, 0f), PhotoMomiq);
                    s.OrnamentBox(V(34f, 0f, -34f), 25f, 0.8f, 6);
                    s.Cone(V(14f, 32f, 3f), Quaternion.identity, 3f);
                    Print(corner, V(6f, 36f, -12f), 33f, Film.BlackWhite, -1.5f, 0.25f);
                    break;
                case 1972: // He holds up the new clock, and the neighbours have come in, too.
                    s.Hide(WholeCabinet); s.Hide(WallThings); s.Hide(Chairs); s.Hide("RoomLook/Piala", "Bauble_*", "Kosmonavt_1979");
                    s.Tree(V(0f, 0f, 0f), 0.6f);
                    s.Lamps(0.55f, 900f, new Color(0.24f, 0.22f, 0.2f));
                    s.Shine(V(92f, 88f, -156f), V(40f, 66f, -40f), 9000f, 5200f);
                    Place(Man(Knitted(0.12f, 0.12f, 0.14f)), V(14f, 0f, -42f), 125f, V(36f, 80f, -56f), V(33f, 97f, -56f), smile: 1f, talk: 0.5f);
                    Place(Girl(Cloth("RM_IkatLaylo", 1f, 0.96f, 0.9f)), V(56f, 0f, -34f), 215f, V(38f, 82f, -58f), smile: 1f, talk: 0.7f);
                    Place(Guest(Cloth("RM_IkatAunt", 0.8f, 0.8f, 0.8f)), V(90f, 0f, -40f), 238f, V(38f, 84f, -56f), V(68f, 60f, -56f), V(74f, 60f, -64f), smile: 1f, talk: 0.7f);
                    s.Copy("Soat", V(35f, 78f, -60f), Turned(0f, 160f, 0f), 8f);
                    s.Thread(V(35f, 80f, -60f), V(35f, 96f, -58f));
                    s.Copy("Mom/Dish", V(69f, 62f, -62f), Quaternion.identity, 1f);
                    s.Momiq(V(2f, 24f, -22f), Turned(0f, 150f, 0f), PhotoMomiq);
                    Print(V(84f, 76f, -152f), V(40f, 64f, -30f), 43f, Film.BlackWhite, 2f);
                    break;
                case 1979: // New Year's morning: a letter, a star, and a cosmonaut on the carpet.
                    s.Hide(WholeCabinet); s.Hide(WallThings); s.Hide(Chairs); s.Hide("RoomLook/Piala", "Bauble_*", "Kosmonavt*", "CeilingLamp", "Shade_*");
                    s.Tree(V(0f, 0f, 0f), 0.85f);
                    s.Lamps(0.2f, 4000f, new Color(0.3f, 0.31f, 0.34f), 0f, day: true);
                    s.Shine(V(12f, 104f, 168f), V(0f, 40f, -60f), 20000f, 7500f, cone: 90f);
                    s.Shine(V(110f, 120f, -120f), V(-10f, 70f, -40f), 15000f, 6500f);
                    Place(Mother(Cloth("RM_IkatLaylo", 1f, 0.96f, 0.9f), Cloth("RM_Apron", 0.22f, 0.22f, 0.24f)), V(-26f, 0f, -44f), 80f, V(0f, 128f, -10f), null, V(-6f, 50f, -62f), talk: 0.15f);
                    s.Star(V(0f, 126f, 0f), Turned(0f, 160f, 0f), 8f);
                    s.Cosmonaut(V(24f, 4f, -66f), Turned(80f, 100f, 0f), 17f);
                    s.Letter(V(-3f, 48f, -66f), Quaternion.LookRotation(V(-0.25f, 0.95f, -0.2f), V(36f, 24f, -142f) - V(-3f, 48f, -66f)), 1f);
                    s.Momiq(V(20f, 18f, -22f), Turned(0f, 170f, 0f), PhotoMomiq);
                    Print(V(36f, 24f, -142f), V(-2f, 54f, 0f), 58f, Film.BlackWhite, 0f, 0.2f);
                    break;
                case 1980: // Seen from the tree: he is home.
                    s.Hide(WholeCabinet); s.Hide(WallThings); s.Hide("Bauble_*", "Kosmonavt_1979");
                    s.Lamps(0.6f, 900f, new Color(0.2f, 0.19f, 0.18f), hall: true);
                    s.Shine(V(196f, 140f, 112f), null, 16000f, 3600f, 260f);
                    Place(Traveller(), V(142f, 0f, 98f), 268f, V(106f, 90f, 110f), null, V(122f, 62f, 102f), smile: 0.8f);
                    Place(Mother(Cloth("RM_IkatLaylo", 1f, 0.96f, 0.9f), s.Own("RM_Scarf")), V(104f, 0f, 110f), 108f, V(142f, 98f, 98f), V(119f, 62f, 108f), V(118f, 61f, 98f), smile: 0.7f);
                    s.Suitcase(V(140f, 0f, 74f), 75f, new Color(0.22f, 0.13f, 0.08f));
                    s.Shine(V(90f, 110f, 40f), V(118f, 70f, 100f), 2600f, 4000f);
                    s.Shine(V(12f, 58f, -48f), V(27f, 38f, -15f), 700f, 4500f, 80f, 60f);
                    s.Momiq(V(27f, 33f, -15f), Turned(0f, 130f, 0f), PhotoMomiq);
                    s.Thread(V(27f, 42f, -15f), V(24f, 51f, -13f));
                    Print(fromTheTree, door, 40f, Film.BlackWhite);
                    break;
                case 1986: // He only sleeps under the tree, so everybody sits on the floor.
                    s.Hide("Print_Registan", "Frame_Registan", "FloorLamp", "FloorLampShade", "Bauble_*");
                    s.Lamps(0.75f, 900f, new Color(0.3f, 0.27f, 0.24f));
                    s.Shine(V(90f, 150f, -90f), V(34f, 0f, -36f), 9000f, 4200f);
                    Place(Mother(Cloth("RM_FlowerDress", 1f, 1f, 1f), Cloth("RM_Apron", 0.75f, 0.6f, 0.4f)), V(52f, 0f, -8f), 205f, V(40f, 6f, -40f), V(48f, 22f, -28f), V(38f, 22f, -26f), smile: 0.8f, kneels: true);
                    Place(Man(Knitted(0.24f, 0.3f, 0.42f)), V(10f, 0f, -70f), 50f, V(94f, 140f, -84f), smile: 0.7f, kneels: true);
                    Place(Guest(s.Own("RM_IkatAunt")), V(90f, 0f, -30f), 255f, V(40f, 6f, -42f), smile: 0.8f, talk: 0.3f, kneels: true);
                    s.Quilt(V(42f, 0f, -48f), 30f, new Vector2(56f, 44f), Cloth("RM_IkatMom", 1f, 1f, 1f));
                    s.Baby(V(44f, 2.5f, -50f), Turned(0f, 235f, 0f), 1.35f, Cloth("RM_Jumper", 0.85f, 0.82f, 0.74f));
                    s.Momiq(V(48f, 19f, -47f), Quaternion.LookRotation(Vector3.up, V(-0.82f, 0f, -0.57f)), 10f); // on his chest
                    Print(V(94f, 146f, -96f), V(38f, 14f, -44f), 44f, Film.Faded, 3f);
                    break;
                case 1992: // Everybody brought one thing, and Qorbobo needs a passport photograph.
                    s.Hide("FloorLamp", "FloorLampShade");
                    s.Lamps(0.8f, 900f, new Color(0.3f, 0.27f, 0.24f));
                    s.Shine(V(30f, 92f, 16f), V(-40f, 56f, 90f), 7000f, 5000f);
                    Place(Boy(60f, Knitted(0.55f, 0.1f, 0.08f)), V(-34f, 0f, 66f), 125f, V(30f, 84f, 22f), V(-15f, 45f, 71f), V(-24f, 45f, 47f), smile: 1f, talk: 0.3f);
                    Place(Mother(Cloth("RM_FlowerDress", 1f, 1f, 1f), Cloth("RM_Apron", 0.8f, 0.5f, 0.25f)), V(-82f, 0f, 159f), 150f, V(-32f, 62f, 68f), smile: 0.8f);
                    Place(Man(Knitted(0.3f, 0.34f, 0.44f)), V(-110f, 0f, 157f), 140f, V(24f, 86f, 28f), smile: 0.8f);
                    Place(Guest(s.Own("RM_IkatAunt")), V(-136f, 0f, 126f), 110f, V(-32f, 62f, 68f), smile: 0.8f, talk: 0.5f);
                    s.Momiq(V(-22f, 45f, 45f), Turned(0f, 125f, 0f), 11f);
                    s.Passport(V(-12f, 50f, 71f), Turned(-8f, 125f, 6f), 1.25f);
                    Print(V(34f, 84f, 18f), V(-66f, 52f, 104f), 40f, Film.Faded);
                    break;
                case 1997: // It wasn't me! The red ball jumped.
                    s.Hide("FloorLamp", "FloorLampShade");
                    s.Lamps(0.6f, 900f, new Color(0.24f, 0.22f, 0.2f));
                    s.Shine(V(122f, 90f, -160f), V(52f, 42f, -34f), 9500f, 5600f);
                    Place(Boy(72f, Knitted(0.2f, 0.36f, 0.2f)), V(46f, 0f, -44f), 150f, V(114f, 70f, -156f), null, V(17f, 62f, -54f), sad: 0.4f, talk: 0.9f);
                    Place(Mother(Cloth("RM_IkatAunt", 1f, 0.9f, 0.9f), Cloth("RM_Apron", 0.3f, 0.42f, 0.5f)), V(92f, 0f, -26f), 235f, V(48f, 70f, -46f), null, V(72f, 60f, -48f), smile: 0.3f);
                    s.Ball(V(66f, 7f, -40f), 7f, s.Own("RM_Glass_0"));
                    s.Tangerine(V(70f, 60f, -50f), 3f);
                    s.Copy("Soat", V(8f, 66f, -28f), Turned(0f, 140f, 0f), 6f);
                    s.Momiq(V(18f, 30f, -26f), Turned(0f, 140f, 0f), PhotoMomiq);
                    Print(V(114f, 70f, -156f), V(56f, 46f, -34f), 44f, Film.Faded, -2f);
                    break;
                case 2000: // Midnight, seen from the television. The lamp is on, and only the little clock has stopped.
                    s.Hide("FloorLamp", "FloorLampShade");
                    s.Lamps(0.4f, 900f, new Color(0.16f, 0.155f, 0.16f));
                    Place(Mother(Cloth("RM_FlowerDress", 1f, 1f, 1f), Cloth("RM_Apron", 0.55f, 0.3f, 0.35f), grey), V(46f, 0f, -52f), 92f, V(104f, 50f, -52f), smile: 0.55f, sits: true);
                    Place(Boy(80f, Knitted(0.25f, 0.38f, 0.3f)), V(50f, 0f, -20f), 105f, V(100f, 92f, -6f), smile: 0.3f, sits: true);
                    Place(Guest(s.Own("RM_IkatAunt")), V(42f, 0f, -84f), 78f, V(104f, 50f, -56f), smile: 0.4f, talk: 0.35f, sits: true);
                    foreach (Vector3 p in new[] { V(46f, 0f, -52f), V(50f, 0f, -20f), V(42f, 0f, -84f) }) s.Chair(p, 90f, new Color(0.6f, 0.4f, 0.26f));
                    s.OldTelevision(V(106f, 0f, -54f), 270f, 0.95f, false, 1300f);
                    s.Copy("Soat", V(24f, 88f, -8f), Turned(0f, 100f, 0f), 7f);
                    s.Momiq(V(108f, 57.5f, -66f), Turned(0f, 235f, 0f), PhotoMomiq);
                    Print(V(156f, 96f, -70f), V(40f, 56f, -42f), 40f, Film.Print, 0f, 0f, "'00  1  1");
                    break;
                case 2008: // Upside down, in front of the whole family.
                    s.Lamps(0.6f, 900f, new Color(0.24f, 0.22f, 0.21f), floorLamp: true);
                    s.Shine(V(90f, 102f, 70f), V(26f, 78f, -18f), 3600f, 5400f);
                    Place(Nodira(), V(46f, 0f, 2f), 40f, V(84f, 92f, 64f), V(30f, 84f, 24f), smile: 1f, talk: 0.7f);
                    Place(Rustam(), V(58f, 0f, -76f), 320f, V(28f, 82f, 26f), smile: 0.2f);
                    Place(Grandma(), Vector3.zero, 0f, V(24f, 82f, 18f), smile: 0.9f);
                    s.Momiq(V(33f, 82f, 33f), Turned(0f, 45f, 180f), 11f);
                    s.Thread(V(33f, 82f, 33f), V(31f, 88f, 27f));
                    Print(V(88f, 88f, 72f), V(28f, 74f, -18f), 40f, Film.Print, 2f, 0f, "'08 12 31");
                    break;
                case 2018: // Let her. He survived her father.
                    s.Lamps(0.7f, 900f, new Color(0.3f, 0.28f, 0.26f), floorLamp: true);
                    s.Shine(V(6f, 44f, -50f), V(4f, 54f, -140f), 4200f, 4200f, shadows: false);
                    Place(Grandma(), Vector3.zero, 0f, V(6f, 46f, -130f), V(-9f, 38f, -131f), V(14f, 38f, -133f), smile: 0.9f);
                    Place(Nodira(), V(46f, 0f, -112f), 232f, V(6f, 46f, -130f), null, V(20f, 46f, -124f), sad: 0.4f, talk: 0.8f, kneels: true);
                    s.Baby(V(4f, 38f, -132f), Turned(-24f, 285f, 0f) * Turned(0f, 0f, -48f), 1.05f, Cloth("RM_Jumper", 0.85f, 0.55f, 0.55f), awake: true);
                    s.Momiq(V(7f, 45f, -121f), Turned(0f, 330f, 12f), PhotoMomiq);
                    Print(V(24f, 68f, -62f), V(12f, 50f, -140f), 44f, Film.Phone);
                    break;
                case 2021: // Seen from the tree again: another man with snow on his shoulders.
                    s.Lamps(0.6f, 900f, new Color(0.2f, 0.19f, 0.18f), hall: true);
                    s.Shine(V(196f, 140f, 112f), null, 16000f, 3600f, 260f);
                    s.Shine(V(110f, 120f, 20f), V(110f, 60f, 100f), 3200f, 4000f);
                    Place(new Pose { kind = Kind.Dad, tall = 99f, wear = new[] { skin, black, s.Own("RM_Coat"), s.Own("RM_Scarf"), leather, white, wool, lips, gold } }, V(142f, 0f, 98f), 255f, V(86f, 44f, 84f), smile: 0.6f);
                    Place(Nodira(), V(80f, 0f, 114f), 100f, V(142f, 99f, 98f), smile: 0.8f);
                    Place(Laylo(44f), V(98f, 0f, 84f), 70f, V(142f, 99f, 98f), sad: 0.2f, talk: 0.3f);
                    s.Shine(V(12f, 58f, -48f), V(27f, 38f, -15f), 700f, 4500f, 80f, 60f);
                    s.Momiq(V(27f, 33f, -15f), Turned(0f, 130f, 0f), PhotoMomiq);
                    s.Thread(V(27f, 42f, -15f), V(24f, 51f, -13f));
                    Print(fromTheTree, door, 40f, Film.Phone);
                    break;
                case 2025: // From the corner of 1968: the same tree, and the star almost in reach.
                    s.Lamps(0.75f, 900f, new Color(0.28f, 0.26f, 0.24f), floorLamp: true);
                    Place(Rustam(), V(14f, 0f, -44f), 350f, V(6f, 140f, -6f), V(2f, 96f, -28f), V(20f, 96f, -25f), smile: 0.9f, talk: 0.3f);
                    Place(Laylo(66f), V(11f, 55f, -26f), 345f, V(0f, 155f, 0f), V(2f, 137f, -19f), V(14f, 137f, -15f), smile: 1f, talk: 0.7f);
                    Place(Grandma(), Vector3.zero, 0f, V(30f, 28f, -14f), smile: 0.8f);
                    s.Star(V(0f, 150f, 0f), Turned(0f, 100f, 0f), 6.5f);
                    s.Momiq(V(32f, 24f, -12f), Turned(0f, 120f, 0f), PhotoMomiq);
                    Print(corner, V(0f, 80f, -80f), 58f, Film.Phone);
                    break;
            }
        }
    }
}
