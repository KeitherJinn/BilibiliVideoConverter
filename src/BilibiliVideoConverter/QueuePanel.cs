using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace BilibiliVideoConverter;

// A recycling panel can retain the width of an offscreen item after a resize.
// Keep the row actions inside the current viewport, including at the minimum width.
public sealed class QueuePanel : VirtualizingStackPanel
{
    protected override Size ArrangeOverride(Size arrangeSize)
    {
        var size = base.ArrangeOverride(arrangeSize);
        foreach (UIElement child in InternalChildren)
        {
            if (child is not FrameworkElement row) continue;
            var slot = LayoutInformation.GetLayoutSlot(row);
            if (slot.IsEmpty || slot.Width <= arrangeSize.Width) continue;
            if (row.DesiredSize.Width > arrangeSize.Width)
                row.Measure(new Size(arrangeSize.Width, double.PositiveInfinity));
            row.Arrange(new Rect(0, slot.Y, arrangeSize.Width, slot.Height));
        }
        return size;
    }
}
