using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;
using Screen = System.Windows.Forms.Screen;

internal static class DesktopMina
{
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr icon);

    [STAThread]
    private static void Main()
    {
        try
        {
            using (var identity = WindowsIdentity.GetCurrent())
            {
                bool firstInstance;
                var instanceName = @"Local\DesktopMina.Instance." + identity.User.Value;
                using (var instance = new Mutex(false, instanceName, out firstInstance))
                {
                    if (!firstInstance)
                        return;

                    var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
                    var assets = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets");
                    var normalPath = Path.Combine(assets, "mina.png");
                    var mascot = new MascotWindow(LoadImage(normalPath),
                                                  LoadOptionalImage(Path.Combine(assets, "mina_reaction.png")),
                                                  LoadOptionalImage(Path.Combine(assets, "mina_thinking.png")),
                                                  LoadOptionalImage(Path.Combine(assets, "mina_speaking.png")),
                                                  LoadOptionalImage(Path.Combine(assets, "mina_blink.png")));
                    RunWithTray(app, mascot, normalPath);
                }
            }
        }
        catch (Exception error)
        {
            MessageBox.Show(error.Message, "DesktopMina", MessageBoxButton.OK, MessageBoxImage.Error);
            Environment.ExitCode = 1;
        }
    }

    internal static void RunWithTray(Application app, MascotWindow mascot, string normalPath)
    {
        using (var icon = CreateTrayIcon(normalPath))
        using (var menu = new Forms.ContextMenuStrip())
        using (var tray = new Forms.NotifyIcon { Icon = icon, Text = "DesktopMina", ContextMenuStrip = menu })
        {
            VolumeWindow volumeWindow = null;
            menu.Items.Add("ミナを表示", null, delegate { mascot.ShowMascot(); });
            menu.Items.Add("読み上げ音量…", null, delegate
            {
                if (volumeWindow != null)
                {
                    volumeWindow.Activate();
                    return;
                }

                var initialVolume = mascot.PlaybackVolume;
                volumeWindow = new VolumeWindow(initialVolume, mascot.SetPlaybackVolume);
                volumeWindow.Closed += delegate
                {
                    volumeWindow = null;
                    if (mascot.PlaybackVolume != initialVolume)
                        mascot.SavePlaybackVolume();
                };
                volumeWindow.Show();
            });
            var startup = new StartupShortcut(Environment.GetFolderPath(Environment.SpecialFolder.Startup),
                                              Assembly.GetExecutingAssembly().Location);
            var launchAtSignIn = new Forms.ToolStripMenuItem("Windowsサインイン時に起動");
            launchAtSignIn.Click += delegate
            {
                try { startup.SetEnabled(!startup.IsRegistered()); }
                catch (Exception error)
                {
                    MessageBox.Show("自動起動の設定を変更できませんでした。\n" + error.Message,
                                    "DesktopMina", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                UpdateStartupCheck(launchAtSignIn, startup);
            };
            menu.Opening += delegate { UpdateStartupCheck(launchAtSignIn, startup); };
            menu.Items.Add(launchAtSignIn);
            menu.Items.Add("終了", null, delegate { mascot.Close(); });
            mascot.Closed += delegate
            {
                if (volumeWindow != null)
                    volumeWindow.Close();
                tray.Visible = false;
            };
            tray.Visible = true;
            app.Run(mascot);
        }
    }

    private static void UpdateStartupCheck(Forms.ToolStripMenuItem item, StartupShortcut startup)
    {
        try
        {
            item.CheckState = startup.IsRegistered() ? Forms.CheckState.Checked : Forms.CheckState.Unchecked;
            item.ToolTipText = "";
        }
        catch (Exception error)
        {
            item.CheckState = Forms.CheckState.Indeterminate;
            item.ToolTipText = "登録状態を確認できませんでした。\n" + error.Message;
        }
    }

    private static Drawing.Icon CreateTrayIcon(string path)
    {
        const int size = 32;
        using (var source = new Drawing.Bitmap(path))
        using (var thumbnail = new Drawing.Bitmap(size, size, Drawing.Imaging.PixelFormat.Format32bppArgb))
        {
            var scale = (double)size / Math.Max(source.Width, source.Height);
            var width = Math.Max(1, (int)Math.Round(source.Width * scale));
            var height = Math.Max(1, (int)Math.Round(source.Height * scale));
            using (var graphics = Drawing.Graphics.FromImage(thumbnail))
            {
                graphics.InterpolationMode = Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                graphics.DrawImage(source, (size - width) / 2, (size - height) / 2, width, height);
            }

            var handle = thumbnail.GetHicon();
            try
            {
                using (var icon = Drawing.Icon.FromHandle(handle))
                    return (Drawing.Icon)icon.Clone();
            }
            finally { DestroyIcon(handle); }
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
    private const double MaximumSize = 320;
    private const double EdgeMargin = 12;

    private readonly Image image;
    private readonly MascotPosition savedPosition;
    private readonly PlaybackVolumeSettings volumeSettings;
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

    public int PlaybackVolume { get; private set; }

    public MascotWindow(BitmapSource artwork, BitmapSource reaction, BitmapSource thinking, BitmapSource speaking, BitmapSource blink,
                        MascotPosition savedPosition = null, PlaybackVolumeSettings volumeSettings = null)
    {
        Title = "DesktopMina";
        WindowStyle = WindowStyle.None;
        WindowStartupLocation = WindowStartupLocation.Manual;
        ResizeMode = ResizeMode.NoResize;
        // The layered window lets Windows pass input through pixels with zero alpha.
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowActivated = false;

        var settingsDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DesktopMina");
        this.savedPosition = savedPosition ?? new MascotPosition(Path.Combine(settingsDirectory, "position.txt"));
        this.volumeSettings = volumeSettings ?? new PlaybackVolumeSettings(Path.Combine(settingsDirectory, "volume.txt"));
        PlaybackVolume = this.volumeSettings.Load();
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
        Loaded += delegate
        {
            RestorePosition();
            UpdateArtwork();
        };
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
        var hide = new MenuItem { Header = "ミナを隠す" };
        hide.Click += delegate
        {
            if (chat != null)
                chat.Close();
            reactionTimer.Stop();
            Hide();
            UpdateArtwork();
        };
        var resetPosition = new MenuItem { Header = "位置をリセット" };
        resetPosition.Click += delegate
        {
            var primary = Screen.PrimaryScreen;
            PlaceInWorkArea(primary, null);
            SavePosition(primary);
        };
        var exit = new MenuItem { Header = "終了" };
        exit.Click += delegate { Close(); };
        ContextMenu = new ContextMenu();
        ContextMenu.Items.Add(talk);
        ContextMenu.Items.Add(resetPosition);
        ContextMenu.Items.Add(hide);
        ContextMenu.Items.Add(exit);
    }

    public void ShowMascot()
    {
        if (IsVisible)
            return;

        RestorePosition();
        Show();
        UpdateArtwork();
    }

    public void SetPlaybackVolume(int percent)
    {
        PlaybackVolume = percent;
        if (chat != null)
            chat.PlaybackVolume = percent;
    }

    public void SavePlaybackVolume()
    {
        volumeSettings.Save(PlaybackVolume);
    }

    private void RestorePosition()
    {
        string monitorId;
        Point offset;
        if (savedPosition.TryLoad(out monitorId, out offset))
        {
            foreach (var screen in Screen.AllScreens)
            {
                if (String.Equals(MascotPosition.GetMonitorId(screen), monitorId, StringComparison.OrdinalIgnoreCase))
                {
                    PlaceInWorkArea(screen, offset);
                    return;
                }
            }
        }
        PlaceInWorkArea(Screen.PrimaryScreen, null);
    }

    private void PlaceInWorkArea(Screen screen, Point? offset)
    {
        var area = GetWorkArea(screen);
        var scale = Math.Min(Math.Min(MaximumSize, Math.Max(1, area.Width - EdgeMargin)) / normalArtwork.PixelWidth,
                             Math.Min(MaximumSize, Math.Max(1, area.Height - EdgeMargin)) / normalArtwork.PixelHeight);
        Width = Math.Max(1, Math.Floor(normalArtwork.PixelWidth * scale));
        Height = Math.Max(1, Math.Floor(normalArtwork.PixelHeight * scale));

        var position = offset ?? new Point(area.Width - Width - EdgeMargin, area.Height - Height - EdgeMargin);
        Left = area.Left + Math.Max(0, Math.Min(position.X, area.Width - Width));
        Top = area.Top + Math.Max(0, Math.Min(position.Y, area.Height - Height));
    }

    private Rect GetWorkArea(Screen screen)
    {
        var toDip = PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice;
        var bounds = screen.WorkingArea;
        return new Rect(toDip.Transform(new Point(bounds.Left, bounds.Top)),
                        toDip.Transform(new Point(bounds.Right, bounds.Bottom)));
    }

    private void SavePosition(Screen screen)
    {
        var area = GetWorkArea(screen);
        savedPosition.Save(MascotPosition.GetMonitorId(screen), new Point(Left - area.Left, Top - area.Top));
    }

    private void OpenChat(object sender, RoutedEventArgs e)
    {
        if (!IsVisible)
            return;

        if (chat != null)
        {
            chat.Activate();
            return;
        }

        chat = new ChatWindow { Owner = this, PlaybackVolume = PlaybackVolume };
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
        if (wasDragging)
            SavePosition(Screen.FromHandle(new WindowInteropHelper(this).Handle));
        else if (shortPress && reactionArtwork != null)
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
