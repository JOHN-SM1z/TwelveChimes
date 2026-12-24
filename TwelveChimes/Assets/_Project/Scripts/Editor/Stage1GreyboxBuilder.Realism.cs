using TwelveChimes.Player;
using TwelveChimes.World;
using UnityEditor;
using UnityEngine;

namespace TwelveChimes.EditorTools
{
    // Phase 9: how the finished level looks and sounds. It runs last, on what the other files have built, and only adds
    // pictures and sounds: no collider, layer or position that the game's rules depend on is changed here.
    public static partial class Stage1GreyboxBuilder
    {
        private static void BuildRealism(GameObject momiq, GameObject camera)
        {
            BuildLight(camera, momiq.transform); // Stage1GreyboxBuilder.Light.cs
            DressTree(GameObject.Find("Tree").transform); // Stage1GreyboxBuilder.Tree.cs
            DressFaces(); // Stage1GreyboxBuilder.Faces.cs
            DressGarlandButton();
            DressRoom(); // Stage1GreyboxBuilder.Room.cs
            DressPeople(); // Stage1GreyboxBuilder.People.cs
            BuildCatchHand(); // Stage1GreyboxBuilder.Hand.cs
            NameSurfaces();
            BuildMomiqSounds(momiq);
            BuildRoomSound(momiq); // Stage1GreyboxBuilder.Sound.cs
            BuildTitle(camera); // Stage1GreyboxBuilder.Title.cs
        }

        // ---------------- Momiq's sounds ----------------

        // What sounds different from wood (the floor and the furniture).
        private static void NameSurfaces()
        {
            foreach (var bend in Object.FindObjectsByType<BranchBend>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Made(bend, SurfaceKind.Branch);
            foreach (var strand in Object.FindObjectsByType<TinselStrand>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Made(strand, SurfaceKind.Tinsel);
            foreach (var carpet in Object.FindObjectsByType<WallCarpet>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Made(carpet, SurfaceKind.Cloth);
            foreach (var c in Object.FindObjectsByType<BoxCollider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (c.name.StartsWith("Gift_") || c.name.StartsWith("Book_") || c.name.StartsWith("Album_")) Made(c, SurfaceKind.Card);
        }

        private static void Made(Component thing, SurfaceKind kind, Rect? inside = null)
        {
            var surface = thing.gameObject.AddComponent<Surface>();
            var so = new SerializedObject(surface);
            so.FindProperty("kind").enumValueIndex = (int)kind;
            so.FindProperty("onlyInside").boolValue = inside.HasValue;
            if (inside.HasValue) so.FindProperty("inside").rectValue = inside.Value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildMomiqSounds(GameObject momiq)
        {
            var source = momiq.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f; // the camera always hangs right behind him
            source.priority = 100;
            var sounds = momiq.AddComponent<MomiqSounds>();
            SetRef(sounds, "controller", momiq.GetComponent<MomiqController>());
            SetRef(sounds, "grip", momiq.GetComponent<GripSystem>());
            SetRef(sounds, "movement", LoadOrCreate<MomiqTuning>(SettingsDir + "/MomiqTuning.asset"));
            SetRef(sounds, "tuning", LoadOrCreate<MomiqSoundTuning>(SettingsDir + "/MomiqSoundTuning.asset"));
            SetRef(sounds, "source", source);
        }
    }
}
