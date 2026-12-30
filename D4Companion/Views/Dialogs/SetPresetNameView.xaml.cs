using MahApps.Metro.Controls.Dialogs;
using MahApps.Metro.Controls;
using System.Windows;
using System.Windows.Controls;

namespace D4Companion.Views.Dialogs
{
    /// <summary>
    /// Interaction logic for SetPresetNameView.xaml
    /// </summary>
    public partial class SetPresetNameView : UserControl
    {
        public SetPresetNameView()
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
