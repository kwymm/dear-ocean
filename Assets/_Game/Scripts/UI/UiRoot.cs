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
        Button bagButton, interactButton;
        Text bagBadge, dexBadge;
        GameObject joystickGo, observeBar, editBar, chooser, confirm, unhide, rotateNotice;
        Text observeTitle, editTitle, editHint, themeLabel, styleLabel, placeLabel;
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
            var left = Row(safe, 20);
            left.At(new Vector2(0, 1), new Vector2(28, -28), new Vector2(440, 130));
            Button(left, "일기장", () => diary.Open(), Peach, 40);
            bagButton = Button(left, "가방", OpenBagFromHud, Mint, 40);
            var place = Img(safe, new Color(0.24f, 0.2f, 0.17f, 0.6f), null, "Place");
            place.raycastTarget = false;
            place.RT().At(new Vector2(0, 1), new Vector2(28, -178), new Vector2(440, 76));
            placeLabel = Label(place.transform, "", 32, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            var badge = Img(bagButton.transform, Coral, Circle, "Badge");
            badge.RT().At(new Vector2(1, 1), new Vector2(14, 14), new Vector2(64, 64));
            bagBadge = Label(badge.transform, "", 32, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);

            var right = Row(safe, 20);
            right.At(new Vector2(1, 1), new Vector2(-28, -28), new Vector2(440, 130));
            var dexButton = Button(right, "도감", () => dex.Open(), Lilac, 40);
            var dot = Img(dexButton.transform, Coral, Circle, "Badge");
            dot.RT().At(new Vector2(1, 1), new Vector2(10, 10), new Vector2(40, 40));
            dexBadge = Label(dot.transform, "N", 24, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Button(right, "설정", () => settings.Open(), Ivory, 40);

            var stickBase = Img(safe, new Color(1, 1, 1, 0.45f), Circle, "Joystick");
            stickBase.RT().At(new Vector2(0, 0), new Vector2(70, 90), new Vector2(300, 300));
            var knob = Img(stickBase.transform, new Color(1, 1, 1, 0.9f), Circle, "Knob");
            knob.raycastTarget = false;
            knob.RT().At(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(130, 130));
            var stick = stickBase.gameObject.AddComponent<Joystick>();
            stick.knob = knob.RT();
            world.Player.joystick = stick;
            joystickGo = stickBase.gameObject;

            interactButton = Button(safe, "수조 보기", () => { if (world.Nearby) world.Observe(world.Nearby); }, Sky, 40);
            interactButton.RT().At(new Vector2(1, 0), new Vector2(-70, 140), new Vector2(320, 180));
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
            var titleBg = Img(obs, new Color(1, 0.98f, 0.94f, 0.92f), null, "Title");
            titleBg.raycastTarget = false;
            titleBg.RT().At(new Vector2(0.5f, 1), new Vector2(0, -190), new Vector2(760, 130));
            observeTitle = Label(titleBg.transform, "", 40);
            var row = Row(obs, 20);
            row.At(new Vector2(0.5f, 0), new Vector2(0, 60), new Vector2(1000, 150));
            Button(row, "꾸미기", () => world.BeginEdit(), Sky, 44);
            Button(row, "화면만 보기", () => SetHidden(true), Ivory, 40);
            Button(row, "나가기", () => world.ExitToWalk(), Line, 44);

            var edit = Img(safe, new Color(1, 0.98f, 0.94f, 0.96f), null, "EditBar");
            edit.RT().Place(new Vector2(1, 0), new Vector2(1, 1), new Vector2(-AquariumWorld.EditPanelUnits - 20, 20), new Vector2(-20, -180));
            editBar = edit.gameObject;
            var col = Column(edit.transform, 16, 24);
            col.Fill();
            editTitle = Label(col, "", 40, Ink, TextAnchor.MiddleLeft, FontStyle.Bold).Pref(60);
            editHint = Label(col, "", 34, InkSoft, TextAnchor.MiddleLeft).Pref(90);
            var r1 = Row(col, 16).Pref(120);
            Button(r1, "가방에서 넣기", () => bag.OpenPicker(), Mint, 38);
            var theme = Button(r1, "테마", () => world.Editor.NextTheme(), Lilac, 38);
            themeLabel = theme.GetComponentInChildren<Text>();
            styleLabel = Button(r1, "모양", () => world.Editor.NextStyle(), Peach, 38).GetComponentInChildren<Text>();
            var r2 = Row(col, 16).Pref(120);
            Button(r2, "회전", () => world.Editor.Rotate(), Color.white, 38);
            Button(r2, "크기", () => world.Editor.CycleScale(), Color.white, 38);
            Button(r2, "가방으로", () => world.Editor.Recall(), Color.white, 38);
            var r3 = Row(col, 16).Pref(120);
            Button(r3, "취소", () => world.EndEdit(), Line, 40);
            Button(r3, "저장", SaveTank, SkyDeep, 40, Color.white);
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
            editHint.text = ed.SelectedName != null ? $"선택: {ed.SelectedName}  (끌어서 옮길 수 있어요)" : "아이템을 눌러 고르고, 끌어서 옮겨 보세요.";
            themeLabel.text = "테마: " + Themes.Label(ed.Session.themeId);
            styleLabel.text = "모양: " + TankStyles.Label(ed.Session.styleId);
        }

        void OnModeChanged()
        {
            var mode = world.CurrentMode;
            observeBar.SetActive(mode == AquariumWorld.Mode.Observe);
            editBar.SetActive(mode == AquariumWorld.Mode.Edit);
            joystickGo.SetActive(mode == AquariumWorld.Mode.Walk);
            if (world.Focus)
            {
                var t = game.FindTank(world.Focus.tankId);
                observeTitle.text = $"{t.name}\n<size=32>{t.placements.Count}/{t.capacity} · {Themes.Label(t.themeId)}</size>";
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
            var here = world.Player.transform.position;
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
            var card = Img(dim.transform, Paper, null, "Card");
            card.RT().At(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1100, 480));
            var col = Column(card.transform, 24, 40);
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
            bool showInteract = world.CurrentMode == AquariumWorld.Mode.Walk && world.Nearby;
            interactButton.gameObject.SetActive(showInteract);
            if (showInteract) interactButton.SetLabel("수조 보기\n<size=32>" + world.Nearby.tank.name + "</size>");
            if (toast.transform.parent.gameObject.activeSelf && Time.unscaledTime > toastUntil) toast.transform.parent.gameObject.SetActive(false);
        }
    }
}
