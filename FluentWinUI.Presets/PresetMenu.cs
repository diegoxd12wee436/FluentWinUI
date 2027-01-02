using FluentWinUI.Core;
using FluentWinUI.Skia;
using static FluentWinUI.Core.Fluent;

namespace FluentWinUI.Presets;

public enum MenuMotion { HamburgerToX, BubbleTabBar, SidebarCollapse, RadialMenu, CascadeDropdown, BreadcrumbExpand, BottomSheetMenu, FlipMenu3D, ContextMenu, CommandPalette, LabelTabExpand, HideOnScrollBar, DockMagnify, DrillDownMenu, WormPagination, BouncyTabIcons, SideRailMarker, KebabPop, SwipeTabs, ChipScroller }

public sealed record PresetItem(string Label, params PresetItem[] Children)
{
    public string? Glyph { get; init; }
}

/// <summary>Reusable control, not a menu painted into an inaccessible bitmap. Underlying options use Fluent buttons.</summary>
public sealed partial class PresetMenu
{
    sealed record Entry(string Label,int Parent,int Ordinal,string Glyph);
    readonly List<Entry> entries=[];
    readonly HashSet<int> branches=[];
    readonly State<int> version=new(0);
    readonly Action wake;
    readonly Func<bool> reduced;
    readonly Action<int,string>?[] placeholder=[]; // no menu callbacks are subscribed to static events
    int parent=-1,selected=-1,hover=-1,previous=-1,windowStart,focusAfterLanding=-1;
    bool detached,open,closing;
    long focusRevision;
    internal long OpenRevision {get;private set;}
    internal event Action? Detached;
    internal bool IsCurrent(long revision)=>!detached && revision==OpenRevision;
    void RequestFocus(string id)
    {
        var state=OpenRevision;var ticket=++focusRevision;
        foreach(var notify in Delegate.EnumerateInvocationList(FocusRequested))
        {
            if(!IsCurrent(state)||ticket!=focusRevision)return;
            notify(id);
        }
    }
    float progress=1,openingFrom,openingTo,opening=1;
    string filter="";
    double scroll;
    Action<int,string>? onSelect;
    public string Id {get;}
    public MenuMotion Pattern {get;}
    public bool IsOpen=>open;
    public int SelectedIndex=>selected;
    public string? SelectedLabel=>selected<0?null:entries[selected].Label;
    public bool IsAnimating=>progress<1;
    public string Query=>filter;
    public int ItemCount=>entries.Count;
    public event Action<string>? FocusRequested;
    public event Action? CloseRequested;
    bool Toggleable=>Pattern is MenuMotion.HamburgerToX or MenuMotion.SidebarCollapse or MenuMotion.RadialMenu or MenuMotion.CascadeDropdown or MenuMotion.BreadcrumbExpand or MenuMotion.BottomSheetMenu or MenuMotion.FlipMenu3D or MenuMotion.ContextMenu or MenuMotion.CommandPalette or MenuMotion.DrillDownMenu or MenuMotion.KebabPop;
    bool Windowed=>Pattern is MenuMotion.ChipScroller or MenuMotion.SwipeTabs;
    bool IsVertical=>Pattern is MenuMotion.SidebarCollapse or MenuMotion.CascadeDropdown or MenuMotion.HamburgerToX or MenuMotion.BottomSheetMenu or MenuMotion.FlipMenu3D or MenuMotion.ContextMenu or MenuMotion.CommandPalette or MenuMotion.DrillDownMenu or MenuMotion.SideRailMarker or MenuMotion.KebabPop;
    bool InLevel(int i)=>entries[i].Parent==parent;
    string Key(int i)=>$"{Id}-option-{i}";
    bool Matches(int i)=>InLevel(i) && (Pattern!=MenuMotion.CommandPalette || entries[i].Label.Contains(filter,StringComparison.OrdinalIgnoreCase));
    int WindowSize=>Pattern==MenuMotion.SwipeTabs?1:3;
    bool InWindow(int i)=>!Windowed || (entries[i].Ordinal>=windowStart && entries[i].Ordinal<windowStart+WindowSize);
    bool Visible(int i){ _=version.Value;return (open || closing) && Matches(i) && InWindow(i); }
    bool MovesDuringOpening=>Pattern is MenuMotion.CascadeDropdown or MenuMotion.BottomSheetMenu or MenuMotion.KebabPop or MenuMotion.SidebarCollapse or MenuMotion.RadialMenu or MenuMotion.BreadcrumbExpand or MenuMotion.FlipMenu3D;
    bool Interactive(int i)=>!detached && open && Matches(i) && InWindow(i) && (!MovesDuringOpening || opening>=.999f);
    void FocusOption(int i)
    {
        if(!open || detached)return;
        if(MovesDuringOpening && opening<.999f)focusAfterLanding=i;
        else RequestFocus(Key(i));
    }
    internal PresetMenu(string id,MenuMotion pattern,PresetItem[] items,Action wake,Func<bool> reduced)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);if(!Enum.IsDefined(pattern))throw new ArgumentOutOfRangeException(nameof(pattern));
        ArgumentNullException.ThrowIfNull(items);if(items.Length==0)throw new ArgumentException("Provide at least one item.");
        Id=id;Pattern=pattern;this.wake=wake;this.reduced=reduced;
        void Add(PresetItem[] level,int owner,int depth)
        {
            if(depth>12)throw new ArgumentException("Menu exceeds 12 levels.");
            for(int i=0;i<level.Length;i++)
            {
                var item=level[i]??throw new ArgumentException("Null menu item."); ArgumentException.ThrowIfNullOrWhiteSpace(item.Label);
                if(entries.Count>=128)throw new ArgumentException("Menu exceeds 128 entries.");
                int index=entries.Count;entries.Add(new(item.Label,owner,i,item.Glyph??System.Globalization.StringInfo.GetNextTextElement(item.Label)));
                if(item.Children==null) throw new ArgumentException("Null children.");
                if(item.Children.Length>0)
                {
                    branches.Add(index);
                    if(Pattern!=MenuMotion.DrillDownMenu)throw new ArgumentException("Children belong to DrillDownMenu.");
                    Add(item.Children,index,depth+1);
                }
            }
        }
        Add(items,-1,0);
        if(Pattern==MenuMotion.RadialMenu && entries.Count>8)throw new ArgumentException("Radial menus support up to eight items.");
        open=!Toggleable;opening=openingTo=open?1:0;
        if(!Toggleable)selected=0;
    }
    public PresetMenu OnSelect(Action<int,string> handler){ ArgumentNullException.ThrowIfNull(handler);onSelect=handler;return this; }
    public void Toggle(){if(open)Close();else Open();}
    public void Open()
    {
        if(detached||open)return;
        long ticket=++OpenRevision;
        open=true;closing=false;Start(1);
        if(IsCurrent(ticket) && Pattern==MenuMotion.CommandPalette)RequestFocus(Id+"-query");
    }
    public void Close()
    {
        if(detached||!open || (!Toggleable&&Pattern!=MenuMotion.HideOnScrollBar))return;
        long ticket=++OpenRevision;
        open=false;closing=true;hover=-1;focusAfterLanding=-1;Start(0);
        // Listeners may reopen, remove, or replace this menu synchronously.
        foreach(var notify in Delegate.EnumerateInvocationList(CloseRequested))
        {
            if(!IsCurrent(ticket))return;
            notify();
        }
        if(IsCurrent(ticket))RequestFocus(Id+"-toggle");
    }
    public void Back(){if(detached)return;if(Pattern==MenuMotion.DrillDownMenu && parent>=0){int old=parent;parent=entries[parent].Parent;Start(1);RequestFocus(Key(old));}else Close();}
    public void Filter(string text){ArgumentNullException.ThrowIfNull(text);if(detached || Pattern!=MenuMotion.CommandPalette || filter==text)return;filter=text;version.Value++;wake();}
    /// <summary>Pass the scroll offset in DIPs from the owner; the retained handle also allows a keyboard user to reopen.</summary>
    public void ScrollTo(double offset)
    {
        if(!double.IsFinite(offset))throw new ArgumentOutOfRangeException(nameof(offset));
        if(detached||Pattern!=MenuMotion.HideOnScrollBar)return;
        offset=Math.Max(0,offset);
        if(offset==0||offset<=scroll-8){scroll=offset;Open();}
        else if(offset>=scroll+8){scroll=offset;Close();}
    }
    public void Next()=>Move(1);
    public void Previous()=>Move(-1);
    void Move(int delta)
    {
        if(detached||!open)return;
        if(Windowed)
        {
            int count=entries.Count;
            int next=Math.Clamp(windowStart+delta,0,Math.Max(0,count-WindowSize));if(next==windowStart)return;
            windowStart=next;
            if(Pattern==MenuMotion.SwipeTabs){previous=selected;selected=next;Start(1);onSelect?.Invoke(next,entries[next].Label);}
            else Start(1);
            return;
        }
        int at=selected>=0&&Matches(selected)?selected:(delta>0?-1:entries.Count);
        for(at+=delta;at>=0&&at<entries.Count;at+=delta) if(Matches(at)){FocusOption(at);return;}
    }
    void FocusNear(int at,int direction)
    {
        for(int i=at+direction;i>=0&&i<entries.Count;i+=direction)
            if(Matches(i))
            {
                if(Windowed&&!InWindow(i)){windowStart=Math.Clamp(entries[i].Ordinal-(direction>0?WindowSize-1:0),0,Math.Max(0,entries.Count-WindowSize));Start(1);}
                FocusOption(i);return;
            }
    }
    public bool Choose(int index)
    {
        if(detached||index<0||index>=entries.Count||!Interactive(index))return false;
        if(Pattern==MenuMotion.DrillDownMenu && branches.Contains(index))
        {parent=index;Start(1);FocusNear(index,1);return true;}
        previous=selected;selected=index;
        if(Toggleable&&Pattern!=MenuMotion.SidebarCollapse&&Pattern!=MenuMotion.BreadcrumbExpand)Close();else Start(1);
        onSelect?.Invoke(index,entries[index].Label);return true;
    }
    void Hover(int index,bool inside)
    {
        if(detached || Pattern!=MenuMotion.DockMagnify)return;
        int target=inside?index:(hover==index?-1:hover);if(target==hover)return;previous=hover;hover=target;Start(1);
    }
    void Start(float target)
    {
        openingFrom=opening; openingTo=target; progress=0;
        if(reduced())Finish();else version.Value++;
        wake();
    }
    internal void Advance(double milliseconds)
    {
        if(detached || progress>=1)return;
        progress=Math.Clamp(progress+(float)(milliseconds/260),0,1);float smooth=progress*progress*(3-2*progress);
        opening=openingFrom+(openingTo-openingFrom)*smooth;if(progress>=1)Finish();
    }
    internal void Finish()
    {
        if(detached)return;
        progress=1; opening=openingTo;closing=false;version.Value++;
        int focus=focusAfterLanding;focusAfterLanding=-1;
        if(focus>=0 && Interactive(focus))RequestFocus(Key(focus));
    }
    internal void Detach()
    {
        detached=true;focusAfterLanding=-1;ink?.Dispose();ink=null;onSelect=null;
        FocusRequested=null;CloseRequested=null;closing=false;progress=1;
        var detach=Detached;Detached=null;detach?.Invoke();
    }
    bool HasTransientControls=>Toggleable || Pattern==MenuMotion.HideOnScrollBar;
    string ToggleLabel()=>Pattern switch{
        MenuMotion.HamburgerToX=>open?"Cerrar menú":"Menú", MenuMotion.KebabPop=>"Opciones",MenuMotion.ContextMenu=>"Acciones",
        MenuMotion.CommandPalette=>"Buscar comandos", MenuMotion.SidebarCollapse=>open?"Contraer barra":"Expandir barra",
        MenuMotion.BreadcrumbExpand=>open?"Ocultar ruta":"Ver ruta", MenuMotion.BottomSheetMenu=>"Opciones de la hoja",
        MenuMotion.DrillDownMenu=>parent<0?"Explorar":"Volver",MenuMotion.HideOnScrollBar=>open?"Ocultar barra":"Mostrar barra",
        MenuMotion.FlipMenu3D=>"Girar menú",MenuMotion.RadialMenu=>"Menú radial",_=>"Opciones"};
    void ToggleOrBack(){if(Pattern==MenuMotion.DrillDownMenu&&parent>=0&&open)Back();else Toggle();}

    public FluentElement Build()=>BuildView(true);
    public FluentElement PopupContent()=>BuildView(false);
    FluentElement BuildView(bool showTrigger)
    {
        ObjectDisposedException.ThrowIf(detached,this);
        var root=VStack(Id,6).Bind(version);
        if(HasTransientControls && showTrigger)
        {
            var toggle=Button(ToggleLabel(),ToggleOrBack,Id+"-toggle").Text(()=>{_=version.Value;return ToggleLabel();})
              .Height(40).Round(10).OnKey(FluentKey.Escape,Back).OnKey(FluentKey.Down,()=>{Open();FocusNear(-1,1);});
            if(Pattern is MenuMotion.HamburgerToX or MenuMotion.KebabPop)toggle.Draw(PaintHandle);
            root.Child(toggle);
        }
        if(Pattern==MenuMotion.CommandPalette)
        {
            var query=TextBox(Id+"-query","Buscar comandos").Placeholder("Escribe para filtrar…").OnChange(Filter);
            query.Text=filter;
            root.Child(query.Visible(()=>{_=version.Value;return open;}).OnKey(FluentKey.Escape,Close).OnKey(FluentKey.Down,()=>FocusNear(-1,1)));
        }
        FluentElement group=Pattern==MenuMotion.RadialMenu?Panel(Id+"-items").Grid("*,*,*",4,rows:"*,*,*").Height(196).MaxWidth(310):IsVertical?VStack(Id+"-items",4):HStack(Id+"-items",4);
        // Keep a horizontal index along one axis even in compact windows.
        group.Visible(()=>{_=version.Value;return open||closing;});
        for(int i=0;i<entries.Count;i++)
        {
            int index=i;
            var item=Button(entries[i].Label,()=>Choose(index),Key(i))
              .AutomationName(entries[i].Label).Height(42).Round(11)
              .Visible(()=>Visible(index)).Enabled(()=>{_=version.Value;return Interactive(index);})
              .OnKey(FluentKey.Escape,Back).OnKey(FluentKey.Left,()=>FocusNear(index,-1)).OnKey(FluentKey.Right,()=>FocusNear(index,1))
              .OnKey(FluentKey.Up,()=>FocusNear(index,-1)).OnKey(FluentKey.Down,()=>FocusNear(index,1))
              .OnKey(FluentKey.Home,()=>FocusNear(-1,1)).OnKey(FluentKey.End,()=>FocusNear(entries.Count,-1))
              .Draw(c=>PaintOption(c,index));
            if(Pattern==MenuMotion.FlipMenu3D)item.Text(()=>{_=version.Value;return opening>=.999f?entries[index].Label:"";}).Bg("#00000000");
            if(Pattern==MenuMotion.LabelTabExpand)item.Text(()=>{_=version.Value;return selected==index?entries[index].Label:entries[index].Glyph;});
            if(Pattern==MenuMotion.BouncyTabIcons)item.Text(entries[index].Label);
            if(Pattern is MenuMotion.CascadeDropdown or MenuMotion.BottomSheetMenu or MenuMotion.KebabPop or MenuMotion.SidebarCollapse or MenuMotion.RadialMenu or MenuMotion.BreadcrumbExpand)
            {
                // Moving controls have no active mismatched hit target until they land.
                item.Enabled(()=>{_=version.Value;return Interactive(index)&&opening>=.999f;});
                item.Translate(()=>Pattern switch {
                    MenuMotion.SidebarCollapse => (-28*(1-opening),0),
                    MenuMotion.BottomSheetMenu => (0,40*(1-opening)),
                    MenuMotion.CascadeDropdown => (0,-12*(1-opening)),
                    MenuMotion.BreadcrumbExpand => (-12*(1-opening),0),
                    MenuMotion.RadialMenu => (Math.Cos(2*Math.PI*index/entries.Count-Math.PI/2)*-68*(1-opening), Math.Sin(2*Math.PI*index/entries.Count-Math.PI/2)*-68*(1-opening)),
                    _ => (0,8*(1-opening))
                });
                if(Pattern==MenuMotion.KebabPop)item.Scale(()=>.72+.28*opening);
            }
            if(Pattern==MenuMotion.DockMagnify)item.OnPointer(e=>{if(e.Kind==ElementPointerEventKind.Entered || e.Kind==ElementPointerEventKind.Exited)Hover(index,e.Kind==ElementPointerEventKind.Entered);});
            if(Pattern==MenuMotion.RadialMenu)
            {
                int slot=(int)Math.Round((double)i*8/entries.Count)%8;
                var (row,column)=slot switch{0=>(0,1),1=>(0,2),2=>(1,2),3=>(2,2),4=>(2,1),5=>(2,0),6=>(1,0),_=>(0,0)};
                item.Cell(row,column).HAlign(Align.Stretch).VAlign(Align.Center);
            }
            else if(!IsVertical) item.Grow();
            if(Pattern is MenuMotion.CascadeDropdown or MenuMotion.BottomSheetMenu or MenuMotion.KebabPop or MenuMotion.FlipMenu3D or MenuMotion.SidebarCollapse)
                item.Opacity(()=>Pattern==MenuMotion.CascadeDropdown ? Math.Clamp(opening*(1+Math.Min(8,entries.Count)*.065)-Math.Min(index,8)*.065,0,1):opening);
            if(Windowed)item.OnSwipe(SwipeDirection.Left,Next).OnSwipe(SwipeDirection.Right,Previous);
            group.Child(item);
        }
        if(Windowed) root.Child(HStack(6,Button("Anterior",Previous,Id+"-prev").Height(36),Button("Siguiente",Next,Id+"-next").Height(36)));
        if(Pattern==MenuMotion.CommandPalette)
            group.Child(Text("Sin resultados").Visible(()=>{_=version.Value;return !entries.Exists(n=>n.Label.Contains(filter,StringComparison.OrdinalIgnoreCase));}));
        root.Child(group);
        return root;
    }
}
