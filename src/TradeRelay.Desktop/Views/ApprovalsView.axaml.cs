using Avalonia.Controls;

namespace TradeRelay.Desktop.Views;

public sealed partial class ApprovalsView : UserControl
{
    public ApprovalsView()
    {
        InitializeComponent();
        SizeChanged += (_, _) => ApplyLayout(Bounds.Width < 720);
    }

    private void ApplyLayout(bool stacked)
    {
        Configure(PlanSplit, PlanListPanel, PlanDetailPanel, stacked);
        Configure(LiveSplit, LiveListPanel, LiveDetailPanel, stacked);
    }

    private static void Configure(Grid grid, Control list, Control detail, bool stacked)
    {
        grid.ColumnDefinitions = new ColumnDefinitions(stacked ? "*" : "300,*");
        grid.RowDefinitions = new RowDefinitions(stacked ? "210,*" : "*");
        grid.ColumnSpacing = stacked ? 0 : 14;
        grid.RowSpacing = stacked ? 14 : 0;
        Grid.SetColumn(list, 0);
        Grid.SetRow(list, 0);
        Grid.SetColumn(detail, stacked ? 0 : 1);
        Grid.SetRow(detail, stacked ? 1 : 0);
    }
}
