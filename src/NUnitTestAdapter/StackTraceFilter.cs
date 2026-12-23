// ***********************************************************************
// Copyright (c) 2026 Charlie Poole, 2026 Terje Sandstrom
// ***********************************************************************

using System;
using System.IO;
using System.Linq;

namespace NUnit.VisualStudio.TestAdapter;

internal static class StackTraceFilter
{
    // Only the frames NUnit uses to invoke the test, not all of System.Reflection,
    // so frames where the test's own reflection call fails stay.
    private static readonly string[] NoiseFrames =
    [
        "System.Runtime.",
        "NUnit.Framework.Internal.",
        "System.RuntimeMethodHandle.InvokeMethod",
        "System.Reflection.MethodBaseInvoker.",
        "System.Reflection.RuntimeMethodInfo.Invoke",
        "System.Reflection.RuntimeMethodInfo.UnsafeInvokeInternal"
    ];

    public static string Apply(string stackTrace)
    {
        if (string.IsNullOrEmpty(stackTrace))
            return stackTrace;

        var result = new System.Text.StringBuilder();
        using var reader = new StringReader(stackTrace);
        while (reader.ReadLine() is { } line)
        {
            // MoveNext frames stay: on .NET Framework the throw location in an async method
            // is shown as <Method>d__0.MoveNext(), and handwritten enumerators have them too.
            if (IsNoise(line))
                continue;
            result.AppendLine(line);
        }

        return result.ToString().TrimEnd();
    }

    private static bool IsNoise(string line) =>
        NoiseFrames.Any(frame => line.Contains(frame, StringComparison.Ordinal));
}
