using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Id3BatchEditor.Models;
using Id3BatchEditor.ViewModels;

namespace Id3BatchEditor.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    private void FilesGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DataContext is MainViewModel vm)
            vm.SetSelectedFiles(FilesGrid.SelectedItems.OfType<AudioFile>());
    }
}
