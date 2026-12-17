// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Fusion;
using Il2CppInterop.Runtime;
using Obj = UnityEngine.Object;

using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Midnight.Combat;

public sealed partial class Plugin
{
    static GameObject hud;
    static Font font;
    static readonly List<(Text Label, RectTransform Bar)> rows = new();
    static uint aidTarget;
    static float nextHud;

    static void ResetHud()
    {
        if (hud) Obj.Destroy(hud);
        if (font) Obj.Destroy(font);
        rows.Clear();
        aidTarget = 0;
        nextHud = 0;
    }

    static RectTransform Rect(Transform parent, float x, float y, float width, float height)
    {
        var rect = new GameObject("Combat", Il2CppType.Of<RectTransform>()).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.pivot = rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    static void Row(int index, string caption, float ratio, bool pet)
    {
        if (!hud)
        {
            rows.Clear();
            hud = new GameObject("CombatMod.HUD", Il2CppType.Of<RectTransform>());
            var canvas = hud.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 120;
            var scaler = hud.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            font = Obj.Instantiate(Resources.GetBuiltinResource(Il2CppType.Of<Font>(), "LegacyRuntime.ttf").Cast<Font>());
            font.fontNames = new[] { "Microsoft YaHei UI", "Microsoft JhengHei UI", "Yu Gothic UI", "Segoe UI", "Arial" };
        }
        if (index == rows.Count)
        {
            var panel = Rect(hud.transform, 18, -175 - 42 * index, 306, 38);
            var bg = panel.gameObject.AddComponent<Image>();
            bg.color = new Color(.04f, .08f, .09f, .85f);
            bg.raycastTarget = false;
            var line = Rect(panel, 0, -34, 306, 4);
            line.gameObject.AddComponent<Image>().raycastTarget = false;
            var label = Rect(panel, 6, 0, 294, 34).gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = 16;
            label.supportRichText = false;
            label.alignment = TextAnchor.MiddleCenter;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 10;
            label.resizeTextMaxSize = 16;
            label.raycastTarget = false;
            rows.Add((label, line));
        }
        var row = rows[index];
        row.Label.transform.parent.gameObject.SetActive(true);
        row.Label.text = caption;
        row.Bar.sizeDelta = new Vector2(306 * Mathf.Clamp01(ratio), 4);
        row.Bar.GetComponent<Image>().color = pet ? new Color(.4f, .9f, .74f) : new Color(1, .4f, .27f);
    }

    static void UpdateHud()
    {
        if (Time.time < nextHud) return;
        nextHud = Time.time + .08f;
        int count = 0;
        uint previous = aidTarget;
        aidTarget = 0;
        if (Live(local) && !local.paused)
        {
            foreach (var x in players)
            {
                if (!Live(x.Value) || !x.Value.downed || !display.TryGetValue(x.Key, out var life)) continue;
                string info = life.Hp <= 0 ? L("out") : L("down") + "  " + Mathf.CeilToInt(life.Hp) + " / " + Mathf.CeilToInt(life.Max);
                Row(count++, x.Value.playerName + "    " + info, life.Hp / life.Max, false);
            }
            float nearest = 2.5f;
            foreach (var x in animals)
            {
                if (!Live(x.Value) || !display.TryGetValue(x.Key, out var life)) continue;
                float d = Vector3.Distance(x.Value.transform.position, local.transform.position);
                if (d > 8 && !life.PetDown && life.Hp > 0) continue;
                string info = Mathf.CeilToInt(life.Hp) + " / " + Mathf.CeilToInt(life.Max);
                if (life.PetDown)
                {
                    string health = life.Hp > 0 ? "  " + info : "";
                    info = L("down") + health;
                    if (d < nearest && CanHelp(local, x.Value))
                    {
                        info = L("help") + health;
                        if (!Cursor.visible && Keyboard.current != null && Keyboard.current.eKey.isPressed)
                        { nearest = d; aidTarget = x.Key; }
                    }
                }
                else if (life.Hp <= 0) info = L("out");
                Row(count++, x.Value.petName + "    " + info, life.Hp / life.Max, true);
            }
        }
        if (hud)
            for (int i = count; i < rows.Count; i++) rows[i].Label.transform.parent.gameObject.SetActive(false);
        if (previous != aidTarget) nextMessage = 0;
    }
}
