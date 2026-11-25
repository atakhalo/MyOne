using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using MyOne.Core.Models;
using MyOne.Desktop.Services;

namespace MyOne.Desktop.ViewModels;

/// <summary>左侧导航中的条目组。</summary>
public sealed partial class GroupViewModel : ObservableObject
{
    public GroupViewModel(ItemGroup model)
    {
        Model = model;
    }

    public ItemGroup Model { get; }

    public string Id => Model.Id;

    public string Name => string.IsNullOrWhiteSpace(Model.Name) ? "未命名组" : Model.Name;

    public int ItemCount => Model.Entries.Count(entry => !entry.IsPlaceholder);

    public string CountText => ItemCount.ToString();

    public Geometry? IconGeometry => BuiltinIcons.Get(Model.Icon ?? "grid");

    [ObservableProperty]
    private bool _isDropTarget;

    public void RefreshCount() => OnPropertyChanged(nameof(ItemCount));
}
