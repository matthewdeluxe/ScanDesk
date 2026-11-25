using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace ScanDesk;

/// <summary>Colorful Yes/No dialog that matches the rest of ScanDesk.</summary>
public partial class ConfirmDialog : Window
{
    private ConfirmDialog() => InitializeComponent();

    /// <summary>Shows the dialog and returns true if the user chose the main (colored) button.</summary>
    public static bool Ask(Window owner, string title, string message, string yesText, string noText,
                           string yesIcon, string accentKey = "ClearGradient")
    {
        var accent = (Brush)Application.Current.FindResource(accentKey);
        var dlg = new ConfirmDialog { Owner = owner };
        dlg.TitleText.Text = title;
        dlg.MessageText.Text = message;
        dlg.IconCircle.Background = accent;
        dlg.IconGlyph.Text = yesIcon;
        dlg.YesBtn.Content = yesText;
        Ui.SetIcon(dlg.YesBtn, yesIcon);
        Ui.SetAccent(dlg.YesBtn, accent);
        dlg.NoBtn.Content = noText;
        Ui.SetIcon(dlg.NoBtn, ""); // Cancel (X)

        // Match the main window's zoom so the dialog isn't tiny on a big screen.
        if (owner is MainWindow mw && mw.UiScale > 1.0)
            dlg.LayoutTransformRoot(mw.UiScale);

        dlg.Loaded += (_, _) => dlg.NoBtn.Focus();
        return dlg.ShowDialog() == true;
    }

    private void LayoutTransformRoot(double scale)
    {
        if (Content is FrameworkElement root)
            root.LayoutTransform = new ScaleTransform(scale, scale);
    }

    private void Yes_Click(object sender, RoutedEventArgs e) => DialogResult = true;
    private void No_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) DialogResult = false;
    }
}
