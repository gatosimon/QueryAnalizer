using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace QueryAnalyzer
{
    // Disposición de los resultados (uno al lado del otro / uno debajo del otro), vista en texto
    // (Results to Text de SSMS) y apertura de scripts desde archivos .sql o de texto.
    public partial class MainWindow
    {
        // ── Disposición de los resultados ───────────────────────────────────────

        private ScrollViewer _scrollResultados;
        private PanelResultados _panelResultados;

        /// <summary>Bloque de resultado: el TabItem aloja su grilla y se ve junto a los demás.</summary>
        private TabItem CrearBloqueResultado(string titulo, DataGrid grilla)
        {
            var tab = new TabItem
            {
                Header = titulo,
                Content = grilla,
                // Estilo local (no ItemContainerStyle): así la plantilla, que es la que aloja la
                // grilla, no se reemplaza al sacar y volver a poner los resultados de una pestaña.
                Style = (Style)FindResource("ResultadoBloque")
            };
            // Clic o foco en cualquier parte del bloque lo vuelve el resultado activo
            // (Guardar cambios, Generar, SQL INSERT trabajan sobre el activo).
            tab.IsKeyboardFocusWithinChanged += (s, e) =>
            {
                if ((bool)e.NewValue && !tab.IsSelected)
                    tab.SetCurrentValue(System.Windows.Controls.Primitives.Selector.IsSelectedProperty, true);
            };
            return tab;
        }

        private void InicializarVistaResultados()
        {
            tcResults.ApplyTemplate();
            _scrollResultados = tcResults.Template?.FindName("PART_Scroll", tcResults) as ScrollViewer;
            _panelResultados = tcResults.Template?.FindName("PART_Panel", tcResults) as PanelResultados;
            if (_scrollResultados != null)
                _scrollResultados.PreviewMouseWheel += ScrollResultados_PreviewMouseWheel;

            AplicarDisposicionResultados();
            AplicarVistaResultados(_configApp.ResultadosEnTexto);
        }

        /// <summary>Modo "uno por pestaña": se ve solo el resultado elegido en la tira de etiquetas.</summary>
        private bool _modoPestanas;

        private void AplicarDisposicionResultados()
        {
            if (_panelResultados == null || _scrollResultados == null) return;
            string modo = _configApp.DisposicionResultados ?? "";
            bool vertical = string.Equals(modo, "Vertical", StringComparison.OrdinalIgnoreCase);
            bool horizontal = string.Equals(modo, "Horizontal", StringComparison.OrdinalIgnoreCase);
            _modoPestanas = !vertical && !horizontal;   // "Pestanas" o un valor desconocido: el modo por defecto

            // Reflejar el modo en el selector de la barra (sin disparar el guardado)
            var rbModo = vertical ? rbDispVertical : horizontal ? rbDispHorizontal : rbDispPestanas;
            if (rbModo.IsChecked != true) rbModo.IsChecked = true;

            // La plantilla de cada bloque mira este Tag para ocultar su título y su marco
            tcResults.Tag = _modoPestanas ? "Pestanas" : null;
            _panelResultados.Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal;
            _scrollResultados.Padding = _modoPestanas ? new Thickness(0) : new Thickness(7, 0, 7, 4);
            _scrollResultados.HorizontalScrollBarVisibility =
                (_modoPestanas || vertical) ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
            _scrollResultados.VerticalScrollBarVisibility = vertical ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
            _scrollResultados.ScrollToHome();
            SincronizarResultadosVisibles(true);
        }

        /// <summary>Elección desde la barra de Resultados: se aplica ya y queda como la de la próxima vez.</summary>
        private void DisposicionResultados_Checked(object sender, RoutedEventArgs e)
        {
            if (_panelResultados == null) return;   // durante InitializeComponent / antes de armar la vista
            string modo = (sender as RadioButton)?.Tag as string;
            if (string.IsNullOrEmpty(modo)) return;
            if (string.Equals(modo, _configApp.DisposicionResultados, StringComparison.OrdinalIgnoreCase)) return;

            _configApp.DisposicionResultados = modo;
            AplicarDisposicionResultados();

            try
            {
                var cfg = ConfigManager.ObtenerConfiguracion();
                cfg.DisposicionResultados = modo;
                ConfigManager.GuardarConfiguracion(cfg);
            }
            catch { }
        }

        /// <summary>
        /// Modo pestañas: deja visible solo el resultado activo y arma las etiquetas para elegirlo.
        /// Los demás modos: todos visibles (un resultado que vuelve de otra pestaña de consulta
        /// puede traer la visibilidad del modo pestañas).
        /// </summary>
        private void SincronizarResultadosVisibles(bool rearmarEtiquetas)
        {
            if (panelPestanasResultados == null) return;
            var tabs = tcResults.Items.OfType<TabItem>().ToList();
            var activo = tcResults.SelectedItem as TabItem ?? tabs.FirstOrDefault();

            foreach (var t in tabs)
            {
                var vis = (!_modoPestanas || ReferenceEquals(t, activo)) ? Visibility.Visible : Visibility.Collapsed;
                if (t.Visibility != vis) t.Visibility = vis;
            }

            bool conEtiquetas = _modoPestanas && !_vistaTexto && tabs.Count > 0;
            scrollPestanasResultados.Visibility = conEtiquetas ? Visibility.Visible : Visibility.Collapsed;
            if (!conEtiquetas)
            {
                if (panelPestanasResultados.Children.Count > 0) panelPestanasResultados.Children.Clear();
                return;
            }

            if (rearmarEtiquetas || panelPestanasResultados.Children.Count != tabs.Count)
            {
                panelPestanasResultados.Children.Clear();
                var estilo = (Style)FindResource("ChipResultado");
                foreach (var t in tabs)
                {
                    var tab = t;
                    var chip = new RadioButton { Style = estilo, Content = tab.Header, Tag = tab };
                    chip.Checked += (s, e) =>
                    {
                        if (!ReferenceEquals(tcResults.SelectedItem, tab)) tcResults.SelectedItem = tab;
                    };
                    panelPestanasResultados.Children.Add(chip);
                }
            }

            foreach (RadioButton chip in panelPestanasResultados.Children)
            {
                bool marcado = ReferenceEquals(chip.Tag, activo);
                if (chip.IsChecked != marcado) chip.IsChecked = marcado;
                if (marcado) chip.BringIntoView();
            }
        }

        /// <summary>
        /// Uno debajo del otro: la rueda desplaza la grilla bajo el mouse y, cuando esa grilla ya
        /// llegó a su borde (o no tiene barra), pasa a desplazar la lista de resultados.
        /// </summary>
        private void ScrollResultados_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            var externo = _scrollResultados;
            if (externo == null || externo.ScrollableHeight <= 0 ||
                _panelResultados == null || _panelResultados.Orientation != Orientation.Vertical)
                return;

            bool haciaAbajo = e.Delta < 0;
            for (DependencyObject o = e.OriginalSource as DependencyObject; o != null && !ReferenceEquals(o, externo); o = PadreDe(o))
            {
                var interno = o as ScrollViewer;
                if (interno == null || interno.ScrollableHeight <= 0) continue;
                bool enBorde = haciaAbajo
                    ? interno.VerticalOffset >= interno.ScrollableHeight - 0.5
                    : interno.VerticalOffset <= 0;
                if (!enBorde) return;   // que la grilla se desplace sola
                break;
            }

            externo.ScrollToVerticalOffset(externo.VerticalOffset - e.Delta * 0.4);
            e.Handled = true;
        }

        private static DependencyObject PadreDe(DependencyObject o)
        {
            if (o is Visual || o is System.Windows.Media.Media3D.Visual3D)
                return VisualTreeHelper.GetParent(o) ?? LogicalTreeHelper.GetParent(o);
            return LogicalTreeHelper.GetParent(o);
        }

        // ── Resultados en texto ─────────────────────────────────────────────────

        private bool _vistaTexto;
        private bool _textoPendiente;

        private void VistaResultados_Checked(object sender, RoutedEventArgs e)
        {
            if (rbVistaTexto == null || txtResultadosTexto == null) return;   // durante InitializeComponent
            bool texto = rbVistaTexto.IsChecked == true;
            if (texto == _vistaTexto) return;

            AplicarVistaResultados(texto);

            // Recordar la elección para el próximo inicio
            _configApp.ResultadosEnTexto = texto;
            try
            {
                var cfg = ConfigManager.ObtenerConfiguracion();
                cfg.ResultadosEnTexto = texto;
                ConfigManager.GuardarConfiguracion(cfg);
            }
            catch { }
        }

        private void AplicarVistaResultados(bool texto)
        {
            _vistaTexto = texto;
            if (rbVistaTexto.IsChecked != texto) rbVistaTexto.IsChecked = texto;
            if (rbVistaGrilla.IsChecked != !texto) rbVistaGrilla.IsChecked = !texto;

            tcResults.Visibility = texto ? Visibility.Collapsed : Visibility.Visible;
            bordeResultadosTexto.Visibility = texto ? Visibility.Visible : Visibility.Collapsed;
            bordeDisposicion.Visibility = texto ? Visibility.Collapsed : Visibility.Visible;   // la disposición solo cuenta en grillas
            SincronizarResultadosVisibles(true);

            if (texto) ActualizarTextoResultados();
            else txtResultadosTexto.Document.Text = string.Empty;   // no retener una copia en texto
        }

        /// <summary>
        /// Rearma el texto una sola vez aunque lleguen varios cambios seguidos
        /// (durante un lote, los resultados se agregan de a uno).
        /// </summary>
        private void ProgramarTextoResultados()
        {
            if (_textoPendiente) return;
            _textoPendiente = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                _textoPendiente = false;
                if (_vistaTexto) ActualizarTextoResultados();
            }));
        }

        private void ActualizarTextoResultados()
        {
            try
            {
                var tablas = new List<DataTable>();
                foreach (TabItem tab in tcResults.Items)
                {
                    var vista = (tab.Content as DataGrid)?.ItemsSource as DataView;
                    if (vista?.Table != null) tablas.Add(vista.Table);
                }

                Mouse.OverrideCursor = tablas.Sum(t => t.Rows.Count) > 5000 ? Cursors.Wait : null;
                txtResultadosTexto.Document.Text = ResultadosTexto.Generar(tablas);
                txtResultadosTexto.Document.UndoStack.ClearAll();
                txtResultadosTexto.ScrollToHome();
            }
            catch (Exception ex)
            {
                txtResultadosTexto.Document.Text = "No se pudieron mostrar los resultados como texto: " + ex.Message;
            }
            finally
            {
                Mouse.OverrideCursor = null;
            }
        }

        // ── Abrir scripts (.sql o de texto) ─────────────────────────────────────

        private void InicializarAbrirScripts()
        {
            // Arrastrar uno o varios archivos al editor los abre (el texto arrastrado se sigue
            // soltando como siempre: solo se interceptan archivos).
            DragEventHandler sobre = (s, e) =>
            {
                if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
                e.Effects = tcConsultas.IsEnabled ? DragDropEffects.Copy : DragDropEffects.None;
                e.Handled = true;
            };
            txtQuery.PreviewDragEnter += sobre;
            txtQuery.PreviewDragOver += sobre;
            txtQuery.PreviewDrop += (s, e) =>
            {
                if (!(e.Data.GetData(DataFormats.FileDrop) is string[] archivos) || archivos.Length == 0) return;
                e.Handled = true;
                if (tcConsultas.IsEnabled) AbrirScripts(archivos);
            };
        }

        private void btnAbrirScript_Click(object sender, RoutedEventArgs e)
        {
            AbrirScriptConDialogo();
        }

        private void AbrirScriptConDialogo()
        {
            var ofd = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Abrir script",
                Filter = "Scripts SQL (*.sql)|*.sql|Archivos de texto (*.txt)|*.txt|Scripts y texto (*.sql;*.txt)|*.sql;*.txt|Todos los archivos (*.*)|*.*",
                FilterIndex = 3,
                Multiselect = true,
                CheckFileExists = true
            };
            if (ofd.ShowDialog(this) != true) return;
            AbrirScripts(ofd.FileNames);
        }

        /// <summary>
        /// Abre cada archivo en su propia pestaña de consulta. Si la pestaña activa está vacía
        /// (sin texto ni resultados), el primero se carga ahí en lugar de abrir otra.
        /// </summary>
        private void AbrirScripts(IEnumerable<string> rutas)
        {
            foreach (var ruta in rutas)
            {
                string texto;
                try
                {
                    var info = new FileInfo(ruta);
                    if (!info.Exists) continue;   // una carpeta arrastrada, por ejemplo

                    if (info.Length > 20L * 1024 * 1024)
                    {
                        var r = MessageBox.Show(this,
                            $"El archivo \"{info.Name}\" pesa {info.Length / (1024 * 1024)} MB. Abrirlo puede tardar y usar mucha memoria.\n\n¿Abrirlo igual?",
                            "Abrir script", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
                        if (r != MessageBoxResult.Yes) continue;
                    }

                    texto = LeerScript(ruta);
                    if (texto == null)
                    {
                        MessageBox.Show(this,
                            $"\"{info.Name}\" no parece un archivo de texto: no se abrió.",
                            "Abrir script", MessageBoxButton.OK, MessageBoxImage.Warning);
                        continue;
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "No se pudo abrir el archivo:\n" + ruta + "\n\n" + ex.Message,
                        "Abrir script", MessageBoxButton.OK, MessageBoxImage.Error);
                    continue;
                }

                string titulo = Path.GetFileName(ruta);
                bool actualVacia = _pestanaActual != null
                                   && string.IsNullOrWhiteSpace(_pestanaActual.Documento.Text)
                                   && tcResults.Items.Count == 0;
                if (actualVacia)
                {
                    _pestanaActual.Documento.Text = texto;
                    RenombrarPestanaActual(titulo);
                }
                else
                {
                    var doc = new ICSharpCode.AvalonEdit.Document.TextDocument();
                    doc.Text = texto;
                    doc.UndoStack.ClearAll();
                    var p = CrearPestana(doc, titulo);
                    tcConsultas.Items.Add(p.Tab);
                    tcConsultas.SelectedItem = p.Tab;
                }

                if (_pestanaActual != null) _pestanaActual.TxtTitulo.ToolTip = ruta;
                txtQuery.TextArea.Caret.Offset = 0;
                txtQuery.ScrollToHome();
                SincronizarParametros();

                int lineas = txtQuery.Document.LineCount;
                AppendMessage($"Script abierto: {ruta} ({lineas} {(lineas == 1 ? "línea" : "líneas")}).");
            }
            txtQuery.Focus();
        }

        /// <summary>
        /// Lee el archivo respetando su codificación: BOM si lo tiene; si no, UTF-8 cuando es válido
        /// y, si no, Windows-1252 (el ANSI de los scripts guardados por SSMS o el Bloc de notas viejo).
        /// Devuelve null si el contenido es binario.
        /// </summary>
        private static string LeerScript(string ruta)
        {
            byte[] bytes = File.ReadAllBytes(ruta);

            Encoding conBom = null;
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) conBom = Encoding.UTF8;
            else if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE) conBom = Encoding.Unicode;
            else if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF) conBom = Encoding.BigEndianUnicode;

            if (conBom != null)
            {
                int largoBom = conBom.GetPreamble().Length;
                return conBom.GetString(bytes, largoBom, bytes.Length - largoBom);
            }

            // Un byte 0 en el comienzo: binario (o UTF-16 sin BOM, que no se usa para scripts)
            int revisar = Math.Min(bytes.Length, 8192);
            for (int i = 0; i < revisar; i++)
                if (bytes[i] == 0) return null;

            try
            {
                return new UTF8Encoding(false, true).GetString(bytes);
            }
            catch (DecoderFallbackException)
            {
                return Encoding.GetEncoding(1252).GetString(bytes);
            }
        }
    }
}
