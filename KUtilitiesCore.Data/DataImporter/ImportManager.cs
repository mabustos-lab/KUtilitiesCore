using KUtilitiesCore.Data.DataImporter.Interfaces;
using KUtilitiesCore.Data.ImportDefinition;
using KUtilitiesCore.Data.Validation.Core;
using KUtilitiesCore.Extensions;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace KUtilitiesCore.Data.DataImporter
{
    /// <summary>
    /// Clase principal (Independiente de UI). Gestiona el DataTable, la configuración de columnas y
    /// la orquestación.
    /// </summary>
    public class ImportManager : IDisposable
    {
        #region Fields

        private DataTable _rawDataSource;
        private bool disposedValue;

        #endregion Fields

        #region Constructors

        /// <summary>
        /// Inicializa el gestor de importación con las colecciones de definiciones, el resultado
        /// de validación y los DataTables de origen y destino vacíos.
        /// </summary>
        public ImportManager()
        {
            ColumnDefinitions = new FieldDefinitionCollection();
            ValidationErrors = new ValidationResult();
            DataSource = new DataTable();
            _rawDataSource = new DataTable();
        }

        #endregion Constructors

        #region Properties

        /// <summary>
        /// Configuración de mapeo
        /// </summary>
        public FieldDefinitionCollection ColumnDefinitions { get; private set; }

        /// <summary>
        /// El DataTable mantiene todo como string para permitir edición en UI sin errores de cast inmediatos.
        /// </summary>
        public DataTable DataSource { get; }

        /// <summary>
        /// Almacena errores de validación actuales para que la UI pueda consultarlos (pintar celdas rojas)
        /// </summary>
        public ValidationResult ValidationErrors { get; private set; }

        #endregion Properties

        #region Methods

        /// <summary>
        /// Libera el DataTable de destino. El origen crudo es propiedad del llamador
        /// (ver <see cref="ReadData(DataTable)"/>) y no se dispone aquí.
        /// </summary>
        public void Dispose()
        {
            // No cambie este código. Coloque el código de limpieza en el método "Dispose(bool disposing)".
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Obtiene las filas inválidas del DataTable
        /// </summary>
        /// <returns>Enumerable de filas inválidas</returns>
        public IEnumerable<DataRow> GetInvalidRows()
        {
            return DataSource.Rows.Cast<DataRow>()
                .Where(row => !(row["_IsValid"] is bool isValid && isValid));
        }

        /// <summary>
        /// Obtiene las filas válidas del DataTable
        /// </summary>
        /// <returns>Enumerable de filas válidas</returns>
        public IEnumerable<DataRow> GetValidRows()
        {
            return DataSource.Rows.Cast<DataRow>()
                .Where(row => row["_IsValid"] is bool isValid && isValid);
        }

        /// <summary>
        /// Carga datos desde una fuente externa (CSV, Excel, etc.)
        /// </summary>
        /// <param name="reader">Lector de datos</param>
        /// <exception cref="ArgumentNullException">Cuando reader es null</exception>
        /// <exception cref="InvalidOperationException">
        /// Cuando no hay definiciones de columnas configuradas
        /// </exception>
        /// <exception cref="ArgumentException">Cuando el lector no está configurado correctamente</exception>
        public void LoadData(IDataSourceReader reader)
        {
            if (reader == null)
            {
                throw new ArgumentNullException(nameof(reader), "El lector de datos no puede ser nulo.");
            }

            if (ColumnDefinitions.Count == 0)
            {
                throw new InvalidOperationException("No se encuentra configurado las definiciones de columnas.");
            }

            if (!reader.CanRead)
            {
                throw new ArgumentException("No se encuentra configurado IDataSourceReader para importar datos.", nameof(reader));
            }

            try
            {
                var rawData = ReadDataWithValidation(reader);
                ReadData(rawData);
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is ArgumentException)
            {
                // Re-lanzar excepciones conocidas
                throw;
            }
            catch (Exception ex)
            {
                throw new DataLoadException("Error al cargar los datos desde la fuente.", ex);
            }
        }

        /// <summary>
        /// Lee los datos de la tabla provista por el llamador y la adopta como origen crudo,
        /// sin clonar su contenido.
        /// </summary>
        /// <remarks>
        /// Semántica de propiedad: la tabla provista pertenece al llamador y esta clase no la
        /// dispone. Los errores de validación se pintan directamente sobre ella (SetColumnError)
        /// y los valores por defecto se aplican en el propio origen, de modo que la UI que
        /// entregó la tabla refleja el estado real de cada celda. Se descartó el clon interno
        /// anterior porque aislaba la tabla original: los errores quedaban pintados en una copia
        /// que la UI nunca observaba, además de duplicar la memoria con archivos grandes.
        /// <para>
        /// Las filas borradas de la tabla (<see cref="DataRowState.Deleted"/> o ya retiradas) se
        /// omiten: no se mapean, no se validan, no llegan al resultado y se les retiran las marcas
        /// de error que conservaban de una validación anterior. El
        /// índice de cada error sigue siendo la posición de su fila en la tabla provista,
        /// contando las borradas pendientes de aceptar.
        /// </para>
        /// </remarks>
        /// <param name="rawData">Tabla de origen con columnas de texto, provista por el llamador.</param>
        /// <exception cref="ArgumentNullException">Cuando <paramref name="rawData"/> es <c>null</c>.</exception>
        public void ReadData(DataTable rawData)
        {
            ArgumentNullException.ThrowIfNull(rawData);

            _rawDataSource = rawData;
            ConfigurarDataTable();
            DataSource.Clear();
            for (int rowIndex = 0; rowIndex < _rawDataSource.Rows.Count; rowIndex++)
            {
                DataRow rawRow = _rawDataSource.Rows[rowIndex];
                if (rawRow.RowState == DataRowState.Deleted)
                {
                    // Una fila borrada conserva sus marcas de la validación anterior: se retiran
                    // para que la tabla provista no siga señalando errores que ya no existen.
                    rawRow.ClearErrors();
                    continue;
                }

                DataRow newRow = DataSource.NewRow();

                // Mapeo seguro: Si la columna origen existe en el lector, la usamos.
                foreach (var col in ColumnDefinitions)
                {
                    // Busqueda por case-insensitive
                    var dtColumn = _rawDataSource.Columns
                        .Cast<DataColumn>()
                        .FirstOrDefault(
                            x => string.Equals(
                                x.ColumnName,
                                col.SourceColumnName,
                                StringComparison.OrdinalIgnoreCase));
                    if (dtColumn != null)
                    {
                        newRow[col.FieldName] = rawRow[dtColumn.ColumnName]?.ToString();
                    }
                    //else if (!col.AllowNull)
                    //{
                    //    // Registrar advertencia para columnas requeridas faltantes
                    //    ValidationErrors.AddErrorMessage($"Columna requerida '{col.SourceColumnName}' no encontrada en el origen de datos.");
                    //}
                }

                newRow["_RowIndex"] = rowIndex;
                newRow["_IsValid"] = false; // Se validará explícitamente después
                DataSource.Rows.Add(newRow);
            }
        }

        /// <summary>
        /// Establece la definición de las columnas
        /// </summary>
        /// <param name="mapping">Configuración de mapeo</param>
        /// <exception cref="ArgumentNullException">Cuando mapping es null</exception>
        public void SetMapping(FieldDefinitionCollection mapping)
        {
            ColumnDefinitions = mapping ?? throw new ArgumentNullException(nameof(mapping), "La configuración de mapeo no puede ser nula.");

            // Reiniciar estado si hay definiciones nuevas
            if (DataSource.Columns.Count > 0 && mapping.Count > 0)
            {
                DataSource.Reset();
                ConfigurarDataTable();
            }
        }

        /// <summary>
        /// Valida los tipos de datos en C# (Int, DateTime, etc.) y las reglas de negocio de cada
        /// definición. Este método debe llamarse al cargar y cada vez que el usuario edite una
        /// celda en la UI.
        /// </summary>
        /// <remarks>
        /// Cada fallo marca su celda (<c>SetColumnError</c>) en <see cref="DataSource"/> y en la
        /// tabla provista, e invalida la fila. Además, la fila con fallos lleva en
        /// <see cref="DataRow.RowError"/> un resumen con una línea «Campo: mensaje» por fallo,
        /// tenga o no el campo una columna de origen; es lo que una vista enlazada obtiene de
        /// <c>IDataErrorInfo.Error</c>.
        /// </remarks>
        /// <returns>
        /// True si todos los datos son válidos; una tabla sin filas no es importable
        /// y también devuelve <c>false</c>, manteniendo coherencia con
        /// <see cref="ValidationResult.IsValid"/> para que UI y llamadores reaccionen igual.
        /// </returns>
        public bool ValidateDataTypes()
        {
            ValidationErrors.Errors.Clear();

            if (DataSource.Rows.Count == 0)
            {
                // Una tabla sin filas no es importable: el retorno debe ser coherente con
                // ValidationErrors.IsValid para que la UI y los llamadores reaccionen igual.
                ValidationErrors.AddErrorMessage("No hay datos para validar.");
                return false;
            }

            bool allRowsValid = true;

            // Validar columnas requeridas en el origen
            ValidateRequiredColumns();

            // Validar cada fila
            foreach (DataRow row in DataSource.Rows)
            {
                bool rowValid = ValidateRow(row);
                row["_IsValid"] = rowValid;

                if (!rowValid)
                {
                    allRowsValid = false;
                }
            }

            return allRowsValid && ValidationErrors.IsValid;
        }

        /// <summary>
        /// Construye una tabla resultado nueva, tipada según el tipo destino de cada definición
        /// y libre de las columnas de control (<c>_RowIndex</c>/<c>_IsValid</c>) del proceso interno.
        /// El llamador es dueño de la tabla devuelta: puede disponerla sin afectar al manager.
        /// </summary>
        /// <remarks>
        /// <see cref="DataSource"/> mantiene todo como texto para pintar errores en la UI;
        /// esta proyección tipada existe para que el consumidor reciba datos ya convertidos y
        /// desacoplados del ciclo de validación/edición del asistente.
        /// </remarks>
        /// <example>
        /// <code>
        /// var manager = new ImportManager();
        /// manager.SetMapping(mapping);
        /// manager.ReadData(rawData);
        /// if (manager.ValidateDataTypes())
        /// {
        ///     DataTable resultado = manager.CreateResultTable();
        /// }
        /// </code>
        /// </example>
        /// <returns>Una <see cref="DataTable"/> nueva con una columna tipada por campo.</returns>
        public DataTable CreateResultTable()
        {
            var result = new DataTable();
            foreach (var def in ColumnDefinitions)
            {
                result.Columns.Add(def.FieldName, def.TargetType ?? typeof(string));
            }

            foreach (DataRow sourceRow in DataSource.Rows)
            {
                DataRow targetRow = result.NewRow();
                foreach (var def in ColumnDefinitions)
                {
                    targetRow[def.FieldName] = ResolveResultValue(def, sourceRow[def.FieldName]);
                }
                result.Rows.Add(targetRow);
            }

            return result;
        }

        /// <summary>
        /// Resuelve el valor final de una celda del resultado: convierte al tipo destino
        /// mediante el convertidor de la definición, o degrada a DefaultValue/DBNull cuando
        /// la celda está vacía y la definición lo permite.
        /// </summary>
        /// <param name="def">Definición del campo que gobierna conversión y valores por defecto.</param>
        /// <param name="cellValue">Valor crudo de la celda (texto) en <see cref="DataSource"/>.</param>
        /// <returns>Valor convertido, DefaultValue o <see cref="DBNull.Value"/>.</returns>
        private static object ResolveResultValue(IFieldDefinitionItem def, object? cellValue)
        {
            bool isEmpty = cellValue == null
                || cellValue == DBNull.Value
                || (cellValue is string text && string.IsNullOrEmpty(text));

            if (isEmpty)
            {
                return !def.AllowNull && def.DefaultValue != null ? def.DefaultValue : DBNull.Value;
            }

            return def.TypeConverter?.TryConvert(cellValue!.ToString() ?? string.Empty) ?? DBNull.Value;
        }

        /// <summary>
        /// Libera el DataTable de destino cuando <paramref name="disposing"/> es <c>true</c>.
        /// El origen crudo no se dispone: pertenece al llamador que lo entregó a
        /// <see cref="ReadData(DataTable)"/>.
        /// </summary>
        /// <param name="disposing"><c>true</c> si se invoca desde Dispose; <c>false</c> si viene del finalizador.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    DataSource.Dispose();
                }

                // TODO: liberar los recursos no administrados (objetos no administrados) y reemplazar el finalizador
                // TODO: establecer los campos grandes como NULL
                disposedValue = true;
            }
        }

        /// <summary>
        /// Lee datos del lector con validación previa
        /// </summary>
        private static DataTable ReadDataWithValidation(IDataSourceReader reader)
        {
            try
            {
                return reader.ReadData();
            }
            catch (FileNotFoundException ex)
            {
                throw new DataLoadException($"Archivo no encontrado: {ex.Message}", ex);
            }
            catch (IOException ex)
            {
                throw new DataLoadException($"Error de E/S al leer el archivo: {ex.Message}", ex);
            }
            catch (UnauthorizedAccessException ex)
            {
                throw new DataLoadException($"Acceso no autorizado al archivo: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// Configura el DataTable con las definiciones de columna
        /// </summary>
        private void ConfigurarDataTable()
        {
            DataSource.Reset();

            // Agregamos columnas de negocio (todo string)
            foreach (var field in ColumnDefinitions)
            {
                DataColumn dc = DataSource.Columns.Add(field.FieldName, typeof(string));
                dc.Caption = field.SourceColumnName;
                //dc.AllowDBNull = field.AllowNull;
            }

            // Agregamos columnas de control internas (útiles para la UI)
            DataSource.Columns.Add("_RowIndex", typeof(int));
            DataSource.Columns.Add("_IsValid", typeof(bool));
        }

        /// <summary>
        /// Obtiene el nombre de columna interno por el nombre de columna fuente
        /// </summary>
        private string GetColumnNameBySource(string sourceColumnName)
        {
            return ColumnDefinitions
                .FirstOrDefault(x => x.SourceColumnName == sourceColumnName)?
                .FieldName ?? sourceColumnName;
        }

        /// <summary>
        /// Valida las columnas requeridas
        /// </summary>
        private void ValidateRequiredColumns()
        {
            var requiredColumns = ColumnDefinitions
                .Where(x => !x.AllowNull)
                .Select(x => x.SourceColumnName)
                .ToList();

            if (!requiredColumns.Any())
                return;

            // Verificar que las columnas requeridas tengan datos
            var emptyRequiredColumns = requiredColumns
                .Where(colName =>
                    DataSource.Rows.Cast<DataRow>()
                        .All(row => string.IsNullOrWhiteSpace(row[GetColumnNameBySource(colName)]?.ToString())))
                .ToList();

            if (emptyRequiredColumns.Any())
            {
                ValidationErrors.AddErrorMessage($"Columnas requeridas sin datos: {string.Join(", ", emptyRequiredColumns)}.");
            }
        }

        /// <summary>
        /// Anota un fallo sobre las celdas afectadas y lo suma al resumen de la fila.
        /// </summary>
        private static void MarkFailure(
            IFieldDefinitionItem definition,
            string message,
            DataRow mappedRow,
            DataRow rawRow,
            DataColumn? sourceColumn,
            List<string> rowSummary)
        {
            AppendColumnError(mappedRow, mappedRow.Table.Columns[definition.FieldName]!, message);

            // Sin columna de origen no hay celda que marcar: el resumen de la fila es la
            // única señal en la tabla provista.
            if (sourceColumn != null)
            {
                AppendColumnError(rawRow, sourceColumn, message);
            }

            rowSummary.Add($"{definition.DisplayName}: {message}");
        }

        /// <summary>
        /// Agrega el mensaje al error de la celda sin sobrescribir los anteriores.
        /// </summary>
        private static void AppendColumnError(DataRow row, DataColumn column, string message)
        {
            var current = row.GetColumnError(column);
            row.SetColumnError(
                column,
                string.IsNullOrEmpty(current) ? message : current + Environment.NewLine + message);
        }

        /// <summary>
        /// Valida una fila individual
        /// </summary>
        private bool ValidateRow(DataRow row)
        {
            int rowIndex = (int)row["_RowIndex"];
            DataRow rawRow = _rawDataSource.Rows[rowIndex];
            var rowSummary = new List<string>();
            row.ClearErrors();
            rawRow.ClearErrors();

            foreach (var def in ColumnDefinitions)
            {
                string value = row[def.FieldName]?.ToString() ?? string.Empty;
                var dcSource = _rawDataSource.Columns
                    .Cast<DataColumn>()
                    .FirstOrDefault(
                        x => x.ColumnName.Equals(def.SourceColumnName, StringComparison.InvariantCultureIgnoreCase));

                // Validar campo requerido
                if (!def.AllowNull && string.IsNullOrWhiteSpace(value))
                {
                    if (def.DefaultValue != null)
                    {
                        row[def.FieldName] = def.DefaultValue.ToString();
                        if (dcSource != null)
                            rawRow[dcSource] = def.DefaultValue.ToString();
                        continue;
                    }

                    string errMsg = $"El campo '{def.DisplayName}' es requerido.";
                    // PropertyName identifica el campo de negocio (FieldName), no la columna
                    // del archivo: la columna origen varía por archivo y pertenece al
                    // transporte; el consumidor razona sobre el campo destino, estable.
                    ValidationErrors.AddError(new ValidationFailure(def.FieldName, errMsg, rowIndex));
                    MarkFailure(def, errMsg, row, rawRow, dcSource, rowSummary);
                    continue;
                }

                // Si está vacío y permite nulos, no validar tipo
                if(string.IsNullOrWhiteSpace(value) && def.AllowNull)
                {
                    if (def.DefaultValue != null)
                        row[def.FieldName]=def.DefaultValue.ToString();
                    continue;
                }

                // Validar tipo de dato
                if (!def.IsValidValueType(value))
                {
                    string errMsg = $"Se esperaba un valor de tipo [{def.TargetType?.Name ?? "desconocido"}] para el valor '{value}'.";
                    // Mismo contrato que el campo requerido: PropertyName = FieldName.
                    ValidationErrors.AddError(new ValidationFailure(def.FieldName, errMsg, rowIndex, value));
                    MarkFailure(def, errMsg, row, rawRow, dcSource, rowSummary);
                }
                else
                {
                    // TypeConverter es null-safe: IsValidValueType ya exige un convertidor válido
                    // para llegar a esta rama, pero se usa ?. por si el contrato cambia.
                    foreach (var failure in RunBusinessRules(def, def.TypeConverter?.TryConvert(value), rowIndex))
                    {
                        MarkFailure(def, failure.ErrorMessage ?? string.Empty, row, rawRow, dcSource, rowSummary);
                    }
                }
            }

            if (rowSummary.Count == 0)
            {
                return true;
            }

            var rowError = string.Join(Environment.NewLine, rowSummary);
            row.RowError = rowError;
            rawRow.RowError = rowError;
            return false;
        }

        /// <summary>
        /// Ejecuta las reglas de negocio configuradas para el campo contra el valor ya convertido.
        /// El valor puede ser <c>null</c> cuando el convertidor no logró convertir; las reglas
        /// deciden si lo aceptan o lo reportan como fallo.
        /// </summary>
        /// <returns>Los fallos de las reglas, ya registrados en <see cref="ValidationErrors"/>.</returns>
        private List<ValidationFailure> RunBusinessRules(IFieldDefinitionItem definition, object? convertedValue, int currentRowIndex)
        {
            var failures = new List<ValidationFailure>();
            if (definition.ValidationRules == null)
            {
                return failures;
            }

            foreach (var rule in definition.ValidationRules)
            {
                var ruleFailures = rule.Validate(convertedValue, definition.FieldName);
                if (ruleFailures == null)
                {
                    continue;
                }

                foreach (var item in ruleFailures)
                {
                    item.IndexRow = currentRowIndex;
                    ValidationErrors.Errors.Add(item);
                    failures.Add(item);
                }
            }

            return failures;
        }

        #endregion Methods
    }
}