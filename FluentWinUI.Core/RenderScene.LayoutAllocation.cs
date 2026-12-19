namespace FluentWinUI.Core;

public sealed partial class RenderScene
{
    private struct SpaceAllocation(double size, double maximum)
    {
        public double Size = size;
        public readonly double Maximum = maximum;
    }

    private static void DistributeAvailableSpace(Span<SpaceAllocation> slots, double remaining)
    {
        int flexible = 0;
        foreach (ref readonly var slot in slots)
            if (slot.Size < slot.Maximum)
                flexible++;

        while (remaining > 0 && flexible > 0)
        {
            double share = remaining / flexible;
            int nextFlexible = flexible;
            foreach (ref var slot in slots)
            {
                double space = slot.Maximum - slot.Size;
                if (space <= 0)
                    continue;

                double allocated = Math.Min(share, space);
                slot.Size += allocated;
                remaining -= allocated;
                if (share >= space)
                    nextFlexible--;
            }
            if (nextFlexible == flexible)
                break;
            flexible = nextFlexible;
        }
    }

    private float MeasureSlotHeight(RenderNode node, UiRect slot, ITextMeasurer? textMeasurer, UiRect? clip,
        bool fillWidth, float? containerWidth = null)
    {
        bool wasMeasuring = _measuring;
        _measuring = true;
        try
        {
            return ArrangeNode(node, slot, textMeasurer, clip, fillWidth, containerWidth: containerWidth).Height;
        }
        finally
        {
            _measuring = wasMeasuring;
        }
    }

    private bool NeedsVerticalAlignment(ReadOnlySpan<RenderNode> nodes)
    {
        if (!_measuring)
            foreach (var node in nodes)
                if (node.Layout.VerticalAlignment is not null)
                    return true;
        return false;
    }

    private static double AlignmentOffset(float freeSpace, Align? alignment) => alignment switch
    {
        Align.Center => freeSpace / 2d,
        Align.End => freeSpace,
        _ => 0
    };
}
