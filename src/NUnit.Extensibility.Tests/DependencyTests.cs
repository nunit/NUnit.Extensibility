// Copyright (c) Charlie Poole, Rob Prouse and Contributors. MIT License - see LICENSE.txt

using System.Linq;
using NUnit.Engine;
using NUnit.Framework;

namespace NUnit.Extensibility
{
    /// <summary>
    /// NUnit.Extensibility depends on NUnit.Engine.Api. If the engine API referenced
    /// NUnit.Extensibility.Api, which is released with NUnit.Extensibility, the
    /// packages would form a cycle (nunit/nunit-console#1980).
    /// </summary>
    public class DependencyTests
    {
        [Test]
        public void EngineApiDoesNotReferenceExtensibilityApi()
        {
            var references = typeof(NUnitEngineException).Assembly.GetReferencedAssemblies().Select(a => a.Name);

            Assert.That(references, Has.No.Member("NUnit.Extensibility.Api"));
        }
    }
}
