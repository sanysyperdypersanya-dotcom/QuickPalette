namespace QuickPalette.App.ViewModels;

/// <summary>A combo-box choice with a stable value and a localized label.</summary>
public sealed record OptionItem<T>(T Value, string Label)
{
    public override string ToString() => Label;
}
