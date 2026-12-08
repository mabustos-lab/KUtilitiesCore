using KUtilitiesCore.GitHubUpdater.Helpers;

namespace KUtilitiesCore.GitHubUpdaterTests
{
    [TestClass]
    public sealed class SemanticVersionTests
    {
        [TestMethod]
        [DataRow("1.2.3-rc.1", "1.2.3", -1)]
        [DataRow("1.2.3-rc.2", "1.2.3-rc.1", 1)]
        [DataRow("1.2.4", "1.2.3", 1)]
        [DataRow("1.2.3-rc.10", "1.2.3-rc.2", 1)]
        [DataRow("1.2.3-1", "1.2.3-alpha", -1)]          // numérico < alfanumérico
        [DataRow("1.2.3-alpha", "1.2.3-alpha.1", -1)]    // menos identificadores < más identificadores
        [DataRow("1.2.3-alpha", "1.2.3-beta", -1)]       // comparación ordinal
        [DataRow("1.2.3-RC", "1.2.3-rc", -1)]            // ordinal: mayúsculas antes que minúsculas
        [DataRow("2.0.0", "1.99.99", 1)]
        [DataRow("1.10.0", "1.9.0", 1)]
        [DataRow("1.2.3-99999999999999999999", "1.2.3-9999999999999999999", 1)] // numérico enorme sin desbordar
        public void CompareTo_FollowsSemVerPrecedence(string left, string right, int expectedSign)
        {
            var a = SemanticVersion.Parse(left);
            var b = SemanticVersion.Parse(right);

            Assert.AreEqual(expectedSign, Math.Sign(a.CompareTo(b)));
            Assert.AreEqual(-expectedSign, Math.Sign(b.CompareTo(a)));
        }

        [TestMethod]
        [DataRow("v1.2.3")]
        [DataRow("V1.2.3")]
        [DataRow("1.2.3")]
        [DataRow("1.2.3+build.7")]
        [DataRow("v1.2.3+otro")]
        public void Equality_IgnoresPrefixAndBuildMetadata(string text)
        {
            var reference = SemanticVersion.Parse("1.2.3");
            var other = SemanticVersion.Parse(text);

            Assert.AreEqual(reference, other);
            Assert.IsTrue(reference == other);
            Assert.IsFalse(reference != other);
            Assert.AreEqual(reference.GetHashCode(), other.GetHashCode());
            Assert.AreEqual(0, reference.CompareTo(other));
        }

        [TestMethod]
        public void Operators_BehaveConsistentlyWithCompareTo()
        {
            var low = SemanticVersion.Parse("1.2.3-rc.1");
            var high = SemanticVersion.Parse("1.2.3");

            Assert.IsTrue(low < high);
            Assert.IsTrue(high > low);
            Assert.IsTrue(low <= high);
            Assert.IsTrue(high >= low);
            Assert.IsTrue(low <= SemanticVersion.Parse("1.2.3-rc.1"));
            Assert.IsFalse(low > high);
            Assert.IsFalse(low == high);
            Assert.IsTrue(low != high);
        }

        [TestMethod]
        public void Operators_WithNull_AreSafe()
        {
            SemanticVersion? none = null;
            var value = SemanticVersion.Parse("1.0.0");

            Assert.IsTrue(none == null);
            Assert.IsFalse(value == null);
            Assert.IsTrue(none < value);
            Assert.IsTrue(value > none);
            Assert.AreEqual(1, value.CompareTo(null));
            Assert.IsFalse(value.Equals(null));
            Assert.IsFalse(value.Equals((object?)"1.0.0"));
        }

        [TestMethod]
        public void Parse_ExposesParts()
        {
            var v = SemanticVersion.Parse("v10.20.30-rc.1+build.5");

            Assert.AreEqual(10, v.Major);
            Assert.AreEqual(20, v.Minor);
            Assert.AreEqual(30, v.Patch);
            Assert.AreEqual("rc.1", v.PreRelease);
            Assert.AreEqual("build.5", v.Build);
            Assert.IsTrue(v.IsPreRelease);
        }

        [TestMethod]
        public void Parse_StableVersion_HasEmptyPreReleaseAndBuild()
        {
            var v = SemanticVersion.Parse("1.2.3");

            Assert.AreEqual(string.Empty, v.PreRelease);
            Assert.AreEqual(string.Empty, v.Build);
            Assert.IsFalse(v.IsPreRelease);
        }

        [TestMethod]
        [DataRow("v1.2.3", "1.2.3")]
        [DataRow("V1.2.3-rc.1", "1.2.3-rc.1")]
        [DataRow("1.2.3-rc.1+b.7", "1.2.3-rc.1+b.7")]
        public void ToString_IsNormalizedWithoutPrefix(string input, string expected)
        {
            Assert.AreEqual(expected, SemanticVersion.Parse(input).ToString());
        }

        [TestMethod]
        [DataRow("1.2")]
        [DataRow("1.2.3.4")]
        [DataRow("01.2.3")]
        [DataRow("1.02.3")]
        [DataRow("1.2.3-")]
        [DataRow("1.2.3-rc..1")]
        [DataRow("1.2.3-01")]
        [DataRow("1.2.3+")]
        [DataRow("release-1.2.3")]
        [DataRow("")]
        [DataRow("   ")]
        [DataRow(null)]
        [DataRow("99999999999.0.0")]
        [DataRow("1.2.3 ")]
        [DataRow("1.2.3\n")]
        public void TryParse_Invalid_ReturnsFalse_AndParseThrowsFormatException(string? text)
        {
            Assert.IsFalse(SemanticVersion.TryParse(text, out var result));
            Assert.IsNull(result);

            var ex = Assert.Throws<FormatException>(() => SemanticVersion.Parse(text!));
            if (!string.IsNullOrEmpty(text))
                StringAssert.Contains(ex.Message, text);
            StringAssert.Contains(ex.Message, "versión semántica");
        }

        [TestMethod]
        public void TryParse_Valid_ReturnsTrueWithValue()
        {
            Assert.IsTrue(SemanticVersion.TryParse("v1.0.0-alpha.1", out var v));
            Assert.AreEqual("1.0.0-alpha.1", v!.ToString());
        }
    }
}
