# wpf-ui-localization Specification

## Purpose

Define de dónde salen los textos visibles del asistente de importación, del diálogo de mensajes y del diálogo de exportación de `KUtilitiesCore.Data.WPF`.

## Requirements

### Requirement: Textos de interfaz desde recursos
Los textos visibles propios de `Data.WPF` DEBEN (SHALL) provenir de un recurso del ensamblado cuya cultura neutra es español. La excepción única es la opción de mapeo «(Ignorar)».

#### Scenario: Vistas sin literales
- **WHEN** se inspecciona el XAML de las vistas de `Data.WPF`
- **THEN** ningún título, encabezado, contenido o texto visible con palabras está escrito como literal

#### Scenario: Resolución en tiempo de ejecución
- **WHEN** se instancia cualquiera de las vistas
- **THEN** sus etiquetas muestran el valor del recurso correspondiente

### Requirement: Español como respaldo para cualquier cultura
`Data.WPF` DEBE (MUST) mostrar los textos en español cuando la cultura de interfaz activa no tiene traducción.

#### Scenario: Cultura sin recursos propios
- **WHEN** la cultura de interfaz es `en-US` o `fr-FR`
- **THEN** cada texto del recurso se resuelve a su valor en español, sin valores vacíos ni excepciones

### Requirement: Textos sin cambios tras la migración
La migración DEBE (SHALL) conservar el texto visible, los marcadores de formato y el valor de la constante pública de la opción «(Ignorar)».

#### Scenario: Mensaje con valores variables
- **WHEN** la validación informa 3 errores
- **THEN** el aviso es «Se encontraron 3 errores de validación.»

#### Scenario: Filtro del diálogo de apertura
- **WHEN** se abre la selección de archivo del asistente
- **THEN** el filtro ofrece las mismas descripciones y los mismos patrones que antes de la migración

### Requirement: Título del diálogo de exportación
La exportación de datos de WPF DEBE (SHALL) usar el título del recurso cuando el consumidor no indica uno, y respetar el que indique.

#### Scenario: Sin título
- **WHEN** se llama a la exportación sin `titleDialog` o con `null`
- **THEN** el diálogo se titula «Guardar exportación de datos.»

#### Scenario: Título del consumidor
- **WHEN** se llama a la exportación con un título propio
- **THEN** el diálogo usa ese título sin modificarlo
