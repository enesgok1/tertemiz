using Tertemiz.Core.Platform;

namespace Tertemiz.Tests.Platform;

public sealed class ScheduledTasksTests
{
    private static string Xml(string triggers, string actions) => $"""
        <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
          <RegistrationInfo><Author>Örnek</Author></RegistrationInfo>
          <Triggers>{triggers}</Triggers>
          <Actions Context="Author">{actions}</Actions>
        </Task>
        """;

    [Fact]
    public void Açılışta_çalışan_görev_çözülür()
    {
        ScheduledTask task = ScheduledTasks.Parse(
            @"\Klasör\Güncelleyici",
            Xml("<LogonTrigger><Enabled>true</Enabled></LogonTrigger>",
                @"<Exec><Command>C:\a\b.exe</Command><Arguments>/sessiz</Arguments></Exec>"),
            enabled: true);

        Assert.Equal(new ScheduledTask(@"\Klasör\Güncelleyici", @"C:\a\b.exe", "/sessiz", true, true, "Örnek"), task);
        Assert.Equal("Güncelleyici", task.Name);
    }

    [Theory]
    [InlineData("<LogonTrigger><Enabled>false</Enabled></LogonTrigger>")]
    [InlineData("<CalendarTrigger><Enabled>true</Enabled></CalendarTrigger>")]
    [InlineData("")]
    public void Açılışla_ilgisi_olmayan_görev_açılış_sayılmaz(string triggers) =>
        Assert.False(ScheduledTasks.Parse(@"\a", Xml(triggers, ""), enabled: true).StartsAtLogon);

    [Fact]
    public void Bozuk_tanımda_ad_ve_durum_korunur()
    {
        ScheduledTask task = ScheduledTasks.Parse(@"\bozuk", "<Task", enabled: false);

        Assert.Equal("bozuk", task.Name);
        Assert.Null(task.Command);
        Assert.False(task.Enabled);
    }
}
