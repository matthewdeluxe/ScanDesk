using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NAPS2.Images;

namespace ScanDesk;

/// <summary>Attached properties used by the tile and button templates.</summary>
public static class Ui
{
    public static readonly DependencyProperty IconProperty =
        DependencyProperty.RegisterAttached("Icon", typeof(string), typeof(Ui), new PropertyMetadata(""));
    public static string GetIcon(DependencyObject o) => (string)o.GetValue(IconProperty);
    public static void SetIcon(DependencyObject o, string v) => o.SetValue(IconProperty, v);

    public static readonly DependencyProperty AccentProperty =
        DependencyProperty.RegisterAttached("Accent", typeof(Brush), typeof(Ui), new PropertyMetadata(Brushes.SteelBlue));
    public static Brush GetAccent(DependencyObject o) => (Brush)o.GetValue(AccentProperty);
    public static void SetAccent(DependencyObject o, Brush v) => o.SetValue(AccentProperty, v);

    public static readonly DependencyProperty SubtitleProperty =
        DependencyProperty.RegisterAttached("Subtitle", typeof(string), typeof(Ui), new PropertyMetadata(""));
    public static string GetSubtitle(DependencyObject o) => (string)o.GetValue(SubtitleProperty);
    public static void SetSubtitle(DependencyObject o, string v) => o.SetValue(SubtitleProperty, v);
}

/// <summary>One scanned page in the current batch.</summary>
public sealed class PageItem : INotifyPropertyChanged
{
    private int _number;
    private double _rotation;

    public PageItem(ProcessedImage image, BitmapSource thumb)
    {
        Image = image;
        Thumb = thumb;
    }

    public ProcessedImage Image { get; set; }
    public BitmapSource Thumb { get; }

    public int Number { get => _number; set { _number = value; Raise(); } }

    /// <summary>Rotation applied to the thumbnail so it matches the page.</summary>
    public double Rotation { get => _rotation; set { _rotation = value; Raise(); } }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void Raise([CallerMemberName] string? n = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
}

