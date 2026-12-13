using Robust.Client.Graphics;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._Starlight.Grudges;

public sealed class GrudgeBookButton : Button
{
    private static readonly StyleBoxFlat NormalPaper = MakePaper("#795535");
    private static readonly StyleBoxFlat HoveredPaper = MakePaper("#8C6440");
    private static readonly StyleBoxFlat PressedPaper = MakePaper("#563A25");
    private static readonly StyleBoxFlat DisabledPaper = MakePaper("#63513E");

    public GrudgeBookButton()
    {
        ModulateSelfOverride = Color.White;
        Label.ModulateSelfOverride = Color.White;
        Label.FontColorOverride = Color.FromHex("#FFF6DE");
    }

    protected override void DrawModeChanged()
    {
        base.DrawModeChanged();
        StyleBoxOverride = DrawMode switch
        {
            DrawModeEnum.Hover => HoveredPaper,
            DrawModeEnum.Pressed => PressedPaper,
            DrawModeEnum.Disabled => DisabledPaper,
            _ => NormalPaper,
        };
    }

    internal static StyleBoxFlat MakePaper(string color)
    {
        var paper = new StyleBoxFlat(Color.FromHex(color))
        {
            BorderColor = Color.FromHex("#4C301D"),
            BorderThickness = new Thickness(1),
        };
        paper.SetContentMarginOverride(StyleBox.Margin.Horizontal, 6);
        paper.SetContentMarginOverride(StyleBox.Margin.Vertical, 3);
        return paper;
    }
}
