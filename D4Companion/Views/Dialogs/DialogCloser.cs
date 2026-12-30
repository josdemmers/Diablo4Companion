using MahApps.Metro.Controls;
using MahApps.Metro.Controls.Dialogs;
using System.Threading.Tasks;
using System.Windows;

namespace D4Companion.Views.Dialogs
{
    internal static class DialogCloser
    {
        /// <summary>
        /// Hides the dialog that contains the sender, usually the button that was clicked.
        /// </summary>
        public static Task HideParentDialogAsync(object sender)
        {
            if (Application.Current.MainWindow is MetroWindow window &&
                (sender as DependencyObject)?.TryFindParent<BaseMetroDialog>() is { } dialog)
            {
                return window.HideMetroDialogAsync(dialog);
            }

            return Task.CompletedTask;
        }
    }
}
