using System.Runtime.Versioning;
using System.Security.Cryptography;
using KUtilitiesCore.GitHubUpdater;
using KUtilitiesCore.GitHubUpdaterTests.TestDoubles;

namespace KUtilitiesCore.GitHubUpdaterTests
{
    [TestClass]
    [SupportedOSPlatform("windows")] // Solo informa al analizador (CA1416); la ejecución se controla con [OSCondition].
    public sealed class EncryptedFileTokenProviderTests
    {
        private static EncryptedFileTokenProvider Create(string path) => new(new PrefixEncryptionService(), path);

        [TestMethod]
        public async Task SetToken_CreatesFolderAndFileWithOnlyCipherText_AndAnotherInstanceReadsIt()
        {
            using var dir = new TempDirectory();
            string path = dir.Combine("nueva", "carpeta", "token.bin");

            Create(path).SetToken("abc");
            string? read = await Create(path).GetTokenAsync();

            Assert.IsTrue(File.Exists(path));
            Assert.AreEqual("ENC:abc", File.ReadAllText(path));
            Assert.AreEqual("abc", read);
            Assert.AreEqual(path, Create(path).FilePath);
        }

        [TestMethod]
        public async Task SetToken_Twice_ReplacesTheToken_AndLeavesNoTemporaryFiles()
        {
            using var dir = new TempDirectory();
            string path = dir.Combine("token.bin");
            var provider = Create(path);

            provider.SetToken("uno");
            provider.SetToken("dos");

            Assert.AreEqual("dos", await provider.GetTokenAsync());
            Assert.HasCount(1, Directory.GetFiles(dir.Path));
        }

        [TestMethod]
        public async Task GetTokenAsync_FileDoesNotExist_ReturnsNull()
        {
            using var dir = new TempDirectory();

            Assert.IsNull(await Create(dir.Combine("no-existe", "token.bin")).GetTokenAsync());
        }

        [TestMethod]
        public void ClearToken_CalledTwice_DeletesFileAndNeverThrows()
        {
            using var dir = new TempDirectory();
            string path = dir.Combine("token.bin");
            var provider = Create(path);
            provider.SetToken("abc");

            provider.ClearToken();
            provider.ClearToken();

            Assert.IsFalse(File.Exists(path));
        }

        [TestMethod]
        public void ClearToken_FolderDoesNotExist_DoesNotThrow()
        {
            using var dir = new TempDirectory();

            Create(dir.Combine("no-existe", "token.bin")).ClearToken();
        }

        [TestMethod]
        public void Constructor_InvalidArguments_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => new EncryptedFileTokenProvider(null!, "x.bin"));
            Assert.Throws<ArgumentNullException>(() => new EncryptedFileTokenProvider(new PrefixEncryptionService(), null!));
            Assert.Throws<ArgumentException>(() => new EncryptedFileTokenProvider(new PrefixEncryptionService(), ""));
        }

        [TestMethod]
        public void SetToken_InvalidToken_Throws()
        {
            using var dir = new TempDirectory();
            var provider = Create(dir.Combine("token.bin"));

            Assert.Throws<ArgumentNullException>(() => provider.SetToken(null!));
            Assert.Throws<ArgumentException>(() => provider.SetToken(""));
            Assert.Throws<ArgumentException>(() => provider.SetToken("   "));
        }

        [TestMethod]
        public async Task GetTokenAsync_UndecryptableContent_ThrowsInvalidOperationWithoutLeakingContent()
        {
            using var dir = new TempDirectory();
            string path = dir.Combine("token.bin");
            Directory.CreateDirectory(dir.Path);
            const string foreign = "CONTENIDO-CIFRADO-POR-OTRO-USUARIO";
            File.WriteAllText(path, foreign);

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(async () => await Create(path).GetTokenAsync());

            StringAssert.Contains(ex.Message, "SetToken");
            Assert.DoesNotContain(foreign, ex.ToString());
        }

        [TestMethod]
        public async Task GetTokenAsync_100ParallelReadsDuringSetToken_ReturnOldOrNewWithoutErrors()
        {
            using var dir = new TempDirectory();
            string path = dir.Combine("token.bin");
            var provider = Create(path);
            provider.SetToken("viejo");

            var reads = Enumerable.Range(0, 100)
                .Select(_ => Task.Run(async () => await provider.GetTokenAsync()))
                .ToList();
            var write = Task.Run(() => provider.SetToken("nuevo"));

            await Task.WhenAll(reads.Cast<Task>().Append(write));

            foreach (var read in reads)
            {
                string? value = await read;
                Assert.IsTrue(value == "viejo" || value == "nuevo", $"Valor inesperado: {value}");
            }
        }

        [TestMethod]
        public async Task SetToken_UnderContinuousReadsFromAnotherInstance_NeverFails()
        {
            using var dir = new TempDirectory();
            string path = dir.Combine("token.bin");
            var writer = Create(path);
            writer.SetToken("viejo");
            var reader = Create(path);
            using var done = new CancellationTokenSource();

            var reads = Enumerable.Range(0, 32).Select(_ => Task.Run(async () =>
            {
                while (!done.IsCancellationRequested)
                {
                    string? value = await reader.GetTokenAsync();
                    Assert.IsTrue(value == "viejo" || value == "nuevo", $"Valor inesperado: {value}");
                }
            })).ToList();

            try
            {
                for (int i = 0; i < 20; i++)
                    writer.SetToken("nuevo");
            }
            finally
            {
                await done.CancelAsync();
            }

            await Task.WhenAll(reads);
        }

        [TestMethod]
        public async Task GetTokenAsync_ReadsAgainOnEachCall_SeesChangesFromAnotherInstance()
        {
            using var dir = new TempDirectory();
            string path = dir.Combine("token.bin");
            var reader = Create(path);
            Create(path).SetToken("uno");
            Assert.AreEqual("uno", await reader.GetTokenAsync());

            Create(path).SetToken("dos");

            Assert.AreEqual("dos", await reader.GetTokenAsync());
        }

        [TestMethod]
        [OSCondition(OperatingSystems.Windows)]
        [DataRow(DataProtectionScope.CurrentUser)]
        [DataRow(DataProtectionScope.LocalMachine)]
        public async Task CreateWithDpapi_RoundTrip_FileDoesNotContainPlaintext(DataProtectionScope scope)
        {
            using var dir = new TempDirectory();
            string path = dir.Combine("token.bin");

            EncryptedFileTokenProvider.CreateWithDpapi(path, scope).SetToken("ghp_secreto_dpapi");
            string? read = await EncryptedFileTokenProvider.CreateWithDpapi(path, scope).GetTokenAsync();

            Assert.AreEqual("ghp_secreto_dpapi", read);
            Assert.DoesNotContain("ghp_secreto_dpapi", File.ReadAllText(path));
        }

        [TestMethod]
        [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
        public void CreateWithDpapi_OnNonWindows_ThrowsPlatformNotSupported()
        {
            Assert.Throws<PlatformNotSupportedException>(() => EncryptedFileTokenProvider.CreateWithDpapi("x.bin"));
        }
    }
}
