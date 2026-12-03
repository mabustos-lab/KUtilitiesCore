# Spec Delta

## MODIFIED Requirements

### Requirement: Compilación sin warnings en proyectos de librería

Todos los proyectos de librería de la solución DEBEN (MUST) compilar sin emit warnings. La verificación DEBE (MUST) hacerse con un build completo de la solución, no incremental, para evitar falsos negativos por caché de compilación.

#### Scenario: Build completo de la solución

- **WHEN** se ejecuta `dotnet build KUtilitiesCore.sln --no-incremental`
- **THEN** la compilación finaliza con 0 errores y 0 warnings atribuibles a los 14 proyectos de librería (incluidos los nuevos `KUtilitiesCore.Data.Wizard` y `KUtilitiesCore.Data.WPF`)

## ADDED Requirements

### Requirement: Compilación sin warnings en proyectos de pruebas

Todos los proyectos de pruebas de la solución DEBEN (MUST) compilar sin warnings, tanto en `Debug` como en `Release`, de modo que cualquier warning de la solución sea una regresión.

#### Scenario: Solución completa sin warnings

- **WHEN** se ejecuta `dotnet build KUtilitiesCore.sln --no-incremental` en `Debug` y en `Release`
- **THEN** cada compilación finaliza con 0 errores y 0 warnings

#### Scenario: Warning nuevo en una prueba

- **GIVEN** una prueba nueva que introduce un warning
- **WHEN** se compila la solución
- **THEN** el total deja de ser 0 y la definición de terminado no se cumple

### Requirement: Warnings de pruebas resueltos sin supresiones

Los proyectos de pruebas NO DEBEN (MUST NOT) alcanzar los cero warnings con `NoWarn`, `#pragma warning disable`, el operador `!`, inicializadores `= null!` ni cambiando su configuración `Nullable`. La corrección DEBE (MUST) reflejar el flujo real de valores `null` y conservar el comportamiento de las pruebas.

#### Scenario: Revisión de las correcciones

- **WHEN** se revisan los cambios del código de pruebas
- **THEN** no aparece ningún `NoWarn`, `#pragma warning disable`, operador `!` ni `= null!` nuevo, y ningún `.csproj` cambia

#### Scenario: Mismas pruebas y mismos resultados

- **WHEN** se ejecuta la suite completa antes y después de las correcciones
- **THEN** el número de pruebas, sus nombres visibles y el resultado de cada una son los mismos
