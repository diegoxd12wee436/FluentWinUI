using FluentWinUI.Hosting;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;
using Windows.System;
namespace FluentWinUI.Presets.WinUI;

public sealed partial class PresetWindowView
{
    FluentHost? popupHost;
    Flyout? popup;
    PresetMenu? popupMenu;
    readonly List<Action> unbind=[];
    /// <summary>Follows the real scroll offset; small trackpad jitter does not toggle the bar.</summary>
    public void AttachScrollBar(ScrollViewer scroll,PresetMenu menu)
    {
        ObjectDisposedException.ThrowIf(disposed,this);ArgumentNullException.ThrowIfNull(scroll);ArgumentNullException.ThrowIfNull(menu);if(!Stage.Owns(menu))throw new ArgumentException("Menu belongs to another stage.",nameof(menu));
        if(menu.Pattern!=MenuMotion.HideOnScrollBar)throw new ArgumentException("Choose HideOnScrollBar.",nameof(menu));
        void Changed(object? sender,ScrollViewerViewChangedEventArgs e)=>menu.ScrollTo(scroll.VerticalOffset);
        scroll.ViewChanged+=Changed;unbind.Add(()=>scroll.ViewChanged-=Changed);
    }
    /// <summary>Bottom-edge sheet with native light dismiss, not a dropdown attached to an arbitrary button.</summary>
    public void ShowBottomSheet(PresetMenu menu)
    {
        ObjectDisposedException.ThrowIf(disposed,this);ArgumentNullException.ThrowIfNull(menu);if(!Stage.Owns(menu))throw new ArgumentException("Menu belongs to another stage.",nameof(menu));
        if(menu.Pattern!=MenuMotion.BottomSheetMenu)throw new ArgumentException("Choose BottomSheetMenu.",nameof(menu));
        ShowPopup(host,menu,new Point(host.ActualWidth*.5,Math.Max(0,host.ActualHeight-8)));
    }
    void Redraw(){if(disposed)return;host.InvalidateDrawing();if(popupHost is {} child){child.RenderProfile=host.RenderProfile;child.InvalidateDrawing();}}
    /// <summary>Anchors a native flyout at the requested point; supports right click and the context-menu key.</summary>
    public void AttachContextMenu(FrameworkElement target,PresetMenu menu)
    {
        ObjectDisposedException.ThrowIf(disposed,this);ArgumentNullException.ThrowIfNull(target);ArgumentNullException.ThrowIfNull(menu);if(!Stage.Owns(menu))throw new ArgumentException("Menu belongs to another stage.",nameof(menu));
        if(menu.Pattern!=MenuMotion.ContextMenu)throw new ArgumentException("Choose ContextMenu.",nameof(menu));
        void Requested(UIElement sender,ContextRequestedEventArgs args)
        {
            Point? p=args.TryGetPosition(target,out var position)?position:null;ShowPopup(target,menu,p);args.Handled=true;
        }
        target.ContextRequested+=Requested;unbind.Add(()=>target.ContextRequested-=Requested);
    }
    /// <summary>Ctrl+K by default. The host's real native text editor retains focus while filtering.</summary>
    public void AttachCommandPalette(FrameworkElement target,PresetMenu menu,VirtualKey key=VirtualKey.K)
    {
        ObjectDisposedException.ThrowIf(disposed,this);ArgumentNullException.ThrowIfNull(target);ArgumentNullException.ThrowIfNull(menu);if(!Stage.Owns(menu))throw new ArgumentException("Menu belongs to another stage.",nameof(menu));
        if(menu.Pattern!=MenuMotion.CommandPalette)throw new ArgumentException("Choose CommandPalette.",nameof(menu));
        var shortcut=new KeyboardAccelerator{Key=key,Modifiers=VirtualKeyModifiers.Control};
        shortcut.Invoked+=(s,e)=>{ShowPopup(target,menu);e.Handled=true;};
        target.KeyboardAccelerators.Add(shortcut);unbind.Add(()=>target.KeyboardAccelerators.Remove(shortcut));
    }
    /// <summary>WinUI owns light-dismiss, focus trapping and return-to-anchor semantics. No second dispatcher timer.</summary>
    public void ShowPopup(FrameworkElement anchor,PresetMenu menu,Point? point=null)
    {
        ObjectDisposedException.ThrowIf(disposed,this); ArgumentNullException.ThrowIfNull(anchor);ArgumentNullException.ThrowIfNull(menu);if(!Stage.Owns(menu))throw new ArgumentException("Menu belongs to another stage.",nameof(menu));
        if(popup!=null){if(ReferenceEquals(menu,popupMenu))return;ReleasePopup(true);}
        var content=new FluentHost{RenderProfile=host.RenderProfile,Width=Math.Min(menu.Pattern==MenuMotion.BottomSheetMenu?560:320,Math.Max(96,host.ActualWidth-32)),
            Height=Math.Min(Math.Max(48,host.ActualHeight-64),Math.Min(12,menu.ItemCount)*48+(menu.Pattern==MenuMotion.CommandPalette?60:10)),PaletteOverride=host.Palette};
        var surface=new Flyout{Content=content};
        if(menu.Pattern==MenuMotion.BottomSheetMenu)surface.Placement=FlyoutPlacementMode.Top;
        popup=surface;popupMenu=menu;popupHost=content;surface.Closed+=PopupClosed;surface.Opened+=PopupOpened;
        menu.CloseRequested+=HidePopup;
        try{menu.Open();content.Mount(menu.PopupContent().Scroll());if(point is {} position)surface.ShowAt(anchor,new FlyoutShowOptions{Position=position});else surface.ShowAt(anchor);}
        catch{ReleasePopup(true);throw;}
    }
    void HidePopup()=>popup?.Hide();
    void PopupOpened(object? sender,object e){if(popupMenu is {Pattern:MenuMotion.CommandPalette} m)Focus(m.Id+"-query");}
    void PopupClosed(object? sender,object e){if(ReferenceEquals(sender,popup))ReleasePopup(false);}
    void ReleasePopup(bool hide)
    {
        if(popup==null || popupMenu==null)return;
        var f=popup;var menu=popupMenu;var content=popupHost;popup=null;popupMenu=null;popupHost=null;
        f.Opened-=PopupOpened;f.Closed-=PopupClosed;menu.CloseRequested-=HidePopup;
        if(hide)f.Hide();content?.Unmount();f.Content=null;menu.Close();
    }
    void ReleaseBindings(){ReleasePopup(true);foreach(var detach in unbind)detach();unbind.Clear();}
}
