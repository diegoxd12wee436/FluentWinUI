using System.Globalization;
using System.Text;

namespace FluentWinUI.Core;

public enum ReadingDirection { LeftToRight, RightToLeft }

/// <summary>One immutable inline style or local image. Use the Fluent Span, Link and InlineIcon factories.</summary>
public readonly record struct RichInline
{
    internal RichInline(string text, ColorRef? color, TextWeight? weight, float? size, bool italic,
        Action? click = null, ElementImage? image = null)
    { Text = text; Color = color; Weight = weight; Size = size; Italic = italic; Click = click; Image = image; }

    public string Text { get; }
    public ColorRef? Color { get; }
    public TextWeight? Weight { get; }
    public float? Size { get; }
    public bool Italic { get; }
    internal Action? Click { get; }
    internal ElementImage? Image { get; }
}

public static partial class Fluent
{
    public static RichInline Span(string text, ColorRef? color = null, TextWeight? weight = null,
        double? size = null, bool italic = false) => Inline(text, color, weight, size, italic);

    public static RichInline Link(string text, Action click, ColorRef? color = null,
        TextWeight? weight = null, double? size = null)
    {
        ArgumentNullException.ThrowIfNull(click);
        return Inline(text, color ?? new ColorRef(ThemeColor.AccentText), weight, size, false, click);
    }

    /// <summary>An inline local SVG or bitmap. The alternative label is used for accessible text.</summary>
    public static RichInline InlineIcon(string path, double size = 16, string alt = "\uFFFC")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(alt);
        return new(alt, null, null, FluentNumber.Positive(size, nameof(size)), false,
            image: new(Path.GetFullPath(path, AppContext.BaseDirectory), ImageFit.Contain));
    }

    public static FluentElement RichText(params RichInline[] inlines) => RichText(ReadingDirection.LeftToRight, inlines);
    public static FluentElement RichText(ReadingDirection direction, params RichInline[] inlines) =>
        RichTextCore(null, direction, inlines);
    public static FluentElement RichText(string id, params RichInline[] inlines) =>
        RichTextCore(id, ReadingDirection.LeftToRight, inlines);

    private static FluentElement RichTextCore(string? id, ReadingDirection direction, RichInline[] inlines)
    {
        var doc = new RichParagraph(direction, inlines);
        var element = Text(doc.PlainText, wrap: true, id: id);
        element.SetRichDocument(doc);
        return element;
    }

    private static RichInline Inline(string text, ColorRef? color, TextWeight? weight, double? size, bool italic, Action? click = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (weight is { } w && !Enum.IsDefined(w)) throw new ArgumentOutOfRangeException(nameof(weight));
        return new(text, color, weight, size is { } n ? FluentNumber.Positive(n, nameof(size)) : null, italic, click);
    }
}

internal sealed class RichParagraph
{
    internal readonly RichInline[] Inlines;
    internal readonly bool[] RightToLeft;
    internal readonly int[] LinkIndices;
    internal readonly string PlainText;
    internal readonly ReadingDirection Direction;
    internal readonly int Links;

    internal RichParagraph(ReadingDirection direction, RichInline[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (!Enum.IsDefined(direction)) throw new ArgumentOutOfRangeException(nameof(direction));
        if (values.Length > 128) throw new ArgumentOutOfRangeException(nameof(values), "At most 128 inline spans.");
        Direction = direction;
        Inlines = (RichInline[])values.Clone();
        RightToLeft = new bool[values.Length];
        LinkIndices = new int[values.Length];
        Array.Fill(LinkIndices, -1);
        var spelling = new StringBuilder();
        List<int> edges = [];
        int codeUnits = 0, links = 0;
        for (int i = 0; i < Inlines.Length; i++)
        {
            var item = Inlines[i];
            if (item.Text is null) throw new ArgumentException("Default inline value is not a span.", nameof(values));
            codeUnits = checked(codeUnits + item.Text.Length);
            if (codeUnits > 4096) throw new ArgumentOutOfRangeException(nameof(values), "At most 4096 UTF-16 units per rich paragraph.");
            if (item.Image is not null)
            {
                // An inline object is atomic for wrapping/boundary validation.
                spelling.Append('\uFFFC');
                edges.Add(spelling.Length);
                continue;
            }
            for (int u=0; u<item.Text.Length; u++)
            {
                char ch=item.Text[u];
                if (char.IsHighSurrogate(ch))
                {
                    if (++u>=item.Text.Length || !char.IsLowSurrogate(item.Text[u]))
                        throw new ArgumentException("Rich inline text must contain valid UTF-16.");
                }
                else if (char.IsLowSurrogate(ch)) throw new ArgumentException("Rich inline text must contain valid UTF-16.");
            }
            bool right = false, left = false, number = false;
            foreach (var rune in item.Text.EnumerateRunes())
            {
                int c = rune.Value;
                if (c is 0x061C or 0x200E or 0x200F or >= 0x202A and <= 0x202E or >= 0x2066 and <= 0x2069)
                    throw new ArgumentException("Rich inline spans are explicit directional isolates; bidi controls are unsupported.");
                if (Rune.IsLetter(rune))
                {
                    if (IsRtl(c))
                    {
                        if (c >= 0xFB1D) throw new ArgumentException("Use logical Hebrew/Arabic text, not presentation-form codepoints.");
                        right = true;
                    }
                    else left = true;
                }
                if (Rune.IsNumber(rune)) number = true;
            }
            if (right && (left || number))
                throw new ArgumentException("Keep RTL text and LTR text/numbers in separate inline spans.");
            RightToLeft[i] = right;
            if (item.Click is not null)
            {
                if (string.IsNullOrWhiteSpace(item.Text) || item.Text.IndexOfAny(['\r','\n','\f','\u0085','\u2028','\u2029']) >= 0)
                    throw new ArgumentException("A link is one nonempty inline item without a line break.");
                LinkIndices[i] = links++;
                if (links > 32) throw new ArgumentOutOfRangeException(nameof(values), "At most 32 links.");
            }
            spelling.Append(item.Text);
            edges.Add(spelling.Length);
        }
        var joined = spelling.ToString();
        var starts = StringInfo.ParseCombiningCharacters(joined);
        foreach (var edge in edges)
            if (edge != 0 && edge != joined.Length && Array.BinarySearch(starts, edge) < 0)
                throw new ArgumentException("An inline boundary cannot split a grapheme cluster.");
        // A font/style boundary is not a safe shaping boundary inside a joining
        // word. Require whole contextual words (including Indic conjuncts).
        for (int i = 1; i < Inlines.Length; i++)
        {
            int j=i-1;
            while (j>=0 && Inlines[j].Text.Length==0 && Inlines[j].Image is null) j--;
            if(j<0) continue;
            var a = Inlines[j]; var b = Inlines[i];
            if (a.Image is not null || b.Image is not null || a.Text.Length == 0 || b.Text.Length == 0) continue;
            Rune last = default; foreach (var rune in a.Text.EnumerateRunes()) last = rune;
            Rune first = Rune.GetRuneAt(b.Text, 0);
            if (((RightToLeft[j] && RightToLeft[i]) ||
                (IsContextual(last.Value) && IsContextual(first.Value))) &&
                !(Rune.IsWhiteSpace(last) || Rune.IsWhiteSpace(first) || Rune.IsPunctuation(last) || Rune.IsPunctuation(first)))
                throw new ArgumentException("Style full contextual words together; do not split Arabic, Hebrew or Indic joining text.");
        }
        PlainText = string.Concat(Inlines.Select(i => i.Text));
        Links = links;
    }

    private static bool IsRtl(int c) => c is >= 0x0590 and <= 0x08FF or >= 0xFB1D and <= 0xFDFF or >= 0xFE70 and <= 0xFEFF;
    private static bool IsContextual(int c) => IsRtl(c) || c is >= 0x0900 and <= 0x0DFF;
}

internal readonly record struct RichFragment(string Text, TextStyle Style, ColorRef? Color, ElementImage? Image,
    UiRect Bounds, float Baseline, int Link);
internal sealed record RichLayout(TextMeasurement Measurement, RichFragment[] Fragments);

internal interface IRichTextMeasurer
{
    RichLayout MeasureRich(RichParagraph paragraph, TextStyle style, TextAlignment align, float width, float height);
}

// Two per-node managed layout slots; no document/action references added to the
// renderer's global LRU. An immutable template gets fresh mounted state.
internal sealed class RichContent(RichParagraph document)
{
    internal readonly RichParagraph Document = document;
    private (WeakReference<IRichTextMeasurer> Source, TextStyle Style, TextAlignment Align, float W, float H, RichLayout Plan)? _natural, _fitted;
    internal RichLayout? Arranged;
    internal RichLayout Measure(IRichTextMeasurer source, TextStyle style, TextAlignment align, float w, float h)
    {
        ref var cached = ref (float.IsPositiveInfinity(w) ? ref _natural : ref _fitted);
        if (cached is { } hit && hit.Source.TryGetTarget(out var owner) && ReferenceEquals(owner, source) && hit.Style == style &&
            hit.Align == align && hit.W == w && hit.H == h) return hit.Plan;
        var plan = source.MeasureRich(Document, style, align, w, h);
        var weak = cached?.Source ?? new WeakReference<IRichTextMeasurer>(source);
        weak.SetTarget(source);
        cached = (weak, style, align, w, h, plan);
        return plan;
    }
}

public partial class FluentElement
{
    private RichParagraph? _richDocument;
    internal void SetRichDocument(RichParagraph document) => _richDocument = document;
    private RenderNode[] RichChildren()
    {
        if (_richDocument is not { } doc) return [];
        if (_children?.Count > 0 || _isButton || _click is not null || _clickAsync is not null ||
            _virtualList is not null || _scrolls || _controlFactory is not null || this is FluentTextBox ||
            _text != doc.PlainText || _dynamicText is not null || _icon is not null || _back is not null)
            throw new InvalidOperationException("RichText is a read-only paragraph, not a container, native input or button.");
        // 2.5D planes are inherited. Legacy flat paint transforms are not;
        // linking a visual moved independently of its hit region is unsafe.
        if (doc.Links > 0 && (!_transform.IsIdentity || _paintRotation is not null || _paintTranslation is not null ||
            _paintScale is not null || _rotationMotion is not null || _scaleMotion is not null || _translateX is not null || _translateY is not null ||
            ResolveStyle().HoverScale != 1 || ResolveStyle().PressedScale != 1 ||
            (_stateMotion is { } d && (d.Tracks.Exists(static t => !t.IsPlane && t.Property != MotionProperty.Opacity) ||
                d.Entrance is { Effect: not Entrance.Fade }))))
            throw new InvalidOperationException("Use a 2.5D plane or an untransformed paragraph for links.");
        var children = new RenderNode[doc.Links];
        for (int i = 0; i < doc.Inlines.Length; i++)
            if (doc.LinkIndices[i] >= 0)
            {
                var item = doc.Inlines[i];
                children[doc.LinkIndices[i]] = Panel($"inline-link-{doc.LinkIndices[i]}")
                    .AutomationName(item.Text).OnClick(item.Click!).Cursor(CursorKind.Hand).CreateNode(asTemplate: true);
            }
        return children;
    }
}

public sealed partial class RenderNode
{
    internal RichContent? Rich { get; set; }
    private void ResetRichCopy() { if (Rich is not null) Rich = new(Rich.Document); }
}
