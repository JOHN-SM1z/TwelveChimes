using UnityEngine;

namespace TwelveChimes.World
{
    public enum SurfaceKind { Wood, Branch, Card, Tinsel, Cloth }

    /// <summary>What an object is made of, for the sound of Momiq's steps and hands. It counts for everything below it, too.</summary>
    public class Surface : MonoBehaviour
    {
        [SerializeField] private SurfaceKind kind;
        public SurfaceKind Kind => kind;

        /// <summary>Whatever has no Surface is wood (floor, furniture).</summary>
        public static SurfaceKind Of(Component thing)
        {
            var s = thing != null ? thing.GetComponentInParent<Surface>() : null;
            return s != null ? s.kind : SurfaceKind.Wood;
        }
    }
}
