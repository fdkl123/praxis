using System.Collections;
using System.Threading.Tasks;
using Ecs.Feval.Transport.Tcp;
using Ecs.Feval.Unity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Ecs.Feval.Tests
{
    /// <summary>PlayMode end-to-end: real service + real TCP client on localhost.</summary>
    public sealed class ServiceLoopbackTests
    {
        private const int TestPort = 29977;
        private FevalServiceBehaviour _service;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _service = FevalService.Start(new FevalServiceConfig
            {
                Port = TestPort,
                EnableDiscovery = false,
                MaxEvalsPerFrame = 4,
            });
            Assert.IsNotNull(_service);
            yield return null; // let the server start accepting
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            FevalService.Stop();
            yield return null;
        }

        [UnityTest]
        public IEnumerator EvaluatesUnityStateOverTcp()
        {
            var task = RunClientAsync();
            while (!task.IsCompleted)
                yield return null; // keep pumping Update so the scheduler drains

            if (task.IsFaulted)
                Assert.Fail(task.Exception?.GetBaseException().Message);

            var (frameResult, mathResult, errorResult) = task.Result;

            Assert.IsTrue(frameResult.Ok, frameResult.Error?.Message);
            Assert.IsTrue(int.Parse(frameResult.Result) >= 0);
            Assert.AreEqual("System.Int32", frameResult.ResultType);

            Assert.IsTrue(mathResult.Ok);
            Assert.AreEqual("7", mathResult.Result);

            Assert.IsFalse(errorResult.Ok);
            Assert.AreEqual("SyntaxError", errorResult.Error.Kind);
            Assert.IsNotNull(errorResult.Error.Position);
        }

        private static async Task<(Transport.Protocol.ResultMessage, Transport.Protocol.ResultMessage, Transport.Protocol.ResultMessage)>
            RunClientAsync()
        {
            using var client = new FevalClient();
            await client.ConnectAsync("127.0.0.1", TestPort);

            var frame = await client.EvaluateAsync("UnityEngine.Time.frameCount");
            var math = await client.EvaluateAsync("1 + 2 * 3");
            var error = await client.EvaluateAsync("1 ~~~ 2");
            return (frame, math, error);
        }

        [UnityTest]
        public IEnumerator DirectEvaluateOnMainThread()
        {
            var result = FevalService.Evaluate("Application.unityVersion");
            Assert.IsTrue(result.HasValue);
            Assert.AreEqual(Application.unityVersion, result.Value);
            yield break;
        }
    }
}
