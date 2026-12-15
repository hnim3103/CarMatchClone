using System.Collections.Generic;
using System.Linq;
using CarMatch.Core;
using NUnit.Framework;

namespace CarMatch.Tests {
    public class CoreAssemblyTests {
        // Hard rule 2: the solver and the CLI tool run Core outside Unity.
        [Test]
        public void Core_DoesNotReferenceUnityEngine() {
            IEnumerable<string> refs = typeof(GameConstants).Assembly.GetReferencedAssemblies().Select(a => a.Name);
            Assert.That(refs, Has.None.StartsWith("UnityEngine"));
        }
    }
}
