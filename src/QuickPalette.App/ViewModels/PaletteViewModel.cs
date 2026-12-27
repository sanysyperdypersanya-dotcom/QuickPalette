using QuickPalette.Core.Catalog;
using QuickPalette.Core.Launching;
using QuickPalette.Core.Localization;
using QuickPalette.Core.Search;
using QuickPalette.Core.Settings;
using QuickPalette.Core.Usage;

namespace QuickPalette.App.ViewModels;

/// <summary>Presentation state for the palette: query, ranked rows, selection, empty and error states.</summary>
public sealed class PaletteViewModel : ObservableObject
{
    private const int MaxResults = 9;

    private readonly SearchEngine _search;
    private readonly ILauncher _launcher;
    private readonly Func<DateTimeOffset> _clock;

    private IReadOnlyList<CatalogItem> _items;
    private UsageData _usage;
    private AppSettings _settings;

    private string _query = string.Empty;
    private IReadOnlyList<PaletteRow> _results = [];
    private PaletteRow? _selectedResult;
    private string? _errorMessage;

    public PaletteViewModel(
        SearchEngine search,
        ILauncher launcher,
        IReadOnlyList<CatalogItem> items,
        UsageData usage,
        AppSettings settings,
        Func<DateTimeOffset>? clock = null)
    {
        _search = search ?? throw new ArgumentNullException(nameof(search));
        _launcher = launcher ?? throw new ArgumentNullException(nameof(launcher));
        _items = items ?? throw new ArgumentNullException(nameof(items));
        _usage = usage ?? throw new ArgumentNullException(nameof(usage));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _clock = clock ?? (() => DateTimeOffset.UtcNow);

        Refresh();
    }

    public string Query
    {
        get => _query;
        set
        {
            var changed = SetProperty(ref _query, value ?? string.Empty);
            var hadError = _errorMessage is not null;
            ClearError();
            if (changed || hadError)
            {
                Refresh();
            }
        }
    }

    public IReadOnlyList<PaletteRow> Results
    {
        get => _results;
        private set
        {
            _results = value;
            OnPropertyChanged();
        }
    }

    public PaletteRow? SelectedResult
    {
        get => _selectedResult;
        private set
        {
            if (!ReferenceEquals(_selectedResult, value))
            {
                _selectedResult = value;
                OnPropertyChanged();
            }
        }
    }

    public bool ShowEmptyState => Results.Count == 0;

    public string EmptyMessage
    {
        get
        {
            if (!ShowEmptyState)
            {
                return string.Empty;
            }

            if (_items.All(item => item is null || !item.Enabled || string.IsNullOrWhiteSpace(item.Name)))
            {
                return L10n.T(
                    "Каталог порожній. Додайте програми, проєкти чи скрипти в керуванні (Ctrl+,).",
                    "Catalog is empty. Add apps, projects, or scripts in Manager (Ctrl+,).");
            }

            return L10n.T(
                "Нічого не знайдено. Спробуйте інший запит, перевірте написання або введіть латиницею.",
                "Nothing found. Try another query, check the spelling, or type in Latin letters.");
        }
    }

    public bool HasError => !string.IsNullOrWhiteSpace(_errorMessage);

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

    public void UpdateData(IReadOnlyList<CatalogItem> items, UsageData usage, AppSettings settings)
    {
        _items = items ?? throw new ArgumentNullException(nameof(items));
        _usage = usage ?? throw new ArgumentNullException(nameof(usage));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        ClearError();
        Refresh();
    }

    /// <summary>Selects a row chosen by mouse. Ignores rows that are not part of the current results.</summary>
    public void Select(PaletteRow row)
    {
        if (row is null || !Results.Contains(row) || ReferenceEquals(_selectedResult, row))
        {
            return;
        }

        SelectedResult = row;
    }

    public void ClearError()
    {
        ErrorMessage = null;
    }

    public void MoveSelection(int delta)
    {
        if (Results.Count == 0)
        {
            SelectedResult = null;
            return;
        }

        var current = 0;
        if (SelectedResult is not null)
        {
            for (var i = 0; i < Results.Count; i++)
            {
                if (ReferenceEquals(Results[i], SelectedResult))
                {
                    current = i;
                    break;
                }
            }
        }

        var next = Math.Clamp(current + delta, 0, Results.Count - 1);
        SelectedResult = Results[next];
    }

    /// <summary>Selects and launches a row clicked or pressed by the user; stale rows are ignored.</summary>
    public bool ExecuteRow(PaletteRow? row)
    {
        if (row is null || !Results.Contains(row))
        {
            return false;
        }

        SelectedResult = row;
        return ExecuteSelected();
    }

    public bool ExecuteSelected()
    {
        var row = SelectedResult;
        if (row is null)
        {
            return false;
        }

        LaunchResult result;
        if (row.IsWeb)
        {
            if (!_settings.WebSearch.Enabled)
            {
                ErrorMessage = L10n.T("Пошук в інтернеті вимкнено в налаштуваннях.",
                    "Web search is disabled in settings.");
                return false;
            }

            result = _launcher.OpenWebSearch(row.WebQuery!, _settings.WebSearch);
        }
        else
        {
            if (row.Item is null)
            {
                return false;
            }

            result = _launcher.Launch(row.Item);
        }

        if (!result.Success)
        {
            ErrorMessage = string.IsNullOrWhiteSpace(result.Error)
                ? L10n.T("Не вдалося виконати дію.", "Could not complete the action.")
                : result.Error;
            return false;
        }

        ClearError();
        return true;
    }

    private void Refresh()
    {
        var trimmed = _query.Trim();
        var matches = _search.Search(_items, _query, _usage, MaxResults, _clock());
        var rows = new List<PaletteRow>(matches.Count + 1);

        foreach (var match in matches)
        {
            rows.Add(PaletteRow.FromResult(new SearchResultView(match.Item, match.MatchedIndices)));
        }

        if (trimmed.Length > 0 && _settings.WebSearch.Enabled)
        {
            // Appended below local results; it is first (and selected) only when there are no local matches.
            rows.Add(PaletteRow.ForWeb(trimmed, _settings.WebSearch));
        }

        Results = rows;
        SelectedResult = rows.Count > 0 ? rows[0] : null;

        OnPropertyChanged(nameof(ShowEmptyState));
        OnPropertyChanged(nameof(EmptyMessage));
    }
}
