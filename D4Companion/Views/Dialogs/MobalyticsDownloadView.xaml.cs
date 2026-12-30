using MahApps.Metro.Controls.Dialogs;
using MahApps.Metro.Controls;
using System.Windows;
using System.Windows.Controls;


namespace D4Companion.Views.Dialogs
{
    /// <summary>
    /// Interaction logic for MobalyticsDownloadView.xaml
    /// </summary>
    public partial class MobalyticsDownloadView : UserControl
    {
        public MobalyticsDownloadView()
        {
            InitializeComponent();
        }

        private async void ButtonDone_Click(object sender, RoutedEventArgs e)
        {
            await DialogCloser.HideParentDialogAsync(sender);
        }
    }
}
