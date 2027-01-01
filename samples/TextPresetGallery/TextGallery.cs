using FluentWinUI.Core;
using FluentWinUI.TextPresets;
using static FluentWinUI.Core.Fluent;
namespace TextPresetGallery;

/// <summary>The same Fluent tree mounts in a normal WinUI host or the raster proof runner.</summary>
public static class TextGallery
{
    static readonly string[] words = [
        "Bitácora", "AMANECER", "SEÑAL", "ESPECTRO", "Paso a paso", "NIEBLA", "REBOTE", "Subrayado", "",
        "NOCHE", "ÓRBITA", "SILUETA", "RUIDO", "MAREA", "GIRO", "Dibuja", "RELIEVE", "PULSO", "LISTO", "CORTE"
    ];
    static readonly string[] names = [
        "Typewriter","Mask Rise","Scramble Decode","Gradient Flow","Word Stagger","Blur In","Letter Bounce","Marker Highlight",
        "Number Count-up","Rotating Word","Tracking Expand","Outline to Fill","RGB Glitch","Wave","Letter Flip",
        "Squiggle Underline","3D Extrude","Zoom Punch","Strike & Replace","Split Halves"
    ];
    static readonly string[] ink = ["#BAF588","#B4C8FF","#F1B9FF","#FFD18E"];
    public const int Width = 760, Height = 1452;
    public static FluentElement Build(TextPresetStage text)
    {
        var root=Panel("catalog").Size(Width,Height).Bg("#11171A").Overlay();
        root.Child(Text("FLUENTWINUI   /   ESTUDIO TIPOGRÁFICO",14,TextWeight.Bold,"#B6E99C").Size(450,25).Place(left:26,top:18),
            Text("MOVIMIENTO     01 / 01",12,TextWeight.Medium,"#A4B6BB").Size(178,25).Place(right:20,top:18),
            Text("Texto en movimiento",46,TextWeight.Bold,"#F5FAF5").Size(700,65).Place(left:24,top:43),
            Text("20 efectos · Una sola API · Fotograma intermedio del motor",17,color:"#B3C0C1").Size(708,31).Place(left:26,top:107));
        for(int i=0;i<names.Length;i++){
            var effect=(TextMotion)i; var color=ink[i%4]; var look=new TextLook(36,TextWeight.Bold,color,Align:TextAlignment.Center);
            FluentElement value=effect switch {
                TextMotion.NumberCountUp => text.Count(0,2400,1000,"value-"+i,look),
                TextMotion.RotatingWord => text.Replace("DÍA",words[i],effect,1000,"value-"+i,look),
                TextMotion.StrikeReplace => text.Replace("BORRADOR",words[i],effect,1000,"value-"+i,look),
                _=>text.Text(words[i],effect,1000,"value-"+i,look)};
            var tile=Panel("tile-"+i).Size(350,113).Overlay().Bg(i%2==0?"#1C2527":"#20282E").Border("#374348").BorderRadius(12)
                .Child(Text((i+1).ToString("D2"),13,TextWeight.Bold,color).Size(44,20).Place(left:16,top:10),
                    Text(names[i],14,TextWeight.Medium,"#CFD9D7").Size(251,20).Place(left:51,top:10),
                    value.Size(320,63).Place(left:15,top:35));
            root.Child(tile.Place(left:24+i%2*362,top:158+i/2*126));
        }
        return root.Child(Text("RASTER NATIVO     •     FLUENT / SKIASHARP",12,color:"#9AAEAF").Size(600,24).Place(left:26,bottom:12));
    }
}

