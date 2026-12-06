using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

internal static class DesktopMina
{
    [STAThread]
    private static void Main()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        try
        {
            var assets = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets");
            app.Run(new MascotWindow(LoadImage(Path.Combine(assets, "mina.png")),
                                     LoadOptionalImage(Path.Combine(assets, "mina_reaction.png")),
                                     LoadOptionalImage(Path.Combine(assets, "mina_thinking.png")),
                                     LoadOptionalImage(Path.Combine(assets, "mina_speaking.png")),
                                     LoadOptionalImage(Path.Combine(assets, "mina_blink.png"))));
        }
        catch (Exception error)
        {
            MessageBox.Show(error.Message, "DesktopMina", MessageBoxButton.OK, MessageBoxImage.Error);
            Environment.ExitCode = 1;
        }
    }

    private static BitmapSource LoadOptionalImage(string path)
    {
        return File.Exists(path) ? LoadImage(path) : null;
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
    private static readonly TimeSpan MaximumClickDuration = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan MouthFrameInterval = TimeSpan.FromMilliseconds(180);
    private static readonly TimeSpan BlinkDuration = TimeSpan.FromMilliseconds(120);
    private const int MinimumBlinkIntervalMs = 4000;
    private const int MaximumBlinkIntervalMs = 8000;

    private readonly Image image;
    private readonly BitmapSource normalArtwork;
    private readonly BitmapSource reactionArtwork;
    private readonly BitmapSource thinkingArtwork;
    private readonly BitmapSource speakingArtwork;
    private readonly BitmapSource blinkArtwork;
    private readonly DispatcherTimer reactionTimer;
    private readonly DispatcherTimer mouthTimer;
    private readonly DispatcherTimer blinkTimer;
    private readonly Random blinkRandom = new Random();
    private readonly Stopwatch pressDuration = new Stopwatch();
    private Point? pressPosition;
    private Point pressWindowPosition;
    private bool dragging;
    private bool mouthOpen;
    private bool blinking;
    private ChatWindow chat;

    public MascotWindow(BitmapSource artwork, BitmapSource reaction, BitmapSource thinking, BitmapSource speaking, BitmapSource blink)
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

        normalArtwork = artwork;
        reactionArtwork = reaction;
        thinkingArtwork = thinking;
        speakingArtwork = speaking;
        blinkArtwork = blink;
        image = new Image { Source = normalArtwork, Stretch = Stretch.Fill };
        Content = image;

        reactionTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        reactionTimer.Tick += delegate
        {
            reactionTimer.Stop();
            UpdateArtwork();
        };
        mouthTimer = new DispatcherTimer { Interval = MouthFrameInterval };
        mouthTimer.Tick += delegate
        {
            mouthOpen = !mouthOpen;
            UpdateArtwork();
        };
        blinkTimer = new DispatcherTimer();
        blinkTimer.Tick += OnBlinkTimerTick;
        Loaded += delegate { UpdateArtwork(); };
        Closed += delegate
        {
            reactionTimer.Stop();
            mouthTimer.Stop();
            blinkTimer.Stop();
        };

        MouseLeftButtonDown += BeginPress;
        MouseMove += DragIfMoved;
        MouseLeftButtonUp += EndPress;
        LostMouseCapture += delegate
        {
            pressPosition = null;
            if (dragging)
            {
                dragging = false;
                UpdateArtwork();
            }
        };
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
        chat.ExpressionStateChanged += OnExpressionStateChanged;
        chat.Closed += OnChatClosed;
        chat.PlaceBeside(this);
        chat.Show();
    }

    private void OnExpressionStateChanged(object sender, EventArgs e)
    {
        if (ReferenceEquals(sender, chat))
            UpdateArtwork();
    }

    private void OnChatClosed(object sender, EventArgs e)
    {
        var window = (ChatWindow)sender;
        window.ExpressionStateChanged -= OnExpressionStateChanged;
        window.Closed -= OnChatClosed;
        if (ReferenceEquals(window, chat))
        {
            chat = null;
            UpdateArtwork();
        }
    }

    private void UpdateArtwork()
    {
        var reacting = reactionTimer.IsEnabled;
        var playing = chat != null && chat.IsPlayingReply;
        var thinking = chat != null && chat.IsWaitingForReply;
        if (blinkArtwork == null || !IsVisible || reacting || playing || thinking || dragging)
        {
            blinkTimer.Stop();
            blinking = false;
        }
        else if (!blinkTimer.IsEnabled)
        {
            blinkTimer.Interval = blinking ? BlinkDuration :
                TimeSpan.FromMilliseconds(blinkRandom.Next(MinimumBlinkIntervalMs, MaximumBlinkIntervalMs + 1));
            blinkTimer.Start();
        }

        if (!reacting && speakingArtwork != null && playing)
        {
            if (!mouthTimer.IsEnabled)
            {
                mouthOpen = true;
                mouthTimer.Start();
            }
            image.Source = mouthOpen ? speakingArtwork : normalArtwork;
            return;
        }

        mouthTimer.Stop();
        if (reacting)
            image.Source = reactionArtwork;
        else if (thinking)
            image.Source = thinkingArtwork ?? normalArtwork;
        else
            image.Source = blinking ? blinkArtwork : normalArtwork;
    }

    private void OnBlinkTimerTick(object sender, EventArgs e)
    {
        blinkTimer.Stop();
        blinking = !blinking;
        UpdateArtwork();
    }

    private void BeginPress(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (!CaptureMouse())
            return;

        pressPosition = PointToScreen(e.GetPosition(this));
        pressWindowPosition = new Point(Left, Top);
        dragging = false;
        pressDuration.Restart();
    }

    private void DragIfMoved(object sender, MouseEventArgs e)
    {
        if (pressPosition.HasValue && e.LeftButton == MouseButtonState.Pressed)
            UpdateDrag(e.GetPosition(this));
    }

    private void EndPress(object sender, MouseButtonEventArgs e)
    {
        if (!pressPosition.HasValue)
            return;

        e.Handled = true;
        var shortPress = pressDuration.Elapsed <= MaximumClickDuration;
        UpdateDrag(e.GetPosition(this));
        pressPosition = null;
        var wasDragging = dragging;
        dragging = false;
        ReleaseMouseCapture();
        if (!wasDragging && shortPress && reactionArtwork != null)
        {
            reactionTimer.Stop();
            reactionTimer.Start();
        }
        UpdateArtwork();
    }

    private void UpdateDrag(Point position)
    {
        var screenOffset = PointToScreen(position) - pressPosition.Value;
        var offset = PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice.Transform(screenOffset);
        if (!dragging && Math.Abs(offset.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(offset.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;

        if (!dragging)
        {
            dragging = true;
            UpdateArtwork();
        }
        Left = pressWindowPosition.X + offset.X;
        Top = pressWindowPosition.Y + offset.Y;
    }
}
