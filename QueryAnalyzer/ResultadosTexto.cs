using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Text;

namespace QueryAnalyzer
{
    /// <summary>
    /// Arma la vista "Resultados en texto" (como Results to Text de SSMS): cada resultado como una
    /// tabla de ancho fijo, con encabezados, una línea de guiones y la cantidad de filas al pie.
    /// </summary>
    public static class ResultadosTexto
    {
        /// <summary>Marca en DataTable.ExtendedProperties: el resultado es de un comando (UPDATE, DDL…), no de un SELECT.</summary>
        public const string MarcaNoQuery = "QA.NoQuery";

        /// <summary>Marca en DataTable.ExtendedProperties: el resultado se cortó por el límite de filas de Preferencias.</summary>
        public const string MarcaTruncado = "QA.Truncado";

        /// <summary>Caracteres máximos por columna (el mismo valor por defecto de SSMS).</summary>
        public const int MaxCaracteresColumna = 256;

        /// <summary>Filas máximas por resultado en texto; la grilla sigue mostrando todas.</summary>
        public const int MaxFilasPorResultado = 20000;

        public static string Generar(IList<DataTable> tablas)
        {
            var sb = new StringBuilder();
            for (int t = 0; t < tablas.Count; t++)
            {
                var dt = tablas[t];
                if (dt == null) continue;
                if (sb.Length > 0) sb.AppendLine();

                if (dt.ExtendedProperties.ContainsKey(MarcaNoQuery))
                {
                    // Comando: una sola celda con el mensaje (filas afectadas, tabla…)
                    foreach (DataRow r in dt.Rows)
                        sb.AppendLine(Convert.ToString(r[0], CultureInfo.CurrentCulture));
                    continue;
                }

                AgregarTabla(sb, dt);
            }
            return sb.ToString();
        }

        private static void AgregarTabla(StringBuilder sb, DataTable dt)
        {
            int cols = dt.Columns.Count;
            if (cols == 0)
            {
                sb.AppendLine("(sin columnas)");
                return;
            }

            int total = dt.Rows.Count;
            int filas = Math.Min(total, MaxFilasPorResultado);
            var anchos = new int[cols];
            var aDerecha = new bool[cols];

            for (int c = 0; c < cols; c++)
            {
                anchos[c] = Math.Min(MaxCaracteresColumna, dt.Columns[c].ColumnName.Length);
                aDerecha[c] = EsNumerica(dt.Columns[c].DataType);
            }

            var celdas = new string[filas][];
            for (int f = 0; f < filas; f++)
            {
                var row = dt.Rows[f];
                var valores = new string[cols];
                for (int c = 0; c < cols; c++)
                {
                    string v = Formatear(row.RowState == DataRowState.Deleted ? DBNull.Value : row[c]);
                    valores[c] = v;
                    if (v.Length > anchos[c]) anchos[c] = v.Length;
                }
                celdas[f] = valores;
            }

            for (int c = 0; c < cols; c++) if (anchos[c] < 1) anchos[c] = 1;

            // Encabezados
            for (int c = 0; c < cols; c++)
            {
                if (c > 0) sb.Append(' ');
                string nombre = Cortar(dt.Columns[c].ColumnName);
                sb.Append(c == cols - 1 ? nombre : nombre.PadRight(anchos[c]));
            }
            sb.AppendLine();

            // Guiones
            for (int c = 0; c < cols; c++)
            {
                if (c > 0) sb.Append(' ');
                sb.Append('-', anchos[c]);
            }
            sb.AppendLine();

            // Filas
            for (int f = 0; f < filas; f++)
            {
                var valores = celdas[f];
                int largoLinea = sb.Length;
                for (int c = 0; c < cols; c++)
                {
                    if (c > 0) sb.Append(' ');
                    sb.Append(aDerecha[c] ? valores[c].PadLeft(anchos[c]) : valores[c].PadRight(anchos[c]));
                }
                // Sin espacios colgando al final de la línea
                int fin = sb.Length;
                while (fin > largoLinea && sb[fin - 1] == ' ') fin--;
                sb.Length = fin;
                sb.AppendLine();
            }

            sb.AppendLine();
            if (filas < total)
                sb.AppendLine($"(se muestran {filas} de {total} filas; la vista en grilla muestra todas)");
            else
                sb.AppendLine(total == 1 ? "(1 fila)" : $"({total} filas)");

            if (dt.ExtendedProperties.ContainsKey(MarcaTruncado))
                sb.AppendLine("(resultado truncado por el límite de filas de Preferencias)");
        }

        private static string Formatear(object valor)
        {
            if (valor == null || valor is DBNull) return "NULL";
            if (valor is DateTime d) return d.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.CurrentCulture);
            if (valor is bool b) return b ? "1" : "0";
            if (valor is byte[] bytes)
            {
                var hex = new StringBuilder("0x", Math.Min(bytes.Length, MaxCaracteresColumna) * 2 + 2);
                for (int i = 0; i < bytes.Length && hex.Length < MaxCaracteresColumna; i++)
                    hex.Append(bytes[i].ToString("X2"));
                return Cortar(hex.ToString());
            }

            string s = Convert.ToString(valor, CultureInfo.CurrentCulture) ?? "";
            // Un salto de línea o un tabulador dentro del valor desarmaría las columnas
            if (s.IndexOfAny(new[] { '\r', '\n', '\t' }) >= 0)
                s = s.Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
            return Cortar(s);
        }

        private static string Cortar(string s)
        {
            return s.Length > MaxCaracteresColumna ? s.Substring(0, MaxCaracteresColumna) : s;
        }

        private static bool EsNumerica(Type t)
        {
            return t == typeof(int) || t == typeof(long) || t == typeof(short) || t == typeof(byte) ||
                   t == typeof(decimal) || t == typeof(double) || t == typeof(float) ||
                   t == typeof(uint) || t == typeof(ulong) || t == typeof(ushort) || t == typeof(sbyte);
        }
    }
}
