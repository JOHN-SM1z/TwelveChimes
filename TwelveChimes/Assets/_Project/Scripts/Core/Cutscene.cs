using System.Collections;
using TwelveChimes.Player;
using TwelveChimes.UI;
using TwelveChimes.World;
using Unity.Cinemachine;
using UnityEngine;

namespace TwelveChimes.Core
{
    /// <summary>
    /// What the story scenes share: the player's hands are off, the camera stands where a marker stands, people
    /// talk in subtitles, and Jump goes on to the next line. Used by OpeningWish and Ending.
    /// </summary>
    public abstract class Cutscene : MonoBehaviour
    {
        [Header("Shared by the story scenes")]
        [SerializeField] protected MomiqController momiq;
        [Tooltip("The Cinemachine Brain on the Main Camera. Off during a scene, so the camera stays at its marker.")]
        [SerializeField] private CinemachineBrain cameraBrain;
        [SerializeField] protected StoryScreenUI screen;
        [SerializeField] private SubtitleUI subtitles;
        [Tooltip("Plays the short voice sounds. A 2D AudioSource on this object.")]
        [SerializeField] protected AudioSource voice;
        [Tooltip("Voice loudness.")]
        [Range(0f, 1f)] [SerializeField] private float voiceVolume = 0.5f;

        // The jump at the star must not skip the first words after it.
        private const float DeafAtStart = 1f;

        /// <summary>A story scene is on: the player can't steer Momiq.</summary>
        public static bool Playing { get; private set; }

        protected MomiqInput input;
        private AudioClip murmurClip, chirpClip;
        private float startedAt;

        /// <summary>Jump, but not in the first moment of a scene.</summary>
        protected bool GoesOn => input.SkipPressed && !input.InMenu && Time.time - startedAt > DeafAtStart;

        protected bool SharedFieldsFilled => momiq != null && cameraBrain != null && screen != null && subtitles != null && voice != null;

        protected virtual void Awake()
        {
            if (!SharedFieldsFilled)
            {
                Debug.LogError($"{GetType().Name}: fill in every field.", this);
                enabled = false;
                return;
            }
            input = momiq.GetComponent<MomiqInput>();
            murmurClip = StoryCall.MakePlaceholderVoice(0.3f, 170f, 5f);
            chirpClip = StoryCall.MakePlaceholderVoice(0.12f, 900f, 0f);
        }

        protected virtual void OnDisable() { if (Playing) GiveBack(); }

        protected void TakeOver()
        {
            Playing = true;
            startedAt = Time.time;
            input.Blocked = true;
        }

        /// <summary>The player steers again, and the camera follows Momiq again.</summary>
        protected void GiveBack()
        {
            Playing = false;
            if (input != null) input.Blocked = false;
            if (cameraBrain != null) cameraBrain.enabled = true;
            if (subtitles != null) subtitles.Hide(this);
        }

        /// <summary>Puts the camera where the marker stands.</summary>
        protected void Shot(Transform marker)
        {
            cameraBrain.enabled = false;
            cameraBrain.transform.SetPositionAndRotation(marker.position, marker.rotation);
        }

        /// <summary>Waits, but Jump ends it.</summary>
        protected IEnumerator Pause(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end)
            {
                yield return null;
                if (GoesOn) yield break;
            }
        }

        /// <summary>Some lines of a dialogue. <paramref name="count"/> below 0 = all the rest.</summary>
        protected IEnumerator Say(StoryDialogue dialogue, int from = 0, int count = -1)
        {
            int end = count < 0 ? dialogue.lines.Length : Mathf.Min(dialogue.lines.Length, from + count);
            for (int i = from; i < end; i++)
            {
                StoryDialogue.Line line = dialogue.lines[i];
                if (string.IsNullOrWhiteSpace(line.text)) continue;
                line.PlayVoice(voice, line.muffled ? murmurClip : chirpClip, voiceVolume);
                subtitles.Show(this, line.speaker, line.color, line.text);
                yield return Pause(dialogue.LineTime(line));
                if (line.recording != null) voice.Stop();
                subtitles.Hide(this);
                yield return new WaitForSeconds(dialogue.gapBetweenLines);
            }
        }
    }
}
