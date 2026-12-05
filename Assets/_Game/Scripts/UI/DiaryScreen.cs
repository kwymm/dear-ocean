using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static DearOcean.UIKit;

namespace DearOcean
{
    // PRD §4: write today's entry, keep a draft, browse past entries, open one, edit or delete it.
    public sealed class DiaryScreen
    {
        readonly UiRoot ui;
        Game Game => ui.game;
        readonly GameObject root, writePage, listPage, detailPage;
        readonly Text title, dateLabel, counter, prompt;
        readonly InputField titleField, contentField;
        readonly Button writeTab, listTab, saveButton;
        readonly Dictionary<string, Button> moodButtons = new Dictionary<string, Button>();
        readonly HashSet<string> moods = new HashSet<string>();
        readonly RectTransform listContent, detailContent;
        string requestId = NewRequest();
        string editingId;
        bool submitting;

        public bool IsOpen => root.activeSelf;
        static string NewRequest() => Guid.NewGuid().ToString("N");

        public DiaryScreen(UiRoot ui)
        {
            this.ui = ui;
            var body = Sheet(ui.safe, "나의 바다 일기장", () => Close(true), out root, out title, out _);
            var col = Column(body, 18);
            col.Fill();

            var tabs = Row(col, 16).Pref(100);
            writeTab = Button(tabs, "오늘의 기록", ShowWrite, Sky, 38);
            listTab = Button(tabs, "지난 기록", ShowList, Ivory, 38);

            var pages = Rect(col, "Pages").Pref(-1, -1, 1);
            // landscape: the form on the left, the text box beside it at full height
            var writeRoot = Rect(pages, "Write").Fill();
            writePage = writeRoot.gameObject;
            var write = Column(writeRoot, 18);
            write.Place(Vector2.zero, new Vector2(0.45f, 1), Vector2.zero, new Vector2(-12, 0));
            var text = Column(writeRoot, 18);
            text.Place(new Vector2(0.45f, 0), Vector2.one, new Vector2(12, 0), Vector2.zero);
            dateLabel = Label(write, "", 34, InkSoft, TextAnchor.MiddleLeft).Pref(50);
            titleField = Input(write, "제목 (선택)", false, 40);
            titleField.Pref(110);
            prompt = Label(write, "오늘은 어떤 하루였나요?", 40, Ink, TextAnchor.MiddleLeft, FontStyle.Bold).Pref(60);
            var moodRow = Row(write, 10).Pref(100);
            foreach (var (id, label) in Moods.All)
            {
                var moodId = id;
                moodButtons[id] = Button(moodRow, label, () => ToggleMood(moodId), Color.white, 32);
            }
            contentField = Input(text, "어떤 이야기라도 좋아요.\n자유롭게 기록해 보세요.", true, Game.MaxDiaryLength);
            contentField.Pref(-1, -1, 1);
            contentField.onValueChanged.AddListener(_ => RefreshCounter());
            counter = Label(text, "", 30, InkSoft, TextAnchor.MiddleRight).Pref(44);
            Rect(write, "Space").Pref(-1, -1, 1); // the buttons sit at the bottom, level with the counter
            saveButton = Button(write, "나의 바다에 담기", Submit, SkyDeep, 46, Color.white);
            saveButton.Pref(140);
            Button(write, "획득 확률 보기", ShowOdds, Line, 30).Pref(76);

            var list = Rect(pages, "List").Fill();
            listPage = list.gameObject;
            listContent = Scroll(list, false, spacing: 18);
            listContent.parent.parent.RT().Fill();

            var detail = Rect(pages, "Detail").Fill();
            detailPage = detail.gameObject;
            detailContent = Scroll(detail, false, spacing: 20);
            detailContent.parent.parent.RT().Fill();

            root.SetActive(false);
        }

        public void Open()
        {
            root.transform.SetAsLastSibling();
            root.SetActive(true);
            if (editingId == null) LoadDraft();
            ShowWrite();
        }

        // Closing with unsaved text keeps it as a draft; drafts never pay out (PRD §4.2).
        public void Close(bool keepDraft)
        {
            if (keepDraft && editingId == null)
            {
                var draft = new DiaryDraft { title = titleField.text, content = contentField.text, moods = moods.ToList() };
                bool changed = draft.title != Game.Data.draft.title || draft.content != Game.Data.draft.content || !draft.moods.SequenceEqual(Game.Data.draft.moods);
                if (changed) TrySave(() => Game.SaveDraft(draft.IsEmpty ? new DiaryDraft() : draft));
            }
            if (editingId != null) ResetForm();
            root.SetActive(false);
        }

        void LoadDraft()
        {
            var d = Game.Data.draft;
            titleField.text = d.title;
            contentField.text = d.content;
            moods.Clear();
            foreach (var m in d.moods) moods.Add(m);
            RefreshMoods();
        }

        void ResetForm()
        {
            editingId = null;
            requestId = NewRequest();
            titleField.text = "";
            contentField.text = "";
            moods.Clear();
            RefreshMoods();
        }

        void ShowWrite()
        {
            writePage.SetActive(true);
            listPage.SetActive(false);
            detailPage.SetActive(false);
            writeTab.SetColor(Sky);
            listTab.SetColor(Ivory);
            title.text = editingId == null ? "나의 바다 일기장" : "기록 고치기";
            dateLabel.text = editingId == null ? KoreanDate(DateTime.Now) : Game.FindDiary(editingId)?.localDate;
            saveButton.SetLabel(editingId == null ? "나의 바다에 담기" : "고친 내용 저장");
            RefreshCounter();
        }

        void ToggleMood(string id)
        {
            if (!moods.Remove(id)) moods.Add(id);
            RefreshMoods();
        }

        void RefreshMoods()
        {
            foreach (var kv in moodButtons) kv.Value.SetColor(moods.Contains(kv.Key) ? Peach : Color.white);
        }

        void RefreshCounter() => counter.text = $"{contentField.text.Length} / {Game.MaxDiaryLength}";

        void Submit()
        {
            if (submitting) return;
            var content = contentField.text;
            var moodList = Moods.All.Select(m => m.id).Where(moods.Contains).ToList();
            var error = Game.ValidateDiary(content, moodList);
            if (error != null) { ui.Toast(error); return; }

            if (editingId != null)
            {
                var id = editingId;
                if (TrySave(() => Game.EditDiary(id, titleField.text, content, moodList)))
                {
                    ResetForm();
                    ui.Toast("기록을 고쳤어요.");
                    ShowDetail(id);
                }
                return;
            }

            submitting = true;
            saveButton.interactable = false; // one tap, one reward; the requestId guards retries too
            RewardBatch batch = null;
            TrySave(() => batch = Game.WriteDiary(requestId, titleField.text, content, moodList, DateTime.Now.ToString("yyyy-MM-dd")));
            saveButton.interactable = true;
            submitting = false;
            if (batch == null) return; // kept the text so the player can retry
            ResetForm();
            root.SetActive(false);
            ui.reveal.Play(batch, false);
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
                ui.Toast("저장하지 못했어요. 쓴 내용은 그대로 있어요. 다시 시도해 주세요.");
                return false;
            }
        }

        void ShowOdds()
        {
            var lines = Game.Config.quantityTiers.Select(t => $"{TierName(t.id)}  {t.min}~{t.max}개  ·  {t.weight}%");
            ui.Confirm("기록을 담으면 아이템이 2~12개 태어나요.\n\n" + string.Join("\n", lines) + "\n\n일기 내용과 결과는 서로 관계없어요.", "알겠어요", () => { });
        }

        public static string TierName(string tier) => tier switch
        {
            "WHITE" => "하얀 빛무리",
            "BLUE" => "푸른 빛무리",
            "GOLD" => "금빛 빛무리",
            "RAINBOW" => "무지개 빛무리",
            _ => tier,
        };

        void ShowList()
        {
            if (editingId != null) ResetForm();
            title.text = "나의 바다 일기장";
            writePage.SetActive(false);
            listPage.SetActive(true);
            detailPage.SetActive(false);
            writeTab.SetColor(Ivory);
            listTab.SetColor(Sky);
            Clear(listContent);
            var entries = Game.Data.diaries.AsEnumerable().Reverse().ToList();
            if (entries.Count == 0) Label(listContent, "아직 기록이 없어요.\n오늘의 이야기를 바다에 담아 보세요.", 38, InkSoft).Pref(300);
            foreach (var d in entries)
            {
                var id = d.id;
                var heading = string.IsNullOrWhiteSpace(d.title) ? Preview(d.content) : d.title;
                var moodText = d.selectedMoods.Count > 0 ? "  ·  " + string.Join(", ", d.selectedMoods.Select(Moods.Label)) : "";
                var batch = Game.FindBatch(d.rewardBatchId);
                var card = Button(listContent, "", () => ShowDetail(id), Ivory, 36).Plain();
                card.Pref(210);
                var text = card.GetComponentInChildren<Text>();
                text.alignment = TextAnchor.MiddleLeft;
                text.RT().Fill(32);
                text.text = $"<size=30><color=#9A8270>{d.localDate}{moodText}</color></size>\n<b>{Escape(heading)}</b>\n<size=30><color=#6FB3D6>아이템 {batch?.quantity ?? 0}개</color></size>";
            }
        }

        static string Preview(string s)
        {
            s = (s ?? "").Replace('\n', ' ').Trim();
            return s.Length == 0 ? "(감정만 기록)" : s.Length > 24 ? s.Substring(0, 24) + "…" : s;
        }

        static string Escape(string s) => s.Replace("<", "‹").Replace(">", "›"); // keep player text from becoming rich-text tags

        public void ShowDetail(string diaryId)
        {
            var d = Game.FindDiary(diaryId);
            if (d == null) { ShowList(); return; }
            if (!IsOpen) { root.transform.SetAsLastSibling(); root.SetActive(true); }
            title.text = "지난 기록";
            writePage.SetActive(false);
            listPage.SetActive(false);
            detailPage.SetActive(true);
            writeTab.SetColor(Ivory);
            listTab.SetColor(Sky);
            Clear(detailContent);
            var moodText = d.selectedMoods.Count > 0 ? "  ·  " + string.Join(", ", d.selectedMoods.Select(Moods.Label)) : "";
            Label(detailContent, d.localDate + moodText, 32, InkSoft, TextAnchor.MiddleLeft);
            if (!string.IsNullOrWhiteSpace(d.title)) Label(detailContent, Escape(d.title), 44, Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            var body = Label(detailContent, d.content, 38, Ink, TextAnchor.UpperLeft);
            body.supportRichText = false;

            var batch = Game.FindBatch(d.rewardBatchId);
            if (batch != null)
            {
                Label(detailContent, $"이 기록에서 태어난 아이템 {batch.quantity}개", 36, SkyDeep, TextAnchor.MiddleLeft, FontStyle.Bold);
                var grid = Rect(detailContent, "Items");
                var g = grid.gameObject.AddComponent<GridLayoutGroup>();
                g.cellSize = new Vector2(220, 280);
                g.spacing = new Vector2(16, 16);
                g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                g.constraintCount = 4;
                foreach (var item in batch.itemIds.Select(Game.FindItem).Where(i => i != null))
                    ui.bag.Cell(grid, item, () => ui.bag.ShowDetail(item));
            }

            var row = Row(detailContent, 16).Pref(120);
            Button(row, "고치기", () => StartEdit(d), Ivory, 38);
            Button(row, "지우기", () => ui.Confirm("이 기록을 지울까요?\n글과 감정은 사라지고, 아이템은 가방과 수조에 그대로 남아요.", "지우기", () =>
            {
                if (TrySave(() => Game.DeleteDiary(d.id))) ShowList();
            }), Peach, 38);
            Button(row, "목록으로", ShowList, Line, 38);
        }

        void StartEdit(DiaryEntry d)
        {
            editingId = d.id;
            titleField.text = d.title;
            contentField.text = d.content;
            moods.Clear();
            foreach (var m in d.selectedMoods) moods.Add(m);
            RefreshMoods();
            ShowWrite();
        }
    }
}
