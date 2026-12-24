using TwelveChimes.Core;
using TwelveChimes.Player;
using TwelveChimes.UI;
using TwelveChimes.Watchers;
using TwelveChimes.World;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace TwelveChimes.EditorTools
{
    /// <summary>
    /// Phase 6, the story scenes: Laylo's wish at 7 PM and the ending (12:07 AM and the next morning). Called from Build in
    /// Stage1GreyboxBuilder.cs. Every camera and every place to stand is an empty object under "StoryScenes".
    /// </summary>
    public static partial class Stage1GreyboxBuilder
    {
        // Dad comes in through the same door as the guest. He is the tallest: 1.8 m.
        private static readonly Vector3 DadHall = new Vector3(228f, 0f, 108f), DadDoor = new Vector3(126f, 0f, 96f);
        private const float DadHeadHeight = 99f;

        private static void BuildStoryScenes(MomiqController momiq, CinemachineBrain brain, SubtitleUI subtitles, Transform hudCanvas, Transform tree,
            Television tv, GameObject grandma, GameObject mom, GameObject kid, GameObject guest, Material kidMat)
        {
            var root = new GameObject("StoryScenes").transform;
            StoryScreenUI screen = BuildStoryScreen(hudCanvas);
            Color momColor = MomNameColor, dadColor = new Color(0.65f, 0.75f, 0.95f), layloColor = new Color(1f, 0.65f, 0.8f), grandmaColor = new Color(0.9f, 0.78f, 0.6f);
            StoryDialogue.Line Says(string who, Color color, float pitch, string text) => new StoryDialogue.Line { speaker = who, color = color, pitch = pitch, text = text };

            Transform Spot(string name, Vector3 position, Vector3 lookAt)
            {
                var spot = new GameObject(name).transform;
                spot.SetParent(root, false);
                spot.SetPositionAndRotation(position, Quaternion.LookRotation(lookAt - position));
                return spot;
            }

            void Share(Cutscene scene)
            {
                var voice = scene.gameObject.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.spatialBlend = 0f;
                SetRef(scene, "momiq", momiq);
                SetRef(scene, "cameraBrain", brain);
                SetRef(scene, "screen", screen);
                SetRef(scene, "subtitles", subtitles);
                SetRef(scene, "voice", voice);
            }

            // ---- 7 PM: the wish ----
            var wish = LoadOrCreate<StoryDialogue>(SettingsDir + "/Dialogue/LayloWish.asset", asset =>
            {
                asset.saveId = "laylo_wish";
                asset.lines = new[]
                {
                    Says("Laylo", layloColor, 1.7f, "Momiq? Can you keep a secret?"),
                    Says("Laylo", layloColor, 1.7f, "Grandma says the star listens on the twelfth chime."),
                    Says("Laylo", layloColor, 1.7f, "I only want Papa home for New Year. Nothing else."),
                    Says("Laylo", layloColor, 1.7f, "But the star is so high up. Nobody can reach it."),
                    Says("Mom", momColor, 1.25f, "Laylo! Come and help me in the kitchen!"),
                    Says("Laylo", layloColor, 1.7f, "Coming!"),
                };
            });
            // Kneeling: her legs are in the floor.
            Vector3 toLaylo = new Vector3(0.82f, 0f, -0.57f), kneel = MomiqStart + toLaylo * 70f + Vector3.down * 24f;
            StoryActor wishLaylo = BuildActor("Laylo_7PM", root, kneel, 32f, new Vector3(KidRadius * 2.4f, 30f, KidRadius * 2f), KidEyeHeight - 1f, 14f, kidMat);
            var opening = new GameObject("OpeningWish").AddComponent<OpeningWish>();
            opening.transform.SetParent(root, false);
            Share(opening);
            SetRef(opening, "wish", wish);
            SetRef(opening, "laylo", wishLaylo);
            SetRef(opening, "kneelSpot", Spot("KneelSpot", kneel, MomiqStart));
            SetRefs(opening, "wayOut", new Object[] { Spot("WayOut_0", new Vector3(125f, 0f, 96f), DadHall), Spot("WayOut_1", new Vector3(215f, 0f, 104f), DadHall) });
            // Over Momiq's shoulder, up into her face.
            SetRef(opening, "shot", Spot("Shot_Wish", MomiqStart - toLaylo * 5.5f + new Vector3(0.9f, 0.9f, 1.3f), MomiqStart + toLaylo * 70f + Vector3.up * 21f));

            // ---- The ending ----
            var atTheDoor = LoadOrCreate<StoryDialogue>(SettingsDir + "/Dialogue/EndingDoor.asset", asset =>
            {
                asset.saveId = "ending_door";
                asset.lines = new[]
                {
                    Says("Everyone", Color.white, 1.2f, "Happy New Year!"),
                    Says("Mom", momColor, 1.25f, "Who could that be, at this hour?"),
                    Says("Laylo", layloColor, 1.7f, "PAPA!"),
                    Says("Dad", dadColor, 0.7f, "No planes tonight. But a truck driver had one free seat."),
                    Says("Mom", momColor, 1.25f, "Rustam... your hands are like ice. Come in, come in!"),
                    Says("Laylo", layloColor, 1.7f, "I wished for you!"),
                };
            });
            var morning = LoadOrCreate<StoryDialogue>(SettingsDir + "/Dialogue/EndingMorning.asset", asset =>
            {
                asset.saveId = "ending_morning";
                asset.lines = new[]
                {
                    Says("Laylo", layloColor, 1.7f, "Mama! Papa! Look where Momiq is!"),
                    Says("Mom", momColor, 1.25f, "Next to the star? Last night he was under the tree!"),
                    Says("Dad", dadColor, 0.7f, "Don't look at me. I only just came home."),
                    Says("Laylo", layloColor, 1.7f, "Then how did he get up there?"),
                    Says("Grandma", grandmaColor, 1f, "Just like 1979."),
                };
            });

            // A flat top, so he can stand next to the star. (The trunk's own collider is round on top.)
            var stand = new GameObject("TrunkTop") { layer = LayerObstacle };
            stand.transform.SetParent(tree, false);
            stand.transform.position = new Vector3(0f, TrunkHeight - 0.25f, 0f);
            stand.AddComponent<BoxCollider>().size = new Vector3(TrunkRadius * 1.35f, 0.5f, TrunkRadius * 1.35f);

            Vector3 toDoor = new Vector3(WallX, 0f, DoorZ).normalized, side = Vector3.Cross(Vector3.up, toDoor);
            Vector3 top = toDoor * 0.95f + Vector3.up * TrunkHeight;
            StoryActor dad = BuildActor("Dad", root, DadHall, 46f, new Vector3(34f, 44f, 26f), DadHeadHeight, 19f, Mat("GB_Dad", new Color(0.18f, 0.22f, 0.34f)));
            var hall = new GameObject("HallLight").AddComponent<Light>();
            hall.transform.SetParent(root, false);
            hall.transform.position = new Vector3(196f, 146f, 112f); // well above Dad's head, or his face burns out as he walks by
            hall.type = LightType.Point;
            hall.color = new Color(1f, 0.82f, 0.55f);
            hall.range = 200f;
            hall.intensity = 4000f;
            hall.shadows = LightShadows.None;
            hall.enabled = false;

            Vector3 layloMorning = new Vector3(44f, 0f, 24f), momMorning = new Vector3(66f, 0f, -14f), dadMorning = new Vector3(74f, 0f, 46f);
            var ending = new GameObject("Ending").AddComponent<Ending>();
            ending.transform.SetParent(root, false);
            Share(ending);
            SetRef(ending, "topSpot", Spot("TopSpot", top, top + toDoor));
            SetRef(ending, "star", GameObject.FindGameObjectWithTag("Goal").transform);
            SetRef(ending, "starShot", Spot("Shot_Star", top + toDoor * 8f - side * 2.8f + Vector3.up * 1.1f, top + Vector3.up * 1.35f));
            SetRef(ending, "atTheDoor", atTheDoor);
            SetRef(ending, "dad", dad);
            SetRef(ending, "hallLight", hall);
            SetRef(ending, "mom", mom.GetComponent<Dancer>());
            SetRef(ending, "laylo", kid.GetComponent<Dancer>());
            SetRef(ending, "guest", guest.GetComponent<Dancer>());
            SetRef(ending, "grandma", grandma.GetComponent<GrandmaBehaviour>());
            SetRef(ending, "dadHall", Spot("DadHall", DadHall, DadDoor));
            SetRef(ending, "dadDoor", Spot("DadDoor", DadDoor, Vector3.zero));
            SetRef(ending, "momDoor", Spot("MomDoor", new Vector3(108f, 0f, 120f), DadDoor));
            SetRef(ending, "layloDoor", Spot("LayloDoor", new Vector3(108f, 0f, 84f), DadDoor));
            SetRef(ending, "doorShot", Spot("Shot_Door", top - toDoor * 6.5f + side * 3.4f + Vector3.up * 4.2f, new Vector3(120f, 58f, 80f)));
            SetRef(ending, "morning", morning);
            SetRef(ending, "familyShot", Spot("Shot_Family", new Vector3(135f, 70f, 22f), new Vector3(0f, 112f, 6f)));
            SetRef(ending, "momiqShot", Spot("Shot_Momiq", top + new Vector3(2.2f, 1.3f, 5.8f), top + new Vector3(-0.3f, 1.6f, -0.2f)));
            SetRef(ending, "grandmaShot", Spot("Shot_Grandma", new Vector3(26f, 74f, -92f), new Vector3(0f, 64f, -148f)));
            SetRef(ending, "layloMorning", Spot("LayloMorning", layloMorning, Vector3.zero));
            SetRef(ending, "momMorning", Spot("MomMorning", momMorning, Vector3.zero));
            SetRef(ending, "dadMorning", Spot("DadMorning", dadMorning, Vector3.zero));
            SetRef(ending, "television", tv);
        }

        // A body and a head, like the others, but without eyes that watch. Switched on by its scene.
        private static StoryActor BuildActor(string name, Transform parent, Vector3 position, float bodyCentre, Vector3 bodySize, float headHeight, float headSize, Material mat)
        {
            var person = new GameObject(name) { layer = LayerWatcher };
            person.transform.SetParent(parent, false);
            person.transform.position = position;
            var body = Prim(PrimitiveType.Capsule, "Body", person.transform, position + Vector3.up * bodyCentre, Quaternion.identity, bodySize, LayerWatcher, mat);
            Object.DestroyImmediate(body.GetComponent<Collider>());
            var head = new GameObject("Head") { layer = LayerWatcher }.transform;
            head.SetParent(person.transform, false);
            head.localPosition = Vector3.up * headHeight;
            var mesh = Prim(PrimitiveType.Sphere, "HeadMesh", head, head.position, Quaternion.identity, Vector3.one * headSize, LayerWatcher, mat);
            Object.DestroyImmediate(mesh.GetComponent<Collider>());
            var actor = person.AddComponent<StoryActor>();
            SetRef(actor, "head", head);
            person.SetActive(false);
            return actor;
        }

        private static StoryScreenUI BuildStoryScreen(Transform hudCanvas)
        {
            Font font = Letter();
            var root = UiNode("StoryScreen", hudCanvas, Vector2.zero);
            Stretch(root);
            var group = root.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            var black = UiNode("Black", root, Vector2.zero).gameObject.AddComponent<Image>();
            Stretch(black.rectTransform);
            black.color = Color.black;
            black.raycastTarget = false;
            Text Line(string name, float y, int size, Color color)
            {
                var text = UiNode(name, root, new Vector2(1600f, size * 1.6f)).gameObject.AddComponent<Text>();
                text.rectTransform.anchoredPosition = new Vector2(0f, y);
                text.font = font;
                text.fontSize = size;
                text.alignment = TextAnchor.MiddleCenter;
                text.color = color;
                text.raycastTarget = false;
                return text;
            }
            var ui = root.gameObject.AddComponent<StoryScreenUI>();
            SetRef(ui, "bigText", Line("Big", 54f, 116, new Color(1f, 0.93f, 0.75f)));
            Image divider = Picture("Divider", root, new Vector2(640f, 40f), DividerSprite(), Gold);
            divider.rectTransform.anchoredPosition = new Vector2(0f, -44f);
            SetRef(ui, "divider", divider);
            SetRef(ui, "smallText", Line("Small", -112f, 42, Faded));
            SetRef(ui, "hintText", Line("Hint", -420f, 30, new Color(0.72f, 0.67f, 0.6f)));
            return ui;
        }
    }
}
