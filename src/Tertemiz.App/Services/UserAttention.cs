using System.Runtime.InteropServices;

namespace Tertemiz.App.Services;

/// <summary>Kullanıcının o an ne durumda olduğunu Windows'a sorar.</summary>
internal static partial class UserAttention
{
    /// <summary>Fareye ya da klavyeye bundan uzun süredir dokunulmadıysa kullanıcı bilgisayar başında sayılmaz.</summary>
    private static readonly TimeSpan AwayAfter = TimeSpan.FromMinutes(2);

    public static Attention Read()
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
