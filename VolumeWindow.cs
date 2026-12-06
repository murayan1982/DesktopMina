using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;

internal sealed class VolumeWindow : Window
{
    public VolumeWindow(int percent, Action<int> setVolume)
    {
        Title = "読み上げ音量";
        Width = 320;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Topmost = true;
        Background = ConversationStyle.Paper;
        Foreground = ConversationStyle.Ink;
        FontSize = 13;

        var panel = new StackPanel { Margin = new Thickness(18) };
        var value = new TextBlock
        {
            Text = percent + "%",
            FontWeight = FontWeights.SemiBold,
            FontSize = 18,
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        panel.Children.Add(value);
        var slider = new Slider
        {
            Minimum = 0, Maximum = 100, Value = percent, TickFrequency = 1,
            SmallChange = 1, LargeChange = 10, IsSnapToTickEnabled = true, IsMoveToPointEnabled = true,
            Margin = new Thickness(0, 7, 0, 14),
        };
        AutomationProperties.SetName(slider, Title);
        slider.ValueChanged += delegate
        {
            var selected = (int)slider.Value;
            value.Text = selected + "%";
            setVolume(selected);
        };
        panel.Children.Add(slider);
        var close = ConversationStyle.Button("閉じる");
        close.HorizontalAlignment = HorizontalAlignment.Right;
        close.Click += delegate { Close(); };
        panel.Children.Add(close);
        Content = panel;
        Loaded += delegate { slider.Focus(); };
        PreviewKeyDown += delegate(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                Close();
            }
        };
    }
}
