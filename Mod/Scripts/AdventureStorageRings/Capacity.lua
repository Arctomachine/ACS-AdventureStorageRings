-- Adventure Storage Rings: ACS 1.268 adventure bag capacity rules.
--
-- Formula: bonus = 2 * 32 ^ ((finalTier - 1) / 11)
-- Rounding: nearest integer, with .5 rounded upward.
-- ACS 1.268 vanilla adventure bag baseline: 15 slots.
-- The RPG bag is shared by the expedition, so bonuses are summed over
-- the entering party members.

AdventureStorageRings = AdventureStorageRings or {}

local ASRCapacity = {}

ASRCapacity.VanillaAdventureSlots = 15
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

function ASRCapacity.GetPartyBonusSlots(finalTiers)
    if type(finalTiers) ~= "table" then
        return nil
    end

    local total = 0
    local index = 1
    while index <= #finalTiers do
        local bonus = ASRCapacity.GetBonusSlots(finalTiers[index])
        if bonus == nil then
            return nil
        end
        total = total + bonus
        index = index + 1
    end

    return total
end

function ASRCapacity.GetPartyTotalSlots(finalTiers, vanillaSlots)
    local bonus = ASRCapacity.GetPartyBonusSlots(finalTiers)
    if bonus == nil then
        return nil
    end

    local baseSlots = vanillaSlots
    if baseSlots == nil then
        baseSlots = ASRCapacity.VanillaAdventureSlots
    end

    if not isInteger(baseSlots) or baseSlots < 0 then
        return nil
    end

    return baseSlots + bonus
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
