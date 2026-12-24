using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// Numbers for the 10 PM garland: how much a lit bulb exposes Momiq, how much the dark hides
    /// him, and how the bulbs look and sound. Distances are at the game's 60x scale.
    /// Create: right-click in Settings > Create > Twelve Chimes > Garland Tuning.
    /// </summary>
    [CreateAssetMenu(fileName = "GarlandTuning", menuName = "Twelve Chimes/Garland Tuning")]
    public class GarlandTuning : ScriptableObject
    {
        [Header("Light and suspicion (only when Momiq moves; frozen is always safe)")]
        [Tooltip("Momiq is LIT when any part of him is within this distance (units) of a lit bulb. Branches are only 2.8 apart, so above about 2.3 almost nothing stays dark. Run Tools > Twelve Chimes > Check Garland Light after changing it.")]
        [Min(0f)] public float glowRadius = 2f;
        [Tooltip("Suspicion grows this many times faster while he is lit.")]
        [Min(0f)] public float litMultiplier = 1.5f;
        [Tooltip("Suspicion grows this many times as fast in the dark (0.5 = half speed).")]
        [Min(0f)] public float darkMultiplier = 0.5f;

        [Header("Heat (this is what makes a lit spot a bad place to stop)")]
        [Tooltip("Momiq is in the HEAT when any part of him is within this distance (units) of a hot bulb. Above about 1.4 the cool part of a branch gets shorter than 1 unit. Run Tools > Twelve Chimes > Check Branch Reach after changing it.")]
        [Min(0f)] public float heatRadius = 1.2f;
        [Tooltip("Grip lost per second in the heat, on top of hanging. Standing does not refill grip there. 20 = 5 seconds from full.")]
        [Min(0f)] public float heatGripDrain = 20f;
        [Tooltip("A bulb is hot only this long (s) after it lights up: time to react.")]
        [Min(0f)] public float warmUpTime = 0.4f;
        [Tooltip("Grip at 0 while standing in the heat: he hops along the branch, away from the bulb. Speed (units/s) along the branch.")]
        [Min(0f)] public float heatHopSpeed = 5f;
        [Tooltip("Upward speed (units/s) of that hop.")]
        [Min(0f)] public float heatHopUp = 3f;
        [Tooltip("Seconds without steering during that hop.")]
        [Min(0f)] public float heatHopTime = 0.2f;

        [Header("Light modes (each one asks for a different rhythm)")]
        [Tooltip("Blink: the two strings swap every this many seconds.")]
        [Min(0.5f)] public float blinkInterval = 2.5f;
        [Tooltip("Chase: this many bulbs in a row are lit and run up the garland.")]
        [Range(1, 13)] public int chaseGroup = 3;
        [Tooltip("Chase: a new lit group follows this many bulbs behind the last one (14 = every 7 branches). Must be bigger than Chase Group.")]
        [Min(2)] public int chaseRepeat = 14;
        [Tooltip("Chase: seconds until the lit group moves up by one bulb.")]
        [Min(0.5f)] public float chaseStep = 0.8f;
        [Tooltip("Fade: seconds for all bulbs to brighten and dim once. They are lit and hot only in the brighter half.")]
        [Min(2f)] public float fadePeriod = 6f;

        [Header("Switching to the next mode (Laylo presses the button)")]
        [Tooltip("After the click the whole garland stays dark this long (s): a short gift, everything is dark and cool.")]
        [Min(0.5f)] public float blackoutTime = 0.6f;
        [Tooltip("After Laylo has left (the phone call), the garland switches by itself every this many seconds.")]
        [Min(2f)] public float autoSwitchGap = 10f;
        [Tooltip("Volume of the button's click.")]
        [Range(0f, 1f)] public float clickVolume = 0.9f;

        [Header("Bulbs")]
        [Tooltip("Seconds a bulb takes to light up or go out.")]
        [Min(0.01f)] public float switchTime = 0.25f;
        [Tooltip("Colour of a lit bulb and its light.")]
        public Color litColor = new Color(1f, 0.72f, 0.35f);
        [Tooltip("How strongly a lit bulb shines (its own surface).")]
        [Min(0f)] public float emission = 1.4f;
        [Tooltip("A lit bulb is this much bigger than a dark one (0.25 = 25%), so light is not shown by colour alone.")]
        [Range(0f, 1f)] public float litSwell = 0.25f;

        [Header("Real lights (the expensive part)")]
        [Tooltip("Only this many lit bulbs, the nearest to Momiq, cast real light. The others only look bright.")]
        [Range(0, 14)] public int realLights = 6;
        [Tooltip("Reach of a bulb's real light (units). A bit more than Glow Radius, because light fades out toward its edge.")]
        [Min(0f)] public float lightRange = 4f;
        [Tooltip("Brightness of a bulb's real light.")]
        [Min(0f)] public float lightIntensity = 8f;

        [Header("The room at 10 PM")]
        [Tooltip("The ceiling lamp goes off: the main light drops to this share of its brightness.")]
        [Range(0f, 1f)] public float roomLight = 0.3f;
        [Tooltip("The soft light from everywhere drops to this share.")]
        [Range(0f, 1f)] public float roomAmbient = 0.45f;
        [Tooltip("The sky behind the room drops to this share, so it looks like night.")]
        [Range(0f, 1f)] public float skyLight = 0.08f;
        [Tooltip("Seconds the room takes to go dark.")]
        [Min(0.01f)] public float roomFadeTime = 2f;

        [Header("Hum")]
        [Tooltip("Volume of the hum right next to a lit bulb. It never stops, so it must stay quieter than Grandma's needles: their silence is the warning.")]
        [Range(0f, 1f)] public float humVolume = 0.12f;
        [Tooltip("The hum fades to silence at this distance (units) from the nearest lit bulb.")]
        [Min(0.1f)] public float humRange = 4f;
    }
}
