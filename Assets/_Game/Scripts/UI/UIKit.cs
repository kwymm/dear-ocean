using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DearOcean
{
    // uGUI built from code: ivory paper panels, pastel rounded buttons (PRD §14 UI direction).
    // shortcut: legacy Text with the built-in font relies on the OS for Korean glyphs; bundle a licensed Korean font (e.g. Noto Sans KR) before release.
    public static class UIKit
    {
        public static readonly Color Paper = Palette.Hex("#FBF3E4"), Ivory = Palette.Hex("#FFF9EF"), Ink = Palette.Hex("#5B4636"),
            InkSoft = Palette.Hex("#9A8270"), Line = Palette.Hex("#EADBC4"), Sky = Palette.Hex("#BFE3F2"), SkyDeep = Palette.Hex("#6FB3D6"),
            Mint = Palette.Hex("#CFE7DF"), Peach = Palette.Hex("#F7D9C4"), Coral = Palette.Hex("#F08C7A"), Lilac = Palette.Hex("#DCD3F2"),
            Shade = new Color(0.16f, 0.20f, 0.28f, 0.55f);

        static Font font;
        static Sprite rounded, circle, glow;
        // Bundled Noto Sans KR (SIL OFL, Resources/Fonts): WebGL has no OS fonts to fall back on for Korean.
        public static Font Font => font ? font : font = Resources.Load<Font>("Fonts/NotoSansKR-Regular") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        public static Sprite Rounded => rounded ? rounded : rounded = MakeSprite(64, 22, true);
        public static Sprite Circle => circle ? circle : circle = MakeSprite(64, 32, false);
        public static Sprite Glow => glow ? glow : glow = MakeGlow(128);

        static Sprite MakeGlow(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size / 2f, size / 2f)) / (size / 2f);
                    float a = Mathf.Clamp01(1 - d);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        static Sprite MakeSprite(int size, int radius, bool sliced)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, radius, size - radius), cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(radius - d + 0.5f) * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            var border = sliced ? new Vector4(radius, radius, radius, radius) : Vector4.zero;
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, border);
        }

        public static RectTransform Rect(Transform parent, string name = "Rect")
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Place(this RectTransform r, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin = default, Vector2 offsetMax = default)
        {
            r.anchorMin = anchorMin;
            r.anchorMax = anchorMax;
            r.offsetMin = offsetMin;
            r.offsetMax = offsetMax;
            return r;
        }

        public static RectTransform Fill(this RectTransform r, float pad = 0) =>
            r.Place(Vector2.zero, Vector2.one, new Vector2(pad, pad), new Vector2(-pad, -pad));

        // Fixed-size rect pinned at an anchor; the pivot sits on the anchor so pos is an inset from it.
        public static RectTransform At(this RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            r.anchorMin = r.anchorMax = r.pivot = anchor;
            r.anchoredPosition = pos;
            r.sizeDelta = size;
            return r;
        }

        public static RectTransform RT(this Component c) => (RectTransform)c.transform;

        public static T Pref<T>(this T c, float height = -1, float width = -1, float flex = -1, float flexWidth = -1) where T : Component
        {
            if (!c.TryGetComponent(out LayoutElement le)) le = c.gameObject.AddComponent<LayoutElement>();
            if (flexWidth >= 0) le.flexibleWidth = flexWidth;
            if (height >= 0)
            {
                le.preferredHeight = height;
                if (flex < 0) le.flexibleHeight = 0; // layout groups report flexible 1 by default, which would stretch fixed rows
            }
            if (width >= 0) le.preferredWidth = width;
            if (flex >= 0) le.flexibleHeight = flex;
            return c;
        }

        public static Image Img(Transform parent, Color c, Sprite sprite = null, string name = "Image")
        {
            var img = Rect(parent, name).gameObject.AddComponent<Image>();
            img.color = c;
            img.sprite = sprite ? sprite : Rounded;
            if (img.sprite == Rounded)
            {
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 0.5f;
            }
            return img;
        }

        public static Text Label(Transform parent, string text, int size = 40, Color? color = null, TextAnchor align = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Normal)
        {
            var t = Rect(parent, "Text").gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color ?? Ink;
            t.alignment = align;
            t.lineSpacing = 1.1f;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.RT().Fill();
            return t;
        }

        // ---- button styles: the user picked two of the HUD mockups (2026-12-05) and switches them in 설정 ----
        // 0 = cream marble and brass (art/mockups/2026-12-05/hud_1_*, the default), 1 = pearl and seashell (hud_2_*).
        // The plates are Codex pictures (art/concepts/ui1_*, ui2_*, cut out by tools/ui_pieces.py into Resources/UI);
        // style 1's icons are the same drawings recoloured (*_pearl). The choice is a PlayerPrefs key, not in the save.
        // The pop-ups (picked 2026-12-05: framed window 1, the bag as drawer 3) add a window panel, a title ribbon and
        // an item slot of each style.
        public enum Piece { Plaque, Square, Round, Panel, Slot, Ribbon }
        static readonly string[] PieceNames = { "plaque", "square", "round", "panel", "slot", "ribbon" };
        const string StyleKey = "ui.buttonStyle";
        static int style = -1;
        public static int Style => style >= 0 ? style : style = Mathf.Clamp(PlayerPrefs.GetInt(StyleKey, 0), 0, 1);
        public static readonly string[] StyleNames = { "대리석·황동", "진주·조개" };
        sealed class Skin { public Image img; public Piece piece; public Color bg, tint, fg; public Text text; }
        static readonly List<Skin> skins = new List<Skin>();
        static readonly List<(Image img, string id)> icons = new List<(Image, string)>();
        static readonly Dictionary<string, Sprite> art = new Dictionary<string, Sprite>();

        static Color StyleInk => Style == 0 ? Ink : Palette.Hex("#5A4672");

        // a picture in Resources/UI as a sprite; a stretched one keeps its 80 px edges: a plaque's round ends (it is 160 px
        // tall), a panel's frame and corners (640 px wide, the frame about 45 px and its inner corner reach 80)
        static Sprite Art(string id, bool sliced = false)
        {
            if (art.TryGetValue(id, out var s)) return s;
            var tex = Resources.Load<Texture2D>("UI/" + id);
            if (tex) tex.wrapMode = TextureWrapMode.Clamp;
            return art[id] = !tex ? null : Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100, 0,
                SpriteMeshType.FullRect, sliced ? new Vector4(80, 80, 80, 80) : Vector4.zero);
        }

        static void Apply(Skin k)
        {
            bool sliced = k.piece == Piece.Plaque || k.piece == Piece.Panel;
            var sprite = Art($"ui{Style + 1}_{PieceNames[(int)k.piece]}", sliced);
            if (sprite)
            {
                k.img.sprite = sprite;
                k.img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
                k.img.preserveAspect = !sliced;
                // a plaque's 80 px ends drawn 50 units wide (100 units tall as drawn); a panel's frame about 38 units
                k.img.pixelsPerUnitMultiplier = k.piece == Piece.Panel ? 1.2f : 1.6f;
                k.img.color = k.tint;
                if (k.text) k.text.color = StyleInk;
                if (k.piece == Piece.Ribbon) // as wide as the drawing at its height; the title on the band, which sits
                {                            // high on the marble ribbon (its tails hang below) and low on the pearl one (a shell above)
                    var rt = k.img.RT();
                    rt.sizeDelta = new Vector2(rt.sizeDelta.y * sprite.rect.width / sprite.rect.height, rt.sizeDelta.y);
                    if (k.text) k.text.RT().Place(new Vector2(0.2f, Style == 0 ? 0.3f : 0.06f), new Vector2(0.8f, Style == 0 ? 0.9f : 0.64f));
                }
            }
            else // no picture yet: the flat look
            {
                k.img.sprite = k.piece == Piece.Round ? Circle : Rounded;
                k.img.type = k.piece == Piece.Round ? Image.Type.Simple : Image.Type.Sliced;
                k.img.pixelsPerUnitMultiplier = 0.5f;
                k.img.color = k.bg;
                if (k.text) k.text.color = k.fg;
            }
        }

        // a plate of the current style; tint carries the meaning of the old flat colours (Sky, Coral …) as a light wash
        static Image Skinned(Image img, Piece piece, Color bg, Color tint, Text text = null, Color? fg = null)
        {
            var k = new Skin { img = img, piece = piece, bg = bg, tint = tint, text = text, fg = fg ?? Ink };
            skins.Add(k);
            Apply(k);
            return img;
        }

        static Color Wash(Color c) => new Color(Mathf.Lerp(1, c.r, 0.4f), Mathf.Lerp(1, c.g, 0.4f), Mathf.Lerp(1, c.b, 0.4f), c.a);

        // a plain plaque (a place name, a title) with its text
        public static Text Plaque(Transform parent, string name, int size, Color flatBg, Color flatInk)
        {
            var img = Img(parent, flatBg, null, name);
            img.raycastTarget = false;
            var t = Label(img.transform, "", size, flatInk, TextAnchor.MiddleCenter, FontStyle.Bold);
            t.RT().Fill(18);
            Skinned(img, Piece.Plaque, flatBg, Color.white, t, flatInk);
            return t;
        }

        // a content card (an item, a diary page) keeps the flat look of its own
        public static Button Plain(this Button b)
        {
            var k = skins.Find(x => x.img == b.targetGraphic);
            if (k != null)
            {
                skins.Remove(k);
                k.img.sprite = Rounded;
                k.img.type = Image.Type.Sliced;
                k.img.pixelsPerUnitMultiplier = 0.5f;
                k.img.color = k.bg;
                if (k.text) k.text.color = k.fg;
            }
            return b;
        }

        public static void SetStyle(int style)
        {
            UIKit.style = Mathf.Clamp(style, 0, 1);
            PlayerPrefs.SetInt(StyleKey, Style);
            PlayerPrefs.Save();
            skins.RemoveAll(k => !k.img);
            icons.RemoveAll(i => !i.img);
            foreach (var k in skins) Apply(k);
            foreach (var (img, id) in icons) img.sprite = IconArt(id);
        }

        static Sprite IconArt(string id) => Style == 1 && Art(id + "_pearl") ? Art(id + "_pearl") : Art(id);

        public static Image IconImage(Transform parent, string id, float size, Vector2 anchor, Vector2 pos)
        {
            var sprite = IconArt(id);
            if (!sprite) return null;
            var pic = Img(parent, Color.white, sprite, "Icon:" + id);
            pic.raycastTarget = false;
            pic.preserveAspect = true;
            pic.RT().At(anchor, pos, new Vector2(size, size));
            icons.Add((pic, id));
            return pic;
        }

        // a round plate with an icon and its name on a small plaque under it (나가기, 꾸미기, 화면만 보기, 전체 보기)
        public static Button IconButton(Transform parent, string label, string icon, Action onClick, float size, int fontSize = 30)
        {
            var img = Img(parent, Ivory, Circle, "Button:" + label);
            img.type = Image.Type.Simple;
            Skinned(img, Piece.Round, Ivory, Color.white);
            img.RT().sizeDelta = new Vector2(size, size);
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var colors = b.colors;
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f);
            b.colors = colors;
            IconImage(img.transform, icon, size * 0.62f, new Vector2(0.5f, 0.5f), new Vector2(0, size * 0.04f));
            if (label != null) // null: the icon says it all (the window's X)
            {
                var name = Plaque(img.transform, "Name", fontSize, new Color(0.24f, 0.2f, 0.17f, 0.75f), Color.white);
                name.text = label;
                name.transform.parent.RT().At(new Vector2(0.5f, 0), new Vector2(0, -34), new Vector2(Mathf.Max(size * 1.2f, label.Length * fontSize * 1.05f + 56), fontSize + 30));
            }
            b.onClick.AddListener(() =>
            {
                Sfx.Click();
                onClick?.Invoke();
            });
            return b;
        }

        public static Button Button(Transform parent, string label, Action onClick, Color? bg = null, int size = 40, Color? fg = null)
        {
            var img = Img(parent, bg ?? Ivory, null, "Button:" + label);
            var shadow = img.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.35f, 0.27f, 0.20f, 0.12f);
            shadow.effectDistance = new Vector2(0, -5);
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var colors = b.colors;
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f);
            colors.disabledColor = new Color(0.8f, 0.8f, 0.8f, 0.6f);
            b.colors = colors;
            var t = Label(img.transform, label, size, fg ?? Ink);
            t.RT().Fill(16);
            bool hud = HudArt.ContainsKey(label);
            Skinned(img, hud ? Piece.Square : Piece.Plaque, bg ?? Ivory, hud ? Color.white : Wash(bg ?? Ivory), t, fg ?? Ink);
            if (hud)
            {
                t.fontSize = 28;
                t.fontStyle = FontStyle.Bold;
                t.RT().Place(new Vector2(0, 0.08f), new Vector2(1, 0.36f), new Vector2(10, 0), new Vector2(-10, 0));
                HudIcon(img.transform, label);
            }
            b.onClick.AddListener(() =>
            {
                Sfx.Click();
                onClick?.Invoke();
            });
            return b;
        }

        static void Mark(Transform parent, Color color, Vector2 pos, Vector2 size, float rotation = 0, bool round = true)
        {
            var part = Img(parent, color, round ? Circle : Rounded, "Artwork");
            part.raycastTarget = false;
            part.RT().At(new Vector2(0.5f, 0.5f), pos, size);
            part.transform.localRotation = Quaternion.Euler(0, 0, rotation);
        }

        static readonly Dictionary<string, string> HudArt = new Dictionary<string, string>
        {
            ["일기장"] = "icon_diary", ["가방"] = "icon_bag", ["도감"] = "icon_collection", ["설정"] = "icon_settings",
        };

        static void HudIcon(Transform parent, string label)
        {
            // the picked icon art (art/mockups/2026-12-03/icons_1.png, cut out by tools/icon_cutout.py); the drawn
            // marks below stay for an icon that has no picture yet
            if (IconImage(parent, HudArt[label], 78, new Vector2(0.5f, 1), new Vector2(0, -14))) return;
            var r = Rect(parent, "HudIcon").At(new Vector2(0.5f, 1), new Vector2(0, -10), new Vector2(62, 62));
            var ink = Palette.Hex("#806758");
            if (label == "설정")
            {
                for (int i = 0; i < 8; i++) Mark(r, ink, Quaternion.Euler(0, 0, i * 45) * new Vector2(0, 21), new Vector2(11, 23), i * 45, false);
                Mark(r, ink, Vector2.zero, new Vector2(42, 42));
                Mark(r, Ivory, Vector2.zero, new Vector2(16, 16));
            }
            else if (label == "가방")
            {
                Mark(r, ink, new Vector2(0, -5), new Vector2(48, 38), 0, false);
                Mark(r, ink, new Vector2(0, 15), new Vector2(29, 25));
                Mark(r, Mint, new Vector2(0, 15), new Vector2(17, 15));
                Mark(r, Ivory, new Vector2(0, -8), new Vector2(18, 5), 0, false);
            }
            else
            {
                Mark(r, ink, Vector2.zero, new Vector2(48, 49), 0, false);
                Mark(r, Ivory, new Vector2(4, 1), new Vector2(34, 37), 0, false);
                Mark(r, ink, new Vector2(-13, 0), new Vector2(4, 36), 0, false);
                if (label == "도감")
                {
                    Mark(r, ink, new Vector2(6, 2), new Vector2(19, 12));
                    Mark(r, ink, new Vector2(-3, 2), new Vector2(10, 10), 45, false);
                }
                else for (int i = 0; i < 3; i++) Mark(r, ink, new Vector2(5, 10 - i * 9), new Vector2(21, 3), 0, false);
            }
        }

        public static void SetLabel(this Button b, string text) => b.GetComponentInChildren<Text>().text = text;
        public static void SetColor(this Button b, Color c)
        {
            var k = skins.Find(x => x.img == b.targetGraphic);
            if (k == null) { ((Image)b.targetGraphic).color = c; return; }
            k.bg = c;
            k.tint = Wash(c);
            Apply(k);
        }

        public static InputField Input(Transform parent, string placeholder, bool multiline, int limit, int size = 38)
        {
            var img = Img(parent, Color.white, null, "Input");
            var field = img.gameObject.AddComponent<WebInputField>();
            var align = multiline ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft;
            var text = Label(img.transform, "", size, Ink, align);
            text.supportRichText = false;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.RT().Fill(24);
            var ph = Label(img.transform, placeholder, size, InkSoft, align, FontStyle.Italic);
            ph.RT().Fill(24);
            field.textComponent = text;
            field.placeholder = ph;
            field.characterLimit = limit;
            field.lineType = multiline ? InputField.LineType.MultiLineNewline : InputField.LineType.SingleLine;
            field.gameObject.AddComponent<WebTextInput>();
            return field;
        }

        public static RectTransform Column(Transform parent, float spacing = 18, int pad = 0)
        {
            var r = Rect(parent, "Column");
            var v = r.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = new RectOffset(pad, pad, pad, pad);
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            return r;
        }

        public static RectTransform Row(Transform parent, float spacing = 16)
        {
            var r = Rect(parent, "Row");
            var h = r.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = true;
            return r;
        }

        // Vertical scroll view. grid: as many columns of cells as fit the width; otherwise a vertical list whose children size themselves.
        public static RectTransform Scroll(Transform parent, bool grid, Vector2 cell = default, float spacing = 16)
        {
            var root = Rect(parent, "Scroll");
            var sr = root.gameObject.AddComponent<ScrollRect>();
            var viewport = Rect(root, "Viewport").Fill();
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear; // catches drags between cells
            var content = Rect(viewport, "Content");
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.sizeDelta = Vector2.zero;
            if (grid)
            {
                var g = content.gameObject.AddComponent<GridLayoutGroup>();
                g.cellSize = cell;
                g.spacing = new Vector2(spacing, spacing);
                g.padding = new RectOffset(4, 4, 8, 8);
                g.childAlignment = TextAnchor.UpperCenter;
                g.constraint = GridLayoutGroup.Constraint.Flexible;
            }
            else
            {
                var v = content.gameObject.AddComponent<VerticalLayoutGroup>();
                v.spacing = spacing;
                v.padding = new RectOffset(4, 4, 8, 8);
                v.childControlWidth = v.childControlHeight = true;
                v.childForceExpandWidth = true;
                v.childForceExpandHeight = false;
            }
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.viewport = viewport;
            sr.content = content;
            sr.horizontal = false;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 40;
            return content;
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) Shapes.Kill(t.GetChild(i).gameObject);
        }

        // the window panel of the current style (marble and brass, or pearl)
        public static Image Panel(Transform parent, string name = "Card")
        {
            var img = Img(parent, Paper, null, name);
            var shadow = img.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.25f, 0.19f, 0.14f, 0.22f);
            shadow.effectDistance = new Vector2(0, -12);
            return Skinned(img, Piece.Panel, Paper, Color.white);
        }

        // a title ribbon straddling the top edge of a panel
        public static Text Ribbon(Transform panel, string title)
        {
            var ribbon = Img(panel, Ivory, null, "Ribbon");
            ribbon.raycastTarget = false;
            ribbon.RT().At(new Vector2(0.5f, 1), new Vector2(0, 74), new Vector2(720, 154));
            var t = Label(ribbon.transform, title, 40, Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            t.RT().Fill(24);
            t.resizeTextForBestFit = true; // a diary page's date is longer than the band (best fit needs Truncate)
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextMinSize = 22;
            t.resizeTextMaxSize = 40;
            Skinned(ribbon, Piece.Ribbon, Ivory, Color.white, t);
            return t;
        }

        // Width of the drawer (the bag) on the right, in canvas units (1080 = the screen's height)
        public const float DrawerWidth = 860;

        // A pop-up as the user picked (2026-12-05): a window of the current style over the dimmed scene, its title on a
        // ribbon across the top edge and a round X on its top-right corner. drawer: a tall panel on the right instead
        // (the bag), the scene beside it stays bright and a tap on it closes the drawer. Returns the window's body.
        public static RectTransform Sheet(Transform parent, string title, Action onClose, out GameObject root, out Text titleText, out RectTransform card, bool drawer = false)
        {
            var dim = Img(parent, drawer ? Color.clear : Shade, null, "Sheet:" + title);
            dim.sprite = null;
            dim.type = Image.Type.Simple;
            dim.RT().Fill();
            root = dim.gameObject;
            if (drawer) // a catcher behind the panel: a tap on the panel itself must not bubble up to it
            {
                var outside = Img(dim.transform, Color.clear, null, "Outside");
                outside.sprite = null;
                outside.RT().Fill();
                outside.gameObject.AddComponent<Button>().onClick.AddListener(() => onClose());
            }
            card = Panel(dim.transform).RT();
            if (drawer) card.Place(new Vector2(1, 0), Vector2.one, new Vector2(-DrawerWidth - 30, 20), new Vector2(-30, -70));
            else card.Place(new Vector2(0.05f, 0.03f), new Vector2(0.95f, 0.9f));
            titleText = Ribbon(card, title);
            IconButton(card, null, "icon_close", onClose, 104).RT().At(new Vector2(1, 1), new Vector2(22, 22), new Vector2(104, 104));
            return Rect(card, "Body").Place(Vector2.zero, Vector2.one, new Vector2(56, 48), new Vector2(-56, -96));
        }

        // An item's tile: the style's slot plate with room for its picture, its name under it when named (bag, reveal,
        // diary, collection). The whole cell takes the tap.
        public static Button Tile(Transform parent, string name, Action onClick, bool selected, out RectTransform plate)
        {
            var hit = Img(parent, Color.clear, null, "Tile");
            var b = hit.gameObject.AddComponent<Button>();
            var colour = selected ? Sky : Ivory;
            var img = Img(hit.transform, colour, null, "Slot");
            img.raycastTarget = false;
            Skinned(img, Piece.Slot, colour, selected ? Wash(Sky) : Color.white);
            b.targetGraphic = img;
            plate = img.RT();
            if (name == null) plate.Fill();
            else
            {
                plate.Place(new Vector2(0, 1), Vector2.one);
                plate.pivot = new Vector2(0.5f, 1);
                var fit = img.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.WidthControlsHeight;
                fit.aspectRatio = 1;
                var t = Label(hit.transform, name, 28, Ink, TextAnchor.MiddleCenter);
                t.RT().Place(Vector2.zero, new Vector2(1, 0), Vector2.zero, new Vector2(0, 54));
                t.resizeTextForBestFit = true;
                t.verticalOverflow = VerticalWrapMode.Truncate;
                t.resizeTextMinSize = 18;
                t.resizeTextMaxSize = 28;
            }
            if (onClick != null)
                b.onClick.AddListener(() =>
                {
                    Sfx.Click();
                    onClick();
                });
            return b;
        }

        // Item picture: its model photographed by EditorTools.ItemThumbnails (Resources/Thumbs/<id>), a dark shape with a
        // "?" while not yet found. Without one, a soft disc in the item's main colour with marks of its kind.
        public static Image Icon(Transform parent, Color main, Color accent, float size, bool locked = false, string key = "fish", string id = null)
        {
            var thumb = id == null ? null : Resources.Load<Sprite>("Thumbs/" + id);
            if (thumb)
            {
                var pic = Img(parent, locked ? new Color(0.22f, 0.24f, 0.32f, 0.6f) : Color.white, thumb, "Icon");
                pic.raycastTarget = false;
                pic.preserveAspect = true;
                pic.RT().At(new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(size, size));
                if (locked) Label(pic.transform, "?", (int)(size * 0.4f), Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                return pic;
            }
            var disc = Img(parent, locked ? new Color(0.55f, 0.52f, 0.50f) : Palette.Hex("#F3EEE3"), Circle, "Icon");
            disc.raycastTarget = false;
            disc.RT().At(new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(size, size));
            if (locked)
            {
                Label(disc.transform, "?", (int)(size * 0.5f), Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                return disc;
            }
            float s = size / 150f;
            if (key == "jelly")
            {
                for (int i = -2; i <= 2; i++) Mark(disc.transform, accent, new Vector2(i * 13, -24) * s, new Vector2(8, 40) * s, i * 7, false);
                Mark(disc.transform, main, new Vector2(0, 12) * s, new Vector2(90, 65) * s);
            }
            else if (key == "fish" || key == "tallfish" || key == "longfish" || key == "puffer" || key == "shark" || key == "hammer" || key == "ray" || key == "angler")
            {
                Mark(disc.transform, accent, new Vector2(-38, 0) * s, new Vector2(38, 38) * s, 45, false);
                Mark(disc.transform, accent, new Vector2(0, 26) * s, new Vector2(35, 27) * s, 35);
                Mark(disc.transform, main, new Vector2(5, 0) * s, new Vector2(90, key == "tallfish" || key == "puffer" ? 75 : 56) * s);
                Mark(disc.transform, accent, new Vector2(0, -8) * s, new Vector2(24, 18) * s, -25);
                Mark(disc.transform, Ink, new Vector2(31, 7) * s, Vector2.one * 8 * s);
            }
            else if (key.StartsWith("coral") || key == "seaweed" || key == "kelp" || key == "plant" || key == "moss" || key == "marimo")
            {
                if (key == "marimo" || key == "moss" || key == "coral_brain")
                {
                    Mark(disc.transform, main, new Vector2(0, -12) * s, new Vector2(78, 65) * s);
                    for (int i = -1; i <= 1; i++) Mark(disc.transform, accent, new Vector2(i * 18, 0) * s, new Vector2(10, 28) * s, i * 20);
                }
                else
                {
                    Mark(disc.transform, main, new Vector2(0, -10) * s, new Vector2(15, 75) * s, 0, false);
                    for (int i = -1; i <= 1; i += 2)
                    {
                        Mark(disc.transform, main, new Vector2(i * 22, 0) * s, new Vector2(15, 60) * s, -i * 36, false);
                        Mark(disc.transform, accent, new Vector2(i * 27, 17) * s, new Vector2(22, 34) * s, -i * 35);
                    }
                    Mark(disc.transform, accent, new Vector2(0, 28) * s, new Vector2(22, 28) * s);
                }
            }
            else if (key == "turtle")
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    Mark(disc.transform, accent, new Vector2(-12, side * 27) * s, new Vector2(34, 16) * s, side * 35);
                    Mark(disc.transform, accent, new Vector2(19, side * 27) * s, new Vector2(28, 15) * s, -side * 35);
                }
                Mark(disc.transform, accent, new Vector2(40, 0) * s, new Vector2(27, 25) * s);
                Mark(disc.transform, main, new Vector2(0, 0) * s, new Vector2(68, 60) * s);
                Mark(disc.transform, accent, new Vector2(0, 0) * s, new Vector2(35, 31) * s);
                Mark(disc.transform, Ink, new Vector2(46, 5) * s, Vector2.one * 6 * s);
            }
            else if (key == "stone" || key == "crystal")
            {
                Mark(disc.transform, main, new Vector2(0, -7) * s, new Vector2(77, 62) * s, key == "crystal" ? 45 : -12, key != "crystal");
                Mark(disc.transform, accent, new Vector2(-14, 10) * s, new Vector2(20, 29) * s, -35, key != "crystal");
            }
            else if (key.StartsWith("wood"))
            {
                Mark(disc.transform, main, new Vector2(0, -10) * s, new Vector2(78, 27) * s, 18, false);
                if (key == "wood_branch")
                {
                    Mark(disc.transform, main, new Vector2(-15, 12) * s, new Vector2(15, 48) * s, -35, false);
                    Mark(disc.transform, main, new Vector2(19, 13) * s, new Vector2(13, 43) * s, 32, false);
                }
                else Mark(disc.transform, accent, new Vector2(32, 1) * s, new Vector2(22, 24) * s);
            }
            else if (key == "clam" || key == "hermit")
            {
                Mark(disc.transform, main, new Vector2(0, 0) * s, new Vector2(78, 64) * s);
                for (int i = -2; i <= 2; i++) Mark(disc.transform, accent, new Vector2(i * 11, 2) * s, new Vector2(5, 46) * s, i * 12, false);
                Mark(disc.transform, main, new Vector2(0, -30) * s, new Vector2(44, 12) * s, 0, false);
            }
            else if (key == "shrimp" || key == "lobster")
            {
                // Side profile: tapered segmented tail, head and antennae; lobster adds claws.
                for (int i = 0; i < 4; i++)
                {
                    float x = -30 + i * 13;
                    Mark(disc.transform, i % 2 == 0 ? main : accent, new Vector2(x, -4 + i * 2) * s,
                        new Vector2(24 + i * 3, 19 + i * 4) * s, -12);
                }
                Mark(disc.transform, accent, new Vector2(-43, -9) * s, new Vector2(22, 18) * s, 35, false);
                Mark(disc.transform, main, new Vector2(25, 6) * s, new Vector2(32, 31) * s);
                Mark(disc.transform, Ink, new Vector2(33, 12) * s, Vector2.one * 6 * s);
                Mark(disc.transform, accent, new Vector2(37, 29) * s, new Vector2(5, 35) * s, -35, false);
                Mark(disc.transform, accent, new Vector2(47, 24) * s, new Vector2(5, 28) * s, -55, false);
                for (int i = 0; i < 3; i++)
                    Mark(disc.transform, accent, new Vector2(-12 + i * 12, -24) * s, new Vector2(5, 20) * s, -35, false);
                if (key == "lobster")
                {
                    Mark(disc.transform, accent, new Vector2(31, -21) * s, new Vector2(30, 10) * s, 30, false);
                    Mark(disc.transform, main, new Vector2(44, -27) * s, new Vector2(24, 20) * s, -25);
                }
            }
            else if (key == "crab")
            {
                for (int i = -1; i <= 1; i += 2)
                {
                    Mark(disc.transform, main, new Vector2(i * 32, -14) * s, new Vector2(35, 8) * s, i * 30, false);
                    Mark(disc.transform, accent, new Vector2(i * 40, 15) * s, new Vector2(24, 28) * s, -i * 25);
                    Mark(disc.transform, Ink, new Vector2(i * 14, 16) * s, Vector2.one * 8 * s);
                }
                Mark(disc.transform, main, new Vector2(0, -7) * s, new Vector2(key == "shrimp" ? 48 : 65, 42) * s);
            }
            else if (key == "star" || key == "urchin")
            {
                for (int i = 0; i < (key == "star" ? 5 : 10); i++)
                {
                    float a = i * Mathf.PI * 2 / (key == "star" ? 5 : 10);
                    Mark(disc.transform, main, new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * 19 * s, new Vector2(key == "star" ? 20 : 8, 53) * s, -a * Mathf.Rad2Deg, false);
                }
                Mark(disc.transform, accent, Vector2.zero, Vector2.one * 32 * s);
            }
            else if (key == "lighthouse" || key == "chest" || key == "ship" || key == "cave")
            {
                if (key == "lighthouse")
                {
                    Mark(disc.transform, main, new Vector2(0, -3) * s, new Vector2(30, 66) * s, 0, false);
                    Mark(disc.transform, accent, new Vector2(0, 24) * s, new Vector2(43, 14) * s, 0, false);
                    Mark(disc.transform, Ivory, new Vector2(0, 3) * s, new Vector2(30, 10) * s, 0, false);
                }
                else if (key == "ship")
                {
                    Mark(disc.transform, main, new Vector2(0, -22) * s, new Vector2(78, 25) * s, 0, false);
                    Mark(disc.transform, accent, new Vector2(3, 15) * s, new Vector2(5, 67) * s, 0, false);
                    Mark(disc.transform, Ivory, new Vector2(-15, 16) * s, new Vector2(28, 32) * s, 15, false);
                }
                else
                {
                    Mark(disc.transform, main, new Vector2(0, -8) * s, new Vector2(80, 58) * s, 0, key == "cave");
                    Mark(disc.transform, key == "cave" ? Ink : accent, new Vector2(0, -14) * s, new Vector2(key == "cave" ? 34 : 70, 25) * s, 0, key == "cave");
                    if (key == "chest") Mark(disc.transform, Ivory, new Vector2(0, -10) * s, new Vector2(11, 13) * s, 0, false);
                }
            }
            else
            {
                Mark(disc.transform, main, Vector2.zero, new Vector2(72, 58) * s);
                Mark(disc.transform, accent, new Vector2(-14, 10) * s, new Vector2(20, 20) * s);
            }
            return disc;
        }

        public static string LocalDate(string isoUtc)
        {
            if (!DateTime.TryParse(isoUtc, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var utc)) return isoUtc;
            return utc.ToLocalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        static readonly string[] Weekdays = { "일", "월", "화", "수", "목", "금", "토" };
        public static string KoreanDate(DateTime d) => $"{d.Year}년 {d.Month}월 {d.Day}일 {Weekdays[(int)d.DayOfWeek]}요일";

        public static bool PointerOverUI()
        {
            var es = EventSystem.current;
            if (!es) return false;
            if (UnityEngine.Input.touchCount > 0) return es.IsPointerOverGameObject(UnityEngine.Input.GetTouch(0).fingerId);
            return es.IsPointerOverGameObject();
        }
    }

    public sealed class SafeArea : MonoBehaviour
    {
        Rect last;

        void Update()
        {
            var s = Screen.safeArea;
            if (s == last || Screen.width == 0) return;
            last = s;
            var r = (RectTransform)transform;
            r.anchorMin = new Vector2(s.xMin / Screen.width, s.yMin / Screen.height);
            r.anchorMax = new Vector2(s.xMax / Screen.width, s.yMax / Screen.height);
            r.offsetMin = r.offsetMax = Vector2.zero;
        }
    }

    // Tiny synthesized sounds so the prototype needs no audio assets. shortcut: replace with recorded SFX.
    public static class Sfx
    {
        public static bool Enabled = true;
        static AudioSource source;
        static AudioClip pop, click;

        static AudioSource Source
        {
            get
            {
                if (source) return source;
                var go = new GameObject("Sfx");
                UnityEngine.Object.DontDestroyOnLoad(go);
                return source = go.AddComponent<AudioSource>();
            }
        }

        public static void Pop(float pitch)
        {
            if (!Enabled) return;
            if (!pop) pop = Tone("pop", 0.14f, 520f, 1250f);
            Source.pitch = pitch;
            Source.PlayOneShot(pop, 0.45f);
        }

        public static void Click()
        {
            if (!Enabled) return;
            if (!click) click = Tone("click", 0.05f, 900f, 650f);
            Source.pitch = 1f;
            Source.PlayOneShot(click, 0.2f);
        }

        static AudioClip Tone(string name, float seconds, float from, float to)
        {
            const int rate = 44100;
            int n = (int)(rate * seconds);
            var data = new float[n];
            double phase = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                phase += 2 * Math.PI * Mathf.Lerp(from, to, Mathf.Sqrt(t)) / rate;
                float envelope = Mathf.Min(1f, t * 40f) * Mathf.Pow(1f - t, 2.5f);
                data[i] = (float)Math.Sin(phase) * envelope * 0.6f;
            }
            var clip = AudioClip.Create(name, n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }

    // Soft light dots for the reward reveal, drawn in UI space.
    public sealed class UiBurst : MonoBehaviour
    {
        struct Dot
        {
            public RectTransform rt;
            public Image img;
            public Vector2 from, to;
            public float start, duration, spin, size;
            public Color color;
        }

        readonly List<Dot> dots = new List<Dot>();

        public void Emit(Vector2 from, Vector2 to, float duration, Color color, float size, float spin = 0, float delay = 0)
        {
            var img = UIKit.Img(transform, color, size > 20 ? UIKit.Glow : UIKit.Circle, "Dot");
            img.raycastTarget = false;
            var rt = img.RT();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = from;
            dots.Add(new Dot { rt = rt, img = img, from = from, to = to, start = Time.time + delay, duration = duration, spin = spin, size = size, color = color });
        }

        public void Ring(Vector2 at, float radius, int count, float duration, IList<Color> colors, float size, float spin = 0)
        {
            for (int i = 0; i < count; i++)
            {
                float a = i * Mathf.PI * 2 / count + UnityEngine.Random.value * 0.3f;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Emit(at, at + dir * radius * UnityEngine.Random.Range(0.6f, 1f), duration * UnityEngine.Random.Range(0.8f, 1.1f),
                    colors[i % colors.Count], size * UnityEngine.Random.Range(0.6f, 1.2f), spin);
            }
        }

        public void Clear()
        {
            foreach (var d in dots) if (d.rt) Destroy(d.rt.gameObject);
            dots.Clear();
        }

        void Update()
        {
            for (int i = dots.Count - 1; i >= 0; i--)
            {
                var d = dots[i];
                float t = (Time.time - d.start) / d.duration;
                if (t < 0) { d.img.enabled = false; continue; }
                d.img.enabled = true;
                if (t >= 1)
                {
                    Destroy(d.rt.gameObject);
                    dots.RemoveAt(i);
                    continue;
                }
                float ease = 1 - Mathf.Pow(1 - t, 3);
                var offset = (d.to - d.from) * ease;
                if (d.spin != 0) offset = Quaternion.Euler(0, 0, d.spin * t) * offset;
                d.rt.anchoredPosition = d.from + offset;
                d.rt.sizeDelta = Vector2.one * d.size * (1 - 0.5f * t);
                var c = d.color;
                c.a *= 1 - t * t;
                d.img.color = c;
            }
        }
    }
}
