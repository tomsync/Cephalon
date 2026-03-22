using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using System.Net;
using System.Text;
using System.Xml.Linq;
using System.Linq;
using System;
using System.Collections.Generic;


namespace Cephalon.Core.Transformers;

public sealed class XmlCommentsDocumentTransformer : IOpenApiDocumentTransformer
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

                    // Build flexible action candidates from the operation id.
                    var candidates = new List<string>();
                    var typeCandidates = new List<string>();

                    if (!string.IsNullOrWhiteSpace(tag))
                    {
                        typeCandidates.Add(tag);
                        typeCandidates.Add(tag + "Endpoints");
                        typeCandidates.Add(tag + "Endpoint");
                        typeCandidates.Add(tag + "Controller");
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

                        foreach (var token in operationId.Split(new[] { '.', '_' }, StringSplitOptions.RemoveEmptyEntries))
                        {
                            if (string.IsNullOrWhiteSpace(token))
                                continue;

                            if (token.Length > 1 &&
                                (token[0] == 'v' || token[0] == 'V') &&
                                int.TryParse(token[1..], out _))
                            {
                                continue;
                            }

                            candidates.Add(token);
                        }
                    }

                    foreach (var candidate in candidates.ToArray())
                    {
                        if (!candidate.EndsWith("Async", StringComparison.OrdinalIgnoreCase))
                        {
                            candidates.Add(candidate + "Async");
                        }
                    }

                    // dedupe
                    candidates = candidates.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                    if (candidates.Count == 0) continue;

                    var typeCandidateSet = typeCandidates
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToHashSet(StringComparer.OrdinalIgnoreCase);

                    string? matchKey = _members.Keys
                        .Where(k => k.StartsWith("M:", StringComparison.OrdinalIgnoreCase))
                        .Select(k => new
                        {
                            Key = k,
                            MethodName = GetMethodName(k),
                            TypeName = GetContainingTypeName(k)
                        })
                        .Where(x => !string.IsNullOrWhiteSpace(x.MethodName))
                        .Where(x => candidates.Contains(x.MethodName!, StringComparer.OrdinalIgnoreCase))
                        .OrderByDescending(x => !string.IsNullOrWhiteSpace(x.TypeName) && typeCandidateSet.Contains(x.TypeName!))
                        .Select(x => x.Key)
                        .FirstOrDefault();

                    if (matchKey == null) continue;

                    var match = _members[matchKey];

                    var sbOp = new StringBuilder();
                    if (string.IsNullOrWhiteSpace(operation.Summary) && !string.IsNullOrWhiteSpace(match.Summary))
                    {
                        operation.Summary = match.Summary.Trim();
                    }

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

                        // append <returns> to operation.Description
                        if (!string.IsNullOrWhiteSpace(match.Returns))
                        {
                            var returnsText = match.Returns.Trim();
                            var returnsHtml = $"<p>✔ <em>Returns:</em><br/>{WebUtility.HtmlEncode(returnsText)}</p>";

                            sbOp.AppendLine();
                            sbOp.AppendLine(returnsHtml);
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


                    // NEW: Append a clickable model link to the primary response description if it references a component schema.
                    // Also attempt to detect inline schemas (scalar UI) by matching properties to component schemas or array item shapes.
                    // NEW: Promote response schemas to component references (เพื่อให้ Scalar ทำลิงก์ที่ type chip ได้)
                    //      และเติมลิงก์ไปยัง model ใน response.Description
                    if (document.Components?.Schemas != null && operation.Responses?.Count > 0)
                    {
                        try
                        {
                            foreach (var (_, response) in operation.Responses)
                            {
                                if (response?.Content is null || response.Content.Count == 0)
                                    continue;

                                foreach (var mediaType in response.Content.Values)
                                {
                                    // mediaType.Schema is an IOpenApiSchema in some SDKs/versions.
                                    // Try to obtain a concrete OpenApiSchema instance before calling GetModelIdFromSchema.
                                    var iSchema = mediaType.Schema;
                                    if (iSchema == null)
                                        continue;

                                    // Prefer direct cast when possible
                                    var concreteSchema = iSchema as OpenApiSchema;

                                    // Some implementations wrap a concrete OpenApiSchema (e.g. via a `Schema` or `Value` property).
                                    // Try common reflection fallbacks to extract the inner OpenApiSchema.
                                    if (concreteSchema == null)
                                    {
                                        try
                                        {
                                            var schemaProp = iSchema.GetType().GetProperty("Schema") ?? iSchema.GetType().GetProperty("Value");
                                            concreteSchema = schemaProp?.GetValue(iSchema) as OpenApiSchema;
                                        }
                                        catch
                                        {
                                            concreteSchema = null;
                                        }
                                    }

                                    // If we still don't have a concrete OpenApiSchema, skip — GetModelIdFromSchema expects OpenApiSchema.
                                    if (concreteSchema == null)
                                        continue;

                                    // หาชื่อ model จาก schema (รองรับ array / nested / inline)
                                    var modelId = GetModelIdFromSchema(concreteSchema, document);
                                    if (string.IsNullOrWhiteSpace(modelId))
                                        continue;

                                    // 1) ถ้ามี component ชื่อนี้อยู่จริง ให้ promote ให้เป็น reference
                                    var isArray = concreteSchema.Type.HasValue &&
                                                  concreteSchema.Type.Value.HasFlag(JsonSchemaType.Array);

                                    var href = $"#model/{WebUtility.UrlEncode(modelId.ToLowerInvariant())}";                                    

                                    //var link = $"<a href=\"{href}\">🔗{WebUtility.HtmlEncode(modelId)}</a>";
                                    var link = $"<a href=\"{href}\">🔗 See model</a>";

                                    //response.Description = string.IsNullOrWhiteSpace(response.Description)
                                    //    ? block
                                    //    : response.Description + Environment.NewLine + block;

                                    if (document.Components.Schemas.ContainsKey(modelId))
                                    {
                                        if (isArray)
                                        {
                                            // array ของ model -> สร้าง $ref ใน items เพื่อให้ UI แสดงลิงก์
                                            mediaType.Schema = new OpenApiSchema
                                            {
                                                Type = JsonSchemaType.Array,
                                                Items = new OpenApiSchemaReference(modelId, document),
                                                Description = concreteSchema.Description + link
                                            };
                                        }
                                        else
                                        {
                                            // single model -> เปลี่ยนเป็น ref schema เพื่อให้ UI ทำลิงก์ที่ชื่อ model ได้
                                            mediaType.Schema = new OpenApiSchemaReference(modelId, document)
                                            {
                                                Description = concreteSchema.Description
                                            };
                                        }
                                    }
                                }
                            }
                        }
                        catch
                        {
                            // ไม่ให้ error จากส่วนตกแต่ง docs ทำให้ openapi พัง
                        }
                    }
                }
            }
        }

        return Task.CompletedTask;
    }

    private static string? GetMethodName(string memberName)
    {
        if (string.IsNullOrWhiteSpace(memberName) || !memberName.StartsWith("M:", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var startIndex = 2;
        var endIndex = memberName.IndexOf('(');
        if (endIndex < 0)
        {
            endIndex = memberName.IndexOf('~');
        }

        if (endIndex < 0)
        {
            endIndex = memberName.Length;
        }

        var methodPath = memberName[startIndex..endIndex];
        var separatorIndex = methodPath.LastIndexOf('.');
        return separatorIndex >= 0 && separatorIndex < methodPath.Length - 1
            ? methodPath[(separatorIndex + 1)..]
            : methodPath;
    }

    private static string? GetContainingTypeName(string memberName)
    {
        if (string.IsNullOrWhiteSpace(memberName) || !memberName.StartsWith("M:", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var startIndex = 2;
        var endIndex = memberName.IndexOf('(');
        if (endIndex < 0)
        {
            endIndex = memberName.IndexOf('~');
        }

        if (endIndex < 0)
        {
            endIndex = memberName.Length;
        }

        var methodPath = memberName[startIndex..endIndex];
        var methodSeparatorIndex = methodPath.LastIndexOf('.');
        if (methodSeparatorIndex <= 0)
        {
            return null;
        }

        var typePath = methodPath[..methodSeparatorIndex];
        var typeSeparatorIndex = typePath.LastIndexOf('.');
        return typeSeparatorIndex >= 0 && typeSeparatorIndex < typePath.Length - 1
            ? typePath[(typeSeparatorIndex + 1)..]
            : typePath;
    }

    // เปรียบเทียบ schema แบบหยาบ ๆ ว่าน่าจะเป็น modelเดีียวกันไหม
    // - handle array: เทียบ item schema
    // - handle object: เทียบชื่อ property และ reference id/type ของ property
    private static bool SchemasProbablyEqual(OpenApiSchema a, OpenApiSchema b, int depth = 0)
    {
        if (a is null || b is null) return false;
        if (ReferenceEquals(a, b)) return true;
        if (depth > 4) return true; // กัน recursion ลึกเกินไป

        var aIsArray = a.Type.HasValue && a.Type.Value.HasFlag(JsonSchemaType.Array);
        var bIsArray = b.Type.HasValue && b.Type.Value.HasFlag(JsonSchemaType.Array);

        // ถ้าอันใดอันหนึ่งเป็น array แต่อีกอันไม่ใช่ => ไม่เท่ากัน
        if (aIsArray != bIsArray)
            return false;

        if (aIsArray && bIsArray)
        {
            if (a.Items is not OpenApiSchema aItem || b.Items is not OpenApiSchema bItem)
                return false;

            return SchemasProbablyEqual(aItem, bItem, depth + 1);
        }

        // ถ้าเป็น object มี properties ทั้งคู่
        if (a.Properties != null && b.Properties != null)
        {
            var aKeys = new HashSet<string>(a.Properties.Keys, StringComparer.OrdinalIgnoreCase);
            var bKeys = new HashSet<string>(b.Properties.Keys, StringComparer.OrdinalIgnoreCase);

            if (!aKeys.SetEquals(bKeys))
                return false;

            // เช็ค type / reference ของแต่ละ property แบบหยาบ ๆ
            foreach (var key in aKeys)
            {
                if (a.Properties[key] is not OpenApiSchema ap ||
                    b.Properties[key] is not OpenApiSchema bp)
                {
                    continue;
                }

                var aRef = ap.Id;
                var bRef = bp.Id;

                if (!string.IsNullOrEmpty(aRef) &&
                    !string.IsNullOrEmpty(bRef) &&
                    !string.Equals(aRef, bRef, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            return true;
        }

        return false;
    }

    /// <summary>
    /// พยายามหาชื่อ model (component schema id) จาก schema ของ response
    /// รองรับ:
    /// - schema ที่เป็น reference โดยตรง
    /// - array / nested array
    /// - inline object ที่มี shape เหมือน component ใด component หนึ่ง
    /// - inline object ที่มี property เดียวที่เป็น reference
    /// </summary>
    private static string? GetModelIdFromSchema(
        OpenApiSchema? schema,
        OpenApiDocument document,
        int depth = 0)
    {
        if (schema is null || document is null) return null;
        if (depth > 8) return null; // guard recursion

        // Helper: try to extract reference id via common properties or reflection
        static string? ExtractReferenceId(OpenApiSchema s)
        {
            if (s is null) return null;

            // direct Id first
            if (!string.IsNullOrWhiteSpace(s.Id))
                return s.Id;


            //if(s.Id != null || s.Items?.Id != null || s.Items?.Items?.Id != null || s.Items?.Items?.Items?.Id != null
            //    || s.DynamicRef != null
            // )
            //{
            //    var sid = s.DynamicRef;
            //    var xxxx = "";

            //}

            // check for a Reference property via reflection
            var refProp = s.Items?.GetType().GetProperty("Reference");
            if (refProp != null)
            {
                var reference = refProp.GetValue(s.Items);
                if (reference != null)
                {
                    var idProp = reference.GetType().GetProperty("Id") ?? reference.GetType().GetProperty("id");
                    if (idProp != null)
                    {
                        var val = idProp.GetValue(reference) as string;
                        if (!string.IsNullOrWhiteSpace(val))
                            return val;
                    }

                    // maybe the reference object's ToString contains the ref
                    var txt = reference.ToString();
                    if (!string.IsNullOrWhiteSpace(txt))
                    {
                        txt = txt.Trim();
                        if (txt.Length >= 2 && txt.StartsWith("\"") && txt.EndsWith("\""))
                            txt = txt[1..^1];
                        // If it looks like a JSON Pointer, try to extract last segment
                        if (txt.Contains("/"))
                            return txt.Split('/').Last();
                        return txt;
                    }
                }
            }

            // Some SDKs may expose a "$ref" property (rare) — try it
            var dollarProp = s.GetType().GetProperty("$ref") ?? s.GetType().GetProperty("Ref") ?? s.GetType().GetProperty("ref");
            if (dollarProp != null)
            {
                var val = dollarProp.GetValue(s) as string;
                if (!string.IsNullOrWhiteSpace(val))
                {
                    if (val.Contains("/"))
                        return val.Split('/').Last();
                    return val;
                }
            }

            return null;
        }

        // Helper: produce readable debug dump of a schema
        static string DumpSchemaInfo(OpenApiSchema s, int depth = 0)
        {
            var indent = new string(' ', depth * 2);
            var sb = new StringBuilder();

            sb.AppendLine($"{indent}Type: {s.GetType().FullName}");
            sb.AppendLine($"{indent}Id: '{s.Id}'");
            sb.AppendLine($"{indent}Title: '{s.Title}'");
            sb.AppendLine($"{indent}Schema.Type: '{s.Type?.ToString() ?? "null"}'");

            var refId = ExtractReferenceId(s);
            sb.AppendLine($"{indent}ExtractedRef: '{refId}'");

            if (s.Items is OpenApiSchema item)
            {
                sb.AppendLine($"{indent}Items:");
                sb.Append(DumpSchemaInfo(item, depth + 1));
            }

            if (s.Properties != null && s.Properties.Count > 0)
            {
                sb.AppendLine($"{indent}Properties: [{string.Join(", ", s.Properties.Keys)}]");
                // show first few property types
                foreach (var kvp in s.Properties.Take(5))
                {
                    sb.AppendLine($"{indent}  - {kvp.Key}: {kvp.Value?.GetType().FullName} id='{kvp.Value?.Id}'");
                }
            }

            if (s.Extensions != null && s.Extensions.Count > 0)
            {
                sb.AppendLine($"{indent}Extensions: [{string.Join(", ", s.Extensions.Keys)}]");
            }

            return sb.ToString();
        }

        // Debug dump at entry (will appear in Debug output window)
        try
        {
            System.Diagnostics.Debug.WriteLine("GetModelIdFromSchema - entering:");
            System.Diagnostics.Debug.WriteLine(DumpSchemaInfo(schema));
        }
        catch
        {
            // swallow diagnostics failure
        }

        // 0) If schema is a reference wrapper, prefer that
        var refIdTop = ExtractReferenceId(schema);
        if (!string.IsNullOrWhiteSpace(refIdTop) &&
            document.Components?.Schemas != null &&
            document.Components.Schemas.ContainsKey(refIdTop))
        {
            return refIdTop;
        }

        // 1) direct Id (some SDKs set Id)
        if (!string.IsNullOrWhiteSpace(schema.Id) &&
            document.Components?.Schemas != null &&
            document.Components.Schemas.ContainsKey(schema.Id))
        {
            return schema.Id;
        }

        // 2) array -> inspect Items (the item may be a reference wrapper)
        var isArray = schema.Type.HasValue && schema.Type.Value.HasFlag(JsonSchemaType.Array);
        if (isArray && schema.Items is OpenApiSchema itemSchema)
        {
            var itemRef = ExtractReferenceId(itemSchema);
            if (!string.IsNullOrWhiteSpace(itemRef) &&
                document.Components?.Schemas != null &&
                document.Components.Schemas.ContainsKey(itemRef))
            {
                return itemRef;
            }

            var itemId = GetModelIdFromSchema(itemSchema, document, depth + 1);
            if (!string.IsNullOrEmpty(itemId))
                return itemId;
        }

        // 3) inline object shaped like a component
        if (schema.Properties != null &&
            schema.Properties.Count > 0 &&
            document.Components?.Schemas != null)
        {
            // 3.1 single-property that is a reference
            if (schema.Properties.Count == 1)
            {
                var onlyProp = schema.Properties.Values.First() as OpenApiSchema;
                if (onlyProp != null)
                {
                    var onlyRef = ExtractReferenceId(onlyProp);
                    if (!string.IsNullOrWhiteSpace(onlyRef) &&
                        document.Components.Schemas.ContainsKey(onlyRef))
                    {
                        return onlyRef;
                    }

                    if (!string.IsNullOrWhiteSpace(onlyProp.Id) &&
                        document.Components.Schemas.ContainsKey(onlyProp.Id))
                    {
                        return onlyProp.Id;
                    }
                }
            }

            // 3.2 shape matching
            foreach (var kvp in document.Components.Schemas)
            {
                if (kvp.Value is OpenApiSchema candidate &&
                    SchemasProbablyEqual(schema, candidate))
                {
                    return kvp.Key;
                }
            }
        }

        // 4) Title or x-schema-id
        if (!string.IsNullOrWhiteSpace(schema.Title))
            return schema.Title;

        if (schema.Extensions != null &&
            schema.Extensions.TryGetValue("x-schema-id", out var ext))
        {
            string? extValue = null;
            if (ext != null)
            {
                var prop = ext.GetType().GetProperty("Value") ?? ext.GetType().GetProperty("value");
                if (prop != null)
                {
                    extValue = prop.GetValue(ext) as string;
                }

                if (string.IsNullOrWhiteSpace(extValue))
                {
                    extValue = ext.ToString()?.Trim();
                    if (!string.IsNullOrEmpty(extValue) && extValue.Length >= 2 &&
                        extValue.StartsWith("\"") && extValue.EndsWith("\""))
                    {
                        extValue = extValue[1..^1];
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(extValue))
                return extValue;
        }

        // 5) recurse into nested properties for a candidate
        if (schema.Properties != null)
        {
            foreach (var kvp in schema.Properties)
            {
                if (kvp.Value is OpenApiSchema propSchema)
                {
                    var nestedId = GetModelIdFromSchema(propSchema, document, depth + 1);
                    if (!string.IsNullOrEmpty(nestedId))
                        return nestedId;
                }
            }
        }

        // Nothing found — log full dump for later inspection
        try
        {
            System.Diagnostics.Debug.WriteLine("GetModelIdFromSchema - no match, final dump:");
            System.Diagnostics.Debug.WriteLine(DumpSchemaInfo(schema));
            if (document.Components?.Schemas != null)
            {
                System.Diagnostics.Debug.WriteLine("Available component schema keys: " + string.Join(", ", document.Components.Schemas.Keys));
            }
        }
        catch
        {
            // ignore
        }

        return null;
    }
}
