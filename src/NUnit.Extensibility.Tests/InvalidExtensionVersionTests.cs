// Copyright (c) Charlie Poole, Rob Prouse and Contributors. MIT License - see LICENSE.txt

using System.Linq;
using NUnit.Engine;
using NUnit.Extensibility;
using NUnit.Framework;

// The extension point for the fakes in this file
[assembly: ExtensionPoint("/NUnit/Engine/TestEventListeners", typeof(ITestEventListener))]

namespace NUnit.Extensibility
{
    /// <summary>
    /// Extensions whose version requirements aren't valid version numbers. The
    /// fakes are in this assembly because the other tests, which use the fake
    /// extension assemblies, shouldn't depend on how these are handled.
    /// </summary>
    public class InvalidExtensionVersionTests
    {
        private ExtensionManager _extensionManager;

        [SetUp]
        public void CreateExtensionManager()
        {
            _extensionManager = new ExtensionManager();
            _extensionManager.FindExtensionPoints(GetType().Assembly);
        }

        [TearDown]
        public void DisposeExtensionManager() => _extensionManager.Dispose();

        [TestCase(nameof(ExtensibilityVersionWithOnePart), "ExtensibilityVersion", "4")]
        [TestCase(nameof(ExtensibilityVersionWithLabel), "ExtensibilityVersion", "4.0-beta")]
        [TestCase(nameof(HostVersionWithOnePart), "HostVersion", "4")]
        [TestCase(nameof(HostVersionWithLabel), "HostVersion", "4.0-beta")]
        public void ExtensionIsReportedWithTheReason(string typeName, string property, string value)
        {
            FindExtensions();

            var node = GetExtensionNode(typeName);
            Assert.That(node.Status, Is.EqualTo(ExtensionStatus.Error));
            Assert.That(node.Enabled, Is.False);
            Assert.That(node.Path, Is.EqualTo("/NUnit/Engine/TestEventListeners"));
            Assert.That(node.Exception?.Message, Does.Contain(property).And.Contain($"'{value}'"));
        }

        [Test]
        public void ExtensionWithNoExtensionPointIsUnknownWithTheReason()
        {
            FindExtensions();

            var node = GetExtensionNode(nameof(InvalidVersionWithNoExtensionPoint));
            Assert.That(node.Status, Is.EqualTo(ExtensionStatus.Unknown));
            Assert.That(node.Enabled, Is.False);
            Assert.That(node.Exception?.Message, Does.Contain("ExtensibilityVersion").And.Contain("'4'"));
        }

        [Test]
        public void OtherExtensionsAreStillFound()
        {
            FindExtensions();

            var node = GetExtensionNode(nameof(ValidVersions));
            Assert.That(node.Status, Is.EqualTo(ExtensionStatus.Unloaded));
            Assert.That(node.Enabled, Is.True);
        }

        [Test]
        public void OnlyValidExtensionsAreCreated()
        {
            FindExtensions();

            Assert.That(_extensionManager.GetExtensions<ITestEventListener>().Select(ext => ext.GetType()),
                Is.EqualTo(new[] { typeof(ValidVersions) }));
        }

        [TestCaseSource(nameof(RejectedExtensions))]
        public void RejectedExtensionCannotBeEnabled(string typeName)
        {
            FindExtensions();
            var node = GetExtensionNode(typeName);

            _extensionManager.EnableExtension(node.TypeName, true);
            Assert.That(node.Enabled, Is.False);

            node.Enabled = true;
            Assert.That(node.Enabled, Is.False);
        }

        [TestCaseSource(nameof(RejectedExtensions))]
        public void RejectedExtensionHasNoExtensionObject(string typeName)
        {
            FindExtensions();
            var node = GetExtensionNode(typeName);
            var status = node.Status;
            var reason = node.Exception;

            Assert.That(node.ExtensionObject, Is.Null);

            // What we report about it hasn't changed
            Assert.That(node.Status, Is.EqualTo(status));
            Assert.That(node.Exception, Is.SameAs(reason));
        }

        [TestCaseSource(nameof(RejectedExtensions))]
        public void RejectedExtensionCannotBeCreated(string typeName)
        {
            FindExtensions();
            var node = GetExtensionNode(typeName);

            Assert.That(() => node.CreateExtensionObject(),
                Throws.TypeOf<ExtensibilityException>().With.Message.Contains(node.TypeName).And.Message.Contains(node.Exception!.Message));
        }

        [Test]
        public void RejectedExtensionIsStillListed()
        {
            FindExtensions();

            Assert.That(_extensionManager.GetExtensionNodes("/NUnit/Engine/TestEventListeners").Select(node => node.TypeName),
                Does.Contain($"NUnit.Extensibility.{nameof(ExtensibilityVersionWithOnePart)}"));
        }

        [Test]
        public void ExtensionThatFailedToConstructMayBeEnabledAgain()
        {
            FindExtensions();
            var node = GetExtensionNode(nameof(FailsToConstruct));
            Assert.That(node.ExtensionObject, Is.Null);
            Assert.That(node.Status, Is.EqualTo(ExtensionStatus.Error));
            Assert.That(node.Enabled, Is.False);

            _extensionManager.EnableExtension(node.TypeName, true);
            Assert.That(node.Enabled, Is.True);
        }

        private static readonly string[] RejectedExtensions =
        [
            nameof(ExtensibilityVersionWithOnePart),
            nameof(InvalidVersionWithNoExtensionPoint)
        ];

        private void FindExtensions() =>
            _extensionManager.FindExtensionsInAssembly(new ExtensionAssembly(GetType().Assembly.Location, false));

        private ExtensionNode GetExtensionNode(string typeName) =>
            _extensionManager.Extensions.Single(node => node.TypeName == $"NUnit.Extensibility.{typeName}");
    }

    [Extension(ExtensibilityVersion = "4")]
    public class ExtensibilityVersionWithOnePart : ValidVersions
    {
    }

    [Extension(ExtensibilityVersion = "4.0-beta")]
    public class ExtensibilityVersionWithLabel : ValidVersions
    {
    }

    [Extension(HostVersion = "4")]
    public class HostVersionWithOnePart : ValidVersions
    {
    }

    [Extension(HostVersion = "4.0-beta")]
    public class HostVersionWithLabel : ValidVersions
    {
    }

    [Extension(ExtensibilityVersion = "4")]
    public class InvalidVersionWithNoExtensionPoint
    {
    }

    [Extension(Enabled = false)]
    public class FailsToConstruct : ValidVersions
    {
        public FailsToConstruct() => throw new System.InvalidOperationException("Can't be constructed");
    }

    // Last, so that it's found only if the invalid ones don't stop the search
    [Extension(ExtensibilityVersion = "4.0", HostVersion = "0.0")]
    public class ValidVersions : ITestEventListener
    {
        public void OnTestEvent(string report)
        {
        }
    }
}
