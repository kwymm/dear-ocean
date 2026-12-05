using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static DearOcean.UIKit;

namespace DearOcean
{
    // PRD §12: discovered / total, silhouettes for the unknown, details for what you have met.
    public sealed class CollectionScreen
    {
        readonly UiRoot ui;
        Game Game => ui.game;
        readonly GameObject root, detail;
        readonly Text progress, detailText;
        readonly RectTransform detailPic;
        readonly RectTransform grid;
        readonly InputField search;
        readonly List<Button> groupButtons = new List<Button>();
        string group = "ALL";

        public bool IsOpen => root.activeSelf || detail.activeSelf;

        public CollectionScreen(UiRoot ui)
        {
            this.ui = ui;
            var body = Sheet(ui.safe, "수집 도감", () => root.SetActive(false), out root, out _, out _);
            var col = Column(body, 16);
            col.Fill();
            progress = Label(col, "", 36, Ink, TextAnchor.MiddleLeft, FontStyle.Bold).Pref(56);
            var groups = Row(col, 12).Pref(96);
            foreach (var (id, label) in Categories.Groups)
            {
                var gid = id;
                groupButtons.Add(Button(groups, label, () => { group = gid; Refresh(); }, Ivory, 34));
            }
            search = Input(col, "이름으로 찾기", false, 20, 36);
            search.Pref(100);
            search.onValueChanged.AddListener(_ => Refresh());
            grid = Scroll(col, true, new Vector2(210, 264), 14);
            grid.parent.parent.Pref(-1, -1, 1);
            root.SetActive(false);

            var dbody = Sheet(ui.safe, "도감", () => detail.SetActive(false), out detail, out _, out var dcard);
            dcard.At(new Vector2(0.5f, 0.5f), new Vector2(0, -30), new Vector2(1300, 780));
            Tile(dbody, null, null, false, out detailPic).RT().At(new Vector2(0, 1), Vector2.zero, new Vector2(300, 300));
            detailText = Label(dbody, "", 38, Ink, TextAnchor.UpperLeft);
            detailText.RT().Place(Vector2.zero, Vector2.one, new Vector2(330, 0), Vector2.zero);
            detail.SetActive(false);
        }

        public void Open()
        {
            root.transform.SetAsLastSibling();
            root.SetActive(true);
            Refresh();
        }

        void Refresh()
        {
            var templates = Game.Catalog.templates.Where(t => t.enabled).ToList();
            int found = templates.Count(t => Game.Discovery(t.id) != null);
            progress.text = $"발견 {found} / {templates.Count}  ({(templates.Count == 0 ? 0 : found * 100 / templates.Count)}%)";
            for (int i = 0; i < groupButtons.Count; i++) groupButtons[i].SetColor(Categories.Groups[i].id == group ? Sky : Ivory);
            var query = search.text.Trim();
            Clear(grid);
            for (int i = 0; i < templates.Count; i++)
            {
                var t = templates[i];
                var entry = Game.Discovery(t.id);
                if (!Categories.InGroup(t.category, group)) continue;
                if (query.Length > 0 && (entry == null || !t.baseName.Contains(query))) continue; // unknown names stay hidden
                int number = i + 1;
                // a tile with the creature's picture; one not yet found shows its dark shape and its number
                Tile(grid, entry == null ? $"No.{number:000}" : t.baseName, () => ShowDetail(t, number), false, out var plate);
                var pic = Icon(plate, Palette.Hex(t.palette[0]), Palette.Hex(t.palette[t.palette.Count - 1]), 150, entry == null, t.prefabKey, t.id);
                pic.RT().Place(new Vector2(0.12f, 0.12f), new Vector2(0.88f, 0.88f));
                if (entry != null && !entry.seen)
                {
                    var dot = Img(plate, Coral, Circle, "New");
                    dot.raycastTarget = false;
                    dot.RT().At(Vector2.one, new Vector2(-8, -8), new Vector2(30, 30));
                }
            }
        }

        void ShowDetail(ItemTemplate t, int number)
        {
            var entry = Game.Discovery(t.id);
            var old = detailPic.Find("Icon");
            if (old) Shapes.Kill(old.gameObject);
            Icon(detailPic, Palette.Hex(t.palette[0]), Palette.Hex(t.palette[t.palette.Count - 1]), 150, entry == null, t.prefabKey, t.id)
                .RT().Place(new Vector2(0.12f, 0.12f), new Vector2(0.88f, 0.88f));
            if (entry == null)
            {
                detailText.text = $"No.{number:000}  ·  {Categories.Label(t.category)}\n\n아직 만나지 못한 생물이에요.\n일기를 쓰다 보면 언젠가 만날 수 있을 거예요.";
            }
            else
            {
                var owned = Game.Data.items.Where(i => i.templateId == t.id).ToList();
                var shownIn = owned.Where(i => i.location == ItemLocation.PLACED).Select(i => Game.FindTank(i.tankId)?.name).Where(n => n != null).Distinct().ToList();
                detailText.text =
                    $"<size=50><b>{t.baseName}</b></size>\nNo.{number:000}  ·  {Categories.Label(t.category)}  ·  {t.habitat}\n\n" +
                    $"{t.description}\n\n" +
                    $"처음 만난 날  {LocalDate(entry.firstFoundAt)}\n" +
                    $"지금까지 만난 수  {entry.totalCount}번\n" +
                    $"지금 가진 수  {owned.Count}개\n" +
                    $"전시 중인 곳  {(shownIn.Count == 0 ? "없음" : string.Join(", ", shownIn))}";
                if (!entry.seen)
                {
                    try { Game.MarkDiscoverySeen(t.id); }
                    catch (SaveFailedException) { }
                    Refresh();
                }
            }
            detail.transform.SetAsLastSibling();
            detail.SetActive(true);
        }
    }

    public sealed class SettingsScreen
    {
        readonly UiRoot ui;
        readonly GameObject root;
        readonly Button sound, effects, look;

        public bool IsOpen => root.activeSelf;

        public SettingsScreen(UiRoot ui)
        {
            this.ui = ui;
            var body = Sheet(ui.safe, "설정", () => root.SetActive(false), out root, out _, out var card);
            card.At(new Vector2(0.5f, 0.5f), new Vector2(0, -30), new Vector2(1100, 720));
            var col = Column(body, 20);
            col.Fill();
            sound = Button(col, "", () => Toggle(s => s.soundOn = !s.soundOn), Ivory, 40);
            sound.Pref(130);
            effects = Button(col, "", () => Toggle(s => s.reduceEffects = !s.reduceEffects), Ivory, 40);
            effects.Pref(130);
            look = Button(col, "", () => { SetStyle(1 - Style); Refresh(); }, Ivory, 40); // the user's pick: both, 1번 first
            look.Pref(130);
            Label(col, "일기는 이 기기에만 저장되고, 아이템 추첨에는 쓰이지 않아요.", 32, InkSoft).Pref(120);
            root.SetActive(false);
        }

        public void Open()
        {
            Refresh();
            root.transform.SetAsLastSibling();
            root.SetActive(true);
        }

        void Toggle(System.Action<GameSettings> change)
        {
            change(ui.game.Data.settings);
            Sfx.Enabled = ui.game.Data.settings.soundOn;
            try { ui.game.SaveSettings(); }
            catch (SaveFailedException) { ui.Toast("저장하지 못했어요. 다시 시도해 주세요."); }
            Refresh();
        }

        void Refresh()
        {
            var s = ui.game.Data.settings;
            sound.SetLabel("소리  " + (s.soundOn ? "켜짐" : "꺼짐"));
            effects.SetLabel("효과 줄이기  " + (s.reduceEffects ? "켜짐" : "꺼짐"));
            look.SetLabel("버튼 모양  " + StyleNames[Style]);
        }
    }
}
