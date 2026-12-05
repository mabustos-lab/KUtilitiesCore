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
    /// <summary>Inicializa los argumentos con la excepción que abortó la validación posterior a una carga.</summary>
    /// <param name="exception">Excepción original.</param>
    public ValidationFailedEventArgs(Exception exception)
        : this(exception, isBackground: false)
    {
    }

    /// <summary>Inicializa los argumentos indicando si la validación era diferida.</summary>
    /// <param name="exception">Excepción original.</param>
    /// <param name="isBackground"><see langword="true"/> si falló una revalidación diferida.</param>
    public ValidationFailedEventArgs(Exception exception, bool isBackground)
    {
        Exception = exception;
        IsBackground = isBackground;
    }

    /// <summary>Excepción original que abortó la validación.</summary>
    public Exception Exception { get; }

    /// <summary>Indica que falló una revalidación diferida, no una carga.</summary>
    public bool IsBackground { get; }
}
