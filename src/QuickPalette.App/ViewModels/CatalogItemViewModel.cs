using QuickPalette.Core.Catalog;
using QuickPalette.Core.Discovery;
using QuickPalette.Core.Localization;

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

    public string SourceLabel => CatalogSources.IsDiscovered(Item.Source)
        ? L10n.T("скан", "scanned")
        : L10n.T("вручну", "manual");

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
        ItemKind.App => L10n.T("Програма", "App"),
        ItemKind.Project => L10n.T("Проєкт", "Project"),
        ItemKind.Folder => L10n.T("Папка", "Folder"),
        ItemKind.Script => L10n.T("Скрипт", "Script"),
        ItemKind.File => L10n.T("Файл", "File"),
        _ => kind.ToString(),
    };
}
