using MahApps.Metro.Controls.Dialogs;
using MahApps.Metro.Controls;
using System.Windows;
using System.Windows.Controls;

namespace D4Companion.Views.Dialogs
{
    /// <summary>
    /// Interaction logic for AspectConfigView.xaml
    /// </summary>
    public partial class AspectConfigView : UserControl
    {
        public AspectConfigView()
        {
            InitializeComponent();
        }

        private async void ButtonDone_Click(object sender, RoutedEventArgs e)
        {
            await DialogCloser.HideParentDialogAsync(sender);
        }
    }
}
