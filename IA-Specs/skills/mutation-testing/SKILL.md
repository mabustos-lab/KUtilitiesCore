---
name: mutation-testing
description: Verifica la eficacia de las pruebas con análisis de mutación asistido por IA (¿una prueba fallaría si se introduce un bug pequeño?). Úsala al revisar una rama con pruebas débiles o ausentes, cuando adversarial-review ejecute su pasada de eficacia de pruebas, o tras TDD para reforzar aserciones más allá de la cobertura de líneas.
author: LIDR.co / eferro (adaptado para KUtilitiesCore)
version: 1.1.0
---

# mutation-testing Skill

Responde: **"¿Las pruebas detectarían un bug pequeño y deliberado en este cambio?"**

La cobertura de líneas muestra qué código se ejecutó; el análisis de mutación pregunta si las pruebas **detectarían** un cambio. Una suite con alta cobertura puede dejar pasar bugs importantes. Prefiere el triaje asistido por IA de los 5–10 sobrevivientes más críticos a perseguir una calificación.

Es de **solo lectura**: no modifica código ni pruebas. Reporta hallazgos; reforzar las pruebas es un paso aparte (con TDD, `AGENTS.md` §2 regla 5; marco MSTest, ADR-002).

## Concepto

1. Introduce mentalmente un cambio pequeño (**mutante**) en el código de producción.
2. Pregunta si las pruebas existentes **fallarían**.
3. Clasifica el resultado:

| Estado | Significado | Acción |
| :--- | :--- | :--- |
| **Killed** | Una prueba fallaría | Eficaz; sin acción |
| **Survived** | Las pruebas seguirían pasando | Reforzar o agregar una prueba |
| **No coverage** | Ninguna prueba ejercita el camino | Agregar una prueba de comportamiento |
| **Equivalent** | El comportamiento observable no cambia | Documentar y aceptar |

Un mutante que sobrevive es un bug que la suite no detectaría.

## Cuándo usarlo

- Siempre que lo invoque el **Paso 3 de `adversarial-review`** sobre una rama o PR que cambie código de producción.
- Después del VERDE de TDD, para comprobar que las aserciones matarían los mutantes relevantes.
- Al revisar una rama con pruebas que parecen cubrir, pero afirman poco.
- Al validar que un refactor no diluyó la capacidad de detección.

Omite el análisis profundo si la rama solo toca documentación, artefactos de OpenSpec, skills o configuración sin lógica de producción.

## Fuera de alcance

- **No** instales ni configures Stryker.NET u otra herramienta de mutación: un paquete nuevo requiere aprobación y un ADR (`AGENTS.md` §2 regla 10). Este skill es mental y de triaje con IA.
- **No** cambies el CI (`.github/workflows/`) ni introduzcas un umbral de mutación.
- **No** persigas 100 %: los equivalentes y los sobrevivientes de bajo valor se documentan y se aceptan.

## Proceso sobre la rama

### 1. Identifica los archivos de producción cambiados

Compara contra la rama base del PR (por defecto `Dev-NET10`):

```bash
git diff $(git merge-base HEAD Dev-NET10)..HEAD --name-only -- '*.cs' '*.xaml' \
  ':(exclude)*Tests/**' ':(exclude)**/bin/**' ':(exclude)**/obj/**' ':(exclude)**/*.Designer.cs' ':(exclude)**/*.resx'
```

Incluye los 14 proyectos de producción (`KUtilitiesCore/`, `KUtiitiesCore.Encryption/`, `KUtilities.Logger/`, `KUtilitiesCore.MVVM*/`, `KUtilitiesCore.Data*/`, `KUtilitiesCore.DataAccess*/`, `KUtilitiesCore.Dal/`, `KUtilitiesCore.GitHubUpdater/`; en `Data.WPF`, ViewModels y servicios). **Excluye** los proyectos `*Tests`, documentación, `openspec/`, `IA-Specs/`, `.agents/`, `.claude/`, carpetas excluidas de compilación (`SPHelper/`, `Paging/`) y código generado (`*.Designer.cs`).

### 2. Prioriza

| Prioridad | Qué |
| :--- | :--- |
| Alta | Contratos de `Dal` (hooks de conexión, Unit of Work y transacciones, `DataReaderConverter` y estrategias de mapeo); cifrado y hash (`Encryption`); validación y conversión (`KUtilitiesCore`); `ImportManager` (tipos, errores por celda, propiedad de `DataTable`); comparación de versiones en `GitHubUpdater` |
| Media | ViewModels con comandos y reglas de habilitación; políticas de Polly en `DataAccess.Http`; formateo de logs; conversiones de fecha y cultura |
| Baja / omitir | Estilos, plantillas XAML puramente visuales, textos de `.resx`, animaciones |

Limita el análisis profundo a los métodos de mayor retorno; reporta como máximo los **5–10 huecos críticos**.

### 3. Aplica operadores y revisa las pruebas

Para cada cambio priorizado aplica los operadores de abajo y pregunta por cada mutante:

1. ¿Alguna prueba ejercita este camino?
2. ¿Esa prueba **fallaría** con el mutante aplicado?
3. ¿La aserción es lo bastante específica (valor, estado, efecto secundario) y no solo "no lanzó excepción"?

Cuentan como matamutantes las pruebas **unitarias** que apuntan al sujeto cambiado: MSTest con Moq o dobles manuales (ADR-002) y, en `MVVMTests.EventCommandBinder`, xunit.v3. El checklist manual de UI de `Data.WPF`/`Data.Win` es apoyo para flujos visibles, no la defensa principal.

### 4. Registra los sobrevivientes

Pásalos a la tabla de hallazgos de `adversarial-review` con el área `tests/mutation`. Este skill no escribe archivos; si el usuario pide un reporte aparte, guárdalo en `openspec/changes/<id>/reports/AAAA-MM-DD-mutation-analysis.md`, breve y en español.

## Operadores de mutación

### Aritméticos y comparaciones

| Original | Mutante | La prueba debe usar |
| :--- | :--- | :--- |
| `a + b` / `a * b` | `a - b` / `a / b` | Operandos distintos de 0 y 1, donde el resultado difiera |
| `a < b` / `a >= b` | `a <= b` / `a > b` | El valor exacto del límite (fechas, rangos, cantidades) |

### Lógicos y nulos

| Original | Mutante | La prueba debe usar |
| :--- | :--- | :--- |
| `a && b` | `a \|\| b` | Un lado verdadero y el otro falso |
| `!a` | `a` | Un resultado que dependa de la negación |
| `x ?? y`, `x?.Prop` | Sin el valor alterno o sin la protección | Entrada nula o vacía |
| `Any()` / `All()` | `All()` / `Any()` | Colecciones mixtas y vacías |

### Retorno, guardas y efectos secundarios

| Original | Mutante | La prueba debe verificar |
| :--- | :--- | :--- |
| `return x` | Otro valor o `default` | El valor exacto o el estado persistido |
| Guarda o `return` temprano (`if (...) throw`, `ArgumentNullException.ThrowIfNull`) | Eliminada | Que el camino protegido siga bloqueado |
| Línea con efecto secundario (`Commit`, `Dispose`, `SetColumnError`, llamada a otro servicio) | Eliminada | El efecto observable (fila, llamada con argumentos, evento) |
| Texto o colección literal | Vacío | Contenido exacto cuando importa |

### Específicos de KUtilitiesCore

| Capa | Mutantes típicos | La prueba debe verificar |
| :--- | :--- | :--- |
| **Dal / DataAccess** | Quitar el `Commit` o el `Rollback`; registrar la transacción sin chequeo de vitalidad; disparar los hooks dos veces o fuera de orden; quitar la limpieza de `_openedConnection` al fallar; cambiar el `IsolationLevel` por omisión | Valor de retorno de `SaveChanges`, estado de la transacción, número de invocaciones de los hooks y la misma excepción cacheada en accesos posteriores |
| **Data / Data.Wizard** | Clonar en lugar de adoptar la `DataTable`; omitir `SetColumnError`; devolver `true` con cero filas; cambiar el tipo de columna de `CreateResultTable` | Identidad de la tabla, errores por celda, `IsValid` y tipos de columna exactos |
| **Encryption** | Cambiar el modo, IV o iteraciones; comparar hashes sin tiempo constante | Que un texto cifrado no se descifre con otra clave y que hash y verificación coincidan |
| **MVVM / Data.WPF / Data.Win** | Invertir `CanExecute`; quitar la notificación de cambio de propiedad; no desuscribir un evento | ViewModel con dobles: estado, comandos habilitados y llamadas con argumentos |

**Señales de alerta de un sobreviviente:** `Assert.NotNull` como única aserción; prueba que solo comprueba que no lanzó excepción; un solo lado de una condición; operandos neutros (0, 1); `Verify()` de Moq sin argumentos concretos o sin verificar el resultado; límites nunca probados; SP probado solo por su camino feliz.

## Severidad de los sobrevivientes

| Categoría | Descripción | Severidad en `adversarial-review` |
| :--- | :--- | :--- |
| Sobrevive: contrato público, datos o ruta de error | Las pruebas no detectarían un cambio de lógica relevante | **Mayor** (o **Bloqueante** si es seguridad o privacidad) |
| Sobrevive: aserción débil | El camino está cubierto, pero la aserción es floja | **Mayor** si es crítico para la aceptación; si no, **Menor** |
| Sin cobertura | Camino de producción cambiado sin prueba | **Mayor** cuando el change exige ese comportamiento |
| Sobrevive: solo log o texto de mensaje | Mutante de una cadena que no es contrato | **Menor** o **Pregunta** |
| Equivalente | Sin diferencia observable | Documentar; no inflar la presión por la calificación |

## Salida

Hallazgos para la tabla de `adversarial-review`:

| Severidad | Área | Hallazgo | Evidencia | Arreglo sugerido |
| :--- | :--- | :--- | :--- | :--- |
| Mayor | tests/mutation | `<resumen del mutante>` | `<archivo:método>` y por qué las pruebas pasarían | pruebas (y código o spec si hace falta) |

## Integración

El **Paso 3 de `adversarial-review`** lee este skill para el código de producción de la rama o PR. Los sobrevivientes que muestran huecos reales se vuelven hallazgos; los equivalentes y los de solo log quedan como Menor, Pregunta o aceptación documentada.

## Lista rápida

Para cada método priorizado:

- [ ] ¿Un cambio de operador aritmético haría fallar una prueba?
- [ ] ¿El valor límite (`>=` frente a `>`) está cubierto?
- [ ] ¿Se cubren combinaciones mixtas de `&&` / `||` (`AND` / `OR`)?
- [ ] ¿Quitar una guarda o una línea con efecto secundario haría fallar una prueba?
- [ ] ¿Se afirma el valor de retorno o el estado persistido de forma específica?
- [ ] ¿Se cubren las rutas de error y de acceso denegado (cada excepción documentada en `<exception>`)?
