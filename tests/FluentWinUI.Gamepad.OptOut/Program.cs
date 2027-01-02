using FluentWinUI.Core;
using static FluentWinUI.Core.Fluent;
var scene=new RenderScene();int count=0;
scene.Mount(HStack(Button("First",()=>count++,id:"first"),Button("Second",()=>count++,id:"second")));
scene.Arrange(400,200);
scene.MoveFocus(false);
scene.Navigate(FluentKey.Right);
scene.Navigate(FluentKey.Enter);
if(count!=1||scene.Focused?.Id!="second")throw new Exception("Normal keyboard navigation regressed.");
if(AppDomain.CurrentDomain.GetAssemblies().Any(a=>a.GetName().Name?.StartsWith("FluentWinUI.Gamepad")==true &&
    a!=typeof(Program).Assembly))throw new Exception("Optional gamepad assembly loaded from ordinary UI.");
if(Directory.EnumerateFiles(AppContext.BaseDirectory,"FluentWinUI.Gamepad*.dll")
    .Any(p=>!Path.GetFileName(p).Contains(".OptOut.")))throw new Exception("Optional gamepad is in ordinary build output.");
Console.WriteLine("PASS normal input: no gamepad runtime assembly loaded or copied.");
