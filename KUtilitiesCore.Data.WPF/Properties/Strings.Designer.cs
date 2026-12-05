#nullable enable
using System.Globalization;
using System.Resources;

namespace KUtilitiesCore.Data.WPF.Properties
{
    /// <summary>
    /// Textos de interfaz de <c>KUtilitiesCore.Data.WPF</c>, resueltos desde <c>Strings.resx</c>
    /// (cultura neutra: español).
    /// </summary>
    /// <remarks>
    /// Clase escrita y versionada a mano (<c>dotnet build</c> no ejecuta el generador de Visual
    /// Studio): al agregar o quitar una clave del <c>.resx</c> actualiza aquí su propiedad. Es
    /// pública para que el XAML la consuma con <c>{x:Static}</c>.
    /// </remarks>
    public static class Strings
    {
        /// <summary>Gestor de los recursos incrustados.</summary>
        public static ResourceManager ResourceManager { get; } =
            new("KUtilitiesCore.Data.WPF.Properties.Strings", typeof(Strings).Assembly);

        /// <summary>Cultura usada al resolver; <see langword="null"/> usa <see cref="CultureInfo.CurrentUICulture"/>.</summary>
        public static CultureInfo? Culture { get; set; }

        /// <summary>«Tiene encabezados»</summary>
        public static string Common_HasHeaderCheckBox => Get(nameof(Common_HasHeaderCheckBox));

        /// <summary>«Aceptar»</summary>
        public static string Common_AcceptButton => Get(nameof(Common_AcceptButton));

        /// <summary>«Cancelar»</summary>
        public static string Common_CancelButton => Get(nameof(Common_CancelButton));

        /// <summary>«Sí»</summary>
        public static string Common_YesButton => Get(nameof(Common_YesButton));

        /// <summary>«No»</summary>
        public static string Common_NoButton => Get(nameof(Common_NoButton));

        /// <summary>«Delimitador:»</summary>
        public static string CsvConfig_DelimiterLabel => Get(nameof(CsvConfig_DelimiterLabel));

        /// <summary>«Quitar espacios en los valores»</summary>
        public static string CsvConfig_TrimValuesCheckBox => Get(nameof(CsvConfig_TrimValuesCheckBox));

        /// <summary>«Ignorar líneas vacías»</summary>
        public static string CsvConfig_IgnoreEmptyLinesCheckBox => Get(nameof(CsvConfig_IgnoreEmptyLinesCheckBox));

        /// <summary>«Coma (,)»</summary>
        public static string CsvConfig_CommaDelimiter => Get(nameof(CsvConfig_CommaDelimiter));

        /// <summary>«Punto y coma (;)»</summary>
        public static string CsvConfig_SemicolonDelimiter => Get(nameof(CsvConfig_SemicolonDelimiter));

        /// <summary>«Pipe (|)»</summary>
        public static string CsvConfig_PipeDelimiter => Get(nameof(CsvConfig_PipeDelimiter));

        /// <summary>«Tabulación»</summary>
        public static string CsvConfig_TabDelimiter => Get(nameof(CsvConfig_TabDelimiter));

        /// <summary>«Hoja:»</summary>
        public static string ExcelConfig_SheetLabel => Get(nameof(ExcelConfig_SheetLabel));

        /// <summary>«Fila inicial:»</summary>
        public static string ExcelConfig_StartRowLabel => Get(nameof(ExcelConfig_StartRowLabel));

        /// <summary>«Fila final (0 = todas):»</summary>
        public static string ExcelConfig_EndRowLabel => Get(nameof(ExcelConfig_EndRowLabel));

        /// <summary>«Asistente de Importación de Datos»</summary>
        public static string ImportWizard_WindowTitle => Get(nameof(ImportWizard_WindowTitle));

        /// <summary>«Archivo:»</summary>
        public static string ImportWizard_FileLabel => Get(nameof(ImportWizard_FileLabel));

        /// <summary>«Cargar»</summary>
        public static string ImportWizard_LoadButton => Get(nameof(ImportWizard_LoadButton));

        /// <summary>«Mapeo de Campos»</summary>
        public static string ImportWizard_MappingGroupHeader => Get(nameof(ImportWizard_MappingGroupHeader));

        /// <summary>«Campo Destino»</summary>
        public static string ImportWizard_TargetFieldColumn => Get(nameof(ImportWizard_TargetFieldColumn));

        /// <summary>«Columna Origen (Archivo)»</summary>
        public static string ImportWizard_SourceColumnColumn => Get(nameof(ImportWizard_SourceColumnColumn));

        /// <summary>«Datos Importados (Editable)»</summary>
        public static string ImportWizard_PreviewTabHeader => Get(nameof(ImportWizard_PreviewTabHeader));

        /// <summary>«Mostrar solo filas con errores.»</summary>
        public static string ImportWizard_ErrorsOnlyCheckBox => Get(nameof(ImportWizard_ErrorsOnlyCheckBox));

        /// <summary>«Errores de Validación»</summary>
        public static string ImportWizard_ErrorsTabHeader => Get(nameof(ImportWizard_ErrorsTabHeader));

        /// <summary>«Fila»</summary>
        public static string ImportWizard_RowColumn => Get(nameof(ImportWizard_RowColumn));

        /// <summary>«Campo»</summary>
        public static string ImportWizard_FieldColumn => Get(nameof(ImportWizard_FieldColumn));

        /// <summary>«Mensaje»</summary>
        public static string ImportWizard_MessageColumn => Get(nameof(ImportWizard_MessageColumn));

        /// <summary>«Aceptar e Importar»</summary>
        public static string ImportWizard_ImportButton => Get(nameof(ImportWizard_ImportButton));

        /// <summary>«Filas cargadas: {0:N0}»</summary>
        public static string ImportWizard_LoadedRowsFormat => Get(nameof(ImportWizard_LoadedRowsFormat));

        /// <summary>«Todos los archivos soportados»</summary>
        public static string ImportWizard_AllSupportedFilesFilter => Get(nameof(ImportWizard_AllSupportedFilesFilter));

        /// <summary>«Archivos de Texto (*.csv, *.tsv;*.psv;*.txt)»</summary>
        public static string ImportWizard_TextFilesFilter => Get(nameof(ImportWizard_TextFilesFilter));

        /// <summary>«Excel (*.xlsx, *.xls)»</summary>
        public static string ImportWizard_ExcelFilesFilter => Get(nameof(ImportWizard_ExcelFilesFilter));

        /// <summary>«Error de lectura»</summary>
        public static string ImportWizard_ReadErrorCaption => Get(nameof(ImportWizard_ReadErrorCaption));

        /// <summary>«Error al leer el archivo.»</summary>
        public static string ImportWizard_ReadErrorMessage => Get(nameof(ImportWizard_ReadErrorMessage));

        /// <summary>«No hay datos cargados para importar.»</summary>
        public static string ImportWizard_NoDataLoadedWarning => Get(nameof(ImportWizard_NoDataLoadedWarning));

        /// <summary>«El archivo no contiene filas para importar.»</summary>
        public static string ImportWizard_NoRowsMessage => Get(nameof(ImportWizard_NoRowsMessage));

        /// <summary>«Importación completada y validada correctamente.»</summary>
        public static string ImportWizard_ImportSucceededMessage => Get(nameof(ImportWizard_ImportSucceededMessage));

        /// <summary>«Se encontraron {0} errores de validación.»</summary>
        public static string ImportWizard_ValidationErrorsFormat => Get(nameof(ImportWizard_ValidationErrorsFormat));

        /// <summary>«Los datos contienen 1 error; corrija las celdas o el mapeo.»</summary>
        public static string ImportWizard_SingleDataErrorStatus => Get(nameof(ImportWizard_SingleDataErrorStatus));

        /// <summary>«Los datos contienen {0} errores; corrija las celdas o el mapeo.»</summary>
        public static string ImportWizard_DataErrorsStatusFormat => Get(nameof(ImportWizard_DataErrorsStatusFormat));

        /// <summary>«Error Crítico»</summary>
        public static string ImportWizard_CriticalErrorCaption => Get(nameof(ImportWizard_CriticalErrorCaption));

        /// <summary>«Error crítico en el proceso de importación»</summary>
        public static string ImportWizard_CriticalErrorHeading => Get(nameof(ImportWizard_CriticalErrorHeading));

        /// <summary>«Error crítico en la importación, favor de verificar.»</summary>
        public static string ImportWizard_CriticalErrorStatus => Get(nameof(ImportWizard_CriticalErrorStatus));

        /// <summary>«Error crítico en la importación. Haga clic para ver el detalle.»</summary>
        public static string ImportWizard_BackgroundFailureStatus => Get(nameof(ImportWizard_BackgroundFailureStatus));

        /// <summary>«Seleccione un archivo primero.»</summary>
        public static string ImportWizard_SelectFileWarning => Get(nameof(ImportWizard_SelectFileWarning));

        /// <summary>«No hay configuración de importación disponible.»</summary>
        public static string ImportWizard_NoConfigurationWarning => Get(nameof(ImportWizard_NoConfigurationWarning));

        /// <summary>«La configuración de análisis cambió: recargue los datos.»</summary>
        public static string ImportWizard_OptionsChangedStatus => Get(nameof(ImportWizard_OptionsChangedStatus));

        /// <summary>«Mensaje»</summary>
        public static string MessageDialog_DefaultTitle => Get(nameof(MessageDialog_DefaultTitle));

        /// <summary>«Detalles técnicos»</summary>
        public static string MessageDialog_DetailsHeader => Get(nameof(MessageDialog_DetailsHeader));

        /// <summary>«Guardar exportación de datos.»</summary>
        public static string Export_DialogTitle => Get(nameof(Export_DialogTitle));

        /// <summary>«Exportación»</summary>
        public static string Export_Caption => Get(nameof(Export_Caption));

        /// <summary>«No hay datos para exportar.»</summary>
        public static string Export_NoDataMessage => Get(nameof(Export_NoDataMessage));

        /// <summary>«¿Desea abrir el archivo después de exportar?»</summary>
        public static string Export_OpenFileQuestion => Get(nameof(Export_OpenFileQuestion));

        /// <summary>«La extensión '{0}' no está soportada.»</summary>
        public static string Export_UnsupportedExtensionFormat => Get(nameof(Export_UnsupportedExtensionFormat));

        /// <summary>«Formato no válido»</summary>
        public static string Export_InvalidFormatCaption => Get(nameof(Export_InvalidFormatCaption));

        /// <summary>«Exportación completada»</summary>
        public static string Export_CompletedCaption => Get(nameof(Export_CompletedCaption));

        /// <summary>«Archivo exportado exitosamente y abierto en la aplicación predeterminada.»</summary>
        public static string Export_SucceededOpenedMessage => Get(nameof(Export_SucceededOpenedMessage));

        /// <summary>«Archivo exportado exitosamente a: {0}»</summary>
        public static string Export_SucceededFormat => Get(nameof(Export_SucceededFormat));

        /// <summary>«Formato de archivo no soportado: {0}»</summary>
        public static string Export_UnsupportedFormatFormat => Get(nameof(Export_UnsupportedFormatFormat));

        /// <summary>«Error de formato»</summary>
        public static string Export_FormatErrorCaption => Get(nameof(Export_FormatErrorCaption));

        /// <summary>«No tiene permisos para escribir en la ubicación seleccionada.»</summary>
        public static string Export_PermissionDeniedMessage => Get(nameof(Export_PermissionDeniedMessage));

        /// <summary>«Error de permisos»</summary>
        public static string Export_PermissionErrorCaption => Get(nameof(Export_PermissionErrorCaption));

        /// <summary>«Error de E/S: {0}  Verifique que el archivo no esté en uso por otra aplicación.»</summary>
        public static string Export_IoErrorFormat => Get(nameof(Export_IoErrorFormat));

        /// <summary>«Error de acceso al archivo»</summary>
        public static string Export_FileAccessErrorCaption => Get(nameof(Export_FileAccessErrorCaption));

        /// <summary>«Error al exportar el archivo: {0}»</summary>
        public static string Export_FailedFormat => Get(nameof(Export_FailedFormat));

        /// <summary>«Error de exportación»</summary>
        public static string Export_ErrorCaption => Get(nameof(Export_ErrorCaption));

        private static string Get(string name) => ResourceManager.GetString(name, Culture)!;
    }
}
