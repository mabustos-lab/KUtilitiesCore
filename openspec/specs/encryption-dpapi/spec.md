# encryption-dpapi Specification

## Purpose

Define la disponibilidad y el comportamiento del servicio de cifrado DPAPI de `KUtilitiesCore.Encryption` sobre `net10.0`: cifrado ligado al usuario o al equipo en Windows y un error claro en otras plataformas.

## Requirements

### Requirement: DPAPI disponible en net10.0
`FactoryEncryptionService.GetDPAPIEncryptionService(DataProtectionScope scope = CurrentUser)` DEBE (MUST) existir en el ensamblado `net10.0` publicado y devolver un `IEncryptionService` que cifra con DPAPI en el alcance indicado y entrega el resultado en Base64.

#### Scenario: Ida y vuelta en Windows
- **GIVEN** Windows
- **WHEN** se cifra `token-de-prueba` y se descifra el resultado con el mismo servicio
- **THEN** el texto cifrado es Base64 válido, distinto del original, y el descifrado devuelve `token-de-prueba`

#### Scenario: Alcance de equipo
- **GIVEN** Windows y un servicio con `DataProtectionScope.LocalMachine`
- **WHEN** se cifra y se descifra un texto
- **THEN** se recupera el texto original

#### Scenario: Texto vacío
- **WHEN** se cifra una cadena vacía y se descifra el resultado
- **THEN** se recupera una cadena vacía

#### Scenario: Texto cifrado corrupto
- **WHEN** se descifra un texto que no es Base64
- **THEN** se lanza `FormatException`
- **AND WHEN** se descifra un Base64 válido que no proviene de DPAPI
- **THEN** se lanza `CryptographicException`

### Requirement: DPAPI solo en Windows
La fábrica y el servicio DPAPI DEBEN (MUST) declararse con `[SupportedOSPlatform("windows")]`, y fuera de Windows `GetDPAPIEncryptionService` DEBE (MUST) lanzar `PlatformNotSupportedException` con el mensaje «DPAPI solo está disponible en Windows.».

#### Scenario: Llamada fuera de Windows
- **WHEN** se llama a `GetDPAPIEncryptionService` en Linux o macOS
- **THEN** se lanza `PlatformNotSupportedException` con ese mensaje

#### Scenario: Consumidor sin guarda de plataforma
- **WHEN** un proyecto `net10.0` llama a `GetDPAPIEncryptionService` desde un método no anotado para Windows ni protegido con `OperatingSystem.IsWindows()`
- **THEN** el compilador emite la advertencia `CA1416`

### Requirement: Target de Encryption sin cambios
`KUtilitiesCore.Encryption` DEBE (MUST) seguir declarando únicamente `net10.0`; habilitar DPAPI NO DEBE (MUST NOT) agregar un TFM `net10.0-windows` ni paquetes nuevos.

#### Scenario: Inspección del proyecto
- **WHEN** se inspecciona `KUtilitiesCore.Encryption.csproj` tras el change
- **THEN** declara `<TargetFramework>net10.0</TargetFramework>` y las mismas `PackageReference` que antes
