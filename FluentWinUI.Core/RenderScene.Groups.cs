using System.Runtime.CompilerServices;
namespace FluentWinUI.Core;

public sealed partial class RenderNode
{
    internal GroupPaint? GroupPaint { get; init; }
    private readonly bool _childMayHaveGroups;
    internal bool MayHaveGroups => _childMayHaveGroups || GroupPaint is not null || VirtualList is not null;
}

// One reusable scope per mounted group, shared by the visible rows and children it contains.
internal sealed class GroupScope(RenderNode owner)
{
    internal readonly RenderNode Owner=owner;
    internal GroupScope? Parent;
    internal UiRect Bounds;
    internal int End;

    internal bool Contains(float x,float y)
    {
        for (var scope=this;scope!=null;scope=scope.Parent)
            if (!scope.Owner.TryUnproject(x,y,out float sx,out float sy) ||
                !scope.Owner.GroupPaint!.Outline.Contains(scope.Bounds,sx,sy)) return false;
        return true;
    }
}

public sealed partial class RenderScene
{
    private ConditionalWeakTable<RenderNode,GroupScope>? _groupScopes;
    public int FlattenedEditorCompositions { get; private set; }
    internal bool HasCompositingGroups { get; private set; }

    private void PrepareGroupsFrom(int start)
    {
        if (start==0) { HasCompositingGroups=false; FlattenedEditorCompositions=0; }
        GroupScope? parent=null;
        int editorProbe=start; // Monotonic: nested masks never rescan a subtree.
        for (int i=start;i<_boxes.Count;i++)
        {
            while (parent!=null && parent.End<i) parent=parent.Parent;
            var box=_boxes[i];
            var node=box.Node;
            if (parent is null && !node.MayHaveGroups) { i=box.LastDescendantIndex; continue; }
            if (node.GroupPaint is not null)
            {
                // A native editor is a separate visual above Skia. Like projected groups,
                // fall back as a whole rather than paint a mask the editor/input cannot honor.
                editorProbe=Math.Max(editorProbe,i);
                while (editorProbe<=box.LastDescendantIndex && _boxes[editorProbe].Node.TextBox is null)
                    editorProbe++;
                if (editorProbe<=box.LastDescendantIndex) FlattenedEditorCompositions++;
                else
                {
                    var scope=(_groupScopes??=new()).GetValue(node,static n=>new(n));
                    scope.Parent=parent; scope.End=box.LastDescendantIndex; scope.Bounds=box.Bounds;
                    parent=scope;
                    HasCompositingGroups=true;
                }
            }
            if (parent is not null) _boxes[i]=box with { GroupScope=parent };
        }
    }

    internal bool InCompositingGroup(RenderNode node)
    {
        if (!HasCompositingGroups) return false;
        foreach (ref readonly var box in Boxes)
            if (box.Node==node) return box.GroupScope is not null;
        return false;
    }

    private static bool OutsideGroup(in LayoutBox box,UiRect bounds)
    {
        for (var scope=box.GroupScope;scope!=null;scope=scope.Parent)
        {
            var local=bounds;
            if (scope.Owner.Geometry is { Flat:false } g && !TryEncloseInverse(g.Inverse,bounds,out local)) continue;
            if (!scope.Owner.GroupPaint!.Outline.Intersects(scope.Bounds,local)) return true;
        }
        return false;
    }
}
