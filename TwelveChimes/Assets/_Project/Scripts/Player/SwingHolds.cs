using UnityEngine;

namespace TwelveChimes.Player
{
    /// <summary>
    /// Something Momiq hangs from that swings (a glass bauble). While he holds it, his move
    /// input pumps the swing instead of shimmying or climbing, and letting go keeps its speed.
    /// An interface so the Player code doesn't depend on the World code that implements it.
    /// </summary>
    public interface ISwingHold
    {
        /// <summary>How far the hold leans from hanging straight down right now, as a world rotation.</summary>
        Quaternion Tilt { get; }

        /// <summary>Push the swing toward this horizontal world direction this frame (length 0–1).</summary>
        void Pump(Vector3 worldDirection);

        /// <summary>Momiq lands on it with this velocity: the swing takes some of it.</summary>
        void Nudge(Vector3 worldVelocity);
    }

    /// <summary>
    /// A collider with its own idea of where and how Momiq hangs from it. GrabHold asks this
    /// first (on the collider or a parent) before its built-in branch and box rules.
    /// </summary>
    public interface IHoldProvider
    {
        bool TryCreateHold(Collider hit, Vector3 momiqCenter, MomiqTuning tuning, out GrabHold hold);
    }
}
