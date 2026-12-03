# Informe del paso N+1: verificación de pruebas unitarias

- Fecha: 2026-12-01
- Cambio: `github-updater-private-releases`
- Rama: `feature/github-updater-private-releases` (desde `Dev-NET10`)
- Agente: Claude Code (Sonnet 5.5)
- Alcance: `KUtilitiesCore.GitHubUpdater` (BREAKING) y `KUtilitiesCore.Encryption` (aditivo). Sin base de datos: la verificación de BD no aplica.

## Comandos ejecutados

| Comando | Resultado |
|---|---|
| `dotnet build KUtilitiesCore.sln` (línea base, antes de cambiar) | 0 errores, **30 advertencias** (todas en proyectos de pruebas ajenos) |
| `dotnet test --solution KUtilitiesCore.sln` (línea base) | 225 pruebas, 1 error (`GitHubUpdateServiceTest`, 401 preexistente) |
| `dotnet build KUtiitiesCore.Encryption` | 0 errores, 0 advertencias (incluida `CA1416`) |
| `dotnet build KUtilitiesCore.GitHubUpdater` | 0 errores, 0 advertencias |
| `dotnet test --project KUtilitiesCore.GitHubUpdaterTests` | 247 pruebas: 244 correctas, 3 omitidas, 0 errores (~3,7 s) |
| `dotnet test --project KUtilitiesCoreTests` | 45 pruebas: 44 correctas, 1 omitida, 0 errores (~2,0 s) |
| `dotnet build KUtilitiesCore.sln --no-incremental` | 0 errores, **30 advertencias** (igual que la línea base; ninguna es de código nuevo) |
| `dotnet test --solution KUtilitiesCore.sln` | **462 pruebas: 457 correctas, 5 omitidas, 0 errores** (~18,8 s) |

## Resultados de las pruebas unitarias

- Pruebas específicas: GitHubUpdaterTests 244 aprobadas / 0 fallidas / 3 omitidas; KUtilitiesCoreTests 44 aprobadas / 0 fallidas / 1 omitida.
- Conjunto completo: 457 aprobadas, 0 fallidas, 5 omitidas (la línea base tenía 225 pruebas y 1 falla). **La falla 401 preexistente desapareció:** `GitHubUpdateServiceTest` pasó al patrón de integración opcional y queda `Inconclusive` sin las variables `KUTILS_IT_*`.
- Pruebas existentes: solo cambiaron `AppUpdateInfoTests`, `GitHubUpdateServiceTests` y `GitHubUpdateManagerIntegrationTests` (`git status` sobre `KUtilitiesCore.GitHubUpdaterTests` y `KUtilitiesCoreTests`). `DefaultVersionParserTests`, `WildcardAssetSelectorTests`, `AesEncryptionServiceTests` y `HashServiceTests` quedaron sin cambios y en verde.

### Pruebas omitidas

| Prueba | Motivo |
|---|---|
| `DpapiEncryptionServiceTests.GetDPAPIEncryptionService_OnNonWindows_ThrowsPlatformNotSupported` | `[OSCondition(Exclude, Windows)]`: no aplica en Windows |
| `EncryptedFileTokenProviderTests.CreateWithDpapi_OnNonWindows_ThrowsPlatformNotSupported` | `[OSCondition(Exclude, Windows)]`: no aplica en Windows |
| `GitHubUpdateServiceTests.GitHubUpdateServiceTest` | `Inconclusive`: faltan `KUTILS_IT_*` |
| `PrivateRepositoryIntegrationTests.PrivateRepository_CheckAndDownloadWithChecksum` | `Inconclusive`: faltan `KUTILS_IT_*` |
| `SqlLoggerTests.CreateLogger_And_LogMessage_ToSql` | Preexistente, ajena a este change |

### Cobertura parcial fuera de Windows

Este reporte se ejecutó en Windows 11. Las pruebas de DPAPI (`DpapiEncryptionServiceTests`, `EncryptedFileTokenProviderTests.CreateWithDpapi_RoundTrip…`) llevan `[OSCondition(Windows)]` y se omiten en otros sistemas; las dos pruebas «fuera de Windows» solo corren en Linux y macOS y **no se ejecutaron aquí**. La CI corre en `windows-latest`, así que ese camino queda sin ejecutar mientras no haya un trabajo en Linux.

## Notas

- **Prueba de integración real (tarea 11.3):** estaba pendiente al emitir este informe; el desarrollador la ejecutó el 2026-12-03 con resultado correcto (ver `2026-12-03-integracion-repositorio-privado.md`).
- **`CA1416` en consumidores:** el escenario «Consumidor sin guarda de plataforma» se verifica por construcción (el método y la clase llevan `[SupportedOSPlatform("windows")]` y el proyecto de pruebas necesitó la anotación para compilar sin advertencia). No hay una prueba automática del diagnóstico del compilador.
- **`GitHubUpdateService(IAppUpdateInfo)` anónimo:** se verifica por reflexión sobre el proveedor interno, porque sin manejador inyectado el servicio usaría la red real.
- **`LoadJson` con `apiUrl`:** el JSON que escribía 2.x nombra la propiedad `apI_URL` (política camelCase de `System.Text.Json` sobre `API_URL`). El spec describe `apiUrl`; `LoadJson` acepta ambos nombres.
- **`GitHubIssueReporter`:** acepta un tercer parámetro opcional `HttpMessageHandler? = null`, necesario para probar con un manejador falso que el token del proveedor llega en `Authorization` (el spec y `design.md` listan solo `(IAppUpdateInfo, IGitHubTokenProvider)`; ver «Desviaciones» más abajo).
- **Flujo TDD:** los tipos nuevos se escribieron tras observar el rojo por error de compilación (CS0117/CS0246/CS1503). Las pruebas de los grupos 7 a 10 se escribieron antes que su implementación y pasaron en la primera ejecución tras implementar; no se simuló ningún rojo artificial.

## Desviaciones respecto de `tasks.md` y `design.md`

1. `GitHubIssueReporter(IAppUpdateInfo, IGitHubTokenProvider, HttpMessageHandler? = null)`: tercer parámetro opcional (ver Notas). Es aditivo respecto de la firma del spec.
2. Un proveedor de token que falla en `GitHubIssueReporter.CreateIssueAsync` propaga la excepción del proveedor (no se envuelve en `GitHubUpdateException`); el spec solo exige el mapeo para consulta y descarga.
3. `GitHubAssetDownloader.DownloadAsync(url, …)` (ruta heredada) sigue las redirecciones por sí mismo (solo `https`, 5 saltos, sin reenviar `Authorization`) en lugar de la redirección automática de `HttpClient`.
4. Se eliminó la rama `#else` (WebClient, `NET48`) de `GitHubAssetDownloader.cs`, que ya no compilaba al quitar `SecureString`, y la rama `#if NET48` de `GitHubUpdateService.GetLatestReleaseAsync`/`GitHubIssueReporter`, reescritas en el mismo bloque.
5. Validación extra no pedida en `GetReleasesAsync`: propietario o repositorio vacíos y `API_URL` inválida producen `InvalidConfiguration` sin enviar solicitud.

## Trazabilidad escenario → prueba

Abreviaturas: **DPAPI** = `DpapiEncryptionServiceTests`; **EFP** = `EncryptedFileTokenProviderTests`; **IMP** = `InMemoryTokenProviderTests`; **CFG** = `AppUpdateInfoConfigurationTests`; **REL** = `GitHubUpdateServiceReleasesTests`; **LEG** = `GitHubUpdateServiceLegacyTests`; **DL** = `GitHubAssetDownloaderTests`; **DISC** = `GitHubUpdateManagerDiscoveryTests`; **TRY** = `GitHubUpdateManagerTryCheckTests`; **MDL** = `GitHubUpdateManagerDownloadTests`; **MLEG** = `GitHubUpdateManagerLegacyDownloadTests`; **SEM** = `SemanticVersionTests`; **SUMS** = `Sha256SumsFileTests`; **LEAK** = `TokenLeakTests`.

### `encryption-dpapi`

| Escenario | Prueba |
|---|---|
| Ida y vuelta en Windows | DPAPI `EncryptDecrypt_RoundTrip_ReturnsOriginal(CurrentUser)`, `Encrypt_ReturnsValidBase64_DifferentFromOriginal` |
| Alcance de equipo | DPAPI `EncryptDecrypt_RoundTrip_ReturnsOriginal(LocalMachine)` |
| Texto vacío | DPAPI `EncryptDecrypt_EmptyString_ReturnsEmptyString` |
| Texto cifrado corrupto | DPAPI `Decrypt_NotBase64_ThrowsFormatException`, `Decrypt_ValidBase64NotFromDpapi_ThrowsCryptographicException` |
| Llamada fuera de Windows | DPAPI `GetDPAPIEncryptionService_OnNonWindows_ThrowsPlatformNotSupported` (omitida en Windows) |
| Consumidor sin guarda (CA1416) | Por construcción; ver Notas |
| Inspección del proyecto (TFM y paquetes) | `git diff` de `KUtilitiesCore.Encryption.csproj` vacío (tarea 1.4) |

### `github-updater-credentials`

| Escenario | Prueba |
|---|---|
| Token rotado sin recrear objetos | REL `GetReleasesAsync_ProviderIsAskedOncePerOperation_AndRotatedTokenIsUsedNext` |
| Una llamada al proveedor por operación | DL `DownloadAssetAsync_RedirectToOtherHost_FollowsWithoutAuthorization_AndAsksProviderOnce`; MLEG `ProviderIsAskedOnce`; MDL `ProviderIsAskedOncePerOperation_SumsAndInstallerAreTwoOperations` |
| Repositorio público | REL `GetReleasesAsync_NoToken_SendsWithoutAuthorization` (null, vacío y espacios); LEG `GetLatestReleaseAsync_NullTokenProvider_SendsNoAuthorization`; DL `DownloadAssetAsync_NoToken_SendsWithoutAuthorization` |
| Servicio sin proveedor | LEG `SingleParameterConstructor_IsAnonymous` |
| Servicio de tokens caído | REL `GetReleasesAsync_ProviderThrows_IsTokenUnavailableAndSendsNothing`; DISC `TokenServiceDown_FindUpdateThrowsTokenUnavailableWithoutRequests` |
| Comprobación sin excepciones (proveedor) | TRY `ProviderThrows_IsFailedWithTokenUnavailable` |
| Ruta heredada (proveedor que lanza) | LEG `GetLatestReleaseAsync_ProviderThrows_ReturnsNullWithoutRequest`; MLEG `ProviderThrows_EmitsFailedAndDoesNotThrow` |
| Cancelación del llamador en el proveedor | REL `GetReleasesAsync_ProviderCanceledByCaller_PropagatesOperationCanceled` |
| Valor constante | IMP `GetTokenAsync_ReturnsSameValueOnEveryCall`, `GetTokenAsync_WithNull_ReturnsNullForAnonymousAccess` |
| Guardar y leer | EFP `SetToken_CreatesFolderAndFileWithOnlyCipherText_AndAnotherInstanceReadsIt`, `SetToken_Twice_ReplacesTheToken_AndLeavesNoTemporaryFiles`, `GetTokenAsync_ReadsAgainOnEachCall_SeesChangesFromAnotherInstance` |
| Sin token aprovisionado | EFP `GetTokenAsync_FileDoesNotExist_ReturnsNull` |
| Borrar el token | EFP `ClearToken_CalledTwice_DeletesFileAndNeverThrows`, `ClearToken_FolderDoesNotExist_DoesNotThrow` |
| Argumentos inválidos | EFP `Constructor_InvalidArguments_Throw`, `SetToken_InvalidToken_Throws` |
| Archivo cifrado por otro usuario | EFP `GetTokenAsync_UndecryptableContent_ThrowsInvalidOperationWithoutLeakingContent`; LEAK `ProviderFailures_NeverLeakTheTokenNorTheCipherText` (llega como `TokenUnavailable`) |
| Lecturas durante la rotación | EFP `GetTokenAsync_100ParallelReadsDuringSetToken_ReturnOldOrNewWithoutErrors` |
| Ida y vuelta con DPAPI / Alcance de equipo | EFP `CreateWithDpapi_RoundTrip_FileDoesNotContainPlaintext` (CurrentUser y LocalMachine) |
| Plataforma no Windows | EFP `CreateWithDpapi_OnNonWindows_ThrowsPlatformNotSupported` (omitida en Windows) |
| JSON guardado sin token | CFG `SaveChanges_WritesJsonWithoutAnyTokenProperty`, `Contracts_DoNotExposeTokenMembers`; LEAK `ConfigurationJson_NeverContainsTheToken` |
| JSON heredado con token | CFG `LoadJson_Legacy2xWithEncryptedToken_IgnoresTokenAndRestoresEverythingElse`, `SaveChanges_ThenLoadJson_RoundTripRestoresApiUrl`, `LoadJson_WithoutApiUrl_KeepsDefaultApiUrl` |
| Reporte de issues: argumentos nulos | `GitHubIssueReporterTests.Constructor_NullArguments_Throw`; además `CreateIssueAsync_SendsProviderTokenInAuthorization`, `CreateIssueAsync_ProviderReturnsNull_SendsWithoutAuthorization` |
| Fallas con un token centinela | LEAK `HttpFailures_NeverLeakTheToken_AcrossQueriesAndDownloads` (401, 403, 403 con límite, 404, 429, 500), `NetworkFailure_NeverLeaksTheToken`, `IntegrityFailure_NeverLeaksTheToken`, `ProviderFailures_NeverLeakTheTokenNorTheCipherText`, `ProviderThatLeaksIntoItsOwnMessage_…` |

### `github-asset-download`

| Escenario | Prueba |
|---|---|
| Solicitud a la API | DL `DownloadAssetAsync_FirstRequestGoesToApiUrlWithOctetStreamAndToken_AndSavesDirectContent` |
| Respuesta directa sin redirección | Misma prueba (contenido exacto y sobrescritura del destino) |
| Asset sin URL de API | DL `DownloadAssetAsync_AssetWithoutApiUrl_ThrowsArgumentExceptionWithoutRequests` (nula, vacía, espacios, relativa, `http`) |
| Argumentos nulos | DL `DownloadAssetAsync_NullAssetOrBlankDestination_Throw` |
| URL prefirmada en otro host | DL `DownloadAssetAsync_RedirectToOtherHost_FollowsWithoutAuthorization_AndAsksProviderOnce`, `DownloadAssetAsync_AllRedirectCodes_AreFollowed` |
| Redirección relativa | DL `DownloadAssetAsync_RelativeLocation_IsResolvedAgainstPreviousUrlWithoutAuthorization` |
| Redirección insegura | DL `DownloadAssetAsync_InsecureRedirect_IsInvalidResponseWithoutRequestingIt`, `DownloadAssetAsync_RedirectWithoutLocation_IsInvalidResponse` |
| Demasiadas redirecciones | DL `DownloadAssetAsync_FiveRedirects_AreAccepted_SixAreRejected` |
| Token sin permiso (404) y matriz de errores | DL `DownloadAssetAsync_HttpErrors_MapToReason_EmitFailedAndLeaveNoFile` (401, 403, 404, 429, 500), `DownloadAssetAsync_ProviderThrows_IsTokenUnavailableWithoutRequests`, `DownloadAssetAsync_NetworkException_IsNetwork` |
| Corte de red a mitad de la descarga | DL `DownloadAssetAsync_ConnectionCutMidway_IsNetworkAndPartialFileIsDeleted` |
| Destino sin permisos | DL `DownloadAssetAsync_DestinationFolderMissing_PropagatesFileSystemExceptionUnwrapped` |
| Falla después de escribir parte del contenido | DL `DownloadAssetAsync_ConnectionCutMidway_…` |
| Archivo grande (50 MB) | DL `DownloadAssetAsync_50MB_IsIdenticalAndProgressNeverDecreases` |
| Falla notificada por evento | DL `DownloadAssetAsync_HttpErrors_MapToReason_EmitFailedAndLeaveNoFile`; secuencia: `DownloadAssetAsync_EmitsWaitDownloadingDownloadedInOrder` |
| Cancelación durante la lectura | DL `DownloadAssetAsync_CanceledWhileReading_EmitsFailed_DeletesFile_AndThrowsOperationCanceled`; MDL `Canceled_ThrowsOperationCanceled` |
| Dos descargas en paralelo | DL `DownloadAssetAsync_TwoParallelDownloads_EachFileHasItsContent` |
| Suma correcta | MDL `CorrectChecksum_KeepsFileAndReturnsAsset_AndReadsSumsBeforeInstaller`, `ChecksumComparison_IgnoresCase` |
| Suma incorrecta | MDL `WrongChecksum_DeletesFile_EmitsFailed_AndThrowsIntegrityFailureWithBothHashes`; LEAK `IntegrityFailure_NeverLeaksTheToken` |
| Falta SHA256SUMS.txt | MDL `MissingSumsAsset_IsIntegrityFailureWithoutRequestingInstaller` |
| El archivo no está listado | MDL `AssetNotListedInSums_IsIntegrityFailureWithoutRequestingInstaller` |
| Verificación no exigida | MDL `ChecksumNotRequired_DoesNotRequestSums` |
| SHA256SUMS.txt demasiado grande (límite 1 MB) | MDL `SumsLargerThan1MB_IsInvalidResponse` |
| Formatos de línea aceptados | SUMS `Parse_AcceptsTextAndBinaryFormats_…`, `Parse_WindowsLineEndingsAndBom_AreHandled`, `Parse_MalformedHash_IsIgnored` |
| Nombre repetido con hashes distintos | SUMS `TryGetHash_NameRepeatedWithDifferentHashes_ReturnsFalse`, `TryGetHash_NameRepeatedWithSameHash_ReturnsTrue` |
| Archivo vacío / 10 000 líneas | SUMS `Parse_EmptyContent_ListsNothing`, `Parse_10000Lines_AllResolved` |
| Pruebas sin red / manejador sigue usable | REL `GetReleasesAsync_InjectedHandlerIsNotDisposed`; DL (todas con manejador falso, `Disposed == false`) |
| Redirección automática activada | LEG `Constructors_RejectNullProviderAndAutoRedirectHandler` |
| Sin manejador inyectado / proveedor nulo | LEG `Constructors_RejectNullProviderAndAutoRedirectHandler`, `SingleParameterConstructor_IsAnonymous` (no hay prueba de red real del manejador propio; ver Notas) |
| Release sin asset que coincida | MDL `NoMatchingAsset_IsInvalidConfigurationWithPattern`, `ReleaseWithoutAssets_IsInvalidConfiguration` |
| SHA256SUMS.txt no se elige como instalador | MDL `WildcardPattern_NeverPicksSumsFileAsInstaller` |
| Repositorio privado con la API heredada | MLEG `WithToken_DownloadsByApi_AndDoesNotForwardAuthorizationAfterRedirect` |
| Falla en la API heredada | MLEG `Http401_EmitsFailedAndDoesNotThrow` |
| Repositorio público sin token | MLEG `WithoutToken_UsesBrowserDownloadUrlWithoutAuthorization`, `WithTokenButNoApiUrl_FallsBackToBrowserDownloadUrl`, `DoesNotVerifyIntegrity_EvenWhenOptionsRequireIt`; DL `DownloadAsync_Legacy_*` |
| `GitHubAsset.Url` desde JSON real de la API | DL `GitHubAsset_Url_IsDeserializedFromRealApiJson` |

### `github-release-discovery`

| Escenario | Prueba |
|---|---|
| Matriz de precedencia | SEM `CompareTo_FollowsSemVerPrecedence` (11 casos), `Operators_BehaveConsistentlyWithCompareTo` |
| Prefijo y metadatos de compilación | SEM `Equality_IgnoresPrefixAndBuildMetadata`, `ToString_IsNormalizedWithoutPrefix`, `Parse_ExposesParts` |
| Texto que no es SemVer | SEM `TryParse_Invalid_ReturnsFalse_AndParseThrowsFormatException` (1.2, 1.2.3.4, 01.2.3, 1.2.3-, release-1.2.3, vacío, null, desbordamiento, saltos de línea) |
| `DefaultVersionParser` sin cambios | `DefaultVersionParserTests` (sin modificar), `GitHubUpdateManagerIntegrationTests.DefaultVersionParser_ShouldParseCorrectly` |
| Release con tag no SemVer / ninguna válida | DISC `InvalidTag_IsIgnoredWithTraceWarning`, `OnlyInvalidTags_MeansNoUpdateNotError` |
| Estable ignora prelanzamientos y borradores | DISC `Stable_IgnoresPreReleasesAndDrafts`, `Stable_IsTheDefaultChannel` |
| Tag con prelanzamiento marcado como estable | DISC `Stable_ExcludesPreReleaseTagEvenIfNotMarkedPrerelease` |
| Prelanzamiento más reciente / de candidata a final / borrador nunca | DISC `PreRelease_OffersNewerPreRelease`, `PreRelease_GoesFromReleaseCandidateToFinal`, `PreRelease_NeverOffersDrafts` |
| Filtro de texto heredado | DISC `TextChannel_IsCombinedWithStableChannel`, `TextChannel_IsCaseInsensitive`, `LegacySuffixChannel_IsExcludedFromStable_ButAvailableInPreReleaseChannel` |
| Parche de una línea anterior publicado después | DISC `HighestVersionWins_EvenIfOlderLineWasPublishedLater` |
| Ya actualizado / sin releases / 100 releases | DISC `AlreadyUpToDate_ReturnsNull`, `EmptyList_ReturnsNullWithoutError`, `HundredReleasesInRandomOrder_PicksTheHighestEligible`; REL `GetReleasesAsync_100Releases_AreAllDeserialized` |
| Versión de cuatro partes | DISC `InvalidCurrentVersion_IsInvalidConfigurationWithoutRequests` |
| Errores tipados (401, 403, límite, 404, red, tiempo de espera, inesperada, proveedor) | REL `GetReleasesAsync_HttpErrors_MapToReason` (401, 403, 403 con límite, 403 con `retry-after`, 429 ×2, 404, 500, 502), `GetReleasesAsync_InvalidBody_IsInvalidResponse`, `GetReleasesAsync_HttpRequestException_IsNetworkWithInnerException`, `GetReleasesAsync_TimeoutNotCausedByCaller_IsTimeout`, `GetReleasesAsync_ProviderThrows_…`, `GetReleasesAsync_BlankOwnerOrInvalidApiUrl_…` |
| Cancelación del llamador | DISC `Canceled_ThrowsOperationCanceledException`; REL `GetReleasesAsync_CallerAlreadyCanceled_…`, `GetReleasesAsync_CallerCancelsWhileSending_…` |
| Estados distinguibles | TRY `HttpFailures_AreDistinguishableAndNeverUpToDate`, `Timeout_IsFailedWithTimeout`, `CallerCancellation_IsFailedWithCanceledAndDoesNotThrow`, `ProviderThrows_…`, `InvalidCurrentVersion_…`, `UnexpectedException_IsFailedWithUnknown` |
| Actualización disponible / al día | TRY `UpdateAvailable_CarriesReleaseAndVersion`, `UpToDate_WhenNothingNewer`; `UpdateCheckResultTests` |
| Llamadas concurrentes | TRY `TenParallelCalls_ReturnTheSameStateWithoutExceptions` |
| Error en la ruta heredada | LEG `GetLatestReleaseAsync_Http401_ReturnsNullWithoutThrowing`, `GetLatestReleaseAsync_SendsProviderTokenAndKeepsDateOrderAndTextFilter`; DISC `LegacyCheckForUpdates_StillUsesVersionParserAndDateOrder`; `GitHubUpdateManagerIntegrationTests.CheckForUpdatesAsync_*` |

## Actualización 2026-12-03

Al repetir la suite en `Release` falló de forma intermitente `GetTokenAsync_100ParallelReadsDuringSetToken_…`. Se corrigió `EncryptedFileTokenProvider` (bloqueo por archivo) y se agregó `SetToken_UnderContinuousReadsFromAnotherInstance_NeverFails`, que fallaba antes del cambio. Nuevo resultado en `Release`: 463 pruebas, 458 correctas, 5 omitidas, 0 fallidas (5 pasadas); 30 advertencias. La concurrencia entre procesos no se probó.

## Actualización 2026-12-03: hallazgos de la revisión adversarial

`ReviewFindingsTests` (11 pruebas) cubre M1, m1, m2, m5 y m7; 8 fallaban antes de los arreglos. Resultado en `Release`: 474 pruebas, 469 correctas, 5 omitidas, 0 fallidas (3 pasadas); 30 advertencias. Desde este cambio, `GitHubIssueReporter` sí envuelve la falla del proveedor (la desviación 2 de la lista anterior queda sin efecto).

## Resultado

- Estado del paso N+1: **APROBADO** (0 fallidas; 30 advertencias de compilación, las mismas de la línea base).
- Problemas de bloqueo: ninguno. La evidencia de integración real (tarea 11.3) está en `2026-12-03-integracion-repositorio-privado.md`.
