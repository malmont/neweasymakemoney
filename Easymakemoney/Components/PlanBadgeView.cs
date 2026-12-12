using Microsoft.Maui.Controls.Shapes;

namespace Easymakemoney.Components;

/// <summary>
/// Petite pastille du plan posée au-dessus d'un compteur : symbole + libellé servi, couleur de l'état (jamais la couleur seule).
/// Cachée sans pastille ; un appui lance Command avec la pastille en paramètre.
/// </summary>
public class PlanBadgeView : Border
{
    public static readonly BindableProperty BadgeProperty =
        BindableProperty.Create(nameof(Badge), typeof(PrevBadge), typeof(PlanBadgeView), null,
            propertyChanged: (bindable, _, _) => ((PlanBadgeView)bindable).Apply());

    public static readonly BindableProperty CommandProperty =
        BindableProperty.Create(nameof(Command), typeof(ICommand), typeof(PlanBadgeView), null);

    private readonly Label _label = new()
    {
        FontFamily = "InterSemiBold",
        FontSize = 12,
        VerticalOptions = LayoutOptions.Center,
    };

    public PrevBadge? Badge
    {
        get => (PrevBadge?)GetValue(BadgeProperty);
        set => SetValue(BadgeProperty, value);
    }

    public ICommand? Command
    {
        get => (ICommand?)GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    public PlanBadgeView()
    {
        StrokeThickness = 1;
        StrokeShape = new RoundRectangle { CornerRadius = 10 };
        Padding = new Thickness(8, 3);
        BackgroundColor = Colors.Transparent;
        HorizontalOptions = LayoutOptions.Start;
        Content = _label;
        GestureRecognizers.Add(new TapGestureRecognizer
        {
            Command = new Command(() =>
            {
                if (Badge is { } badge && Command?.CanExecute(badge) == true)
                    Command.Execute(badge);
            }),
        });
        Apply();
    }

    private void Apply()
    {
        var badge = Badge;
        IsVisible = badge != null;
        if (badge == null)
            return;

        _label.Text = badge.Text;
        _label.TextColor = badge.StateColor;
        Stroke = badge.StateColor;
        SemanticProperties.SetDescription(this, $"Suivi du plan : {badge.Label}");
        SemanticProperties.SetHint(this, badge.ReasonText != null ? "Afficher l'explication" : "Aller au suivi du plan");
    }
}
