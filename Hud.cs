// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Fusion;
using Il2CppInterop.Runtime;
using Obj = UnityEngine.Object;

using TMPro;
using UnityEngine.UI;

namespace Midnight.Combat;

public sealed partial class Plugin
{
    static GameObject hud;
    static readonly List<(TextMeshProUGUI Label, RectTransform Bar, RectTransform Panel)> rows = new();
    static uint personalPet;
    static Vector2 playerPosition;
    static readonly List<Graphic> hiddenHealth = new();

    static void RestoreHealth()
    {
        foreach (var graphic in hiddenHealth)
            if (graphic) graphic.enabled = true;
        hiddenHealth.Clear();
    }

    static void HideHealth(Graphic graphic)
    {
        if (!graphic || !graphic.enabled) return;
        if (!hiddenHealth.Contains(graphic)) hiddenHealth.Add(graphic);
        graphic.enabled = false;
    }
    static uint aidTarget;
    static float nextHud;

    static void ResetHud()
    {
        RestoreHealth();
        if (hud) Obj.Destroy(hud);
        rows.Clear();
        ResetRescuePrompt();
        labels.Clear();
        personalPet = 0;
        playerPosition = default;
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

    static void IdentifyPersonalPet()
    {
        if (!Live(local)) return;
        uint assigned = 0;
        foreach (var pair in animals)
        {
            if (pair.Value.Object.InputAuthority != runner.LocalPlayer) continue;
            if (assigned != 0) { personalPet = 0; return; }
            assigned = pair.Key;
        }
        if (assigned == 0)
        {
            uint named = OwnPet();
            if (animals.TryGetValue(named, out var pet) && !pet.Object.InputAuthority.IsRealPlayer)
                assigned = named;
        }
        if (assigned != 0 || animals.ContainsKey(personalPet) || !display.ContainsKey(personalPet))
            personalPet = assigned;
    }

    static Vector2 HealthPosition(bool pet)
    {
        // Project the stock bar into our overlay so changes to UI scale and
        // aspect ratio do not detach the pet from the player's health.
        if (Live(local) && local.healthBar)
        {
            var bar = local.healthBar.rectTransform;
            var canvas = bar.GetComponentInParent<Canvas>(true);
            var camera = !canvas || canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay
                ? null : canvas.rootCanvas.worldCamera;
            var center = bar.TransformPoint(new Vector3(bar.rect.center.x, bar.rect.center.y, 0));
            var screen = RectTransformUtility.WorldToScreenPoint(camera, center);
            var area = hud.GetComponent<RectTransform>().rect;
            float scale = hud.GetComponent<Canvas>().scaleFactor;
            playerPosition = new Vector2(Mathf.Clamp(screen.x / scale - 153, 4, area.width - 310),
                HealthTop(screen.y / scale, area.height));
        }
        return pet ? playerPosition + new Vector2(0, PetOffset) : playerPosition;
    }

    const float PetOffset = 42;
    static float HealthTop(float centerY, float height) =>
        Math.Clamp(centerY - height + 19, 42 - height, -4 - PetOffset);

    static void Row(int index, string caption, float ratio, bool pet, int slot)
    {
        if (!hud)
        {
            rows.Clear();
            hud = new GameObject("CombatMod.HUD", Il2CppType.Of<RectTransform>());
            var canvas = hud.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30000;
            var scaler = hud.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        }
        if (index == rows.Count)
        {
            var panel = Rect(hud.transform, 0, 0, 306, 38);
            var bg = panel.gameObject.AddComponent<Image>();
            bg.color = new Color(.04f, .08f, .09f, .85f);
            bg.raycastTarget = false;
            var line = Rect(panel, 0, -34, 306, 4);
            line.gameObject.AddComponent<Image>().raycastTarget = false;
            var label = Rect(panel, 6, 0, 294, 34).gameObject.AddComponent<TextMeshProUGUI>();
            label.fontSize = 16;
            label.richText = false;
            label.parseCtrlCharacters = false;
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMin = 10;
            label.fontSizeMax = 16;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
            rows.Add((label, line, panel));
        }
        var row = rows[index];
        var position = slot < 0 ? HealthPosition(pet) : new Vector2(18, -175 - 42 * slot);
        if (slot >= 0 && index > slot && playerPosition.x < 328)
        {
            // Leave space if the stock health HUD extends into the sidebar.
            if (slot > 0) position.y = rows[index - 1].Panel.anchoredPosition.y - 42;
            if (position.y < playerPosition.y + 84 && position.y > playerPosition.y - 42)
                position.y = playerPosition.y - 42;
        }
        row.Panel.anchoredPosition = position;
        if (slot < 0 && !pet && Live(local))
        {
            HideHealth(local.healthBar);
            HideHealth(local.healthBarIndicator);
            HideHealth(local.healthText);
        }
        row.Panel.gameObject.SetActive(true);
        var languageFont = JSONAccess.Instance.languageFonts[SaveManager.CurrentLanguageInt];
        if (row.Label.font != languageFont) row.Label.font = languageFont;
        if (row.Label.text != caption) row.Label.text = caption;
        row.Bar.sizeDelta = new Vector2(306 * Mathf.Clamp01(ratio), 4);
        row.Bar.GetComponent<Image>().color = pet ? new Color(.4f, .9f, .74f) : new Color(1, .4f, .27f);
    }

    static InteractManager promptOwner;
    static GameObject prompt, hold;
    static TextMeshProUGUI captionText;
    static Image progressImage;
    static float holdStarted;

    static void ResetRescuePrompt()
    {
        if (hold) Obj.Destroy(hold);
        if (progressImage) Obj.Destroy(progressImage.gameObject);
        if (captionText) Obj.Destroy(captionText.gameObject);
        if (prompt) Obj.Destroy(prompt);
        promptOwner = null;
    }

    // Resolve the exact child in the copied widget, including inactive elements.
    // Some controls (such as the radial fill) have a separate UI parent.
    static GameObject CopyControl(GameObject source)
    {
        var root = promptOwner.promptObj.transform;
        if (!source.transform.IsChildOf(root))
            return Obj.Instantiate(source, source.transform.parent, false);
        var path = new Stack<int>();
        for (var node = source.transform; node != root; node = node.parent)
            path.Push(node.GetSiblingIndex());
        var copy = prompt.transform;
        while (path.Count > 0) copy = copy.GetChild(path.Pop());
        return copy.gameObject;
    }

    static bool ShowRescuePrompt(uint nearby)
    {
        var manager = nearby != 0 && Live(local) ? local.interactMan : null;
        if (!manager || !manager.promptObj || !manager.promptText || !manager.holdText ||
            !manager.completingTaskFillAmount || !JSONAccess.Instance || Cursor.visible || !manager.checkForInteractables || manager.curInteractable ||
            manager.promptObj.activeInHierarchy || manager.completingTaskFillAmount.gameObject.activeInHierarchy)
        {
            if (prompt) prompt.SetActive(false);
            if (hold) hold.SetActive(false);
            if (captionText) captionText.gameObject.SetActive(false);
            if (progressImage) progressImage.gameObject.SetActive(false);
            return false;
        }
        if (manager != promptOwner || !prompt || !captionText || !hold || !progressImage)
        {
            ResetRescuePrompt();
            promptOwner = manager;
            prompt = Obj.Instantiate(manager.promptObj, manager.promptObj.transform.parent, false);
            captionText = CopyControl(manager.promptText.gameObject).GetComponent<TextMeshProUGUI>();
            hold = CopyControl(manager.holdText);
            progressImage = CopyControl(manager.completingTaskFillAmount.gameObject).GetComponent<Image>();
        }
        captionText.font = JSONAccess.Instance.languageFonts[SaveManager.CurrentLanguageInt];
        captionText.text = L("help") + "  <noparse>" + animals[nearby].petName + "</noparse>";
        prompt.SetActive(true);
        captionText.gameObject.SetActive(true);
        hold.SetActive(true);
        bool pressed = Input.GetKey(manager.ConvertStringToKeyCode(PlayerPrefs.GetString("Keybind7")));
        if (!pressed || aidTarget != nearby) holdStarted = Time.time;
        progressImage.fillAmount = Mathf.Clamp01((Time.time - holdStarted) / RescueSeconds);
        progressImage.gameObject.SetActive(pressed);
        return pressed;
    }

    // Keep only identity between scans. Each displayed value comes from the
    // current host snapshot, which also contains non-HUD monster health.
    static readonly Dictionary<uint, (string Name, bool Pet)> labels = new();

    static void UpdateHud()
    {
        if (Time.unscaledTime < nextHud) return;
        nextHud = Time.unscaledTime + .08f;
        int count = 0;
        uint previous = aidTarget;
        uint self = IdOf(local);
        foreach (var id in labels.Keys)
            if (!display.ContainsKey(id)) labels.Remove(id);
        foreach (var x in players)
            if (display.ContainsKey(x.Key) && Live(x.Value)) labels[x.Key] = (x.Value.playerName, false);
        foreach (var x in animals)
        {
            if (!display.ContainsKey(x.Key) || !Live(x.Value)) continue;
            string name = x.Value.petName;
            if (labels.TryGetValue(x.Key, out var prior) && prior.Pet && prior.Name != name)
            {
                var plate = x.Value.petNameText;
                Trace($"Pet HUD name changed id={x.Key} matchesPlate={plate && plate.text == name}");
            }
            labels[x.Key] = (name, true);
        }

        uint nearby = 0;
        if (Live(local) && !local.paused && !local.downed && !local.dead)
        {
            float nearest = 2.5f;
            foreach (var x in animals)
            {
                if (!display.TryGetValue(x.Key, out var life) || !life.PetDown || !Live(x.Value)) continue;
                float d = Vector3.Distance(x.Value.transform.position, local.transform.position);
                if (d >= nearest || !CanHelp(local, x.Value)) continue;
                nearest = d;
                nearby = x.Key;
            }
        }
        try { aidTarget = ShowRescuePrompt(nearby) ? nearby : 0; }
        catch (Exception ex) { aidTarget = 0; ResetRescuePrompt(); Warn(ex); }

        if (!labels.ContainsKey(self)) RestoreHealth();
        int left = 0;
        foreach (var id in labels.Keys.OrderBy(id => id == self ? 0 : id == personalPet ? 1 : labels[id].Pet ? 3 : 2).ThenBy(id => id))
        {
            var label = labels[id];
            bool mine = label.Pet && id == personalPet;
            if (label.Pet && !mine && (!Live(local) || !animals.TryGetValue(id, out var pet) ||
                !Live(pet) || Vector3.Distance(local.transform.position, pet.transform.position) > 8f)) continue;
            var life = display[id];
            string info = Mathf.CeilToInt(life.Hp) + " / " + Mathf.CeilToInt(life.Max);
            if (life.Hp <= 0 && !life.PetDown) info = L("out");
            else if (!label.Pet || life.PetDown)
                info = L("down") + (life.Hp > 0 ? "  " + info : "");
            int slot = id == self || mine ? -1 : left++;
            Row(count++, label.Name + "    " + info, life.Hp / life.Max, label.Pet, slot);
        }
        if (hud)
            for (int i = count; i < rows.Count; i++) rows[i].Panel.gameObject.SetActive(false);
        if (previous != aidTarget) nextMessage = 0;
    }
}
