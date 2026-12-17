using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Minimal touch-friendly uGUI builder (no prefabs/YAML needed). Dark theme.</summary>
public sealed class UiKit
{
    public readonly Font Font;
    public static readonly Color Bg = new Color(0.055f, 0.063f, 0.078f);
    public static readonly Color Panel = new Color(0.115f, 0.128f, 0.158f);
    public static readonly Color PanelHi = new Color(0.17f, 0.19f, 0.235f);
    public static readonly Color Accent = new Color(0.22f, 0.58f, 1f);
    public static readonly Color Good = new Color(0.16f, 0.72f, 0.42f);
    public static readonly Color Muted = new Color(0.62f, 0.67f, 0.76f);
    public static readonly Color TextCol = new Color(0.93f, 0.95f, 0.98f);

    public UiKit(Font f) { Font = f; }

    public static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }
    public static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
    public static Image Img(RectTransform r, Color c, bool raycast = true) { var i = r.gameObject.AddComponent<Image>(); i.color = c; i.raycastTarget = raycast; return i; }
    public static LayoutElement Le(RectTransform r, float minH = -1, float prefW = -1, float flexW = -1, float minW = -1)
    {
        var le = r.gameObject.GetComponent<LayoutElement>() ?? r.gameObject.AddComponent<LayoutElement>();
        if (minH >= 0) { le.minHeight = minH; le.preferredHeight = minH; }
        if (prefW >= 0) le.preferredWidth = prefW;
        if (minW >= 0) le.minWidth = minW;
        if (flexW >= 0) le.flexibleWidth = flexW;
        return le;
    }

    public Text Label(RectTransform parent, string text, int size, TextAnchor anchor, Color col)
    {
        var r = NewRect("Text", parent);
        var t = r.gameObject.AddComponent<Text>();
        t.font = Font; t.fontSize = size; t.alignment = anchor; t.color = col; t.text = text;
        t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false;
        return t;
    }

    public Button Button(RectTransform parent, string text, int size, Color bg, Action onClick, float minH = 96)
    {
        var r = NewRect("Button", parent);
        var img = Img(r, bg);
        var b = r.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        var cb = b.colors; cb.highlightedColor = Color.white * 1.1f; cb.pressedColor = new Color(0.75f, 0.75f, 0.75f); b.colors = cb;
        var t = Label(r, text, size, TextAnchor.MiddleCenter, TextCol); Stretch(t.rectTransform);
        Le(r, minH);
        if (onClick != null) b.onClick.AddListener(() => onClick());
        return b;
    }

    public Slider Slider(RectTransform parent, float min, float max, bool whole, float value)
    {
        var root = NewRect("Slider", parent);
        var bg = NewRect("Background", root); bg.anchorMin = new Vector2(0, 0.35f); bg.anchorMax = new Vector2(1, 0.65f); bg.offsetMin = bg.offsetMax = Vector2.zero;
        Img(bg, new Color(0.25f, 0.28f, 0.34f));
        var fillArea = NewRect("Fill Area", root); fillArea.anchorMin = new Vector2(0, 0.35f); fillArea.anchorMax = new Vector2(1, 0.65f);
        fillArea.offsetMin = new Vector2(10, 0); fillArea.offsetMax = new Vector2(-30, 0);
        var fill = NewRect("Fill", fillArea); fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(0, 1); fill.sizeDelta = new Vector2(10, 0);
        Img(fill, Accent);
        var handleArea = NewRect("Handle Slide Area", root); Stretch(handleArea); handleArea.offsetMin = new Vector2(30, 0); handleArea.offsetMax = new Vector2(-30, 0);
        var handle = NewRect("Handle", handleArea); handle.anchorMin = Vector2.zero; handle.anchorMax = new Vector2(0, 1); handle.sizeDelta = new Vector2(60, 0);
        var hImg = Img(handle, Color.white);
        var s = root.gameObject.AddComponent<Slider>();
        s.fillRect = fill; s.handleRect = handle; s.targetGraphic = hImg; s.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
        s.minValue = min; s.maxValue = max; s.wholeNumbers = whole; s.SetValueWithoutNotify(value);
        return s;
    }
}
