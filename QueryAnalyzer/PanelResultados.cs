using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace QueryAnalyzer
{
    /// <summary>
    /// Panel de los resultados de una ejecución: los reparte en partes iguales, uno al lado del
    /// otro (Horizontal) o uno debajo del otro (Vertical), como SSMS. Si son tantos que no entran
    /// con un tamaño mínimo usable, cada uno queda con ese mínimo y el ScrollViewer que lo contiene
    /// permite desplazarse.
    ///
    /// Va dentro de un ScrollViewer con scroll solo en la dirección de Orientation: en esa dirección
    /// la medida llega infinita, así que el espacio visible se toma del viewport del ScrollViewer.
    /// Cada grilla se mide siempre con un tamaño finito, y así conserva la virtualización de filas.
    /// </summary>
    public class PanelResultados : Panel
    {
        public static readonly DependencyProperty OrientationProperty =
            DependencyProperty.Register(nameof(Orientation), typeof(Orientation), typeof(PanelResultados),
                new FrameworkPropertyMetadata(Orientation.Horizontal, FrameworkPropertyMetadataOptions.AffectsMeasure));

        public Orientation Orientation
        {
            get { return (Orientation)GetValue(OrientationProperty); }
            set { SetValue(OrientationProperty, value); }
        }

        /// <summary>Ancho mínimo de cada resultado cuando van uno al lado del otro.</summary>
        public double MinimoAncho { get; set; } = 320;

        /// <summary>Alto mínimo de cada resultado cuando van uno debajo del otro.</summary>
        public double MinimoAlto { get; set; } = 180;

        private ScrollViewer _scroll;

        private ScrollViewer Scroll
        {
            get
            {
                if (_scroll != null) return _scroll;
                for (DependencyObject o = VisualTreeHelper.GetParent(this); o != null; o = VisualTreeHelper.GetParent(o))
                {
                    var sv = o as ScrollViewer;
                    if (sv == null) continue;
                    _scroll = sv;
                    // El viewport se conoce recién después de la primera pasada de layout:
                    // cuando cambia, se vuelve a repartir el espacio.
                    sv.ScrollChanged += (s, e) =>
                    {
                        if (e.ViewportWidthChange != 0 || e.ViewportHeightChange != 0) InvalidateMeasure();
                    };
                    break;
                }
                return _scroll;
            }
        }

        protected override void OnVisualParentChanged(DependencyObject oldParent)
        {
            base.OnVisualParentChanged(oldParent);
            _scroll = null;
        }

        private int CantidadVisibles()
        {
            int n = 0;
            foreach (UIElement c in InternalChildren)
                if (c != null && c.Visibility != Visibility.Collapsed) n++;
            return n;
        }

        /// <summary>Largo disponible en la dirección de Orientation.</summary>
        private double Disponible(double medida, bool horizontal)
        {
            if (!double.IsInfinity(medida) && !double.IsNaN(medida)) return medida;
            var sv = Scroll;
            if (sv == null) return 0;
            double v = horizontal ? sv.ViewportWidth : sv.ViewportHeight;
            if (v > 0) return v;
            v = horizontal ? sv.ActualWidth : sv.ActualHeight;
            return v > 0 ? v : 0;
        }

        private double Tamano(double disponible, int n, bool horizontal)
        {
            if (n == 0) return 0;
            double minimo = horizontal ? MinimoAncho : MinimoAlto;
            return Math.Max(minimo, disponible / n);
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            bool horizontal = Orientation == Orientation.Horizontal;
            int n = CantidadVisibles();
            double disponible = Disponible(horizontal ? availableSize.Width : availableSize.Height, horizontal);
            double tam = Tamano(disponible, n, horizontal);

            double cruz = horizontal ? availableSize.Height : availableSize.Width;
            bool cruzInfinita = double.IsInfinity(cruz) || double.IsNaN(cruz);
            double cruzDeseada = 0;

            foreach (UIElement c in InternalChildren)
            {
                if (c == null || c.Visibility == Visibility.Collapsed) continue;
                // Sin un tope en la dirección cruzada se usa un alto razonable (nunca infinito:
                // una grilla medida con infinito materializa todas sus filas).
                double cruzMedida = cruzInfinita ? 400 : cruz;
                c.Measure(horizontal ? new Size(tam, cruzMedida) : new Size(cruzMedida, tam));
                cruzDeseada = Math.Max(cruzDeseada, horizontal ? c.DesiredSize.Height : c.DesiredSize.Width);
            }

            // Si entran todos, ocupar exactamente lo disponible (evita una barra por redondeo).
            double largo = n == 0 ? 0 : (tam * n > disponible + 0.5 ? tam * n : disponible);
            double ancho = cruzInfinita ? cruzDeseada : cruz;
            return horizontal ? new Size(largo, ancho) : new Size(ancho, largo);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            bool horizontal = Orientation == Orientation.Horizontal;
            int n = CantidadVisibles();
            double largo = horizontal ? finalSize.Width : finalSize.Height;
            double tam = Tamano(largo, n, horizontal);
            double pos = 0;

            foreach (UIElement c in InternalChildren)
            {
                if (c == null || c.Visibility == Visibility.Collapsed) continue;
                c.Arrange(horizontal
                    ? new Rect(pos, 0, tam, finalSize.Height)
                    : new Rect(0, pos, finalSize.Width, tam));
                pos += tam;
            }
            return finalSize;
        }
    }
}
