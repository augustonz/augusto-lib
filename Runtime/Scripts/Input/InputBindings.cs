using System;
using System.Collections.Generic;
using System.Linq;
using AugustoLib.Settings;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AugustoLib.Input
{
    public enum DuplicateBindingPolicy
    {
        /// <summary>Allow the same control on several actions.</summary>
        Allow,

        /// <summary>Undo the rebind when the control is already used in the same action map.</summary>
        Reject,

        /// <summary>Give the conflicting action the control that was just replaced.</summary>
        Swap,
    }

    public sealed class RebindOptions
    {
        public DuplicateBindingPolicy Duplicates = DuplicateBindingPolicy.Swap;

        /// <summary>Seconds before the rebind cancels itself (0 = never).</summary>
        public float Timeout;

        /// <summary>Controls that cancel the rebind instead of being bound.</summary>
        public string[] CancelPaths = { "<Keyboard>/escape", "<Gamepad>/start" };

        /// <summary>Controls that can never be bound.</summary>
        public string[] ExcludedPaths =
        {
            "<Pointer>/position", "<Pointer>/delta", "<Pointer>/press", "<Mouse>/position", "<Mouse>/delta",
            "<Mouse>/scroll", "<Touchscreen>", "<Keyboard>/anyKey",
            "<Gamepad>/leftStick", "<Gamepad>/rightStick", "<Gamepad>/leftStick/*", "<Gamepad>/rightStick/*",
        };

        /// <summary>Re-enable sticks when rebinding Value/Vector2 actions (they are excluded by default for buttons).</summary>
        public bool AllowSticksForValueActions = true;
    }

    /// <summary>Result of a rebind, passed to callbacks.</summary>
    public enum RebindResult
    {
        Completed,
        Canceled,
        RejectedDuplicate,
    }

    /// <summary>Handle of an interactive rebind in progress.</summary>
    public sealed class RebindOperation
    {
        internal InputActionRebindingExtensions.RebindingOperation Inner;
        internal bool Finished;

        public InputAction Action { get; internal set; }
        public int BindingIndex { get; internal set; }

        /// <summary>Name of the composite part being bound ("Up", "Left"...), or null.</summary>
        public string PartName { get; internal set; }

        public bool IsDone => Finished;

        public void Cancel() => Inner?.Cancel();
    }

    /// <summary>
    /// Runtime key rebinding on top of the Input System:
    /// <list type="bullet">
    /// <item>Interactive rebinding of single bindings and every part of composites (WASD).</item>
    /// <item>Control scheme aware: a gamepad binding only accepts gamepad controls, etc.</item>
    /// <item>Duplicate detection with Allow / Reject / Swap policies.</item>
    /// <item>Overrides persisted in the settings file (so Apply/Cancel in the options menu covers them).</item>
    /// <item>Reset of a single binding or everything.</item>
    /// </list>
    /// Also registers the generic control settings: mouse/gamepad sensitivity, invert Y and vibration.
    /// </summary>
    public static class InputBindings
    {
        static readonly TaggedLog Logger = Log.For("InputBindings");

        static bool _suppressApply;
        static RebindOperation _current;

        public static InputActionAsset Asset { get; private set; }
        public static bool IsRebinding => _current != null && !_current.Finished;
        public static RebindOperation CurrentOperation => IsRebinding ? _current : null;

        public static StringSetting OverridesSetting { get; private set; }
        public static FloatSetting MouseSensitivity { get; private set; }
        public static FloatSetting GamepadSensitivity { get; private set; }
        public static BoolSetting InvertY { get; private set; }
        public static BoolSetting Vibration { get; private set; }

        /// <summary>Raised after any binding change (rebind, reset, revert).</summary>
        public static event Action BindingsChanged;
        public static event Action<RebindOperation> RebindStarted;
        public static event Action<RebindOperation, RebindResult> RebindFinished;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState()
        {
            Asset = null;
            _current = null;
            _suppressApply = false;
            OverridesSetting = null;
            MouseSensitivity = GamepadSensitivity = null;
            InvertY = Vibration = null;
            BindingsChanged = null;
            RebindStarted = null;
            RebindFinished = null;
        }

        /// <summary>
        /// Uses <paramref name="asset"/> for rebinding and applies the overrides stored in the settings.
        /// Called automatically at startup with <see cref="AugustoLibConfig.inputActions"/> (or the project-wide actions).
        /// </summary>
        public static void Initialize(InputActionAsset asset, bool enableActions = true)
        {
            RegisterControlSettings(GameSettings.Store);

            if (asset == null)
                return;

            if (Asset != null && Asset != asset)
                Logger.Warning($"Switching rebinding asset from '{Asset.name}' to '{asset.name}'.");

            Asset = asset;
            ApplyOverrides(OverridesSetting.Value);

            if (enableActions)
                asset.Enable();
        }

        static void RegisterControlSettings(SettingsStore store)
        {
            OverridesSetting = store.Register(new StringSetting(SettingKeys.Bindings, string.Empty, "controls", "settings.controls.bindings"));
            OverridesSetting.WithApply(json =>
            {
                if (!_suppressApply) ApplyOverrides(json);
            }, applyNow: false);

            MouseSensitivity = store.Register(new FloatSetting(SettingKeys.MouseSensitivity, 1f, 0.1f, 5f, 0.05f, "controls", "settings.controls.mouseSensitivity") { DisplayFormat = "0.00" });
            GamepadSensitivity = store.Register(new FloatSetting(SettingKeys.GamepadSensitivity, 1f, 0.1f, 5f, 0.05f, "controls", "settings.controls.gamepadSensitivity") { DisplayFormat = "0.00" });
            InvertY = store.Register(new BoolSetting(SettingKeys.InvertY, false, "controls", "settings.controls.invertY"));
            Vibration = store.Register(new BoolSetting(SettingKeys.Vibration, true, "controls", "settings.controls.vibration"));
        }

        /// <summary>Ensures rebinding works for actions from <paramref name="asset"/> when nothing was configured.</summary>
        internal static void EnsureAsset(InputActionAsset asset)
        {
            if (Asset == null && asset != null)
                Initialize(asset, enableActions: false);
        }

        static void ApplyOverrides(string json)
        {
            if (Asset == null) return;

            Asset.RemoveAllBindingOverrides();
            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    Asset.LoadBindingOverridesFromJson(json);
                }
                catch (Exception e)
                {
                    Logger.Warning($"Ignoring invalid stored bindings: {e.Message}");
                }
            }

            BindingsChanged?.Invoke();
        }

        /// <summary>Writes the current overrides into the settings (persisted on settings save).</summary>
        public static void StoreOverrides()
        {
            if (Asset == null || OverridesSetting == null) return;

            _suppressApply = true;
            try { OverridesSetting.Value = Asset.SaveBindingOverridesAsJson(); }
            finally { _suppressApply = false; }

            BindingsChanged?.Invoke();
        }

        // ---------------------------------------------------------------- Queries

        /// <summary>
        /// Index of the first binding of <paramref name="action"/> in the given binding group (control scheme), e.g.
        /// "Keyboard&amp;Mouse" or "Gamepad". Returns the composite index when the binding is a composite. -1 if none.
        /// </summary>
        public static int GetBindingIndex(InputAction action, string bindingGroup)
        {
            if (action == null) return -1;
            var bindings = action.bindings;
            for (var i = 0; i < bindings.Count; i++)
            {
                var binding = bindings[i];
                if (binding.isComposite)
                {
                    for (var p = i + 1; p < bindings.Count && bindings[p].isPartOfComposite; p++)
                        if (InGroup(bindings[p], bindingGroup))
                            return i;
                    continue;
                }

                if (!binding.isPartOfComposite && InGroup(binding, bindingGroup))
                    return i;
            }
            return -1;
        }

        /// <summary>Index of the first binding whose device matches the scheme (works without control schemes).</summary>
        public static int GetBindingIndex(InputAction action, InputScheme scheme)
        {
            if (action == null) return -1;
            var bindings = action.bindings;
            for (var i = 0; i < bindings.Count; i++)
            {
                var binding = bindings[i];
                if (binding.isPartOfComposite) continue;

                var path = binding.isComposite && i + 1 < bindings.Count ? bindings[i + 1].effectivePath : binding.effectivePath;
                if (MatchesScheme(path, scheme))
                    return i;
            }
            return -1;
        }

        public static bool MatchesScheme(string path, InputScheme scheme)
        {
            var layout = InputControlPath.TryGetDeviceLayout(path);
            if (string.IsNullOrEmpty(layout)) return false;

            var isGamepad = IsLayout(layout, "Gamepad") || IsLayout(layout, "Joystick");
            return scheme == InputScheme.Gamepad ? isGamepad : !isGamepad && (IsLayout(layout, "Keyboard") || IsLayout(layout, "Mouse") || IsLayout(layout, "Pointer"));
        }

        static bool IsLayout(string layout, string baseLayout) =>
            string.Equals(layout, baseLayout, StringComparison.OrdinalIgnoreCase) || InputSystem.IsFirstLayoutBasedOnSecond(layout, baseLayout);

        static bool InGroup(InputBinding binding, string group)
        {
            if (string.IsNullOrEmpty(group)) return true;
            if (string.IsNullOrEmpty(binding.groups)) return false;
            return binding.groups.Split(InputBinding.Separator).Any(g => string.Equals(g, group, StringComparison.OrdinalIgnoreCase));
        }

        public static string GetDisplayString(InputAction action, int bindingIndex,
            InputBinding.DisplayStringOptions options = InputBinding.DisplayStringOptions.DontIncludeInteractions)
        {
            if (action == null || bindingIndex < 0 || bindingIndex >= action.bindings.Count)
                return string.Empty;
            return action.GetBindingDisplayString(bindingIndex, options);
        }

        public static bool HasOverride(InputAction action, int bindingIndex)
        {
            if (action == null || bindingIndex < 0) return false;
            var bindings = action.bindings;
            if (bindings[bindingIndex].isComposite)
            {
                for (var p = bindingIndex + 1; p < bindings.Count && bindings[p].isPartOfComposite; p++)
                    if (!string.IsNullOrEmpty(bindings[p].overridePath))
                        return true;
                return false;
            }
            return !string.IsNullOrEmpty(bindings[bindingIndex].overridePath);
        }

        // ---------------------------------------------------------------- Reset

        public static void ResetBinding(InputAction action, int bindingIndex)
        {
            if (action == null || bindingIndex < 0) return;
            var bindings = action.bindings;
            if (bindings[bindingIndex].isComposite)
            {
                for (var p = bindingIndex + 1; p < bindings.Count && bindings[p].isPartOfComposite; p++)
                    action.RemoveBindingOverride(p);
            }
            else
            {
                action.RemoveBindingOverride(bindingIndex);
            }

            EnsureAsset(action.actionMap?.asset);
            StoreOverrides();
        }

        /// <summary>Resets every binding of the asset, or only those of <paramref name="actionMap"/>.</summary>
        public static void ResetAll(string actionMap = null)
        {
            if (Asset == null) return;
            if (string.IsNullOrEmpty(actionMap)) Asset.RemoveAllBindingOverrides();
            else Asset.FindActionMap(actionMap)?.RemoveAllBindingOverrides();
            StoreOverrides();
        }

        // ---------------------------------------------------------------- Rebinding

        /// <summary>
        /// Starts listening for a new control for <paramref name="action"/>'s binding at <paramref name="bindingIndex"/>.
        /// Composite bindings rebind each part in turn. The action is disabled while listening.
        /// </summary>
        public static RebindOperation StartRebind(InputAction action, int bindingIndex, RebindOptions options = null, Action<RebindResult> onFinished = null)
        {
            if (action == null) throw new ArgumentNullException(nameof(action));
            if (bindingIndex < 0 || bindingIndex >= action.bindings.Count) throw new ArgumentOutOfRangeException(nameof(bindingIndex));

            CancelRebind();
            EnsureAsset(action.actionMap?.asset);
            options ??= new RebindOptions();

            var operation = new RebindOperation { Action = action, BindingIndex = bindingIndex };
            _current = operation;

            var wasEnabled = action.enabled;
            action.Disable();

            var bindings = action.bindings;
            var parts = new Queue<int>();
            if (bindings[bindingIndex].isComposite)
            {
                for (var p = bindingIndex + 1; p < bindings.Count && bindings[p].isPartOfComposite; p++)
                    parts.Enqueue(p);
            }
            else
            {
                parts.Enqueue(bindingIndex);
            }

            RebindStarted?.Invoke(operation);
            RebindNextPart(operation, parts, options, result =>
            {
                operation.Finished = true;
                if (_current == operation) _current = null;
                if (wasEnabled) action.Enable();
                if (result == RebindResult.Completed) StoreOverrides();
                RebindFinished?.Invoke(operation, result);
                onFinished?.Invoke(result);
            });

            return operation;
        }

        public static void CancelRebind()
        {
            if (IsRebinding)
                _current.Cancel();
        }

        static void RebindNextPart(RebindOperation operation, Queue<int> parts, RebindOptions options, Action<RebindResult> done)
        {
            if (parts.Count == 0)
            {
                done(RebindResult.Completed);
                return;
            }

            var action = operation.Action;
            var index = parts.Dequeue();
            var binding = action.bindings[index];
            var previousOverride = binding.overridePath;
            var previousEffective = binding.effectivePath;
            operation.PartName = binding.isPartOfComposite ? binding.name : null;

            var rebind = action.PerformInteractiveRebinding(index)
                .WithExpectedControlType(ExpectedControlType(action, binding))
                .OnMatchWaitForAnother(0.1f);

            foreach (var path in options.ExcludedPaths)
            {
                if (options.AllowSticksForValueActions && action.type != InputActionType.Button && path.Contains("Stick"))
                    continue;
                rebind.WithControlsExcluding(path);
            }

            // Keep the new control on the same kind of device as the binding (scheme aware).
            foreach (var devicePath in AllowedDevicePaths(action, binding))
                rebind.WithControlsHavingToMatchPath(devicePath);

            if (options.Timeout > 0f)
                rebind.WithTimeout(options.Timeout);

            rebind.OnPotentialMatch(op =>
            {
                var control = op.selectedControl;
                if (control != null && options.CancelPaths.Any(p => InputControlPath.Matches(p, control)))
                    op.Cancel();
            });

            rebind.OnCancel(op =>
            {
                op.Dispose();
                done(RebindResult.Canceled);
            });

            rebind.OnComplete(op =>
            {
                op.Dispose();

                if (!ResolveDuplicates(action, index, previousEffective, options.Duplicates))
                {
                    if (string.IsNullOrEmpty(previousOverride)) action.RemoveBindingOverride(index);
                    else action.ApplyBindingOverride(index, previousOverride);
                    done(RebindResult.RejectedDuplicate);
                    return;
                }

                RebindNextPart(operation, parts, options, done);
            });

            operation.Inner = rebind;
            rebind.Start();
        }

        static string ExpectedControlType(InputAction action, InputBinding binding)
        {
            if (binding.isPartOfComposite)
                return "Button"; // WASD-style parts are buttons; axis composites also use button parts.
            return string.IsNullOrEmpty(action.expectedControlType) ? null : action.expectedControlType;
        }

        static IEnumerable<string> AllowedDevicePaths(InputAction action, InputBinding binding)
        {
            var asset = action.actionMap?.asset;
            var groups = binding.groups;

            if (asset != null && !string.IsNullOrEmpty(groups))
            {
                var paths = new List<string>();
                foreach (var group in groups.Split(InputBinding.Separator))
                {
                    var scheme = asset.controlSchemes.FirstOrDefault(s => string.Equals(s.bindingGroup, group, StringComparison.OrdinalIgnoreCase));
                    if (scheme.name == null) continue;
                    paths.AddRange(scheme.deviceRequirements.Select(r => r.controlPath));
                }

                if (paths.Count > 0)
                    return paths.Distinct();
            }

            // No control scheme: infer the device family from the current binding.
            var current = binding.effectivePath;
            if (MatchesScheme(current, InputScheme.Gamepad))
                return new[] { "<Gamepad>", "<Joystick>" };
            if (MatchesScheme(current, InputScheme.KeyboardMouse))
                return new[] { "<Keyboard>", "<Mouse>" };
            return Array.Empty<string>();
        }

        /// <summary>Applies the duplicate policy. Returns false when the new binding must be rejected.</summary>
        static bool ResolveDuplicates(InputAction action, int index, string previousPath, DuplicateBindingPolicy policy)
        {
            if (policy == DuplicateBindingPolicy.Allow)
                return true;

            var newBinding = action.bindings[index];
            var newPath = newBinding.effectivePath;
            if (string.IsNullOrEmpty(newPath) || newPath == previousPath)
                return true;

            var map = action.actionMap;
            if (map == null) return true;

            foreach (var other in map.actions)
            {
                var bindings = other.bindings;
                for (var i = 0; i < bindings.Count; i++)
                {
                    if (other == action && i == index) continue;

                    var candidate = bindings[i];
                    if (candidate.isComposite || candidate.effectivePath != newPath) continue;
                    if (!GroupsOverlap(candidate.groups, newBinding.groups)) continue;

                    if (policy == DuplicateBindingPolicy.Reject)
                        return false;

                    // Swap: the other binding takes our previous control.
                    other.ApplyBindingOverride(i, previousPath);
                    Logger.Debug($"Swapped '{newPath}' from {other.name} to {action.name}; {other.name} now uses '{previousPath}'.");
                }
            }

            return true;
        }

        static bool GroupsOverlap(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return true;
            var setA = a.Split(InputBinding.Separator);
            return b.Split(InputBinding.Separator).Any(g => setA.Contains(g, StringComparer.OrdinalIgnoreCase));
        }
    }
}
