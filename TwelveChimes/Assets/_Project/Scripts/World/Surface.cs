using UnityEngine;

namespace TwelveChimes.World
{
    public enum SurfaceKind { Wood, Branch, Card, Tinsel, Cloth }

    /// <summary>What an object is made of, for the sound of Momiq's steps and hands. It counts for everything below it, too.</summary>
    public class Surface : MonoBehaviour
    {
        [SerializeField] private SurfaceKind kind;
        public SurfaceKind Kind => kind;
        [Tooltip("On: it is only made of this inside the rectangle (world X and Z), for a carpet that lies on a floor.")]
        [SerializeField] private bool onlyInside;
        [SerializeField] private Rect inside;

        /// <summary>Whatever has no Surface is wood (floor, furniture).</summary>
        public static SurfaceKind Of(Component thing, Vector3 at)
        {
            var s = thing != null ? thing.GetComponentInParent<Surface>() : null;
            return s != null && (!s.onlyInside || s.inside.Contains(new Vector2(at.x, at.z))) ? s.kind : SurfaceKind.Wood;
        }
    }
}
