using System;
using System.Globalization;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.Text.SeStringHandling;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace ExactCooldowns;

public sealed class NativeCooldownModifier : IDisposable
{
    private static readonly string[] HotbarAddonNames =
    [
        "_ActionBar",
        "_ActionBar01",
        "_ActionBar02",
        "_ActionBar03",
        "_ActionBar04",
        "_ActionBar05",
        "_ActionBar06",
        "_ActionBar07",
        "_ActionBar08",
        "_ActionBar09",
    ];

    private readonly Configuration config;

    public NativeCooldownModifier(Configuration config)
    {
        this.config = config;
        Plugin.AddonLifecycle.RegisterListener(AddonEvent.PostUpdate, HotbarAddonNames, OnHotbarPostUpdate);
    }

    public void Dispose()
    {
        Plugin.AddonLifecycle.UnregisterListener(AddonEvent.PostUpdate, HotbarAddonNames, OnHotbarPostUpdate);
    }

    private unsafe void OnHotbarPostUpdate(AddonEvent type, AddonArgs args)
    {
        if (!Plugin.ClientState.IsLoggedIn ||
            Plugin.Condition[ConditionFlag.BetweenAreas] ||
            Plugin.Condition[ConditionFlag.BetweenAreas51] ||
            Plugin.Condition[ConditionFlag.OccupiedInCutSceneEvent])
            return;

        var actionBar = (AddonActionBarBase*)args.Addon.Address;
        if (actionBar == null || !actionBar->AtkUnitBase.IsVisible || actionBar->AtkUnitBase.Alpha == 0)
            return;

        var actionManager = ActionManager.Instance();
        var hotbarModule = RaptureHotbarModule.Instance();
        if (actionManager == null || hotbarModule == null)
            return;

        var hotbarId = actionBar->RaptureHotbarId;
        var slots = actionBar->ActionBarSlotVector;
        var format = config.TwoDecimalPlaces ? "0.00" : "0.0";
        var count = Math.Min(slots.Count, 12);

        for (var slotIdx = 0; slotIdx < count; slotIdx++)
        {
            var dragDrop = slots[slotIdx].ComponentDragDrop;
            if (dragDrop == null)
                continue;

            var slot = hotbarModule->GetSlotById(hotbarId, (uint)slotIdx);
            if (slot == null || slot->CommandId == 0)
                continue;

            if (!TryGetRemainingCooldown(actionManager, slot, out var remaining))
                continue;

            if (config.UseDecimalThreshold && remaining >= config.DecimalThresholdSeconds)
                continue;

            var textNode = FindCooldownTextNode(&dragDrop->AtkComponentBase.UldManager, remaining);
            if (textNode == null)
                continue;

            var formatted = remaining.ToString(format, CultureInfo.InvariantCulture);
            textNode->SetText(formatted);
        }
    }

    private static unsafe AtkTextNode* FindCooldownTextNode(AtkUldManager* uld, float remaining)
    {
        if (uld == null)
            return null;

        var floorStr = ((int)MathF.Floor(remaining)).ToString(CultureInfo.InvariantCulture);
        var ceilStr = ((int)MathF.Ceiling(remaining)).ToString(CultureInfo.InvariantCulture);
        var minStr = remaining >= 60f ? $"{(int)MathF.Ceiling(remaining / 60f)}m" : null;

        for (var i = 0; i < uld->NodeListCount; i++)
        {
            var found = SearchRecursive(uld->NodeList[i], floorStr, ceilStr, minStr);
            if (found != null)
                return found;
        }

        return null;
    }

    private static unsafe AtkTextNode* SearchRecursive(
        AtkResNode* node,
        string floorStr,
        string ceilStr,
        string? minStr)
    {
        if (node == null || !node->IsVisible())
            return null;

        var textNode = node->GetAsAtkTextNode();
        if (textNode != null)
        {
            var current = SeString.Parse(textNode->NodeText.AsSpan()).TextValue.Trim();

            if (current == floorStr ||
                current == ceilStr ||
                (minStr != null && current == minStr) ||
                current.StartsWith(floorStr + ".", StringComparison.Ordinal) ||
                current.StartsWith(ceilStr + ".", StringComparison.Ordinal))
            {
                return textNode;
            }

            return null;
        }

        var compNode = node->GetAsAtkComponentNode();
        if (compNode != null && compNode->Component != null)
        {
            var uld = compNode->Component->UldManager;
            for (var i = 0; i < uld.NodeListCount; i++)
            {
                var found = SearchRecursive(uld.NodeList[i], floorStr, ceilStr, minStr);
                if (found != null)
                    return found;
            }
        }

        return null;
    }

    private static unsafe bool TryGetRemainingCooldown(
        ActionManager* actionManager,
        RaptureHotbarModule.HotbarSlot* slot,
        out float remaining)
    {
        remaining = 0f;

        ActionType actionType;
        uint actionId;

        switch (slot->CommandType)
        {
            case RaptureHotbarModule.HotbarSlotType.Action:
                actionType = ActionType.Action;
                actionId = actionManager->GetAdjustedActionId(slot->CommandId);
                break;

            case RaptureHotbarModule.HotbarSlotType.GeneralAction:
                actionType = ActionType.GeneralAction;
                actionId = slot->CommandId;
                break;

            case RaptureHotbarModule.HotbarSlotType.Item:
                actionType = ActionType.Item;
                actionId = slot->CommandId % 1_000_000;
                break;

            default:
                return false;
        }

        var recastGroup = actionManager->GetRecastGroup((int)actionType, actionId);
        if (recastGroup < 0)
            return false;

        var detail = actionManager->GetRecastGroupDetail(recastGroup);
        if (detail == null || !detail->IsActive)
            return false;

        var totalRemaining = detail->Total - detail->Elapsed;
        if (totalRemaining <= 0.01f)
            return false;

        var maxCharges = actionType == ActionType.Action
            ? ActionManager.GetMaxCharges(actionId, 0)
            : (ushort)1;

        if (maxCharges > 1)
        {
            var singleRecast = ActionManager.GetAdjustedRecastTime(actionType, actionId) / 1000f;
            if (singleRecast <= 0f)
                return false;

            remaining = totalRemaining % singleRecast;
            if (remaining <= 0.001f)
                remaining = singleRecast;
        }
        else
        {
            remaining = totalRemaining;
        }

        return remaining > 0.01f;
    }
}