using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static DearOcean.UIKit;

namespace DearOcean
{
    // PRD §6: the reward is already in the bag before this plays; this only shows it.
    // Light gathers, bursts in the tier colour, then items pop in one at a time ("푱! 푱! 푱!").
    public sealed class RevealScreen
    {
        readonly UiRoot ui;
        readonly GameObject root, buttons;
        readonly Image aura;
        readonly Text heading, count, tierLabel;
        readonly RectTransform grid;
        readonly UiBurst burst;
        readonly Button skip;
        RewardBatch batch;
        Coroutine running;
        bool skipping;

        public bool IsOpen => root.activeSelf;

        // Burst colours are tied to the quantity tier only, never to item rarity or diary content (PRD §5.1, §6.3).
        public static Color[] TierColors(string tier) => tier switch
        {
            "BLUE" => new[] { Palette.Hex("#9EDBFF"), Palette.Hex("#B9E8F5") },
            "GOLD" => new[] { Palette.Hex("#F5D58E"), Palette.Hex("#FFF0C4") },
            "RAINBOW" => new[] { Palette.Hex("#F7C9E4"), Palette.Hex("#C7B8F6"), Palette.Hex("#A9E3FF"), Palette.Hex("#BDEBD2"), Palette.Hex("#FFF0B8") },
            _ => new[] { Palette.Hex("#FFFFFF"), Palette.Hex("#E6EDF2") },
        };

        public RevealScreen(UiRoot ui)
        {
            this.ui = ui;
            var dim = Img(ui.transform, new Color(0.12f, 0.19f, 0.28f, 0.92f), null, "Reveal");
            dim.sprite = null;
            dim.type = Image.Type.Simple;
            dim.RT().Fill();
            root = dim.gameObject;
            var content = Rect(root.transform, "Content").Fill();
            content.gameObject.AddComponent<SafeArea>();

            aura = Img(content, Color.clear, Glow, "Aura");
            aura.raycastTarget = false;
            aura.RT().At(new Vector2(0.5f, 0.5f), new Vector2(0, 120), new Vector2(1300, 1300));
            heading = Label(content, "", 44, Color.white);
            heading.RT().At(new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(1000, 80));
            count = Label(content, "", 76, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            count.RT().At(new Vector2(0.5f, 1), new Vector2(0, -120), new Vector2(1000, 110));
            tierLabel = Label(content, "", 36, new Color(1, 1, 1, 0.8f));
            tierLabel.RT().At(new Vector2(0.5f, 1), new Vector2(0, -230), new Vector2(1000, 60));

            grid = Rect(content, "Grid").At(new Vector2(0.5f, 0.5f), new Vector2(0, -30), new Vector2(1436, 556)); // 12 items at most
            var g = grid.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(210, 264); // a square picture tile and its name (UIKit.Tile)
            g.spacing = new Vector2(16, 16);
            g.childAlignment = TextAnchor.UpperCenter;
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = 6;

            var layer = Rect(content, "Burst").Fill();
            burst = layer.gameObject.AddComponent<UiBurst>();

            skip = Button(content, "건너뛰기", () => skipping = true, new Color(1, 1, 1, 0.85f), 36);
            skip.RT().At(new Vector2(1, 0), new Vector2(-40, 60), new Vector2(260, 110));
            var row = Row(content, 24);
            row.At(new Vector2(0.5f, 0), new Vector2(0, 70), new Vector2(940, 150));
            Button(row, "가방 열기", () => { Close(); ui.bag.Open(); }, Mint, 44);
            Button(row, "돌아가기", Close, Ivory, 44);
            buttons = row.gameObject;
            root.SetActive(false);
        }

        public void Play(RewardBatch b, bool instant)
        {
            batch = b;
            root.transform.SetAsLastSibling();
            root.SetActive(true);
            if (running != null) ui.StopCoroutine(running);
            running = ui.StartCoroutine(Run(instant));
        }

        void Close()
        {
            if (running != null) ui.StopCoroutine(running);
            running = null;
            burst.Clear();
            root.SetActive(false);
        }

        IEnumerator Run(bool instant)
        {
            var game = ui.game;
            var timing = game.Config.reveal;
            bool reduce = game.Data.settings.reduceEffects, rainbow = batch.quantityTier == "RAINBOW";
            var colors = TierColors(batch.quantityTier);
            var items = batch.itemIds.Select(game.FindItem).Where(i => i != null).ToList();
            var center = new Vector2(0, 120);
            skipping = instant;
            burst.Clear();
            Clear(grid);
            heading.text = "오늘의 이야기에서 태어났어요";
            count.text = "";
            tierLabel.text = "";
            buttons.SetActive(false);
            skip.gameObject.SetActive(!instant);
            aura.color = Palette.A(colors[0], 0);

            // 1. the written words drift up as small lights
            if (!skipping)
            {
                for (int i = 0; i < (reduce ? 8 : 28); i++)
                    burst.Emit(new Vector2(Random.Range(-380f, 380f), Random.Range(-700f, -350f)), center + Random.insideUnitCircle * 60f,
                        timing.gather + timing.ripple * 0.6f, Palette.A(colors[i % colors.Length], 0.9f), Random.Range(14f, 26f), 0, Random.Range(0, timing.gather * 0.5f));
                yield return Wait(timing.gather);
            }
            // 2. they gather in the middle and a ripple spreads
            if (!skipping)
            {
                if (!reduce) burst.Ring(center, 420, 24, timing.ripple, colors, 16);
                for (float t = 0; t < timing.ripple && !skipping; t += Time.deltaTime)
                {
                    aura.color = Palette.A(colors[0], 0.6f * t / timing.ripple);
                    yield return null;
                }
            }
            // 3. the first burst, in the tier colour
            if (!skipping)
            {
                burst.Ring(center, reduce ? 300 : 620, reduce ? 12 : rainbow ? 70 : 44, timing.burst * 1.6f, colors, reduce ? 22 : 30, rainbow && !reduce ? 160 : 0);
                if (!reduce)
                {
                    burst.Ring(center, 360, 18, timing.burst * 2.2f, colors, 62, rainbow ? 45 : 0);
                    burst.Ring(center, 530, 12, timing.burst * 2.8f, colors, 42, rainbow ? -35 : 0);
                }
                Sfx.Pop(0.8f);
                yield return Wait(timing.burst);
            }
            aura.color = Palette.A(colors[0], 0.6f);
            tierLabel.text = DiaryScreen.TierName(batch.quantityTier);

            // 4-5. one item at a time, each with its own little pop
            for (int i = 0; i < items.Count; i++)
            {
                var cell = ui.bag.Cell(grid, items[i], null);
                var name = cell.transform.Find("Text")?.GetComponent<Text>(); // the name sits on the dimmed scene here
                if (name) name.color = Color.white;
                count.text = $"{i + 1}개";
                if (skipping) continue;
                cell.transform.localScale = Vector3.zero;
                LayoutRebuilder.ForceRebuildLayoutImmediate(grid);
                Vector2 at = burst.transform.InverseTransformPoint(cell.transform.position);
                if (!reduce) burst.Ring(at, 150, 10, 0.45f, colors, 16, rainbow ? 120 : 0);
                Sfx.Pop(1f + i * 0.05f + Random.Range(-0.03f, 0.03f));
                yield return Pop(cell.transform, timing.perItem, reduce);
            }
            foreach (Transform c in grid) c.localScale = Vector3.one;

            // 6. final result
            count.text = $"{items.Count}개 획득!";
            skip.gameObject.SetActive(false);
            buttons.SetActive(true);
            if (!skipping && !reduce && (rainbow || batch.quantityTier == "GOLD")) burst.Ring(center, 700, 30, 0.9f, colors, 24, rainbow ? 200 : 0);
            try { game.MarkRevealSeen(batch.id); }
            catch (SaveFailedException) { } // shown again next launch; the items are already safe in the bag

            // 7. the bag icon sparkles
            ui.PulseBag(timing.badge + 0.6f);
            running = null;
        }

        IEnumerator Wait(float seconds)
        {
            for (float t = 0; t < seconds && !skipping; t += Time.deltaTime) yield return null;
        }

        IEnumerator Pop(Transform t, float duration, bool reduce)
        {
            for (float e = 0; e < duration && !skipping; e += Time.deltaTime)
            {
                float x = Mathf.Clamp01(e / duration);
                t.localScale = Vector3.one * (reduce ? x : EaseOutBack(x));
                yield return null;
            }
            t.localScale = Vector3.one;
        }

        // Overshoots to about 1.1 before settling (PRD §6.3).
        static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f, c3 = c1 + 1;
            return 1 + c3 * Mathf.Pow(x - 1, 3) + c1 * Mathf.Pow(x - 1, 2);
        }
    }
}
