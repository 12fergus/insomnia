using System;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using Insomnia.App.Helpers;
using Insomnia.App.ViewModels;

namespace Insomnia.App.Views;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        SourceInitialized += (_, _) => ThemeManager.ApplyTitleBar(this);
    }

    private void DigitsOnly(object sender, TextCompositionEventArgs e) =>
        e.Handled = !e.Text.All(char.IsAsciiDigit);
}
