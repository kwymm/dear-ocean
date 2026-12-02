using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DearOcean.Tests
{
    // Boots the real game on a throwaway save and drives the main loop through the UI.
    public class SmokeTests
    {
        string dir;
        GameBootstrap boot;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "dearocean_play_" + System.Guid.NewGuid().ToString("N"));
            GameBootstrap.SavePathOverride = Path.Combine(dir, "save.json");
            boot = new GameObject("Game").AddComponent<GameBootstrap>();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (var t in Object.FindObjectsOfType<Transform>().Where(t => t.parent == null)) Object.Destroy(t.gameObject);
            GameBootstrap.SavePathOverride = null;
            yield return null;
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        static Button Find(string label) => Object.FindObjectsOfType<Button>(true).First(b => b.name == "Button:" + label);

        [UnityTest]
        public IEnumerator DiaryRewardBagAndTankLoop()
        {
            var game = boot.Game;
            var ui = boot.Ui;
            yield return null;

            // T01: diary and bag sit top-left, diary first
            var diaryButton = Find("일기장");
            var bagButton = Find("가방");
            Assert.Less(diaryButton.transform.position.x, bagButton.transform.position.x);
            Assert.Less(bagButton.transform.position.x, Screen.width / 2f);
            Assert.Greater(diaryButton.transform.position.y, Screen.height / 2f);

            diaryButton.onClick.Invoke();
            Assert.IsTrue(ui.diary.IsOpen);
            Object.FindObjectsOfType<InputField>().First(f => f.lineType != InputField.LineType.SingleLine).text = "테스트 일기";
            var save = Find("나의 바다에 담기");
            save.onClick.Invoke();
            save.onClick.Invoke(); // a double tap must not pay twice (T07)

            Assert.AreEqual(1, game.Data.diaries.Count);
            var batch = game.Data.batches.Single();
            Assert.That(batch.quantity, Is.InRange(2, 12));
            Assert.IsTrue(ui.reveal.IsOpen);

            Find("건너뛰기").onClick.Invoke(); // T14: skipping still shows everything
            yield return null;
            yield return null;
            Assert.IsTrue(batch.revealSeen);
            Find("돌아가기").onClick.Invoke();
            Assert.AreEqual(batch.quantity, game.QueryItems(BagView.BAG, "ALL", BagSort.NEWEST).Count);

            var world = boot.World;
            world.Observe(world.ViewOf("tank_c"));
            world.BeginEdit();
            var item = game.FindItem(batch.itemIds[0]);
            Assert.IsNull(world.Editor.Add(item));
            Assert.IsNull(world.Editor.Save());
            world.EndEdit();
            Assert.AreEqual(ItemLocation.PLACED, item.location);
            Assert.IsTrue(world.ViewOf("tank_c").visuals.ContainsKey(item.id));
            yield return null;
        }
    }
}
