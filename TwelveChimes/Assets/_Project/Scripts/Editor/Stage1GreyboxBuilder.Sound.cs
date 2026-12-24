using TwelveChimes.Core;
using TwelveChimes.Player;
using TwelveChimes.Watchers;
using TwelveChimes.World;
using UnityEngine;

namespace TwelveChimes.EditorTools
{
    // Phase 9, item 7: the room's own sounds and the music box. Both are made from numbers when the game starts.
    public static partial class Stage1GreyboxBuilder
    {
        private static void BuildRoomSound(GameObject momiq)
        {
            var tuning = LoadOrCreate<RoomSoundTuning>(SettingsDir + "/RoomSoundTuning.asset");
            var root = new GameObject("RoomSound");
            AudioSource Speaker(string name, Vector3 at, float in3D)
            {
                var go = new GameObject(name);
                go.transform.SetParent(root.transform, false);
                go.transform.position = at;
                var source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = in3D;
                source.dopplerLevel = 0f;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = 20f;
                source.maxDistance = 200f;
                return source;
            }
            var sound = root.AddComponent<RoomSound>();
            SetRef(sound, "tuning", tuning);
            SetRef(sound, "room", Speaker("Hum", Vector3.zero, 0f));
            SetRef(sound, "window", Speaker("WindAtTheWindow", new Vector3(12f, 84f, 172f), 0.85f));
            SetRef(sound, "tree", Speaker("Creaks", Vector3.zero, 0.8f));
            SetRef(sound, "momiq", momiq.transform);

            GameObject.FindWithTag("MainCamera").AddComponent<MixLimiter>(); // next to the listener: every sound goes through it

            var box = new GameObject("MusicBox").AddComponent<MusicBox>();
            SetRef(box, "tuning", tuning);
            SetRef(box, "momiq", momiq.GetComponent<MomiqController>());
            SetRef(box, "grandma", Object.FindFirstObjectByType<GrandmaBehaviour>());
            SetRef(box, "guest", Object.FindFirstObjectByType<GuestBehaviour>(FindObjectsInactive.Include));
        }
    }
}
