using System.Numerics;
using System.Text;
using Robust.Client.Graphics;
using Robust.Client.UserInterface.RichText;
using Robust.Shared.Utility;

namespace Content.Client._Starlight.Grudges;

public sealed class GrudgeStrikeTag : IMarkupTagHandler
{
    public const string TagName = "grudge-strike";

    public string Name => TagName;

    public void PushDrawContext(MarkupNode node, MarkupDrawingContext context)
    {
        context.Font.Push(new StrikeFont(context.Font.Peek()));
    }

    public void PopDrawContext(MarkupNode node, MarkupDrawingContext context)
    {
        context.Font.Pop();
    }

    // Keep the original font's metrics so strikes follow each wrapped line.
    private sealed class StrikeFont(Font font) : Font
    {
        public override int GetAscent(float scale) => font.GetAscent(scale);
        public override int GetDescent(float scale) => font.GetDescent(scale);
        public override int GetHeight(float scale) => font.GetHeight(scale);
        public override int GetLineHeight(float scale) => font.GetLineHeight(scale);

        public override CharMetrics? GetCharMetrics(Rune rune, float scale, bool fallback = true)
            => font.GetCharMetrics(rune, scale, fallback);

        public override float DrawCharOutline(DrawingHandleBase handle, Rune rune, Vector2 baseline, float scale,
            TextOutline outline, bool fallback = true)
            => font.DrawCharOutline(handle, rune, baseline, scale, outline, fallback);

        public override float DrawChar(DrawingHandleBase handle, Rune rune, Vector2 baseline, float scale,
            Color color, bool fallback = true)
        {
            var advance = font.DrawChar(handle, rune, baseline, scale, color, fallback);
            var start = baseline - new Vector2(0, MathF.Round(font.GetAscent(scale) * 0.4f));
            if (advance > 0)
                handle.DrawLine(start, start + new Vector2(advance, 0), color);

            return advance;
        }
    }
}
