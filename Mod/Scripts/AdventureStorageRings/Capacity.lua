-- Adventure Storage Rings: capacity rules.
--
-- This module is deliberately independent of ACS game classes. Runtime
-- patches should call GetBonusSlots(finalRingTier) after resolving the
-- equipped ring for the specific character.
--
-- Formula: y = 2 * 32 ^ ((tier - 1) / 11)
-- Rounding: nearest integer, with .5 rounded upward.

AdventureStorageRings = AdventureStorageRings or {}

local ASRCapacity = {}

ASRCapacity.VanillaAdventureSlots = 6
ASRCapacity.MinTier = 1
ASRCapacity.MaxTier = 12

local function isInteger(value)
    return type(value) == "number" and value == math.floor(value)
end

function ASRCapacity.GetBonusSlots(finalRingTier)
    if not isInteger(finalRingTier) then
        return nil
    end

    if finalRingTier < ASRCapacity.MinTier or finalRingTier > ASRCapacity.MaxTier then
        return nil
    end

    local rawSlots = 2 * (32 ^ ((finalRingTier - 1) / 11))
    return math.floor(rawSlots + 0.5)
end

function ASRCapacity.GetTotalSlots(finalRingTier, vanillaSlots)
    local bonusSlots = ASRCapacity.GetBonusSlots(finalRingTier)
    if bonusSlots == nil then
        return nil
    end

    local baseSlots = vanillaSlots
    if baseSlots == nil then
        baseSlots = ASRCapacity.VanillaAdventureSlots
    end

    if not isInteger(baseSlots) or baseSlots < 0 then
        return nil
    end

    return baseSlots + bonusSlots
end

function ASRCapacity.GetBonusSlotsByTier()
    local result = {}
    local tier = ASRCapacity.MinTier
    while tier <= ASRCapacity.MaxTier do
        result[tier] = ASRCapacity.GetBonusSlots(tier)
        tier = tier + 1
    end
    return result
end

AdventureStorageRings.Capacity = ASRCapacity
