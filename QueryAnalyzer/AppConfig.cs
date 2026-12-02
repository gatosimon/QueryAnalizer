using System;
using System.Collections.Generic;
using System.Xml.Serialization;

namespace QueryAnalyzer
{
    /// <summary>
    /// Configuración general de la aplicación (persistida en config.xml).
    /// </summary>
    [Serializable]
    public class AppConfig
    {
        /// <summary>Tema oscuro activo (true) o claro (false).</summary>
        public bool TemaOscuro { get; set; } = false;

        /// <summary>Intellisense de tablas/columnas/keywords habilitado.</summary>
        public bool IntellisenseActivo { get; set; } = true;

        /// <summary>Al cambiar de conexión, carga la última consulta del historial de esa conexión.</summary>
        public bool CargarUltimaConsulta { get; set; } = true;

        /// <summary>
        /// Cuando está activo, "SELECT TOP 10" y "SELECT (todas las cols)" insertan
        /// el script, lo seleccionan automáticamente y lo ejecutan de inmediato,
        /// ignorando el resto del contenido del editor.
        /// </summary>
        public bool EjecutarSelectDirecto { get; set; } = false;

        /// <summary>Casilla "sin auditoría" de "SELECT TOP 10" en el menú contextual.</summary>
        public bool SelectTopSinAuditoria { get; set; } = false;

        /// <summary>Casilla "sin auditoría" de "SELECT TOP 10 (todas las cols)" en el menú contextual.</summary>
        public bool SelectTopColsSinAuditoria { get; set; } = false;

        /// <summary>Casilla "sin auditoría" de "SELECT (todas las cols)" en el menú contextual.</summary>
        public bool SelectTodasSinAuditoria { get; set; } = false;

        /// <summary>
        /// Máximo de filas que se cargan en el grid de resultados por consulta.
        /// 0 = sin límite (puede causar OOM en tablas muy grandes).
        /// Default: 100 000.
        /// </summary>
        public int MaxFilasResultado { get; set; } = 100000;

        /// <summary>
        /// Tiempo máximo, en segundos, que puede tardar una consulta (ejecución y escalar).
        /// 0 = sin límite (se corta con el botón Cancelar). En PostgreSQL también ajusta
        /// el statement_timeout de la sesión. Default: 0.
        /// </summary>
        public int TimeoutConsultaSegundos { get; set; } = 0;

        /// <summary>
        /// Transferencia de datos y backups: tamaño máximo, en MB, de un valor binario/LOB
        /// por fila. Una fila que lo supere no se lee completa y se registra como incidencia
        /// (la transferencia se aborta salvo que se active "Omitir filas con binarios grandes").
        /// Default: 128.
        /// </summary>
        public int UmbralLobMB { get; set; } = 128;

        /// <summary>
        /// Cuando está activo, las celdas del grid de resultados son editables
        /// y se pueden guardar en la base de datos con el botón "Guardar cambios".
        /// </summary>
        public bool ResultadosEditables { get; set; } = true;

        /// <summary>
        /// Muestra una columna "Nº" con la numeración de filas al inicio del grid
        /// de resultados. Es una columna puramente visual: no forma parte del
        /// DataTable, así que no se copia, no se exporta ni afecta al guardado.
        /// </summary>
        public bool MostrarNumeroFila { get; set; } = true;

        /// <summary>
        /// Formato con el que Ctrl+C y "Copiar selección" copian un rango de celdas
        /// del grid de resultados: "Json" (por defecto) o "Tsv" (texto tabulado, se
        /// pega directo en Excel).
        /// </summary>
        public string FormatoCopiaSeleccion { get; set; } = "Json";

        /// <summary>
        /// Cómo se acomodan los resultados de una ejecución con varias sentencias:
        /// "Pestanas" (uno a la vez, elegido con etiquetas; por defecto), "Horizontal" (uno al lado
        /// del otro) o "Vertical" (uno debajo del otro, como SSMS).
        /// </summary>
        public string DisposicionResultados { get; set; } = "Pestanas";

        /// <summary>
        /// Muestra los resultados como texto de ancho fijo (Results to Text de SSMS) en lugar de grillas.
        /// Se alterna también desde la barra de Resultados.
        /// </summary>
        public bool ResultadosEnTexto { get; set; } = false;
    }

    /// <summary>
    /// Agrupa un conjunto nombrado de tablas/vistas para filtrar el explorador de esquema.
    /// Los conjuntos se guardan por nombre de conexión en config.xml.
    /// </summary>
    [Serializable]
    public class ConjuntoTablas
    {
        /// <summary>Nombre del conjunto (ej. "Facturación", "RRHH core").</summary>
        [XmlAttribute("Nombre")]
        public string Nombre { get; set; } = string.Empty;

        /// <summary>Lista de identificadores "schema.tabla" o "tabla" de las entidades del conjunto.</summary>
        [XmlElement("Tabla")]
        public List<string> Tablas { get; set; } = new List<string>();
    }

    /// <summary>
    /// Conjuntos de tablas de una conexión específica.
    /// </summary>
    [Serializable]
    public class ConjuntosConexion
    {
        /// <summary>Nombre de la conexión a la que pertenecen estos conjuntos.</summary>
        [XmlAttribute("Conexion")]
        public string NombreConexion { get; set; } = string.Empty;

        [XmlElement("Conjunto")]
        public List<ConjuntoTablas> Conjuntos { get; set; } = new List<ConjuntoTablas>();
    }

    /// <summary>
    /// Documento raíz del config.xml.
    /// Contiene la configuración de la app, la lista de conexiones y los conjuntos de tablas.
    /// </summary>
    [Serializable]
    [XmlRoot("QueryAnalyzerConfig")]
    public class QueryAnalyzerConfig
    {
        public AppConfig Configuracion { get; set; } = new AppConfig();

        [XmlArray("Conexiones")]
        [XmlArrayItem("Conexion")]
        public List<Conexion> Conexiones { get; set; } = new List<Conexion>();

        /// <summary>Conjuntos de tablas guardados por conexión.</summary>
        [XmlArray("ConjuntosTablas")]
        [XmlArrayItem("ConjuntosConexion")]
        public List<ConjuntosConexion> ConjuntosTablas { get; set; } = new List<ConjuntosConexion>();
    }
}
