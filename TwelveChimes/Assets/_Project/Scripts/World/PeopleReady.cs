using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// Draws everybody while the scene loads, also those who only come later in the evening. Otherwise the game would
    /// stand still for a moment whenever somebody walks in.
    /// </summary>
    [DefaultExecutionOrder(-300)] // before the people themselves wake up
    public class PeopleReady : MonoBehaviour
    {
        private void Awake()
        {
            foreach (PersonLook person in FindObjectsByType<PersonLook>(FindObjectsInactive.Include, FindObjectsSortMode.None)) person.Prepare();
        }

        private void OnDestroy() => PersonLook.Forget();
    }
}
