using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal static class DesktopMina
{
    [STAThread]
    private static void Main()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        try
        {
            var imagePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "mina.png");
            app.Run(new MascotWindow(LoadImage(imagePath)));
        }
        catch (Exception error)
        {
            MessageBox.Show(error.Message, "DesktopMina", MessageBoxButton.OK, MessageBoxImage.Error);
            Environment.ExitCode = 1;
        }
    }

    private static BitmapSource LoadImage(string path)
    {
        using (var stream = File.OpenRead(path))
        {
            var image = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            image.Freeze();
            return image;
        }
    }
}

internal sealed class MascotWindow : Window
{
    private ChatWindow chat;

    public MascotWindow(BitmapSource artwork)
    {
        Title = "DesktopMina";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        // The layered window lets Windows pass input through pixels with zero alpha.
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowActivated = false;

        const double maximumSize = 320;
        const double margin = 12;
        var workArea = SystemParameters.WorkArea;
        var scale = Math.Min(Math.Min(maximumSize, workArea.Width - margin) / artwork.PixelWidth,
                             Math.Min(maximumSize, workArea.Height - margin) / artwork.PixelHeight);
        Width = Math.Floor(artwork.PixelWidth * scale);
        Height = Math.Floor(artwork.PixelHeight * scale);
        Left = workArea.Right - Width - margin;
        Top = workArea.Bottom - Height - margin;

        Content = new Image { Source = artwork, Stretch = Stretch.Fill };
        MouseLeftButtonDown += MoveMascot;
        LocationChanged += delegate { if (chat != null) chat.PlaceBeside(this); };

        var talk = new MenuItem { Header = "話しかける" };
        talk.Click += OpenChat;
        var exit = new MenuItem { Header = "終了" };
        exit.Click += delegate { Close(); };
        ContextMenu = new ContextMenu();
        ContextMenu.Items.Add(talk);
        ContextMenu.Items.Add(exit);
    }

    private void OpenChat(object sender, RoutedEventArgs e)
    {
        if (chat != null)
        {
            chat.Activate();
            return;
        }

        chat = new ChatWindow { Owner = this };
        chat.Closed += delegate { chat = null; };
        chat.PlaceBeside(this);
        chat.Show();
    }

    private void MoveMascot(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        DragMove();
    }
}
