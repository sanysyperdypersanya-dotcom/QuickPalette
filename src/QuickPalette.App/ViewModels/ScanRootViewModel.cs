using QuickPalette.Core.Catalog;

namespace QuickPalette.App.ViewModels;

/// <summary>Editable copy of one scan root in the Sources tab.</summary>
public sealed class ScanRootViewModel : ObservableObject
{
    private string _path = string.Empty;
    private string _depthText = "3";
    private ProjectOpenerKind _openerKind = ProjectOpenerKind.Explorer;
    private string _customTemplate = string.Empty;

    public IReadOnlyList<OptionItem<ProjectOpenerKind>> OpenerOptions { get; } =
    [
        new(ProjectOpenerKind.Explorer, "Провідник"),
        new(ProjectOpenerKind.VsCode, "VS Code"),
        new(ProjectOpenerKind.WindowsTerminal, "Windows Terminal"),
        new(ProjectOpenerKind.Custom, "Власна команда"),
    ];

    public string Path
    {
        get => _path;
        set => SetProperty(ref _path, value ?? string.Empty);
    }

    public string DepthText
    {
        get => _depthText;
        set => SetProperty(ref _depthText, value ?? string.Empty);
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

    public bool IsCustomOpener => _openerKind == ProjectOpenerKind.Custom;
}
