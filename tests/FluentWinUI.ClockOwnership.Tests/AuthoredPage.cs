// Exercise the public UI authoring path through raster/layout, 2.5D and actual Core input routing.
using FluentWinUI.Core;
using FluentWinUI.Presets;
using FluentWinUI.Skia;
using FluentWinUI.TextPresets;
using SkiaSharp;
using static FluentWinUI.Core.Fluent;

internal static class AuthoredPage
{
    public static void Run(bool keyboard)
    {
        using var canvas=SKSurface.Create(new SKImageInfo(500,375));
        using var renderer=new SkiaRenderer();
        var scene=new RenderScene();using var labels=new TextPresetStage();
        using var stage=new PresetStage(scene.Mount,()=>{},()=>new(400,300,1.25f));
        int selections=0,closes=0;List<string> focuses=[];
        var menu=stage.Menu("m",MenuMotion.FlipMenu3D,"Añadir").OnSelect((_,_)=>selections++);
        stage.Show(()=>VStack(
            labels.Text("Añadir • أهلاً",TextMotion.SplitHalves,250,id:"label"),
            menu.Build().Rotate(y:8).Perspective(550)).Pad(10).Bg("#203840"));
        menu.Open();stage.Advance(TimeSpan.FromMilliseconds(400));labels.Advance(TimeSpan.FromMilliseconds(300));
        void Draw(){
            scene.Arrange(400,300,renderer);canvas.Canvas.Clear(SKColors.Transparent);
            int restore=canvas.Canvas.Save();canvas.Canvas.Scale(1.25f);
            try{renderer.Draw(canvas.Canvas,scene);}finally{canvas.Canvas.RestoreToCount(restore);}
            if(canvas.Canvas.SaveCount!=1)throw new Exception("unbalanced raster state");
        }
        Draw();
        var node=scene.Boxes.ToArray().Single(b=>b.Node.Id=="m-option-0").Node;
        if(!scene.TryGetButtonBox(node,out var hit))throw new Exception("no exposed option");
        bool once=true;stage.FrameDemand+=on=>{if(on&&once){once=false;menu.Open();}};
        menu.CloseRequested+=()=>closes++;stage.FocusRequested+=focuses.Add;
        if(keyboard){
            if(!scene.FocusNode(node)||!scene.ActivateFocused(FluentKey.Enter))throw new Exception("keyboard activation failed");
        }else{
            var r=hit.ProjectedBounds;float x=r.X+r.Width/2,y=r.Y+r.Height/2;
            scene.MovePointer(x,y);if(!scene.PressPointer(x,y))throw new Exception("press failed");
            var up=scene.ReleasePointer(x,y)??throw new Exception("release failed");up();
        }
        stage.Advance(TimeSpan.FromMilliseconds(300));Draw();
        if(!menu.IsOpen||closes!=0||selections!=1||focuses.Contains("m-toggle")||stage.NeedsFrames)
            throw new Exception($"open={menu.IsOpen}, closes={closes}, selections={selections}, focus={string.Join(',',focuses)}, active={stage.NeedsFrames}");
        scene.Unmount();
    }
}
