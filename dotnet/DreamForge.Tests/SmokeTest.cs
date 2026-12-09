using NUnit.Framework;

namespace DreamForge.Tests
{
    public class SmokeTest
    {
        [Test]
        public void FormatsAssemblyLoads() => Assert.That(typeof(DreamForge.Formats.ResFile).Assembly.GetName().Name, Is.EqualTo("DreamForge.Formats"));
    }
}
