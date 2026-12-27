using System.Text.Json.Serialization;
using System.Xml.Serialization;

namespace EventParseBench;

/// <summary>
/// Typed test-case event for XmlSerializer and System.Text.Json. The root element name is the event
/// kind, so it is set per serializer, not here.
/// </summary>
public sealed class EventDto
{
    [XmlIgnore, JsonPropertyName("event")]
    public string Event { get; set; }

    [XmlAttribute("id"), JsonPropertyName("id")]
    public string Id { get; set; }

    [XmlAttribute("name"), JsonPropertyName("name")]
    public string Name { get; set; }

    [XmlAttribute("fullname"), JsonPropertyName("fullname")]
    public string FullName { get; set; }

    [XmlAttribute("methodname"), JsonPropertyName("methodname")]
    public string MethodName { get; set; }

    [XmlAttribute("classname"), JsonPropertyName("classname")]
    public string ClassName { get; set; }

    [XmlAttribute("result"), JsonPropertyName("result")]
    public string Result { get; set; }

    [XmlAttribute("label"), JsonPropertyName("label")]
    public string Label { get; set; }

    [XmlAttribute("site"), JsonPropertyName("site")]
    public string Site { get; set; }

    [XmlAttribute("start-time"), JsonPropertyName("start-time")]
    public string StartTime { get; set; }

    [XmlAttribute("end-time"), JsonPropertyName("end-time")]
    public string EndTime { get; set; }

    [XmlAttribute("duration"), JsonPropertyName("duration")]
    public string Duration { get; set; }

    [XmlAttribute("seed"), JsonPropertyName("seed")]
    public string Seed { get; set; }

    [XmlArray("properties"), XmlArrayItem("property"), JsonPropertyName("properties")]
    public List<PropertyDto> Properties { get; set; }

    [XmlElement("failure"), JsonPropertyName("failure")]
    public MessageDto Failure { get; set; }

    [XmlElement("reason"), JsonPropertyName("reason")]
    public MessageDto Reason { get; set; }

    [XmlElement("output"), JsonPropertyName("output")]
    public string Output { get; set; }

    [XmlArray("assertions"), XmlArrayItem("assertion"), JsonPropertyName("assertions")]
    public List<AssertionDto> Assertions { get; set; }

    [XmlArray("attachments"), XmlArrayItem("attachment"), JsonPropertyName("attachments")]
    public List<AttachmentDto> Attachments { get; set; }

    public ParsedEvent ToParsed()
    {
        var e = new ParsedEvent();
        string[] values = [Id, Name, FullName, MethodName, ClassName, Result, Label, Site, StartTime, EndTime, Duration, Seed];
        values.CopyTo(e.Attributes, 0);
        foreach (var p in Properties ?? [])
            e.Properties.Add(new KeyValuePair<string, string>(p.Name, p.Value));
        e.FailureMessage = Failure?.Message;
        e.FailureStackTrace = Failure?.StackTrace;
        e.ReasonMessage = Reason?.Message;
        e.Output = Output;
        foreach (var a in Attachments ?? [])
            e.Attachments.Add(new KeyValuePair<string, string>(a.FilePath ?? string.Empty, a.Description));
        foreach (var a in Assertions ?? [])
        {
            if (a.StackTrace != null)
                e.AssertionStackTraces.Add(a.StackTrace);
        }

        return e;
    }
}

public sealed class PropertyDto
{
    [XmlAttribute("name"), JsonPropertyName("name")]
    public string Name { get; set; }

    [XmlAttribute("value"), JsonPropertyName("value")]
    public string Value { get; set; }
}

public class MessageDto
{
    [XmlElement("message"), JsonPropertyName("message")]
    public string Message { get; set; }

    [XmlElement("stack-trace"), JsonPropertyName("stack-trace")]
    public string StackTrace { get; set; }
}

public sealed class AssertionDto : MessageDto
{
    [XmlAttribute("result"), JsonPropertyName("result")]
    public string Result { get; set; }
}

public sealed class AttachmentDto
{
    [XmlElement("filePath"), JsonPropertyName("filePath")]
    public string FilePath { get; set; }

    [XmlElement("description"), JsonPropertyName("description")]
    public string Description { get; set; }
}

[JsonSerializable(typeof(EventDto))]
public sealed partial class EventJsonContext : JsonSerializerContext;
