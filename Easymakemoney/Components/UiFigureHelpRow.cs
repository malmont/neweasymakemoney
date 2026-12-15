namespace Easymakemoney.Components;

/// <summary>
/// Lot LISIBILITÉ C : un chiffre de métier (taux de marge, taux de marque, coefficient) avec un petit (i) ; un appui sur le (i)
/// montre ou cache une phrase simple sous la ligne (texte dans la page, jamais une bulle qui masque le chiffre ; même choix que le web).
/// </summary>
public class UiFigureHelpRow : Grid
{
    public static readonly BindableProperty TitleProperty =
        BindableProperty.Create(nameof(Title), typeof(string), typeof(UiFigureHelpRow), null,
            propertyChanged: (bindable, _, value) => ((UiFigureHelpRow)bindable)._title.Text = value as string);

    public static readonly BindableProperty ValueProperty =
        BindableProperty.Create(nameof(Value), typeof(string), typeof(UiFigureHelpRow), null,
            propertyChanged: (bindable, _, value) => ((UiFigureHelpRow)bindable)._value.Text = value as string);

    public static readonly BindableProperty HelpProperty =
        BindableProperty.Create(nameof(Help), typeof(string), typeof(UiFigureHelpRow), null,
            propertyChanged: (bindable, _, value) => ((UiFigureHelpRow)bindable)._help.Text = value as string);

    private readonly Label _title = new() { FontSize = 14, VerticalOptions = LayoutOptions.Center };
    private readonly Label _value = new() { FontFamily = "InterSemiBold", FontSize = 14, VerticalOptions = LayoutOptions.Center };
    private readonly Label _help = new() { FontSize = 13, IsVisible = false };

    private readonly Label _info = new()
    {
        Text = "ⓘ",
        FontSize = 18,
        Padding = new Thickness(6, 0),
        HorizontalOptions = LayoutOptions.Start,
        VerticalOptions = LayoutOptions.Center,
    };

    public string? Title
    {
        get => (string?)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string? Value
    {
        get => (string?)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public string? Help
    {
        get => (string?)GetValue(HelpProperty);
        set => SetValue(HelpProperty, value);
    }

    /// <summary>Vrai quand l'explication est montrée.</summary>
    public bool IsHelpShown => _help.IsVisible;

    public UiFigureHelpRow()
    {
        ColumnDefinitions = new ColumnDefinitionCollection(
            new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto));
        RowDefinitions = new RowDefinitionCollection(new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto));
        ColumnSpacing = 2;
        RowSpacing = 4;

        if (Application.Current?.Resources is { } resources)
        {
            if (resources.TryGetValue("UiTextSecondary", out var secondary) && secondary is Color muted)
            {
                _title.TextColor = muted;
                _help.TextColor = muted;
            }
            if (resources.TryGetValue("UiTextPrimary", out var primary) && primary is Color strong)
                _value.TextColor = strong;
        }
        _info.SetDynamicResource(Label.TextColorProperty, "ThemePrimary");
        SemanticProperties.SetDescription(_info, "Ce que veut dire ce chiffre");
        _info.GestureRecognizers.Add(new TapGestureRecognizer { Command = new Command(ToggleHelp) });

        this.Add(_title, 0, 0);
        this.Add(_info, 1, 0);
        this.Add(_value, 2, 0);
        this.Add(_help, 0, 1);
        Grid.SetColumnSpan((BindableObject)_help, 3);
    }

    /// <summary>Montre ou cache l'explication (appui sur le (i)).</summary>
    public void ToggleHelp() => _help.IsVisible = !_help.IsVisible && !string.IsNullOrWhiteSpace(Help);
}
