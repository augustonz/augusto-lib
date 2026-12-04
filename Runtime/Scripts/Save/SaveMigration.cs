using System;
using Newtonsoft.Json.Linq;

namespace AugustoLib.Save
{
    /// <summary>
    /// Upgrades save data from <see cref="FromVersion"/> to <c>FromVersion + 1</c>. Migrations operate on the raw
    /// JSON so old saves can be reshaped even when the C# types no longer match.
    /// </summary>
    public interface ISaveMigration
    {
        int FromVersion { get; }
        JToken Migrate(JToken data);
    }

    /// <summary>Migration backed by a delegate.</summary>
    public sealed class SaveMigration : ISaveMigration
    {
        readonly Func<JToken, JToken> _migrate;

        public int FromVersion { get; }

        public SaveMigration(int fromVersion, Func<JToken, JToken> migrate)
        {
            FromVersion = fromVersion;
            _migrate = migrate ?? throw new ArgumentNullException(nameof(migrate));
        }

        public JToken Migrate(JToken data) => _migrate(data);

        /// <summary>Convenience: rename a property on the root object.</summary>
        public static SaveMigration RenameField(int fromVersion, string oldName, string newName) =>
            new(fromVersion, data =>
            {
                if (data is JObject obj && obj.TryGetValue(oldName, out var value))
                {
                    obj.Remove(oldName);
                    obj[newName] = value;
                }
                return data;
            });

        /// <summary>Convenience: add a property with a default value on the root object when missing.</summary>
        public static SaveMigration AddField(int fromVersion, string name, JToken defaultValue) =>
            new(fromVersion, data =>
            {
                if (data is JObject obj && !obj.ContainsKey(name))
                    obj[name] = defaultValue;
                return data;
            });
    }
}
