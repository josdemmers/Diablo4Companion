using D4Companion.Controls;
using D4Companion.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using System.Windows.Controls;

namespace D4Companion.Views
{
    /// <summary>
    /// Interaction logic for PresetTestView.xaml
    /// </summary>
    public partial class PresetTestView : UserControl
    {
        public PresetTestView()
        {
            DataContext = App.Current.Services.GetRequiredService<PresetTestViewModel>();

            InitializeComponent();

            ScoreChart.Tooltip = new PointerTooltip();
            Loaded += (s, e) => (DataContext as PresetTestViewModel)?.OnViewLoaded();
        }
    }
}
