using System.Collections;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using static FluentWinUI.Tests.ScrollScenario;

namespace FluentWinUI.Tests;

internal sealed class XamlScrollProbe
{
    private readonly ListView _list = new()
    {
        Height = ViewHeight, Margin = new Thickness(24), Padding = new Thickness(0),
        VerticalAlignment = VerticalAlignment.Top, UseLayoutRounding = false,
        SelectionMode = ListViewSelectionMode.None, IsItemClickEnabled = true,
        IsSwipeEnabled = false, IsTabStop = false, ItemsSource = new Rows(),
        ItemContainerStyle = (Style)XamlReader.Load("""
            <Style xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="ListViewItem">
              <Setter Property="Padding" Value="12,0"/>
              <Setter Property="Margin" Value="0"/>
              <Setter Property="MinHeight" Value="0"/>
              <Setter Property="Height" Value="38"/>
              <Setter Property="UseLayoutRounding" Value="False"/>
              <Setter Property="FontFamily" Value="Segoe UI"/>
              <Setter Property="FontSize" Value="15"/>
              <Setter Property="Foreground" Value="#202020"/>
              <Setter Property="HorizontalContentAlignment" Value="Left"/>
              <Setter Property="VerticalContentAlignment" Value="Center"/>
              <Setter Property="Template">
                <Setter.Value>
                  <ControlTemplate TargetType="ListViewItem">
                    <ContentPresenter Content="{TemplateBinding Content}" Background="{TemplateBinding Background}"
                       Padding="{TemplateBinding Padding}" VerticalContentAlignment="Center"
                       HorizontalContentAlignment="Left"/>
                  </ControlTemplate>
                </Setter.Value>
              </Setter>
            </Style>
            """)
    };
    private ScrollViewer? _viewer;
    private ItemsStackPanel? _panel;

    internal XamlScrollProbe()
    {
        var even = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 255, 255, 255));
        var odd = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 242, 242, 242));
        _list.ContainerContentChanging += (_, e) =>
        {
            if (!e.InRecycleQueue)
                e.ItemContainer.Background = e.ItemIndex % 2 == 0 ? even : odd;
        };
        _list.ItemClick += (_, _) => ActivateRow();
    }

    internal FrameworkElement Root => new Grid { RequestedTheme = ElementTheme.Light, Children = { _list } };

    internal void Move(double offset) => _viewer!.ChangeView(null, offset, null, true);

    internal Sample Read()
    {
        _viewer ??= FindViewer(_list);
        _panel ??= _list.ItemsPanelRoot as ItemsStackPanel;
        if (_viewer is null || _panel is null)
            return default;
        return new(_viewer.VerticalOffset, _viewer.ScrollableHeight, _viewer.ViewportWidth,
            _viewer.ViewportHeight, _panel.FirstVisibleIndex, _panel.LastVisibleIndex,
            _panel.LastCacheIndex - _panel.FirstCacheIndex + 1);
    }

    internal void ValidateRow(int index, double width)
    {
        if (_list.ContainerFromIndex(index) is not ListViewItem item || item.Content as string != Label(index) ||
            Math.Abs(item.ActualHeight - RowHeight) > 0.01 || Math.Abs(item.ActualWidth - width) > 1)
            throw new InvalidOperationException($"XAML row {index} mismatch: {(_list.ContainerFromIndex(index) as ListViewItem)?.ActualWidth} × {(_list.ContainerFromIndex(index) as ListViewItem)?.ActualHeight}, expected {width} × {RowHeight}.");
    }

    private static ScrollViewer? FindViewer(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is ScrollViewer viewer)
                return viewer;
            if (FindViewer(child) is { } nested)
                return nested;
        }
        return null;
    }

    // Expose indexed access to the native panel without allocating 100,000 labels.
    private sealed partial class Rows : IList<object>
    {
        public int Count => RowCount;
        public bool IsReadOnly => true;
        public object this[int index]
        {
            get => (uint)index < RowCount ? Label(index) : throw new ArgumentOutOfRangeException(nameof(index));
            set => throw new NotSupportedException();
        }
        public int IndexOf(object item) => item is string s && s.StartsWith("Elemento ", StringComparison.Ordinal) &&
            int.TryParse(s.AsSpan(9), out int n) && n > 0 && n <= Count && Label(n - 1) == s ? n - 1 : -1;
        public bool Contains(object item) => IndexOf(item) >= 0;
        public IEnumerator<object> GetEnumerator() => Enumerable.Range(0, Count).Select(Label).GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        public void CopyTo(object[] array, int start)
        {
            for (int i = 0; i < Count; i++)
                array[start + i] = this[i];
        }
        public void Clear() => throw new NotSupportedException();
        public void Add(object item) => throw new NotSupportedException();
        public void Insert(int index, object item) => throw new NotSupportedException();
        public bool Remove(object item) => throw new NotSupportedException();
        public void RemoveAt(int index) => throw new NotSupportedException();
    }
}
