using System.Buffers;
using System.Text;
using System.Text.Json;
using System.Xml;

namespace EventParseBench;

/// <summary>
/// Ways to read only the id of a start-test event, the one event the adapter does not load into a document.
/// </summary>
public static class IdReaders
{
    // Adapter main, NUnitTestEventHeader.Id.
    public static string XmlTextReader(string xml)
    {
        using var reader = new XmlTextReader(xml, XmlNodeType.Document, null)
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
        };
        reader.MoveToContent();
        return reader.GetAttribute("id");
    }

    // PR 1582, NUnitTestEventHeader.TryReadId, falling back to the reader as the PR does.
    public static string StartTagScan(string xml) => TryReadId(xml, out var id) ? id : XmlTextReader(xml);

    private static bool TryReadId(string xml, out string id)
    {
        id = null;
        int pos = xml.IndexOf('<') + 1;
        if (pos == 0 || pos == xml.Length || xml[pos] == '?' || xml[pos] == '!')
            return false;
        while (pos < xml.Length && xml[pos] != '>' && xml[pos] != '/' && !char.IsWhiteSpace(xml[pos]))
            pos++;

        while (true)
        {
            while (pos < xml.Length && char.IsWhiteSpace(xml[pos]))
                pos++;
            if (pos == xml.Length)
                return false;
            if (xml[pos] == '>' || xml[pos] == '/')
                return true;

            int equals = xml.IndexOf('=', pos);
            if (equals < 0 || equals + 1 == xml.Length || char.IsWhiteSpace(xml[equals - 1]) || (xml[equals + 1] != '"' && xml[equals + 1] != '\''))
                return false;
            int start = equals + 2;
            int end = xml.IndexOf(xml[equals + 1], start);
            if (end < 0)
                return false;

            if (equals - pos == 2 && xml[pos] == 'i' && xml[pos + 1] == 'd')
            {
                id = xml.Substring(start, end - start);
                return id.IndexOf('&') < 0;
            }

            pos = end + 1;
        }
    }

    public static string JsonDocument(string json)
    {
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        return doc.RootElement.TryGetProperty("id", out var id) ? id.GetString() : null;
    }

    // The engine API hands the adapter a string, so the reader needs it as UTF-8 first.
    public static string Utf8JsonReader(string json)
    {
        var bytes = ArrayPool<byte>.Shared.Rent(Encoding.UTF8.GetMaxByteCount(json.Length));
        try
        {
            int length = Encoding.UTF8.GetBytes(json, 0, json.Length, bytes, 0);
            var reader = new System.Text.Json.Utf8JsonReader(bytes.AsSpan(0, length));
            reader.Read();
            while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
            {
                bool isId = reader.ValueTextEquals("id");
                reader.Read();
                if (isId)
                    return reader.GetString();
                reader.Skip();
            }

            return null;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(bytes);
        }
    }
}
