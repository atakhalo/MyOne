using System.Collections.ObjectModel;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MyOne.Core.Models;
using MyOne.Desktop.Services;

namespace MyOne.Desktop.ViewModels;

/// <summary>条目的界面投影：图标、子条目、运行状态。</summary>
public sealed partial class ItemViewModel : ObservableObject
{
    private readonly MainWindowViewModel _owner;
    private Geometry? _iconGeometry;
    private Bitmap? _iconBitmap;

    public ItemViewModel(Item model, MainWindowViewModel owner)
    {
        Model = model;
        _owner = owner;
    }

    public Item Model { get; }

    public string Id => Model.Id;

    public string Title => string.IsNullOrWhiteSpace(Model.Title) ? "未命名" : Model.Title;

    public string? Note => Model.Note;

    public string TagsText => string.Join(" · ", Model.Tags);

    public bool HasTags => Model.Tags.Count > 0;

    public string TypeLabel => Model.Action.Type switch
    {
        ActionType.Executable => "程序",
        ActionType.Script => "脚本",
        ActionType.File => "文件",
        ActionType.Folder => "文件夹",
        ActionType.FolderSet => "文件夹合集",
        ActionType.Command => "命令",
        ActionType.CommandSet => "命令合集",
        ActionType.Url => "网址",
        _ => "未知"
    };

    /// <summary>卡片底部说明：运行状态优先，否则显示动作类型。</summary>
    public string Caption => string.IsNullOrWhiteSpace(StatusText) ? TypeLabel : StatusText;

    public Geometry? IconGeometry
    {
        get => _iconGeometry;
        private set => SetProperty(ref _iconGeometry, value);
    }

    public Bitmap? IconBitmap
    {
        get => _iconBitmap;
        private set
        {
            if (SetProperty(ref _iconBitmap, value))
            {
                OnPropertyChanged(nameof(HasIconBitmap));
            }
        }
    }

    public bool HasIconBitmap => _iconBitmap is not null;

    public ObservableCollection<ItemViewModel> Children { get; } = [];

    public bool HasChildren => Children.Count > 0;

    [ObservableProperty]
    private bool _isRunning;

    [ObservableProperty]
    private bool _isFailed;

    [ObservableProperty]
    private string? _statusText;

    partial void OnStatusTextChanged(string? value) => OnPropertyChanged(nameof(Caption));

    public void LoadIcon()
    {
        Bitmap? bitmap = null;

        if (!string.IsNullOrWhiteSpace(Model.IconPath))
        {
            bitmap = IconService.TryLoadCustom(Model.IconPath);
        }

        if (bitmap is null &&
            Model.Action.Type is ActionType.Executable or ActionType.File &&
            !string.IsNullOrWhiteSpace(Model.Action.Target))
        {
            bitmap = IconService.TryExtractAssociated(Model.Action.Target);
        }

        IconBitmap = bitmap;
        IconGeometry = bitmap is null
            ? BuiltinIcons.Get(Model.BuiltinIcon ?? BuiltinIcons.ForAction(Model.Action.Type))
            : null;
    }

    public void LoadChildren()
    {
        Children.Clear();

        foreach (var child in _owner.GetChildItems(Model.Id))
        {
            var viewModel = _owner.CreateItemViewModel(child);
            viewModel.LoadIcon();
            viewModel.LoadChildren();
            Children.Add(viewModel);
        }

        OnPropertyChanged(nameof(HasChildren));
    }

    [RelayCommand]
    private Task RunAsync() => _owner.RunItemAsync(this);

    [RelayCommand]
    private void Edit() => _owner.EditItem(this);

    [RelayCommand]
    private void Delete() => _owner.DeleteItem(this);

    [RelayCommand]
    private void AddChild() => _owner.AddChildItem(this);

    [RelayCommand]
    private void MoveUp() => _owner.MoveItem(this, -1);

    [RelayCommand]
    private void MoveDown() => _owner.MoveItem(this, 1);
}
