using System.Xml;

namespace NUnit.VisualStudio.TestAdapter.NUnitEngine;

public interface INUnitTestEventSuiteFinished : INUnitTestEvent
{
    string ReasonMessage { get; }
    bool HasReason { get; }
    string FailureMessage { get; }
    bool HasFailure { get; }
    string StackTrace { get; }
}

/// <summary>
/// Handles the NUnit 'test-suite' event.
/// </summary>
public class NUnitTestEventSuiteFinished : NUnitTestEvent, INUnitTestEventSuiteFinished
{
    public NUnitTestEventSuiteFinished(INUnitTestEventForXml node) : this(node.Node)
    { }
    public NUnitTestEventSuiteFinished(string testEvent) : this(XmlHelper.CreateXmlNode(testEvent))
    { }

    public NUnitTestEventSuiteFinished(XmlNode node) : base(node)
    {
        if (node.Name != "test-suite")
            throw new NUnitEventWrongTypeException($"Expected 'test-suite', got {node.Name}");
        var failureNode = Node.FirstChildElement("failure");
        if (failureNode != null)
        {
            FailureMessage = failureNode.FirstChildElement("message")?.InnerText.UnEscapeUnicodeColorCodesCharacters();
            StackTrace = failureNode.FirstChildElement("stack-trace")?.InnerText.UnEscapeUnicodeColorCodesCharacters();
        }
        ReasonMessage = Node.FirstChildElement("reason")?.FirstChildElement("message")?.InnerText.UnEscapeUnicodeColorCodesCharacters();
    }

    public string ReasonMessage { get; }

    public bool HasReason => !string.IsNullOrEmpty(ReasonMessage);
    public string FailureMessage { get; } = "";

    public string StackTrace { get; } = "";

    public bool HasFailure => !string.IsNullOrEmpty(FailureMessage);
}