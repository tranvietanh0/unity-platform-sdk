using UnityEngine;
using UnityEngine.UIElements;

namespace VanhTran.PlatformSdk.Editor
{
    /// <summary>Look of the Build Window: neutral translucent cards that read on both Editor skins, one accent, three status colors.</summary>
    internal static class WindowStyle
    {
        public static readonly Color Accent = new Color(0.486f, 0.361f, 1f);
        public static readonly Color Good = new Color(0.247f, 0.725f, 0.314f);
        public static readonly Color Warn = new Color(0.824f, 0.6f, 0.133f);
        public static readonly Color Bad = new Color(0.973f, 0.318f, 0.286f);
        public static readonly Color Dim = new Color(0.6f, 0.6f, 0.6f);
        static readonly Color CardFill = new Color(0.5f, 0.5f, 0.5f, 0.1f);
        static readonly Color CardLine = new Color(0.5f, 0.5f, 0.5f, 0.25f);

        public static VisualElement Card(string title, out VisualElement headerRight)
        {
            var card = new VisualElement();
            Box(card.style, 12, 8);
            card.style.backgroundColor = CardFill;
            Border(card.style, CardLine, 1, 8);
            var header = Row();
            header.style.justifyContent = Justify.SpaceBetween;
            header.style.marginBottom = 6;
            var label = new Label(title);
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.fontSize = 14;
            headerRight = Row();
            header.Add(label);
            header.Add(headerRight);
            card.Add(header);
            return card;
        }

        public static VisualElement Row()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            return row;
        }

        public static Label Badge(string text, Color color)
        {
            var badge = new Label(text);
            badge.style.color = color;
            badge.style.backgroundColor = new Color(color.r, color.g, color.b, 0.16f);
            badge.style.unityFontStyleAndWeight = FontStyle.Bold;
            badge.style.paddingLeft = badge.style.paddingRight = 8;
            badge.style.paddingTop = badge.style.paddingBottom = 2;
            Border(badge.style, new Color(color.r, color.g, color.b, 0.5f), 1, 10);
            return badge;
        }

        public static Label Note(string text, Color color)
        {
            var note = new Label(text);
            note.style.color = color;
            note.style.whiteSpace = WhiteSpace.Normal;
            note.style.marginBottom = 2;
            return note;
        }

        public static Button Primary(string text, System.Action click)
        {
            var button = new Button(click) { text = text };
            button.style.backgroundColor = Accent;
            button.style.color = Color.white;
            button.style.unityFontStyleAndWeight = FontStyle.Bold;
            button.style.height = 28;
            button.style.paddingLeft = button.style.paddingRight = 14;
            Border(button.style, Accent, 0, 6);
            return button;
        }

        public static Button Secondary(string text, System.Action click)
        {
            var button = new Button(click) { text = text };
            button.style.height = 28;
            button.style.paddingLeft = button.style.paddingRight = 12;
            Border(button.style, CardLine, 1, 6);
            return button;
        }

        static void Box(IStyle style, float pad, float bottomMargin)
        {
            style.paddingTop = style.paddingBottom = style.paddingLeft = style.paddingRight = pad;
            style.marginBottom = bottomMargin;
        }

        static void Border(IStyle style, Color color, float width, float radius)
        {
            style.borderTopColor = style.borderBottomColor = style.borderLeftColor = style.borderRightColor = color;
            style.borderTopWidth = style.borderBottomWidth = style.borderLeftWidth = style.borderRightWidth = width;
            style.borderTopLeftRadius = style.borderTopRightRadius = style.borderBottomLeftRadius = style.borderBottomRightRadius = radius;
        }
    }
}
