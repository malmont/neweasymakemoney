using Microsoft.Maui.Controls.Shapes;

namespace Easymakemoney.Components;

/// <summary>
/// Encadré « En bref », commun à tous les écrans qui reçoivent une clé « summary » : fond doux selon le ton du bloc, une ligne
/// par phrase avec une petite icône (selon la clé) à la couleur du ton de la phrase ; le texte du serveur reste en couleur de
/// texte normale. Caché quand Summary est null ou n'a aucune phrase.
/// </summary>
public class EnBrefView : Border
{
    public static readonly BindableProperty SummaryProperty =
        BindableProperty.Create(nameof(Summary), typeof(PrevSummary), typeof(EnBrefView), null,
            propertyChanged: (bindable, _, _) => ((EnBrefView)bindable).Apply());

    private readonly VerticalStackLayout _lines = new() { Spacing = 8 };

    public PrevSummary? Summary
    {
        get => (PrevSummary?)GetValue(SummaryProperty);
        set => SetValue(SummaryProperty, value);
    }

    /// <summary>Lignes affichées (une par phrase), pour les essais.</summary>
    public int LineCount => _lines.Children.Count;

    public EnBrefView()
    {
        StrokeThickness = 0;
        StrokeShape = new RoundRectangle { CornerRadius = 12 };
        Padding = new Thickness(14, 12);

        var title = new Label
        {
            Text = SummaryRules.Title,
            FontFamily = "InterBold",
            FontSize = 16,
        };
        title.SetDynamicResource(Label.TextColorProperty, "UiTextPrimary");
        SemanticProperties.SetHeadingLevel(title, SemanticHeadingLevel.Level2);

        Content = new VerticalStackLayout { Spacing = 8, Children = { title, _lines } };
        Apply();
    }

    private void Apply()
    {
        var summary = Summary;
        _lines.Children.Clear();
        IsVisible = SummaryRules.IsShown(summary);
        if (summary == null || !IsVisible)
            return;

        BackgroundColor = summary.Background;
        foreach (var sentence in summary.Sentences)
            _lines.Children.Add(Line(sentence));
    }

    private static View Line(PrevSummarySentence sentence)
    {
        var icon = new Microsoft.Maui.Controls.Shapes.Path
        {
            Data = (Geometry?)new PathGeometryConverter().ConvertFromInvariantString(sentence.Icon),
            Stroke = new SolidColorBrush(sentence.ToneColor),
            StrokeThickness = 2,
            StrokeLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            Aspect = Stretch.Uniform,
            WidthRequest = 18,
            HeightRequest = 18,
            VerticalOptions = LayoutOptions.Start,
            Margin = new Thickness(0, 1, 0, 0),
        };

        var text = new Label
        {
            Text = sentence.Text,
            FontFamily = "Inter",
            FontSize = 14,
            LineHeight = 1.25,
            LineBreakMode = LineBreakMode.WordWrap,
        };
        text.SetDynamicResource(Label.TextColorProperty, "UiTextPrimary");

        var line = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) },
            ColumnSpacing = 10,
        };
        line.Add(icon, 0, 0);
        line.Add(text, 1, 0);
        SemanticProperties.SetDescription(line, sentence.Text);
        return line;
    }
}
