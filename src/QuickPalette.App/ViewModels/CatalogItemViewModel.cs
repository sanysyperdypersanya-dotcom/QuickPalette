using QuickPalette.Core.Catalog;
using QuickPalette.Core.Discovery;

namespace QuickPalette.App.ViewModels;

/// <summary>A row in the catalog list. The enabled checkbox edits the backing item through the page.</summary>
public sealed class CatalogItemViewModel : ObservableObject
{
    private readonly CatalogManagementViewModel _owner;

    internal CatalogItemViewModel(CatalogItem item, CatalogManagementViewModel owner)
    {
        Item = item;
        _owner = owner;
    }

    public CatalogItem Item { get; }

    public string Name => Item.Name;

    public string KindLabel => KindText(Item.Kind);

    public string SourceLabel => CatalogSources.IsDiscovered(Item.Source) ? "скан" : "вручну";

    public bool Enabled
    {
        get => Item.Enabled;
        set => _owner.ChangeEnabled(this, value);
    }

    internal void Refresh()
    {
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(KindLabel));
        OnPropertyChanged(nameof(SourceLabel));
        OnPropertyChanged(nameof(Enabled));
    }

    internal static string KindText(ItemKind kind) => kind switch
    {
        ItemKind.App => "Програма",
        ItemKind.Project => "Проєкт",
        ItemKind.Folder => "Папка",
        ItemKind.Script => "Скрипт",
        ItemKind.File => "Файл",
        _ => kind.ToString(),
    };
}
