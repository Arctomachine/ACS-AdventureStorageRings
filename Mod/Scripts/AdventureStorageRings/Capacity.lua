-- Adventure Storage Rings: ACS 1.268 character inventory capacity.
--
-- Each character has six native bag cells. A Storage Ring adds cells only
-- to the character wearing it; party members do not share capacity.
-- Bonus = 2 * 32 ^ ((finalTier - 1) / 11), rounded half-up.

AdventureStorageRings = AdventureStorageRings or {}

local ASRCapacity = {}

ASRCapacity.VanillaCharacterBagCells = 6
ASRCapacity.MinTier = 1
ASRCapacity.MaxTier = 12

local function isInteger(value)
    return type(value) == "number" and value == math.floor(value)
end

function ASRCapacity.GetBonusSlots(finalRingTier)
    if not isInteger(finalRingTier) or
        finalRingTier < ASRCapacity.MinTier or
        finalRingTier > ASRCapacity.MaxTier then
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
        baseSlots = ASRCapacity.VanillaCharacterBagCells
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
