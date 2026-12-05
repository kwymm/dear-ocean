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
        readonly Text title, summary, pageLabel, selectedLabel;
        readonly Button viewButton, sortButton, placeButton;
        readonly List<Button> groupButtons = new List<Button>();
        readonly Image dim;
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

        const float SideWidth = 360;

        public BagScreen(UiRoot ui)
        {
            this.ui = ui;
            var body = Sheet(ui.safe, "나의 가방", Close, out root, out title, out card);
            dim = root.GetComponent<Image>();
            // landscape: the filters stack in a side column, the grid and its bars fill the rest
            var side = Column(body, 16);
            side.Place(Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(SideWidth, 0));
            summary = Label(side, "", 34, InkSoft, TextAnchor.MiddleLeft).Pref(100);
            foreach (var (id, label) in Categories.Groups)
            {
                var gid = id;
                groupButtons.Add(Button(side, label, () => { group = gid; page = 0; Refresh(); }, Ivory, 34).Pref(88));
            }
            viewButton = Button(side, "", () => { view = (BagView)(((int)view + 1) % 3); page = 0; Refresh(); }, Ivory, 32).Pref(88);
            sortButton = Button(side, "", () => { sort = (BagSort)(((int)sort + 1) % 3); page = 0; Refresh(); }, Ivory, 32).Pref(88);
            var col = Column(body, 16);
            col.Place(Vector2.zero, Vector2.one, new Vector2(SideWidth + 24, 0), Vector2.zero);
            grid = Scroll(col, true, new Vector2(226, 280), 14);
            grid.parent.parent.Pref(-1, -1, 1);
            var pager = Row(col, 12).Pref(80);
            Button(pager, "◀ 이전", () => { page--; Refresh(); }, Line, 32);
            pageLabel = Label(pager, "", 32, InkSoft);
            Button(pager, "다음 ▶", () => { page++; Refresh(); }, Line, 32);
            var bar = Row(col, 12).Pref(120);
            selectedLabel = Label(bar, "", 34, Ink, TextAnchor.MiddleLeft);
            Button(bar, "상세 보기", () => { if (selected != null) ShowDetail(selected); }, Ivory, 34);
            placeButton = Button(bar, "수조에 배치", Place, SkyDeep, 34, Color.white);
            root.SetActive(false);

            // detail popup
            var dbody = Sheet(ui.safe, "아이템 정보", () => detail.SetActive(false), out detail, out _, out var dcard);
            dcard.At(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1300, 860));
            var dcol = Column(dbody, 18);
            dcol.Fill();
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
            card.Place(new Vector2(picker ? 0.36f : 0.03f, 0.03f), new Vector2(0.97f, 0.96f));
            dim.color = picker ? Color.clear : Shade;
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
            int total = Game.Data.items.Count, fresh = Game.Data.items.FindAll(i => i.isNew).Count;
            summary.text = $"보유 {total}개  ·  NEW {fresh}개  ·  가방 {Game.Data.items.FindAll(i => i.location == ItemLocation.BAG).Count}개";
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
                Cell(grid, item, () => Select(item));
            }
            selectedLabel.text = selected == null ? "아이템을 골라 주세요" : selected.name;
            placeButton.SetLabel(picker ? "이 수조에 넣기" : "수조에 배치");
        }

        void Select(ItemInstance item)
        {
            selected = item;
            if (item.isNew) TrySave(() => Game.MarkItemSeen(item.id));
            Refresh();
        }

        public Button Cell(Transform parent, ItemInstance item, Action onClick)
        {
            bool isSelected = selected != null && selected.id == item.id && root.activeSelf;
            var b = Button(parent, "", onClick, isSelected ? Sky : Ivory, 28).Plain();
            var label = b.GetComponentInChildren<Text>();
            label.text = item.name;
            label.fontSize = 30;
            label.alignment = TextAnchor.LowerCenter;
            label.RT().Fill(14);
            Icon(b.transform, Palette.Hex(item.appearance.primaryColor), Palette.Hex(item.appearance.secondaryColor), 150, false, Game.Catalog.Get(item.templateId).prefabKey);
            if (item.isNew) Tag(b.transform, "NEW", Coral, new Vector2(1, 1));
            if (item.location == ItemLocation.PLACED) Tag(b.transform, "전시", SkyDeep, new Vector2(0, 1));
            return b;
        }

        static void Tag(Transform parent, string text, Color c, Vector2 corner)
        {
            var tag = Img(parent, c, null, "Tag");
            tag.raycastTarget = false;
            tag.RT().At(corner, new Vector2(corner.x > 0 ? -6 : 6, -6), new Vector2(92, 46));
            Label(tag.transform, text, 26, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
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
