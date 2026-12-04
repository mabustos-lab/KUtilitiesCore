using KUtilitiesCore.Data.WPF.Properties;
using System.Collections;
using System.Globalization;
using System.Reflection;

namespace KUtilitiesCore.Data.WPFTests.Localization
{
    /// <summary>
    /// Pruebas del recurso de textos de interfaz: correspondencia entre claves y
    /// propiedades de la clase tipada (escrita a mano) y respaldo en español.
    /// </summary>
    [TestClass]
    public sealed class StringsTests
    {
        [TestMethod]
        public void Strings_PropertiesAndResourceKeys_MatchBothWays()
        {
            var resources = ReadNeutralResources();
            var properties = TextProperties().ToDictionary(p => p.Name, p => (string?)p.GetValue(null));

            CollectionAssert.AreEquivalent(resources.Keys.ToList(), properties.Keys.ToList());
            foreach (var pair in resources)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(pair.Value), $"La clave {pair.Key} esta vacia.");
                Assert.AreEqual(pair.Value, properties[pair.Key], pair.Key);
            }
        }

        [TestMethod]
        [DataRow("en-US")]
        [DataRow("fr-FR")]
        public void Strings_CultureWithoutTranslation_FallsBackToSpanish(string cultureName)
        {
            var culture = CultureInfo.GetCultureInfo(cultureName);

            foreach (var pair in ReadNeutralResources())
            {
                Assert.AreEqual(pair.Value, Strings.ResourceManager.GetString(pair.Key, culture), pair.Key);
            }

            Assert.AreEqual("Cancelar", Strings.ResourceManager.GetString("Common_CancelButton", culture));
        }

        private static Dictionary<string, string> ReadNeutralResources()
        {
            var set = Strings.ResourceManager.GetResourceSet(CultureInfo.InvariantCulture, true, true)!;
            return set.Cast<DictionaryEntry>().ToDictionary(e => (string)e.Key, e => (string)e.Value!);
        }

        private static IEnumerable<PropertyInfo> TextProperties()
            => typeof(Strings)
                .GetProperties(BindingFlags.Public | BindingFlags.Static)
                .Where(p => p.PropertyType == typeof(string));
    }
}
