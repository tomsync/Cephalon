using Microsoft.Extensions.Localization;
using System;
using System.Collections.Generic;
using System.Text;

namespace Cephalon.Extensions.Classes;

/// <summary>
/// Non-generic static holder for IStringLocalizer to share across all ResultModel&lt;T&gt; instances.
/// </summary>
internal static class ResultModelLocalizer
{
    private static IStringLocalizer? _localizer;

    public static void Initialize(IStringLocalizer localizer)
    {
        _localizer = localizer ?? throw new ArgumentNullException(nameof(localizer));
    }

    public static IStringLocalizer? Instance => _localizer;
}