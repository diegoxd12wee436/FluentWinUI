using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.FluentElement;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckR11PopupReentry()
    {
        using var renderer = new SkiaRenderer();
        using var bitmap = new SKBitmap(320, 240);
        using var canvas = new SKCanvas(bitmap);
        var failures = new List<string>();
        int passes = 0;
        void Case(string name, Action run)
        {
            try { run(); passes++; Console.WriteLine($"PASS R12 popup {name}"); }
            catch (Exception ex) { failures.Add(name); Console.WriteLine($"FAIL R12 popup {name}: {ex}"); }
        }

        foreach (bool projected in new[] { false, true })
        foreach (bool nested in new[] { false, true })
        {
            Case($"close pair projection={projected} nested={nested}", () =>
            {
                var scene = new RenderScene();
                int originClicks = 0, events = 0, nestedCloses = 0;
                scene.Mount(Button("origin").Size(100, 44).OnClick(() => originClicks++));
                scene.Arrange(320, 240, renderer);
                var origin = FindBox(scene, "origin").Node;
                Require(scene.FocusNode(origin), "origin focused");
                FluentElement Popup(string id)
                {
                    var p = Panel(id).Size(144, 92).Bg("#FF0000").Child(
                        Button(id + "-action").Size(100, 44).OnClick(() => {}));
                    return projected ? p.Rotate(y: 12) : p;
                }

                scene.ShowPopup(Popup("a"));
                scene.Arrange(320, 240, renderer);
                var a = FindBox(scene, "a-action").Node;
                Require(scene.Focused == a, "A focus");
                scene.ShowPopup(Popup("b"));
                scene.Arrange(320, 240, renderer);
                var b = FindBox(scene, "b-action").Node;
                Require(scene.Focused == b && !scene.Activate(origin), "B captures modal");
                scene.PopupChanged += (_, _) => events++;
                bool armed = nested;
                scene.FocusChanged += () =>
                {
                    if (!armed || scene.Focused is not null) return;
                    armed = false;
                    if (scene.DismissPopup()) nestedCloses++;
                };
                Require(scene.DismissPopup(), "first close accepted");
                if (!nested)
                    Require(scene.DismissPopup(), "sequential second close accepted");
                Require(events == 2 && nestedCloses == (nested ? 1 : 0), "exactly two modal close notifications");
                Require(!scene.IsPopupOpen && scene.Focused == origin && scene.Boxes.Length == 1,
                    "last valid origin focus restored, no stale geometry");
                Require(!scene.Activate(a) && !scene.Activate(b) && originClicks == 0,
                    "no stale modal activation or click through");
                Require(!scene.DismissPopup(), "dismiss empty returns false");
                canvas.Clear(SKColors.Transparent); renderer.Draw(canvas, scene);
                Require(canvas.SaveCount == 1, "balanced render after modal transitions");
                Require(scene.Activate(origin) && originClicks == 1, "origin works after explicit activation");
            });
        }

        foreach (bool cancelWork in new[] { false, true })
        foreach (bool reopen in new[] { false, true })
        foreach (bool nested in new[] { false, true })
        {
            Case($"popup row eviction cancel={cancelWork} reopen={reopen} nested={nested}", () =>
            {
                var scene = new RenderScene();
                int originClicks=0, events=0, terminal=0, exits=0;
                scene.Mount(Button("origin").Size(100, 44).OnClick(() => originClicks++));
                scene.Arrange(320, 240, renderer);
                var origin = FindBox(scene,"origin").Node;
                Require(scene.FocusNode(origin), "origin focus");
                void Leave()
                {
                    exits++;
                    if (!nested) return;
                    Require(scene.DismissPopup(), "modal dismiss accepted while evicting");
                    if (reopen)
                        scene.ShowPopup(Panel("new-modal").Size(150,90).Child(Button("new-action").Size(100,44).OnClick(()=>{})));
                    scene.Arrange(320,240,renderer);
                }
                var list = VirtualList("modal-list",100,32,i =>
                {
                    var row=Button($"row-{i}").Text($"Row {i}").Height(32);
                    if (cancelWork && i==0)
                        row.OnClickAsync(async token =>
                        {
                            var done=new TaskCompletionSource();
                            using var registration=token.Register(()=>{terminal++;Leave();done.TrySetResult();});
                            await done.Task;
                        });
                    else row.OnClick(()=>{});
                    return row;
                }).Size(220,128);
                scene.ShowPopup(list);
                scene.Arrange(320,240,renderer);
                var owner=FindBox(scene,"modal-list").Node;
                var row0=FindBox(scene,"row-0").Node;
                scene.PopupChanged += (_,_)=>events++;
                if(cancelWork) Require(scene.Activate(row0),"async row active");
                else
                {
                    Require(scene.FocusNode(row0),"row focus");
                    bool armed=true;
                    scene.FocusChanged+=()=>
                    {
                        if(armed && scene.Focused is null)
                        {
                            armed=false;
                            Leave();
                        }
                    };
                }
                Require(scene.ScrollTo(owner,1000),"scroll evicts focused or active row");
                scene.Arrange(320,240,renderer);
                if(!nested)
                {
                    Require(scene.DismissPopup(),"sequential popup dismiss");
                    if(reopen)
                        scene.ShowPopup(Panel("new-modal").Size(150,90).Child(Button("new-action").Size(100,44).OnClick(()=>{})));
                    scene.Arrange(320,240,renderer);
                }
                Require(exits==1 && terminal==(cancelWork?1:0) && events==(reopen?2:1),"single terminal and modal notifications");
                Require(scene.Boxes.ToArray().All(b=>b.Node.Id!="modal-list" && !b.Node.Id.StartsWith("row-",StringComparison.Ordinal))
                    && !scene.Activate(row0) && originClicks==0,"evicted modal geometry and action retired");
                if(reopen)
                {
                    Require(scene.IsPopupOpen && scene.Focused?.Id=="new-action" && !scene.Activate(origin),
                        "FIFO show+arrange retains replacement modal focus, no underlying click");
                    Require(scene.DismissPopup() && scene.Focused==origin,"new modal restores last valid origin");
                }
                else Require(!scene.IsPopupOpen && scene.Focused==origin,"origin restored on close");
                canvas.Clear(SKColors.Transparent);renderer.Draw(canvas,scene);
                Require(canvas.SaveCount==1 && scene.Activate(origin) && originClicks==1,"post-modal recovery");
            });
        }

        // Select during dropdown's arranged-focus callback, and ensure
        // dismissal notifications can invalidate the owner before committing.
        foreach (bool nested in new[] { false, true })
        foreach (string after in new[] { "valid", "disabled", "replaced", "other-modal" })
        {
            Case($"dropdown selection nested={nested} after={after}", () =>
            {
                var scene=new RenderScene();
                bool enabled=true, armed=nested;
                int selections=0, changes=0;
                scene.Mount(Dropdown("menu",["A","B"],selectionChanged:_=>selections++)
                    .Enabled(()=>enabled).Size(150,36));
                scene.Arrange(320,240,renderer);
                var owner=FindBox(scene,"menu").Node;
                scene.ControlValueChanged+=(node,_,_)=>{if(node==owner)changes++;};
                scene.PopupChanged+=(_,_) =>
                {
                    if(scene.IsPopupOpen)return;
                    if(after=="disabled"){enabled=false;scene.RefreshEnabled();}
                    else if(after=="replaced"){scene.Mount(Panel("replacement").Size(100,60));scene.Arrange(320,240,renderer);}
                    else if(after=="other-modal"){scene.ShowPopup(Button("new-modal").Size(100,44));scene.Arrange(320,240,renderer);}
                };
                scene.FocusChanged+=()=>
                {
                    if(!armed||scene.Focused?.Id!="option-0")return;
                    armed=false;
                    Require(scene.Activate(FindBox(scene,"option-1").Node),"selection during layout accepted");
                };
                Require(scene.ExpandDropdown(owner)&&!scene.ExpandDropdown(owner),"expand bool and single menu");
                scene.Arrange(320,240,renderer);
                if(!nested)Require(scene.Activate(FindBox(scene,"option-1").Node),"ordinary selection accepted");
                Require(owner.Control!.Value==(after=="valid"?1:0) &&
                    selections==(after=="valid"?1:0) && changes==selections,
                    "only live Dropdown owner commits exactly once");
                Require(!scene.IsDropdownOpen(owner)&&!scene.CollapseDropdown(owner),"dismissed owner is no longer active");
                if(after=="valid")Require(scene.Focused==owner,"valid owner focus restored");
                if(after=="other-modal")Require(scene.IsPopupOpen&&scene.Focused?.Id=="new-modal","new popup wins");
            });
        }

        Console.WriteLine($"R12 popup reentry: {passes} passes, {failures.Count} failures");
        Require(failures.Count==0, "Popup reentry failures: "+string.Join(", ",failures));
    }
}
