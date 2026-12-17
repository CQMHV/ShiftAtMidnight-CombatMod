using System;
using Il2CppInterop.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

internal static class ResetButton
{
    // DescriptionLayout has finished measuring the row. Reserve its right edge
    // without moving the native dropdown, number field or scroll position.
    internal static void Add(GameObject row, string caption, Action reset)
    {
        var description = row.transform.Find("Description");
        if (!description || description.Find("CombatMod.Reset")) return;
        var text = description.GetComponent<TMP_Text>();
        var area = description.GetComponent<RectTransform>();
        float size = text.fontSize;
        float width = Math.Min(area.rect.width * 0.30f, size * 7);
        float gap = size * 0.5f;
        if (width <= 0) return;
        area.offsetMax -= new Vector2(width + gap, 0);
        text.fontSizeMax = size;
        text.fontSizeMin = size * 0.7f;
        text.enableAutoSizing = true;

        var root = Child(description, "CombatMod.Reset");
        root.anchorMin = root.anchorMax = new Vector2(1, 0.5f);
        root.pivot = new Vector2(0, 0.5f);
        root.sizeDelta = new Vector2(width, size * 1.35f);
        root.anchoredPosition = new Vector2(gap, 0);
        var image = root.gameObject.AddComponent<Image>();
        image.color = new Color(0.16f, 0.31f, 0.32f, 1);
        var button = root.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener((UnityAction)reset);

        var label = Child(root, "Label");
        label.anchorMin = Vector2.zero;
        label.anchorMax = Vector2.one;
        label.offsetMin = new Vector2(gap, 0);
        label.offsetMax = new Vector2(-gap, 0);
        var title = label.gameObject.AddComponent<TextMeshProUGUI>();
        title.font = text.font;
        title.color = Color.white;
        title.alignment = TextAlignmentOptions.Center;
        title.raycastTarget = false;
        title.fontSizeMax = size;
        title.fontSizeMin = size * 0.55f;
        title.enableAutoSizing = true;
        title.enableWordWrapping = false;
        title.text = caption;
    }

    static RectTransform Child(Transform parent, string name)
    {
        var rect = new GameObject(name, Il2CppType.Of<RectTransform>()).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }
}
