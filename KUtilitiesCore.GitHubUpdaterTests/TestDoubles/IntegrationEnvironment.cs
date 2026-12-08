using DotNetEnv;

namespace KUtilitiesCore.GitHubUpdaterTests.TestDoubles
{
    /// <summary>
    /// Lee las variables <c>KUTILS_IT_*</c> de las pruebas de integración opcionales, del entorno o de un
    /// archivo <c>.env</c> local (ignorado por git).
    /// </summary>
    public static class IntegrationEnvironment
    {
        /// <summary>Devuelve el valor de la variable o <c>null</c> si falta o está vacía.</summary>
        public static string? Get(string name)
        {
            try
            {
                Env.TraversePath().Load();
            }
            catch (FileNotFoundException)
            {
                // Sin .env: solo cuentan las variables de entorno.
            }

            string? value = Environment.GetEnvironmentVariable(name);
            return string.IsNullOrWhiteSpace(value) ? null : value;
        }

        /// <summary>Devuelve la variable o marca la prueba como no concluyente si falta.</summary>
        public static string Require(string name)
        {
            string? value = Get(name);
            if (value == null)
                Assert.Inconclusive($"Prueba de integración omitida: falta la variable {name}.");
            return value!;
        }
    }
}
