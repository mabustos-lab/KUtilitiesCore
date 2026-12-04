using KUtilitiesCore.Data.WPF.Importer;
using System.Globalization;

namespace KUtilitiesCore.Data.WPFTests.WPF
{
    /// <summary>
    /// Pruebas de la numeración de filas que presenta la lista de errores.
    /// </summary>
    [TestClass]
    public sealed class WizardRowErrorIndexConverterTests
    {
        [TestMethod]
        [DataRow(0, "1")]
        [DataRow(1, "2")]
        [DataRow(-1, "-")]
        [DataRow("x", "-")]
        public void Convert_PresentsTheRowNumberFromOne(object value, string expected)
        {
            var converter = new WizardRowErrorIndexConverter();

            var text = converter.Convert(value, typeof(string), null, CultureInfo.InvariantCulture);

            Assert.AreEqual(expected, Convert.ToString(text, CultureInfo.InvariantCulture));
        }
    }
}
