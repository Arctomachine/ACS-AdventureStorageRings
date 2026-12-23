-- Run from the repository root with Lua 5.1+:
-- lua5.1 Tests/CapacityTest.lua

dofile("Mod/Scripts/AdventureStorageRings/Capacity.lua")

local expectedBonus = { 2, 3, 4, 5, 7, 10, 13, 18, 25, 34, 47, 64 }
local expectedTotal = { 8, 9, 10, 11, 13, 16, 19, 24, 31, 40, 53, 70 }
local capacity = AdventureStorageRings.Capacity

local tier = 1
while tier <= 12 do
    assert(capacity.GetBonusSlots(tier) == expectedBonus[tier],
        "Wrong bonus for tier " .. tier)
    assert(capacity.GetTotalSlots(tier) == expectedTotal[tier],
        "Wrong character capacity for tier " .. tier)
    tier = tier + 1
end

assert(capacity.VanillaCharacterBagCells == 6, "Vanilla character inventory must be six cells")
assert(capacity.GetTotalSlots(1, 6) == 8, "T1 ring should give 8 total cells")
assert(capacity.GetTotalSlots(12, 6) == 70, "T12 ring should give 70 total cells")
assert(capacity.GetBonusSlots(0) == nil, "Tier 0 must be rejected")
assert(capacity.GetBonusSlots(13) == nil, "Tier 13 must be rejected")
assert(capacity.GetBonusSlots(1.5) == nil, "Fractional tiers must be rejected")
assert(capacity.GetBonusSlots("12") == nil, "String tiers must be rejected")
assert(capacity.GetTotalSlots(1, -1) == nil, "Negative baseline must be rejected")
assert(capacity.GetTotalSlots(1, 6.5) == nil, "Fractional baseline must be rejected")

print("Adventure Storage Rings per-character capacity tests passed.")
