using TwelveChimes.Core;
using TwelveChimes.UI;
using TwelveChimes.Watchers;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// Decides what somebody's face does, from what they are doing anyway, and mixes the shapes PersonLook has drawn.
    /// Nothing here changes a rule. But every silence that warns the ear can now be seen too: the mouth stops.
    /// </summary>
    public class FaceMoves
    {
        // The order in which PersonLook puts the shapes into the face.
        public const int Talk = 0, Shut = 1, Smile = 2, Sad = 3, Shapes = 4;
        private const int MidnightStage = 7;

        private readonly SkinnedMeshRenderer face;
        private readonly FaceTuning tuning;
        private readonly string speaker; // as in the subtitles
        private readonly GrandmaBehaviour grandma;
        private readonly MomBehaviour mom;
        private readonly GuestBehaviour guest;
        private readonly KidBehaviour kid;
        private readonly Dancer dancer;
        private readonly StartleReaction startle;
        private readonly bool wishes;
        private readonly float offset; // so that two people never move together
        private float mouth, mood, nextBlink;

        public FaceMoves(PersonLook person, SkinnedMeshRenderer face, FaceTuning tuning, string speaker)
        {
            this.face = face;
            this.tuning = tuning;
            this.speaker = speaker;
            grandma = person.GetComponent<GrandmaBehaviour>();
            mom = person.GetComponent<MomBehaviour>();
            guest = person.GetComponent<GuestBehaviour>();
            kid = person.GetComponent<KidBehaviour>();
            dancer = person.GetComponent<Dancer>();
            startle = person.GetComponent<StartleReaction>();
            wishes = speaker == "Laylo" && kid == null;
            offset = Mathf.Abs(person.name.GetHashCode() % 97);
            nextBlink = Time.time + Random.Range(0f, tuning.blinkEvery.y);
        }

        /// <param name="down">How far they look down (degrees).</param>
        public void Tick(float dt, float down)
        {
            if (face == null || dt <= 0f) return;
            mouth = Mathf.MoveTowards(mouth, Mouth(), dt * tuning.mouthSpeed);
            mood = Mathf.MoveTowards(mood, Mood(), dt * tuning.moodSpeed);

            if (Time.time > nextBlink + tuning.blinkTime) nextBlink = Time.time + Random.Range(tuning.blinkEvery.x, tuning.blinkEvery.y);
            float blink = Mathf.Sin(Mathf.Clamp01((Time.time - nextBlink) / tuning.blinkTime) * Mathf.PI);
            float lids = Startled ? 0f : tuning.lookingDown * Mathf.InverseLerp(tuning.downAngles.x, tuning.downAngles.y, down);

            Set(Talk, mouth);
            Set(Shut, Mathf.Max(blink, lids));
            Set(Smile, mood);
            Set(Sad, -mood);
        }

        private void Set(int shape, float amount) => face.SetBlendShapeWeight(shape, Mathf.Clamp01(amount) * 100f);

        private bool Startled => startle != null && startle.Active;
        private bool InTheRing => dancer != null && dancer.enabled && dancer.Phase != DancerPhase.Routine;

        private float Mouth()
        {
            if (SubtitleUI.Speaks(speaker)) return Syllables();
            if (InTheRing && dancer.Phase == DancerPhase.Shouting) return tuning.shouting;
            if (Startled) return tuning.surprised;
            // The guest's chatter: it stops a moment before she looks, and so does her mouth.
            if (guest != null && guest.enabled && guest.Phase == GuestPhase.Chatting) return Syllables();
            if (kid != null && kid.enabled && kid.Phase == KidPhase.Giggle) return Syllables();
            return 0f;
        }

        // No two syllables are the same, and now and then somebody takes a breath.
        private float Syllables()
        {
            float t = Time.time * tuning.syllables + offset;
            float wave = 0.5f - 0.5f * Mathf.Cos(t * Mathf.PI * 2f), loud = Mathf.PerlinNoise(t * 0.37f, offset);
            return loud < 0.25f ? 0f : Mathf.Lerp(tuning.opens.x, tuning.opens.y, wave * loud * 1.4f);
        }

        // Above 0 a smile, below 0 sadness.
        private float Mood()
        {
            if (StageClock.Instance != null && StageClock.Instance.StageIndex >= MidnightStage) return tuning.newYear;
            if (Startled) return 0f;
            if (InTheRing) return dancer.Phase == DancerPhase.Dancing || dancer.Phase == DancerPhase.Shouting ? tuning.dancing : 0f;
            if (grandma != null) return grandma.Phase == GrandmaPhase.Clapping ? tuning.clapping : 0f;
            if (mom != null && mom.enabled) return mom.Phase == MomPhase.ReadingPhone ? tuning.goodNews : mom.OnCall ? -tuning.badNews : 0f;
            if (guest != null && guest.enabled) return guest.Phase == GuestPhase.Chatting ? tuning.chatting : 0f;
            if (kid != null && kid.enabled)
                return kid.Phase switch { KidPhase.Giggle => tuning.giggling, KidPhase.Glancing => tuning.giggling, KidPhase.Leaving => -tuning.badNews, _ => tuning.playing };
            return wishes ? -tuning.wishing : 0f;
        }
    }
}
