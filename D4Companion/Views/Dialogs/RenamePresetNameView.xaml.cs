using MahApps.Metro.Controls.Dialogs;
using MahApps.Metro.Controls;
using System.Windows;
using System.Windows.Controls;

namespace D4Companion.Views.Dialogs
{
    /// <summary>
    /// Interaction logic for RenamePresetNameView.xaml
    /// </summary>
    public partial class RenamePresetNameView : UserControl
    {
        public RenamePresetNameView()
        {
            InitializeComponent();
        }

        private async void ButtonCancel_Click(object sender, RoutedEventArgs e)
        {
            await DialogCloser.HideParentDialogAsync(sender);
        }

        private async void ButtonDone_Click(object sender, RoutedEventArgs e)
        {
            await DialogCloser.HideParentDialogAsync(sender);
        }
    }
}
