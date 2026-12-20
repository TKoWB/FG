using System.Collections;
using FG.Presentation;
using FG.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace FG.App.Tests
{
    public class TrainingStageTests
    {
        [UnityTest]
        public IEnumerator KeyboardJump_MovesVisibleFighter_ThenPushesDummy()
        {
            yield return SceneManager.LoadSceneAsync("TrainingStage");
            var runner = Object.FindAnyObjectByType<SimulationRunner>();
            var view = Object.FindAnyObjectByType<TrainingStageView>();
            var fighter = view.transform.Find("P1");
            var dummy = view.transform.Find("P2");
            var settings = InputSystem.settings;
            var previousRouting = settings.editorInputBehaviorInPlayMode;
            var previousFocus = settings.backgroundBehavior;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                // Batch-mode windows may start unfocused. Exercise the normal focus-resume path.
                runner.SendMessage("OnApplicationFocus", true);
                yield return new WaitForSecondsRealtime(.15f);
                Assert.Greater(runner.CurrentTick, 0L, "Scene must be ticking before input injection");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.D));
                InputSystem.Update();
                Assert.IsTrue(keyboard.wKey.isPressed, "Synthetic keyboard did not receive W");
                float deadline = Time.realtimeSinceStartup + 6;
                bool wasAirborne = false;
                while (dummy.position.x <= 2.05f && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                    wasAirborne |= fighter.position.y > .1f;
                }
                Assert.IsTrue(wasAirborne, $"W+D should move the foot anchor (tick={runner.CurrentTick}, held={runner.CurrentP1Input.Held}, x={fighter.position.x})");
                Assert.Greater(fighter.position.x, -2f);
                Assert.Greater(dummy.position.x, 2.05f, "Ground contact should displace the visible neutral P2");
                Assert.AreEqual(0f, fighter.position.y);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                settings.editorInputBehaviorInPlayMode = previousRouting;
                settings.backgroundBehavior = previousFocus;
            }
        }

        [UnityTest]
        public IEnumerator TrainingStage_BothBodyColorsReachTheCamera()
        {
            yield return SceneManager.LoadSceneAsync("TrainingStage");
            var camera = Camera.main;
            var view = Object.FindAnyObjectByType<TrainingStageView>();
            var target = new RenderTexture(640, 360, 24);
            var sample = new Texture2D(1, 1);
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            try
            {
                camera.targetTexture = target;
                yield return null;
                yield return null;
                RenderTexture.active = target;
                Color p1 = ReadBody("P1");
                Color p2 = ReadBody("P2");
                Assert.Greater(p1.g, p1.r + .05f, "P1 teal body");
                Assert.Greater(p2.r, p2.b + .05f, "P2 orange body");

                Color ReadBody(string name)
                {
                    var center = camera.WorldToViewportPoint(view.transform.Find(name + "/Body").position);
                    sample.ReadPixels(new Rect((int)(center.x * target.width),
                        (int)(center.y * target.height), 1, 1), 0, 0);
                    sample.Apply();
                    return sample.GetPixel(0, 0);
                }
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                target.Release();
                Object.Destroy(target);
                Object.Destroy(sample);
            }
        }

        [UnityTest]
        public IEnumerator TrainingStage_RendersBothFightersAndTracksSnapshot()
        {
            yield return SceneManager.LoadSceneAsync("TrainingStage");
            yield return null;
            var runner = Object.FindAnyObjectByType<SimulationRunner>();
            var view = Object.FindAnyObjectByType<TrainingStageView>();
            var camera = Camera.main;
            Assert.NotNull(runner);
            Assert.NotNull(view);
            Assert.NotNull(camera);
            var p1 = view.transform.Find("P1");
            var p2 = view.transform.Find("P2");
            Assert.AreEqual(-2f, p1.position.x);
            Assert.AreEqual(2f, p2.position.x);

            var sim = new Simulation();
            var right = new InputFrame(InputButtons.Right, 0, 0);
            for (int t = 0; t < 600; t++) sim.Step(right, right);
            sim.Step(new InputFrame(InputButtons.Up, InputButtons.Up, 0), default);
            for (int t = 0; t < 18; t++) sim.Step(default, default);
            view.Draw(sim.State, default(CharacterDefinition), default(CharacterDefinition));
            Assert.AreEqual(sim.State.P1.PositionY.Raw / 1000f, p1.position.y);
            Assert.Greater(camera.transform.position.y, 1.35f);
            Assert.LessOrEqual(camera.transform.position.x + camera.orthographicSize * camera.aspect, 16.001f);
            foreach (var fighter in new[] { p1, p2 })
            {
                var feet = camera.WorldToViewportPoint(fighter.position);
                Assert.That(feet.x, Is.InRange(0f, 1f));
                Assert.That(feet.y, Is.InRange(0f, 1f));
                Assert.IsTrue(fighter.Find("Body").GetComponent<SpriteRenderer>().enabled);
            }
        }
    }
}
