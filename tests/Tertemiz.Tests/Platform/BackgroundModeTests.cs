using System.Diagnostics;
using System.Numerics;
using Tertemiz.Core.Platform;

namespace Tertemiz.Tests.Platform;

public sealed class BackgroundModeTests
{
    [Fact]
    public void Oncelik_duser_bitince_geri_gelir()
    {
        (ProcessPriorityClass, nint) before = Read();
        using (var mode = new BackgroundMode())
        {
            (ProcessPriorityClass priority, nint processors) = Read();
            Assert.Equal(ProcessPriorityClass.Idle, priority);
            Assert.InRange(BitOperations.PopCount((ulong)processors), 1, 2);

            // Pencere açılınca erkenden kapatılır; ikinci kez kapatmak bir şey değiştirmez.
            mode.Dispose();
            Assert.Equal(before, Read());
        }

        Assert.Equal(before, Read());
    }

    [Theory]
    [InlineData(0b1111_1111, 0b1100_0000)]
    [InlineData(0b0101_0101, 0b0101_0000)]
    [InlineData(0b0000_0001, 0b0000_0001)]
    [InlineData(-1L, 0b11L << 62)]
    public void Sondaki_iki_cekirdek_secilir(long processors, long expected) =>
        Assert.Equal((nint)expected, BackgroundMode.LastOf((nint)processors));

    private static (ProcessPriorityClass, nint) Read()
    {
        using Process self = Process.GetCurrentProcess();
        return (self.PriorityClass, self.ProcessorAffinity);
    }
}
