using Zoorce.Web.UI.Abstractions.Navigation;

namespace Starling.Samples.Dashboard.Infrastructure;

public sealed class DashboardNavigationProvider : INavigationProvider
{
    public IReadOnlyList<NavigationItem> GetItems() =>
    [
        new("Balance map", "/", "◉", MatchMode: NavigationMatchMode.Exact)
    ];
}
