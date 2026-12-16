local mod = RegisterMod("isaac_panel_19710", 1)
local bridgeVersion = "4.7"
local game = Game()
local edition = REPENTANCE_PLUS == true and "plus" or REPENTANCE == true and "rep" or "unknown"
local mantle = CollectibleType.COLLECTIBLE_HOLY_MANTLE
local mask, speed, appliedSpeed = 0, 0, 0
local fireRate, appliedFireRate = 0, 0
local nonce, lastTick, lastBeat, nextPoll, pending = nil, nil, 0, 0, nil
local lastAck, freezeAt, ownedMantle = nil, nil, nil
local running, continuedRun = false, false
local runKey, runNumber = nil, 0
local queuedGrant, lastGrant = nil, nil
local telemetryAt, previousSnapshot = 0, nil
local roomAt, roomSentAt, previousRoom = 0, 0, nil
local formSeen, sacrificesByRoom = {}, {}
local sacrificeFloor, lastSacrificeRoom, previousAdvice
local sacrificeHistoryPartial = false
local v3Command, revealBlind = false, false
local modCursor, modSent, modReported, modReadFailed = 1, nil, 0, false
local lastSafety, safetyAt, queuedAction, lastAction = nil, 0, nil, nil
-- FORM_TAGS_BEGIN
local formTags = {
    [9]=2, [10]=2, [29]=4, [30]=4, [31]=4, [33]=24, [34]=8, [35]=8, [39]=4, [41]=4,
    [51]=32, [55]=4, [57]=2, [58]=8, [65]=8, [72]=16, [78]=8, [79]=32, [80]=32, [81]=1,
    [82]=32, [83]=32, [97]=8, [101]=16, [102]=4, [110]=4, [114]=4, [118]=32, [123]=8, [128]=2,
    [133]=1, [134]=1, [139]=4, [142]=16, [145]=1, [151]=2, [159]=32, [162]=16, [173]=16, [182]=16,
    [184]=16, [185]=16, [187]=1, [192]=8, [195]=4, [199]=4, [200]=4, [212]=1, [217]=4, [228]=4,
    [230]=32, [248]=2, [264]=2, [272]=2, [274]=2, [279]=2, [282]=8, [287]=8, [292]=8, [313]=16,
    [320]=2, [331]=16, [355]=4, [364]=2, [365]=2, [374]=16, [390]=16, [399]=32, [426]=2, [430]=2,
    [434]=2, [439]=4, [461]=2, [492]=2, [508]=4, [511]=2, [545]=8, [552]=4, [556]=32, [568]=16,
    [572]=32, [573]=16, [581]=2, [584]=8, [604]=4, [629]=2, [643]=16, [649]=2, [650]=2, [665]=1,
    [691]=16, [693]=2, [696]=16, [712]=8, [732]=4,
}
-- FORM_TAGS_END
local formKeys = { "PLAYERFORM_GUPPY", "PLAYERFORM_LORD_OF_THE_FLIES", "PLAYERFORM_MOM", "PLAYERFORM_BOOK_WORM", "PLAYERFORM_ANGEL", "PLAYERFORM_EVIL_ANGEL" }
local formFields = { "guppy", "beelzebub", "mother", "bookworm", "seraphim", "leviathan" }
local inventoryAt, inventory, guideInventory = 0, "?", "?"
local practiceFormSeen, damageCandidate, lethalSource = {}, nil, nil
local specialCache, specialAt = "-", 0
local function wireText(value)
    return (tostring(value or ""):sub(1, 180):gsub(".", function(c) return string.format("%02x", c:byte()) end)):gsub("^$", "-")
end

local function enabled(bit)
    return (mask & bit) ~= 0
end

local function flag(method, receiver)
    if not method then return nil end
    local ok, result
    if receiver then ok, result = pcall(method, receiver) else ok, result = pcall(method) end
    if ok and type(result) == "boolean" then return result end
    return nil
end

local function safetyMode()
    if not running then return "inactive" end
    if flag(game.IsDailyRun, game) or flag(game.IsDailyChallenge, game)
        or flag(Isaac.IsDailyRun) or flag(Isaac.IsDailyChallenge) then return "daily" end
    if flag(game.IsNetCoop, game) or flag(Isaac.IsNetCoop) then return "online" end
    if game:GetNumPlayers() ~= 1 then return "coop" end
    return "solo"
end

local function singlePlayer()
    return safetyMode() == "solo"
end

local function syncFireRate()
    if fireRate == appliedFireRate or game:GetNumPlayers() < 1 then return end
    appliedFireRate = fireRate
    local player = Isaac.GetPlayer(0)
    player:AddCacheFlags(CacheFlag.CACHE_FIREDELAY)
    player:EvaluateItems()
end

-- Read-only eligibility fields; unknown APIs remain "?" for older engines.
local function runConditionFields()
    local seeds = game.GetSeeds and game:GetSeeds()
    local custom = seeds and flag(seeds.IsCustomRun, seeds)
    local lap = -1
    if game.GetVictoryLap then
        local ok, value = pcall(game.GetVictoryLap, game)
        if ok and type(value) == "number" and value >= 0 and value <= 9999 then lap = math.floor(value) end
    end
    return " customRun=" .. (custom == nil and "?" or custom and "1" or "0") .. " victoryLap=" .. lap
end

local function sendSafety()
    if not nonce or not running then return end
    local mode, now = safetyMode(), Isaac.GetTime()
    if mode ~= "solo" then mask, speed, fireRate, freezeAt = 0, 0, 0, nil; syncFireRate() end
    if mode == lastSafety and now < safetyAt then return end
    lastSafety, safetyAt = mode, now + 1000
    Isaac.DebugString("[IsaacPanel] DATA_V3 event=safety run=" .. runKey .. " token=" .. nonce .. " mode=" .. mode .. runConditionFields())
end

local function ack(value)
    if value == lastAck then return end
    lastAck = value
    Isaac.DebugString("[IsaacPanel] " .. value)
end

local function namedPacket(content)
    local fields = {}
    for word in content:gmatch("%S+") do
        local key, value = word:match("^([%a][%w_]*)=([%w_,.?:%-]+)$")
        if not key or fields[key] then return nil end
        fields[key] = value
    end
    return fields
end

local function readPanel()
    if not running then return end
    local now = Isaac.GetTime()
    if now < nextPoll then return end
    nextPoll = now + 225
    if nonce and now - lastBeat > 3300 then
        mask, speed, fireRate, pending, nonce, lastTick = 0, 0, 0, nil, nil, nil
        syncFireRate()
        lastAck, queuedGrant, queuedAction = nil, nil, nil
        revealBlind = false
    end
    local content = mod:LoadData()
    if type(content) ~= "string" or #content > 380 then return end
    local kind = "collectible"
    local commandV3 = content:sub(1, 14) == "ISAAC_PANEL_3 "
    local fields = commandV3 and namedPacket(content:sub(15)) or nil
    if commandV3 and not fields then return end
    local token, tick, revision, requested, pace, ticket, itemId, targetRun = content:match(
        "^ISAAC_PANEL_2 ([a-f0-9]+) (%d+) (%d+) (%d+) (%d+) (%d+) (%d+) (%d+%-%d+)%s*$")
    if not token then
        token, tick, revision, requested, pace = content:match("^ISAAC_PANEL_1 ([a-f0-9]+) (%d+) (%d+) (%d+) (%d+)%s*$")
    end
    if fields then
        token, tick, revision, requested, pace = fields.token, fields.tick, fields.revision, fields.mask, fields.speed
        ticket, kind, itemId, targetRun = fields.ticket, fields.kind, fields.id, fields.run
    end
    if not token or #token ~= 8 or not token:match("^[a-f0-9]+$") then return end
    local function unsigned(value, max)
        if not value or not value:match("^%d+$") then return nil end
        local number = tonumber(value)
        if number and number <= max then return number end
    end
    tick, revision, requested, pace = unsigned(tick, 2147483647), unsigned(revision, 2147483647), unsigned(requested, 255), unsigned(pace, 2)
    local requestedFireRate = unsigned(fields and fields.fireRate or "0", 3)
    if not (tick and revision and requested and pace and requestedFireRate) then return end
    v3Command = commandV3
    if nonce ~= token then
        nonce, lastTick, lastBeat = token, tick, now
        mask, speed, fireRate, pending, lastAck, queuedGrant = 0, 0, 0, nil, nil, nil
        syncFireRate()
        queuedAction, lastSafety = nil, nil
        revealBlind, modCursor, modSent, modReported, modReadFailed = false, 1, nil, 0, false
        Isaac.DebugString("[IsaacPanel] DATA_V3 event=hello run=" .. runKey .. " token=" .. nonce .. " guard=1 edition=" .. edition .. " continuing=" .. (continuedRun and "1" or "0") .. " fireRate=1 bridge=" .. bridgeVersion)
        return
    end
    if tick <= lastTick then return end
    lastTick, lastBeat = tick, now
    pending = token .. " " .. revision
    queuedGrant, queuedAction = nil, nil
    local actionTicket = fields and unsigned(fields.actionTicket, 2147483647)
    if fields and fields.action and targetRun == runKey and actionTicket and actionTicket > 0
        and (not lastAction or lastAction.token ~= token or actionTicket > lastAction.ticket) then
        queuedAction = { name = fields.action, token = token, ticket = actionTicket }
    end
    ticket, itemId = unsigned(ticket, 2147483647), unsigned(itemId, commandV3 and 9999 or 732)
    local validKind = kind == "collectible" or kind == "trinket" or kind == "card"
    if validKind and targetRun == runKey and ticket and ticket > 0 and itemId and itemId > 0 and (kind ~= "card" or itemId <= 199)
        and (not lastGrant or lastGrant.token ~= token or ticket > lastGrant.ticket) then
        queuedGrant = { token = token, ticket = ticket, item = itemId, kind = kind, named = commandV3 }
    end
    revealBlind = fields and fields.revealblind == "1" and singlePlayer() or false
    if singlePlayer() then
        if mask & 32 == 0 and requested & 32 ~= 0 then freezeAt = game.TimeCounter end
        mask, speed, fireRate = requested, pace, requestedFireRate
        syncFireRate()
        ack(pending .. " READY")
    else
        mask, speed, fireRate = 0, 0, 0
        syncFireRate()
        ack(pending .. " SOLO_ONLY")
    end
end

local function grantPocketObject(request, player, config)
    local trinket = request.kind == "trinket"
    local lookup = trinket and config.GetTrinket or (not trinket and config.GetCard)
    if not lookup or not lookup(config, request.item) then return "INVALID" end
    local slotAvailable = false
    if trinket and player.GetMaxTrinkets and player.GetTrinket then
        for slot = 0, player:GetMaxTrinkets() - 1 do
            if player:GetTrinket(slot) == 0 then slotAvailable = true; break end
        end
    elseif not trinket and player.GetMaxPocketItems and player.GetCard and player.GetPill then
        local total = player:GetMaxPocketItems()
        local occupied = 0
        -- The pocket active shares the pocket capacity, including with Starter Deck.
        for slot = 0, total - 1 do
            if player:GetCard(slot) ~= 0 or player:GetPill(slot) ~= 0 then occupied = occupied + 1 end
        end
        local pocket = ActiveSlot and ActiveSlot.SLOT_POCKET or 2
        local secondary = ActiveSlot and ActiveSlot.SLOT_POCKET2 or 3
        if player:GetActiveItem(pocket) > 0 then occupied = occupied + 1 end
        if player:GetActiveItem(secondary) > 0 then occupied = occupied + 1 end
        slotAvailable = occupied < total
    end
    local add = trinket and player.AddTrinket or (not trinket and player.AddCard)
    if slotAvailable and add then
        if pcall(add, player, request.item) then return "OK" end
        return "FAILED"
    end
    local variant = PickupVariant and (trinket and PickupVariant.PICKUP_TRINKET or PickupVariant.PICKUP_TAROTCARD)
    if not variant or not player.Position or not Vector or not Isaac.Spawn then return "FAILED" end
    local ok, spawned = pcall(Isaac.Spawn, EntityType.ENTITY_PICKUP, variant, request.item, player.Position, Vector.Zero, nil)
    return ok and spawned and "DROPPED" or "FAILED"
end

local function giveQueuedItem()
    local request = queuedGrant
    if not request then return end
    queuedGrant, lastGrant = nil, request
    local outcome = "SOLO_ONLY"
    if singlePlayer() then
        local config = Isaac.GetItemConfig()
        local player = Isaac.GetPlayer(0)
        outcome = "INVALID"
        if request.kind ~= "collectible" then
            outcome = grantPocketObject(request, player, config)
        else
        local item = config:GetCollectible(request.item)
        if item and (item.Type == ItemType.ITEM_ACTIVE or item.Type == ItemType.ITEM_PASSIVE or item.Type == ItemType.ITEM_FAMILIAR) then
            local primary = ActiveSlot and ActiveSlot.SLOT_PRIMARY or 0
            local secondary = ActiveSlot and ActiveSlot.SLOT_SECONDARY or 1
            local slot = primary
            -- Normal active items use only primary/Schoolbag slots, never character pocket actives.
            if item.Type == ItemType.ITEM_ACTIVE and player:GetActiveItem(primary) > 0 then
                slot = nil
                if player:HasCollectible(CollectibleType.COLLECTIBLE_SCHOOLBAG) and player:GetActiveItem(secondary) == 0 then slot = secondary end
            end
            if slot == nil then
                local ok, spawned = pcall(function()
                    local room = game:GetRoom()
                    local position = room:FindFreePickupSpawnPosition(player.Position, 0, true)
                    if not position then return nil end
                    return Isaac.Spawn(EntityType.ENTITY_PICKUP, PickupVariant.PICKUP_COLLECTIBLE,
                        request.item, position, Vector.Zero, player)
                end)
                outcome = ok and spawned and "DROPPED" or "FAILED"
            else
                local ok = pcall(function() player:AddCollectible(request.item, item.MaxCharges or 0, true, slot) end)
                outcome = ok and "OK" or "FAILED"
            end
        end
        end
    end
    if request.named then
        Isaac.DebugString(string.format("[IsaacPanel] DATA_V3 event=grant run=%s token=%s ticket=%d result=%s", runKey, request.token, request.ticket, outcome))
    else
        Isaac.DebugString(string.format("[IsaacPanel] %s GRANT %d %s", request.token, request.ticket, outcome))
    end
end

local function spawnSupplies(player, variant)
    local room = game:GetRoom()
    local spawned = {}
    local ok = pcall(function()
        for i = 1, 10 do
            local position = room:FindFreePickupSpawnPosition(player.Position, 0, true)
            -- Subtype 1 is the standard penny, bomb or key, without random replacements.
            local pickup = Isaac.Spawn(EntityType.ENTITY_PICKUP, variant, 1, position, Vector.Zero, player)
            if not pickup then error("pickup spawn failed") end
            spawned[#spawned + 1] = pickup
        end
    end)
    if ok then return "OK" end
    for _, pickup in ipairs(spawned) do pickup:Remove() end
    return "FAILED"
end

local testActions = {
    coins = function(player) return spawnSupplies(player, PickupVariant.PICKUP_COIN) end,
    bombs = function(player) return spawnSupplies(player, PickupVariant.PICKUP_BOMB) end,
    keys = function(player) return spawnSupplies(player, PickupVariant.PICKUP_KEY) end,
    charge = function(player)
        local charged = false
        for slot = 0, 3 do
            if player:GetActiveItem(slot) > 0 then player:FullCharge(slot, false); charged = true end
        end
        return charged and "OK" or "EMPTY"
    end,
    curse = function()
        local level = game:GetLevel()
        local curses = level:GetCurses()
        if curses == 0 then return "EMPTY" end
        level:RemoveCurses(curses)
        return "OK"
    end,
    clear = function()
        local room = game:GetRoom()
        if room:IsClear() then return "EMPTY" end
        local killed = false
        for _, entity in ipairs(Isaac.GetRoomEntities()) do
            if entity:IsActiveEnemy(false) and entity:IsVulnerableEnemy()
                and not entity:HasEntityFlags(EntityFlag.FLAG_FRIENDLY) then
                entity:Kill()
                killed = true
            end
        end
        return killed and "OK" or "EMPTY"
    end,
}

local function runQueuedAction()
    if not queuedAction then return end
    local request = queuedAction
    queuedAction, lastAction = nil, request
    local action, result = testActions[request.name], "LOCKED"
    if singlePlayer() then
        if not action then result = "INVALID"
        else
            local ok, value = pcall(action, Isaac.GetPlayer(0))
            result = ok and value or "FAILED"
        end
    end
    Isaac.DebugString(string.format("[IsaacPanel] DATA_V3 event=action run=%s token=%s actionTicket=%d result=%s",
        runKey, request.token, request.ticket, result))
end

local function update()
    sendSafety()
    giveQueuedItem()
    runQueuedAction()
    if not singlePlayer() then
        freezeAt = nil
        if appliedSpeed ~= 0 and game:GetNumPlayers() >= 1 then
            appliedSpeed = 0
            local player = Isaac.GetPlayer(0)
            player:AddCacheFlags(CacheFlag.CACHE_SPEED)
            player:EvaluateItems()
        end
        return
    end
    local player = Isaac.GetPlayer(0)
    if enabled(1) then
        local missing = player:GetEffectiveMaxHearts() - player:GetHearts()
        if missing > 0 then player:AddHearts(missing) end
    end
    if enabled(2) then
        local effects = player:GetEffects()
        if effects:GetCollectibleEffectNum(mantle) == 0 then
            effects:AddCollectibleEffect(mantle, false, 1)
            ownedMantle = GetPtrHash(player)
        end
    elseif ownedMantle then
        if GetPtrHash(player) == ownedMantle then
            local effects = player:GetEffects()
            if effects:GetCollectibleEffectNum(mantle) > 0 then effects:RemoveCollectibleEffect(mantle, 1) end
        end
        ownedMantle = nil
    end
    if enabled(4) then
        local target = player.GetMaxCoins and player:GetMaxCoins() or 99
        local missing = target - player:GetNumCoins()
        if missing > 0 then player:AddCoins(missing) end
    end
    if enabled(8) then
        local missing = 99 - player:GetNumBombs()
        if missing > 0 then player:AddBombs(missing) end
    end
    if enabled(16) then
        local missing = 99 - player:GetNumKeys()
        if missing > 0 then player:AddKeys(missing) end
    end
    if enabled(32) then
        freezeAt = freezeAt or game.TimeCounter
        if game.TimeCounter ~= freezeAt then game.TimeCounter = freezeAt end
    else
        freezeAt = nil
    end
    syncFireRate()
    if speed ~= appliedSpeed then
        appliedSpeed = speed
        player:AddCacheFlags(CacheFlag.CACHE_SPEED)
        player:EvaluateItems()
    end
    if enabled(64) then
        for slot = 0, 3 do
            if player:GetActiveItem(slot) > 0 then player:FullCharge(slot, false) end
        end
    end
end

local function telemetry()
    if not running then return end
    local now = Isaac.GetTime()
    if now < telemetryAt then return end
    telemetryAt = now + 850
    if game:GetNumPlayers() < 1 or not game.GetLevel then return end
    local player, level = Isaac.GetPlayer(0), game:GetLevel()
    local stage = level.GetAbsoluteStage and level:GetAbsoluteStage() or level:GetStage()
    local data = string.format("%d %d %d %d %d %d %d %d %d %d", player:GetPlayerType(), game.Difficulty,
        stage, level:GetStageType(), math.floor(game.TimeCounter / 30), player:GetNumCoins(),
        player:GetMaxHearts(), player:GetSoulHearts(), game.Challenge or 0, game:GetNumPlayers())
    if data ~= previousSnapshot then
        previousSnapshot = data
        Isaac.DebugString("[IsaacPanel] RUN " .. data)
    end
end

local function configLimit(config, member, fallback)
    if not config then return fallback end
    local ok, size = pcall(function() return config[member](config).Size end)
    local known = ok and type(size) == "number" and size >= 1 and size <= 10000
    return known and math.floor(size - 1) or fallback, known
end

local function roomContext(level, now)
    if not level or not level.GetCurrentRoomDesc or not level.GetDungeonPlacementSeed
        or not level.GetStage or not level.GetStageType or not game.GetRoom then return nil end
    local desc, current = level:GetCurrentRoomDesc(), game:GetRoom()
    if not desc or not current or not current.GetDecorationSeed then return nil end
    local player = Isaac.GetPlayer(0)
    if now >= inventoryAt then
        inventoryAt = now + 2500
        if player.GetCollectibleNum then
            local items, owned = {}, {}
            local config = Isaac.GetItemConfig and Isaac.GetItemConfig()
            local max = configLimit(config, "GetCollectibles", 732)
            for id = 1, max do
                local ok, count = pcall(player.GetCollectibleNum, player, id, true)
                if ok and type(count) == "number" and count > 0 then
                    if config then
                        local item = config:GetCollectible(id)
                        if item and type(item.Tags) == "number" then practiceFormSeen[id] = item.Tags end
                    end
                    if id <= 732 then items[#items + 1] = id end
                    for _ = 1, math.min(count, 255 - #owned) do owned[#owned + 1] = id end
                end
            end
            inventory = #items == 0 and "-" or table.concat(items, ",")
            guideInventory = #owned == 0 and "-" or table.concat(owned, ",")
        end
    end
    local index = desc.SafeGridIndex or (level.GetCurrentRoomIndex and level:GetCurrentRoomIndex()) or -1
    local phase = level.IsAscent and level:IsAscent() and 2 or level.IsPreAscent and level:IsPreAscent() and 1 or 0
    local roomType = current.GetType and current:GetType() or 0
    return {floor=level:GetDungeonPlacementSeed() % 4294967296, index=math.max(-1, index), seed=current:GetDecorationSeed() % 4294967296,
        stage=level:GetStage(), stageType=level:GetStageType(), bombs=player:GetNumBombs(), keys=player:GetNumKeys(), phase=phase, roomType=roomType}
end

local function floorAndSacrificeRoom()
    if not game.GetLevel then return nil, false end
    local level = game:GetLevel()
    if not level or not level.GetCurrentRoomIndex or not level.GetStage then return nil, false end
    local stageType = level.GetStageType and level:GetStageType() or 0
    local seed = game.GetSeeds and game:GetSeeds()
    local stageSeed = level.GetDungeonPlacementSeed and level:GetDungeonPlacementSeed()
        or seed and seed.GetStageSeed and seed:GetStageSeed(level:GetStage()) or 0
    local floor = table.concat({level:GetStage(), stageType, stageSeed}, ":")
    if floor ~= sacrificeFloor then
        if sacrificeFloor ~= nil then sacrificeHistoryPartial = false end
        sacrificeFloor, sacrificesByRoom, lastSacrificeRoom = floor, {}, nil
    end
    local room = game.GetRoom and game:GetRoom()
    local roomKey = level:GetCurrentRoomIndex()
    return roomKey, room and room.GetType and RoomType and room:GetType() == RoomType.ROOM_SACRIFICE
end

local function recordSacrifice(player, flags, source)
    if not DamageFlag.DAMAGE_SPIKES or flags & DamageFlag.DAMAGE_SPIKES == 0 then return end
    local key, sacrifice = floorAndSacrificeRoom()
    if not sacrifice or key == nil or (source and source.Entity) then return end
    local room = game:GetRoom()
    if room.GetGridIndex and room.GetGridEntity and player.Position and GridEntityType then
        local entity = room:GetGridEntity(room:GetGridIndex(player.Position))
        if not entity or not entity.GetType or entity:GetType() ~= GridEntityType.GRID_SPIKES then return end
    end
    sacrificesByRoom[key] = (sacrificesByRoom[key] or 0) + 1
    lastSacrificeRoom = key
    roomAt = 0
end

local function formProgress(player)
    local result = {}
    local exact = player.GetPlayerFormCounter ~= nil
    if player.HasCollectible then
        for id in pairs(formTags) do
            if player:HasCollectible(id, true) then formSeen[id] = true end
        end
    end
    for index, name in ipairs(formKeys) do
        local form = PlayerForm and PlayerForm[name]
        local count
        if form and player.HasPlayerForm then
            if player:HasPlayerForm(form) then count = 3
            elseif player.GetPlayerFormCounter then
                local ok, value = pcall(player.GetPlayerFormCounter, player, form)
                if ok and type(value) == "number" then count = math.max(0, math.min(2, math.floor(value)))
                else exact = false end
            end
            if count == nil then
                count = 0
                for id in pairs(formSeen) do
                    if formTags[id] & (1 << (index - 1)) ~= 0 then count = count + 1 end
                end
                count = math.min(2, count)
            end
        end
        result[index] = formFields[index] .. "=" .. (count and tostring(count) or "?")
    end
    return table.concat(result, " "), exact and "exact" or "observed"
end

local function spinPreview(ids)
    if not Isaac.GetItemConfig then return "-" end
    local config = Isaac.GetItemConfig()
    local persistent = Isaac.GetPersistentGameData and Isaac.GetPersistentGameData()
    local groups, seen = {}, {}
    local noChallenge = ItemConfig and ItemConfig.TAG_NO_CHALLENGE
    for _, id in ipairs(ids) do
        if id > 0 and id <= 9999 and not seen[id] and #groups < 96 then
            seen[id] = true
            local origin = config:GetCollectible(id)
            if origin and not (origin.HasTags and ItemConfig and ItemConfig.TAG_QUEST and origin:HasTags(ItemConfig.TAG_QUEST)) then
                local steps = { tostring(id) }
                for nextId = id - 1, 1, -1 do
                    local item = config:GetCollectible(nextId)
                    if item and not item.Hidden and (not item.IsHidden or not item:IsHidden()) then
                        local locked = false
                        if item.AchievementID and item.AchievementID > 0 then
                            if persistent and persistent.Unlocked then locked = not persistent:Unlocked(item.AchievementID)
                            elseif item.IsAvailable then locked = not item:IsAvailable() end
                        end
                        local blocked = game.Challenge and game.Challenge > 0 and noChallenge and item.HasTags and item:HasTags(noChallenge)
                        if not locked and not blocked then
                            steps[#steps + 1] = string.format("%d.%d", nextId, item.Quality or 0)
                            if #steps >= 4 then break end
                        end
                    end
                end
                if #steps == 1 then steps[2] = "0.0" end
                groups[#groups + 1] = table.concat(steps, ":")
            end
        end
    end
    return #groups == 0 and "-" or table.concat(groups, ",")
end

local function sendAdvice(ids, encoded, context, heartbeat, revealed)
    if not v3Command then return end
    local key, inRoom = floorAndSacrificeRoom()
    local previewRoom = inRoom and key or lastSacrificeRoom
    local count = key and ((previewRoom and sacrificesByRoom[previewRoom]) or 0) or -1
    local forms, method = formProgress(Isaac.GetPlayer(0))
    local packet = string.format("event=room run=%s token=%s %s formmethod=%s sac=%d sacroom=%d sachistory=%s rolls=%s",
        runKey, nonce, forms, method, count, inRoom and 1 or 0, sacrificeHistoryPartial and "partial" or "complete", spinPreview(ids))
    packet = packet .. " ids=" .. encoded .. " revealedblind=" .. (revealed and "1" or "0")
    if context then
        packet = packet .. string.format(" floor=%d index=%d seed=%d stage=%d stageType=%d bombs=%d keys=%d phase=%d roomType=%d owned=%s",
            context.floor, context.index, context.seed, context.stage, context.stageType, context.bombs, context.keys, context.phase, context.roomType, inventory)
    end
    if heartbeat or packet ~= previousAdvice then
        previousAdvice = packet
        Isaac.DebugString("[IsaacPanel] DATA_V3 " .. packet)
    end
end

local intelAt, intelLast, intelSent = 0, nil, 0

local function identifiedPills(player)
    if not game.GetItemPool then return "?" end
    local pool = game:GetItemPool()
    if not pool or not pool.IsPillIdentified or not pool.GetPillEffect then return "?" end
    local values = {}
    -- Gold pills have changing effects. Avoid querying unknown colors or assigning them an effect.
    for color = 1, 13 do
        if pool:IsPillIdentified(color) then
            local effect = pool:GetPillEffect(color, player)
            if type(effect) == "number" and effect >= 0 then values[#values + 1] = color .. ":" .. effect end
        end
    end
    return #values == 0 and "-" or table.concat(values, ",")
end

local function visitedTreasureRoom(level)
    if not RoomType or not RoomType.ROOM_TREASURE or not level or not level.GetRooms then return "?" end
    local rooms = level:GetRooms()
    if not rooms or not rooms.Size or not rooms.Get then return "?" end
    for i = 0, rooms.Size - 1 do
        local descriptor = rooms:Get(i)
        if descriptor and descriptor.Data and descriptor.Data.Type == RoomType.ROOM_TREASURE
            and descriptor.VisitedCount and descriptor.VisitedCount > 0 then return "1" end
    end
    return "0"
end

-- Tracker history is run-local. Continue cannot recover events from before the mod started observing.
local tracker
local routeItems = { 238, 239, 327, 328, 626, 627 }
local roomBosses = { [6]="mom", [8]="heart", [25]="heart", [39]="isaac", [40]="blue",
    [24]="satan", [54]="lamb", [55]="mega", [63]="hush", [70]="delirium", [88]="mother", [71]="greedier" }

local function trackerFloor()
    if not tracker or not game.GetLevel then return end
    local level = game:GetLevel()
    if not level or not level.GetStage then return end
    local stage = level:GetStage()
    local kind = level.GetStageType and level:GetStageType() or 0
    local seed = level.GetDungeonPlacementSeed and level:GetDungeonPlacementSeed() or stage
    local floor = stage .. ":" .. kind .. ":" .. seed
    if floor == tracker.floor then return end
    local ascent = level.IsAscent and level:IsAscent()
    if tracker.floor and not ascent then
        -- A reset of the same stage (Forget Me Now, etc.) is not an extra completed floor.
        if stage ~= tracker.stage or kind ~= tracker.kind then
            tracker.clean = not (tracker.partialFloor or tracker.hurt) and tracker.clean + 1 or 0
            tracker.noHeart = not (tracker.partialFloor or tracker.heart) and tracker.noHeart + 1 or 0
            tracker.partialFloor = false
        end
    end
    tracker.floor, tracker.stage, tracker.kind = floor, stage, kind
    tracker.hurt, tracker.heart, tracker.candidate = false, false, nil
end

local function trackedHeartAmount(player)
    local result = 0
    for _, method in ipairs({ "GetHearts", "GetSoulHearts", "GetBoneHearts", "GetRottenHearts", "GetEternalHearts", "GetGoldenHearts" }) do
        if player[method] then
            local amount = player[method](player)
            if type(amount) == "number" then result = result + amount end
        end
    end
    return result
end

local function confirmTrackedHeart()
    local candidate = tracker and tracker.candidate
    if not candidate then return end
    local pickup = candidate.pickup
    local sprite = pickup:Exists() and pickup:GetSprite()
    if (sprite and (sprite:IsPlaying("Collect") or sprite:IsFinished("Collect"))) or
        trackedHeartAmount(candidate.player) > candidate.before then
        tracker.heart, tracker.noHeart, tracker.candidate = true, 0, nil
    elseif Isaac.GetTime() > candidate.expires then tracker.candidate = nil end
end

local function trackHeartCollision(_, pickup, collider)
    if not singlePlayer() or not tracker or not collider.ToPlayer then return end
    trackerFloor()
    confirmTrackedHeart()
    if tracker.heart or tracker.candidate then return end
    local player = collider:ToPlayer()
    if not player or (pickup.Price and pickup.Price > 0 and player:GetNumCoins() < pickup.Price) then return end
    if pickup.Exists and pickup.GetSprite then
        tracker.candidate = {pickup=pickup, player=player, before=trackedHeartAmount(player), expires=Isaac.GetTime()+150}
    end
end

local function trackBossRoom()
    if not singlePlayer() or not tracker or not game.GetRoom then return end
    local room = game:GetRoom()
    if not room or not room.GetType or not RoomType then return end
    local kind = room:GetType()
    if kind == RoomType.ROOM_BOSSRUSH then tracker.bosses.rush = true end
    if kind ~= RoomType.ROOM_BOSS or not room.GetBossID then return end
    local id = room:GetBossID()
    local key = roomBosses[id]
    if id == 62 then
        if game.Difficulty ~= 3 then key = "greed" end
    end
    if key == "heart" then
        local level = game:GetLevel()
        if level:GetStage() <= 6 and level:GetStageType() >= 4 then key = "alt_heart" end
    end
    if key then tracker.bosses[key] = true end
end

local function trackFinalEnemy(_, npc)
    if not singlePlayer() or not tracker then return end
    -- The Home fights do not use a normal boss-room clear award.
    if npc.Type == 950 and npc.Variant == 2 then tracker.bosses.dogma = true end
    if npc.Type == 951 and npc.Variant == 0 then tracker.bosses.beast = true end
    if npc.Type == 406 and (npc.Variant == 1 or (npc.Variant == 0 and game.Difficulty ~= 3)) then
        tracker.bosses[npc.Variant == 1 and "greedier" or "greed"] = true
    end
    local room = game.GetRoom and game:GetRoom()
    local id = room and room.GetBossID and room:GetBossID()
    if id == 55 and npc.Type == 275 and npc.Variant == 0 then tracker.bosses.mega = true end
    if id == 88 and npc.Type == 912 and npc.Variant == 10 then tracker.bosses.mother = true end
    if id == 63 and npc.Type == 407 and npc.Variant == 0 then tracker.bosses.hush = true end
    if id == 70 and npc.Type == 412 and npc.Variant == 0 then tracker.bosses.delirium = true end
end

local function trackerFields(player, deals)
    if not tracker then return "" end
    trackerFloor()
    confirmTrackedHeart()
    local bosses, held = {}, {}
    for key in pairs(tracker.bosses) do bosses[#bosses + 1] = key end
    table.sort(bosses)
    if player.HasCollectible then
        for _, id in ipairs(routeItems) do
            if player:HasCollectible(id, true) then held[#held + 1] = id end
        end
    end
    local black = player.GetBlackHearts and player:GetBlackHearts()
    if type(black) == "number" and black >= 0 then
        local count = 0
        while black > 0 do count = count + (black & 1); black = black >> 1 end
        black = count
    else black = "?" end
    local function read(method)
        return player[method] and player[method](player) or "?"
    end
    return " follow=1 coins=" .. read("GetNumCoins") .. " maxhearts=" .. read("GetMaxHearts")
        .. " soul=" .. read("GetSoulHearts") .. " black=" .. black
        .. " keys=" .. read("GetNumKeys") .. " bombs=" .. read("GetNumBombs")
        .. " deals=" .. (deals or "?") .. " seconds=" .. (game.TimeCounter and math.floor(game.TimeCounter / 30) or "?")
        .. " clean=" .. (tracker.floor and tracker.clean or "?")
        .. " noheart=" .. (tracker.floor and ModCallbacks.MC_PRE_PICKUP_COLLISION and PickupVariant and PickupVariant.PICKUP_HEART and tracker.noHeart or "?")
        .. " held=" .. (player.HasCollectible and (#held == 0 and "-" or table.concat(held, ",")) or "?")
        .. " bosses=" .. (not ModCallbacks.MC_PRE_SPAWN_CLEAN_AWARD and not ModCallbacks.MC_POST_NPC_DEATH and "?"
            or #bosses == 0 and "-" or table.concat(bosses, ","))
        .. " partial=" .. (tracker.partial and "1" or "0")
end

local guideMap, guideMapKey, guideMapAt = "?", nil, 0
local seenDoors, guideFloor = {}, nil

local function readGuideInt(object, member, ...)
    if not object or not object[member] then return -1 end
    local n = object[member](object, ...)
    return type(n) == "number" and math.floor(n) or -1
end

local function guideTopology(level, room, current, now)
    if not level or not level.GetRooms then return "?" end
    local floor = readGuideInt(level, "GetStage") .. ":" .. readGuideInt(level, "GetStageType") .. ":" .. readGuideInt(level, "GetDungeonPlacementSeed")
    if guideFloor ~= floor then guideFloor, seenDoors = floor, {} end
    local index = current and current.GridIndex or -1
    local key = floor .. ":" .. index
    if guideMapKey == key and now < guideMapAt then return guideMap end
    guideMapKey, guideMapAt = key, now + 1800
    local nodes, list, explored = {}, level:GetRooms(), {}
    if not list then return "?" end
    for i = 0, math.min((list.Size or 0) - 1, 200) do
        local desc = list:Get(i)
        if desc and desc.Data and (desc.VisitedCount or 0) > 0 and (desc.GridIndex or -1) >= 0 and desc.GridIndex < 169 then
            explored[desc.GridIndex] = desc
        end
    end
    if index >= 0 and room.GetDoor then
        local mask = 0
        for slot = 0, 7 do
            local door = room:GetDoor(slot)
            if door and door.TargetRoomIndex and door.TargetRoomIndex >= 0 and door.TargetRoomIndex < 169 then
                local secret = door.TargetRoomType == 7 or door.TargetRoomType == 8 or door.TargetRoomType == 29
                if not secret or explored[door.TargetRoomIndex] then mask = mask | (1 << slot) end
            end
        end
        seenDoors[index] = mask
    end
    for cell = 0, 168 do
        local desc = explored[cell]
        if desc then
            local data = desc.Data
            nodes[#nodes + 1] = table.concat({cell, data.Type or 0, data.Shape or 1, (data.Doors or 0) & 255, seenDoors[cell] or 0}, ":")
        end
    end
    guideMap = #nodes > 0 and table.concat(nodes, ",") or "-"
    return guideMap
end

-- v4.4: reuse the 800ms intel tick and 2.5s inventory cache; no frame scans.
local practiceForms = {
    {"guppy", "PLAYERFORM_GUPPY", 5}, {"seraphim", "PLAYERFORM_ANGEL", 10},
    {"spun", "PLAYERFORM_DRUGS", 1}, {"bookworm", "PLAYERFORM_BOOK_WORM", 13},
    {"conjoined", "PLAYERFORM_BABY", 9}, {"leviathan", "PLAYERFORM_EVIL_ANGEL", 11},
    {"poop", "PLAYERFORM_POOP", 12}, {"bob", "PLAYERFORM_BOB", 7},
    {"funguy", "PLAYERFORM_MUSHROOM", 8}, {"mother", "PLAYERFORM_MOM", 2}
}
local function incompleteForms(player)
    local values, exact = {}, player.GetPlayerFormCounter ~= nil
    for _, entry in ipairs(practiceForms) do
        local form = PlayerForm and PlayerForm[entry[2]]
        local count = 0
        if form ~= nil and player.HasPlayerForm and player:HasPlayerForm(form) then count = 3
        elseif form ~= nil and player.GetPlayerFormCounter then
            local ok, value = pcall(player.GetPlayerFormCounter, player, form)
            if ok and type(value) == "number" then count = value else exact = false end
        else
            for _, tags in pairs(practiceFormSeen) do if tags & (1 << entry[3]) ~= 0 then count = count + 1 end end
        end
        if count == 1 or count == 2 then values[#values + 1] = entry[1] .. ":" .. count end
    end
    return (#values > 0 and table.concat(values, ",") or "-"), (exact and "exact" or "observed")
end
local function unvisitedSpecials(level, now)
    if now < specialAt then return specialCache end
    specialAt = now + 2000
    local seen, values = {}, {}
    local rooms = level and level.GetRooms and level:GetRooms()
    if rooms and rooms.Get and rooms.Size then
        for i = 0, math.min(rooms.Size, 169) - 1 do
            local desc = rooms:Get(i)
            local kind = desc and desc.Data and desc.Data.Type
            if desc and desc.VisitedCount == 0 and (kind == 24 or kind == 12 or kind == 21 or kind == 20) and not seen[kind] then
                seen[kind] = true; values[#values + 1] = kind
            end
        end
    end
    table.sort(values)
    specialCache = #values > 0 and table.concat(values, ",") or "-"
    return specialCache
end
local function safeDrops(player)
    if not player.GetPlayerType or player:GetPlayerType() ~= 21 or guideInventory == "?" then return "-" end
    local config, passives, safe = Isaac.GetItemConfig(), 0, {}
    -- Conservative one-time pickup rewards. Excludes all red-container and stat items.
    local permanent = {[195]=true, [344]=true, [428]=true}
    for value in guideInventory:gmatch("%d+") do
        local id = tonumber(value)
        local item = config:GetCollectible(id)
        if id ~= 619 and item and item.Type ~= 3 and not (item.HasTags and ItemConfig and ItemConfig.TAG_QUEST and item:HasTags(ItemConfig.TAG_QUEST)) then
            passives = passives + 1
            if permanent[id] then safe[#safe + 1] = id end
        end
    end
    local slots = player.HasCollectible and player:HasCollectible(619, true) and 12 or 8
    return passives >= slots and #safe > 0 and table.concat(safe, ",") or "-"
end
local function practiceSnapshot(player, level)
    local seeds = game.GetSeeds and game:GetSeeds()
    local seed = seeds and seeds.GetStartSeedString and seeds:GetStartSeedString() or ""
    local stage = readGuideInt(level,"GetAbsoluteStage")
    if stage < 0 then stage = readGuideInt(level,"GetStage") end
    return " runSummary=" .. table.concat({readGuideInt(player,"GetPlayerType"), stage, math.floor((game.TimeCounter or 0)/30)}, ",")
        .. " seedCode=" .. wireText(seed) .. " lethalSource=" .. wireText(lethalSource)
end
local challengeBriefs = {
    [1]={"漆黑一片","妈腿","未知血量下优先保命，记住进房门的位置。"},
    [2]={"高眉头","妈腿","善用冲水和便便，短射程下留出回旋空间。"},
    [3]={"头部创伤","妈腿","泪弹绕圈，贴近厚血敌人才能打全。"},
    [4]={"黑暗降临","撒但","善用献祭匕首，保住魂心。"},
    [5]={"坦克","妈腿","起手血量充裕但机动较慢，优先补移速。"},
    [6]={"太阳系","妈心／它还活着！","无法正常射击，靠环绕苍蝇攻击。"},
    [7]={"自杀之王","以撒","吐根会回飞并爆炸，远距离开火。"},
    [8]={"猫叼舌头","妈腿","用猫头生成蓝苍蝇，毛球近身打小怪。"},
    [9]={"爆破人","妈心／它还活着！","遥控引爆时留足安全距离。"},
    [10]={"受诅咒！","妈腿","回血主动留给危险楼层，减少碰诅咒门。"},
    [11]={"玻璃大炮","撒但","导弹有延迟，预判敌人移动。"},
    [12]={"生活给你柠檬","妈腿","引怪经过柠檬水迹，利用受伤充能。"},
    [13]={"豆子！","妈腿","无法射击，用炸弹和豆子清房。"},
    [14]={"命中注定","妈腿","用充能道具配合牌组，保留强力卡牌。"},
    [15]={"慢速滚动","妈腿","大弹弹速慢，提前瞄准敌人的路线。"},
    [16]={"电脑高手","妈腿","移动控制跟班的激光位置，先清远程怪。"},
    [17]={"吃豆人","妈腿","磁性泪弹会引怪，沿房边移动。"},
    [18]={"宿主","妈腿","让寄生虫与蜘蛛打近处敌人。"},
    [19]={"顾家男人","以撒","用跟班集中火力，避开贴脸的敌人。"},
    [20]={"纯粹主义者","妈心／它还活着！","没有宝箱房，留意商店和其他成长来源。"},
    [21]={"超超超超超超超超大号","妈心／它还活着！","超大楼层先找首领，少清非必要房间。"},
    [22]={"速度！","妈心／它还活着！","时间紧迫，优先找首领房。"},
    [23]={"蓝色爆破手","撒但","利用自爆开路，练习控制爆炸距离。"},
    [24]={"付费游玩","以撒","进房要花钱，避免无意义的绕路。"},
    [25]={"有点良心","妈心／它还活着！","回血受限，献血前先算剩余血量。"},
    [26]={"我统治！","超级撒但","预留通往超级撒但的进门手段。"},
    [27]={"脑子！","???","脑子爆炸有延迟，瞄准后迅速走开。"},
    [28]={"骄傲日！","妈心／它还活着！","随机变化时优先保血，先熟悉攻击方式。"},
    [29]={"俄南的连击","以撒","射失会反伤，确认命中再开火。"},
    [30]={"守护者","妈心／它还活着！","优先清理冲向保护目标的敌人。"},
    [31]={"倒着来","逆向返回第一层","路线倒序推进，每层找向上的出口。"},
    [32]={"愚人节","妈心／它还活着！","多用主动恢复，别凭外观判断掉落物。"},
    [33]={"宝可梦！","以撒","让捕获的敌人挡枪，自己留安全站位。"},
    [34]={"极难","超级撒但","回血稀少，优先规避伤害。"},
    [35]={"乒乓","???","弹幕会反弹，避免被堵在墙角。"},
    [36]={"粪便人","妈腿","借友方大便分散火力。"},
    [37]={"血腥玛丽","撒但","留应急护盾和恢复给换层。"},
    [38]={"火之洗礼","以撒","靠主动道具与魂火清房，优先充能。"},
    [39]={"以撒的觉醒","母亲","交替使用剑的挥砍和蓄力，留好替代层资源。"},
    [40]={"重影","妈心／它还活着！","双倍首领先打威胁较高的一只。"},
    [41]={"异食癖","以撒","多利用饰品提供的生存或火力增益。"},
    [42]={"烫手山芋","撒但","看好引信，扔出遗骸后退开。"},
    [43]={"卡牌戏法！","妈腿","靠卡牌清房，为下一房保留攻击牌。"},
    [44]={"红色救赎","母亲","红钥匙次数有限，谨慎开红房。"},
    [45]={"删除此项","???","随机道具效果不可预期，出现危险连锁时先停手观察。"},
}
local function practiceFields(player, level, room, roomType, dice, count, rare, now)
    local challenge = challengeBriefs[game.Challenge or 0]
    local forms, method = incompleteForms(player)
    local deals = game.GetDevilRoomDeals and game:GetDevilRoomDeals()
    local soul, red = readGuideInt(player, "GetSoulHearts"), readGuideInt(player, "GetHearts")
    local greed = game.IsGreedMode and game:IsGreedMode() or game.Difficulty == 2 or game.Difficulty == 3
    local jam = greed and readGuideInt(player, "GetGreedDonationBreakChance") or -1
    local ascent = level and level.IsAscent and level:IsAscent()
    local stage, kind = readGuideInt(level, "GetStage"), readGuideInt(level, "GetStageType")
    local hint = not ascent and ((stage == 6 and kind >= 4) or (player.HasCollectible and player:HasCollectible(550, true)))
    local exposed = not greed and red > 0 and soul == 0
    return " transformations=" .. forms .. " transformationsMethod=" .. method
        .. " unvisitedSpecialRooms=" .. unvisitedSpecials(level, now)
        .. " currentRoomMeta=" .. roomType .. ":" .. count .. ":" .. dice
        .. " devilDealLocked=" .. (deals and (deals > 0 and "1" or "0") or "?")
        .. " redHeartExposed=" .. ((soul < 0 or red < 0) and "?" or exposed and "1" or "0")
        .. " greedJamChance=" .. jam .. " needAscentTrinketHint=" .. (hint and "1" or "0")
        .. " taintedIsaacSafeDropIds=" .. safeDrops(player)
        .. " rareConsumables=" .. (#rare > 0 and table.concat(rare, ",") or "-")
        .. " challengeGoal=" .. (game.Challenge or 0)
        .. " challengeName=" .. wireText(challenge and challenge[1]) .. " challengeBoss=" .. wireText(challenge and challenge[2])
        .. " challengeRules=" .. wireText(challenge and challenge[3]) .. practiceSnapshot(player, level)
end


-- Overlay read-only supplements. History is a lower bound when continuing an old run.
local overlayHistory = {skips=0, partial=true}
local function observePlanetFloor(level)
    if not running or not level or not level.GetRooms then return end
    local stage = readGuideInt(level, "GetStage")
    local seed = readGuideInt(level, "GetDungeonPlacementSeed")
    local key = stage .. ":" .. readGuideInt(level,"GetStageType") .. ":" .. seed
    if overlayHistory.key and overlayHistory.key ~= key then
        overlayHistory.skips = overlayHistory.skips + math.max(0, (overlayHistory.available or 0) - (overlayHistory.visited or 0))
        overlayHistory.available, overlayHistory.visited = 0, 0
    end
    overlayHistory.key = key
    if stage < 1 or stage > 6 or game.Challenge and game.Challenge > 0 or game.IsGreedMode and game:IsGreedMode() then return end
    if level.IsAscent and level:IsAscent() then return end
    local rooms = level:GetRooms()
    if not rooms or not rooms.Size or not rooms.Get then return end
    local available, visited = 0, 0
    for i=0, math.min(rooms.Size,169)-1 do
        local d=rooms:Get(i)
        if d and d.Data and d.Data.Type==4 then
            available=available+1
            if (d.VisitedCount or 0)>0 then visited=visited+1 end
        end
    end
    overlayHistory.available, overlayHistory.visited = available, visited
end
local formDetailsInventory, formDetailsCache
local function detailedForms(player)
    local active, own, members = {}, {}, {}
    local config = Isaac.GetItemConfig()
    if formDetailsInventory == guideInventory and formDetailsCache then
        for _, entry in ipairs(practiceForms) do
            local form=PlayerForm and PlayerForm[entry[2]]
            if form and player.HasPlayerForm and player:HasPlayerForm(form) then active[#active+1]=entry[1] end
        end
        return " activeForms="..(#active>0 and table.concat(active,",") or "-")..formDetailsCache
    end
    local unique = {}
    for id in guideInventory:gmatch("%d+") do unique[tonumber(id)]=true end
    for _, entry in ipairs(practiceForms) do
        local form = PlayerForm and PlayerForm[entry[2]]
        if form and player.HasPlayerForm and player:HasPlayerForm(form) then active[#active+1]=entry[1] end
        local count, ids = 0, {}
        for id in pairs(unique) do
            local item = config and config.GetCollectible and config:GetCollectible(id)
            if item and type(item.Tags)=="number" and item.Tags & (1 << entry[3]) ~= 0 then count=count+1 end
        end
        for id,tags in pairs(practiceFormSeen) do
            if tags & (1 << entry[3]) ~= 0 then ids[#ids+1]=id end
        end
        table.sort(ids)
        if count>0 then own[#own+1]=entry[1]..":"..count end
        local subset={}
        for i=1, math.min(12,#ids) do subset[i]=tostring(ids[i]) end
        if #subset>0 then members[#members+1]=entry[1]..":"..table.concat(subset,".") end
    end
    local function list(t) return #t>0 and table.concat(t,",") or "-" end
    formDetailsInventory = guideInventory
    formDetailsCache = " ownedForms="..list(own).." formItems="..list(members)
    return " activeForms="..list(active)..formDetailsCache
end
local function overlayFields(player, level)
    observePlanetFloor(level)
    local chance = -1
    if level and level.GetPlanetariumChance then
        local ok,value=pcall(level.GetPlanetariumChance,level)
        if ok and type(value)=="number" and value>=0 and value<=1 then chance=math.floor(value*10000+0.5) end
    end
    local passives, capacity = -1, -1
    if readGuideInt(player,"GetPlayerType")==21 and guideInventory~="?" then
        passives=0
        local config=Isaac.GetItemConfig()
        for value in guideInventory:gmatch("%d+") do
            local item=config:GetCollectible(tonumber(value))
            if tonumber(value)~=619 and item and item.Type~=3 and not (item.HasTags and ItemConfig and ItemConfig.TAG_QUEST and item:HasTags(ItemConfig.TAG_QUEST)) then passives=passives+1 end
        end
        capacity=player.HasCollectible and player:HasCollectible(619,true) and 12 or 8
    end
    local function state(key)
        local f=GameStateFlag and GameStateFlag[key]
        if f==nil or not game.GetStateFlag then return "?" end
        local ok,value=pcall(game.GetStateFlag,game,f)
        return ok and type(value)=="boolean" and (value and "1" or "0") or "?"
    end
    local shopkeeper="?"
    if Isaac.FindByType and EntityType and EntityType.ENTITY_SHOPKEEPER then
        shopkeeper="0"
        for _,e in ipairs(Isaac.FindByType(EntityType.ENTITY_SHOPKEEPER,-1)) do
            if not e.IsDead or not e:IsDead() then shopkeeper="1";break end
        end
    end
    local telescope=readGuideInt(player,"GetTrinketMultiplier",152)
    return " curses="..readGuideInt(level,"GetCurses").." planetChance="..chance
        .." planetSkipped="..overlayHistory.skips.." skipPartial="..(overlayHistory.partial and "1" or "0")
        .." passiveCount="..passives.." passiveCapacity="..capacity
        .." devilVisited="..state("STATE_DEVILROOM_VISITED").." devilSpawned="..state("STATE_DEVILROOM_SPAWNED")
        .." shopkeeper="..shopkeeper.." telescope="..(telescope<0 and "?" or telescope>0 and "1" or "0")
        ..detailedForms(player)
end

local function guideFields(player, level, now)
    local room = game.GetRoom and game:GetRoom()
    if not room or not room.GetType then return "" end
    local roomType = room:GetType()
    local clear = room.IsClear and (room:IsClear() and "1" or "0") or "?"
    local desc = level and level.GetCurrentRoomDesc and level:GetCurrentRoomDesc()
    local dice, pickups, prices, trinkets, cards, pills, active, rare = -1, {}, {}, {}, {}, {}, {}, {}
    local slots, shopstock = {}, {}
    local pool = game.GetItemPool and game:GetItemPool()
    for i = 0, 3 do
        if i < 2 then trinkets[#trinkets + 1] = readGuideInt(player, "GetTrinket", i) end
        cards[#cards + 1] = readGuideInt(player, "GetCard", i)
        active[#active + 1] = readGuideInt(player, "GetActiveItem", i)
        local pill = readGuideInt(player, "GetPill", i)
        local color = pill > 0 and pill & 2047 or pill
        local effect = color > 0 and pool and pool.IsPillIdentified and pool:IsPillIdentified(color)
            and readGuideInt(pool, "GetPillEffect", color, player) or -1
        pills[#pills + 1] = pill .. ":" .. effect
    end
    if Isaac.FindByType and EntityType and PickupVariant then
        local blind = level and level.GetCurses and LevelCurse and (level:GetCurses() & LevelCurse.CURSE_OF_BLIND ~= 0)
        for _, ent in ipairs(Isaac.FindByType(EntityType.ENTITY_PICKUP, -1)) do
            local p = ent.ToPickup and ent:ToPickup() or ent
            if #shopstock < 64 and p.IsShopItem and p:IsShopItem() and type(p.Price) == "number" and type(p.SubType) == "number" then
                shopstock[#shopstock + 1] = p.Variant .. ":" .. p.SubType .. ":" .. p.Price
            end
            if p.Variant == 300 and type(p.SubType) == "number" and #rare < 24 and
                ((p.SubType >= 56 and p.SubType <= 77) or (p.SubType >= 81 and p.SubType <= 97) or
                p.SubType == 33 or p.SubType == 34 or p.SubType == 41 or p.SubType == 42 or p.SubType == 43) then rare[#rare + 1] = p.SubType end
            if p.Variant == PickupVariant.PICKUP_COLLECTIBLE and (p.SubType or 0) > 0 and not blind and not (p.IsBlind and p:IsBlind()) then
                if #prices < 40 and type(p.Price) == "number" and p.Price ~= 0 then prices[#prices + 1] = p.SubType .. ":" .. p.Price end
            elseif #pickups < 128 and (not p.IsShopItem or not p:IsShopItem()) then
                local v = p.Variant
                if (v == 10 or v == 20 or v == 30 or v == 40 or v == 42 or v == 70 or v == 90 or v == 300) and type(p.SubType) == "number" then
                    pickups[#pickups + 1] = v .. ":" .. p.SubType
                end
            end
        end
    end
    if Isaac.FindByType and EntityType and EntityType.ENTITY_SLOT then
        local seen = {}
        for _, ent in ipairs(Isaac.FindByType(EntityType.ENTITY_SLOT, -1)) do
            local state, variant = ent.State, ent.Variant
            if #slots < 32 and variant and not seen[variant] and state ~= 17 and state ~= 18 and state ~= 30 and state ~= 34 then
                seen[variant] = true; slots[#slots + 1] = variant
            end
        end
    end
    if roomType == 21 then
        if desc and desc.Data and type(desc.Data.Subtype) == "number" and desc.Data.Subtype >= 1 and desc.Data.Subtype <= 6 then dice = desc.Data.Subtype end
        if Isaac.FindByType and EffectVariant and EffectVariant.DICE_FLOOR then
            local die = Isaac.FindByType(EntityType.ENTITY_EFFECT, EffectVariant.DICE_FLOOR)[1]
            local sprite = die and die.GetSprite and die:GetSprite()
            local points = sprite and sprite.GetAnimation and tonumber(sprite:GetAnimation())
            if points and points >= 1 and points <= 6 then dice = points end
        end
    end
    local key = floorAndSacrificeRoom()
    local count = (roomType == 13 and key and sacrificesByRoom[key]) or (roomType ~= 13 and lastSacrificeRoom and sacrificesByRoom[lastSacrificeRoom]) or 0
    local effects = player.GetEffects and player:GetEffects()
    local shield = readGuideInt(effects, "GetCollectibleEffectNum", mantle)
    local black = -1
    if player.GetBlackHearts and player.GetSoulHearts then
        black = 0
        local soul, mask = player:GetSoulHearts(), player:GetBlackHearts()
        for slot = 0, math.min(31, math.ceil(soul / 2) - 1) do
            if (mask & (1 << slot)) ~= 0 then black = black + math.min(2, soul - slot * 2) end
        end
    end
    local seeds = game.GetSeeds and game:GetSeeds()
    local start = readGuideInt(seeds, "GetStartSeed")
    if start ~= -1 then start = start & 0xffffffff end
    local dealDoor = 0
    if roomType == 5 and room.GetDoor and room.IsClear and room:IsClear() then
        for slot = 0, 7 do
            local door = room:GetDoor(slot)
            if door and (door.TargetRoomType == 14 or door.TargetRoomType == 15) then dealDoor = door.TargetRoomType; break end
        end
    end
    local function list(values) return #values > 0 and table.concat(values, ",") or "-" end
    return " roomtype=" .. roomType .. " clear=" .. clear .. " dice=" .. dice .. " sacrifice=" .. count
        .. " sacpartial=" .. (sacrificeHistoryPartial and "1" or "0") .. " index=" .. (desc and desc.GridIndex or -1)
        .. " roomseed=" .. readGuideInt(room, "GetDecorationSeed")
        .. " owned=" .. guideInventory .. " active=" .. list(active) .. " trinkets=" .. list(trinkets) .. " cards=" .. list(cards) .. " pillslots=" .. list(pills)
        .. " red=" .. readGuideInt(player, "GetHearts") .. " gsoul=" .. readGuideInt(player, "GetSoulHearts") .. " blackcount=" .. black
        .. " bones=" .. readGuideInt(player, "GetBoneHearts") .. " rotten=" .. readGuideInt(player, "GetRottenHearts") .. " shield=" .. shield
        .. " dmg=" .. math.floor((player.Damage or 0) * 100) .. " delay=" .. math.floor((player.MaxFireDelay or 0) * 100)
        .. " move=" .. math.floor((player.MoveSpeed or 0) * 100) .. " luck=" .. math.floor((player.Luck or 0) * 100)
        .. " shotspeed=" .. (type(player.ShotSpeed) == "number" and math.floor(player.ShotSpeed * 100) or -1)
        .. " slots=" .. list(slots) .. " shopstock=" .. list(shopstock) .. " steamSales=" .. readGuideInt(player,"GetCollectibleNum",64,true)
        .. " pickups=" .. list(pickups) .. " prices=" .. list(prices) .. " topology=" .. guideTopology(level, room, desc, now)
        .. " startseed=" .. start .. " dealdoor=" .. dealDoor .. " bossid=" .. readGuideInt(room, "GetBossID")
        .. practiceFields(player, level, room, roomType, dice, count, rare, now)
        .. overlayFields(player, level)
end


local function roomIntel()
    if not v3Command or not nonce or not pending or not singlePlayer() then return end
    local now = Isaac.GetTime()
    if now < intelAt then return end
    intelAt = now + 800
    local level = game.GetLevel and game:GetLevel()
    local deals = game.GetDevilRoomDeals and game:GetDevilRoomDeals()
    local ok, extra = pcall(guideFields, Isaac.GetPlayer(0), level, now)
    local packet = "[IsaacPanel] DATA_V3 event=intel run=" .. runKey .. " token=" .. nonce
        .. " pills=" .. identifiedPills(Isaac.GetPlayer(0))
        .. " devil=" .. (deals and (deals > 0 and "1" or "0") or "?")
        .. " treasure=" .. visitedTreasureRoom(level)
        .. trackerFields(Isaac.GetPlayer(0), deals)
        .. (ok and extra or "")
    if intelLast ~= packet or now >= intelSent + 4000 then
        intelLast, intelSent = packet, now
        Isaac.DebugString(packet)
    end
end

local function roomTelemetry()
    if not nonce or not pending or not singlePlayer() or not Isaac.FindByType or not PickupVariant then return end
    local now = Isaac.GetTime()
    if now < roomAt then return end
    roomAt = now + 850
    local level = game.GetLevel and game:GetLevel()
    local blind = level and level.GetCurses and LevelCurse and (level:GetCurses() & LevelCurse.CURSE_OF_BLIND ~= 0)
    local ids, publicIds, revealed = {}, {}, false
    for _, entity in ipairs(Isaac.FindByType(EntityType.ENTITY_PICKUP, PickupVariant.PICKUP_COLLECTIBLE)) do
        local id = entity.SubType
        if id and id > 0 and id <= 1000000 then
            local pickup = entity.ToPickup and entity:ToPickup() or entity
            local hidden = blind or (pickup.IsBlind and pickup:IsBlind())
            ids[#ids + 1] = hidden and not revealBlind and 0 or id
            publicIds[#publicIds + 1] = hidden and 0 or id
            if hidden and revealBlind then revealed = true end
        end
    end
    table.sort(ids)
    local encoded = #ids == 0 and "-" or table.concat(ids, ",", 1, math.min(#ids, 128))
    local context = roomContext(level, now)
    table.sort(publicIds)
    local publicEncoded = #publicIds == 0 and "-" or table.concat(publicIds, ",", 1, math.min(#publicIds, 128))
    local header = nonce .. " " .. runKey .. " "
    local packet = header .. publicEncoded
    if context then
        packet = header .. string.format("%d %d %d %d %d %d %d %d %d %s %s", context.floor, context.index, context.seed,
            context.stage, context.stageType, context.bombs, context.keys, context.phase, context.roomType, publicEncoded, inventory)
    end
    local heartbeat = packet ~= previousRoom or now >= roomSentAt + 8000
    if heartbeat then
        previousRoom, roomSentAt = packet, now
        -- Older panels only read the original room packet.
        Isaac.DebugString("[IsaacPanel] ROOM_V1 " .. header .. publicEncoded)
        if context then Isaac.DebugString("[IsaacPanel] ROOM_V2 " .. packet) end
    end
    pcall(sendAdvice, ids, encoded, context, heartbeat, revealed)
end

local function hex(text, limit)
    if type(text) ~= "string" then return "" end
    return (text:sub(1, limit):gsub(".", function(char) return string.format("%02x", char:byte()) end))
end

local modNext = 0
local function modText(value, limit)
    if type(value) ~= "string" or #value == 0 then return "?" end
    local endAt = math.min(#value, limit)
    -- Keep a UTF-8 character intact if a long name or description hits the packet limit.
    if endAt < #value then
        while endAt > 0 and value:byte(endAt + 1) >= 128 and value:byte(endAt + 1) < 192 do endAt = endAt - 1 end
    end
    return endAt > 0 and hex(value, endAt) or "?"
end

local function reportMods()
    if not running or not v3Command or not nonce or not pending or modSent == nonce then return end
    local now = Isaac.GetTime()
    if now < modNext then return end
    modNext = now + 500
    local config = Isaac.GetItemConfig()
    local maxItem, itemsKnown = configLimit(config, "GetCollectibles", 732)
    local maxTrinket, trinketsKnown = configLimit(config, "GetTrinkets", 189)
    local itemCount, trinketCount = math.max(0, maxItem - 732), math.max(0, maxTrinket - 189)
    local total = itemCount + trinketCount
    if modCursor == 1 then
        Isaac.DebugString(string.format("[IsaacPanel] DATA_V3 event=modbegin run=%s token=%s count=%d", runKey, nonce, total))
    end
    for _ = 1, 48 do
        if modCursor > total then
            modSent = nonce
            Isaac.DebugString(string.format("[IsaacPanel] DATA_V3 event=modend run=%s token=%s count=%d complete=%d",
                runKey, nonce, modReported, itemsKnown and trinketsKnown and not modReadFailed and 1 or 0))
            break
        end
        local kind = modCursor <= itemCount and 0 or 1
        local id = kind == 0 and modCursor + 732 or modCursor - itemCount + 189
        modCursor = modCursor + 1
        local ok, item = pcall(function()
            if kind == 0 then return config:GetCollectible(id) end
            return config:GetTrinket(id)
        end)
        if not ok then modReadFailed = true end
        if ok and item and type(item.Name) == "string" and item.Name ~= "" then
            modReported = modReported + 1
            Isaac.DebugString(string.format("[IsaacPanel] DATA_V3 event=moditem run=%s token=%s id=%d kind=%d quality=%d type=%d name=%s description=%s gfx=%s",
                runKey, nonce, id, kind, item.Quality or -1, item.Type or 0, modText(item.Name, 256), modText(item.Description, 512), modText(item.GfxFileName, 256)))
        end
    end
end

local function dumpItemLocks()
    if not Isaac.GetItemConfig then return end
    local config = Isaac.GetItemConfig()
    local values, types = {}, {}
    for id = 1, 732 do
        local item = config:GetCollectible(id)
        if item and type(item.Type) == "number" then
            types[#types + 1] = id .. ":" .. item.Type
            if #types >= 48 then
                Isaac.DebugString("[IsaacPanel] TYPES " .. table.concat(types, ","))
                types = {}
            end
        end
        if item and type(item.AchievementID) == "number" then
            values[#values + 1] = id .. ":" .. item.AchievementID
            if #values >= 32 then
                Isaac.DebugString("[IsaacPanel] ITEMS " .. table.concat(values, ","))
                values = {}
            end
        end
    end
    if #values > 0 then Isaac.DebugString("[IsaacPanel] ITEMS " .. table.concat(values, ",")) end
    if #types > 0 then Isaac.DebugString("[IsaacPanel] TYPES " .. table.concat(types, ",")) end
end

local function fromPlayer(source)
    local entity = source and source.Entity
    for _ = 1, 8 do
        if not entity then return false end
        if entity.Type == EntityType.ENTITY_PLAYER then return true end
        entity = entity.SpawnerEntity or entity.Parent
    end
    return false
end

mod:AddCallback(ModCallbacks.MC_POST_GAME_STARTED, function(_, continued)
    running, continuedRun = true, continued == true
    overlayHistory = {skips=0, partial=continued == true}
    formDetailsInventory, formDetailsCache = nil, nil
    practiceFormSeen, damageCandidate, lethalSource, specialCache, specialAt = {}, nil, nil, "-", 0
    tracker = {bosses={}, clean=0, noHeart=0, partial=continued == true, partialFloor=continued == true}
    telemetryAt, previousSnapshot = 0, nil
    roomAt, roomSentAt, previousRoom = 0, 0, nil
    intelAt, intelLast, intelSent = 0, nil, 0
    inventoryAt, inventory, guideInventory = 0, "?", "?"
    guideMap, guideMapKey, guideMapAt, seenDoors, guideFloor = "?", nil, 0, {}, nil
    sacrificeHistoryPartial = continued == true
    formSeen, sacrificesByRoom = {}, {}
    sacrificeFloor, lastSacrificeRoom, previousAdvice, v3Command = nil, nil, nil, false
    nonce, lastTick, nextPoll, lastAck = nil, nil, 0, nil
    mask, speed, appliedSpeed, fireRate, appliedFireRate, pending, freezeAt, ownedMantle = 0, 0, 0, 0, 0, nil, nil, nil
    runNumber = runNumber + 1
    runKey = string.format("%d-%d", Isaac.GetTime(), runNumber)
    queuedGrant, lastGrant, queuedAction, lastAction, lastSafety = nil, nil, nil, nil, nil
    Isaac.DebugString("[IsaacPanel] RUN_STARTED")
    Isaac.DebugString("[IsaacPanel] GRANT_V2 " .. runKey)
    Isaac.DebugString("[IsaacPanel] DATA_V3 event=hello run=" .. runKey .. " guard=1 edition=" .. edition .. " continuing=" .. (continuedRun and "1" or "0") .. " fireRate=1 bridge=" .. bridgeVersion)
    pcall(dumpItemLocks)
end)
-- Give damage flags precedence over an incidental source entity. Keep named wire values
-- compatible with old panels and only publish them after a confirmed death.
local function classifyDamage(flags, source)
    local function has(name)
        local bit = DamageFlag and DamageFlag[name]
        return bit ~= nil and flags & bit ~= 0
    end
    if has("DAMAGE_CURSED_DOOR") then return "cursed_door" end
    if has("DAMAGE_CHEST") then return "spiked_chest" end
    if has("DAMAGE_SPIKES") then
        local room = game.GetRoom and game:GetRoom()
        return room and room.GetType and room:GetType() == 13 and "sacrifice_spikes" or "spikes"
    end
    if has("DAMAGE_FIRE") then return "fire" end
    if has("DAMAGE_TNT") then return "tnt" end
    if has("DAMAGE_EXPLOSION") then return "explosion" end
    if has("DAMAGE_ACID") then return "acid" end
    if has("DAMAGE_POISON_BURN") then return "poison" end
    if has("DAMAGE_PITFALL") then return "pitfall" end
    local attacker = source and source.Entity
    if attacker and attacker.Type == 6 then
        if attacker.Variant == 2 then return "blood_machine" end
        if attacker.Variant == 5 then return "devil_beggar" end
    end
    if has("DAMAGE_IV_BAG") then return "iv_bag" end
    if has("DAMAGE_DEVIL") then return "devil_deal" end
    if has("DAMAGE_RED_HEARTS") then
        return has("DAMAGE_INVINCIBLE") and "blood_payment" or "self_item"
    end
    if attacker and attacker.Type == 4 then return "explosion" end
    -- Resolve a projectile/effect back to its shooter, retaining direct monster contact.
    for _ = 1, 6 do
        if not attacker or (attacker.Type ~= 2 and attacker.Type ~= 7 and attacker.Type ~= 8 and attacker.Type ~= 9 and attacker.Type ~= 1000) then break end
        local parent = attacker.SpawnerEntity or attacker.Parent
        if not parent or parent == attacker then break end
        attacker = parent
    end
    if attacker then
        if attacker.Type == 1 then return "self_item" end
        return "entity:" .. (attacker.Type or 0) .. ":" .. (attacker.Variant or 0) .. ":" .. (attacker.SubType or 0)
    end
    if has("DAMAGE_CRUSH") then return "crush" end
    return "trap_or_unknown"
end

local function endRun()
    if not running then return end
    if nonce and runKey and singlePlayer() then
        pcall(function()
            local player = Isaac.GetPlayer(0)
            if player.IsDead and player:IsDead() and damageCandidate then lethalSource = damageCandidate else lethalSource = nil end
            Isaac.DebugString("[IsaacPanel] DATA_V3 event=summary run=" .. runKey .. " token=" .. nonce
                .. practiceSnapshot(player, game.GetLevel and game:GetLevel()) .. " owned=" .. guideInventory)
        end)
    end
    fireRate = 0
    syncFireRate()
    tracker = nil
    running, queuedGrant, queuedAction, runKey = false, nil, nil, nil
    mask, speed, fireRate, pending = 0, 0, 0, nil
    Isaac.DebugString("[IsaacPanel] RUN_ENDED")
end
mod:AddCallback(ModCallbacks.MC_PRE_GAME_EXIT, endRun)
if ModCallbacks.MC_POST_GAME_END then mod:AddCallback(ModCallbacks.MC_POST_GAME_END, endRun) end
mod:AddCallback(ModCallbacks.MC_POST_RENDER, function()
    readPanel()
    sendSafety()
    telemetry()
    pcall(roomTelemetry)
    pcall(roomIntel)
    pcall(reportMods)
end)
mod:AddCallback(ModCallbacks.MC_POST_UPDATE, function()
    update()
    if running and damageCandidate and singlePlayer() then
        local player = Isaac.GetPlayer(0)
        if player.IsDead and player:IsDead() then lethalSource = damageCandidate
        elseif player.IsDead then lethalSource = nil end
    end
    if running and tracker then trackerFloor(); confirmTrackedHeart() end
end)
if ModCallbacks.MC_PRE_SPAWN_CLEAN_AWARD then mod:AddCallback(ModCallbacks.MC_PRE_SPAWN_CLEAN_AWARD, trackBossRoom) end
if ModCallbacks.MC_POST_NPC_DEATH then mod:AddCallback(ModCallbacks.MC_POST_NPC_DEATH, trackFinalEnemy) end
if ModCallbacks.MC_PRE_PICKUP_COLLISION and PickupVariant and PickupVariant.PICKUP_HEART then
    mod:AddCallback(ModCallbacks.MC_PRE_PICKUP_COLLISION, trackHeartCollision, PickupVariant.PICKUP_HEART)
end
if ModCallbacks.MC_POST_NEW_LEVEL then mod:AddCallback(ModCallbacks.MC_POST_NEW_LEVEL, function()
    pcall(observePlanetFloor, game.GetLevel and game:GetLevel())
    sacrificeFloor, sacrificesByRoom, lastSacrificeRoom, sacrificeHistoryPartial, specialAt = nil, {}, nil, false, 0
end) end
mod:AddCallback(ModCallbacks.MC_POST_NEW_ROOM, function()
    if running and tracker then confirmTrackedHeart(); trackerFloor() end
    pcall(observePlanetFloor, game.GetLevel and game:GetLevel())
    ownedMantle = nil
    specialAt = 0
    roomAt, intelAt, inventoryAt, guideMapAt = 0, 0, 0, 0
end)
mod:AddCallback(ModCallbacks.MC_EVALUATE_CACHE, function(_, player, flag)
    if not singlePlayer() then return end
    if flag == CacheFlag.CACHE_SPEED then
        if speed == 1 then player.MoveSpeed = math.max(player.MoveSpeed, 1.75) end
        if speed == 2 then player.MoveSpeed = math.max(player.MoveSpeed, 2.00) end
    elseif flag == CacheFlag.CACHE_FIREDELAY and fireRate > 0 then
        local targetDelay = ({2.75, 1.0, 0.0})[fireRate]
        -- Preserve a naturally faster baseline, without assigning a negative delay.
        if targetDelay and player.MaxFireDelay >= 0 then
            player.MaxFireDelay = math.min(player.MaxFireDelay, targetDelay)
        end
    end
end)
mod:AddCallback(ModCallbacks.MC_ENTITY_TAKE_DMG, function(_, target, amount, flags, source)
    if not singlePlayer() or amount <= 0 or flags & DamageFlag.DAMAGE_FAKE ~= 0 then return end
    if target.Type == EntityType.ENTITY_PLAYER then
        if enabled(1) then return false end
        if tracker then trackerFloor(); tracker.hurt, tracker.clean = true, 0 end
        recordSacrifice(target, flags, source)
        damageCandidate = classifyDamage(flags, source)
    elseif enabled(128) and target:IsVulnerableEnemy() and fromPlayer(source) then
        target.HitPoints = math.min(target.HitPoints, amount)
    end
end)
-- Menu APIs exist only in extension-enabled environments; never infer the highlighted character.
if ModCallbacks.MC_MAIN_MENU_RENDER and CharacterMenu and MenuManager then
    local menuAt=0
    mod:AddCallback(ModCallbacks.MC_MAIN_MENU_RENDER,function()
        if running or Isaac.GetTime()<menuAt then return end
        menuAt=Isaac.GetTime()+1000
        local ok,player=pcall(function()
            if MenuManager.GetActiveMenu() ~= (MainMenuType and MainMenuType.CHARACTER or 5) then return -1 end
            if CharacterMenu.GetActiveStatus and CharacterMenu.GetActiveStatus()==2 then return -1 end
            return CharacterMenu.GetSelectedCharacterPlayerType()
        end)
        if not ok or type(player)~="number" or player<0 or player>40 then player=-1 end
        Isaac.DebugString("[IsaacPanel] DATA_V3 event=menu bridge="..bridgeVersion.." player="..player)
    end)
end
Isaac.DebugString("[IsaacPanel] BRIDGE_LOADED")
