# Rich inline paragraphs (read-only)

Use the Fluent factories; these are genuine inline runs in one wrapping paragraph, not a horizontal stack of labels.

```csharp
using static FluentWinUI.Core.Fluent;

var intro = RichText("intro",
    Span("Hola ", weight: TextWeight.Bold),
    Span("Diego", color: "#36C5AF", size: 20),
    Span(" · "),
    InlineIcon("Assets/star.svg", 16, "estrella"),
    Span(" Mira "),
    Link("la documentación", OpenDocs),
    Span(" para continuar.")
).Font(16).Width(320).Wrap().Ellipsis();
```

Span supports a literal color or a theme color, weight, optional size, and italic. The paragraph's font and typography are the defaults. Icons are existing local SVG/bitmap images, sized in DIPs and aligned inline; alt text contributes to the accessible paragraph text. A link has a real focusable child and invokes its callback by click or Enter; Tab navigates links, disabled ancestors and scene masks apply the normal input rules. There is no URL launch without the developer's callback.

- Links are atomic (one line). A link too wide to fit the entire line is replaced by an ellipsis when the marker fits, without creating a partial hit target. Other content can wrap at word boundaries and at whole CJK/emoji grapheme clusters. Very long non-contextual words may wrap at grapheme boundaries. A contextual word that cannot fit is replaced with a non-actionable marker instead of breaking a joining sequence.
- Ellipsis on height/width overflow removes whole trailing items. A link removed by ellipsis has no invisible clickable region.
- RichText is read-only: change its content by composing and mounting a new paragraph. `UpdateText` rejects both the paragraph and its generated inline-link hit/focus nodes before changing any state. It is not a TextBox, an editor, or a container. No selection/caret/IME changes. No fast virtual text row template (ordinary virtual item factories may author rich paragraphs).
- Legacy flat paint transforms and geometry-changing hover/press animation on a rich paragraph with links are rejected: they do not transform child hit regions. A true inherited 2.5D plane is supported. Group masking and normal visibility/focus rules remain in effect.

## Unicode and direction

```csharp
RichText(
    Span("Hola "),
    Span("العربية", color: "#70DDC7"),
    Span(" 日本語 👩‍💻")
);

RichText(ReadingDirection.RightToLeft,
    Span("مرحبا "),
    Span("123"),
    Span(" العالم"));
```

Spans are explicit directional isolates, in logical author order. Base paragraph direction defaults to LTR; the RTL overload reverses the visual isolate order and aligns the paragraph to the right by default. Each supported Arabic/Hebrew or Indic word is shaped as a whole using the existing shaper/font fallback; CJK/emoji keep grapheme clusters intact. Separate RTL words from LTR words or digits into distinct spans. Boundaries splitting a grapheme, an Arabic/Hebrew/Indic contextual word or using explicit bidi controls are rejected rather than silently producing malformed text.

This is **not** a full Unicode Bidirectional Algorithm implementation (no automatic paragraph neutral/bracket resolution, embedded bidi controls, or mixed directional/numeric runs inside a single RTL span), and the line breaker is not a full locale-specific typographic hyphenation engine. Rich isolates deliberately avoid claiming those semantics until a complete bidi/line breaking engine exists. Font coverage remains that of the installed fonts and existing fallback; no new font package.

## Cost

Only rich nodes own a paragraph descriptor, two managed measurement slots (natural/fitted), and the actual arranged fragments. Links add at most 32 ordinary child nodes. A paragraph accepts at most 128 inlines and 4096 UTF-16 units. Ordinary Text still takes the original measurement/render path with no rich objects. The renderer reuses its bounded text cache (512 runs and an estimated 4 MiB run budget, plus 512 KiB for fit entries); there is no timer or shape-on-each-frame path while working sets fit that cache. Rich content is measured when layout changes, not on normal redraw. The managed rich plan stores no native font/blob handles. Do not interpret a cache benchmark as whole-process memory.

Tests: `dotnet run -c Release --project tests/FluentWinUI.RichText.Tests`. The raster tests cover mixed isolates, parity with existing homogeneous shaping, wrapping/ellipsis, actual projected masked link pixels, disabled/focus/reentry, inline images and steady managed allocation. Windows native interaction and installed-font differences still need a smoke run.
