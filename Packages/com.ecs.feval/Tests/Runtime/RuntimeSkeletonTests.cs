using NUnit.Framework;

namespace Ecs.Feval.Tests
{
    public sealed class RuntimeSkeletonTests
    {
        [Test]
        public void ProtocolConstants_AreConsistent()
        {
            Assert.AreEqual(FevalRuntimeInfo.ProtocolVersion, Transport.Protocol.ProtocolConstants.Version);
        }
    }
}
