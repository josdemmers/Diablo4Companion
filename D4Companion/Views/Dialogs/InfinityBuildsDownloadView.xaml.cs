using MahApps.Metro.Controls.Dialogs;
using MahApps.Metro.Controls;
using System.Windows;
using System.Windows.Controls;


namespace D4Companion.Views.Dialogs
{
    /// <summary>
    /// Interaction logic for InfinityBuildsDownloadView.xaml
    /// </summary>
    public partial class InfinityBuildsDownloadView : UserControl
    {
        public InfinityBuildsDownloadView()
        {
            InitializeComponent();
        }

        private async void ButtonDone_Click(object sender, RoutedEventArgs e)
        {
            await DialogCloser.HideParentDialogAsync(sender);
        }
    }
}
