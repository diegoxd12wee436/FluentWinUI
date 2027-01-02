// Only the native boundaries of the production Popups partial are doubled; menus/stage are real.
using FluentWinUI.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;

namespace Windows.Foundation { public readonly record struct Point(double X, double Y); }
namespace Windows.System { public enum VirtualKey { K } public enum VirtualKeyModifiers { Control } }
namespace Microsoft.UI.Xaml {
    public class Window {
        public object? Content { get;set; }
        public event Action<object,WindowEventArgs> Closed {add{} remove{}}
    }
    public class WindowEventArgs; public class RoutedEventArgs;public class SizeChangedEventArgs;
    public class XamlRoot { public double RasterizationScale=>1; }
    public class DispatcherQueue {
        readonly Queue<Action> actions=new();
        public bool TryEnqueue(Action callback){actions.Enqueue(callback);return true;}
        public void Drain(){while(actions.TryDequeue(out var callback))callback();}
    }
    public class UIElement {
        public event Action<UIElement, ContextRequestedEventArgs>? ContextRequested;
        public ContextRequestedEventArgs Context() { var e = new ContextRequestedEventArgs(); ContextRequested?.Invoke(this, e); return e; }
        public int ContextListeners => ContextRequested?.GetInvocationList().Length ?? 0;
    }
    public class FrameworkElement : UIElement {
        public DispatcherQueue DispatcherQueue {get;}=new();
        public XamlRoot? XamlRoot=>null; public bool IsLoaded=>false;
        public event Action<object,RoutedEventArgs> Loaded {add{} remove{}}
        public event Action<object,RoutedEventArgs> Unloaded {add{} remove{}}
        public event Action<object,SizeChangedEventArgs> SizeChanged {add{} remove{}}
        public List<KeyboardAccelerator> KeyboardAccelerators { get; } = [];
        public double ActualWidth => 400; public double ActualHeight => 300;
    }
}
namespace Microsoft.UI.Xaml.Input {
    public class ContextRequestedEventArgs {
        public bool TryGetPosition(FrameworkElement target, out Point p) { p = new(10, 10); return true; }
        public bool Handled { get; set; }
    }
    public class KeyboardAccelerator {
        public global::Windows.System.VirtualKey Key {get;set;} public global::Windows.System.VirtualKeyModifiers Modifiers {get;set;}
        public event Action<KeyboardAccelerator, KeyboardAcceleratorInvokedEventArgs>? Invoked;
        public KeyboardAcceleratorInvokedEventArgs Press() { var e = new KeyboardAcceleratorInvokedEventArgs(); Invoked?.Invoke(this,e); return e; }
    }
    public class KeyboardAcceleratorInvokedEventArgs { public bool Handled {get;set;} }
}
namespace Microsoft.UI.Xaml.Controls.Primitives {
    public enum FlyoutPlacementMode { Top }
    public class FlyoutShowOptions { public Point Position {get;set;} }
}
namespace Microsoft.UI.Xaml.Controls {
    public class Flyout {
        public static readonly List<Flyout> Created = [];
        public static Action? OnHide;
        public Flyout() => Created.Add(this);
        public object? Content {get;set;} public Primitives.FlyoutPlacementMode Placement {get;set;}
        public event Action<object?,object>? Opened, Closed;
        public bool Visible {get;private set;} public int ShowCount {get;private set;}
        public void ShowAt(FrameworkElement anchor, Primitives.FlyoutShowOptions? options=null) { Visible=true; ShowCount++; Opened?.Invoke(this,EventArgs.Empty); }
        public void Hide() { if(!Visible)return; Visible=false; var callback=OnHide; OnHide=null;callback?.Invoke(); Closed?.Invoke(this,EventArgs.Empty); }
        public Action DelayedOpened() { var handlers=Opened;return ()=>handlers?.Invoke(this,EventArgs.Empty); }
        public Action DelayedClosed() { var handlers=Closed;return ()=>handlers?.Invoke(this,EventArgs.Empty); }
    }
    public class ScrollViewerViewChangedEventArgs { }
    public class ScrollViewer {
        public double VerticalOffset {get;set;}
        public event Action<object?,ScrollViewerViewChangedEventArgs>? ViewChanged;
        public int Listeners => ViewChanged?.GetInvocationList().Length ?? 0;
        public void Fire() => ViewChanged?.Invoke(this,new());
    }
}
namespace Windows.UI.ViewManagement {
    public class UISettingsAnimationsEnabledChangedEventArgs;
    public class UISettings {
        public bool AnimationsEnabled=>true;
        public event Action<UISettings,UISettingsAnimationsEnabledChangedEventArgs> AnimationsEnabledChanged {add{} remove{}}
    }
}
namespace FluentWinUI.Hosting {
    public class AnimationTickLease:IDisposable {public void SetActive(bool active){} public void Dispose(){} }
    public class FluentHost: FrameworkElement, IFluentParent {
        internal FluentWinUI.Core.RenderScene? SharedSourceScene => null;
        public double Width {get;set;} public double Height {get;set;}
        public int RenderProfile {get;set;} public FluentPalette? PaletteOverride {get;set;}
        public FluentPalette Palette => FluentPalette.Light;
        public RenderNode? Root {get;private set;}
        public static Action? OnMount;
        public void Mount(FluentElement element) { element.Apply(this);var callback=OnMount;OnMount=null;callback?.Invoke(); }
        public void Add(RenderNode node)=>Root=node;
        public void Unmount()=>Root=null;
        public readonly List<string> FocusLog=[];
        public void FocusElement(string id)=>FocusLog.Add(id);
        public AnimationTickLease CreateAnimationTick(Action<TimeSpan> tick)=>new();
        public event EventHandler PaletteChanged {add{} remove{}}
        public void InvalidateDrawing() {}
    }
}
namespace FluentWinUI.Presets.WinUI {
    public sealed partial class PresetWindowView {
        public PresetWindowView():this(new Window()){}
        public void FlushFocus()=>host.DispatcherQueue.Drain();
        public List<string> FocusLog {get{FlushFocus();return (popupHost??host).FocusLog;}}
    }
}
