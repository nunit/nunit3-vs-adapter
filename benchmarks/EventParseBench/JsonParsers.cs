using System.Text.Json;
using System.Text.Json.Nodes;

namespace EventParseBench;

/// <summary>JsonDocument: a read-only DOM over pooled buffers.</summary>
public sealed class JsonDocumentParser : IEventParser
{
    public ParsedEvent Parse(string report)
    {
        using var doc = JsonDocument.Parse(report);
        var root = doc.RootElement;

        var e = new ParsedEvent();
        for (int i = 0; i < ParsedEvent.AttributeNames.Length; i++)
            e.Attributes[i] = String(root, ParsedEvent.AttributeNames[i]);

        if (root.TryGetProperty("properties", out var properties))
        {
            foreach (var p in properties.EnumerateArray())
                e.Properties.Add(new KeyValuePair<string, string>(String(p, "name"), String(p, "value")));
        }

        if (root.TryGetProperty("failure", out var failure))
        {
            e.FailureMessage = String(failure, "message");
            e.FailureStackTrace = String(failure, "stack-trace");
        }

        if (root.TryGetProperty("reason", out var reason))
            e.ReasonMessage = String(reason, "message");
        e.Output = String(root, "output");

        if (root.TryGetProperty("attachments", out var attachments))
        {
            foreach (var a in attachments.EnumerateArray())
                e.Attachments.Add(new KeyValuePair<string, string>(String(a, "filePath") ?? string.Empty, String(a, "description")));
        }

        if (root.TryGetProperty("assertions", out var assertions))
        {
            foreach (var a in assertions.EnumerateArray())
            {
                if (a.TryGetProperty("stack-trace", out var s))
                    e.AssertionStackTraces.Add(s.GetString());
            }
        }

        return e;
    }

    private static string String(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) ? value.GetString() : null;
}

/// <summary>JsonNode: a mutable DOM, the closest to XmlDocument.</summary>
public sealed class JsonNodeParser : IEventParser
{
    public ParsedEvent Parse(string report)
    {
        var root = JsonNode.Parse(report).AsObject();

        var e = new ParsedEvent();
        for (int i = 0; i < ParsedEvent.AttributeNames.Length; i++)
            e.Attributes[i] = (string)root[ParsedEvent.AttributeNames[i]];

        if (root["properties"] is JsonArray properties)
        {
            foreach (var p in properties)
                e.Properties.Add(new KeyValuePair<string, string>((string)p["name"], (string)p["value"]));
        }

        var failure = root["failure"];
        e.FailureMessage = (string)failure?["message"];
        e.FailureStackTrace = (string)failure?["stack-trace"];
        e.ReasonMessage = (string)root["reason"]?["message"];
        e.Output = (string)root["output"];

        if (root["attachments"] is JsonArray attachments)
        {
            foreach (var a in attachments)
                e.Attachments.Add(new KeyValuePair<string, string>((string)a["filePath"] ?? string.Empty, (string)a["description"]));
        }

        if (root["assertions"] is JsonArray assertions)
        {
            foreach (var a in assertions)
            {
                if (a["stack-trace"] is { } s)
                    e.AssertionStackTraces.Add((string)s);
            }
        }

        return e;
    }
}

/// <summary>JsonSerializer into <see cref="EventDto"/>, with the source-generated context.</summary>
public sealed class JsonSerializerParser : IEventParser
{
    public ParsedEvent Parse(string report) =>
        JsonSerializer.Deserialize(report, EventJsonContext.Default.EventDto).ToParsed();
}
