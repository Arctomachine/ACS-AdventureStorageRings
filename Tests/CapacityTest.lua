-- Run from the repository root with Lua 5.1+:
-- lua Tests/CapacityTest.lua

dofile("Mod/Scripts/AdventureStorageRings/Capacity.lua")

local expectedBonus = { 2, 3, 4, 5, 7, 10, 13, 18, 25, 34, 47, 64 }
local expectedTotal = { 17, 18, 19, 20, 22, 25, 28, 33, 40, 49, 62, 79 }
local capacity = AdventureStorageRings.Capacity

local tier = 1
while tier <= 12 do
    local actualBonus = capacity.GetBonusSlots(tier)
    assert(actualBonus == expectedBonus[tier],
        "Tier " .. tier .. ": bonus expected " .. expectedBonus[tier] ..
        ", got " .. tostring(actualBonus))

    local actualTotal = capacity.GetTotalSlots(tier)
    assert(actualTotal == expectedTotal[tier],
        "Tier " .. tier .. ": total expected " .. expectedTotal[tier] ..
        ", got " .. tostring(actualTotal))

    tier = tier + 1
end

assert(capacity.VanillaAdventureSlots == 15, "ACS 1.268 baseline must be 15")
assert(capacity.GetPartyBonusSlots({}) == 0, "Empty party must have no bonus")
assert(capacity.GetPartyTotalSlots({}) == 15, "Empty party total must equal vanilla")
assert(capacity.GetPartyBonusSlots({ 3, 8 }) == 22,
    "T3 + T8 party bonus should be 4 + 18 = 22")
assert(capacity.GetPartyTotalSlots({ 3, 8 }) == 37,
    "T3 + T8 party total should be 15 + 4 + 18 = 37")
assert(capacity.GetPartyTotalSlots({ 12, 12 }) == 143,
    "Two T12 rings should add 128 slots to the 15-slot baseline")

assert(capacity.GetBonusSlots(0) == nil, "Tier 0 must be rejected")
assert(capacity.GetBonusSlots(13) == nil, "Tier 13 must be rejected")
assert(capacity.GetBonusSlots(1.5) == nil, "Fractional tiers must be rejected")
assert(capacity.GetBonusSlots("12") == nil, "String tiers must be rejected")
assert(capacity.GetTotalSlots(1, -1) == nil, "Negative baseline must be rejected")
assert(capacity.GetTotalSlots(1, 6.5) == nil, "Fractional baseline must be rejected")
assert(capacity.GetPartyBonusSlots({ 1, 13 }) == nil,
    "Party calculation must reject invalid tiers")
assert(capacity.GetPartyTotalSlots({ 1 }, 20) == 22,
    "Custom baseline must be supported")

print("Adventure Storage Rings capacity tests passed.")
