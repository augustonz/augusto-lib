using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using UnityEngine;

namespace AugustoLib.Save
{
    /// <summary>
    /// Newtonsoft settings that serialize common Unity structs (Vector2/3/4, Quaternion, Color, Rect, ...)
    /// compactly and without self-referencing loops.
    /// </summary>
    public static class JsonSettingsFactory
    {
        public static JsonSerializerSettings Create(bool indented = false)
        {
            var settings = new JsonSerializerSettings
            {
                Formatting = indented ? Formatting.Indented : Formatting.None,
                ReferenceLoopHandling = ReferenceLoopHandling.Ignore,
                NullValueHandling = NullValueHandling.Include,
                ObjectCreationHandling = ObjectCreationHandling.Replace,
                TypeNameHandling = TypeNameHandling.None,
                Converters = new List<JsonConverter> { new StringEnumConverter() },
            };

            foreach (var converter in UnityConverters)
                settings.Converters.Add(converter);

            return settings;
        }

        public static readonly JsonConverter[] UnityConverters =
        {
            new FloatArrayConverter<Vector2>(2, v => new[] { v.x, v.y }, a => new Vector2(a[0], a[1])),
            new FloatArrayConverter<Vector3>(3, v => new[] { v.x, v.y, v.z }, a => new Vector3(a[0], a[1], a[2])),
            new FloatArrayConverter<Vector4>(4, v => new[] { v.x, v.y, v.z, v.w }, a => new Vector4(a[0], a[1], a[2], a[3])),
            new FloatArrayConverter<Quaternion>(4, v => new[] { v.x, v.y, v.z, v.w }, a => new Quaternion(a[0], a[1], a[2], a[3])),
            new FloatArrayConverter<Color>(4, v => new[] { v.r, v.g, v.b, v.a }, a => new Color(a[0], a[1], a[2], a[3])),
            new FloatArrayConverter<Rect>(4, v => new[] { v.x, v.y, v.width, v.height }, a => new Rect(a[0], a[1], a[2], a[3])),
            new FloatArrayConverter<Vector2Int>(2, v => new float[] { v.x, v.y }, a => new Vector2Int((int)a[0], (int)a[1])),
            new FloatArrayConverter<Vector3Int>(3, v => new float[] { v.x, v.y, v.z }, a => new Vector3Int((int)a[0], (int)a[1], (int)a[2])),
        };

        /// <summary>Serializes a struct as a JSON number array, e.g. Vector3 → [1,2,3].</summary>
        sealed class FloatArrayConverter<T> : JsonConverter<T>
        {
            readonly int _length;
            readonly Func<T, float[]> _toArray;
            readonly Func<float[], T> _fromArray;

            public FloatArrayConverter(int length, Func<T, float[]> toArray, Func<float[], T> fromArray)
            {
                _length = length;
                _toArray = toArray;
                _fromArray = fromArray;
            }

            public override void WriteJson(JsonWriter writer, T value, JsonSerializer serializer)
            {
                writer.WriteStartArray();
                foreach (var f in _toArray(value))
                    writer.WriteValue(f);
                writer.WriteEndArray();
            }

            public override T ReadJson(JsonReader reader, Type objectType, T existingValue, bool hasExistingValue, JsonSerializer serializer)
            {
                if (reader.TokenType == JsonToken.Null)
                    return default;

                var values = new float[_length];
                if (reader.TokenType != JsonToken.StartArray)
                    throw new JsonSerializationException($"Expected array for {typeof(T).Name}.");

                var i = 0;
                while (reader.Read() && reader.TokenType != JsonToken.EndArray)
                {
                    if (i < _length)
                        values[i] = Convert.ToSingle(reader.Value, System.Globalization.CultureInfo.InvariantCulture);
                    i++;
                }

                return _fromArray(values);
            }
        }
    }
}
