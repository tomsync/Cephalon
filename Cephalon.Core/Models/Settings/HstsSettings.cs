using System;
using System.Collections.Generic;
using System.Text;

namespace Cephalon.Core.Models.Settings;

/// <summary>
/// Represents configuration settings for HTTP Strict Transport Security (HSTS) headers.
/// </summary>
/// <remarks>Use this class to control how HSTS is applied to HTTP responses, including enabling or disabling
/// HSTS, specifying the maximum age, and configuring directives such as 'includeSubDomains' and 'preload'. These
/// settings determine how browsers enforce secure connections to your site and its subdomains. Adjust the properties to
/// match your application's security requirements.</remarks>
public class HstsSettings
{
    /// <summary>
    /// Gets or sets a value indicating whether HSTS is enabled.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Gets or sets the force directive for the Strict-Transport-Security header.
    /// </summary>
    public bool Force { get; set; }

    /// <summary>
    /// Gets or sets the max age of the Strict-Transport-Security header in days.
    /// </summary>
    public int MaxAgeInDays { get; set; } = 180;

    /// <summary>
    /// Gets or sets a value indicating whether the includeSubDomain directive is added to the
    /// Strict-Transport-Security header.
    /// </summary>
    public bool IncludeSubDomains { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether the preload directive is added to the
    /// Strict-Transport-Security header.
    /// </summary>
    public bool Preload { get; set; } = true;
}