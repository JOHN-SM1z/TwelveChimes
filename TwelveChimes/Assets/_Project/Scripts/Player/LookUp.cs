using Unity.Cinemachine;
using UnityEngine;

namespace TwelveChimes.Player
{
    /// <summary>
    /// Lets the player look up the tree: to the next branch, and from the room to the star. An orbit alone can't do that,
    /// because to look up steeply the camera would have to go down through the floor. So the camera goes down only until it
    /// is just above the ground (or, high up, to a lowest angle), stays there and tilts up instead. Momiq moves toward the
    /// lower edge of the picture, but never out of it.
    /// Goes on the camera that follows Momiq. The Deoccluder must see the place the camera really gets, so this wakes up first:
    /// Cinemachine asks its extensions in that order.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(CinemachineOrbitalFollow))]
    public class LookUp : CinemachineExtension
    {
        [Tooltip("The camera never goes lower round Momiq than this angle.")]
        [SerializeField] private float lowestOrbit = -10f;
        [Tooltip("How far it tilts up at the end of the look axis. More than 18 and Momiq leaves the picture.")]
        [SerializeField] private float mostTilt = 17f;
        [Tooltip("It stays this far above what is under it.")]
        [SerializeField] private float aboveGround = 0.45f;
        [Tooltip("What counts as ground: the same layers as the Deoccluder's.")]
        [SerializeField] private LayerMask ground = 0;
        [Tooltip("Branches don't count: they dissolve in front of the camera.")]
        [SerializeField] private string ignoreTag = "Branch";

        private const float Above = 1.5f; // the ground is looked for from this far above Momiq's feet
        private readonly RaycastHit[] hits = new RaycastHit[8];
        private CinemachineOrbitalFollow orbit;
        private MomiqController trackedMomiq;
        private float lowest, tilt;
        private bool known;

        protected override void OnEnable()
        {
            base.OnEnable();
            Transform target = ComponentOwner.Follow;
            if (target != null && target.TryGetComponent(out trackedMomiq))
                trackedMomiq.Teleported += ResetCamera;
        }

        private void OnDisable()
        {
            if (trackedMomiq != null) trackedMomiq.Teleported -= ResetCamera;
        }

        // Instant relocation starts a fresh camera solve at the destination.
        private void ResetCamera()
        {
            ComponentOwner.PreviousStateIsValid = false;
            known = false; // how low it may go is a question of the place, too
        }

        protected override void PostPipelineStageCallback(CinemachineVirtualCameraBase vcam, CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
        {
            if (orbit == null && !TryGetComponent(out orbit)) return;
            if (stage == CinemachineCore.Stage.Body)
            {
                float down = orbit.VerticalAxis.Value, radius = orbit.Radius * orbit.RadialAxis.Value;
                Quaternion round = Quaternion.Euler(0f, orbit.HorizontalAxis.Value, 0f);
                Vector3 From(float angle) => round * Quaternion.Euler(angle, 0f, 0f) * Vector3.back * radius;
                Vector3 feet = state.RawPosition - From(down);
                float free = Mathf.Max(lowestOrbit, GroundAngle(feet, feet + From(lowestOrbit), radius));
                // Eased, or the picture would jump whenever the camera swings over the edge of a table.
                lowest = known && deltaTime >= 0f ? Mathf.Lerp(free, lowest, Mathf.Exp(-8f * deltaTime)) : free;
                known = true;
                tilt = down < lowest ? mostTilt * Mathf.InverseLerp(lowest, orbit.VerticalAxis.Range.x, down) : 0f;
                if (down < lowest) state.RawPosition = feet + From(lowest);
            }
            else if (stage == CinemachineCore.Stage.Aim && tilt > 0f) state.RawOrientation *= Quaternion.Euler(-tilt, 0f, 0f);
        }

        private float GroundAngle(Vector3 feet, Vector3 eye, float radius)
        {
            int count = Physics.RaycastNonAlloc(new Vector3(eye.x, feet.y + Above, eye.z), Vector3.down, hits, Above + radius, ground, QueryTriggerInteraction.Ignore);
            float top = float.NegativeInfinity;
            for (int i = 0; i < count; i++) if (!hits[i].collider.CompareTag(ignoreTag)) top = Mathf.Max(top, hits[i].point.y);
            return float.IsNegativeInfinity(top) ? lowestOrbit : Mathf.Asin(Mathf.Clamp((top + aboveGround - feet.y) / radius, -1f, 1f)) * Mathf.Rad2Deg;
        }
    }
}
