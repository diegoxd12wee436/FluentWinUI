namespace FluentWinUI.Core;

public sealed partial class RenderScene
{
    private struct SpaceAllocation(double size, double maximum, float weight = 1)
    {
        public double Size = size;
        public readonly double Maximum = maximum;
        public readonly float Weight = weight;
    }

    private static void DistributeAvailableSpace(Span<SpaceAllocation> slots, double remaining)
    {
        while (remaining > 0)
        {
            double totalWeight = 0;
            foreach (ref readonly var slot in slots)
                if (slot.Size < slot.Maximum)
                    totalWeight += slot.Weight;
            if (totalWeight == 0)
                break;

            double budget = remaining;
            bool reachedLimit = false;
            foreach (ref var slot in slots)
            {
                double space = slot.Maximum - slot.Size;
                if (space <= 0)
                    continue;

                double share = budget * slot.Weight / totalWeight;
                double allocated = Math.Min(share, space);
                slot.Size += allocated;
                remaining -= allocated;
                if (share >= space)
                    reachedLimit = true;
            }
            if (!reachedLimit)
                break;
        }
    }

    private float MeasureSlotHeight(RenderNode node, UiRect slot, ITextMeasurer? textMeasurer, UiRect? clip,
        bool fillWidth, float? containerWidth = null, bool overlayChild = false, float? rowHeight = null)
    {
        bool wasMeasuring = _measuring;
        _measuring = true;
        try
        {
            return ArrangeNode(node, slot, textMeasurer, clip, fillWidth, rowHeight: rowHeight,
                containerWidth: containerWidth, overlayChild: overlayChild).Height;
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

    private static (double Lead, double Gap) JustifySpace(Justify mode, double freeSpace, int count)
    {
        if (count == 0 || freeSpace <= 0) return default;
        return mode switch
        {
            Justify.Center => (freeSpace / 2, 0),
            Justify.End => (freeSpace, 0),
            Justify.Between when count > 1 => (0, freeSpace / (count - 1)),
            Justify.Around => (freeSpace / (2 * count), freeSpace / count),
            Justify.Evenly => (freeSpace / (count + 1d), freeSpace / (count + 1d)),
            _ => default
        };
    }

    private static double AlignmentOffset(float freeSpace, Align? alignment) => alignment switch
    {
        Align.Center => freeSpace / 2d,
        Align.End => freeSpace,
        _ => 0
    };
}
