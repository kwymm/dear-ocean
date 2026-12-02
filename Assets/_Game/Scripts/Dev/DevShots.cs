using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace DearOcean
{
    // Dev only: run a player build with "-shots <dir>" to play the main loop on a throwaway save and save screenshots.
    public sealed class DevShots : MonoBehaviour
    {
        string dir;
        GameBootstrap boot;

        public static bool Requested(out string dir)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-shots");
            dir = i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
            return dir != null;
        }

        public void Run(GameBootstrap boot, string dir)
        {
            this.boot = boot;
            this.dir = dir;
            StartCoroutine(Flow());
        }

        static void Click(string label) => FindObjectsOfType<Button>(true).First(b => b.name == "Button:" + label).onClick.Invoke();

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
            yield return null;
        }

        IEnumerator Flow()
        {
            var game = boot.Game;
            var world = boot.World;
            var ui = boot.Ui;
            yield return new WaitForSeconds(1.5f);
            yield return Shot("01_hall");

            Click("일기장");
            var fields = FindObjectsOfType<InputField>();
            fields.First(f => f.lineType == InputField.LineType.SingleLine).text = "비 오는 하루";
            fields.First(f => f.lineType != InputField.LineType.SingleLine).text = "오늘은 비가 내렸다.\n창밖을 오래 바라봤다.";
            Click("평온");
            yield return new WaitForSeconds(0.3f);
            yield return Shot("02_diary");

            Click("나의 바다에 담기");
            yield return new WaitForSeconds(1.45f);
            yield return Shot("03_burst");
            yield return new WaitForSeconds(5f);
            yield return Shot("04_result");
            Click("돌아가기");

            // a few more entries so the bag and tanks have something in them
            for (int i = 0; i < 6; i++) game.WriteDiary(Guid.NewGuid().ToString("N"), "", "기록 " + i, new[] { "happy" }, "2026-12-02");
            foreach (var b in game.Data.batches) game.MarkRevealSeen(b.id);
            Click("가방");
            yield return new WaitForSeconds(0.5f);
            yield return Shot("05_bag");
            ui.bag.Close();

            var cc = world.Player.GetComponent<CharacterController>();
            cc.enabled = false;
            world.Player.transform.position = new Vector3(-3.4f, 0, -0.6f);
            cc.enabled = true;
            yield return new WaitForSeconds(1.2f);
            yield return Shot("06_near_tank");

            world.Observe(world.ViewOf("tank_c"));
            world.BeginEdit();
            foreach (var item in game.Data.items.Take(14)) world.Editor.Add(item);
            yield return new WaitForSeconds(1.2f);
            yield return Shot("07_edit");
            world.Editor.NextTheme();
            yield return new WaitForSeconds(0.6f);
            yield return Shot("08_edit_winter");
            world.Editor.NextTheme();
            var error = world.Editor.Save();
            if (error != null) Debug.LogError("[DevShots] save failed: " + error);
            world.EndEdit();
            yield return new WaitForSeconds(2.5f);
            yield return Shot("09_observe");

            world.Observe(world.ViewOf("tank_a"));
            world.BeginEdit();
            foreach (var item in game.QueryItems(BagView.BAG, "ALL", BagSort.NEWEST).Take(8)) world.Editor.Add(item);
            world.Editor.NextTheme();
            world.Editor.Save();
            world.EndEdit();
            yield return new WaitForSeconds(2.5f);
            yield return Shot("10_winter_tank");
            world.ExitToWalk();

            Click("도감");
            yield return new WaitForSeconds(0.5f);
            yield return Shot("11_dex");
            Application.Quit();
        }
    }
}
