using Microsoft.AspNetCore.Components.Routing;

namespace Nezaapp.Shared.Models;

public sealed record NavigationLinkItem(
    string Href,
    string Text,
    string Icon,
    NavLinkMatch Match = NavLinkMatch.Prefix);
