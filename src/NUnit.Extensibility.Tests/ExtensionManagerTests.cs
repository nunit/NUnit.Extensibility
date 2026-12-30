// Copyright (c) Charlie Poole, Rob Prouse and Contributors. MIT License - see LICENSE.txt

using System;
using System.Linq;
using NUnit.Framework;
using NUnit.Engine;
using NUnit.Engine.Extensibility;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using System.Collections.Generic;

namespace NUnit.Extensibility
{
    [TestFixture("/NUnit/Engine/TypeExtensions/")]
    public class ExtensionManagerTests
    {
        private static readonly Assembly THIS_ASSEMBLY = typeof(ExtensionManagerTests).Assembly;
        private static readonly string THIS_ASSEMBLY_DIRECTORY = Path.GetDirectoryName(THIS_ASSEMBLY.Location)!;
        private const string FAKE_EXTENSIONS_FILENAME = "FakeExtensions.dll";
        private static readonly string FAKE_EXTENSIONS_PARENT_DIRECTORY =
#if NETFRAMEWORK
            Path.Combine(new DirectoryInfo(THIS_ASSEMBLY_DIRECTORY).Parent!.FullName, "fakes/net462");
#else
            Path.Combine(new DirectoryInfo(THIS_ASSEMBLY_DIRECTORY).Parent!.FullName, "fakes/netstandard2.0");
#endif
#if SUPPORT_V3_EXTENSIONS
        private static readonly string FAKE_V3_EXTENSIONS_DIRECTORY =
#if NETFRAMEWORK
            Path.Combine(new DirectoryInfo(THIS_ASSEMBLY_DIRECTORY).Parent!.FullName, "fakes/v3/net462");
#else
            Path.Combine(new DirectoryInfo(THIS_ASSEMBLY_DIRECTORY).Parent!.FullName, "fakes/v3/netstandard2.0");
#endif
#endif

        private const string FAKE_AGENT_LAUNCHER_EXTENSION = "NUnit.Engine.Fakes.FakeAgentLauncherExtension";
        private const string FAKE_FRAMEWORK_DRIVER_EXTENSION = "NUnit.Engine.Fakes.FakeFrameworkDriverExtension";
        private const string FAKE_PROJECT_LOADER_EXTENSION = "NUnit.Engine.Fakes.FakeProjectLoaderExtension";
        private const string FAKE_RESULT_WRITER_EXTENSION = "NUnit.Engine.Fakes.FakeResultWriterExtension";
        private const string FAKE_EVENT_LISTENER_EXTENSION = "NUnit.Engine.Fakes.FakeEventListenerExtension";
        private const string FAKE_SERVICE_EXTENSION = "NUnit.Engine.Fakes.FakeServiceExtension";
        private const string FAKE_DISABLED_EXTENSION = "NUnit.Engine.Fakes.FakeDisabledExtension";
        private const string FAKE_EXTENSION_WITH_NO_EXTENSION_POINT = "NUnit.Engine.Fakes.FakeExtension_NoExtensionPointFound";
        private const string FAKE_EXTENSION_REQUIRING_OLD_EXTENSIBILITY = "NUnit.Engine.Fakes.FakeExtensionRequiringOldExtensibility";
        private const string FAKE_DISPOSABLE_EXTENSION = "NUnit.Engine.Fakes.FakeDisposableExtension";
        private const string FAKE_NETFRAMEWORK_ONLY_EXTENSION = "NUnit.Engine.Fakes.FakeNetFrameworkOnlyExtension";
        private const string FAKE_NETSTANDARD_ONLY_EXTENSION = "NUnit.Engine.Fakes.FakeNetStandardOnlyExtension";
        private const string FAKE_V3_PROJECT_LOADER_EXTENSION = "NUnit.Engine.Fakes.FakeV3ProjectLoaderExtension";
        private const string FAKE_V3_RESULT_WRITER_EXTENSION = "NUnit.Engine.Fakes.FakeV3ResultWriterExtension";
        private const string FAKE_V3_EVENT_LISTENER_EXTENSION = "NUnit.Engine.Fakes.FakeV3EventListenerExtension";
        private const string FAKE_V3_SERVICE_EXTENSION = "NUnit.Engine.Fakes.FakeV3ServiceExtension";

        // The builds of the fakes, with an extension found only in each of them
#if NETFRAMEWORK
        private const string THIS_RUNTIME = "net462";
        private const string THIS_RUNTIME_ONLY_EXTENSION = FAKE_NETFRAMEWORK_ONLY_EXTENSION;
        private const string OTHER_RUNTIME = "netstandard2.0";
        private const string OTHER_RUNTIME_ONLY_EXTENSION = FAKE_NETSTANDARD_ONLY_EXTENSION;
#else
        private const string THIS_RUNTIME = "netstandard2.0";
        private const string THIS_RUNTIME_ONLY_EXTENSION = FAKE_NETSTANDARD_ONLY_EXTENSION;
        private const string OTHER_RUNTIME = "net462";
        private const string OTHER_RUNTIME_ONLY_EXTENSION = FAKE_NETFRAMEWORK_ONLY_EXTENSION;
#endif

        private readonly string[] KnownExtensions =
        {
            FAKE_AGENT_LAUNCHER_EXTENSION,
            FAKE_FRAMEWORK_DRIVER_EXTENSION,
            FAKE_PROJECT_LOADER_EXTENSION,
            FAKE_RESULT_WRITER_EXTENSION,
            FAKE_EVENT_LISTENER_EXTENSION,
            FAKE_SERVICE_EXTENSION,
            FAKE_DISABLED_EXTENSION,
            FAKE_EXTENSION_WITH_NO_EXTENSION_POINT,
            FAKE_EXTENSION_REQUIRING_OLD_EXTENSIBILITY,
            FAKE_DISPOSABLE_EXTENSION,
            THIS_RUNTIME_ONLY_EXTENSION,
#if SUPPORT_V3_EXTENSIONS
            FAKE_V3_PROJECT_LOADER_EXTENSION,
            FAKE_V3_RESULT_WRITER_EXTENSION,
            FAKE_V3_EVENT_LISTENER_EXTENSION,
            FAKE_V3_SERVICE_EXTENSION
#endif
        };

        // Extensions that NUnit 4 can't run. They are found, but reported as errors.
        private static readonly string[] ExtensionsThatCannotRun =
        {
            FAKE_EXTENSION_REQUIRING_OLD_EXTENSIBILITY,
#if SUPPORT_V3_EXTENSIONS
            FAKE_V3_PROJECT_LOADER_EXTENSION,
            FAKE_V3_SERVICE_EXTENSION
#endif
        };

        private ExtensionManager _extensionManager;
        private string _defaultTestExtensionPath;

        private string[] _expectedExtensionPointPaths;
        private Type[] _expectedExtensionPointTypes;
        private int[] _expectedExtensionCounts;

        public ExtensionManagerTests(string defaultTestExtensionPath)
        {
            Guard.ArgumentValid(
                defaultTestExtensionPath.StartsWith('/') && defaultTestExtensionPath.EndsWith('/'),
                "Path must start and end with '/'", nameof(defaultTestExtensionPath));

            _defaultTestExtensionPath = defaultTestExtensionPath;
            var prefix = defaultTestExtensionPath ?? "/NUnit/Extensibility/TypeExtensions/";

            _expectedExtensionPointPaths =
            [
                "/NUnit/Engine/AgentLaunchers",
                "/NUnit/Engine/FrameworkDrivers",
                "/NUnit/Engine/ProjectLoaders",
                "/NUnit/Engine/ResultWriters",
                "/NUnit/Engine/TestEventListeners",
                "/NUnit/Engine/Services"
            ];

            _expectedExtensionPointTypes =
            [
                typeof(IAgentLauncher),
                typeof(IDriverFactory),
                typeof(IProjectLoader),
                typeof(IResultWriter),
                typeof(ITestEventListener),
                typeof(IService)
            ];

#if SUPPORT_V3_EXTENSIONS
            _expectedExtensionCounts = [1, 1, 2, 2, 6, 2];
#else
            _expectedExtensionCounts = [1, 1, 1, 1, 5, 1];
#endif
        }

        [SetUp]
        public void CreateExtensionManager()
        {
            _extensionManager = new ExtensionManager() { TypeExtensionPath = _defaultTestExtensionPath };

            // Find actual extension points.
            _extensionManager.FindExtensionPoints(Assembly.LoadFrom(Path.Combine(FAKE_EXTENSIONS_PARENT_DIRECTORY, FAKE_EXTENSIONS_FILENAME)));

            // Find Fake Extensions using alternate start directory
            _extensionManager.FindExtensionAssemblies(FAKE_EXTENSIONS_PARENT_DIRECTORY);
#if SUPPORT_V3_EXTENSIONS
            _extensionManager.FindExtensionAssemblies(FAKE_V3_EXTENSIONS_DIRECTORY);
#endif
            _extensionManager.InstallExtensions();
        }

        [Test]
        public void AllKnownExtensionPointsAreFound()
        {
            Assert.That(_extensionManager.ExtensionPoints.Select(ep => ep.Path),
                Is.EquivalentTo(_expectedExtensionPointPaths));
        }

        [Test]
        public void AllKnownExtensionsAreFound()
        {
            Assert.That(_extensionManager.Extensions.Select(ext => ext.TypeName),
                Is.EquivalentTo(KnownExtensions));
        }

        [TestCase("FakeProjectLoaderExtension", true)]
        [TestCase("FakeEventListenerExtension", true)]
        [TestCase("FakeExtensionRequiringNewExtensibility", false)]
        [TestCase("FakeExtensionRequiringNewHost", false)]
        public void DiscoversExtensionsThatMeetVersionRequirements(string typeName, bool expected)
        {
            var found = _extensionManager.Extensions.Any(ext => ext.TypeName == $"NUnit.Engine.Fakes.{typeName}");
            Assert.That(found, Is.EqualTo(expected));
        }

        [TestCase("998.0.0.0", false)]
        [TestCase("999.0.0.0", true)]
        [TestCase("1000.0.0.0", true)]
        public void ExplicitHostAssemblyDeterminesVersionButNotLoadableTargetFrameworks(string version, bool expected)
        {
            const string requiresNewHost = "NUnit.Engine.Fakes.FakeExtensionRequiringNewHost";
            var name = new AssemblyName("ExplicitHost") { Version = new Version(version) };
            // A dynamic assembly has no on-disk target-framework metadata. The
            // running entry assembly must still determine framework compatibility.
            var host = AssemblyBuilder.DefineDynamicAssembly(name, AssemblyBuilderAccess.Run);
            var manager = FindFakeExtensions(false, host, OTHER_RUNTIME, THIS_RUNTIME);
            try
            {
                Assert.That(manager.Extensions.Any(ext => ext.TypeName == requiresNewHost), Is.EqualTo(expected));
                Assert.That(manager.Extensions.Any(ext => ext.TypeName == THIS_RUNTIME_ONLY_EXTENSION), Is.True);
                Assert.That(manager.Extensions.Any(ext => ext.TypeName == OTHER_RUNTIME_ONLY_EXTENSION), Is.False);
            }
            finally
            {
                manager.Dispose();
            }
        }

        [Test]
        public void ExplicitHostAssemblyDoesNotRestrictListingOtherTargetFrameworks()
        {
            var name = new AssemblyName("ListingHost") { Version = new Version(999, 0, 0, 0) };
            var host = AssemblyBuilder.DefineDynamicAssembly(name, AssemblyBuilderAccess.Run);
            var manager = FindFakeExtensions(true, host, THIS_RUNTIME, OTHER_RUNTIME);
            try
            {
                Assert.That(manager.Extensions.Any(ext => ext.TypeName == "NUnit.Engine.Fakes.FakeExtensionRequiringNewHost"), Is.True);
                Assert.That(manager.Extensions.Any(ext => ext.TypeName == THIS_RUNTIME_ONLY_EXTENSION), Is.True);
                Assert.That(manager.Extensions.Any(ext => ext.TypeName == OTHER_RUNTIME_ONLY_EXTENSION), Is.True);
            }
            finally
            {
                manager.Dispose();
            }
        }

        [TestCase("4.0.1.0", "4.0.0", true)]
        [TestCase("4.0.1.0", "4.0.2", false)]
        [TestCase("4.1.0.0", "4.0", true)]
        [TestCase("4.1.0.0", "4.2", false)]
        [TestCase("4.0.0.0", "4.0.0.0", true)]
        [TestCase(null, "4.0", false)]
        public void MeetsMinimumVersion(string? actual, string minimum, bool expected)
        {
            var actualVersion = actual is null ? null : new Version(actual);
            Assert.That(ExtensionManager.MeetsMinimumVersion(actualVersion, new Version(minimum)), Is.EqualTo(expected));
        }

        [Test]
        public void AllExtensionsUseTheLatestVersion()
        {
            // We have two builds of FakeExtensions. Version 2
            // should be used rather than 1 for all extensions.
            foreach (var node in _extensionManager.Extensions)
            {
                string expectedVersion = node.TypeName.Contains("V3") ? "1.0.0.0" : "2.0.0.0";
                Assert.That(node.AssemblyVersion.ToString(), Is.EqualTo(expectedVersion));
            }
        }

        [Test]
        public void AllExtensionsHaveCorrectStatus()
        {
            foreach (var node in _extensionManager.Extensions)
            {
                var expectedStatus = node.TypeName == FAKE_EXTENSION_WITH_NO_EXTENSION_POINT
                    ? ExtensionStatus.Unknown
                    : ExtensionsThatCannotRun.Contains(node.TypeName)
                        ? ExtensionStatus.Error
                        : ExtensionStatus.Unloaded;
                Assert.That(node.Status, Is.EqualTo(expectedStatus), $"Invalid Status for {node.TypeName}");
            }
        }

        [Test]
        public void AllKnownExtensionsAreEnabledAsRequired()
        {
            foreach (var node in _extensionManager.Extensions)
            {
                var shouldBeEnabled = node.TypeName != FAKE_DISABLED_EXTENSION
                    && !ExtensionsThatCannotRun.Contains(node.TypeName);
                Assert.That(node.Enabled, Is.EqualTo(shouldBeEnabled), $"Invalid Enabled for {node.TypeName}");
            }
        }

        [Test]
        public void ExtensionRequiringExtensibilityBelow4_0IsReportedWithTheReason()
        {
            var node = GetExtensionNode(FAKE_EXTENSION_REQUIRING_OLD_EXTENSIBILITY);

            Assert.That(node.Status, Is.EqualTo(ExtensionStatus.Error));
            Assert.That(node.Exception?.Message, Does.Contain("ExtensibilityVersion").And.Contain("3.99").And.Contain("4.0"));
        }

        [TestCaseSource(nameof(ExtensionsThatCannotRun))]
        public void ExtensionThatCannotRunStaysDisabledWhenEnabledByName(string typeName)
        {
            _extensionManager.EnableExtension(typeName, true);

            var node = GetExtensionNode(typeName);
            Assert.That(node.Enabled, Is.False);
            Assert.That(node.Status, Is.EqualTo(ExtensionStatus.Error));
        }

        private ExtensionNode GetExtensionNode(string typeName) =>
            _extensionManager.Extensions.Single(node => node.TypeName == typeName);

        [Test]
        public void CanGetExtensionPointsByPath()
        {
            for (int i = 0; i < _expectedExtensionPointPaths.Length; i++)
            {
                var path = _expectedExtensionPointPaths[i];
                var type = _expectedExtensionPointTypes[i];
                var ep = _extensionManager.GetExtensionPoint(path);
                Assert.That(ep, Is.Not.Null);
                Assert.That(ep.Path, Is.EqualTo(path));
                Assert.That(ep.TypeName, Is.EqualTo(type.FullName));
            }
        }

        [Test]
        public void CanGetExtensionPointByType()
        {
            for (int i = 0; i < _expectedExtensionPointPaths.Length; i++)
            {
                var path = _expectedExtensionPointPaths[i];
                var type = _expectedExtensionPointTypes[i];
                var ep = _extensionManager.GetExtensionPoint(type);
                Assert.That(ep, Is.Not.Null);
                Assert.That(ep.Path, Is.EqualTo(path));
                Assert.That(ep.TypeName, Is.EqualTo(type.FullName));
            }
        }

        [Test]
        public void ExtensionsAreAddedToExtensionPoint()
        {
            for (int i = 0; i < _expectedExtensionPointPaths.Length; i++)
            {
                var path = _expectedExtensionPointPaths[i];
                var extensionCount = _expectedExtensionCounts[i];
                var ep = _extensionManager.GetExtensionPoint(path);
                Assume.That(ep, Is.Not.Null);
                Assert.That(ep.Extensions.Count, Is.EqualTo(extensionCount), $"Failed for ExtensionPoint {path}");
            }
        }

#if SUPPORT_V3_EXTENSIONS
        [Test]
        public void V3EventListenerIsCreatedAndReceivesEvents()
        {
            var node = GetExtensionNode(FAKE_V3_EVENT_LISTENER_EXTENSION);

            var listener = node.ExtensionObject as ITestEventListener;

            Assert.That(listener, Is.Not.Null, $"No listener created: {node.Exception}");
            Assert.That(node.Status, Is.EqualTo(ExtensionStatus.Loaded));

            var savedOut = Console.Out;
            var output = new StringWriter();
            try
            {
                Console.SetOut(output);
                listener!.OnTestEvent("<test-case id='1-1001'/>");
            }
            finally
            {
                Console.SetOut(savedOut);
            }

            Assert.That(output.ToString(), Does.Contain("EventListener: <test-case id='1-1001'/>"));
        }

        [Test]
        public void V3ResultWriterIsCreated()
        {
            var node = GetExtensionNode(FAKE_V3_RESULT_WRITER_EXTENSION);

            Assert.That(node.ExtensionObject, Is.InstanceOf<IResultWriter>(), $"No result writer created: {node.Exception}");
            Assert.That(node.Status, Is.EqualTo(ExtensionStatus.Loaded));
        }

        [Test]
        public void V3EventListenerIsReturnedByGetExtensions()
        {
            Assert.That(_extensionManager.GetExtensions<ITestEventListener>(),
                Has.Some.InstanceOf<Wrappers.TestEventListenerWrapper>());
        }

        [TestCase(FAKE_V3_PROJECT_LOADER_EXTENSION, "/NUnit/Engine/ProjectLoaders")]
        [TestCase(FAKE_V3_SERVICE_EXTENSION, "/NUnit/Engine/Services")]
        public void V3ExtensionThatCannotBeWrappedIsReportedWithTheReason(string typeName, string path)
        {
            // The extension object isn't used: the error is reported when the extension is found.
            var node = GetExtensionNode(typeName);

            Assert.That(node.Status, Is.EqualTo(ExtensionStatus.Error));
            Assert.That(node.Path, Is.EqualTo(path));
            Assert.That(node.Exception?.Message, Does.Contain("wrapper").And.Contain(path));
        }
#endif

        [Test]
        public void ExtensionMayBeDisabledByDefault()
        {
            Assert.That(_extensionManager.Extensions,
                Has.One.Property(nameof(ExtensionNode.TypeName)).EqualTo(FAKE_DISABLED_EXTENSION)
                   .And.Property(nameof(ExtensionNode.Enabled)).False);
        }

        [Test]
        public void DisabledExtensionMayBeEnabled()
        {
            _extensionManager.EnableExtension(FAKE_DISABLED_EXTENSION, true);

            Assert.That(_extensionManager.Extensions,
                Has.One.Property(nameof(ExtensionNode.TypeName)).EqualTo(FAKE_DISABLED_EXTENSION)
                   .And.Property(nameof(ExtensionNode.Enabled)).True);
        }

        [Test]
        public void SkipsGracefullyLoadingOtherFrameworkExtensionAssembly()
        {
            //May be null on mono
            Assume.That(Assembly.GetEntryAssembly(), Is.Not.Null, "Entry assembly is null, framework loading validation will be skipped.");

#if NETCOREAPP
            // Attempt to load the .NET 4.6.2 version of the extensions from the .NET 8.0 tests
            var assemblyName = Path.Combine(GetSiblingDirectory("net462"), "nunit.extensibility.tests.exe");
#else
            // Attempt to load the .NET 8.0 version of the extensions from the .NET 4.6.2 tests
            var assemblyName = Path.Combine(GetSiblingDirectory("net8.0"), "nunit.extensibility.tests.dll");
#endif
            Assert.That(assemblyName, Does.Exist);
            Console.WriteLine($"{assemblyName} does exist");

            var service = new ExtensionManager();
            service.FindExtensionPoints(typeof(ExtensionManager).Assembly);
            service.FindExtensionPoints(typeof(ITestEngine).Assembly);
            var extensionAssembly = new ExtensionAssembly(assemblyName, false);

            Assert.That(() => service.FindExtensionsInAssembly(extensionAssembly), Throws.Nothing);
        }

        [Test]
        public void ExtensionsForAnotherRuntimeAreIgnoredByDefault()
        {
            Assert.That(FindFakeExtensions(false, OTHER_RUNTIME).Extensions, Is.Empty);
        }

        [Test]
        public void ExtensionsForAnotherRuntimeAreFoundOnRequest()
        {
            var manager = FindFakeExtensions(true, OTHER_RUNTIME);

            // The fakes don't specify a path, so this also shows that their
            // extension points can be deduced from types for the other runtime.
            var node = manager.Extensions.Single(ext => ext.TypeName == FAKE_FRAMEWORK_DRIVER_EXTENSION);
            Assert.That(node.Path, Is.EqualTo("/NUnit/Engine/FrameworkDrivers"));
            Assert.That(node.Status, Is.EqualTo(ExtensionStatus.Unloaded));
            Assert.That(node.AssemblyPath, Does.Contain(OTHER_RUNTIME));

            Assert.That(manager.Extensions.Select(ext => ext.TypeName),
                Is.EquivalentTo(KnownExtensions.Where(name => !name.Contains("V3") && name != THIS_RUNTIME_ONLY_EXTENSION).Concat(new[] { OTHER_RUNTIME_ONLY_EXTENSION })));
        }

        [TestCase(THIS_RUNTIME)]
        [TestCase(OTHER_RUNTIME)]
        public void ExtensionPointIsFoundWhenAnotherInterfaceCannotBeResolved(string runtime)
        {
            var node = FindFakeExtensions(true, runtime).Extensions.Single(ext => ext.TypeName == FAKE_DISPOSABLE_EXTENSION);

            Assert.That(node.Path, Is.EqualTo("/NUnit/Engine/TestEventListeners"));
            Assert.That(node.Status, Is.EqualTo(ExtensionStatus.Unloaded));
        }

        [TestCase(THIS_RUNTIME, OTHER_RUNTIME)]
        [TestCase(OTHER_RUNTIME, THIS_RUNTIME)]
        public void ExtensionsInAnyBuildAreFoundOnRequest(params string[] runtimes)
        {
            var manager = FindFakeExtensions(true, runtimes);

            // Those in both builds are found once
            Assert.That(manager.Extensions.Select(ext => ext.TypeName),
                Is.EquivalentTo(KnownExtensions.Where(name => !name.Contains("V3")).Concat(new[] { OTHER_RUNTIME_ONLY_EXTENSION })));
            Assert.That(manager.GetExtensionPoint("/NUnit/Engine/TestEventListeners")!.Extensions.Select(ext => ext.TypeName), Is.Unique);
        }

        [TestCase(THIS_RUNTIME, OTHER_RUNTIME)]
        [TestCase(OTHER_RUNTIME, THIS_RUNTIME)]
        public void BuildTheHostCanLoadIsPreferred(params string[] runtimes)
        {
            foreach (var node in FindFakeExtensions(true, runtimes).Extensions)
            {
                string expected = node.TypeName == OTHER_RUNTIME_ONLY_EXTENSION ? OTHER_RUNTIME : THIS_RUNTIME;
                Assert.That(node.AssemblyPath, Does.Contain(expected), node.TypeName);
            }
        }

        [TestCase(THIS_RUNTIME, OTHER_RUNTIME)]
        [TestCase(OTHER_RUNTIME, THIS_RUNTIME)]
        public void OnlyTheBuildTheHostCanLoadIsUsedByDefault(params string[] runtimes)
        {
            Assert.That(FindFakeExtensions(false, runtimes).Extensions.Select(ext => ext.TypeName),
                Is.EquivalentTo(KnownExtensions.Where(name => !name.Contains("V3"))));
        }

        private ExtensionManager FindFakeExtensions(bool includeAllTargetFrameworks, params string[] runtimes)
            => FindFakeExtensions(includeAllTargetFrameworks, null, runtimes);

        private ExtensionManager FindFakeExtensions(bool includeAllTargetFrameworks, Assembly? hostAssembly, params string[] runtimes)
        {
            var fakes = Path.GetDirectoryName(FAKE_EXTENSIONS_PARENT_DIRECTORY)!;
            var manager = new ExtensionManager()
            {
                TypeExtensionPath = _defaultTestExtensionPath,
                IncludeAllTargetFrameworks = includeAllTargetFrameworks,
                HostAssembly = hostAssembly
            };

            manager.FindExtensionPoints(Assembly.LoadFrom(Path.Combine(FAKE_EXTENSIONS_PARENT_DIRECTORY, FAKE_EXTENSIONS_FILENAME)));
            foreach (var runtime in runtimes)
                manager.FindExtensionAssemblies(Path.Combine(fakes, runtime));
            manager.InstallExtensions();

            return manager;
        }

#if NETCOREAPP
        [TestCase("netstandard2.0", ExpectedResult = true)]
        //[TestCase("net462", ExpectedResult = false)]
        //[TestCase("net20", ExpectedResult = false)]
#elif NET40_OR_GREATER
        //[TestCase("netstandard2.0", ExpectedResult = false)]
        [TestCase("net462", ExpectedResult = true)]
        //[TestCase("net20", ExpectedResult = true)]
#else
        //[TestCase("netstandard2.0", ExpectedResult = false)]
        //[TestCase("net462", ExpectedResult = false)]
        //[TestCase("net20", ExpectedResult = true)]
#endif
        public bool LoadTargetFramework(string tfm)
        {
            return _extensionManager.CanLoadTargetFramework(THIS_ASSEMBLY, FakeExtensions());
        }

        //[TestCaseSource(nameof(ValidCombos))]
        public void ValidTargetFrameworkCombinations(FrameworkCombo combo)
        {
            Assert.That(() => _extensionManager.CanLoadTargetFramework(combo.RunnerAssembly, combo.ExtensionAssembly),
                Is.True);
        }

        //[TestCaseSource(nameof(InvalidTargetFrameworkCombos))]
        public void InvalidTargetFrameworkCombinations(FrameworkCombo combo)
        {
            Assert.That(() => _extensionManager.CanLoadTargetFramework(combo.RunnerAssembly, combo.ExtensionAssembly),
                Is.False);
        }

        //[TestCaseSource(nameof(InvalidRunnerCombos))]
        public void InvalidRunnerTargetFrameworkCombinations(FrameworkCombo combo)
        {
            var ex = Assert.Catch(() => _extensionManager.CanLoadTargetFramework(combo.RunnerAssembly, combo.ExtensionAssembly));
            Assert.That(ex.Message.Contains("not .NET Standard"));
        }

        // ExtensionAssembly is internal, so cannot be part of the public test parameters
        public struct FrameworkCombo
        {
            internal Assembly RunnerAssembly { get; }
            internal ExtensionAssembly ExtensionAssembly { get; }

            internal FrameworkCombo(Assembly runnerAsm, ExtensionAssembly extensionAsm)
            {
                RunnerAssembly = runnerAsm;
                ExtensionAssembly = extensionAsm;
            }

            public override string ToString() =>
                $"{RunnerAssembly.GetName()}:{ExtensionAssembly.AssemblyName}";
        }

        public static IEnumerable<TestCaseData> ValidCombos()
        {
#if NETCOREAPP
            Assembly netstandard =
                Assembly.LoadFile(Path.Combine(GetSiblingDirectory("netstandard2.0"), "nunit.engine.dll"));
            Assembly netcore = Assembly.GetExecutingAssembly();

            var extNetStandard = new ExtensionAssembly(netstandard.Location, false);
            var extNetCore = new ExtensionAssembly(netcore.Location, false);

            yield return new TestCaseData(new FrameworkCombo(netcore, extNetStandard)).SetName("ValidCombo(.NET Core, .NET Standard)");
            yield return new TestCaseData(new FrameworkCombo(netcore, extNetCore)).SetName("ValidCombo(.NET Core, .Net Core)");
#else
            Assembly netFramework = typeof(ExtensionManager).Assembly;

            var extNetFramework = new ExtensionAssembly(netFramework.Location, false);
            var extNetStandard = new ExtensionAssembly(Path.Combine(GetSiblingDirectory("netstandard2.0"), "nunit.engine.dll"), false);

            yield return new TestCaseData(new FrameworkCombo(netFramework, extNetFramework)).SetName("ValidCombo(.NET Framework, .NET Framework)");
            //yield return new TestCaseData(new FrameworkCombo(netFramework, extNetStandard)).SetName("ValidCombo(.NET Framework, .NET Standard)");
#endif
        }

        public static IEnumerable<TestCaseData> InvalidTargetFrameworkCombos()
        {
#if NETCOREAPP
            Assembly netstandard =
                Assembly.LoadFile(Path.Combine(GetSiblingDirectory("netstandard2.0"), "nunit.engine.dll"));
            Assembly netcore = Assembly.GetExecutingAssembly();

            var extNetStandard = new ExtensionAssembly(netstandard.Location, false);
            var extNetCore = new ExtensionAssembly(netcore.Location, false);
            var extNetFramework = new ExtensionAssembly(Path.Combine(GetSiblingDirectory("net462"), "nunit.engine.dll"), false);

            yield return new TestCaseData(new FrameworkCombo(netcore, extNetFramework)).SetName("InvalidCombo(.NET Core, .NET Framework)");
#else
            Assembly netFramework = typeof(ExtensionManager).Assembly;

            var extNetStandard = new ExtensionAssembly(Path.Combine(GetSiblingDirectory("netstandard2.0"), "nunit.engine.dll"), false);
            var extNetCore = new ExtensionAssembly(Path.Combine(GetSiblingDirectory("netcoreapp3.1"), "nunit.engine.tests.dll"), false);

            yield return new TestCaseData(new FrameworkCombo(netFramework, extNetCore)).SetName("InvalidCombo(.NET Framework, .NET Core)");
#endif

        }

        public static IEnumerable<TestCaseData> InvalidRunnerCombos()
        {
#if NETCOREAPP
            Assembly netstandard = Assembly.LoadFile(Path.Combine(GetSiblingDirectory("netstandard2.0"), "nunit.engine.dll"));
            Assembly netcore = Assembly.GetExecutingAssembly();

            var extNetStandard = new ExtensionAssembly(netstandard.Location, false);
            var extNetCore = new ExtensionAssembly(netcore.Location, false);
            var extNetFramework = new ExtensionAssembly(Path.Combine(GetSiblingDirectory("net462"), "nunit.engine.dll"), false);

            yield return new TestCaseData(new FrameworkCombo(netstandard, extNetStandard)).SetName("InvalidCombo(.NET Standard, .NET Standard)");
            yield return new TestCaseData(new FrameworkCombo(netstandard, extNetCore)).SetName("InvalidCombo(.NET Standard, .NET Core)");
            yield return new TestCaseData(new FrameworkCombo(netstandard, extNetFramework)).SetName("InvalidCombo(.NET Standard, .NET Framework)");
#else
            return new List<TestCaseData>();
#endif
        }

        /// <summary>
        /// Returns a directory in the parent directory that the current test assembly is in. This
        /// is used to load assemblies that target different frameworks than the current tests. So
        /// if these tests are in bin\release\net462 and dir is netstandard2.0, this will return
        /// bin\release\netstandard2.0.
        /// </summary>
        /// <param name="dir">The sibling directory</param>
        private static string GetSiblingDirectory(string dir)
        {
            var file = new FileInfo(typeof(ExtensionManagerTests).Assembly.Location);
            return Path.Combine(file.Directory!.Parent!.FullName, dir);
        }

        /// <summary>
        /// Returns an ExtensionAssembly referring to a particular build of the fake test extensions
        /// assembly based on the argument provided.
        /// </summary>
        /// <param name="tfm">A test framework moniker. Must be one for which the fake extensions are built.</param>
        private static ExtensionAssembly FakeExtensions()
        {
            return new ExtensionAssembly(
                Path.Combine(FAKE_EXTENSIONS_PARENT_DIRECTORY, FAKE_EXTENSIONS_FILENAME), false);
        }
    }
}
