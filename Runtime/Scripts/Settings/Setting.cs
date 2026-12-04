using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace AugustoLib.Settings
{
    /// <summary>Non-generic view of a setting, used by the store, menus and tools.</summary>
    public interface ISetting
    {
        string Key { get; }

        /// <summary>Grouping used by menus and "reset category" (e.g. "audio", "display").</summary>
        string Category { get; }

        /// <summary>Display text or localization key for UI labels.</summary>
        string Label { get; }

        Type ValueType { get; }
        object BoxedValue { get; set; }
        object BoxedDefault { get; }
        bool IsDefault { get; }

        event Action<ISetting> Changed;

        void ResetToDefault();

        /// <summary>Re-applies the current value to the engine (e.g. after another system overwrote it).</summary>
        void Apply();

        JToken ToJson();

        /// <summary>Sets the value from JSON. Returns false (and keeps the current value) when the token is invalid.</summary>
        bool FromJson(JToken token);
    }

    /// <summary>
    /// A typed, observable setting with a default value, optional sanitizer (clamping/validation) and an optional
    /// apply callback that pushes the value to the engine whenever it changes.
    /// </summary>
    public class Setting<T> : ISetting
    {
        T _value;
        Func<T, T> _sanitize;
        Action<T> _apply;
        readonly IEqualityComparer<T> _comparer = EqualityComparer<T>.Default;

        public string Key { get; }
        public string Category { get; }
        public string Label { get; set; }
        public T Default { get; }

        public event Action<ISetting> Changed;
        public event Action<T> ValueChanged;

        public Setting(string key, T defaultValue, string category = null, string label = null)
        {
            if (string.IsNullOrWhiteSpace(key))
                throw new ArgumentException("Setting key cannot be empty.", nameof(key));

            Key = key;
            Category = category ?? (key.Contains('.') ? key.Substring(0, key.IndexOf('.')) : "general");
            Label = label ?? key;
            Default = defaultValue;
            _value = defaultValue;
        }

        public T Value
        {
            get => _value;
            set
            {
                var sanitized = Sanitize(value);
                if (_comparer.Equals(_value, sanitized))
                    return;

                _value = sanitized;
                Apply();
                ValueChanged?.Invoke(_value);
                Changed?.Invoke(this);
            }
        }

        public Type ValueType => typeof(T);
        public object BoxedDefault => Default;
        public bool IsDefault => _comparer.Equals(_value, Sanitize(Default));

        public object BoxedValue
        {
            get => _value;
            set => Value = (T)Convert(value);
        }

        /// <summary>Sets a callback that applies the value to the engine. Invoked on every change.</summary>
        public Setting<T> WithApply(Action<T> apply, bool applyNow = true)
        {
            _apply = apply;
            if (applyNow) Apply();
            return this;
        }

        /// <summary>Sets a function that validates/clamps values before they are stored.</summary>
        public Setting<T> WithSanitizer(Func<T, T> sanitize)
        {
            _sanitize = sanitize;
            _value = Sanitize(_value);
            return this;
        }

        /// <summary>Subscribes to value changes; dispose the result to unsubscribe.</summary>
        public IDisposable Bind(Action<T> onChanged, bool invokeNow = true)
        {
            if (onChanged == null) return Disposable.Empty;
            ValueChanged += onChanged;
            if (invokeNow) onChanged(_value);
            return new Disposable(() => ValueChanged -= onChanged);
        }

        public void ResetToDefault() => Value = Default;

        public void Apply()
        {
            if (_apply == null) return;
            try
            {
                _apply(_value);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        public virtual JToken ToJson() => _value == null ? JValue.CreateNull() : JToken.FromObject(_value);

        public virtual bool FromJson(JToken token)
        {
            if (token == null)
                return false;

            try
            {
                Value = token.Type == JTokenType.Null ? default : token.ToObject<T>();
                return true;
            }
            catch (Exception)
            {
                Debug.LogWarning($"[Settings] Ignoring invalid stored value for '{Key}': {token}");
                return false;
            }
        }

        protected virtual T Sanitize(T value) => _sanitize != null ? _sanitize(value) : value;

        static object Convert(object value)
        {
            if (value is T) return value;
            if (value == null) return default(T);
            if (typeof(T).IsEnum) return Enum.Parse(typeof(T), value.ToString());
            return System.Convert.ChangeType(value, typeof(T), System.Globalization.CultureInfo.InvariantCulture);
        }

        public override string ToString() => $"{Key} = {_value}";
    }

    /// <summary>Float setting with a range, shown as a slider.</summary>
    public class FloatSetting : Setting<float>
    {
        public float Min { get; }
        public float Max { get; }

        /// <summary>Snap increment (0 = continuous).</summary>
        public float Step { get; }

        /// <summary>Format string for UI value labels, e.g. "0.0", "P0" (percent).</summary>
        public string DisplayFormat { get; set; } = "0.##";

        public FloatSetting(string key, float defaultValue, float min = 0f, float max = 1f, float step = 0f, string category = null, string label = null)
            : base(key, Mathf.Clamp(defaultValue, min, max), category, label)
        {
            Min = min;
            Max = max;
            Step = step;
        }

        protected override float Sanitize(float value)
        {
            value = base.Sanitize(value);
            if (float.IsNaN(value)) value = Default;
            if (Step > 0f) value = Min + Mathf.Round((value - Min) / Step) * Step;
            return Mathf.Clamp(value, Min, Max);
        }

        public float Normalized
        {
            get => Mathf.InverseLerp(Min, Max, Value);
            set => Value = Mathf.Lerp(Min, Max, value);
        }
    }

    /// <summary>Integer setting with a range.</summary>
    public class IntSetting : Setting<int>
    {
        public int Min { get; }
        public int Max { get; }

        public IntSetting(string key, int defaultValue, int min = 0, int max = 100, string category = null, string label = null)
            : base(key, Mathf.Clamp(defaultValue, min, max), category, label)
        {
            Min = min;
            Max = max;
        }

        protected override int Sanitize(int value) => Mathf.Clamp(base.Sanitize(value), Min, Max);
    }

    public class BoolSetting : Setting<bool>
    {
        public BoolSetting(string key, bool defaultValue, string category = null, string label = null)
            : base(key, defaultValue, category, label) { }

        public void Toggle() => Value = !Value;
    }

    public class StringSetting : Setting<string>
    {
        public StringSetting(string key, string defaultValue, string category = null, string label = null)
            : base(key, defaultValue, category, label) { }
    }

    /// <summary>An entry of an <see cref="OptionSetting"/>.</summary>
    public readonly struct SettingOption
    {
        /// <summary>Stable value stored in the settings file.</summary>
        public readonly string Id;

        /// <summary>Fallback display text.</summary>
        public readonly string Label;

        /// <summary>Optional localization key for the label.</summary>
        public readonly string LabelKey;

        public SettingOption(string id, string label = null, string labelKey = null)
        {
            Id = id;
            Label = label ?? id;
            LabelKey = labelKey;
        }

        public override string ToString() => Label;
    }

    /// <summary>
    /// Pick-one-of-many setting (resolution, quality, language, ...). Stores the option <b>id</b>, so the saved value
    /// survives options being reordered. Options can be dynamic (provided by a function).
    /// </summary>
    public class OptionSetting : Setting<string>
    {
        readonly Func<IReadOnlyList<SettingOption>> _provider;
        IReadOnlyList<SettingOption> _cached;

        /// <summary>Raised when <see cref="RefreshOptions"/> is called, so UIs can rebuild their lists.</summary>
        public event Action<OptionSetting> OptionsChanged;

        public OptionSetting(string key, string defaultId, IReadOnlyList<SettingOption> options, string category = null, string label = null)
            : this(key, defaultId, () => options, category, label) { }

        public OptionSetting(string key, string defaultId, Func<IReadOnlyList<SettingOption>> provider, string category = null, string label = null)
            : base(key, defaultId, category, label)
        {
            _provider = provider ?? (() => Array.Empty<SettingOption>());
        }

        public IReadOnlyList<SettingOption> Options => _cached ??= _provider() ?? Array.Empty<SettingOption>();

        public int SelectedIndex
        {
            get => IndexOf(Value);
            set
            {
                var options = Options;
                if (options.Count == 0) return;
                Value = options[Mathf.Clamp(value, 0, options.Count - 1)].Id;
            }
        }

        public SettingOption? Selected
        {
            get
            {
                var i = SelectedIndex;
                return i >= 0 ? Options[i] : null;
            }
        }

        public int IndexOf(string id)
        {
            var options = Options;
            for (var i = 0; i < options.Count; i++)
                if (options[i].Id == id)
                    return i;
            return -1;
        }

        /// <summary>Selects the next option (wraps around).</summary>
        public void Next() => Step(1);

        /// <summary>Selects the previous option (wraps around).</summary>
        public void Previous() => Step(-1);

        void Step(int direction)
        {
            var count = Options.Count;
            if (count == 0) return;
            var index = SelectedIndex;
            index = index < 0 ? 0 : (index + direction + count) % count;
            SelectedIndex = index;
        }

        /// <summary>Re-queries the option provider (e.g. after languages finish loading) and re-validates the value.</summary>
        public void RefreshOptions()
        {
            _cached = null;
            var current = Value;
            var sanitized = Sanitize(current);
            if (sanitized != current)
                Value = sanitized;
            OptionsChanged?.Invoke(this);
        }

        protected override string Sanitize(string value)
        {
            value = base.Sanitize(value);
            var options = Options;
            if (options.Count == 0 || IndexOf(value) >= 0)
                return value;

            // Unknown value (e.g. a resolution the current monitor does not support): use the default when valid.
            return IndexOf(Default) >= 0 ? Default : options[0].Id;
        }
    }
}
