using TwelveChimes.Core;
using UnityEngine;
using UnityEngine.AI;

namespace TwelveChimes.Watchers
{
    /// <summary>
    /// Makes a person react to a loud noise (GameEvents.OnLoudNoise, e.g. a candy crashing down), or to
    /// Mom shouting at Mosh in the tree or a crystal glass ringing (GameEvents.OnEveryoneLooks):
    /// they stop where they are, and after a short delay stare at the tree where the noise came
    /// from, seeing like any other look, then go back to their routine. Their own behaviour script
    /// keeps running underneath; this only takes over the head, the walking and the watching.
    /// </summary>
    [DefaultExecutionOrder(-5)] // turns the head before the Watcher checks what it sees
    [RequireComponent(typeof(Watcher))]
    public class StartleReaction : MonoBehaviour
    {
        private enum Step { None, Hearing, Looking, Returning }

        [Tooltip("Drag Settings/StartleTuning here.")]
        [SerializeField] private StartleTuning tuning;
        [Tooltip("The head that turns (the Watcher's Eyes are a child of it).")]
        [SerializeField] private Transform head;

        private Watcher watcher;
        private NavMeshAgent agent;
        private Step step;
        private float stepStart, savedSpeed, delay, lookTime;
        private bool speedSaved;
        private Vector3 lookPoint;
        private Quaternion startledRotation;

        /// <summary>True from the noise until they are back to their routine (sounds like knitting clicks pause meanwhile).</summary>
        public bool Active => step != Step.None;
        /// <summary>True while they stare at the tree.</summary>
        public bool Looking => step == Step.Looking;

        private void Awake()
        {
            watcher = GetComponent<Watcher>();
            agent = GetComponent<NavMeshAgent>();
            if (tuning == null || head == null)
            {
                Debug.LogError("StartleReaction: fill in Tuning and Head.", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            GameEvents.OnLoudNoise += Hear;
            GameEvents.OnEveryoneLooks += Stare;
        }

        private void OnDisable()
        {
            GameEvents.OnLoudNoise -= Hear;
            GameEvents.OnEveryoneLooks -= Stare;
            if (step != Step.None) Finish();
        }

        private void Hear(Vector3 where, Vector3 from)
        {
            if (Vector3.Distance(transform.position, where) <= tuning.hearingRange) Stare(from, tuning.reactionDelay, tuning.lookTime);
        }

        // Stop, and from "after" seconds on look at the point for "seconds".
        private void Stare(Vector3 point, float after, float seconds)
        {
            if (!enabled || Watcher.EveryoneAtTheTv) return;
            lookPoint = point;
            delay = after;
            lookTime = seconds;
            if (step == Step.Looking) { stepStart = Time.time; return; } // already staring: stare longer
            if (step == Step.Returning) watcher.Startled = false;
            SetStep(Step.Hearing);
            watcher.AboutToStare = true;
            if (agent != null && !speedSaved) { savedSpeed = agent.speed; speedSaved = true; }
            HoldStill();
        }

        // After the person's own script has moved the head this frame, so this wins.
        private void LateUpdate()
        {
            float elapsed = Time.time - stepStart;
            switch (step)
            {
                case Step.Hearing:
                    HoldStill();
                    if (elapsed >= delay)
                    {
                        startledRotation = head.rotation;
                        watcher.Startled = true;
                        watcher.AboutToStare = false;
                        SetStep(Step.Looking);
                    }
                    break;

                case Step.Looking:
                    HoldStill();
                    Vector3 d = lookPoint - head.position;
                    if (d.sqrMagnitude > 1e-6f)
                        startledRotation = Quaternion.Slerp(startledRotation, Quaternion.LookRotation(d, Vector3.up),
                            1f - Mathf.Exp(-tuning.lookTurnSharpness * Time.deltaTime));
                    head.rotation = startledRotation;
                    if (elapsed >= lookTime)
                    {
                        watcher.Startled = false;
                        RestoreSpeed();
                        SetStep(Step.Returning);
                    }
                    break;

                case Step.Returning:
                    // Blend from the stare back to wherever their own script puts the head now.
                    float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, tuning.returnTime));
                    head.rotation = Quaternion.Slerp(startledRotation, head.rotation, Mathf.SmoothStep(0f, 1f, t));
                    if (t >= 1f) SetStep(Step.None);
                    break;
            }
        }

        private void HoldStill()
        {
            if (agent == null || !agent.enabled || !agent.isOnNavMesh) return;
            agent.speed = 0f;
            agent.velocity = Vector3.zero;
        }

        private void RestoreSpeed()
        {
            if (agent != null && speedSaved) agent.speed = savedSpeed;
            speedSaved = false;
        }

        private void Finish()
        {
            watcher.Startled = watcher.AboutToStare = false;
            RestoreSpeed();
            step = Step.None;
        }

        private void SetStep(Step next)
        {
            step = next;
            stepStart = Time.time;
        }
    }
}
