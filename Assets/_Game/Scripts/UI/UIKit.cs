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

        public static T Pref<T>(this T c, float height = -1, float width = -1, float flex = -1) where T : Component
        {
            if (!c.TryGetComponent(out LayoutElement le)) le = c.gameObject.AddComponent<LayoutElement>();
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
            t.RT().Fill(8);
            if (label == "일기장" || label == "가방" || label == "도감" || label == "설정")
            {
                t.fontSize = 30;
                t.RT().Place(new Vector2(0, 0), new Vector2(1, 0.4f), new Vector2(4, 5), new Vector2(-4, 0));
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
            var art = Resources.Load<Texture2D>("UI/" + HudArt[label]);
            if (art)
            {
                var pic = Img(parent, Color.white, Sprite.Create(art, new Rect(0, 0, art.width, art.height), new Vector2(0.5f, 0.5f)), "HudIcon");
                pic.raycastTarget = false;
                pic.RT().At(new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(72, 72));
                return;
            }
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
        public static void SetColor(this Button b, Color c) => ((Image)b.targetGraphic).color = c;

        public static InputField Input(Transform parent, string placeholder, bool multiline, int limit, int size = 38)
        {
            var img = Img(parent, Color.white, null, "Input");
            var field = img.gameObject.AddComponent<InputField>();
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

        // A dimmed full-screen modal with a paper card, a title and a close button. Returns the card body.
        public static RectTransform Sheet(Transform parent, string title, Action onClose, out GameObject root, out Text titleText, out RectTransform card)
        {
            var dim = Img(parent, Shade, null, "Sheet:" + title);
            dim.sprite = null;
            dim.type = Image.Type.Simple;
            dim.RT().Fill();
            root = dim.gameObject;
            var cardImg = Img(dim.transform, Paper, null, "Card");
            var shadow = cardImg.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.25f, 0.19f, 0.14f, 0.22f);
            shadow.effectDistance = new Vector2(0, -12);
            card = cardImg.RT().Place(new Vector2(0.03f, 0.03f), new Vector2(0.97f, 0.96f));
            titleText = Label(card, title, 52, Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            titleText.RT().Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(48, -130), new Vector2(-220, -20));
            Button(card, "닫기", onClose, Line, 38).RT().At(new Vector2(1, 1), new Vector2(-28, -28), new Vector2(170, 92));
            return Rect(card, "Body").Place(Vector2.zero, Vector2.one, new Vector2(36, 32), new Vector2(-36, -150));
        }

        // Item icon: a soft disc in the item's main colour with an accent dot. shortcut: stands in for thumbnailKey art.
        public static void Icon(Transform parent, Color main, Color accent, float size, bool locked = false, string key = "fish")
        {
            var disc = Img(parent, locked ? new Color(0.55f, 0.52f, 0.50f) : Palette.Hex("#F3EEE3"), Circle, "Icon");
            disc.raycastTarget = false;
            disc.RT().At(new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(size, size));
            if (locked)
            {
                Label(disc.transform, "?", (int)(size * 0.5f), Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                return;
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

    public sealed class Joystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform knob;
        public float radius = 110f;
        public Vector2 Value { get; private set; }

        public void OnPointerDown(PointerEventData e) => OnDrag(e);

        public void OnDrag(PointerEventData e)
        {
            var rt = (RectTransform)transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out var p);
            var v = Vector2.ClampMagnitude(p - rt.rect.center, radius); // from the circle's centre: the pivot sits in a corner
            knob.anchoredPosition = v;
            Value = v / radius;
        }

        public void OnPointerUp(PointerEventData e)
        {
            knob.anchoredPosition = Vector2.zero;
            Value = Vector2.zero;
        }

        void OnDisable()
        {
            if (knob) knob.anchoredPosition = Vector2.zero;
            Value = Vector2.zero;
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
