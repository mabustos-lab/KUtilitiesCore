using System.Collections;
using System.Data;
using System.Data.Common;
using System.Linq.Expressions;
using System.Reflection;

namespace KUtilitiesCore.Dal
{
    /// <summary>
    /// Implementación de colección de parámetros de base de datos.
    /// </summary>
    /// <remarks>
    /// Aplica a todas las sobrecargas de <c>Add</c> las reglas descritas en
    /// <see cref="IDaoParameterCollection"/> para el tamaño de las cadenas y los valores nulos.
    /// </remarks>
    public sealed class DaoParameterCollection : IDaoParameterCollection
    {
        #region Fields

        // Mayor longitud declarable de un nvarchar no max; con más caracteres se usa MaxSize.
        private const int DefaultStringSize = 4000;

        private const int MaxSize = -1;

        private static readonly Dictionary<Type, DbType> _typeMappings = new()
        {
           { typeof(byte), DbType.Byte },
           { typeof(sbyte), DbType.SByte },
           { typeof(short), DbType.Int16 },
           { typeof(ushort), DbType.UInt16 },
           { typeof(int), DbType.Int32 },
           { typeof(uint), DbType.UInt32 },
           { typeof(long), DbType.Int64 },
           { typeof(ulong), DbType.UInt64 },
           { typeof(float), DbType.Single },
           { typeof(double), DbType.Double },
           { typeof(decimal), DbType.Decimal },
           { typeof(bool), DbType.Boolean },
           { typeof(string), DbType.String },
           { typeof(char), DbType.StringFixedLength },
           { typeof(Guid), DbType.Guid },
           { typeof(DateTime), DbType.DateTime },
           { typeof(DateTimeOffset), DbType.DateTimeOffset },
           { typeof(byte[]), DbType.Binary },
           { typeof(byte?), DbType.Byte },
           { typeof(sbyte?), DbType.SByte },
           { typeof(short?), DbType.Int16 },
           { typeof(ushort?), DbType.UInt16 },
           { typeof(int?), DbType.Int32 },
           { typeof(uint?), DbType.UInt32 },
           { typeof(long?), DbType.Int64 },
           { typeof(ulong?), DbType.UInt64 },
           { typeof(float?), DbType.Single },
           { typeof(double?), DbType.Double },
           { typeof(decimal?), DbType.Decimal },
           { typeof(bool?), DbType.Boolean },
           { typeof(char?), DbType.StringFixedLength },
           { typeof(Guid?), DbType.Guid },
           { typeof(DateTime?), DbType.DateTime },
           { typeof(DateTimeOffset?), DbType.DateTimeOffset }
        };

        private readonly Func<DbParameter> _parameterFactory;
        private readonly Dictionary<string, DbParameter> _parameters;

        #endregion Fields

        #region Constructors

        /// <summary>
        /// Inicializa la colección con la fábrica de parámetros subyacente del proveedor de datos.
        /// </summary>
        /// <param name="parameterFactory">
        /// Fábrica que crea las instancias de <see cref="DbParameter"/> nativas del proveedor;
        /// delegar en el proveedor evita acoplar esta colección a un driver concreto.
        /// </param>
        /// <exception cref="ArgumentNullException">Se lanza si <paramref name="parameterFactory"/> es nulo.</exception>
        public DaoParameterCollection(Func<DbParameter> parameterFactory)
        {
            _parameterFactory = parameterFactory ?? throw new ArgumentNullException(nameof(parameterFactory));
            _parameters = [];
        }

        #endregion Constructors

        #region Properties

        /// <summary>
        /// Obtiene el número de parámetros registrados en la colección.
        /// </summary>
        public int Count => _parameters.Count;

        #endregion Properties

        #region Indexers

        /// <summary>
        /// Obtiene el parámetro registrado bajo el nombre indicado.
        /// </summary>
        /// <param name="parameterName">Nombre del parámetro a recuperar.</param>
        public DbParameter this[string parameterName] => _parameters[parameterName];

        #endregion Indexers

        #region Methods

        /// <summary>
        /// Agrega un parámetro cuyo nombre y valor se extraen de una propiedad del objeto fuente,
        /// evitando cadenas mágicas y permitiendo validación en tiempo de compilación.
        /// </summary>
        /// <typeparam name="TSource">Tipo del objeto fuente.</typeparam>
        /// <typeparam name="TValue">Tipo del valor de la propiedad.</typeparam>
        /// <param name="sourceObj">Objeto del cual se leerá la propiedad.</param>
        /// <param name="propertyExpression">Expresión que identifica la propiedad de origen.</param>
        /// <param name="direction">Dirección del parámetro en el comando SQL.</param>
        /// <exception cref="ArgumentException">
        /// Se lanza si la expresión no se refiere a una propiedad válida.
        /// </exception>
        public void Add<TSource, TValue>(TSource sourceObj,
            Expression<Func<TSource, TValue>> propertyExpression,
            ParameterDirection direction = ParameterDirection.Input)
        {
            ValidatePropertyExpression(propertyExpression);

            CreateAndAdd(
                typeof(TValue),
                p =>
                {
                    p.ParameterName = GetPropertyName(propertyExpression);
                    p.Value = GetValue(sourceObj, propertyExpression);
                    p.Direction = direction;
                });
        }

        /// <summary>
        /// Agrega un parámetro tipado con tamaño, escala y precisión explícitos, útil para
        /// columnas numéricas o de longitud fija donde el proveedor no puede inferirlos.
        /// </summary>
        /// <typeparam name="TType">Tipo CLR del valor del parámetro.</typeparam>
        /// <param name="parameterName">Nombre del parámetro.</param>
        /// <param name="value">Valor inicial del parámetro.</param>
        /// <param name="size">Tamaño máximo del parámetro.</param>
        /// <param name="scale">Escala decimal del parámetro.</param>
        /// <param name="precision">Precisión decimal del parámetro.</param>
        /// <param name="direction">Dirección del parámetro en el comando SQL.</param>
        /// <exception cref="NotSupportedException">
        /// Se lanza si el tipo <typeparamref name="TType"/> no tiene un mapeo a <see cref="DbType"/>,
        /// o si el valor es <see cref="DBNull.Value"/> (usa <see langword="null"/>).
        /// </exception>
        public void Add<TType>(string parameterName, TType value,
            int size, byte scale, byte precision,
            ParameterDirection direction = ParameterDirection.Input)
        {
            AddValue(
                value,
                p =>
                {
                    p.ParameterName = parameterName;
                    p.Value = value;
                    p.Direction = direction;
                    p.Size = size;
                    p.Precision = precision;
                    p.Scale = scale;
                },
                size);
        }

        /// <summary>
        /// Agrega un parámetro tipado con valor inicial, infiriendo el <see cref="DbType"/>
        /// a partir del tipo CLR especificado.
        /// </summary>
        /// <typeparam name="TType">Tipo CLR del valor del parámetro.</typeparam>
        /// <param name="parameterName">Nombre del parámetro.</param>
        /// <param name="value">Valor inicial del parámetro.</param>
        /// <param name="direction">Dirección del parámetro en el comando SQL.</param>
        /// <exception cref="NotSupportedException">
        /// Se lanza si el tipo <typeparamref name="TType"/> no tiene un mapeo a <see cref="DbType"/>,
        /// o si el valor es <see cref="DBNull.Value"/> (usa <see langword="null"/>).
        /// </exception>
        public void Add<TType>(string parameterName, TType value,
            ParameterDirection direction = ParameterDirection.Input)
        {
            // Cuando el valor llega tipado como object (ej. el valor de
            // sp_set_session_context), inferir el DbType del tipo en tiempo de ejecución.
            AddValue(
                value,
                p =>
                {
                    p.ParameterName = parameterName;
                    p.Value = value;
                    p.Direction = direction;
                });
        }

        /// <summary>
        /// Agrega un parámetro sin genéricos, especificando el <see cref="DbType"/> y los
        /// metadatos de tamaño/escala/precisión manualmente.
        /// </summary>
        /// <param name="parameterName">Nombre del parámetro.</param>
        /// <param name="value">Valor inicial del parámetro.</param>
        /// <param name="dbType">Tipo de datos nativo del parámetro.</param>
        /// <param name="size">Tamaño máximo del parámetro.</param>
        /// <param name="scale">Escala decimal del parámetro.</param>
        /// <param name="precision">Precisión decimal del parámetro.</param>
        /// <param name="direction">Dirección del parámetro en el comando SQL.</param>
        public void Add(string parameterName, object? value,
            DbType dbType, int size, byte scale, byte precision,
            ParameterDirection direction = ParameterDirection.Input)
        {
            AddCore(
                _parameterFactory(),
                p =>
                {
                    p.ParameterName = parameterName;
                    p.Value = value;
                    p.Direction = direction;
                    p.Size = size;
                    p.Precision = precision;
                    p.Scale = scale;
                    p.DbType = dbType;
                },
                size);
        }

        /// <summary>
        /// Agrega un parámetro de salida o de entrada/salida sin valor inicial,
        /// tipado genéricamente para recuperar luego su valor con <see cref="GetParamValue{TValue}(string)"/>.
        /// </summary>
        /// <typeparam name="TType">Tipo CLR esperado del valor de retorno del parámetro.</typeparam>
        /// <param name="parameterName">Nombre del parámetro.</param>
        /// <param name="direction">Dirección del parámetro en el comando SQL.</param>
        /// <exception cref="NotSupportedException">
        /// Se lanza si el tipo <typeparamref name="TType"/> no tiene un mapeo a <see cref="DbType"/>.
        /// </exception>
        public void Add<TType>(string parameterName,
            ParameterDirection direction = ParameterDirection.Input)
        {
            CreateAndAdd(
                typeof(TType),
                p =>
                {
                    p.ParameterName = parameterName;
                    p.Direction = direction;
                });
        }

        /// <summary>
        /// Agrega un parámetro de salida o de entrada/salida sin valor inicial,
        /// especificando el <see cref="DbType"/> nativo.
        /// </summary>
        /// <param name="parameterName">Nombre del parámetro.</param>
        /// <param name="dbType">Tipo de datos nativo del parámetro.</param>
        /// <param name="direction">Dirección del parámetro en el comando SQL.</param>
        public void Add(string parameterName, DbType dbType,
            ParameterDirection direction = ParameterDirection.Input)
        {
            AddCore(
                _parameterFactory(),
                p =>
                {
                    p.ParameterName = parameterName;
                    p.Direction = direction;
                    p.DbType = dbType;
                });
        }

        /// <summary>Elimina todos los parámetros de la colección.</summary>
        public void Clear() => _parameters.Clear();

        /// <summary>Determina si existe un parámetro con el nombre indicado.</summary>
        /// <param name="parameterName">Nombre del parámetro a buscar.</param>
        public bool Contains(string parameterName) => _parameters.ContainsKey(parameterName);

        /// <summary>
        /// Devuelve un enumerador sobre los parámetros registrados.
        /// </summary>
        public IEnumerator<DbParameter> GetEnumerator()
        {
            return _parameters.Values.GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        /// <summary>
        /// Obtiene el valor de un parámetro de salida convertido al tipo solicitado.
        /// Si el parámetro no existe o su valor es <see langword="null"/> o <see cref="DBNull"/>,
        /// se devuelve el valor por defecto del tipo (incluida una referencia nula
        /// para tipos de referencia), por lo que el llamador debe validar el resultado
        /// según su contexto.
        /// </summary>
        /// <typeparam name="TValue">Tipo al que se convierte el valor del parámetro.</typeparam>
        /// <param name="parameterName">Nombre del parámetro cuyo valor se obtiene.</param>
        /// <exception cref="ArgumentNullException">Se lanza si <paramref name="parameterName"/> es nulo o vacío.</exception>
        /// <exception cref="InvalidCastException">Se lanza si el valor es de un tipo incompatible.</exception>
        public TValue? GetParamValue<TValue>(string parameterName)
        {
            if (string.IsNullOrEmpty(parameterName))
                throw new ArgumentNullException(nameof(parameterName));
            if (Contains(parameterName))
            {
                object? value = _parameters[parameterName].Value;
                return value is null or DBNull ? default : (TValue)value;
            }
            return default;
        }

        /// <summary>Elimina de la colección el parámetro con el nombre indicado.</summary>
        /// <param name="parameterName">Nombre del parámetro a eliminar.</param>
        public bool Remove(string parameterName) => _parameters.Remove(parameterName);

        /// <summary>Elimina de la colección el parámetro indicado.</summary>
        /// <param name="param">Parámetro a eliminar; se identifica por su nombre.</param>
        public bool Remove(DbParameter param) => Remove(param.ParameterName);

        private static string GetPropertyName<T, TValue>(Expression<Func<T, TValue>> expression)
        {
            if (expression.Body is MemberExpression member)
                return member.Member.Name;

            throw new ArgumentException("La expresión debe referirse a una propiedad.");
        }

        private static void ValidatePropertyExpression<TSource, TValue>(Expression<Func<TSource, TValue>> expression)
        {
            if (expression.Body is not MemberExpression member)
                throw new ArgumentException("La expresión debe referirse a una propiedad.");

            if (member.Member is not PropertyInfo prop)
                throw new ArgumentException("La expresión debe referirse a una propiedad.");
        }

        private void AddCore(DbParameter parameter, Action<DbParameter> configure, int requestedSize = 0)
        {
            configure(parameter);

            // El tamaño se calcula antes de convertir null: DBNull y null cuentan como longitud 0.
            ApplyDefaultStringSize(parameter, requestedSize);
            NormalizeNullValue(parameter);

            _parameters[parameter.ParameterName] = parameter;
        }

        // Se decide por el tamaño pedido y no por parameter.Size: sin tamaño fijado, el proveedor
        // devuelve ahí la longitud del valor.
        private static void ApplyDefaultStringSize(DbParameter parameter, int requestedSize)
        {
            if (parameter.DbType != DbType.String || requestedSize != 0)
                return;

            // Una salida necesita el máximo: el cliente no conoce la longitud que devolverá el servidor.
            if (parameter.Direction is ParameterDirection.Output or ParameterDirection.InputOutput)
            {
                parameter.Size = MaxSize;
                return;
            }

            if (parameter.Direction != ParameterDirection.Input)
                return;

            int length = parameter.Value switch
            {
                string text => text.Length,
                char[] characters => characters.Length,
                _ => 0
            };
            parameter.Size = length <= DefaultStringSize ? DefaultStringSize : MaxSize;
        }

        private static void NormalizeNullValue(DbParameter parameter)
        {
            if (parameter.Value is null
                && parameter.Direction is ParameterDirection.Input or ParameterDirection.InputOutput)
            {
                parameter.Value = DBNull.Value;
            }
        }

        private void AddValue<TType>(TType value, Action<DbParameter> configure, int requestedSize = 0)
        {
            // Un object nulo no tiene tipo que inferir: se conserva el DbType del proveedor.
            if (typeof(TType) == typeof(object) && value is null)
            {
                AddCore(_parameterFactory(), configure, requestedSize);
                return;
            }

            CreateAndAdd(ResolveClrType(value), configure, requestedSize);
        }

        private void CreateAndAdd(Type type, Action<DbParameter> configure, int requestedSize = 0)
        {
            if (!_typeMappings.TryGetValue(type, out var dbType))
                throw new NotSupportedException($"Tipo '{type.Name}' no soportado.");

            var parameter = _parameterFactory();
            parameter.DbType = dbType;
            AddCore(parameter, configure, requestedSize);
        }

        /// <summary>
        /// Resuelve el tipo CLR a usar para la inferencia del <see cref="DbType"/>: si el valor
        /// está tipado estáticamente como <see cref="object"/> (pero no es null), usa su tipo
        /// en tiempo de ejecución para que la inferencia no falle con 'Object'.
        /// </summary>
        private static Type ResolveClrType<TType>(TType value)
            => typeof(TType) == typeof(object) && value is not null
                ? value.GetType()
                : typeof(TType);

        /// <summary>
        /// Obtiene el valor de una propiedad específica de un objeto fuente utilizando una
        /// expresión lambda.
        /// </summary>
        /// <typeparam name="T">El tipo del objeto fuente.</typeparam>
        /// <typeparam name="TValue">El tipo del valor de la propiedad a obtener.</typeparam>
        /// <param name="source">El objeto fuente del cual se obtendrá el valor de la propiedad.</param>
        /// <param name="expression">
        /// Una expresión lambda que especifica la propiedad cuyo valor se desea obtener.
        /// </param>
        /// <returns>El valor de la propiedad especificada; puede ser null si la propiedad vale null.</returns>
        /// <exception cref="ArgumentException">
        /// Se lanza si la expresión no se refiere a una propiedad válida.
        /// </exception>
        private TValue? GetValue<T, TValue>(T source, Expression<Func<T, TValue>> expression)
        {
            if (expression.Body is MemberExpression { Member: PropertyInfo property })
                return (TValue?)property.GetValue(source);

            throw new ArgumentException("La expresión debe referirse a una propiedad.");
        }

        #endregion Methods
    }
}