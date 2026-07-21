using System.Collections;
using Praxis.Ui;
using Praxis.Unity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Praxis.Tests
{
    /// <summary>PlayMode coverage for the in-game console overlay.</summary>
    public sealed class ConsoleTests
    {
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            PraxisService.Start(new PraxisServiceConfig { Port = 29978, EnableDiscovery = false });
            PraxisConsole.Install();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            PraxisConsole.Uninstall();
            PraxisService.Stop();
            yield return null;
        }

        [UnityTest]
        public IEnumerator ToggleShowsAndHides()
        {
            Assert.IsFalse(PraxisConsole.IsVisible);
            PraxisConsole.Toggle();
            Assert.IsTrue(PraxisConsole.IsVisible);
            PraxisConsole.Toggle();
            Assert.IsFalse(PraxisConsole.IsVisible);
            yield break;
        }

        [UnityTest]
        public IEnumerator EvaluatesAndPrintsResult()
        {
            PraxisConsole.Show();
            var view = Object.FindObjectOfType<ConsoleView>();
            Assert.IsNotNull(view);

            view.Input.text = "1 + 2 * 3";
            view.OnRun();
            yield return null;

            StringAssert.Contains("7", view.Output.text);
            StringAssert.Contains("1 + 2 * 3", view.Output.text);
        }

        [UnityTest]
        public IEnumerator MetaCommands_HelpAndClear()
        {
            PraxisConsole.Show();
            var view = Object.FindObjectOfType<ConsoleView>();

            view.Input.text = ":help";
            view.OnRun();
            yield return null;
            StringAssert.Contains(":clear", view.Output.text);

            view.Input.text = ":clear";
            view.OnRun();
            yield return null;
            StringAssert.DoesNotContain(":log", view.Output.text);
        }

        [UnityTest]
        public IEnumerator ErrorsAreRenderedWithPosition()
        {
            PraxisConsole.Show();
            var view = Object.FindObjectOfType<ConsoleView>();

            view.Input.text = "1 +";
            view.OnRun();
            yield return null;
            StringAssert.Contains("FE02", view.Output.text); // positioned syntax error code
        }
    }
}
