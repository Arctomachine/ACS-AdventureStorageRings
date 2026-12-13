-- Run from the repository root with Lua 5.1+:
-- lua Tests/CapacityTest.lua

dofile("Mod/Scripts/AdventureStorageRings/Capacity.lua")

local expectedBonus = { 2, 3, 4, 5, 7, 10, 13, 18, 25, 34, 47, 64 }
local capacity = AdventureStorageRings.Capacity

local tier = 1
while tier <= 12 do
    local actual = capacity.GetBonusSlots(tier)
    assert(actual == expectedBonus[tier],
        "Tier " .. tier .. ": expected " .. expectedBonus[tier] .. ", got " .. tostring(actual))
    assert(capacity.GetTotalSlots(tier) == expectedBonus[tier] + 6,
        "Tier " .. tier .. ": total capacity mismatch")
    tier = tier + 1
end

assert(capacity.GetBonusSlots(0) == nil, "Tier 0 must be rejected")
assert(capacity.GetBonusSlots(13) == nil, "Tier 13 must be rejected")
assert(capacity.GetBonusSlots(1.5) == nil, "Fractional tiers must be rejected")
assert(capacity.GetBonusSlots("12") == nil, "String tiers must be rejected")
assert(capacity.GetTotalSlots(1, -1) == nil, "Negative baseline must be rejected")
assert(capacity.GetTotalSlots(1, 6.5) == nil, "Fractional baseline must be rejected")
assert(capacity.GetTotalSlots(1, 8) == 10, "Custom vanilla baseline must be supported")

print("Adventure Storage Rings capacity tests passed.")
