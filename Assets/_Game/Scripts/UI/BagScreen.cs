using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static DearOcean.UIKit;

namespace DearOcean
{
    // PRD §8: one bag for everything the player owns; also the picker while decorating a tank.
    public sealed class BagScreen
    {
        const int PageSize = 40; // shortcut: paging instead of a virtualised grid; virtualise if bags grow past a few thousand items

        readonly UiRoot ui;
        Game Game => ui.game;
        readonly GameObject root, detail;
        readonly RectTransform card, grid;
        readonly Text title, pageLabel, selectedLabel;
        readonly RectTransform selectedPic, detailPic;
        readonly Button viewButton, sortButton, placeButton;
        readonly List<Button> groupButtons = new List<Button>();
        string group = "ALL";
        BagView view = BagView.BAG;
        BagSort sort = BagSort.NEWEST;
        int page;
        bool picker;
        ItemInstance selected;

        // detail popup
        readonly Text detailInfo;
        readonly InputField renameField;
        readonly Button diaryButton;
        ItemInstance detailItem;

        public bool IsOpen => root.activeSelf || detail.activeSelf;

        public BagScreen(UiRoot ui)
        {
            this.ui = ui;
            // the drawer on the right the user picked (mockup popup_3_bag, 2026-12-05): the map or the tank stays in view.
            // Kinds on top, the items as pictures in a grid, the chosen one with its actions at the thumb's foot.
            var body = Sheet(ui.safe, "나의 가방", Close, out root, out title, out card, drawer: true);
            var col = Column(body, 14);
            col.Fill();
            var tabs = Row(col, 10).Pref(84);
            foreach (var (id, label) in Categories.Groups)
            {
                var gid = id;
                groupButtons.Add(Button(tabs, label, () => { group = gid; page = 0; Refresh(); }, Ivory, 30));
            }
            var opts = Row(col, 10).Pref(72);
            opts.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            viewButton = Button(opts, "", () => { view = (BagView)(((int)view + 1) % 3); page = 0; Refresh(); }, Ivory, 26).Pref(-1, 250);
            sortButton = Button(opts, "", () => { sort = (BagSort)(((int)sort + 1) % 3); page = 0; Refresh(); }, Ivory, 26).Pref(-1, 170);
            Label(opts, "", 10).Pref(-1, 0, -1, 1);
            Button(opts, "◀", () => { page--; Refresh(); }, Line, 28).Pref(-1, 84);
            pageLabel = Label(opts, "", 26, InkSoft).Pref(-1, 80);
            Button(opts, "▶", () => { page++; Refresh(); }, Line, 28).Pref(-1, 84);
            grid = Scroll(col, true, new Vector2(170, 170), 14);
            grid.parent.parent.Pref(-1, -1, 1);
            var bar = Row(col, 12).Pref(130);
            bar.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            Tile(bar, null, null, false, out selectedPic).Pref(-1, 130);
            selectedLabel = Label(bar, "", 30, Ink, TextAnchor.MiddleLeft).Pref(-1, 0, -1, 1);
            selectedLabel.resizeTextForBestFit = true;
            selectedLabel.verticalOverflow = VerticalWrapMode.Truncate;
            selectedLabel.resizeTextMinSize = 20;
            selectedLabel.resizeTextMaxSize = 30;
            Button(bar, "상세", () => { if (selected != null) ShowDetail(selected); }, Ivory, 30).Pref(-1, 150);
            placeButton = Button(bar, "수조에 배치", Place, SkyDeep, 30, Color.white).Pref(-1, 240);
            root.SetActive(false);

            // detail window: the item's picture on the left
            var dbody = Sheet(ui.safe, "아이템 정보", () => detail.SetActive(false), out detail, out _, out var dcard);
            dcard.At(new Vector2(0.5f, 0.5f), new Vector2(0, -30), new Vector2(1360, 860));
            Tile(dbody, null, null, false, out detailPic).RT().At(new Vector2(0, 1), Vector2.zero, new Vector2(300, 300));
            var dcol = Column(dbody, 18);
            dcol.Place(Vector2.zero, Vector2.one, new Vector2(330, 0), Vector2.zero);
            var renameRow = Row(dcol, 12).Pref(110);
            renameField = Input(renameRow, "이름", false, Game.MaxNameLength, 40);
            renameField.Pref(-1, 560);
            Button(renameRow, "이름 바꾸기", Rename, Ivory, 32).Pref(-1, 260);
            detailInfo = Label(dcol, "", 36, Ink, TextAnchor.UpperLeft).Pref(-1, -1, 1);
            var drow = Row(dcol, 12).Pref(120);
            diaryButton = Button(drow, "연결된 기록 보기", OpenDiary, Peach, 34);
            Button(drow, "닫기", () => detail.SetActive(false), Line, 34);
            detail.SetActive(false);
        }

        public void Open()
        {
            picker = false;
            view = BagView.BAG;
            Show();
            TrySave(Game.ClearBagBadge); // opening the bag clears the HUD badge; per-item NEW stays until viewed (PRD §8.2)
        }

        // Side sheet beside the tank being edited; the tank stays visible on the left.
        public void OpenPicker()
        {
            picker = true;
            view = BagView.BAG;
            Show();
        }

        void Show()
        {
            page = 0;
            selected = null;
            title.text = picker ? "수조에 넣을 아이템" : "나의 가방";
            root.transform.SetAsLastSibling();
            root.SetActive(true);
            Refresh();
        }

        public void Close() => root.SetActive(false);

        void Refresh()
        {
            var items = Game.QueryItems(view, group, sort);
            if (picker) items.RemoveAll(i => ui.world.Editor.Contains(i.id));
            int pages = Mathf.Max(1, Mathf.CeilToInt(items.Count / (float)PageSize));
            page = Mathf.Clamp(page, 0, pages - 1);
            for (int i = 0; i < groupButtons.Count; i++) groupButtons[i].SetColor(Categories.Groups[i].id == group ? Sky : Ivory);
            viewButton.SetLabel(view switch { BagView.BAG => "가방에 있는 것", BagView.PLACED => "전시 중인 것", _ => "전체 보유" } + " ▼");
            sortButton.SetLabel(sort switch { BagSort.NAME => "이름순", BagSort.CATEGORY => "종류순", _ => "최신순" } + " ▼");
            pageLabel.text = $"{page + 1} / {pages}";
            Clear(grid);
            if (items.Count == 0)
                Label(grid, view == BagView.BAG ? "비어 있어요.\n일기를 쓰면 아이템이 생겨요." : "없어요.", 30, InkSoft);
            for (int i = page * PageSize; i < Mathf.Min(items.Count, (page + 1) * PageSize); i++)
            {
                var item = items[i];
                Cell(grid, item, () => Select(item), false);
            }
            selectedLabel.text = selected == null ? "아이템을 골라 주세요" : selected.name;
            Picture(selectedPic, selected);
            placeButton.SetLabel(picker ? "이 수조에 넣기" : "수조에 배치");
        }

        void Select(ItemInstance item)
        {
            selected = item;
            if (item.isNew) TrySave(() => Game.MarkItemSeen(item.id));
            Refresh();
        }

        // an item's tile: its picture, named in the reveal and the diary (the bag shows the chosen one's name below);
        // a small dot for new, a small tag for one on show in a tank
        public Button Cell(Transform parent, ItemInstance item, Action onClick, bool named = true)
        {
            bool isSelected = selected != null && selected.id == item.id && root.activeSelf;
            var b = Tile(parent, named ? item.name : null, onClick, isSelected, out var plate);
            Picture(plate, item);
            if (item.isNew)
            {
                var dot = Img(plate, Coral, Circle, "New");
                dot.raycastTarget = false;
                dot.RT().At(Vector2.one, new Vector2(-8, -8), new Vector2(30, 30));
            }
            if (item.location == ItemLocation.PLACED)
            {
                var tag = Img(plate, SkyDeep, null, "Shown");
                tag.raycastTarget = false;
                tag.RT().At(Vector2.zero, new Vector2(8, 8), new Vector2(64, 34));
                Label(tag.transform, "전시", 22, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            }
            return b;
        }

        // the item's picture filling a tile's plate (none: an empty plate)
        void Picture(RectTransform plate, ItemInstance item)
        {
            var old = plate.Find("Icon");
            if (old) Shapes.Kill(old.gameObject);
            if (item == null) return;
            var t = Game.Catalog.Get(item.templateId);
            var pic = Icon(plate, Palette.Hex(item.appearance.primaryColor), Palette.Hex(item.appearance.secondaryColor), 150, false, t?.prefabKey ?? "fish", item.templateId);
            pic.RT().Place(new Vector2(0.12f, 0.12f), new Vector2(0.88f, 0.88f));
            pic.transform.SetAsFirstSibling();
        }

        void Place()
        {
            if (selected == null) { ui.Toast("먼저 아이템을 골라 주세요."); return; }
            if (picker)
            {
                var error = ui.world.Editor.Add(selected);
                if (error != null) { ui.Toast(error); return; }
                Close();
                return;
            }
            ui.ChooseTank(selected);
        }

        public void ShowDetail(ItemInstance item)
        {
            detailItem = item;
            if (item.isNew) TrySave(() => Game.MarkItemSeen(item.id));
            var t = Game.Catalog.Get(item.templateId);
            var tank = Game.FindTank(item.tankId);
            var where = item.location == ItemLocation.PLACED && tank != null ? $"{tank.name}에 전시 중" : "가방";
            renameField.text = item.name;
            Picture(detailPic, item);
            detailInfo.text =
                $"<b>{t?.baseName ?? item.templateId}</b>  ·  {Categories.Label(item.category)}\n" +
                $"획득한 날  {LocalDate(item.createdAt)}\n" +
                $"지금 위치  {where}\n" +
                $"서식지  {t?.habitat ?? "-"}\n\n" +
                item.description;
            bool linked = Game.FindDiary(item.sourceDiaryId) != null;
            diaryButton.interactable = linked;
            diaryButton.SetLabel(linked ? "연결된 기록 보기" : "연결된 기록 없음");
            detail.transform.SetAsLastSibling();
            detail.SetActive(true);
            if (root.activeSelf) Refresh();
        }

        void Rename()
        {
            if (detailItem == null) return;
            string error = null;
            if (!TrySave(() => error = Game.RenameItem(detailItem.id, renameField.text))) return;
            if (error != null) { ui.Toast(error); return; }
            ui.Toast("이름을 바꿨어요.");
            ShowDetail(detailItem);
        }

        // Only the owner sees this link; it never leaves the device (PRD §12).
        void OpenDiary()
        {
            if (detailItem == null) return;
            detail.SetActive(false);
            Close();
            ui.diary.ShowDetail(detailItem.sourceDiaryId);
        }

        bool TrySave(Action save)
        {
            try
            {
                save();
                return true;
            }
            catch (SaveFailedException)
            {
                ui.Toast("저장하지 못했어요. 다시 시도해 주세요.");
                return false;
            }
        }
    }
}
