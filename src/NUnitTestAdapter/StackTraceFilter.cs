// ***********************************************************************
// Copyright (c) 2026 Charlie Poole, 2026 Terje Sandstrom
// ***********************************************************************

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace NUnit.VisualStudio.TestAdapter;

internal static class StackTraceFilter
{
    private static readonly string[] NoiseFrames =
    [
        "System.Runtime.",
        "NUnit.Framework.Internal."
    ];

    // The frames NUnit uses to invoke the test method. The same frames appear when a test
    // calls MethodInfo.Invoke itself, so they are only removed at the end of a trace.
    private static readonly string[] InvokeFrames =
    [
        "System.RuntimeMethodHandle.InvokeMethod",
        "System.Reflection.MethodBaseInvoker.",
        "System.Reflection.RuntimeMethodInfo.Invoke",
        "System.Reflection.RuntimeMethodInfo.UnsafeInvokeInternal"
    ];

    public static string Apply(string stackTrace)
    {
        if (string.IsNullOrEmpty(stackTrace))
            return stackTrace;

        var lines = new List<string>();
        using var reader = new StringReader(stackTrace);
        while (reader.ReadLine() is { } line)
        {
            // MoveNext frames stay: on .NET Framework the throw location in an async method
            // is shown as <Method>d__0.MoveNext(), and handwritten enumerators have them too.
            if (!ContainsAny(line, NoiseFrames))
                lines.Add(line);
        }

        return string.Join(Environment.NewLine, WithoutTrailingInvokeFrames(lines)).TrimEnd();
    }

    /// <summary>
    /// Removes invoke frames that end a trace, or end a block when the next line starts a new one,
    /// such as the numbered "1)    at ..." traces NUnit adds for each failure.
    /// </summary>
    private static IEnumerable<string> WithoutTrailingInvokeFrames(List<string> lines)
    {
        var kept = new Stack<string>();
        bool atEndOfBlock = true;
        for (int i = lines.Count - 1; i >= 0; i--)
        {
            var line = lines[i];
            if (atEndOfBlock && ContainsAny(line, InvokeFrames))
                continue;
            kept.Push(line);
            atEndOfBlock = !IsFrameContinuation(line);
        }

        return kept;
    }

    private static bool IsFrameContinuation(string line) =>
        line.TrimStart().StartsWith("at ", StringComparison.Ordinal);

    private static bool ContainsAny(string line, string[] fragments) =>
        fragments.Any(fragment => line.Contains(fragment, StringComparison.Ordinal));
}
