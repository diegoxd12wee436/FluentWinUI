using FluentWinUI.Core;
using FluentWinUI.Presets;
using static FluentWinUI.Core.Fluent;

namespace PresetGallery;

/// <summary>Two editorial pages and a live catalog made entirely with the public Fluent API.</summary>
public sealed class AtlasGallery
{
    readonly PresetStage stage;
    readonly PresetMenu chip,chooser;
    readonly State<string> detail=new("Una ruta para cada estación.");
    readonly Dictionary<MenuMotion,PresetMenu> catalog=[];
    PageMotion effect=PageMotion.CurvedWipe;
    MenuMotion active=MenuMotion.ChipScroller;
    public AtlasGallery(PresetStage stage)
    {
        this.stage=stage;
        chip=stage.Menu("atlas-zones",MenuMotion.ChipScroller,"Niebla","Río","Cráter","Costa","Jardín").OnSelect(ChooseZone);
        chooser=stage.Menu("atlas-effects",MenuMotion.CascadeDropdown,Enum.GetNames<PageMotion>()).OnSelect(ChooseEffect);
        foreach(var kind in Enum.GetValues<MenuMotion>())
            catalog[kind]=kind==MenuMotion.DrillDownMenu
                ?stage.MenuItems("catalog-"+kind,kind,new PresetItem("Estaciones",new PresetItem("Sol"),new PresetItem("Lluvia")),new PresetItem("Mapa"))
                :stage.Menu("catalog-"+kind,kind,"Niebla","Basalto","Gruta","Lago");
    }
    void ChooseZone(int index,string label)=>detail.Value="Explorando: "+label;
    void ChooseEffect(int index,string label){effect=(PageMotion)index;OpenCoast();}
    public void Start()=>stage.Show(Home);
    public void OpenCoast()=>stage.Transition(Coast,effect,label:"COSTA");
    public void OpenForest()=>stage.Transition(Home,effect,label:"BOSQUE");
    public void OpenCatalog()=>stage.Show(Catalog);
    void NextPattern(){active=(MenuMotion)(((int)active+1)%catalog.Count);OpenCatalog();}
    void PrevPattern(){active=(MenuMotion)(((int)active+catalog.Count-1)%catalog.Count);OpenCatalog();}
    public FluentElement Home()=>Edition(false);
    public FluentElement Coast()=>Edition(true);
    FluentElement Edition(bool sea)
    {
        var bg=sea?"#F1D6B2":"#123C38";var fg=sea?"#312A35":"#E6F2D1";var accent=sea?"#EE794D":"#BDE45B";
        var illustration=Overlay(
            Circle(156,accent).Place(left:30,top:24),
            Circle(114,sea?"#A84B43":"#477D68").Place(left:98,top:46),
            Circle(66,sea?"#47324A":"#C6E8A1").Place(left:78,top:77),
            Text(sea?"08° N / PACÍFICO":"13° N / NEBLINA",12,TextWeight.Bold,fg).Place(left:18,bottom:12)
        ).Height(205).Bg(sea?"#DCB397":"#1A4844").Round(16);
        return VStack("atlas-edition",8,
            Text("C U A D E R N O   D E   C A M P O     /     N I",11,TextWeight.Bold,accent),
            Text(sea?"Costa lunar":"Bosque de niebla",32,TextWeight.Bold,fg),
            illustration,
            Text(detail,15,TextWeight.Normal,fg),
            HStack(8,Button(sea?"Volver al bosque":"Viajar a la costa",sea?OpenForest:OpenCoast,"atlas-go").Height(38),
                Button("Ver los 20 menús",OpenCatalog,"atlas-catalog").Height(38)).StackBelow(460),
            chip.Build(),chooser.Build()
        ).Pad(18).Bg(bg).Scroll();
    }
    // One stable ID, two independently authored sizes/positions. No per-frame math in the app.
    public FluentElement SharedCover(bool large)
    {
        const string coverId="atlas-cover";
        var cover=Overlay(coverId,
            Circle(large?72:32,"#F5CF83").Place(left:large?28:12,top:large?20:9),
            Circle(large?34:15,"#D38F68").Place(left:large?81:36,top:large?54:24),
            Text("A T L A S",large?14:6,TextWeight.Bold,"#DECBB1").Place(right:large?20:9,top:large?16:7),
            Text("08° N  /  MAR",large?18:8,TextWeight.Bold,"#FCF1DF").Place(left:large?28:12,bottom:large?18:8)
        ).Size(large?252:112,large?158:70).Round(large?25:11).Bg(large?"#43595C":"#29453D");
        return VStack("atlas-shared",12,
            Text(large?"El Pacífico":"Cuaderno de campo",28,TextWeight.Bold,"#F8E6CA"),
            Overlay(cover.Place(left:large?42:0,top:large?12:0)).Height(172),
            Button(large?"Reducir portada":"Abrir portada",
                ()=>stage.TransitionShared(()=>SharedCover(!large),coverId),"atlas-shared-toggle"),
            Button("Volver al catálogo",OpenCatalog,"atlas-shared-back")
        ).Pad(18).Bg("#1A2B30");
    }
    public FluentElement Catalog()=>VStack("atlas-catalog-page",10,
        Text("ATLAS / LABORATORIO",12,TextWeight.Bold,"#8CE3B2"),
        Text(active.ToString(),30,TextWeight.Bold,"#E6F2D1"),
        HStack(8,Button("Anterior",PrevPattern,"cat-prev"),Button("Siguiente",NextPattern,"cat-next")),
        catalog[active].Build(),Button("Ver portada compartida",()=>stage.Show(()=>SharedCover(false)),"cat-shared"),
        Button("Volver al cuaderno",OpenForest,"cat-home")
    ).Pad(18).Bg("#183833").Scroll();
}
