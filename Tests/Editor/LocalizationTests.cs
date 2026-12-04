using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using AugustoLib.Localization;
using AugustoLib.Settings;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace AugustoLib.Tests
{
    public sealed class LocalizationTests
    {
        [Test]
        public void FormatPositionalAndNamed()
        {
            Assert.AreEqual("12 coins", Localizer.Format("{0} coins", new object[] { 12 }));
            Assert.AreEqual("Hi Ana, {name}", Localizer.Format("Hi {0}, {name}", new object[] { "Ana" }));
            Assert.AreEqual("{1} stays", Localizer.Format("{1} stays", new object[] { "x" }));
            Assert.AreEqual("Welcome, Ana!", Localizer.FormatNamed("Welcome, {player}!", ("player", "Ana")));
            Assert.AreEqual("{unknown}", Localizer.FormatNamed("{unknown}", ("player", "Ana")));
        }

        [Test]
        public void FlattenNestedJson()
        {
            var table = LocalizationJson.Flatten(JObject.Parse("{\"menu\":{\"play\":\"Play\",\"tips\":[\"a\",\"b\"]},\"n\":3}"));
            Assert.AreEqual("Play", table["menu.play"]);
            Assert.AreEqual("b", table["menu.tips.1"]);
            Assert.AreEqual("3", table["n"]);
        }

        [Test]
        public void CsvRoundTrip()
        {
            var tables = new Dictionary<string, Dictionary<string, string>>
            {
                ["en"] = new() { ["a"] = "Hello, \"world\"", ["b"] = "Line1\nLine2" },
                ["pt-BR"] = new() { ["a"] = "Olá", ["b"] = "" },
            };

            var csv = LocalizationCsv.Write(new[] { "en", "pt-BR" }, tables);
            var document = LocalizationCsv.Parse(csv);

            CollectionAssert.AreEqual(new[] { "en", "pt-BR" }, document.Languages);
            CollectionAssert.AreEquivalent(new[] { "a", "b" }, document.Keys);
            Assert.AreEqual("Hello, \"world\"", document.Tables["en"]["a"]);
            Assert.AreEqual("Line1\nLine2", document.Tables["en"]["b"]);
            Assert.AreEqual("Olá", document.Tables["pt-BR"]["a"]);
        }

        [Test]
        public void LibraryKeysHaveBuiltInFallback()
        {
            Assert.IsTrue(LibraryStrings.TryGet("en", "ui.cancel", out var en));
            Assert.AreEqual("Cancel", en);
            Assert.IsTrue(LibraryStrings.TryGet("pt", "ui.cancel", out var pt));
            Assert.AreEqual("Cancelar", pt);
            Assert.IsTrue(LibraryStrings.TryGet("ja", "ui.cancel", out var other));
            Assert.AreEqual("Cancel", other, "unknown languages fall back to English");

            // Both built-in tables define the same keys.
            CollectionAssert.AreEquivalent(LibraryStrings.Tables["en"].Keys, LibraryStrings.Tables["pt-BR"].Keys);
        }

        [Test]
        public void LanguageMatching()
        {
            var available = new[] { "en", "pt-BR", "es" };
            Assert.AreEqual("pt-BR", LanguageCodes.Match("pt-BR", available));
            Assert.AreEqual("pt-BR", LanguageCodes.Match("pt-PT", available));
            Assert.AreEqual("es", LanguageCodes.Match("es-MX", available));
            Assert.IsNull(LanguageCodes.Match("ja", available));
            Assert.IsTrue(LanguageCodes.IsRightToLeft("ar-SA"));
        }

        [Test]
        public async Task SwitchLanguageAndFallback()
        {
            var path = Path.Combine(Path.GetTempPath(), $"augustolib-loc-{System.Guid.NewGuid():N}.json");
            GameSettings.SetStore(new SettingsStore(path));
            try
            {
                var source = new DictionaryLocalizationSource()
                    .Add("en", new Dictionary<string, string> { ["menu.play"] = "Play", ["hud.enemies.one"] = "{count} enemy", ["hud.enemies.other"] = "{count} enemies", ["only.en"] = "English only" }, "English")
                    .Add("pt-BR", new Dictionary<string, string> { ["menu.play"] = "Jogar" }, "Português");

                await Localizer.InitializeAsync(new LocalizationOptions { Source = source, DefaultLanguage = "en", UseSystemLanguage = false });
                await Localizer.SetLanguageAsync("en");
                Assert.AreEqual("Play", Localizer.Get("menu.play"));
                Assert.AreEqual("3 enemies", Localizer.GetPlural("hud.enemies", 3));
                Assert.AreEqual("1 enemy", Localizer.GetPlural("hud.enemies", 1));

                var changed = 0;
                Localizer.LanguageChanged += OnChanged;
                await Localizer.SetLanguageAsync("pt-BR");
                Localizer.LanguageChanged -= OnChanged;

                Assert.AreEqual(1, changed);
                Assert.AreEqual("pt-BR", Localizer.CurrentLanguage);
                Assert.AreEqual("Jogar", Localizer.Get("menu.play"));
                Assert.AreEqual("English only", Localizer.Get("only.en"), "missing keys fall back to the default language");
                Assert.AreEqual("pt-BR", Localizer.LanguageSetting.Value);

                void OnChanged() => changed++;
            }
            finally
            {
                GameSettings.SetStore(null);
                if (File.Exists(path)) File.Delete(path);
            }
        }
    }
}
