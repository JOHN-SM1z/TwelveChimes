using UnityEngine;

namespace TwelveChimes.Core
{
    /// <summary>
    /// The last thing every sound goes through (it sits next to the AudioListener): makes the whole game a little louder and
    /// holds down the loudest moments, so a stomp, a crash and a shout at the same time never crackle.
    /// It looks 2 ms ahead, so it turns down before the loud sound arrives and not after it.
    /// </summary>
    [RequireComponent(typeof(AudioListener))]
    public class MixLimiter : MonoBehaviour
    {
        [Tooltip("How much louder everything is, in decibels. 0 = as the sounds are.")]
        [SerializeField, Range(-12f, 12f)] private float gainDb = 2.5f;
        [Tooltip("Nothing gets louder than this, in decibels below the loudest a computer can play.")]
        [SerializeField, Range(-12f, 0f)] private float ceilingDb = -1.5f;
        [Tooltip("Seconds until it is back to normal after a loud sound. Too short sounds like pumping.")]
        [SerializeField, Min(0.02f)] private float release = 0.18f;

        private const float LookAhead = 0.002f;

        /// <summary>How far it turned down at its strongest since the last time this was read (1 = not at all). For tests.</summary>
        public float TakeStrongest() { float s = strongest; strongest = 1f; return s; }

        // Everything below is used by the audio thread, which must not call Unity.
        private volatile int rate = 48000;
        private float gain = 1f, ceiling = 1f, releaseStep;
        private float strongest = 1f;
        private float[] waiting = System.Array.Empty<float>(); // the sound of the last 2 ms
        private float[] turns = System.Array.Empty<float>();   // how far to turn down, for the same 2 ms
        private int at, builtFor, builtChannels;
        private float held = 1f;
        private double sum;

        private void Awake() => Prepare();
        private void OnValidate() => Prepare();
        private void OnEnable() => AudioSettings.OnAudioConfigurationChanged += DeviceChanged;
        private void OnDisable() => AudioSettings.OnAudioConfigurationChanged -= DeviceChanged;
        private void DeviceChanged(bool deviceWasChanged) => Prepare(); // other headphones can have another sample rate

        private void Prepare()
        {
            rate = Mathf.Max(8000, AudioSettings.outputSampleRate);
            gain = Mathf.Pow(10f, gainDb / 20f);
            ceiling = Mathf.Pow(10f, ceilingDb / 20f);
            releaseStep = 1f - Mathf.Exp(-1f / (release * rate));
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            if (channels < 1) return;
            if (builtFor != rate || builtChannels != channels)
            {
                int length = Mathf.Max(1, (int)(LookAhead * rate));
                waiting = new float[length * channels];
                turns = new float[length];
                for (int i = 0; i < length; i++) turns[i] = 1f;
                sum = length;
                at = 0;
                held = 1f;
                builtFor = rate;
                builtChannels = channels;
            }

            for (int i = 0; i + channels <= data.Length; i += channels)
            {
                float peak = 0f;
                for (int c = 0; c < channels; c++)
                {
                    float a = data[i + c] < 0f ? -data[i + c] : data[i + c];
                    if (a > peak) peak = a;
                }
                peak *= gain;
                held += (1f - held) * releaseStep;
                float needed = peak > ceiling ? ceiling / peak : 1f;
                if (needed < held) held = needed;

                // The average over the 2 ms glides down to the value the loud moment needs just when that moment comes out.
                sum += held - turns[at];
                turns[at] = held;
                float turn = (float)(sum / turns.Length);
                if (turn < strongest) strongest = turn;
                for (int c = 0; c < channels; c++)
                {
                    int slot = at * channels + c;
                    float x = waiting[slot] * gain * turn;
                    waiting[slot] = data[i + c];
                    data[i + c] = x > 1f ? 1f : x < -1f ? -1f : x;
                }
                if (++at == turns.Length) at = 0;
            }
        }
    }
}
