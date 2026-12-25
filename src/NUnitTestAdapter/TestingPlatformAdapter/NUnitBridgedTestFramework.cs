using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.Testing.Extensions.VSTestBridge;
using Microsoft.Testing.Extensions.VSTestBridge.Requests;
using Microsoft.Testing.Platform.Capabilities.TestFramework;
using Microsoft.Testing.Platform.Extensions.Messages;
using Microsoft.Testing.Platform.Messages;
using Microsoft.VisualStudio.TestPlatform.ObjectModel;
using Microsoft.VisualStudio.TestPlatform.ObjectModel.Adapter;

namespace NUnit.VisualStudio.TestAdapter.TestingPlatformAdapter
{
    internal sealed class NUnitBridgedTestFramework : SynchronizedSingleSessionVSTestBridgedTestFramework
    {
        private readonly CancellationTokenSource _internalCts = new();
        private readonly TestApplicationBuilderExtensions.NUnitTestFrameworkCapabilities _nunitCapabilities;
        private readonly FixtureDisplayName _fixtureDisplayName;
        private volatile bool _disposed;

        /// <summary>
        /// Gets the current NUnit framework instance for cancellation scenarios.
        /// This provides direct access to the IDataProducer implementation.
        /// Per TestFX Copilot guidance: NUnitBridgedTestFramework IS the IDataProducer.
        /// </summary>
        public static NUnitBridgedTestFramework CurrentInstance { get; private set; }

        /// <summary>
        /// Gets the current message bus for direct MTP communication
        /// </summary>
        public static IMessageBus CurrentMessageBus { get; private set; }

        /// <summary>
        /// Gets the current session UID for MTP operations
        /// </summary>
        public static object CurrentSessionUid { get; private set; }

        public NUnitBridgedTestFramework(
            NUnitExtension extension,
            Func<IEnumerable<Assembly>> getTestAssemblies,
            IServiceProvider serviceProvider,
            ITestFrameworkCapabilities capabilities,
            TestApplicationBuilderExtensions.NUnitTestFrameworkCapabilities nunitCapabilities)
            : base(extension, getTestAssemblies, serviceProvider, capabilities)
        {
            _nunitCapabilities = nunitCapabilities;
            _fixtureDisplayName = new FixtureDisplayName(nunitCapabilities);
            // Set the current instance for cancellation access (TestFX Copilot pattern)
            CurrentInstance = this;

            // Note: Can't use LogToDump here since we don't have access to NUnit3TestExecutor yet
            // This will be logged later when the executor is created
        }

        protected override bool UseFullyQualifiedNameAsTestNodeUid => true;

        protected override void AddAdditionalProperties(TestNode testNode, TestCase testCase)
        {
            var className = testCase.GetPropertyValue<string>(Seed.NUnitClassName, null);
            var methodName = testCase.GetPropertyValue<string>(Seed.NUnitMethodName, null);
            if (className is null || methodName is null)
                return;
            // The bridge builds the trx className from TypeName, so keep the fixture arguments there for trx (#1351).
            // Otherwise use the CLR type name, which VS real-time discovery needs to match the node (#1513).
            var property = TestMethodIdentifierBuilder.Create(
                testCase.Source, className, testCase.GetPropertyValue<string>(Seed.NUnitFixtureName, null), methodName,
                includeFixtureArguments: _nunitCapabilities.IsTrxReportEnabled);
            testNode.Properties.Add(property);
        }

        /// <inheritdoc />
        protected override Task SynchronizedDiscoverTestsAsync(
            VSTestDiscoverTestExecutionRequest request,
            IMessageBus messageBus,
            CancellationToken cancellationToken)
        {
            new NUnit3TestDiscoverer()
                .DiscoverTests(request.AssemblyPaths, request.DiscoveryContext, request.MessageLogger,
                    new FixtureDisplayNameDiscoverySink(request.DiscoverySink, _fixtureDisplayName));

            return Task.CompletedTask;
        }

        protected override Task SynchronizedRunTestsAsync(
        VSTestRunTestExecutionRequest request,
        IMessageBus messageBus,
        CancellationToken cancellationToken)
        {
            CurrentMessageBus = messageBus;
            CurrentSessionUid = request.Session?.SessionUid;

            var nunitExecutor = new NUnit3TestExecutor(isMTP: true);
            ITestExecutor executor = nunitExecutor;

            nunitExecutor.LogToDump("SynchronizedRunTestsAsync", "Creating cancellation token");
            using var combinedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _internalCts.Token);

            nunitExecutor.LogToDump("SynchronizedRunTestsAsync", "Registering cancellation callback");
            using (combinedCts.Token.Register(() =>
            {
                nunitExecutor.LogToDump("CANCELLATION CALLBACK", "Starting");
                executor.Cancel();
                Thread.Sleep(100);
                nunitExecutor.LogToDump("CANCELLATION CALLBACK", "Completed");
            }))
            {
                nunitExecutor.LogToDump("SynchronizedRunTestsAsync", "Calling executor.RunTests - START");
                executor.RunTests(request.AssemblyPaths, request.RunContext, new FixtureDisplayNameFrameworkHandle(request.FrameworkHandle, _fixtureDisplayName));
                nunitExecutor.LogToDump("SynchronizedRunTestsAsync", "Calling executor.RunTests - COMPLETED");
            }
            nunitExecutor.LogToDump("SynchronizedRunTestsAsync", "Exited using block");

            nunitExecutor.LogToDump("SynchronizedRunTestsAsync", "EXIT");
            return Task.CompletedTask;
        }


        protected override void Dispose(bool disposing)
        {
            if (disposing && !_disposed)
            {
                _disposed = true;

                // Simple cleanup only
                _internalCts?.Cancel();
                _internalCts?.Dispose();

                // Clear static references
                if (CurrentInstance == this)
                {
                    CurrentInstance = null;
                    CurrentMessageBus = null;
                    CurrentSessionUid = null;
                }
            }

            base.Dispose(disposing);
        }
    }
}
