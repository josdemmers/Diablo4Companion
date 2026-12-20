using LiveChartsCore;
using LiveChartsCore.Kernel;
using LiveChartsCore.SkiaSharpView.SKCharts;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;

namespace D4Companion.Controls
{
    /// <summary>
    /// The default LiveCharts tooltip, placed next to the mouse pointer instead of above the highest point.
    /// </summary>
    public class PointerTooltip : SKDefaultTooltip
    {
        private const float Offset = 16;

        public PointerTooltip()
        {
            // No wedge: the tooltip is not anchored to a point.
            Wedge = 0;
            AnimationsSpeed = TimeSpan.FromMilliseconds(50);
        }

        public override void Show(IEnumerable<ChartPoint> foundPoints, Chart chart)
        {
            base.Show(foundPoints, chart);

            if (chart.View is not IInputElement view) return;

            var pointer = Mouse.GetPosition(view);
            var size = Measure();
            var bounds = chart.ControlSize;

            // Right of and below the pointer; flip to the other side when it would leave the chart.
            var x = (float)pointer.X + Offset;
            if (x + size.Width > bounds.Width) x = (float)pointer.X - Offset - size.Width;

            var y = (float)pointer.Y + Offset;
            if (y + size.Height > bounds.Height) y = (float)pointer.Y - Offset - size.Height;

            X = Math.Max(0, x);
            Y = Math.Max(0, y);
        }
    }
}
