using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using TradeRelay.Desktop.Views;

namespace TradeRelay.Desktop;

/// <summary>
/// Initializes the Avalonia application and resolves its main window from dependency injection.
/// </summary>
public sealed partial class App(IServiceProvider services) : Application
{
    private readonly IServiceProvider _services =
        services ?? throw new ArgumentNullException(nameof(services));

    internal Action? StartServices { get; set; }

    /// <inheritdoc />
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    /// <inheritdoc />
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = _services.GetRequiredService<MainWindow>();
            desktop.MainWindow.Opened += (_, _) => StartServices?.Invoke();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
