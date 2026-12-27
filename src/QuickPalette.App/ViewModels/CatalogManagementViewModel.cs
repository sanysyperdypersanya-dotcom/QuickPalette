using System.Collections.ObjectModel;
using QuickPalette.Core.Catalog;
using QuickPalette.Core.Discovery;
using QuickPalette.Core.Localization;

namespace QuickPalette.App.ViewModels;

/// <summary>Catalog tab: list rows, add/edit form, validation, deletion and per-item enable toggles.</summary>
public sealed class CatalogManagementViewModel : ObservableObject
{
    private readonly Func<Catalog, string?> _saveCatalog;
    private Catalog _catalog;

    private CatalogItemViewModel? _selected;
    private bool _isNew;
    private string? _errorMessage;

    private string _name = string.Empty;
    private ItemKind _kind = ItemKind.App;
    private string _target = string.Empty;
    private string _arguments = string.Empty;
    private string _workingDirectory = string.Empty;
    private string _aliasesText = string.Empty;
    private string _keywordsText = string.Empty;
    private ProjectOpenerKind _openerKind = ProjectOpenerKind.Explorer;
    private string _customTemplate = string.Empty;
    private bool _runInConsole = true;

    public CatalogManagementViewModel(Catalog catalog, Func<Catalog, string?> saveCatalog)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _catalog.Items ??= [];
        _saveCatalog = saveCatalog ?? throw new ArgumentNullException(nameof(saveCatalog));
        Items = BuildRows();
    }

    public ObservableCollection<CatalogItemViewModel> Items { get; private set; }

    public IReadOnlyList<OptionItem<ItemKind>> KindOptions =>
    [
        new(ItemKind.App, L10n.T("Програма", "App")),
        new(ItemKind.Project, L10n.T("Проєкт", "Project")),
        new(ItemKind.Folder, L10n.T("Папка", "Folder")),
        new(ItemKind.Script, L10n.T("Скрипт", "Script")),
        new(ItemKind.File, L10n.T("Файл", "File")),
    ];

    public IReadOnlyList<OptionItem<ProjectOpenerKind>> OpenerOptions =>
    [
        new(ProjectOpenerKind.Explorer, L10n.T("Провідник", "File Explorer")),
        new(ProjectOpenerKind.VsCode, "VS Code"),
        new(ProjectOpenerKind.WindowsTerminal, "Windows Terminal"),
        new(ProjectOpenerKind.Custom, L10n.T("Власна команда", "Custom command")),
    ];

    public string ItemsCountText => L10n.F("Елементів: {0}", "Items: {0}", Items.Count);

    public CatalogItemViewModel? Selected
    {
        get => _selected;
        set
        {
            if (ReferenceEquals(_selected, value))
            {
                return;
            }

            _selected = value;
            OnPropertyChanged();
            if (value is not null)
            {
                _isNew = false;
                LoadFrom(value.Item);
            }
            else if (!_isNew)
            {
                ResetEditor();
            }

            NotifyEditorState();
        }
    }

    public bool IsEditorActive => _selected is not null || _isNew;

    public bool IsExisting => _selected is not null;

    public bool CanDelete => _selected is not null;

    public bool IsProject => _kind == ItemKind.Project;

    public bool IsScript => _kind == ItemKind.Script;

    public bool IsCustomOpener => _openerKind == ProjectOpenerKind.Custom;

    public string SourceText => _selected is null
        ? (_isNew
            ? L10n.T("Новий елемент (вручну)", "New item (manual)")
            : L10n.T("Виберіть елемент або створіть новий", "Select an item or create a new one"))
        : CatalogSources.IsDiscovered(_selected.Item.Source)
            ? L10n.T("Знайдено сканером; після збереження стане ручним",
                "Found by scanner; saving converts it to a manual item")
            : L10n.T("Ручний елемент", "Manual item");

    public string? ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (!string.Equals(_errorMessage, value, StringComparison.Ordinal))
            {
                _errorMessage = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasError));
            }
        }
    }

    public bool HasError => !string.IsNullOrWhiteSpace(_errorMessage);

    public string Name
    {
        get => _name;
        set => SetProperty(ref _name, value ?? string.Empty);
    }

    public ItemKind Kind
    {
        get => _kind;
        set
        {
            if (SetProperty(ref _kind, value))
            {
                OnPropertyChanged(nameof(IsProject));
                OnPropertyChanged(nameof(IsScript));
            }
        }
    }

    public string Target
    {
        get => _target;
        set => SetProperty(ref _target, value ?? string.Empty);
    }

    public string Arguments
    {
        get => _arguments;
        set => SetProperty(ref _arguments, value ?? string.Empty);
    }

    public string WorkingDirectory
    {
        get => _workingDirectory;
        set => SetProperty(ref _workingDirectory, value ?? string.Empty);
    }

    public string AliasesText
    {
        get => _aliasesText;
        set => SetProperty(ref _aliasesText, value ?? string.Empty);
    }

    public string KeywordsText
    {
        get => _keywordsText;
        set => SetProperty(ref _keywordsText, value ?? string.Empty);
    }

    public ProjectOpenerKind OpenerKind
    {
        get => _openerKind;
        set
        {
            if (SetProperty(ref _openerKind, value))
            {
                OnPropertyChanged(nameof(IsCustomOpener));
            }
        }
    }

    public string CustomTemplate
    {
        get => _customTemplate;
        set => SetProperty(ref _customTemplate, value ?? string.Empty);
    }

    public bool RunInConsole
    {
        get => _runInConsole;
        set => SetProperty(ref _runInConsole, value);
    }

    public void NewItem()
    {
        ErrorMessage = null;
        _isNew = true;

        if (_selected is not null)
        {
            _selected = null;
            OnPropertyChanged(nameof(Selected));
        }

        ResetEditor();
        NotifyEditorState();
    }

    public bool Save()
    {
        ErrorMessage = null;

        if (_selected is null && !_isNew)
        {
            ErrorMessage = L10n.T("Виберіть елемент або створіть новий.", "Select an item or create a new one.");
            return false;
        }

        var validationError = CatalogValidation.ValidateName(Name)
                              ?? CatalogValidation.ValidateTarget(Kind, Target)
                              ?? CatalogValidation.ValidateWorkingDirectory(WorkingDirectory);
        if (validationError is not null)
        {
            ErrorMessage = validationError;
            return false;
        }

        var opener = Kind == ItemKind.Project
            ? new ProjectOpener(OpenerKind, OpenerKind == ProjectOpenerKind.Custom ? CustomTemplate.Trim() : null)
            : null;
        validationError = CatalogValidation.ValidateOpener(opener);
        if (validationError is not null)
        {
            ErrorMessage = validationError;
            return false;
        }

        var existing = _selected?.Item;
        var updated = BuildItem(existing, opener);

        if (existing is null)
        {
            _catalog.Items.Add(updated);
            var saveError = SaveCatalog();
            if (saveError is not null)
            {
                _catalog.Items.Remove(updated);
                ErrorMessage = saveError;
                return false;
            }

            Reload(updated.Id);
            return true;
        }

        var index = _catalog.Items.IndexOf(existing);
        if (index < 0)
        {
            ErrorMessage = L10n.T("Елемент більше не існує в каталозі.", "The item no longer exists in the catalog.");
            return false;
        }

        _catalog.Items[index] = updated;
        var error = SaveCatalog();
        if (error is not null)
        {
            _catalog.Items[index] = existing;
            ErrorMessage = error;
            return false;
        }

        Reload(updated.Id);
        return true;
    }

    public bool Delete() => Delete(_selected);

    public bool Delete(CatalogItemViewModel? row)
    {
        ErrorMessage = null;
        if (row is null)
        {
            ErrorMessage = L10n.T("Виберіть елемент для видалення.", "Select an item to delete.");
            return false;
        }

        var index = _catalog.Items.IndexOf(row.Item);
        if (index < 0)
        {
            return false;
        }

        _catalog.Items.RemoveAt(index);
        var error = SaveCatalog();
        if (error is not null)
        {
            _catalog.Items.Insert(index, row.Item);
            ErrorMessage = error;
            return false;
        }

        var wasSelected = ReferenceEquals(_selected, row);
        Items.Remove(row);
        OnPropertyChanged(nameof(ItemsCountText));
        if (wasSelected)
        {
            _selected = null;
            _isNew = false;
            OnPropertyChanged(nameof(Selected));
            ResetEditor();
            NotifyEditorState();
        }

        return true;
    }

    /// <summary>Reloads rows after a background rescan replaced the catalog contents.</summary>
    public void ReplaceCatalog(Catalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var selectedId = _selected?.Item.Id;
        _catalog = catalog;
        _catalog.Items ??= [];
        Items = BuildRows();
        OnPropertyChanged(nameof(Items));
        OnPropertyChanged(nameof(ItemsCountText));
        Selected = selectedId is null
            ? null
            : Items.FirstOrDefault(i => string.Equals(i.Item.Id, selectedId, StringComparison.OrdinalIgnoreCase));
    }

    internal void ChangeEnabled(CatalogItemViewModel row, bool enabled)
    {
        if (row.Item.Enabled == enabled)
        {
            return;
        }

        ErrorMessage = null;
        var oldValue = row.Item.Enabled;
        row.Item.Enabled = enabled;
        var error = SaveCatalog();
        if (error is not null)
        {
            row.Item.Enabled = oldValue;
            row.Refresh();
            ErrorMessage = error;
            return;
        }

        row.Refresh();
    }

    private CatalogItem BuildItem(CatalogItem? existing, ProjectOpener? opener)
    {
        var isNew = existing is null;
        var id = isNew ? $"manual:{Guid.NewGuid():N}" : existing!.Id;
        var source = isNew || CatalogSources.IsDiscovered(existing!.Source) || string.IsNullOrWhiteSpace(existing.Source)
            ? CatalogSources.Manual
            : existing.Source;

        return new CatalogItem
        {
            Id = id,
            Kind = Kind,
            Name = Name.Trim(),
            Aliases = CatalogText.ParseList(AliasesText),
            Keywords = CatalogText.ParseList(KeywordsText),
            Target = Target.Trim(),
            Arguments = Arguments.Trim(),
            WorkingDirectory = string.IsNullOrWhiteSpace(WorkingDirectory) ? null : WorkingDirectory.Trim(),
            Opener = opener,
            RunInConsole = Kind == ItemKind.Script ? RunInConsole : true,
            Source = source,
            Enabled = existing?.Enabled ?? true,
            IconPath = existing?.IconPath,
        };
    }

    private string? SaveCatalog()
    {
        try
        {
            return _saveCatalog(_catalog);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return L10n.F("Не вдалося зберегти каталог: {0}", "Could not save the catalog: {0}", ex.Message);
        }
    }

    private void Reload(string? selectedId)
    {
        Items = BuildRows();
        OnPropertyChanged(nameof(Items));
        OnPropertyChanged(nameof(ItemsCountText));
        ErrorMessage = null;
        Selected = selectedId is null
            ? null
            : Items.FirstOrDefault(i => string.Equals(i.Item.Id, selectedId, StringComparison.OrdinalIgnoreCase));
    }

    private ObservableCollection<CatalogItemViewModel> BuildRows() =>
        new(_catalog.Items
            .Where(item => item is not null)
            .Select(item => new CatalogItemViewModel(item, this)));

    private void LoadFrom(CatalogItem item)
    {
        _name = item.Name ?? string.Empty;
        _kind = item.Kind;
        _target = item.Target ?? string.Empty;
        _arguments = item.Arguments ?? string.Empty;
        _workingDirectory = item.WorkingDirectory ?? string.Empty;
        _aliasesText = CatalogText.FormatList(item.Aliases);
        _keywordsText = CatalogText.FormatList(item.Keywords);
        _openerKind = item.Opener?.Kind ?? ProjectOpenerKind.Explorer;
        _customTemplate = item.Opener?.CustomTemplate ?? string.Empty;
        _runInConsole = item.RunInConsole;
        NotifyEditor();
    }

    private void ResetEditor()
    {
        _name = string.Empty;
        _kind = ItemKind.App;
        _target = string.Empty;
        _arguments = string.Empty;
        _workingDirectory = string.Empty;
        _aliasesText = string.Empty;
        _keywordsText = string.Empty;
        _openerKind = ProjectOpenerKind.Explorer;
        _customTemplate = string.Empty;
        _runInConsole = true;
        NotifyEditor();
    }

    private void NotifyEditor()
    {
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Kind));
        OnPropertyChanged(nameof(Target));
        OnPropertyChanged(nameof(Arguments));
        OnPropertyChanged(nameof(WorkingDirectory));
        OnPropertyChanged(nameof(AliasesText));
        OnPropertyChanged(nameof(KeywordsText));
        OnPropertyChanged(nameof(OpenerKind));
        OnPropertyChanged(nameof(CustomTemplate));
        OnPropertyChanged(nameof(RunInConsole));
        OnPropertyChanged(nameof(IsProject));
        OnPropertyChanged(nameof(IsScript));
        OnPropertyChanged(nameof(IsCustomOpener));
        OnPropertyChanged(nameof(SourceText));
    }

    /// <summary>Re-raises localized choices and row labels after the UI language changes.</summary>
    public void RefreshLocalization()
    {
        OnPropertyChanged(nameof(KindOptions));
        OnPropertyChanged(nameof(OpenerOptions));
        OnPropertyChanged(nameof(SourceText));
        OnPropertyChanged(nameof(ItemsCountText));
        foreach (var row in Items)
        {
            row.Refresh();
        }
    }

    private void NotifyEditorState()
    {
        OnPropertyChanged(nameof(IsEditorActive));
        OnPropertyChanged(nameof(IsExisting));
        OnPropertyChanged(nameof(CanDelete));
        OnPropertyChanged(nameof(SourceText));
    }
}
