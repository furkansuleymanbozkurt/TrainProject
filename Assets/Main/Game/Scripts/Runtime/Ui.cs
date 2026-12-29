using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Game.Runtime
{
    /// <summary>Colours and building blocks shared by every screen.</summary>
    public static class Ui
    {
        public static readonly Color Panel = new Color(0.13f, 0.09f, 0.07f, 0.975f);
        public static readonly Color Row = new Color(0.21f, 0.15f, 0.11f, 1f);
        public static readonly Color Edge = new Color(0.72f, 0.52f, 0.24f, 0.75f);
        public static readonly Color Button = Palette.Hex(0x9C4A24);
        public static readonly Color Quiet = Palette.Hex(0x6B4D35);
        public static readonly Color Active = Palette.Hex(0xE0962E);
        public static readonly Color Good = Palette.Hex(0x4E8A4A);
        public static readonly Color Text = Palette.Hex(0xFFF1D8);
        public static readonly Color Muted = Palette.Hex(0xCDB596);
        public static readonly Color Gold = Palette.Hex(0xFFCF5C);
        public static readonly Color Bad = Palette.Hex(0xFF7C5E);
        public static readonly Color Profit = Palette.Hex(0x9BE38A);

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Box(string name, Transform parent, Color color, int radius = 14)
        {
            var rt = Rect(name, parent);
            var image = rt.gameObject.AddComponent<Image>();
            image.color = color;
            if (radius <= 0) return rt;
            image.sprite = Icons.Rounded(radius);
            image.type = Image.Type.Sliced;
            return rt;
        }

        /// <summary>Dark panel with a brass edge.</summary>
        public static RectTransform Card(string name, Transform parent, Color? color = null, int radius = 16)
        {
            var rt = Box(name, parent, color ?? Panel, radius);
            Frame(rt, Edge, radius, 2.5f);
            return rt;
        }

        public static Image Frame(RectTransform parent, Color color, int radius, float width)
        {
            var edge = Rect("Edge", parent);
            Stretch(edge);
            var image = edge.gameObject.AddComponent<Image>();
            image.sprite = Icons.Rounded(radius, width);
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = false;
            edge.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            return image;
        }

        public static Image Icon(Transform parent, string icon, Color? tint = null)
        {
            var rt = Rect("Icon " + icon, parent);
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = Icons.Get(icon);
            image.color = tint ?? Color.white;
            image.raycastTarget = false;
            image.preserveAspect = true;
            return image;
        }

        public static Text Label(Transform parent, string value, int size, TextAnchor align = TextAnchor.MiddleLeft, Color? color = null, bool bold = false, bool title = false)
        {
            var t = Rect("Text", parent).gameObject.AddComponent<Text>();
            var kit = VisualKit.Instance;
            t.font = title ? kit.titleFont : bold ? kit.boldFont : kit.bodyFont;
            t.text = value;
            t.fontSize = size;
            t.alignment = align;
            t.color = color ?? Text;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        public static void Shade(Graphic g, float distance = 2f)
        {
            var s = g.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0f, 0f, 0f, 0.65f);
            s.effectDistance = new Vector2(distance, -distance);
        }

        public static Button MakeButton(Transform parent, string label, int size, UnityAction onClick, out Text text, Color? color = null)
        {
            var rt = Box("Button " + label, parent, color ?? Button, 12);
            var button = rt.gameObject.AddComponent<Button>();
            var c = button.colors;
            c.highlightedColor = new Color(1f, 0.86f, 0.66f);
            c.pressedColor = new Color(0.72f, 0.66f, 0.6f);
            c.selectedColor = Color.white;
            c.disabledColor = new Color(0.62f, 0.6f, 0.58f, 0.5f);
            c.fadeDuration = 0.06f;
            button.colors = c;
            var nav = button.navigation;
            nav.mode = Navigation.Mode.None;
            button.navigation = nav;
            button.onClick.AddListener(onClick);
            text = Label(rt, label, size, TextAnchor.MiddleCenter, Text, true);
            Stretch(text.rectTransform, 6f, 2f);
            return button;
        }

        public static void Stretch(RectTransform rt, float x = 0f, float y = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(x, y);
            rt.offsetMax = new Vector2(-x, -y);
        }

        /// <summary>Fixed place: the same corner is used as anchor and pivot.</summary>
        public static T Put<T>(T item, Vector2 corner, float x, float y, float w, float h) where T : Component
        {
            var rt = (RectTransform)item.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = corner;
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
            return item;
        }

        public static readonly Vector2 TopLeft = new Vector2(0f, 1f), Top = new Vector2(0.5f, 1f), TopRight = new Vector2(1f, 1f);
        public static readonly Vector2 Left = new Vector2(0f, 0.5f), Center = new Vector2(0.5f, 0.5f), Right = new Vector2(1f, 0.5f);
        public static readonly Vector2 BottomLeft = new Vector2(0f, 0f), Bottom = new Vector2(0.5f, 0f), BottomRight = new Vector2(1f, 0f);

        /// <summary>Progress bar; returns the fill, whose right anchor is the value.</summary>
        public static RectTransform Bar(Transform parent, Color color, out RectTransform back)
        {
            back = Box("Bar", parent, new Color(0f, 0f, 0f, 0.5f), 5);
            var fill = Box("Fill", back, color, 5);
            Fill(fill, 0f);
            return fill;
        }

        public static void Fill(RectTransform fill, float value)
        {
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(Mathf.Clamp01(value), 1f);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
        }

        public static string Time(float seconds) => $"{(int)seconds / 60}:{(int)seconds % 60:00}";
    }

    /// <summary>Rewrites a label only when its number changed, so the HUD does not make garbage every frame.</summary>
    public struct Watched
    {
        private int _value;
        private bool _set;

        public bool Changed(int value)
        {
            if (_set && _value == value) return false;
            _value = value;
            _set = true;
            return true;
        }
    }
}
