using System.Security.Principal;
using Microsoft.Win32.SafeHandles;
using Tertemiz.App.Services;
using Tertemiz.SmokeTest;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Launch;

public sealed class SingleInstanceTests
{
    private readonly string _name = $"TertemizTest-{Guid.NewGuid():N}";

    [Fact]
    public void Ikinci_kopya_acilmaz_ilkine_haber_verir()
    {
        using var isTold = new ManualResetEventSlim();
        using SingleInstance? first = SingleInstance.TryStart(_name, notifyFirst: true);
        Assert.NotNull(first);
        first.Listen(isTold.Set);

        Assert.Null(SingleInstance.TryStart(_name, notifyFirst: true));

        Assert.True(isTold.Wait(TimeSpan.FromSeconds(10)));
    }

    [AdminFact]
    public void Yonetici_olarak_acik_kopyaya_yonetici_olmayan_ikincisi_de_haber_verir()
    {
        using SafeAccessTokenHandle admin = ElevatedUser.CreateToken();
        using SafeAccessTokenHandle user = NormalUser.CreateToken();
        using var isTold = new ManualResetEventSlim();
        using SingleInstance? first = WindowsIdentity.RunImpersonated(admin, () => SingleInstance.TryStart(_name, notifyFirst: true));
        Assert.NotNull(first);
        first.Listen(isTold.Set);

        Assert.Null(WindowsIdentity.RunImpersonated(user, () => SingleInstance.TryStart(_name, notifyFirst: true)));

        Assert.True(isTold.Wait(TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public void Ilk_kopya_daha_dinlemeye_baslamadan_gelen_haber_kaybolmaz()
    {
        using var isTold = new ManualResetEventSlim();
        using SingleInstance? first = SingleInstance.TryStart(_name, notifyFirst: true);
        Assert.Null(SingleInstance.TryStart(_name, notifyFirst: true));

        first?.Listen(isTold.Set);

        Assert.True(isTold.Wait(TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public void Hatirlatma_acik_pencereyi_one_getirmez()
    {
        using SingleInstance? first = SingleInstance.TryStart(_name, notifyFirst: true);

        Assert.Null(SingleInstance.TryStart(_name, notifyFirst: false));

        using EventWaitHandle signal = EventWaitHandle.OpenExisting(@"Local\" + _name);
        Assert.False(signal.WaitOne(0));
    }

    [Fact]
    public void Kapanan_kopyanin_yerine_yenisi_acilir()
    {
        SingleInstance.TryStart(_name, notifyFirst: true)?.Dispose();

        using SingleInstance? next = SingleInstance.TryStart(_name, notifyFirst: true);

        Assert.NotNull(next);
    }
}
