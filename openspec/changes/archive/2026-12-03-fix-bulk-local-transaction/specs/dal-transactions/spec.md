# Spec Delta

## ADDED Requirements

### Requirement: Transacción local de la carga masiva
Cuando una carga masiva (`BulkCopy` o `BulkInsert`) se invoca sin transacción externa, DEBERÁ (SHALL) ejecutarse dentro de una transacción local `ReadCommitted` propia: confirmada si la carga termina bien, revertida si falla, y liberada en ambos casos, sin dejar transacción pendiente en la conexión del contexto. Un error de la carga DEBERÁ (SHALL) propagarse sin cambiar su tipo.

#### Scenario: Carga sin transacción externa que termina bien
- **WHEN** se invoca `BulkInsert` o `BulkCopy` con filas válidas y sin transacción externa
- **THEN** las filas quedan persistidas y son visibles desde otra conexión

#### Scenario: La conexión queda libre tras la carga
- **WHEN** termina una carga sin transacción externa, con éxito o con error
- **THEN** una operación posterior del mismo contexto sin transacción se ejecuta en autocommit, sin error por transacción pendiente

#### Scenario: Base sin aislamiento snapshot
- **WHEN** se invoca una carga sin transacción externa contra una base con `ALLOW_SNAPSHOT_ISOLATION OFF`
- **THEN** la carga se ejecuta y persiste, porque la transacción local no usa `Snapshot`

#### Scenario: Carga sin transacción externa que falla
- **WHEN** la carga sin transacción externa falla (por ejemplo, la tabla destino no existe o una columna no admite el valor)
- **THEN** se propaga la excepción original del proveedor, ninguna fila de esa carga queda persistida y la transacción local se revierte y se libera

#### Scenario: Carga vacía sin transacción externa
- **WHEN** se invoca `BulkInsert` con una colección vacía o `BulkCopy` con un `DataTable` sin filas, sin transacción externa
- **THEN** no se persiste ninguna fila, no se lanza excepción y no queda transacción pendiente

### Requirement: La transacción externa de la carga masiva es del llamador
Cuando una carga masiva recibe una transacción externa viva de la misma conexión, DEBERÁ (SHALL) enlistarse en ella y NO DEBERÁ (MUST NOT) confirmarla, revertirla ni liberarla, tanto si la carga termina bien como si falla: decidir su resultado es responsabilidad del llamador.

#### Scenario: El llamador revierte después de una carga correcta
- **WHEN** se invoca una carga con transacción externa, termina bien y el llamador revierte la transacción
- **THEN** ninguna fila de la carga queda persistida

#### Scenario: El llamador confirma después de una carga correcta
- **WHEN** se invoca una carga con transacción externa, termina bien y el llamador confirma la transacción
- **THEN** las filas quedan persistidas

#### Scenario: La carga con transacción externa falla
- **WHEN** una carga con transacción externa falla
- **THEN** se propaga la excepción original del proveedor y el servicio no confirma, revierte ni libera la transacción externa
