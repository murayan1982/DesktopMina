using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal static class OfflineDemo
{
    public static async Task<ChatResult> ReplyAsync(string message)
    {
        await Task.Delay(250);

        var reply = "話しかけてくれてありがとう。ミナだよ。";
        if (message.IndexOf("疲れ", StringComparison.Ordinal) >= 0)
            reply = "おつかれさま。ちょっと疲れた日だったんだね。";
        else if (message.IndexOf("こんばんは", StringComparison.Ordinal) >= 0)
            reply = "こんばんは。今日もおつかれさま。";
        else if (message.IndexOf("こんにちは", StringComparison.Ordinal) >= 0)
            reply = "こんにちは。会いに来てくれてうれしいよ。";
        return new ChatResult { Text = reply };
    }

    public static BitmapSource CreateArtwork()
    {
        const int size = 256;
        var drawing = new DrawingVisual();
        var ink = new SolidColorBrush(Color.FromRgb(34, 62, 55));
        using (var context = drawing.RenderOpen())
        {
            context.DrawEllipse(ink, null, new Point(128, 128), 118, 118);
            context.DrawEllipse(new SolidColorBrush(Color.FromRgb(206, 232, 219)), null, new Point(128, 128), 107, 107);
            context.DrawEllipse(ink, null, new Point(93, 111), 9, 13);
            context.DrawEllipse(ink, null, new Point(163, 111), 9, 13);
            var smile = new StreamGeometry();
            using (var path = smile.Open())
            {
                path.BeginFigure(new Point(98, 145), false, false);
                path.QuadraticBezierTo(new Point(128, 177), new Point(158, 145), true, false);
            }
            var pen = new Pen(ink, 6) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            context.DrawGeometry(null, pen, smile);
        }

        var image = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        image.Render(drawing);
        image.Freeze();
        return image;
    }
}
