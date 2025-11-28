using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using System.Net;
using System.Text;
using System.Xml.Linq;

namespace Cephalon.Core.Transformers;

internal sealed class XmlCommentsDocumentTransformer : IOpenApiDocumentTransformer
{
    // Combined members from one or more XML doc files.
    // Key = xml "member" name (e.g. "P:Namespace.Type.Property")
    // Value = tuple of (Summary, Remarks, Example)
    private readonly Dictionary<string, (string? Summary, string? Remarks, string? Example)> _members;

    public XmlCommentsDocumentTransformer(string[]? xmlFiles = null)
    {
        _members = new Dictionary<string, (string? Summary, string? Remarks, string? Example)>(StringComparer.Ordinal);

        if (xmlFiles == null || xmlFiles.Length == 0)
        {
            xmlFiles = Directory.GetFiles(AppContext.BaseDirectory, "*.xml");
        }

        if (xmlFiles == null || xmlFiles.Length == 0) return;

        foreach (var xmlPath in xmlFiles)
        {
            if (string.IsNullOrWhiteSpace(xmlPath) || !File.Exists(xmlPath)) continue;

            try
            {
                var doc = XDocument.Load(xmlPath);
                var members = doc.Root?
                    .Element("members")?
                    .Elements("member")
                    .Select(m => new
                    {
                        Name = (string?)m.Attribute("name"),
                        Summary = (string?)m.Element("summary")?.Value,
                        Remarks = (string?)m.Element("remarks")?.Value,
                        Example = (string?)m.Element("example")?.Value
                    })
                    .Where(x => x.Name != null);

                if (members == null) continue;

                foreach (var m in members)
                {
                    // Keep the first occurrence if multiple files contain the same member.
                    if (!_members.ContainsKey(m.Name!))
                    {
                        _members[m.Name!] = (m.Summary, m.Remarks, m.Example);
                    }
                }
            }
            catch
            {
                // Ignore malformed XML files or IO errors - do not break doc generation.
            }
        }
    }

    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        if (_members.Count == 0 || document.Components?.Schemas == null) return Task.CompletedTask;

        foreach (var schemaKvp in document.Components.Schemas)
        {
            var schemaName = schemaKvp.Key;
            var schema = schemaKvp.Value;

            if (schema.Properties == null) continue;

            foreach (var propKvp in schema.Properties)
            {
                var propName = propKvp.Key;
                var propSchema = propKvp.Value;

                // Try to match XML member names in a case-insensitive way and account for JSON naming policies
                string? matchKey = null;

                var candidates = new List<string> { propName };
                if (!string.IsNullOrEmpty(propName))
                {
                    // Try PascalCase (e.g. temperatureC -> TemperatureC)
                    if (char.IsLower(propName[0]))
                    {
                        var pascal = char.ToUpperInvariant(propName[0]) + propName.Substring(1);
                        candidates.Add(pascal);
                    }

                    // Try camelCase (e.g. TemperatureC -> temperatureC)
                    if (char.IsUpper(propName[0]))
                    {
                        var camel = char.ToLowerInvariant(propName[0]) + propName.Substring(1);
                        candidates.Add(camel);
                    }
                }

                foreach (var candidate in candidates.Distinct())
                {
                    matchKey = _members.Keys
                        .FirstOrDefault(k => k.EndsWith($".{schemaName}.{candidate}", StringComparison.OrdinalIgnoreCase));

                    if (matchKey != null) break;
                }

                if (matchKey == null) continue;

                var match = _members[matchKey];

                var sb = new StringBuilder();
                if (!string.IsNullOrWhiteSpace(match.Summary))
                {
                    sb.AppendLine("🎈" + match.Summary.Trim());
                }

                if (!string.IsNullOrWhiteSpace(match.Remarks))
                {
                    // Render remarks as HTML with literal '-' characters (no auto list rendering),
                    // so the label and the items have minimal vertical gap and items show with '-' prefix.
                    var remarksLines = match.Remarks
                        .Trim()
                        .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(l => l.Trim())
                        .ToArray();

                    var encodedLines = remarksLines.Select(l =>
                    {
                        var text = l.StartsWith("- ", StringComparison.Ordinal) ? l.Substring(2)
                                 : l.StartsWith("-", StringComparison.Ordinal) ? l.Substring(1).TrimStart()
                                 : l;
                        return WebUtility.HtmlEncode(text);
                    });

                    var paragraphWithHyphens = string.Join("<br/>\n", encodedLines.Select(t => $" - {t}"));
                    var remarksHtml = $"<p>✔ <em>Remarks:</em><br/>{paragraphWithHyphens}</p>";

                    // Keep one blank line before remarks block (separates from summary), then append HTML block
                    sb.AppendLine();
                    sb.AppendLine(remarksHtml);
                }

                var combined = sb.ToString().Trim();
                if (!string.IsNullOrWhiteSpace(combined))
                {
                    propSchema.Description = combined;
                }

                if (!string.IsNullOrWhiteSpace(match.Example))
                {
                    // Render example using raw HTML so the "Example:" label is not wrapped in a <p>
                    // but the code block remains. Use single newline when appending so spacing matches Remarks.
                    var exampleText = match.Example.Trim();
                    var exampleHtml = $"✔ <em>Example:</em><pre><code>{WebUtility.HtmlEncode(exampleText)}</code></pre>";

                    propSchema.Description = string.IsNullOrWhiteSpace(propSchema.Description)
                        ? exampleHtml
                        : (propSchema.Description + Environment.NewLine + exampleHtml);
                }
            }
        }

        return Task.CompletedTask;
    }
}