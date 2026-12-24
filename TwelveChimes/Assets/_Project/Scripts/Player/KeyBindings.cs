using System;
using System.Collections;
using System.Collections.Generic;
using TwelveChimes.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace TwelveChimes.Player
{
    /// <summary>
    /// The player's own keys. Changed keys are laid over the MomiqControls asset (never written into it) and kept in
    /// the settings file. If a key is already used for something else, the two swap, so nothing is left without a key.
    /// </summary>
    public class KeyBindings
    {
        public readonly struct Key
        {
            public readonly string Name;
            public readonly InputAction Action;
            public readonly int Index; // which of the action's bindings

            public Key(string name, InputAction action, int index) { Name = name; Action = action; Index = index; }
        }

        // What the actions are called in the menu.
        private static readonly Dictionary<string, string> Names = new Dictionary<string, string>
        {
            ["Move up"] = "Walk forward", ["Move down"] = "Walk back", ["Move left"] = "Walk left", ["Move right"] = "Walk right",
            ["Mirror"] = "Look into a glass ball",
        };

        private const string KeyboardGroup = "Keyboard&Mouse", GamepadGroup = "Gamepad";

        private const float LetGoTime = 3f; // a trigger that never quite comes back must not block the menu

        private readonly InputActionMap map;

        public KeyBindings(InputActionMap actions)
        {
            map = actions;
            // Also removes keys that an earlier Play session in the Editor left on the asset.
            try
            {
                if (string.IsNullOrEmpty(GameSettings.Current.keys)) map.RemoveAllBindingOverrides();
                else map.LoadBindingOverridesFromJson(GameSettings.Current.keys);
            }
            catch (ArgumentException)
            {
                map.RemoveAllBindingOverrides();
                GameSettings.Current.keys = string.Empty;
                Debug.LogWarning("Saved controls could not be read. Using the default controls.");
            }
        }

        /// <summary>Every key the player can change. Looking around and the pause key stay as they are.</summary>
        public List<Key> List(bool gamepad)
        {
            var keys = new List<Key>();
            foreach (InputAction action in map.actions)
            {
                if (action.name == "Look" || action.name == "Pause") continue;
                int nth = 0;
                for (int i = 0; i < action.bindings.Count; i++)
                {
                    InputBinding binding = action.bindings[i];
                    if (binding.isComposite || !InGroup(binding, gamepad)) continue;
                    nth++;
                    string name = binding.isPartOfComposite ? $"{action.name} {binding.name}" : action.name;
                    if (Names.TryGetValue(name, out string nice)) name = nice;
                    if (nth > 1 && !binding.isPartOfComposite) name += " (second key)";
                    // A whole stick can't be exchanged for a button.
                    if (gamepad && action.name == "Move") continue;
                    keys.Add(new Key(name, action, i));
                }
            }
            return keys;
        }

        public string Shown(Key key) => Shown(key.Action, key.Index);

        private static string Shown(InputAction action, int index)
        {
            bool mouse = action.bindings[index].effectivePath.StartsWith("<Mouse>");
            string name = mouse ? "Mouse " + action.GetBindingDisplayString(index, InputBinding.DisplayStringOptions.DontUseShortDisplayNames).ToLowerInvariant()
                : action.GetBindingDisplayString(index); // "Mouse right button" says more than "RMB"
            return Words.Get(name, mayBeMissing: true);
        }

        /// <summary>"Space / A": the keyboard key and the gamepad button for an action, as they are set now.</summary>
        public string Hint(string actionName)
        {
            InputAction action = map.FindAction(actionName, true);
            string keyboard = null, gamepad = null;
            for (int i = 0; i < action.bindings.Count; i++)
            {
                if (keyboard == null && InGroup(action.bindings[i], false)) keyboard = Shown(action, i);
                if (gamepad == null && InGroup(action.bindings[i], true)) gamepad = Shown(action, i);
            }
            return $"{keyboard} / {gamepad}";
        }

        /// <summary>"Space", or the gamepad's button for the same action, as it is set now.</summary>
        public string Hint(string actionName, bool gamepad)
        {
            InputAction action = map.FindAction(actionName, true);
            for (int i = 0; i < action.bindings.Count; i++)
                if (InGroup(action.bindings[i], gamepad)) return Shown(action, i);
            return "";
        }

        /// <summary>One key of a direction: Part("Move", "up") is "W".</summary>
        public string Part(string actionName, string part)
        {
            InputAction action = map.FindAction(actionName, true);
            for (int i = 0; i < action.bindings.Count; i++)
                if (action.bindings[i].isPartOfComposite && action.bindings[i].name == part) return Shown(action, i);
            return "";
        }

        /// <summary>Waits for a key press and release. Escape or the controller's menu button cancels.</summary>
        public IEnumerator Change(Key key, bool gamepad)
        {
            string before = key.Action.bindings[key.Index].effectivePath;
            bool wasOn = map.enabled;
            InputControl chosen = null;
            map.Disable(); // the Input System only changes keys of actions that are off
            try
            {
                bool changed;
                using (var wait = key.Action.PerformInteractiveRebinding(key.Index)
                    .WithCancelingThrough(gamepad ? "<Gamepad>/start" : "<Keyboard>/escape")
                    .WithControlsExcluding("<Mouse>/position").WithControlsExcluding("<Mouse>/delta").WithControlsExcluding("<Mouse>/scroll")
                    .WithControlsExcluding("<Pointer>/position").WithControlsExcluding("<Pointer>/delta")
                    .WithControlsExcluding("<Keyboard>/anyKey").WithControlsExcluding("<Gamepad>/start")
                    // PlayStation pads report each trigger twice. Only the one the game itself uses, or swapping wouldn't find it.
                    .WithControlsExcluding("<Gamepad>/leftTriggerButton").WithControlsExcluding("<Gamepad>/rightTriggerButton")
                    .WithMatchingEventsBeingSuppressed(false) // read when the chosen button is released
                    .OnComplete(done => chosen = done.selectedControl)
                    .OnCancel(_ => chosen ??= gamepad ? Gamepad.current?.startButton : Keyboard.current?.escapeKey))
                {
                    if (gamepad) wait.WithControlsHavingToMatchPath("<Gamepad>");
                    else wait.WithControlsHavingToMatchPath("<Keyboard>").WithControlsHavingToMatchPath("<Mouse>");
                    Gamepad pad = Gamepad.current;
                    wait.Start();
                    while (!wait.completed && !wait.canceled)
                    {
                        // The Input System supports one cancel path. The other device's key works too: somebody with only
                        // a gamepad can open the list for the keyboard, and has to get out of it again.
                        ButtonControl other = gamepad ? Keyboard.current?.escapeKey : Gamepad.current?.startButton;
                        if (other != null && (other.isPressed || other.wasPressedThisFrame))
                        {
                            chosen = other;
                            wait.Cancel();
                        }
                        // Unplugged: nobody can press anything on it, and the Input System would stumble over its last button.
                        else if (gamepad && pad != null && !pad.added) wait.Cancel();
                        else yield return null;
                    }
                    changed = wait.completed;
                }
                if (changed)
                {
                    Swap(key, before, gamepad);
                    Save();
                }
                // Still down, it would press the menu too: B goes back, W moves up. (A gamepad that is gone can't be asked.)
                for (float t = 0f; t < LetGoTime && chosen is ButtonControl button && button.device.added && button.isPressed; t += Time.unscaledDeltaTime) yield return null;
            }
            finally { if (wasOn) map.Enable(); }
        }

        public void Reset()
        {
            map.RemoveAllBindingOverrides();
            Save();
        }

        private void Swap(Key changed, string oldPath, bool gamepad)
        {
            string newPath = changed.Action.bindings[changed.Index].effectivePath;
            foreach (Key other in List(gamepad))
            {
                if (other.Action == changed.Action && other.Index == changed.Index) continue;
                if (other.Action.bindings[other.Index].effectivePath == newPath) other.Action.ApplyBindingOverride(other.Index, oldPath);
            }
        }

        private void Save()
        {
            GameSettings.Current.keys = map.SaveBindingOverridesAsJson();
            GameSettings.Apply();
        }

        private static bool InGroup(InputBinding binding, bool gamepad) =>
            !binding.isComposite && binding.groups != null && binding.groups.Contains(gamepad ? GamepadGroup : KeyboardGroup);
    }
}
