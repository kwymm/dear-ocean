using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static DearOcean.UIKit;

namespace DearOcean
{
    public sealed class UiRoot : MonoBehaviour
    {
        public Game game;
        public AquariumWorld world;
        public Transform safe;
        public DiaryScreen diary;
        public BagScreen bag;
        public RevealScreen reveal;
        public CollectionScreen dex;
        public SettingsScreen settings;

        // HUD
        Button bagButton, wholeButton;
        Text bagBadge, dexBadge;
        GameObject observeBar, editBar, chooser, confirm, unhide, rotateNotice;
        Text observeTitle, editTitle, editHint, placeLabel;
        RectTransform hudRight, editItems;
        string shownPlace;
        RectTransform chooserList;
        CanvasGroup group;
        Text toast;
        float toastUntil, bagPulseUntil;

        public bool Modal => diary.IsOpen || bag.IsOpen || reveal.IsOpen || dex.IsOpen || settings.IsOpen
            || chooser.activeSelf || confirm.activeSelf || unhide.activeSelf;

        public void Init(Game game, AquariumWorld world)
        {
            this.game = game;
            this.world = world;

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f; // landscape: fix the height (the phone's short side), let the width vary
            gameObject.AddComponent<GraphicRaycaster>();
            if (!EventSystem.current)
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule)).transform.SetParent(transform);

            safe = Rect(transform, "SafeArea").Fill();
            safe.gameObject.AddComponent<SafeArea>();
            group = safe.gameObject.AddComponent<CanvasGroup>();

            BuildHud();
            BuildTankBars();
            diary = new DiaryScreen(this);
            bag = new BagScreen(this);
            dex = new CollectionScreen(this);
            settings = new SettingsScreen(this);
            BuildChooser();
            reveal = new RevealScreen(this);
            BuildConfirm();
            BuildToast();
            BuildUnhide();
            BuildRotateNotice();

            world.ModeChanged += OnModeChanged;
            world.Editor.Message += Toast;
            world.Editor.Changed += RefreshEditBar;
            OnModeChanged();

            // An unseen reward (e.g. the app was closed mid-reveal) comes back as its result screen (PRD §6.4).
            var pending = game.PendingReveal;
            if (pending != null) reveal.Play(pending, true);
        }

        void BuildHud()
        {
            // diary and bag stay top left (PRD §3, T01); the place name sits under them as in the reference shot
            var left = Row(safe, 18);
            left.At(new Vector2(0, 1), new Vector2(28, -24), new Vector2(318, 150));
            Button(left, "일기장", () => diary.Open(), Peach, 40);
            bagButton = Button(left, "가방", OpenBagFromHud, Mint, 40);
            placeLabel = Plaque(safe, "Place", 30, new Color(0.24f, 0.2f, 0.17f, 0.6f), Color.white);
            placeLabel.transform.parent.RT().At(new Vector2(0, 1), new Vector2(28, -190), new Vector2(380, 72));
            var badge = Img(bagButton.transform, Coral, Circle, "Badge");
            badge.RT().At(new Vector2(1, 1), new Vector2(14, 14), new Vector2(64, 64));
            bagBadge = Label(badge.transform, "", 32, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);

            var right = hudRight = Row(safe, 18);
            right.At(new Vector2(1, 1), new Vector2(-28, -24), new Vector2(318, 150));
            var dexButton = Button(right, "도감", () => dex.Open(), Lilac, 40);
            var dot = Img(dexButton.transform, Coral, Circle, "Badge");
            dot.RT().At(new Vector2(1, 1), new Vector2(10, 10), new Vector2(40, 40));
            dexBadge = Label(dot.transform, "N", 24, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Button(right, "설정", () => settings.Open(), Ivory, 40);

            // the map: tap a tank to open it, drag to move, pinch to zoom; this button backs out to the whole floor
            wholeButton = IconButton(safe, "전체 보기", "icon_whole", () => world.ShowWholeFloor(), 140, 28);
            wholeButton.RT().At(new Vector2(1, 0), new Vector2(-56, 72), new Vector2(140, 140));
        }

        void OpenBagFromHud()
        {
            // While decorating, the bag picks items for the tank being edited (PRD §8.3).
            if (world.CurrentMode == AquariumWorld.Mode.Edit) bag.OpenPicker();
            else bag.Open();
        }

        void BuildTankBars()
        {
            var obs = Rect(safe, "ObserveBar").Fill();
            observeBar = obs.gameObject;
            // a slim name plaque at the top; the buttons in the bottom corners under the thumbs (back on the left, as phones
            // put it, decorating on the right), so the middle and the sand of the tank stay clear (layout review 2026-12-05)
            observeTitle = Plaque(obs, "Title", 34, new Color(1, 0.98f, 0.94f, 0.92f), Ink);
            observeTitle.fontStyle = FontStyle.Normal;
            observeTitle.transform.parent.RT().At(new Vector2(0.5f, 1), new Vector2(0, -28), new Vector2(620, 116));
            IconButton(obs, "나가기", "icon_back", () => world.ExitToMap(), 150).RT().At(new Vector2(0, 0), new Vector2(56, 72), new Vector2(150, 150));
            IconButton(obs, "꾸미기", "icon_decorate", () => world.BeginEdit(), 190).RT().At(new Vector2(1, 0), new Vector2(-56, 72), new Vector2(190, 190));
            IconButton(obs, "화면만 보기", "icon_eye", () => SetHidden(true), 130, 28).RT().At(new Vector2(1, 0), new Vector2(-330, 72), new Vector2(130, 130));

            // the decorating drawer the user picked (mockup popup_3_tank, 2026-12-05): the tank's name on the ribbon; its
            // items as pictures, tap one to pick it (small ones are hard to tap in the water), after a tile that opens the
            // bag; the actions as round icon buttons; 취소·저장 at the panel's foot
            var edit = Panel(safe, "EditBar");
            edit.RT().Place(new Vector2(1, 0), new Vector2(1, 1), new Vector2(-AquariumWorld.EditPanelUnits - 30, 20), new Vector2(-30, -70));
            editBar = edit.gameObject;
            editTitle = Ribbon(edit.transform, "");
            var col = Column(Rect(edit.transform, "Body").Place(Vector2.zero, Vector2.one, new Vector2(48, 44), new Vector2(-48, -96)), 14);
            col.Fill();
            editHint = Label(col, "", 28, InkSoft, TextAnchor.MiddleLeft).Pref(76);
            editHint.resizeTextForBestFit = true;
            editHint.verticalOverflow = VerticalWrapMode.Truncate;
            editHint.resizeTextMinSize = 20;
            editHint.resizeTextMaxSize = 28;
            editItems = Scroll(col, true, new Vector2(104, 104), 12);
            editItems.parent.parent.Pref(232);
            void Tool(RectTransform row, string label, string icon, Action onClick, float x) =>
                IconButton(row, label, icon, onClick, 124, 26).RT().At(new Vector2(x, 1), new Vector2(0, -4), new Vector2(124, 124));
            var r1 = Rect(col, "Actions").Pref(170);
            Tool(r1, "회전", "icon_rotate", () => world.Editor.Rotate(), 0.17f);
            Tool(r1, "크기", "icon_size", () => world.Editor.CycleScale(), 0.5f);
            Tool(r1, "가방으로", "icon_recall", () => world.Editor.Recall(), 0.83f);
            var r2 = Rect(col, "Tank").Pref(170);
            Tool(r2, "테마", "icon_theme", () => world.Editor.NextTheme(), 0.33f);
            Tool(r2, "모양", "icon_shape", () => world.Editor.NextStyle(), 0.67f);
            Label(col, "", 10).Pref(-1, -1, 1);
            var r3 = Row(col, 14).Pref(110);
            Button(r3, "취소", () => world.EndEdit(), Line, 36);
            Button(r3, "저장", SaveTank, SkyDeep, 36, Color.white);
        }

        void SaveTank()
        {
            var error = world.Editor.Save();
            if (error != null) { Toast(error); return; }
            world.EndEdit();
            Toast("수조를 저장했어요.");
        }

        void RefreshEditBar()
        {
            var ed = world.Editor;
            if (ed.Session == null) return;
            var tank = game.FindTank(ed.Session.tankId);
            editTitle.text = $"{tank.name} 꾸미기  ·  {ed.Count}/{tank.capacity}";
            editHint.text = (ed.SelectedName != null ? $"선택: {ed.SelectedName}  (끌어서 옮겨요)" : "아이템을 눌러 고르고, 끌어서 옮겨 보세요.")
                + $"\n테마: {Themes.Label(ed.Session.themeId)}  ·  모양: {TankStyles.Label(ed.Session.styleId)}";
            Clear(editItems);
            Tile(editItems, null, () => bag.OpenPicker(), false, out var add);
            IconImage(add, "icon_bag", 64, new Vector2(0.5f, 0.5f), new Vector2(0, 8));
            Label(add, "+ 넣기", 22, Ink, TextAnchor.LowerCenter, FontStyle.Bold).RT().Fill(6);
            foreach (var p in ed.Session.placements)
            {
                var item = game.FindItem(p.itemId);
                if (item == null) continue;
                var id = item.id;
                Tile(editItems, null, () => ed.Select(id), id == ed.SelectedId, out var plate);
                Icon(plate, Palette.Hex(item.appearance.primaryColor), Palette.Hex(item.appearance.secondaryColor), 150, false,
                    game.Catalog.Get(item.templateId)?.prefabKey ?? "fish", item.templateId).RT().Place(new Vector2(0.1f, 0.1f), new Vector2(0.9f, 0.9f));
            }
        }

        void OnModeChanged()
        {
            var mode = world.CurrentMode;
            observeBar.SetActive(mode == AquariumWorld.Mode.Observe);
            editBar.SetActive(mode == AquariumWorld.Mode.Edit);
            wholeButton.gameObject.SetActive(mode == AquariumWorld.Mode.Map);
            placeLabel.transform.parent.gameObject.SetActive(mode != AquariumWorld.Mode.Edit); // the panel tells which tank
            hudRight.gameObject.SetActive(mode != AquariumWorld.Mode.Edit); // under the decorating drawer
            if (world.Focus)
            {
                var t = game.FindTank(world.Focus.tankId);
                observeTitle.text = $"{t.name}\n<size=26>{t.placements.Count}/{t.capacity} · {Themes.Label(t.themeId)}</size>";
            }
            RefreshEditBar();
        }

        void BuildChooser()
        {
            var body = Sheet(safe, "어느 수조에 넣을까요?", () => chooser.SetActive(false), out chooser, out _, out var card);
            card.At(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1100, 760));
            chooserList = Scroll(body, false, spacing: 20);
            ((RectTransform)chooserList.parent.parent).Fill();
            chooser.SetActive(false);
        }

        public void ChooseTank(ItemInstance item)
        {
            var list = chooserList;
            Clear(list);
            var here = world.MapTarget; // the tanks round the middle of the map first
            foreach (var t in game.Data.tanks.OrderBy(t => world.ViewOf(t.id) ? (world.ViewOf(t.id).transform.position - here).sqrMagnitude : float.MaxValue))
            {
                var tank = t;
                Button(list, $"{tank.name}   ({tank.placements.Count}/{tank.capacity})", () =>
                {
                    chooser.SetActive(false);
                    bag.Close();
                    var view = world.ViewOf(tank.id);
                    world.Observe(view);
                    world.BeginEdit();
                    var error = world.Editor.Add(item);
                    if (error != null) Toast(error);
                }, Ivory, 40).Pref(140);
            }
            chooser.transform.SetAsLastSibling();
            chooser.SetActive(true);
            ((RectTransform)list).anchoredPosition = Vector2.zero; // back to the top
        }

        void BuildConfirm()
        {
            var dim = Img(safe, Shade, null, "Confirm");
            dim.sprite = null;
            dim.type = Image.Type.Simple;
            dim.RT().Fill();
            confirm = dim.gameObject;
            var card = Panel(dim.transform);
            card.RT().At(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1100, 520));
            var col = Column(card.transform, 24, 60);
            col.Fill();
            Label(col, "", 40).Pref(-1, -1, 1);
            var row = Row(col, 20).Pref(130);
            Button(row, "취소", () => confirm.SetActive(false), Line, 40);
            Button(row, "확인", null, Coral, 40, Color.white);
            confirm.SetActive(false);
        }

        public void Confirm(string message, string okLabel, Action onOk)
        {
            confirm.GetComponentInChildren<Text>().text = message;
            var ok = confirm.GetComponentsInChildren<Button>().Last();
            ok.SetLabel(okLabel);
            ok.onClick.RemoveAllListeners();
            ok.onClick.AddListener(() =>
            {
                confirm.SetActive(false);
                onOk();
            });
            confirm.transform.SetAsLastSibling();
            confirm.SetActive(true);
        }

        void BuildToast()
        {
            var bg = Img(transform, new Color(0.24f, 0.2f, 0.17f, 0.85f), null, "Toast");
            bg.raycastTarget = false;
            bg.RT().At(new Vector2(0.5f, 0.5f), new Vector2(0, -260), new Vector2(900, 120));
            toast = Label(bg.transform, "", 36, Color.white);
            bg.gameObject.SetActive(false);
        }

        public void Toast(string message)
        {
            toast.text = message;
            toast.transform.parent.SetAsLastSibling();
            toast.transform.parent.gameObject.SetActive(true);
            toastUntil = Time.unscaledTime + 2.4f;
        }

        void BuildUnhide()
        {
            // "화면만 보기": the whole UI fades out and any tap brings it back (PRD §10.3).
            var b = Img(transform, Color.clear, null, "Unhide").gameObject.AddComponent<Button>();
            b.RT().Fill();
            b.onClick.AddListener(() => SetHidden(false));
            unhide = b.gameObject;
            unhide.SetActive(false);
        }

        void SetHidden(bool hidden)
        {
            group.alpha = hidden ? 0 : 1;
            group.blocksRaycasts = !hidden;
            unhide.SetActive(hidden);
        }

        // The layout is landscape-only and the web build cannot lock the orientation: an upright phone is asked to turn
        void BuildRotateNotice()
        {
            var dim = Img(transform, Palette.Hex("#1E2A36"), null, "RotateNotice");
            dim.sprite = null;
            dim.type = Image.Type.Simple;
            dim.RT().Fill();
            Label(dim.transform, "휴대폰을 가로로 돌려 주세요", 48, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold).RT().Fill(40);
            rotateNotice = dim.gameObject;
            rotateNotice.SetActive(false);
        }

        public void PulseBag(float seconds) => bagPulseUntil = Time.unscaledTime + seconds;

        void Update()
        {
            bool upright = Screen.height > Screen.width;
            if (upright != rotateNotice.activeSelf)
            {
                rotateNotice.SetActive(upright);
                rotateNotice.transform.SetAsLastSibling();
            }
            world.InputLocked = Modal || upright;
            if (world.PlaceName != shownPlace) placeLabel.text = "1층 · " + (shownPlace = world.PlaceName);
            int unseen = game.Data.unseenBagCount;
            bagBadge.transform.parent.gameObject.SetActive(unseen > 0 && !reveal.IsOpen);
            bagBadge.text = unseen > 99 ? "99+" : unseen.ToString();
            dexBadge.transform.parent.gameObject.SetActive(game.Data.collection.Any(c => !c.seen));
            bagButton.transform.localScale = Vector3.one * (Time.unscaledTime < bagPulseUntil ? 1 + Mathf.Abs(Mathf.Sin(Time.unscaledTime * 12f)) * 0.08f : 1f);
            if (toast.transform.parent.gameObject.activeSelf && Time.unscaledTime > toastUntil) toast.transform.parent.gameObject.SetActive(false);
        }
    }
}
