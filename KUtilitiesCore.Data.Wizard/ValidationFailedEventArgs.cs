namespace KUtilitiesCore.Data.Wizard;

/// <summary>
/// Argumentos del evento <see cref="ImportWizardController.ValidationFailed"/>.
/// </summary>
/// <remarks>
/// Distingue un fallo inesperado de la validación de un fallo de lectura
/// (<see cref="LoadFailedEventArgs"/>) y de los errores de datos, que no son excepciones.
/// </remarks>
public sealed class ValidationFailedEventArgs : EventArgs
{
    /// <summary>Inicializa los argumentos con la excepción que abortó la validación.</summary>
    /// <param name="exception">Excepción original.</param>
    public ValidationFailedEventArgs(Exception exception)
    {
        Exception = exception;
    }

    /// <summary>Excepción original que abortó la validación.</summary>
    public Exception Exception { get; }
}
