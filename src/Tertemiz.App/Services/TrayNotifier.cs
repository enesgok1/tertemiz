using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Tertemiz.App.Services;

/// <summary>
/// Saatin yanında simge ve Windows bildirimi. Simge yalnızca söylenecek bir şey varken görünür, cevap gelince kaybolur.
/// </summary>
internal sealed partial class TrayNotifier : INotifier
{
    private static readonly TimeSpan LongestWait = TimeSpan.FromMinutes(10);

    /// <summary>Fareye ya da klavyeye bundan uzun süredir dokunulmadıysa kullanıcı bilgisayar başında sayılmaz.</summary>
    private static readonly TimeSpan AwayAfter = TimeSpan.FromMinutes(2);

    public Attention Attention
    {
        get
        {
            // Windows'a sorulamıyorsa uygun kabul edilir: haberin araya girmesi, hiç gelmemesinden iyidir.
            if (SHQueryUserNotificationState(out NotificationState state) == 0)
            {
                switch (state)
                {
                    case NotificationState.Busy or NotificationState.FullScreenGame or NotificationState.Presentation:
                        return Attention.Busy;
                    case NotificationState.NotPresent:
                        return Attention.Away;
                }
            }

            var last = new LastInput { Size = Marshal.SizeOf<LastInput>() };
            bool isAway = GetLastInputInfo(ref last)
                && TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - last.Time)) > AwayAfter;
            return isAway ? Attention.Away : Attention.Available;
        }
    }

    public async Task<bool> ShowAsync(string title, string text, CancellationToken cancellation)
    {
        // Cevap, simgenin kendi olayının içinden gelir; simge orada değil, olay bittikten sonra kaldırılmalı.
        var answer = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using Icon picture = LoadIcon();
        using var menu = new ContextMenuStrip();
        menu.Items.Add("Göster", null, (_, _) => answer.TrySetResult(true));
        menu.Items.Add("Kapat", null, (_, _) => answer.TrySetResult(false));
        using var icon = new NotifyIcon { Icon = picture, Text = "Tertemiz", ContextMenuStrip = menu, Visible = true };
        icon.BalloonTipClicked += (_, _) => answer.TrySetResult(true);
        icon.MouseClick += (_, click) =>
        {
            if (click.Button == MouseButtons.Left)
            {
                answer.TrySetResult(true);
            }
        };
        icon.ShowBalloonTip(0, title, text, ToolTipIcon.None);

        try
        {
            return await answer.Task.WaitAsync(LongestWait, cancellation);
        }
        catch (TimeoutException)
        {
            return false;
        }
    }

    private static Icon LoadIcon()
    {
        var address = new Uri("/Tertemiz;component/Assets/tertemiz.ico", UriKind.Relative);
        using Stream file = System.Windows.Application.GetResourceStream(address).Stream;
        return new Icon(file, SystemInformation.SmallIconSize);
    }

    private enum NotificationState
    {
        NotPresent = 1,
        Busy = 2,
        FullScreenGame = 3,
        Presentation = 4,
    }

    private struct LastInput
    {
        public int Size;
        public uint Time;
    }

    [LibraryImport("shell32.dll")]
    private static partial int SHQueryUserNotificationState(out NotificationState state);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetLastInputInfo(ref LastInput last);
}
