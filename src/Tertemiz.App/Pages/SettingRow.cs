using Tertemiz.App.Mvvm;

namespace Tertemiz.App.Pages;

/// <summary>Bir ayar: adı, neyi değiştirdiği ve seçenekleri.</summary>
/// <param name="Options">Değeri her ayarda başka türde olan bir <see cref="Choices{T}"/>.</param>
public sealed record SettingRow(string Title, string? Description, object Options);
