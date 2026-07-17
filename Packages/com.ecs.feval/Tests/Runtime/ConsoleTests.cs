using System.Collections;
using Ecs.Feval.Ui;
using Ecs.Feval.Unity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Ecs.Feval.Tests
{
    /// <summary>PlayMode coverage for the in-game console overlay.</summary>
    public sealed class ConsoleTests
    {
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            FevalService.Start(new FevalServiceConfig { Port = 29978, EnableDiscovery = false });
            FevalConsole.Install();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            FevalConsole.Uninstall();
            FevalService.Stop();
            yield return null;
        }

        [UnityTest]
        public IEnumerator ToggleShowsAndHides()
        {
            Assert.IsFalse(FevalConsole.IsVisible);
            FevalConsole.Toggle();
            Assert.IsTrue(FevalConsole.IsVisible);
            FevalConsole.Toggle();
            Assert.IsFalse(FevalConsole.IsVisible);
            yield break;
        }

        [UnityTest]
        public IEnumerator EvaluatesAndPrintsResult()
        {
            FevalConsole.Show();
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
            FevalConsole.Show();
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
            FevalConsole.Show();
            var view = Object.FindObjectOfType<ConsoleView>();

            view.Input.text = "1 +";
            view.OnRun();
            yield return null;
            StringAssert.Contains("FE02", view.Output.text); // positioned syntax error code
        }
    }
}
