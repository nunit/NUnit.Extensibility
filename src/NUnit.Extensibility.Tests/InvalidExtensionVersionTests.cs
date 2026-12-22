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

    // Last, so that it's found only if the invalid ones don't stop the search
    [Extension(ExtensibilityVersion = "4.0", HostVersion = "0.0")]
    public class ValidVersions : ITestEventListener
    {
        public void OnTestEvent(string report)
        {
        }
    }
}
