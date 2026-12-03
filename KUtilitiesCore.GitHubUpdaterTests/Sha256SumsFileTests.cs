using System.Text;
using KUtilitiesCore.GitHubUpdater.Helpers;

namespace KUtilitiesCore.GitHubUpdaterTests
{
    [TestClass]
    public sealed class Sha256SumsFileTests
    {
        private static readonly string H1 = new('a', 64);
        private static readonly string H2 = new('b', 64);
        private static readonly string H3 = new('c', 64);

        [TestMethod]
        public void Parse_AcceptsTextAndBinaryFormats_IgnoresEmptyAndGarbageLines_AndIsCaseInsensitiveOnNames()
        {
            string content = $"{H1}  Setup.msi\n\n{H2.ToUpperInvariant()} *App.zip\nbasura\n";

            var file = Sha256SumsFile.Parse(content);

            Assert.IsTrue(file.TryGetHash("setup.msi", out string? setup));
            Assert.AreEqual(H1, setup);
            Assert.IsTrue(file.TryGetHash("App.zip", out string? app));
            Assert.AreEqual(H2, app, "El hash se normaliza a minúsculas.");
            Assert.IsFalse(file.TryGetHash("basura", out _));
            Assert.IsFalse(file.TryGetHash("otro.exe", out string? none));
            Assert.IsNull(none);
        }

        [TestMethod]
        public void Parse_WindowsLineEndingsAndBom_AreHandled()
        {
            string content = "﻿" + $"{H1}  Setup.msi\r\n{H2}  App.zip\r\n";

            var file = Sha256SumsFile.Parse(content);

            Assert.IsTrue(file.TryGetHash("Setup.msi", out string? setup));
            Assert.AreEqual(H1, setup);
            Assert.IsTrue(file.TryGetHash("App.zip", out _));
        }

        [TestMethod]
        public void TryGetHash_NameRepeatedWithDifferentHashes_ReturnsFalse()
        {
            var file = Sha256SumsFile.Parse($"{H1}  Setup.msi\n{H2}  Setup.msi\n{H3}  Other.msi\n");

            Assert.IsFalse(file.TryGetHash("Setup.msi", out _));
            Assert.IsTrue(file.TryGetHash("Other.msi", out _));
        }

        [TestMethod]
        public void TryGetHash_NameRepeatedWithSameHash_ReturnsTrue()
        {
            var file = Sha256SumsFile.Parse($"{H1}  Setup.msi\n{H1.ToUpperInvariant()} *setup.msi\n");

            Assert.IsTrue(file.TryGetHash("Setup.msi", out string? hash));
            Assert.AreEqual(H1, hash);
        }

        [TestMethod]
        [DataRow("")]
        [DataRow("   \n\n")]
        public void Parse_EmptyContent_ListsNothing(string content)
        {
            var file = Sha256SumsFile.Parse(content);

            Assert.IsFalse(file.TryGetHash("Setup.msi", out _));
        }

        [TestMethod]
        [DataRow("abc  Setup.msi")]                                       // hash demasiado corto
        [DataRow("zzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzz  Setup.msi")] // no hexadecimal
        public void Parse_MalformedHash_IsIgnored(string line)
        {
            Assert.IsFalse(Sha256SumsFile.Parse(line).TryGetHash("Setup.msi", out _));
        }

        [TestMethod]
        public void TryGetHash_NullOrEmptyName_ReturnsFalse()
        {
            var file = Sha256SumsFile.Parse($"{H1}  Setup.msi");

            Assert.IsFalse(file.TryGetHash(null!, out _));
            Assert.IsFalse(file.TryGetHash("", out _));
        }

        [TestMethod]
        public void Parse_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => Sha256SumsFile.Parse(null!));
        }

        [TestMethod]
        public void Parse_10000Lines_AllResolved()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < 10_000; i++)
                sb.Append(i.ToString("x64")).Append("  file-").Append(i).Append(".bin\n");

            var file = Sha256SumsFile.Parse(sb.ToString());

            Assert.IsTrue(file.TryGetHash("file-0.bin", out _));
            Assert.IsTrue(file.TryGetHash("file-9999.bin", out string? last));
            Assert.AreEqual(9999.ToString("x64"), last);
        }
    }
}
