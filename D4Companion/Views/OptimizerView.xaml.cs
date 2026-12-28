using D4Companion.Controls;
using D4Companion.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace D4Companion.Views
{
    /// <summary>
    /// Interaction logic for OptimizerView.xaml
    /// </summary>
    public partial class OptimizerView : UserControl
    {
        public OptimizerView()
        {
            DataContext = App.Current.Services.GetRequiredService<OptimizerViewModel>();

            InitializeComponent();

            ScoreChart.Tooltip = new PointerTooltip();
            LogScoreChart.Tooltip = new PointerTooltip();
            Loaded += (s, e) => (DataContext as OptimizerViewModel)?.Initialize();
        }

        private void Image_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var position = e.GetPosition((IInputElement)sender);
            (DataContext as OptimizerViewModel)?.ToggleIcon(position.X, position.Y);
        }
    }
}
