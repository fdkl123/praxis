using NUnit.Framework;

namespace Praxis.Tests
{
    public sealed class RuntimeSkeletonTests
    {
        [Test]
        public void ProtocolConstants_AreConsistent()
        {
            Assert.AreEqual(PraxisRuntimeInfo.ProtocolVersion, Transport.Protocol.ProtocolConstants.Version);
        }
    }
}
