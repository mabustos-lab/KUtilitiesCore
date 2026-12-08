using Microsoft.Data.SqlClient;
using System.Reflection;

namespace KUtilitiesCore.Dal.Tests
{
    /// <summary>
    /// Crea una <see cref="SqlException"/> sin servidor. SqlClient no expone constructores públicos,
    /// así que se usa reflexión sobre sus miembros internos: si una versión del paquete los cambia,
    /// falla con el nombre del miembro que falta.
    /// </summary>
    internal static class SqlExceptionFactory
    {
        private const BindingFlags Internal = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic;

        /// <summary>
        /// Excepción con un único error de número 0 y severidad 11, como la que SqlClient lanza al
        /// cancelar un comando: no representa un error del servidor.
        /// </summary>
        public static SqlException CreateCancellation()
        {
            var errorConstructor = typeof(SqlError).GetConstructor(Internal,
                [typeof(int), typeof(byte), typeof(byte), typeof(string), typeof(string), typeof(string), typeof(int), typeof(Exception)])
                ?? throw Missing("constructor de SqlError");
            object error = errorConstructor.Invoke(
                [0, (byte)0, (byte)11, "fake", "Operation cancelled by user.", string.Empty, 0, null]);

            var collectionConstructor = typeof(SqlErrorCollection).GetConstructor(Internal, Type.EmptyTypes)
                ?? throw Missing("constructor de SqlErrorCollection");
            object errors = collectionConstructor.Invoke(null);

            var add = typeof(SqlErrorCollection).GetMethod("Add", Internal, [typeof(SqlError)])
                ?? throw Missing("SqlErrorCollection.Add");
            add.Invoke(errors, [error]);

            var createException = typeof(SqlException).GetMethod(
                "CreateException", Internal, [typeof(SqlErrorCollection), typeof(string)])
                ?? throw Missing("SqlException.CreateException");
            return (SqlException)createException.Invoke(null, [errors, "16.0"])!;
        }

        private static InvalidOperationException Missing(string member)
            => new($"Microsoft.Data.SqlClient ya no tiene el miembro esperado: {member}.");
    }
}
