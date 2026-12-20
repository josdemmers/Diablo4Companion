using D4Companion.Controls;
using D4Companion.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace D4Companion.Views
{
    /// <summary>
    /// Interaction logic for DebugView.xaml
    /// </summary>
    public partial class DebugView : UserControl
    {
        public DebugView()
        {
            DataContext = App.Current.Services.GetRequiredService<DebugViewModel>();

            InitializeComponent();

            PerformanceChart.Tooltip = new PointerTooltip();
        }

        private void PerformanceChart_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            // Only scroll the real-time graph while it is on screen.
            (DataContext as DebugViewModel)?.SetPerformanceGraphActive((bool)e.NewValue);
        }
    }
}
