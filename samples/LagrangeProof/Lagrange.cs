using FluentWinUI.Core;
using static FluentWinUI.Core.Fluent;

/// <summary>Original fictional solar-observatory cargo console built from Fluent elements.
/// Only application state is changed by the drag payload and matching destination.
/// This is not a game simulation or generated mockup.</summary>
public sealed class Lagrange(string atlas)
{
    public const int Width = 900, Height = 560;
    const string Gold="#E6BA72", Ink="#F4EAD5", Muted="#A1B7BA", Teal="#79DDD2", Deep="#101D27";
    public readonly State<double> Energy = new(.84), Charge = new(.64);
    public readonly State<string> EnergyLabel = new("84%"), ChargeLabel = new("64%");
    public readonly State<string> Spectral = new("EMPTY"), Aux = new("EMPTY"), Status = new("Select a module / drag to its matching bay");
    public readonly State<bool> PrismAvailable = new(true), RelayAvailable = new(true);
    public int Accepted, Cancelled;

    enum Cargo { Prism, Relay, Sample }
    void Rejected() { Cancelled++; Status.Value="Incompatible bay / module returned"; }
    void Installed(Cargo c)
    {
        if(c==Cargo.Prism && PrismAvailable.Value)
        {
            PrismAvailable.Value=false;Spectral.Value="PRISM-07";Accepted++;
            Energy.Value=.48;EnergyLabel.Value="48%";
            Charge.Value=.92;ChargeLabel.Value="92%";
            Status.Value="Prism installed / spectral channel synchronized";
        }
        else if(c==Cargo.Relay && RelayAvailable.Value)
        {
            RelayAvailable.Value=false;Aux.Value="RELAY-12";Accepted++;
            Status.Value="Relay installed / auxiliary link available";
        }
    }
    void Sample()
    {
        Energy.Value=.30;EnergyLabel.Value="30%";
        Status.Value="Sweep complete / energy reserve updated";
    }
    static FluentElement Label(string text,double size,string color,double x,double y,bool strong=false) =>
        Text(text,size,strong?TextWeight.Bold:TextWeight.Normal,color).Place(left:x,top:y);
    static FluentElement Rule(double width,double x,double y,string color="#34505A") =>
        Panel().Size(width,1).Bg(color).Place(left:x,top:y);
    FluentElement Skin(double width,double height) =>
        Panel().Size(width,height).Image(atlas).Atlas(0,0,96,96).NineSlice(16);
    FluentElement Sprite(int id,double x,double y,int size=42) =>
        Panel().Size(size).Image(atlas,ImageFit.Contain).Atlas(96+id*32,0,32,32).Place(left:x,top:y);

    FluentElement Item(string id,string title,string subtitle,Cargo item,int icon,int y,State<bool>? available)
    {
        var card=Overlay(id,
            Panel().Size(52,52).Bg("#283D47").Round(8).Place(left:10,top:9),
            Sprite(icon,15,14),
            Label(title,15,Ink,73,11,true),
            Label(subtitle,11,Muted,73,36),
            Panel().Size(4,35).Bg(item==Cargo.Sample?"#566771":Teal).Place(right:9,top:18).Round(2)
        ).Size(224,70).Bg("#202F3A").Border("#3E5760").Round(10).Place(left:16,top:y)
          .Hover(bg:"#2B414C").Cursor(CursorKind.Hand)
          .DragSource(item,title,onCancel:Rejected);
        if(available!=null)card.Visible(available);
        return card;
    }
    FluentElement Vacancy(string title,int y,State<bool> available) => Overlay(
        Label("TRANSFERRED",11,Muted,14,15,true),Label(title,14,Teal,14,36)
        ).Size(224,70).Round(10).Bg("#172833").Border("#35515A").Place(left:16,top:y)
         .Visible(()=>!available.Value);
    FluentElement Bay(string id,string title,string description,State<string> state,Cargo kind,int y)
    {
        return Overlay(id,
            Label(title,11,Muted,14,13,true),
            Panel().Size(41,41).Image(atlas).Atlas(192,0,32,32).Place(left:14,top:37),
            Text(state,15,TextWeight.Bold,Ink).Place(left:68,top:39),
            Label(description,10,Muted,14,87)
        ).Size(214,112).Round(10).Bg("#182C36").Border("#587078").Place(left:15,top:y)
        .DropTarget<Cargo>(Installed,c=>c==kind && (c==Cargo.Prism?PrismAvailable.Value:RelayAvailable.Value));
    }
    public FluentElement Build() => Overlay("lagrange",
        // Header
        Panel().Size(24,24).Image(atlas).Atlas(128,0,32,32).Place(left:26,top:26),
        Label("L A G R A N G E",25,Ink,62,18,true),
        Label("S O L A R   O B S E R V A T O R Y   /   S H I F T   0 7",11,Muted,64,53),
        Label("NETWORK ONLINE",12,Teal,722,24,true),
        Label("HELIOGRAPH  |  SECTOR 04",10,Muted,706,47),
        Rule(848,26,78),

        // Cargo rail
        Overlay("cargo",
            Skin(258,400),
            Label("01  /  CARGO",12,Gold,16,19,true),
            Label("Field modules",25,Ink,16,42,true),
            Label("Drag a module to commission it.",11,Muted,17,78),
            Rule(226,16,104),
            Vacancy("Dock / spectral",122,PrismAvailable),
            Vacancy("Dock / auxiliary",202,RelayAvailable),
            Item("prism","Prism-07","Spectral refractor",Cargo.Prism,0,122,PrismAvailable),
            Item("relay","Relay-12","Auxiliary transceiver",Cargo.Relay,1,202,RelayAvailable),
            Item("sample","Sample-03","Observation only",Cargo.Sample,2,282,null),
            Label("M A N I F E S T   /   0 3",10,Muted,17,373)
        ).Size(258,400).Bg("#152630").Place(left:26,top:94),

        // Reactor/HUD view (the particles are decoration, not physics).
        Overlay("reactor",
            Panel("drift").Size(322,400).Gradient("#203C44","#13232F",90)
                .Particles("#C8B7E5E2",spacing:30,speed:18),
            Skin(322,400),
            Label("02  /  POWER ARRAY",12,Gold,16,19,true),
            Label("Solar regulator",23,Ink,16,42,true),
            Circle(190).Border("#53717B").Place(left:66,top:94),
            Circle(156).Border("#34565C").Place(left:83,top:111),
            ProgressRing("charge").Progress(Charge).Size(179).Arc(start:135,sweep:270,thickness:11)
                .Segments(27,gap:3).ProgressColors(Teal,"#3D565E").Place(left:71,top:99),
            Text(ChargeLabel,45,TextWeight.Bold,Ink).Width(172).TextAlign(TextAlignment.Center).Place(left:75,top:151),
            Text("CHARGE",10,TextWeight.Bold,Muted).Width(172).TextAlign(TextAlignment.Center).Place(left:75,top:210),
            Label("ENERGY RESERVE",11,Muted,20,314,true),
            Text(EnergyLabel,14,TextWeight.Bold,Teal).Place(right:19,top:310),
            ProgressBar("energy").Progress(Energy).Size(282,19).Segments(18,gap:3)
                .ProgressColors(Teal,"#435961").Trail(Gold,durationMs:500,delayMs:100).Place(left:20,top:341),
            Label("CONTINUOUS MONITORING",10,Muted,20,373)
        ).Size(322,400).Place(left:294,top:94),

        // Actual typed target slots
        Overlay("bays",
            Skin(244,400),
            Label("03  /  DOCK",12,Gold,16,19,true),
            Label("Commission",23,Ink,16,42,true),
            Label("Install by compatibility.",11,Muted,16,77),
            Bay("spectral","SPECTRAL BAY", "Receives Prism modules", Spectral,Cargo.Prism,103),
            Bay("aux","AUXILIARY BAY", "Receives Relay modules",Aux,Cargo.Relay,226),
            Button("Run calibration",Sample,"calibrate").Size(214,40).Bg("#E6BA72").Color("#14232D")
                .Round(8).Font(13,TextWeight.Bold).Place(left:15,top:348)
        ).Size(244,400).Bg("#152630").Place(left:630,top:94),

        Rule(848,26,511),
        Label("LAST EVENT",10,Muted,27,530,true),
        Text(Status,13,TextWeight.Normal,Ink).Place(left:110,top:528),
        Label("FIELD SYSTEM  /  v.16",10,Muted,756,530)
    ).Size(Width,Height).Bg(Deep);
}
