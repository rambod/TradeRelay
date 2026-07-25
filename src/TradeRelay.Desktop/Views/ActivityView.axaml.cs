using Avalonia.Controls;

namespace TradeRelay.Desktop.Views;

public sealed partial class ActivityView : UserControl
{
    public ActivityView()
    {
        InitializeComponent();
        SizeChanged += (_, _) => ApplyLayout(Bounds.Width < 720);
    }

    private void ApplyLayout(bool stacked)
    {
        ActivitySplit.ColumnDefinitions = new ColumnDefinitions(stacked ? "*" : "320,*");
        ActivitySplit.RowDefinitions = new RowDefinitions(stacked ? "210,*" : "*");
        ActivitySplit.ColumnSpacing = stacked ? 0 : 14;
        ActivitySplit.RowSpacing = stacked ? 14 : 0;
        Grid.SetColumn(ActivityListPanel, 0);
        Grid.SetRow(ActivityListPanel, 0);
        Grid.SetColumn(ActivityDetailPanel, stacked ? 0 : 1);
        Grid.SetRow(ActivityDetailPanel, stacked ? 1 : 0);
    }
}
