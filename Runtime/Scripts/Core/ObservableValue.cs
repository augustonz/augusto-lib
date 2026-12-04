using System;
using System.Collections.Generic;

namespace AugustoLib
{
    /// <summary>
    /// A value that notifies subscribers when it changes. Supports batching: while <see cref="Lock"/> is held,
    /// notifications are deferred and a single one is raised on the last <see cref="Unlock"/>.
    /// </summary>
    [Serializable]
    public class ObservableValue<T>
    {
        [UnityEngine.SerializeField] T value;
        readonly IEqualityComparer<T> _comparer;
        int _lockCount;
        bool _pendingNotify;

        public event Action<T> Changed;

        public ObservableValue() : this(default) { }

        public ObservableValue(T initialValue, IEqualityComparer<T> comparer = null)
        {
            value = initialValue;
            _comparer = comparer ?? EqualityComparer<T>.Default;
        }

        public T Value
        {
            get => value;
            set
            {
                if (_comparer.Equals(this.value, value))
                    return;

                this.value = value;
                Notify();
            }
        }

        /// <summary>Sets the value without raising <see cref="Changed"/>.</summary>
        public void SetSilently(T newValue) => value = newValue;

        /// <summary>Raises <see cref="Changed"/> even if the value did not change (e.g. after mutating a reference type).</summary>
        public void ForceNotify() => Notify();

        /// <summary>
        /// Subscribes to changes. When <paramref name="invokeImmediately"/> is true the callback receives the
        /// current value right away. Dispose the result to unsubscribe.
        /// </summary>
        public IDisposable Subscribe(Action<T> callback, bool invokeImmediately = true)
        {
            if (callback == null)
                return Disposable.Empty;

            Changed += callback;
            if (invokeImmediately)
                callback(value);

            return new Disposable(() => Changed -= callback);
        }

        public void Lock() => _lockCount++;

        public void Unlock(bool notify = true)
        {
            if (_lockCount == 0) return;
            if (--_lockCount > 0) return;

            if (_pendingNotify && notify)
            {
                _pendingNotify = false;
                Changed?.Invoke(value);
            }

            _pendingNotify = false;
        }

        void Notify()
        {
            if (_lockCount > 0)
            {
                _pendingNotify = true;
                return;
            }

            Changed?.Invoke(value);
        }

        public static implicit operator T(ObservableValue<T> observable) => observable.value;

        public override string ToString() => value?.ToString() ?? "null";
    }

    /// <summary>IDisposable that runs an action once.</summary>
    public sealed class Disposable : IDisposable
    {
        public static readonly IDisposable Empty = new Disposable(null);

        Action _onDispose;

        public Disposable(Action onDispose) => _onDispose = onDispose;

        public void Dispose()
        {
            var action = _onDispose;
            _onDispose = null;
            action?.Invoke();
        }
    }

    /// <summary>Collects disposables and disposes them together (e.g. all subscriptions of a view in OnDisable).</summary>
    public sealed class CompositeDisposable : IDisposable
    {
        readonly List<IDisposable> _items = new();

        public void Add(IDisposable disposable)
        {
            if (disposable != null)
                _items.Add(disposable);
        }

        public void Dispose()
        {
            for (var i = _items.Count - 1; i >= 0; i--)
                _items[i].Dispose();
            _items.Clear();
        }
    }
}
