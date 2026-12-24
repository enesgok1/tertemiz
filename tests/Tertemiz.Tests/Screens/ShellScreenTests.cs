using System.Windows.Controls;
using Tertemiz.App.Controls;
using Tertemiz.App.Pages;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Screens;

[Collection(UiTests.Name)]
public sealed class ShellScreenTests(Ui ui)
{
    private readonly FakeComputer _computer = new();

    [Fact]
    public Task Seçili_öğe_Ctrl_ile_tıklansa_da_seçili_kalır() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        shell.Open(PageKind.LargeFiles);
        await window.SettleAsync();
        foreach (ChoiceList list in window.Visible<ChoiceList>())
        {
            object selected = list.SelectedItem;
            var item = (ListBoxItem)list.ItemContainerGenerator.ContainerFromItem(selected);

            // Ctrl ile tıklamanın listede yaptığı budur.
            item.IsSelected = false;
            await window.SettleAsync();
            Assert.True(item.IsSelected);
            Assert.Same(selected, list.SelectedItem);
        }

        Assert.Equal(PageKind.LargeFiles, shell.Current.Kind);
        Assert.Equal(500L << 20, ((LargeFilesPageModel)shell.Current).Minimum.Value);
    });
}
