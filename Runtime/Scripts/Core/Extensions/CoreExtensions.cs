using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using Random = UnityEngine.Random;

namespace AugustoLib
{
    public static class TaskExtensions
    {
        /// <summary>
        /// Fire-and-forget a task while still logging its exceptions. Cancellation is ignored silently.
        /// </summary>
        public static async void Forget(this Task task)
        {
            try
            {
                await task;
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        /// <summary>Fire-and-forget an <see cref="Awaitable"/>, logging exceptions.</summary>
        public static async void Forget(this Awaitable awaitable)
        {
            try
            {
                await awaitable;
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }
    }

    public static class GameObjectExtensions
    {
        public static T GetOrAddComponent<T>(this GameObject go) where T : Component =>
            go.TryGetComponent<T>(out var c) ? c : go.AddComponent<T>();

        public static T GetOrAddComponent<T>(this Component component) where T : Component =>
            component.gameObject.GetOrAddComponent<T>();

        public static void SetLayerRecursively(this GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform)
                child.gameObject.SetLayerRecursively(layer);
        }

        public static void DestroyChildren(this Transform transform)
        {
            for (var i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i).gameObject;
                if (Application.isPlaying) UnityEngine.Object.Destroy(child);
                else UnityEngine.Object.DestroyImmediate(child);
            }
        }

        /// <summary>Returns null instead of a "fake null" destroyed Unity object, enabling ?. and ??.</summary>
        public static T OrNull<T>(this T obj) where T : UnityEngine.Object => obj ? obj : null;
    }

    public static class CanvasGroupExtensions
    {
        public static void SetVisible(this CanvasGroup group, bool visible)
        {
            group.alpha = visible ? 1f : 0f;
            group.interactable = visible;
            group.blocksRaycasts = visible;
        }
    }

    public static class VectorExtensions
    {
        public static Vector3 WithX(this Vector3 v, float x) => new(x, v.y, v.z);
        public static Vector3 WithY(this Vector3 v, float y) => new(v.x, y, v.z);
        public static Vector3 WithZ(this Vector3 v, float z) => new(v.x, v.y, z);
        public static Vector2 XZ(this Vector3 v) => new(v.x, v.z);
        public static Vector3 ToXZ(this Vector2 v, float y = 0f) => new(v.x, y, v.y);
        public static Vector2 Rotate(this Vector2 v, float degrees)
        {
            var rad = degrees * Mathf.Deg2Rad;
            var cos = Mathf.Cos(rad);
            var sin = Mathf.Sin(rad);
            return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
        }
    }

    public static class CollectionExtensions
    {
        public static bool IsNullOrEmpty<T>(this ICollection<T> collection) => collection == null || collection.Count == 0;

        public static T GetRandom<T>(this IReadOnlyList<T> list) =>
            list == null || list.Count == 0 ? default : list[Random.Range(0, list.Count)];

        /// <summary>In-place Fisher–Yates shuffle.</summary>
        public static void Shuffle<T>(this IList<T> list, System.Random rng = null)
        {
            for (var i = list.Count - 1; i > 0; i--)
            {
                var j = rng?.Next(i + 1) ?? Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        public static TValue GetValueOrDefault<TKey, TValue>(this IDictionary<TKey, TValue> dict, TKey key, TValue fallback = default) =>
            dict != null && dict.TryGetValue(key, out var value) ? value : fallback;
    }

    public static class MathExtensions
    {
        /// <summary>Remaps <paramref name="value"/> from [inMin, inMax] to [outMin, outMax].</summary>
        public static float Remap(this float value, float inMin, float inMax, float outMin, float outMax) =>
            Mathf.Approximately(inMin, inMax) ? outMin : outMin + (value - inMin) * (outMax - outMin) / (inMax - inMin);

        /// <summary>Framerate-independent exponential smoothing factor for Lerp.</summary>
        public static float SmoothFactor(float sharpness, float deltaTime) => 1f - Mathf.Exp(-sharpness * deltaTime);

        /// <summary>Linear volume [0..1] to decibels.</summary>
        public static float LinearToDecibels(this float linear) => linear <= 0.0001f ? -80f : 20f * Mathf.Log10(linear);
    }
}
