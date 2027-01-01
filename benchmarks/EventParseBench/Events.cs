namespace EventParseBench;

public enum EventKind
{
    Passed,
    Failed,
}

/// <summary>
/// Test events as the framework sends them: one line, no indentation. The XML is taken from the
/// adapter's NUnitTestEventsTests. NUnit has no JSON format: the JSON here is one possible mapping,
/// attributes as properties and repeated children as arrays.
/// </summary>
public static class Events
{
    public const string StartTestXml =
        """<start-test id="0-1139" parentId="0-1138" name="Test2" fullname="NUnitTestDemo.SetUpFixture.TestFixture2.Test2" type="TestMethod"/>""";

    public const string StartTestJson =
        """{"event":"start-test","id":"0-1139","parentId":"0-1138","name":"Test2","fullname":"NUnitTestDemo.SetUpFixture.TestFixture2.Test2","type":"TestMethod"}""";

    public const string PassedXml =
        """<test-case id="0-1006" name="AsyncTaskTestSucceeds" fullname="NUnitTestDemo.AsyncTests.AsyncTaskTestSucceeds" methodname="AsyncTaskTestSucceeds" classname="NUnitTestDemo.AsyncTests" runstate="Runnable" seed="1350317088" result="Passed" start-time="2020-01-23 18:07:42Z" end-time="2020-01-23 18:07:42Z" duration="0.001131" asserts="1" parentId="0-1004"><properties><property name="Expect" value="Pass"/></properties></test-case>""";

    public const string PassedJson =
        """{"event":"test-case","id":"0-1006","name":"AsyncTaskTestSucceeds","fullname":"NUnitTestDemo.AsyncTests.AsyncTaskTestSucceeds","methodname":"AsyncTaskTestSucceeds","classname":"NUnitTestDemo.AsyncTests","runstate":"Runnable","seed":"1350317088","result":"Passed","start-time":"2020-01-23 18:07:42Z","end-time":"2020-01-23 18:07:42Z","duration":"0.001131","asserts":"1","parentId":"0-1004","properties":[{"name":"Expect","value":"Pass"}]}""";

    // A multi-line raw string: the CDATA sections hold line breaks. The reader does not normalize them,
    // so they are made LF here, as in the JSON, whatever line endings the checkout has.
    public static readonly string FailedXml =
"""
<test-case id="0-1076" name="TestFails" fullname="NUnitTestDemo.SimpleTests.TestFails" methodname="TestFails" classname="NUnitTestDemo.SimpleTests" runstate="Runnable" seed="325575216" result="Failed" label="Error" site="Test" start-time="2020-01-23 18:07:42Z" end-time="2020-01-23 18:07:42Z" duration="0.001060" asserts="1" parentId="0-1073"><properties><property name="Expect" value="Failure"/><property name="Category" value="Slow"/></properties><failure><message><![CDATA[  Expected: 5
  But was:  4
]]></message><stack-trace><![CDATA[   at NUnitTestDemo.SimpleTests.TestFails() in D:\repos\NUnit\nunit3-vs-adapter-demo\src\csharp\SimpleTests.cs:line 29
]]></stack-trace></failure><output><![CDATA[Some output from the test
]]></output><assertions><assertion result="Failed"><message><![CDATA[  Expected: 5
  But was:  4
]]></message><stack-trace><![CDATA[   at NUnitTestDemo.SimpleTests.TestFails() in D:\repos\NUnit\nunit3-vs-adapter-demo\src\csharp\SimpleTests.cs:line 29
]]></stack-trace></assertion></assertions><attachments><attachment><filePath>C:\temp\screenshot.png</filePath><description><![CDATA[Screenshot]]></description></attachment></attachments></test-case>
""".Replace("\r\n", "\n");

    public const string FailedJson =
        """{"event":"test-case","id":"0-1076","name":"TestFails","fullname":"NUnitTestDemo.SimpleTests.TestFails","methodname":"TestFails","classname":"NUnitTestDemo.SimpleTests","runstate":"Runnable","seed":"325575216","result":"Failed","label":"Error","site":"Test","start-time":"2020-01-23 18:07:42Z","end-time":"2020-01-23 18:07:42Z","duration":"0.001060","asserts":"1","parentId":"0-1073","properties":[{"name":"Expect","value":"Failure"},{"name":"Category","value":"Slow"}],"failure":{"message":"  Expected: 5\n  But was:  4\n","stack-trace":"   at NUnitTestDemo.SimpleTests.TestFails() in D:\\repos\\NUnit\\nunit3-vs-adapter-demo\\src\\csharp\\SimpleTests.cs:line 29\n"},"output":"Some output from the test\n","assertions":[{"result":"Failed","message":"  Expected: 5\n  But was:  4\n","stack-trace":"   at NUnitTestDemo.SimpleTests.TestFails() in D:\\repos\\NUnit\\nunit3-vs-adapter-demo\\src\\csharp\\SimpleTests.cs:line 29\n"}],"attachments":[{"filePath":"C:\\temp\\screenshot.png","description":"Screenshot"}]}""";

    public static string Xml(EventKind kind) => kind == EventKind.Passed ? PassedXml : FailedXml;

    public static string Json(EventKind kind) => kind == EventKind.Passed ? PassedJson : FailedJson;
}
