namespace EventParseBench;

/// <summary>
/// What the adapter reads from a test-case event. Every parser fills one, so the benchmarks do the
/// same work and <see cref="Describe"/> can check that they agree.
/// </summary>
public sealed class ParsedEvent
{
    // The attributes the adapter reads: NUnitTestEvent, NUnitTestEventTestCase, TestConverter.
    public static readonly string[] AttributeNames =
        ["id", "name", "fullname", "methodname", "classname", "result", "label", "site", "start-time", "end-time", "duration", "seed"];

    public string[] Attributes { get; } = new string[AttributeNames.Length];

    public List<KeyValuePair<string, string>> Properties { get; } = [];

    public List<KeyValuePair<string, string>> Attachments { get; } = [];

    public List<string> AssertionStackTraces { get; } = [];

    public string FailureMessage { get; set; }

    public string FailureStackTrace { get; set; }

    public string ReasonMessage { get; set; }

    public string Output { get; set; }

    public string Describe() => string.Join(
        "|",
        string.Join(",", Attributes),
        string.Join(",", Properties),
        string.Join(",", Attachments),
        string.Join(",", AssertionStackTraces),
        FailureMessage,
        FailureStackTrace,
        ReasonMessage,
        Output);
}
