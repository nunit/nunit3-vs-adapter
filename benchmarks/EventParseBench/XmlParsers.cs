using System.Xml;
using System.Xml.Linq;
using System.Xml.Serialization;

namespace EventParseBench;

public interface IEventParser
{
    ParsedEvent Parse(string report);
}

/// <summary>
/// The reader the adapter uses for events (XmlHelper.CreateXmlNode): reads the string itself and
/// shares a name table per thread.
/// </summary>
internal static class XmlInput
{
    [ThreadStatic]
    private static NameTable threadNameTable;

    public static NameTable NameTable => threadNameTable ??= new NameTable();

    public static XmlTextReader Reader(string xml) =>
        new(xml, XmlNodeType.Document, new XmlParserContext(NameTable, null, null, XmlSpace.None))
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
        };
}

/// <summary>Loads the event into an XmlDocument, as the adapter does, and reads its attributes.</summary>
public abstract class XmlDomParser : IEventParser
{
    public ParsedEvent Parse(string report)
    {
        var doc = new XmlDocument(XmlInput.NameTable);
        using (var reader = XmlInput.Reader(report))
            doc.Load(reader);
        var node = doc.FirstChild;

        var e = new ParsedEvent();
        for (int i = 0; i < ParsedEvent.AttributeNames.Length; i++)
            e.Attributes[i] = Attribute(node, ParsedEvent.AttributeNames[i]);
        ReadChildren(node, e);
        return e;
    }

    protected abstract void ReadChildren(XmlNode node, ParsedEvent e);

    protected static string Attribute(XmlNode node, string name) => node.Attributes?[name]?.Value;
}

/// <summary>Adapter main: XPath queries.</summary>
public sealed class XmlDomXPathParser : XmlDomParser
{
    protected override void ReadChildren(XmlNode node, ParsedEvent e)
    {
        foreach (XmlNode p in node.SelectNodes("properties/property"))
            e.Properties.Add(new KeyValuePair<string, string>(Attribute(p, "name"), Attribute(p, "value")));

        var failure = node.SelectSingleNode("failure");
        if (failure != null)
        {
            e.FailureMessage = failure.SelectSingleNode("message")?.InnerText;
            e.FailureStackTrace = failure.SelectSingleNode("stack-trace")?.InnerText;
        }

        e.ReasonMessage = node.SelectSingleNode("reason/message")?.InnerText;
        e.Output = node.SelectSingleNode("output")?.InnerText;

        foreach (XmlNode a in node.SelectNodes("attachments/attachment"))
        {
            e.Attachments.Add(new KeyValuePair<string, string>(
                a.SelectSingleNode("filePath")?.InnerText ?? string.Empty,
                a.SelectSingleNode("description")?.InnerText));
        }

        foreach (XmlNode s in node.SelectNodes("assertions/assertion/stack-trace"))
            e.AssertionStackTraces.Add(s.InnerText);
    }
}

/// <summary>PR 1582: walks the child elements instead of running XPath.</summary>
public sealed class XmlDomChildWalkParser : XmlDomParser
{
    protected override void ReadChildren(XmlNode node, ParsedEvent e)
    {
        var properties = FirstChildElement(node, "properties");
        if (properties != null)
        {
            foreach (var p in ChildElements(properties, "property"))
                e.Properties.Add(new KeyValuePair<string, string>(Attribute(p, "name"), Attribute(p, "value")));
        }

        var failure = FirstChildElement(node, "failure");
        if (failure != null)
        {
            e.FailureMessage = FirstChildElement(failure, "message")?.InnerText;
            e.FailureStackTrace = FirstChildElement(failure, "stack-trace")?.InnerText;
        }

        var reason = FirstChildElement(node, "reason");
        e.ReasonMessage = reason == null ? null : FirstChildElement(reason, "message")?.InnerText;
        e.Output = FirstChildElement(node, "output")?.InnerText;

        var attachments = FirstChildElement(node, "attachments");
        if (attachments != null)
        {
            foreach (var a in ChildElements(attachments, "attachment"))
            {
                e.Attachments.Add(new KeyValuePair<string, string>(
                    FirstChildElement(a, "filePath")?.InnerText ?? string.Empty,
                    FirstChildElement(a, "description")?.InnerText));
            }
        }

        var assertions = FirstChildElement(node, "assertions");
        if (assertions != null)
        {
            foreach (var assertion in ChildElements(assertions, "assertion"))
            {
                foreach (var s in ChildElements(assertion, "stack-trace"))
                    e.AssertionStackTraces.Add(s.InnerText);
            }
        }
    }

    // Copied from PR 1582, XmlHelper.
    private static XmlNode FirstChildElement(XmlNode node, string name)
    {
        for (var child = node.FirstChild; child != null; child = child.NextSibling)
        {
            if (child.NodeType == XmlNodeType.Element && child.Name == name)
                return child;
        }

        return null;
    }

    private static IEnumerable<XmlNode> ChildElements(XmlNode node, string name)
    {
        for (var child = node.FirstChild; child != null; child = child.NextSibling)
        {
            if (child.NodeType == XmlNodeType.Element && child.Name == name)
                yield return child;
        }
    }
}

/// <summary>LINQ to XML.</summary>
public sealed class XElementParser : IEventParser
{
    public ParsedEvent Parse(string report)
    {
        XElement root;
        using (var reader = XmlInput.Reader(report))
            root = XElement.Load(reader);

        var e = new ParsedEvent();
        for (int i = 0; i < ParsedEvent.AttributeNames.Length; i++)
            e.Attributes[i] = (string)root.Attribute(ParsedEvent.AttributeNames[i]);

        var properties = root.Element("properties");
        if (properties != null)
        {
            foreach (var p in properties.Elements("property"))
                e.Properties.Add(new KeyValuePair<string, string>((string)p.Attribute("name"), (string)p.Attribute("value")));
        }

        var failure = root.Element("failure");
        e.FailureMessage = (string)failure?.Element("message");
        e.FailureStackTrace = (string)failure?.Element("stack-trace");
        e.ReasonMessage = (string)root.Element("reason")?.Element("message");
        e.Output = (string)root.Element("output");

        var attachments = root.Element("attachments");
        if (attachments != null)
        {
            foreach (var a in attachments.Elements("attachment"))
            {
                e.Attachments.Add(new KeyValuePair<string, string>(
                    (string)a.Element("filePath") ?? string.Empty,
                    (string)a.Element("description")));
            }
        }

        var assertions = root.Element("assertions");
        if (assertions != null)
        {
            foreach (var s in assertions.Elements("assertion").Elements("stack-trace"))
                e.AssertionStackTraces.Add(s.Value);
        }

        return e;
    }
}

/// <summary>XmlSerializer into <see cref="EventDto"/>.</summary>
public sealed class XmlSerializerParser : IEventParser
{
    // One serializer per root name, made once. new XmlSerializer(type, XmlRootAttribute) is not
    // cached by the runtime: calling it per event generates and leaks an assembly each time.
    private static readonly Dictionary<string, XmlSerializer> Serializers = new()
    {
        ["test-case"] = new XmlSerializer(typeof(EventDto), new XmlRootAttribute("test-case")),
        ["test-suite"] = new XmlSerializer(typeof(EventDto), new XmlRootAttribute("test-suite")),
    };

    public ParsedEvent Parse(string report)
    {
        using var reader = XmlInput.Reader(report);
        reader.MoveToContent();
        var dto = (EventDto)Serializers[reader.LocalName].Deserialize(reader);
        return dto.ToParsed();
    }
}

/// <summary>One forward pass with XmlReader, no tree.</summary>
public sealed class XmlReaderParser : IEventParser
{
    public ParsedEvent Parse(string report)
    {
        using var r = XmlInput.Reader(report);
        r.MoveToContent();

        var e = new ParsedEvent();
        for (int i = 0; i < ParsedEvent.AttributeNames.Length; i++)
            e.Attributes[i] = r.GetAttribute(ParsedEvent.AttributeNames[i]);

        if (!Enter(r))
            return e;
        while (NextChild(r))
        {
            switch (r.LocalName)
            {
                case "properties":
                    if (Enter(r))
                    {
                        while (NextChild(r))
                        {
                            if (r.LocalName == "property")
                                e.Properties.Add(new KeyValuePair<string, string>(r.GetAttribute("name"), r.GetAttribute("value")));
                            r.Skip();
                        }
                    }
                    break;
                case "failure":
                    var failure = ReadMessage(r);
                    e.FailureMessage = failure.Message;
                    e.FailureStackTrace = failure.StackTrace;
                    break;
                case "reason":
                    e.ReasonMessage = ReadMessage(r).Message;
                    break;
                case "output":
                    e.Output = r.ReadElementContentAsString();
                    break;
                case "attachments":
                    if (Enter(r))
                    {
                        while (NextChild(r))
                        {
                            if (r.LocalName != "attachment")
                            {
                                r.Skip();
                                continue;
                            }

                            string path = null, description = null;
                            if (Enter(r))
                            {
                                while (NextChild(r))
                                {
                                    switch (r.LocalName)
                                    {
                                        case "filePath": path = r.ReadElementContentAsString(); break;
                                        case "description": description = r.ReadElementContentAsString(); break;
                                        default: r.Skip(); break;
                                    }
                                }
                            }

                            e.Attachments.Add(new KeyValuePair<string, string>(path ?? string.Empty, description));
                        }
                    }
                    break;
                case "assertions":
                    if (Enter(r))
                    {
                        while (NextChild(r))
                        {
                            if (r.LocalName != "assertion")
                            {
                                r.Skip();
                                continue;
                            }

                            if (Enter(r))
                            {
                                while (NextChild(r))
                                {
                                    if (r.LocalName == "stack-trace")
                                        e.AssertionStackTraces.Add(r.ReadElementContentAsString());
                                    else
                                        r.Skip();
                                }
                            }
                        }
                    }
                    break;
                default:
                    r.Skip();
                    break;
            }
        }

        return e;
    }

    private static MessageDto ReadMessage(XmlReader r)
    {
        var result = new MessageDto();
        if (!Enter(r))
            return result;
        while (NextChild(r))
        {
            switch (r.LocalName)
            {
                case "message": result.Message = r.ReadElementContentAsString(); break;
                case "stack-trace": result.StackTrace = r.ReadElementContentAsString(); break;
                default: r.Skip(); break;
            }
        }

        return result;
    }

    // With the reader on a start tag: moves into the element. False, past the element, when it is empty.
    private static bool Enter(XmlReader r)
    {
        bool empty = r.IsEmptyElement;
        r.Read();
        return !empty;
    }

    // Moves to the next child element. False, past the parent's end tag, when there is none.
    // The caller consumes each child element it is given.
    private static bool NextChild(XmlReader r)
    {
        while (true)
        {
            switch (r.MoveToContent())
            {
                case XmlNodeType.Element:
                    return true;
                case XmlNodeType.EndElement:
                    r.Read();
                    return false;
                case XmlNodeType.None:
                    return false;
                default:
                    r.Read();
                    break;
            }
        }
    }
}
