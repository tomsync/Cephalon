using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using System.Net;
using System.Text;
using System.Xml.Linq;
using System.Linq;


namespace Cephalon.Core.Transformers;

internal sealed class XmlCommentsDocumentTransformer : IOpenApiDocumentTransformer
{
    // Combined members from one or more XML doc files.
    // Key = xml "member" name (e.g. "P:Namespace.Type.Property")
    // Value = tuple of (Summary, Remarks, Example, Returns)
    private readonly Dictionary<string, (string? Summary, string? Remarks, string? Example, string? Returns)> _members;

    public XmlCommentsDocumentTransformer(string[]? xmlFiles = null)
    {
        _members = new Dictionary<string, (string? Summary, string? Remarks, string? Example, string? Returns)>(StringComparer.Ordinal);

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
                        Example = (string?)m.Element("example")?.Value,
                        Returns = (string?)m.Element("returns")?.Value
                    })
                    .Where(x => x.Name != null);

                if (members == null) continue;

                foreach (var m in members)
                {
                    // Keep the first occurrence if multiple files contain the same member.
                    if (!_members.ContainsKey(m.Name!))
                    {
                        _members[m.Name!] = (m.Summary, m.Remarks, m.Example, m.Returns);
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
        // only skip if we have no XML members
        if (_members.Count == 0) return Task.CompletedTask;

        // Schema/property mapping (unchanged)
        if (document.Components?.Schemas != null)
        {
            foreach (var schemaKvp in document.Components.Schemas)
            {
                var schemaName = schemaKvp.Key;
                var schema = schemaKvp.Value;

                if (schema.Properties == null) continue;

                // --- New: Map type-level (T:) XML comments to the schema description (helps with scalar types)
                // Try to find a type-level XML member like "T:Namespace.Type" that ends with ".{schemaName}"
                var typeMatchKey = _members.Keys
                    .FirstOrDefault(k => k.StartsWith("T:", StringComparison.OrdinalIgnoreCase)
                                         && k.EndsWith($".{schemaName}", StringComparison.OrdinalIgnoreCase));

                if (typeMatchKey != null)
                {
                    var typeMatch = _members[typeMatchKey];

                    var sbType = new StringBuilder();
                    if (!string.IsNullOrWhiteSpace(typeMatch.Summary))
                    {
                        sbType.AppendLine("🎈" + typeMatch.Summary.Trim());
                    }

                    if (!string.IsNullOrWhiteSpace(typeMatch.Remarks))
                    {
                        var remarksLines = typeMatch.Remarks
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

                        sbType.AppendLine();
                        sbType.AppendLine(remarksHtml);
                    }

                    if (!string.IsNullOrWhiteSpace(typeMatch.Example))
                    {
                        var exampleText = typeMatch.Example.Trim();
                        var exampleHtml = $"✔ <em>Example:</em>\n<code>{WebUtility.HtmlEncode(exampleText)}</code>";

                        sbType.AppendLine();
                        sbType.AppendLine(exampleHtml);
                    }

                    var combinedType = sbType.ToString().Trim();
                    if (!string.IsNullOrWhiteSpace(combinedType))
                    {
                        // Prepend type-level description so it appears for scalar/alias schemas.
                        schema.Description = string.IsNullOrWhiteSpace(schema.Description)
                            ? combinedType
                            : (combinedType + Environment.NewLine + schema.Description);
                    }
                }
                // --- End new mapping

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
                        var exampleHtml = $"✔ <em>Example:</em>\n<code>{WebUtility.HtmlEncode(exampleText)}</code>";

                        propSchema.Description = string.IsNullOrWhiteSpace(propSchema.Description)
                            ? exampleHtml
                            : (propSchema.Description + Environment.NewLine + exampleHtml);
                    }
                }
            }
        }

        // Map M: (method) comments to operations — improved fuzzy matching and support for <returns>
        if (document.Paths != null)
        {
            foreach (var pathKvp in document.Paths)
            {
                var pathItem = pathKvp.Value;
                if (pathItem?.Operations == null) continue;

                foreach (var opKvp in pathItem.Operations)
                {
                    var operation = opKvp.Value;
                    string? operationId = operation.OperationId;
                    var tag = operation.Tags?.FirstOrDefault()?.Name;

                    // Build flexible candidate tokens
                    var candidates = new List<string>();

                    if (!string.IsNullOrEmpty(tag))
                    {
                        candidates.Add(tag); // e.g. "WeatherForecast"
                        candidates.Add(tag + "Controller"); // e.g. "WeatherForecastController"
                    }

                    if (!string.IsNullOrEmpty(operationId))
                    {
                        candidates.Add(operationId); // e.g. "GetWeatherForecast"

                        // common split heuristics: extract HTTP verb prefix (Get/Post/Put/Delete/Patch)
                        var verbs = new[] { "Get", "Post", "Put", "Delete", "Patch" };
                        foreach (var v in verbs)
                        {
                            if (operationId.StartsWith(v, StringComparison.OrdinalIgnoreCase))
                            {
                                candidates.Add(v); // "Get"
                                var remainder = operationId.Substring(v.Length);
                                if (!string.IsNullOrEmpty(remainder))
                                {
                                    // Add remainder token, often the resource name "WeatherForecast"
                                    candidates.Add(remainder);
                                }
                                break;
                            }
                        }

                        // also add last token when OperationId contains dots or underscores
                        var last = operationId.Split(new[] { '.', '_' }, StringSplitOptions.RemoveEmptyEntries).LastOrDefault();
                        if (!string.IsNullOrEmpty(last)) candidates.Add(last);
                    }

                    // dedupe
                    candidates = candidates.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                    if (candidates.Count == 0) continue;

                    string? matchKey = _members.Keys
                        .FirstOrDefault(k =>
                            k.StartsWith("M:", StringComparison.OrdinalIgnoreCase) &&
                            candidates.Any(c =>
                                // find any member containing ".{Candidate}." (type/member) or ".{Candidate}(" (with signature) or ends with ".{Candidate}"
                                k.IndexOf($".{c}.", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                k.IndexOf($".{c}(", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                k.EndsWith($".{c}", StringComparison.OrdinalIgnoreCase)
                            ));

                    if (matchKey == null) continue;

                    var match = _members[matchKey];

                    var sbOp = new StringBuilder();
                    if (!string.IsNullOrWhiteSpace(match.Summary))
                    {
                        sbOp.AppendLine(match.Summary.Trim());
                    }

                    if (!string.IsNullOrWhiteSpace(match.Remarks))
                    {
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

                        sbOp.AppendLine();
                        sbOp.AppendLine(remarksHtml);
                    }

                    // append <returns> to operation.Description and to a response.Description
                    if (!string.IsNullOrWhiteSpace(match.Returns))
                    {
                        var returnsText = match.Returns.Trim();
                        var returnsHtml = $"<p>✔ <em>Returns:</em><br/>{WebUtility.HtmlEncode(returnsText)}</p>";

                        sbOp.AppendLine();
                        sbOp.AppendLine(returnsHtml);

                        // attach to primary response (prefer 200)
                        OpenApiResponse? targetResponse = null;

                        if (operation.Responses.TryGetValue("200", out var r200))
                        {
                            // r200 comes as IOpenApiResponse; try to get concrete OpenApiResponse
                            targetResponse = r200 as OpenApiResponse;
                        }

                        if (targetResponse == null)
                        {
                            // fall back to any concrete OpenApiResponse in Responses collection
                            targetResponse = operation.Responses.Values.OfType<OpenApiResponse>().FirstOrDefault();
                        }

                        //if (targetResponse != null) // Displaying Returns both in operation and response can be redundant
                        //{
                        //    targetResponse.Description = string.IsNullOrWhiteSpace(targetResponse.Description)
                        //        ? returnsHtml
                        //        : (targetResponse.Description + Environment.NewLine + returnsHtml);
                        //}
                    }

                    var combinedOp = sbOp.ToString().Trim();
                    if (!string.IsNullOrWhiteSpace(combinedOp))
                    {
                        operation.Description = combinedOp;
                    }

                    if (!string.IsNullOrWhiteSpace(match.Example))
                    {
                        var exampleText = match.Example.Trim();
                        var exampleHtml = $"✔ <em>Example:</em>\n<code>{WebUtility.HtmlEncode(exampleText)}</code>";

                        operation.Description = string.IsNullOrWhiteSpace(operation.Description)
                            ? exampleHtml
                            : (operation.Description + Environment.NewLine + exampleHtml);
                    }
                }
            }
        }

        return Task.CompletedTask;
    }
}