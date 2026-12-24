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

    /// <summary>Kendiliğinden hiç çalışmayan, testin kendi açıp kendi sildiği bir görev.</summary>
    [Fact]
    public void Görev_oluşturulur_okunur_silinir()
    {
        string path = @"\TertemizTest-" + Guid.NewGuid().ToString("N")[..12];
        try
        {
            Assert.False(ScheduledTasks.Exists(path));
            Assert.True(ScheduledTasks.Create(path, Xml("", @"<Exec><Command>C:\yok\yok.exe</Command></Exec>")));
            Assert.True(ScheduledTasks.Exists(path));
            Assert.False(ScheduledTasks.Create(path, Xml("", @"<Exec><Command>C:\başka.exe</Command></Exec>")));

            string xml = ScheduledTasks.ReadXml(path)!;
            Assert.Equal(@"C:\yok\yok.exe", ScheduledTasks.Parse(path, xml, enabled: true).Command);

            Assert.True(ScheduledTasks.SetEnabled(path, enabled: false));
            Assert.False(ScheduledTasks.List().Single(task => task.Path == path).Enabled);

            Assert.True(ScheduledTasks.Delete(path));
            Assert.False(ScheduledTasks.Exists(path));
            Assert.Null(ScheduledTasks.ReadXml(path));

            // Silinenin tanımı geri getirilebilir olmalı.
            Assert.True(ScheduledTasks.Create(path, xml));

            Assert.True(ScheduledTasks.Create(path, Xml("", @"<Exec><Command>C:\yeni\yeni.exe</Command></Exec>"), replace: true));
            Assert.Equal(@"C:\yeni\yeni.exe", ScheduledTasks.Parse(path, ScheduledTasks.ReadXml(path)!, enabled: true).Command);

            // Yeni tanım bozuksa eskisi yerinde kalır.
            Assert.False(ScheduledTasks.Create(path, "bozuk", replace: true));
            Assert.Equal(@"C:\yeni\yeni.exe", ScheduledTasks.Parse(path, ScheduledTasks.ReadXml(path)!, enabled: true).Command);
        }
        finally
        {
            Assert.True(ScheduledTasks.Delete(path));
        }
    }

    /// <summary>Liste alınırken silinen ya da okunamayan bir görev, kalanları listeden düşürmemeli.</summary>
    [Fact]
    public void Okunamayan_görev_ve_klasör_ötekileri_gizlemez()
    {
        var root = new FakeFolder(
            @"\",
            [new(@"\silinmiş", null), new(@"\a", "<Task/>")],
            [
                new(@"\Kapalı", null, []),
                new(@"\Microsoft", [new(@"\Microsoft\b", "<Task/>")], []),
                new(@"\Açık", [new(@"\Açık\c", "<Task/>")], []),
            ]);

        var tasks = new List<ScheduledTask>();
        ScheduledTasks.Collect(root, tasks);

        Assert.Equal([@"\a", @"\Açık\c"], tasks.Select(task => task.Path));
    }

    /// <summary>Görev Zamanlayıcı'nın klasör nesnesinin yerine geçer. Görevleri null ise okunamaz.</summary>
    public sealed class FakeFolder(string path, FakeTask[]? tasks, FakeFolder[] folders)
    {
        public string Path => path;

        public FakeTask[] GetTasks(int flags) => tasks ?? throw new UnauthorizedAccessException($"{path} {flags}");

        public FakeFolder[] GetFolders(int flags) => flags == 0 ? folders : [];
    }

    /// <summary>Tanımı null ise görev silinmiş demektir.</summary>
    public sealed class FakeTask(string path, string? xml)
    {
        public string Path => path;

        public string Xml => xml ?? throw new FileNotFoundException(path);

        public bool Enabled => xml is not null;
    }

    [Fact]
    public void Bozuk_tanımda_ad_ve_durum_korunur()
    {
        ScheduledTask task = ScheduledTasks.Parse(@"\bozuk", "<Task", enabled: false);

        Assert.Equal("bozuk", task.Name);
        Assert.Null(task.Command);
        Assert.False(task.Enabled);
    }
}
