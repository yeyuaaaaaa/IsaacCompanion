from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / 'lua_test_deps'))
from lupa.lua53 import LuaRuntime

STUB = r'''
raw = ""; now = 0; lines = {}; callbacks = {}; num = 1
local mod = {}
function mod:AddCallback(k,f) callbacks[k]=f end
function mod:LoadData() return raw end
function RegisterMod(...) return mod end
ModCallbacks = {MC_POST_GAME_STARTED=1,MC_PRE_GAME_EXIT=2,MC_POST_RENDER=3,MC_POST_UPDATE=4,MC_EVALUATE_CACHE=5,MC_ENTITY_TAKE_DMG=6,MC_POST_NEW_ROOM=7,MC_POST_GAME_END=8}
CacheFlag={CACHE_SPEED=1}; CollectibleType={COLLECTIBLE_HOLY_MANTLE=313,COLLECTIBLE_SCHOOLBAG=534}
EntityType={ENTITY_PLAYER=1}; DamageFlag={DAMAGE_FAKE=2097152}
ItemType={ITEM_PASSIVE=1,ITEM_ACTIVE=3,ITEM_FAMILIAR=4}
local items={[1]={Type=1},[8]={Type=4},[33]={Type=3,MaxCharges=6}}
fx={count=0}
function fx:GetCollectibleEffectNum() return self.count end
function fx:AddCollectibleEffect() self.count=self.count+1 end
function fx:RemoveCollectibleEffect() self.count=self.count-1 end
p={Type=1,Hearts=2,Coins=1,Bombs=2,Keys=3,MoveSpeed=1.1,charge=0}
function p:ToPlayer() return self end
function p:GetEffects() return fx end
function p:GetHearts() return self.Hearts end
function p:GetEffectiveMaxHearts() return 6 end
function p:AddHearts(x) self.Hearts=self.Hearts+x end
function p:GetNumCoins() return self.Coins end
function p:GetMaxCoins() return 99 end
function p:AddCoins(x) self.Coins=self.Coins+x end
function p:GetNumBombs() return self.Bombs end
function p:AddBombs(x) self.Bombs=self.Bombs+x end
function p:GetNumKeys() return self.Keys end
function p:AddKeys(x) self.Keys=self.Keys+x end
function p:GetActiveItem(s) return s==0 and (self.active or 33) or (s==1 and (self.secondary or 0) or 0) end
function p:HasCollectible(id) return id==534 and self.schoolbag or false end
function p:AddCollectible(id,charge,first,slot) self.given=(self.given or 0)+1; self.lastItem=id; self.lastCharge=charge; self.lastSlot=slot end
function p:FullCharge() self.charge=1 end
function p:AddCacheFlags() end
function p:EvaluateItems() self.MoveSpeed=1.1; callbacks[5](mod,self,1) end
function p:GetPtrHash() return 11 end
game={TimeCounter=100}
function game:GetNumPlayers() return num end
function Game() return game end
Isaac={GetTime=function() return now end,DebugString=function(s) table.insert(lines,s) end,GetPlayer=function() return p end}
Isaac.GetItemConfig=function() return {GetCollectible=function(_,id) return items[id] end} end
function GetPtrHash() return 11 end
function invoke(i,...) return callbacks[i](mod,...) end
function sample(s) now=now+600; raw=s; invoke(3); invoke(4) end
'''

class BridgeTest(unittest.TestCase):
    def setUp(self):
        self.lua = LuaRuntime()
        self.lua.execute(STUB)
        self.lua.execute("""
            ModCallbacks.MC_PRE_SPAWN_CLEAN_AWARD=9
            ModCallbacks.MC_POST_NPC_DEATH=10
            ModCallbacks.MC_PRE_PICKUP_COLLISION=11
            ModCallbacks.MC_POST_NEW_LEVEL=12
            PickupVariant={PICKUP_HEART=10}
        """)
        self.lua.execute((Path(__file__).resolve().parents[1] / 'bridge' / 'main.lua').read_text(encoding='utf-8'))
        self.lua.execute('PickupVariant=nil; invoke(1)')

    def run_lua(self, code):
        return self.lua.execute(code)

    def enable(self, mask=255, speed=1):
        for tick in (1,2):
            self.run_lua(f'sample("ISAAC_PANEL_1 1234abcd {tick} 5 {mask} {speed}")')

    def test_run_eligibility_fields_are_readonly_and_unknown_safe(self):
        self.run_lua('''
            seeds = {}
            function game:GetSeeds() return seeds end
            function seeds:IsCustomRun() return true end
            function game:GetVictoryLap() return 2 end
        ''')
        self.enable(0, 0)
        packet = self.run_lua('for i=#lines,1,-1 do if lines[i]:find("event=safety",1,true) then return lines[i] end end')
        self.assertIn('customRun=1 victoryLap=2', packet)
        self.run_lua('function seeds:IsCustomRun() return false end; function game:GetVictoryLap() return 0 end; now=now+1300; sample("ISAAC_PANEL_1 1234abcd 3 5 0 0")')
        packet = self.run_lua('for i=#lines,1,-1 do if lines[i]:find("event=safety",1,true) then return lines[i] end end')
        self.assertIn('customRun=0 victoryLap=0', packet)
        self.run_lua('game.GetSeeds=nil; game.GetVictoryLap=nil; now=now+1300; sample("ISAAC_PANEL_1 1234abcd 4 5 0 0")')
        packet = self.run_lua('for i=#lines,1,-1 do if lines[i]:find("event=safety",1,true) then return lines[i] end end')
        self.assertIn('customRun=? victoryLap=-1', packet)
        self.assertEqual(self.run_lua('return p.Hearts'), 2)

    def test_mod_metadata_and_legacy_itemconfig_failure(self):
        self.run_lua('''
            function Isaac.GetItemConfig()
                return { GetCollectibles=function() return {Size=734} end,
                    GetTrinkets=function() error("unavailable") end,
                    GetCollectible=function(_, id)
                        if id==733 then return {Name="Mod Item", Description="Example", Quality=4, Type=1, GfxFileName="gfx/items/a.png"} end
                    end }
            end
            sample("ISAAC_PANEL_3 token=1234abcd tick=1 revision=0 mask=0 speed=0")
            sample("ISAAC_PANEL_3 token=1234abcd tick=2 revision=0 mask=0 speed=0")
        ''')
        transcript = self.run_lua('return table.concat(lines,"\\n")')
        self.assertIn('event=moditem', transcript)
        self.assertIn('id=733 kind=0 quality=4', transcript)
        self.assertIn('name=4d6f64204974656d', transcript)
        self.assertIn('edition=unknown', transcript)

    def test_mod_batch_with_empty_fields_and_utf8_name(self):
        self.run_lua(''' 
            function Isaac.GetItemConfig()
                return {GetCollectibles=function() return {Size=734} end,
                    GetTrinkets=function() return {Size=191} end,
                    GetCollectible=function(_, id) if id==733 then return {Name=string.rep("甲", 128)} end end,
                    GetTrinket=function(_, id) if id==190 then return {Name="Second Trinket", Type=1} end end}
            end
            sample("ISAAC_PANEL_3 token=1234abcd tick=1 revision=0 mask=0 speed=0")
            sample("ISAAC_PANEL_3 token=1234abcd tick=2 revision=0 mask=0 speed=0")
        ''')
        lines = self.run_lua('return table.concat(lines,"\\n")').splitlines()
        start = next(i for i,line in enumerate(lines) if 'event=modbegin' in line)
        batch = lines[start:start+4]
        self.assertIn('count=2', batch[0])
        self.assertIn('id=733 kind=0', batch[1])
        self.assertIn('description=? gfx=?', batch[1])
        self.assertEqual(bytes.fromhex(batch[1].split(' name=')[1].split()[0]).decode(), '甲' * 85)
        self.assertIn('id=190 kind=1', batch[2])
        self.assertIn('count=2 complete=1', batch[3])

    def test_live_handshake_and_all_toggles(self):
        self.run_lua('sample("ISAAC_PANEL_1 1234abcd 1 5 255 1")')
        self.assertEqual(self.run_lua('return p.Coins, p.MoveSpeed'), (1,1.1))
        self.run_lua('sample("ISAAC_PANEL_1 1234abcd 2 5 255 1"); game.TimeCounter=108; invoke(4)')
        self.assertEqual(self.run_lua('return p.Hearts,p.Coins,p.Bombs,p.Keys,fx.count,p.charge,game.TimeCounter,p.MoveSpeed'), (6,99,99,99,1,1,100,1.75))
        self.assertIn('1234abcd 5', self.run_lua('return lines[#lines]'))

    def test_disable_resets_managed_state(self):
        self.enable()
        self.run_lua('sample("ISAAC_PANEL_1 1234abcd 3 6 0 0"); game.TimeCounter=108; invoke(4)')
        self.assertEqual(self.run_lua('return p.MoveSpeed,fx.count,p.Coins,game.TimeCounter,(invoke(6,p,2,0,{}))'), (1.1,0,99,108,None))

    def test_disconnect_and_reconnect(self):
        self.enable(speed=2)
        self.assertEqual(self.run_lua('return p.MoveSpeed'),2)
        self.run_lua('now=now+4500; invoke(3); invoke(4)')
        self.assertEqual(self.run_lua('return p.MoveSpeed,fx.count'),(1.1,0))
        self.run_lua('sample("ISAAC_PANEL_1 9876abcd 1 6 255 1")')
        self.assertEqual(self.run_lua('return p.MoveSpeed'),1.1)
        self.run_lua('sample("ISAAC_PANEL_1 9876abcd 2 6 255 1")')
        self.assertEqual(self.run_lua('return p.MoveSpeed'),1.75)

    def test_respects_player_source_and_fake_damage(self):
        self.enable()
        self.assertEqual(self.run_lua('return invoke(6,p,2,0,{})'),False)
        self.assertIsNone(self.run_lua('return invoke(6,p,2,2097152,{})'))
        self.run_lua('enemy={HitPoints=24,IsVulnerableEnemy=function() return true end}; invoke(6,enemy,3,0,{Entity={Type=9}})')
        self.assertEqual(self.run_lua('return enemy.HitPoints'),24)
        self.run_lua('invoke(6,enemy,3,0,{Entity={Type=2,SpawnerEntity=p}})')
        self.assertEqual(self.run_lua('return enemy.HitPoints'),3)

    def test_no_multiplayer_and_keeps_existing_mantle(self):
        self.run_lua('fx.count=1; num=2')
        self.enable()
        self.assertEqual(self.run_lua('return p.Coins,p.MoveSpeed,fx.count'),(1,1.1,1))
        self.run_lua('num=1; invoke(4); sample("ISAAC_PANEL_1 1234abcd 3 6 0 0")')
        self.assertEqual(self.run_lua('return fx.count'),1)

    def test_room_snapshot_filters_items_and_redacts_blind_floor(self):
        self.run_lua('''
        pickups = {{SubType=8},{SubType=1},{SubType=8},{SubType=0},{SubType=900}}
        EntityType.ENTITY_PICKUP=5
        PickupVariant={PICKUP_COLLECTIBLE=100}
        LevelCurse={CURSE_OF_BLIND=64}
        curses=0
        function Isaac.FindByType(typ,variant) assert(typ==5 and variant==100); return pickups end
        function game:GetLevel()
            return {GetStage=function() return 1 end, GetStageType=function() return 0 end, GetCurses=function() return curses end}
        end
        function p:GetPlayerType() return 0 end
        function p:GetMaxHearts() return 6 end
        function p:GetSoulHearts() return 0 end
        game.Difficulty=0
        ''' )
        self.enable(mask=0)
        snap = "for i=#lines,1,-1 do if lines[i]:find('ROOM_V1',1,true) then return lines[i] end end"
        self.assertEqual(self.run_lua(snap), '[IsaacPanel] ROOM_V1 1234abcd 0-1 1,8,8,900')
        self.run_lua('curses=64; invoke(7); invoke(3)')
        self.assertEqual(self.run_lua(snap), '[IsaacPanel] ROOM_V1 1234abcd 0-1 0,0,0,0')
        self.run_lua('pickups={}; invoke(7); invoke(3)')
        self.assertEqual(self.run_lua(snap), '[IsaacPanel] ROOM_V1 1234abcd 0-1 -')

    def test_extended_room_telemetry_tracks_location_inventory_and_hidden_pickups(self):
        self.run_lua('''
        PickupVariant={PICKUP_COLLECTIBLE=100}
        EntityType.ENTITY_PICKUP=5
        game.Difficulty=1
        function p:GetPlayerType() return 0 end
        function p:GetMaxHearts() return 6 end
        function p:GetSoulHearts() return 0 end
        roomIndex=84; floorSeed=-22; isAscent=false
        local desc={SafeGridIndex=84}
        local level={GetCurrentRoomDesc=function() desc.SafeGridIndex=roomIndex; return desc end,
            GetDungeonPlacementSeed=function() return floorSeed end,
            GetStage=function() return 6 end, GetStageType=function() return 0 end,
            IsAscent=function() return isAscent end}
        function game:GetLevel() return level end
        function game:GetRoom() return {GetDecorationSeed=function() return 903 end, GetType=function() return 4 end} end
        function p:GetCollectibleNum(id, ignoreModifiers)
            assert(ignoreModifiers); return (id==3 or id==118) and 1 or 0
        end
        Isaac.FindByType=function() return {{SubType=8},{SubType=1,IsBlind=function() return true end}} end
        ''')
        self.enable(mask=0, speed=0)
        snap = "for i=#lines,1,-1 do if lines[i]:find('ROOM_V2',1,true) then return lines[i] end end"
        self.assertEqual(self.run_lua(snap), '[IsaacPanel] ROOM_V2 1234abcd 0-1 4294967274 84 903 6 0 2 3 0 4 0,8 3,118')
        self.run_lua('roomIndex=85; isAscent=true; invoke(7); invoke(3)')
        self.assertEqual(self.run_lua(snap), '[IsaacPanel] ROOM_V2 1234abcd 0-1 4294967274 85 903 6 0 2 3 2 4 0,8 3,118')

    def test_game_end_is_reported_once_before_exit(self):
        self.run_lua('invoke(8); invoke(2)')
        self.assertEqual(self.run_lua("local n=0; for _,s in ipairs(lines) do if s=='[IsaacPanel] RUN_ENDED' then n=n+1 end end; return n"), 1)

    def test_live_run_snapshot(self):
        self.run_lua('''
        local level = { GetAbsoluteStage=function() return 4 end, GetStageType=function() return 1 end }
        function game:GetLevel() return level end
        function p:GetPlayerType() return 18 end
        function p:GetMaxHearts() return 6 end
        function p:GetSoulHearts() return 0 end
        game.Difficulty=1; game.Challenge=0; game.TimeCounter=900
        sample(""); now=now+1000; invoke(3); invoke(2)
        ''')
        self.assertEqual(self.run_lua('return lines[#lines-1],lines[#lines]'),
                         ('[IsaacPanel] RUN 18 1 4 1 30 1 6 0 0 1','[IsaacPanel] RUN_ENDED'))

    def give(self, tick, serial, item, run_key='0-1'):
        self.run_lua(f'sample("ISAAC_PANEL_2 1234abcd {tick} 5 0 0 {serial} {item} {run_key}")')

    def test_gives_once_and_acknowledges(self):
        self.enable(mask=0, speed=0)
        self.give(3, 1, 8)
        self.assertEqual(self.run_lua('return p.given,p.lastItem,lines[#lines]'), (1,8,'[IsaacPanel] 1234abcd GRANT 1 OK'))
        self.give(4, 1, 8)
        self.assertEqual(self.run_lua('return p.given'), 1)

    def test_give_rejects_other_run_and_multiplayer(self):
        self.enable(mask=0, speed=0)
        self.give(3, 1, 1, run_key='999-1')
        self.assertIsNone(self.run_lua('return p.given'))
        self.run_lua('num=2')
        self.give(4, 2, 8)
        self.assertIsNone(self.run_lua('return p.given'))

    def pedestal_fixture(self):
        self.run_lua('''
            EntityType.ENTITY_PICKUP=5
            PickupVariant={PICKUP_COLLECTIBLE=100}
            Vector={Zero={X=0,Y=0}}
            ActiveSlot={SLOT_PRIMARY=0,SLOT_SECONDARY=1,SLOT_POCKET=2,SLOT_POCKET2=3}
            p.Position={X=10,Y=20}; safePosition={X=42,Y=58}
            spawned={}; freeCalls=0
            local room={}
            function room:FindFreePickupSpawnPosition(where, radius, avoid)
                assert(where==p.Position and radius==0 and avoid==true)
                freeCalls=freeCalls+1
                if badPosition then error("blocked room") end
                if missingPosition then return nil end
                return safePosition
            end
            function game:GetRoom() return room end
            function Isaac.Spawn(kind,variant,id,where,velocity,owner)
                assert(kind==5 and variant==100 and where==safePosition and velocity==Vector.Zero)
                if badSpawn then error("spawn error") end
                if missingSpawn then return nil end
                local entity={Type=kind,Variant=variant,SubType=id,Position=where}
                table.insert(spawned,entity);return entity
            end
        ''')

    def slot_fixture(self, primary=34, secondary=35, schoolbag=False):
        self.pedestal_fixture()
        self.run_lua(f'p.schoolbag={str(schoolbag).lower()}; slots={{[0]={primary},[1]={secondary},[2]=710,[3]=712}}; charges={{[0]=2,[1]=4,[2]=6,[3]=8}}; touched={{}}')
        self.run_lua('''
            function p:GetActiveItem(slot) table.insert(touched,slot);return slots[slot] or 0 end
            function p:AddCollectible(id,charge,first,slot)
                self.given=(self.given or 0)+1;self.lastItem=id;self.lastCharge=charge;self.lastSlot=slot
                slots[slot]=id;charges[slot]=charge
            end
        ''')

    def test_active_primary_free_gives_directly_without_touching_pocket_actives(self):
        self.enable(0,0);self.slot_fixture(primary=0, secondary=35, schoolbag=True)
        self.give(3,1,33)
        self.assertEqual(self.run_lua('return p.lastSlot,p.lastCharge,#spawned,slots[1],charges[1],slots[2],charges[2],slots[3],charges[3]'),(0,6,0,35,4,710,6,712,8))
        self.assertEqual(self.run_lua('return table.concat(touched,",")'),'0')

    def test_active_schoolbag_spare_secondary_gives_directly(self):
        self.enable(0,0);self.slot_fixture(secondary=0,schoolbag=True)
        self.give(3,1,33)
        self.assertEqual(self.run_lua('return p.lastSlot,p.lastCharge,#spawned,slots[0],charges[0],slots[2],charges[2],slots[3],charges[3]'),(1,6,0,34,2,710,6,712,8))
        self.assertEqual(self.run_lua('return table.concat(touched,",")'),'0,1')

    def test_active_full_spawns_safe_pedestal_preserving_originals_and_charges(self):
        self.enable(0,0);self.slot_fixture(schoolbag=True)
        self.give(3,1,33)
        self.assertEqual(self.run_lua('return p.given,#spawned,freeCalls,spawned[1] and spawned[1].SubType,slots[0],charges[0],slots[1],charges[1],slots[2],charges[2],slots[3],charges[3]'),(None,1,1,33,34,2,35,4,710,6,712,8))
        self.assertEqual(self.run_lua('return lines[#lines]'),'[IsaacPanel] 1234abcd GRANT 1 DROPPED')
        self.give(4,1,33)
        self.assertEqual(self.run_lua('return #spawned,freeCalls'),(1,1))

    def test_active_secondary_without_schoolbag_is_not_an_available_slot(self):
        self.enable(0,0);self.slot_fixture(secondary=0)
        self.give(3,1,33)
        self.assertEqual(self.run_lua('return p.given,#spawned,slots[0],slots[1],slots[2],slots[3]'),(None,1,34,0,710,712))
        self.assertEqual(self.run_lua('return table.concat(touched,",")'),'0')

    def test_active_free_primary_without_schoolbag_ignores_full_pocket_actives(self):
        self.enable(0,0);self.slot_fixture(primary=0)
        self.give(3,1,33)
        self.assertEqual(self.run_lua('return p.lastSlot,p.lastCharge,#spawned,slots[2],charges[2],slots[3],charges[3]'),(0,6,0,710,6,712,8))

    def test_active_pedestal_spawn_failures_do_not_overwrite_inventory(self):
        self.enable(0,0);self.slot_fixture(schoolbag=True)
        for index,reason in enumerate(('badPosition','missingPosition','badSpawn','missingSpawn'),1):
            with self.subTest(reason=reason):
                self.run_lua('badPosition=false; missingPosition=false; badSpawn=false; missingSpawn=false; '+reason+'=true')
                self.give(index+2,index,33)
                self.assertEqual(self.run_lua('return p.given,#spawned,slots[0],charges[0],slots[1],charges[1],slots[2],charges[2]'),(None,0,34,2,35,4,710,6))
                self.assertEqual(self.run_lua('return lines[#lines]'),f'[IsaacPanel] 1234abcd GRANT {index} FAILED')

    def test_active_full_v3_returns_successful_pedestal_result(self):
        self.enable(0,0);self.slot_fixture(schoolbag=True)
        self.v3(3,'ticket=1 kind=collectible id=33 run=0-1')
        self.assertEqual(self.run_lua('return p.given,#spawned'),(None,1))
        self.assertIn('event=grant run=0-1 token=1234abcd ticket=1 result=DROPPED',self.run_lua('return lines[#lines]'))

    def test_separate_full_active_requests_each_find_a_new_safe_position(self):
        self.enable(0,0);self.slot_fixture(schoolbag=True)
        self.give(3,1,33)
        self.run_lua('safePosition={X=80,Y=94}')
        self.give(4,2,33)
        self.assertEqual(self.run_lua('return p.given,#spawned,freeCalls,spawned[1].Position.X,spawned[2].Position.X'),(None,2,2,42,80))
        self.assertEqual(self.run_lua('return slots[0],charges[0],slots[1],charges[1]'),(34,2,35,4))

    def test_full_active_pedestal_does_not_bypass_multiplayer_protection(self):
        self.enable(0,0);self.slot_fixture(schoolbag=True)
        self.run_lua('num=2')
        self.give(3,1,33)
        self.assertEqual(self.run_lua('return p.given,#spawned,freeCalls,slots[0],charges[0],slots[2],charges[2]'),(None,0,0,34,2,710,6))

    def test_active_slot_and_invalid_item(self):
        self.enable(mask=0, speed=0)
        self.pedestal_fixture()
        self.give(3, 1, 33)
        self.assertEqual(self.run_lua('return p.given,lines[#lines]'), (None,'[IsaacPanel] 1234abcd GRANT 1 DROPPED'))
        self.run_lua('p.active=0')
        self.give(4, 2, 33)
        self.assertEqual(self.run_lua('return p.lastItem,p.lastCharge'), (33,6))
        self.give(5, 3, 700)
        self.assertEqual(self.run_lua('return p.given,lines[#lines]'), (1,'[IsaacPanel] 1234abcd GRANT 3 INVALID'))

    def test_active_uses_schoolbag_spare_slot(self):
        self.enable(mask=0, speed=0)
        self.pedestal_fixture()
        self.run_lua('p.schoolbag=true')
        self.give(3, 1, 33)
        self.assertEqual(self.run_lua('return p.lastItem,p.lastSlot'), (33,1))
        self.run_lua('p.secondary=35')
        self.give(4, 2, 33)
        self.assertEqual(self.run_lua('return p.given,lines[#lines]'), (1,'[IsaacPanel] 1234abcd GRANT 2 DROPPED'))

    def test_rejects_bad_payloads(self):
        self.run_lua('sample("ISAAC_PANEL_1 1234abcd 1 5 256 1"); sample("ISAAC_PANEL_1 1234abcd 2 5 256 1")')
        self.assertEqual(self.run_lua('return p.Coins,p.MoveSpeed'),(1,1.1))


    def v3(self, tick, fields="", token="1234abcd"):
        self.run_lua(f'sample("ISAAC_PANEL_3 speed=0 tick={tick} {fields} token={token} ignored=future mask=0 revision=5")')

    def pocket_fixture(self):
        self.run_lua("""
            local config = Isaac.GetItemConfig()
            function config:GetCard(id) if id == 78 then return {} end end
            function config:GetTrinket(id) if id == 1 then return {} end end
            function Isaac.GetItemConfig() return config end
            Vector={Zero={}}
            PickupVariant={PICKUP_TRINKET=350,PICKUP_TAROTCARD=300}
            EntityType.ENTITY_PICKUP=5
            function Isaac.Spawn(_, variant, id, position)
                assert(position == p.Position)
                p.spawnVariant=variant; p.spawnId=id; return {}
            end
            p.Position={}
            function p:GetMaxTrinkets() return 1 end
            function p:GetTrinket() return self.trinket or 0 end
            function p:AddTrinket(id) self.trinket=id end
            function p:GetMaxPocketItems() return self.maxPocket or 1 end
            function p:GetCard() return self.card or 0 end
            function p:GetPill() return self.pill or 0 end
            function p:AddCard(id) self.card=id end
        """)

    def test_v3_handshake_and_reordered_fields(self):
        self.v3(1)
        self.assertIn('event=hello run=0-1 token=1234abcd', self.run_lua('return table.concat(lines, " " )'))
        self.v3(2)
        self.assertIn('1234abcd 5 READY', self.run_lua('return table.concat(lines, \" \" )'))
        self.v3(1, token='fedcba98')
        self.assertIn('event=hello run=0-1 token=fedcba98', self.run_lua('return table.concat(lines, " " )'))

    def test_pocket_grants_full_slots_replay_and_wrong_run(self):
        self.pocket_fixture()
        self.v3(1)
        self.v3(2, 'id=1 kind=trinket run=0-1 ticket=1')
        self.assertEqual(self.run_lua('return p.trinket'), 1)
        self.assertIn('ticket=1 result=OK', self.run_lua('return lines[#lines]'))
        self.v3(3, 'id=1 kind=trinket run=0-1 ticket=2')
        self.assertEqual(self.run_lua('return p.spawnVariant,p.spawnId'), (350, 1))
        self.assertIn('ticket=2 result=DROPPED', self.run_lua('return lines[#lines]'))
        self.run_lua('p.spawnId=nil')
        self.v3(4, 'id=1 kind=trinket run=0-1 ticket=2')
        self.v3(5, 'id=78 kind=card run=99-1 ticket=3')
        self.v3(6, 'id=78 kind=card run=0-1 ticket=3 ticket=4')
        self.assertEqual(self.run_lua('return p.spawnId,p.card'), (None, None))
        self.v3(7, 'id=78 kind=card run=0-1 ticket=3')
        self.assertEqual(self.run_lua('return p.card'), 78)
        self.assertIn('ticket=3 result=OK', self.run_lua('return lines[#lines]'))
        self.v3(8, 'id=78 kind=card run=0-1 ticket=4')
        self.assertEqual(self.run_lua('return p.spawnVariant,p.spawnId'), (300, 78))

    def room_fixture(self):
        self.run_lua("""
            PlayerForm={PLAYERFORM_GUPPY=0,PLAYERFORM_LORD_OF_THE_FLIES=1,PLAYERFORM_MOM=6,
              PLAYERFORM_BOOK_WORM=10,PLAYERFORM_ANGEL=3,PLAYERFORM_EVIL_ANGEL=8}
            DamageFlag.DAMAGE_SPIKES=32
            GridEntityType={GRID_SPIKES=8}
            RoomType={ROOM_SACRIFICE=13}
            PickupVariant={PICKUP_COLLECTIBLE=100}
            p.Position={}
            p.owned={[81]=true,[133]=true}
            function p:HasCollectible(id) return self.owned[id] or false end
            function p:HasPlayerForm(form) return form==0 and self.cat end
            level={floor=1,index=2}
            function level:GetStage() return self.floor end
            function level:GetStageType() return 0 end
            function p:GetPlayerType() return 0 end
            function p:GetMaxHearts() return 6 end
            function p:GetSoulHearts() return 0 end
            game.Difficulty=1
            function level:GetCurrentRoomIndex() return self.index end
            function level:GetDungeonPlacementSeed() return self.floor+500 end
            room={kind=13,spikes=8}
            function room:GetType() return self.kind end
            function room:GetGridIndex() return 10 end
            function room:GetGridEntity() return { GetType=function() return self.spikes end } end
            function game:GetLevel() return level end
            function game:GetRoom() return room end
            function Isaac.FindByType() return {{SubType=10}} end
            local config = Isaac.GetItemConfig()
            local get = config.GetCollectible
            function config:GetCollectible(id)
                if id==10 then return {Type=1,Quality=1} end
                if id==9 then return {Hidden=true} end
                if id==7 then return {Type=1,AchievementID=12,IsAvailable=function() return false end} end
                if id==6 then return {Type=1,Quality=4} end
                return get(self,id)
            end
            function Isaac.GetItemConfig() return config end
        """)
        self.v3(1)
        self.v3(2)

    def advice(self, tick):
        self.run_lua('invoke(7)')
        self.v3(tick)
        return self.run_lua('for i=#lines,1,-1 do if lines[i]:find("event=room",1,true) then return lines[i] end end')

    def practice_fixture(self):
        self.room_fixture()
        self.run_lua("""
            EntityType.ENTITY_PICKUP=5; EntityType.ENTITY_EFFECT=1000
            PlayerForm.PLAYERFORM_DRUGS=5; PlayerForm.PLAYERFORM_BABY=7
            PlayerForm.PLAYERFORM_POOP=9; PlayerForm.PLAYERFORM_BOB=4; PlayerForm.PLAYERFORM_MUSHROOM=2
            p.owned={[81]=true,[133]=true,[195]=true,[344]=true,[428]=true,[2]=true,[3]=true,[4]=true}
            function p:GetCollectibleNum(id) return self.owned[id] and 1 or 0 end
            function p:GetPlayerType() return 21 end
            function p:GetGreedDonationBreakChance() return 12 end
            function p:GetPlayerFormCounter(form) return ({[0]=2,[3]=3,[6]=1,[10]=1})[form] or 0 end
            function p:IsDead() return self.dead==true end
            function game:GetDevilRoomDeals() return 1 end
            function game:GetSeeds() return {GetStartSeed=function() return 10 end,GetStartSeedString=function() return 'ABCD EFGH' end} end
            here={Data={Type=13,Shape=1,Doors=0},VisitedCount=1,GridIndex=2,SafeGridIndex=2}
            specials={{Data={Type=24},VisitedCount=0},{Data={Type=12},VisitedCount=0},{Data={Type=20},VisitedCount=0},{Data={Type=21},VisitedCount=0}}
            function level:GetCurrentRoomDesc() return here end
            function level:GetRooms() return {Size=4,Get=function(_,i) return specials[i+1] end} end
            function level:IsAscent() return false end
            function room:IsClear() return true end
            function room:GetDecorationSeed() return 99 end
            function room:GetBossID() return 0 end
            local config=Isaac.GetItemConfig()
            local get=config.GetCollectible
            function config:GetCollectible(id)
                if p.owned[id] then return {Type=1,Tags=(id==195 and 4 or id==81 or id==133) and (id==195 and 4 or 32) or 0} end
                return get(self,id)
            end
            function Isaac.FindByType(t,v)
                if t==1000 then return {} end
                if v==-1 then return {{Variant=300,SubType=33},{Variant=300,SubType=56},{Variant=300,SubType=81},{Variant=300,SubType=1}} end
                return {}
            end
            function latestPractice()
                for i=#lines,1,-1 do if lines[i]:find('event=intel',1,true) then return lines[i] end end
            end
        """)
        self.run_lua('invoke(7)')
        self.v3(3)

    def test_v44_incomplete_forms_special_rooms_and_safe_rewards(self):
        self.practice_fixture()
        packet=self.run_lua('return latestPractice()')
        self.assertIn('transformations=guppy:2,bookworm:1,mother:1', packet)
        self.assertNotIn('seraphim:3', packet)
        self.assertIn('unvisitedSpecialRooms=12,20,21,24', packet)
        self.assertIn('taintedIsaacSafeDropIds=195,344,428', packet)
        self.assertIn('rareConsumables=33,56,81', packet)
        self.assertIn('devilDealLocked=1 redHeartExposed=1 greedJamChance=-1', packet)
        self.assertIn('seedCode=414243442045464748', packet)
        self.run_lua('game.Challenge=2; invoke(7)')
        self.v3(4)
        challenge=dict(word.split('=',1) for word in self.run_lua('return latestPractice()').split() if '=' in word)
        self.assertEqual(bytes.fromhex(challenge['challengeName']).decode(), '高眉头')
        self.assertEqual(bytes.fromhex(challenge['challengeBoss']).decode(), '妈腿')
        self.run_lua('game.Challenge=0')
        self.run_lua('specials[1].VisitedCount=1; invoke(7); game.Difficulty=2')
        self.v3(5)
        packet=self.run_lua('return latestPractice()')
        self.assertIn('unvisitedSpecialRooms=12,20,21', packet)
        self.assertIn('greedJamChance=12', packet)
        self.run_lua('p.owned[428]=nil; invoke(7)')
        self.v3(6)
        self.assertIn('taintedIsaacSafeDropIds=-', self.run_lua('return latestPractice()'))

    def test_v44_death_confirmation_and_floor_reset(self):
        self.practice_fixture()
        self.run_lua('invoke(6,p,1,32,{}); p.dead=true; invoke(4)')
        self.run_lua('invoke(2)')
        packet=self.run_lua("for i=#lines,1,-1 do if lines[i]:find('event=summary',1,true) then return lines[i] end end")
        self.assertIn('lethalSource=' + 'sacrifice_spikes'.encode().hex(), packet)
        self.run_lua('p.dead=false; invoke(1)')
        self.v3(1); self.v3(2)
        self.run_lua('invoke(6,p,1,32,{}); invoke(12); invoke(7)')
        self.v3(3)
        self.assertIn('currentRoomMeta=13:0:-1', self.run_lua('return latestPractice()'))
        self.run_lua('invoke(2)')
        packet=self.run_lua("for i=#lines,1,-1 do if lines[i]:find('event=summary',1,true) then return lines[i] end end")
        self.assertIn('lethalSource=-', packet)

    def test_v44_environment_damage_precedes_entity_and_maps_shooter(self):
        self.practice_fixture()
        self.run_lua("""
            DamageFlag.DAMAGE_CURSED_DOOR=65536; DamageFlag.DAMAGE_FIRE=2
            DamageFlag.DAMAGE_EXPLOSION=4; DamageFlag.DAMAGE_IV_BAG=262144
            DamageFlag.DAMAGE_RED_HEARTS=512; DamageFlag.DAMAGE_INVINCIBLE=8192
            function deathSource(flags,entity)
                p.dead=false
                invoke(6,p,1,flags,{Entity=entity})
                p.dead=true; invoke(4); invoke(7)
            end
        """)
        cases = [(65536, '{Type=218,Variant=0,SubType=0}', 'cursed_door'),
                 (2, '{Type=33,Variant=0,SubType=0}', 'fire'),
                 (4, '{Type=4,Variant=0,SubType=0}', 'explosion'),
                 (0, '{Type=6,Variant=2}', 'blood_machine'),
                 (0, '{Type=6,Variant=5}', 'devil_beggar'),
                  (0, '{Type=6,Variant=7}', 'entity:6:7:0'),
                 (262144, '{Type=1}', 'iv_bag'),
                 (512, '{Type=1}', 'self_item'),
                 (0, '{Type=9,SpawnerEntity={Type=218,Variant=0,SubType=0}}', 'entity:218:0:0')]
        for tick, (flags, entity, expected) in enumerate(cases,4):
            self.run_lua(f'deathSource({flags},{entity})')
            self.v3(tick)
            packet=self.run_lua('return latestPractice()')
            self.assertIn('lethalSource='+expected.encode().hex(), packet, expected)

    def test_named_room_forms_and_spindown(self):
        self.room_fixture()
        packet = self.advice(3)
        self.assertIn('guppy=2', packet)
        self.assertIn('formmethod=observed', packet)
        self.assertIn('ids=10', packet)
        self.assertIn('rolls=10:8.0:6.4:1.0', packet)
        self.run_lua('p.owned[81]=nil; p.cat=true')
        self.assertIn('guppy=3', self.advice(4))

    def test_sacrifice_ignores_other_damage_and_resets_by_floor(self):
        self.room_fixture()
        self.run_lua('invoke(6,p,1,0,{}); invoke(6,p,1,32,{Entity=p}); invoke(6,p,1,32,{})')
        self.assertIn('sac=1 sacroom=1', self.advice(3))
        self.run_lua('room.kind=1; level.index=3; invoke(6,p,1,32,{})')
        self.assertIn('sac=1 sacroom=0', self.advice(4))
        self.run_lua('level.floor=2')
        self.assertIn('sac=0 sacroom=0', self.advice(5))

    def test_resume_marks_sacrifice_history_incomplete_until_next_floor(self):
        self.room_fixture()
        self.run_lua('invoke(1,true); invoke(6,p,1,32,{})')
        self.v3(1)
        self.assertIn('sac=1 sacroom=1 sachistory=partial', self.advice(2))
        self.run_lua('level.floor=2')
        self.assertIn('sac=0 sacroom=1 sachistory=complete', self.advice(3))

    def test_guard_blocks_daily_and_online_mutations(self):
        self.run_lua('function game:IsDailyRun() return self.daily == true end; function game:IsNetCoop() return self.online == true end')
        self.v3(1)
        self.v3(2)
        self.run_lua('game.daily=true')
        self.v3(3, 'kind=collectible id=8 run=0-1 ticket=1')
        self.assertIsNone(self.run_lua('return p.given'))
        self.assertTrue(self.run_lua('for _,s in ipairs(lines) do if s:find("mode=daily",1,true) then return true end end'))
        self.run_lua('game.daily=false; game.online=true')
        self.v3(4, 'kind=collectible id=8 run=0-1 ticket=2')
        self.assertIsNone(self.run_lua('return p.given'))
        self.assertTrue(self.run_lua('for _,s in ipairs(lines) do if s:find("mode=online",1,true) then return true end end'))

    def test_context_fields_leave_legacy_fields_and_safety_intact(self):
        self.run_lua("""
            EntityType.ENTITY_PICKUP=5; EntityType.ENTITY_EFFECT=1000
            PickupVariant={PICKUP_COLLECTIBLE=100}
            EffectVariant={DICE_FLOOR=76}
            RoomType={ROOM_TREASURE=4,ROOM_SACRIFICE=13}
            game.Difficulty=1
            local room={GetType=function() return 21 end, IsClear=function() return true end,
                GetDecorationSeed=function() return 99 end,
                GetDoor=function(_,slot) if slot==0 then return {TargetRoomIndex=83,TargetRoomType=1} end end}
            local here={Data={Type=21,Shape=1,Doors=15},VisitedCount=1,GridIndex=84,SafeGridIndex=84}
            local unknown={Data={Type=7,Shape=1,Doors=15},VisitedCount=0,GridIndex=85}
            function game:GetLevel() return {GetRooms=function() return {Size=2,Get=function(_,i) return i==0 and here or unknown end} end,
                GetCurrentRoomDesc=function() return here end, GetDungeonPlacementSeed=function() return 90 end,
                GetStage=function() return 1 end,GetStageType=function() return 0 end,GetCurrentRoomIndex=function() return 84 end} end
            function game:GetRoom() return room end
            function game:GetSeeds() return {GetStartSeed=function() return -101 end} end
            function game:GetItemPool() return {IsPillIdentified=function(_,c) return c==5 end,GetPillEffect=function() return 28 end} end
            function p:GetPlayerType() return 0 end
            function p:GetMaxHearts() return 6 end
            function p:GetSoulHearts() return 5 end
            function p:GetBlackHearts() return 5 end
            function p:GetCollectibleNum(id) return id==118 and 2 or 0 end
            function p:GetCard(i) return i==0 and 1 or 0 end
            function p:GetPill(i) return i==1 and 2053 or 0 end
            function Isaac.FindByType(t,v)
                if t==1000 then return {{GetSprite=function() return {GetAnimation=function() return "6" end} end}} end
                if v==-1 then return {{Variant=10,SubType=1},{Variant=20,SubType=1}} end
                return {}
            end
            function intel() for i=#lines,1,-1 do if lines[i]:find('event=intel',1,true) then return lines[i] end end end
        """)
        self.v3(1)
        self.v3(2)
        packet = self.run_lua('return intel()')
        pairs = [part.split('=', 1) for part in packet.split()[2:]]
        data = dict(pairs)
        self.assertEqual(len(pairs), len(data), 'Named packet cannot contain duplicate keys')
        self.assertEqual(data['follow'], '1')
        self.assertEqual(data['soul'], '5')
        self.assertEqual(data['gsoul'], '5')
        self.assertEqual(data['blackcount'], '3')
        self.assertEqual(data['owned'], '118,118')
        self.assertEqual(data['topology'], '84:21:1:15:1')
        self.assertEqual(data['dice'], '6')
        self.assertEqual(data['roomseed'], '99')
        self.assertEqual(data['startseed'], str(2**32-101))
        self.assertIn('2053:28', data['pillslots'])
        self.assertEqual(data['pickups'], '10:1,20:1')
        self.run_lua('num=2; lines={}; now=now+1000; invoke(3)')
        self.assertIsNone(self.run_lua('return intel()'))

    def test_v45_slots_shop_stock_stats_and_missing_api(self):
        self.test_context_fields_leave_legacy_fields_and_safety_intact()
        self.run_lua("""
            num=1; EntityType.ENTITY_SLOT=6; p.ShotSpeed=1.25
            function p:GetCollectibleNum(id) return id==64 and 2 or 0 end
            local original=Isaac.FindByType
            function Isaac.FindByType(t,v)
                if t==6 then return {{Variant=2,State=0},{Variant=5,State=0},{Variant=8,State=0},{Variant=8,State=0},{Variant=11,State=34}} end
                if t==5 then return {{Variant=90,SubType=1,Price=3,IsShopItem=function() return true end},{Variant=100,SubType=64,Price=7}} end
                return original(t,v)
            end
            invoke(7)
        """)
        self.v3(3)
        self.v3(4)
        packet=self.run_lua('return intel()')
        self.assertIn('shotspeed=125',packet)
        self.assertIn('slots=2,5,8',packet)
        self.assertIn('shopstock=90:1:3',packet)
        self.assertIn('steamSales=2',packet)
        self.assertIn('prices=64:7',packet)
        self.assertNotIn('slots=2,5,8,8',packet)
        self.run_lua('EntityType.ENTITY_SLOT=nil; p.ShotSpeed=nil; invoke(7)')
        self.v3(5)
        packet=self.run_lua('return intel()')
        self.assertIn('shotspeed=-1',packet)
        self.assertIn('slots=-',packet)

    def test_intel_only_reports_identified_colors_and_updates_room_state(self):
        self.run_lua("""
            identified={[5]=true,[12]=true}; visited=0; deals=0
            local effects={[5]=16,[12]=11}
            local pool={IsPillIdentified=function(_,c) return identified[c] end,
                GetPillEffect=function(_,c) assert(identified[c]); return effects[c] end}
            RoomType={ROOM_TREASURE=4}
            local desc={Size=1, Get=function() return {Data={Type=4}, VisitedCount=visited} end}
            function game:GetItemPool() return pool end
            function game:GetDevilRoomDeals() return deals end
            game.Difficulty=1
            function p:GetPlayerType() return 0 end
            function p:GetMaxHearts() return 6 end
            function p:GetSoulHearts() return 0 end
            function game:GetLevel() return {GetRooms=function() return desc end,
                GetStage=function() return 1 end, GetStageType=function() return 0 end} end
            function intel() for i=#lines,1,-1 do if lines[i]:find('event=intel',1,true) then return lines[i] end end end
        """)
        self.v3(1)
        self.v3(2)
        self.assertIn('pills=5:16,12:11 devil=0 treasure=0', self.run_lua('return intel()'))
        self.run_lua('visited=1; deals=1; identified[5]=nil; invoke(7)')
        self.v3(3)
        self.assertIn('pills=12:11 devil=1 treasure=1', self.run_lua('return intel()'))
        self.run_lua('invoke(2); identified={}; visited=0; deals=0; invoke(1)')
        self.v3(1)
        self.v3(2)
        self.assertIn('pills=- devil=0 treasure=0', self.run_lua('return intel()'))

    def test_live_follow_resources_streaks_and_verified_boss_events(self):
        self.run_lua("""
            stage=1; seed=11; deals=1; boss=6; visited=1; gained=false
            PickupVariant={PICKUP_HEART=10}
            RoomType={ROOM_TREASURE=4,ROOM_BOSS=5,ROOM_BOSSRUSH=17}
            game.Difficulty=1
            function game:GetDevilRoomDeals() return deals end
            function game:GetRoom() return {GetType=function() return 5 end, GetBossID=function() return boss end} end
            function game:GetLevel()
                return {GetStage=function() return stage end, GetStageType=function() return 0 end,
                    GetDungeonPlacementSeed=function() return seed end, GetRooms=function()
                        return {Size=1, Get=function() return {Data={Type=4},VisitedCount=visited} end}
                    end}
            end
            function p:GetPlayerType() return 0 end
            function p:GetMaxHearts() return 14 end
            function p:GetSoulHearts() return 9 end
            function p:GetBlackHearts() return 5 end
            function p:HasCollectible(id) return id==328 or id==238 end
            heart={Exists=function() return true end, GetSprite=function()
                return {IsPlaying=function() return gained end, IsFinished=function() return false end}
            end}
            function latestIntel()
                for i=#lines,1,-1 do if lines[i]:find('event=intel',1,true) then return lines[i] end end
            end
        """)
        self.v3(1)
        self.v3(2)
        packet = self.run_lua('return latestIntel()')
        self.assertIn('treasure=1 follow=1 coins=1 maxhearts=14 soul=9 black=2 keys=3 bombs=2 deals=1 seconds=3', packet)
        self.assertIn('clean=0 noheart=0 held=238,328 bosses=- partial=0', packet)
        self.run_lua('invoke(9); invoke(10,{Type=950,Variant=1}); invoke(11,heart,p); now=now+200; invoke(4); stage=2; seed=12; invoke(7)')
        self.v3(3)
        self.assertIn('clean=1 noheart=1 held=238,328 bosses=mom', self.run_lua('return latestIntel()'))
        self.run_lua('invoke(6,p,1,0,{}); invoke(11,heart,p); gained=true; invoke(4); stage=3; seed=13; invoke(7);')
        self.v3(4)
        self.assertIn('clean=0 noheart=0', self.run_lua('return latestIntel()'))
        self.run_lua('invoke(10,{Type=950,Variant=2}); invoke(10,{Type=951,Variant=0}); boss=88; invoke(9); invoke(7)')
        self.v3(5)
        self.assertIn('bosses=beast,dogma,mom,mother', self.run_lua('return latestIntel()'))
        self.run_lua('invoke(2); invoke(1,true); invoke(7)')
        self.v3(1)
        self.v3(2)
        self.assertIn('bosses=- partial=1', self.run_lua('return latestIntel()'))
        self.run_lua('stage=4; seed=14; invoke(7)')
        self.v3(3)
        self.assertIn('clean=0 noheart=0', self.run_lua('return latestIntel()'))

    def test_actions_apply_once_and_require_current_run(self):
        self.run_lua("""
            EntityType.ENTITY_PICKUP=5
            PickupVariant={PICKUP_COIN=20,PICKUP_BOMB=40,PICKUP_KEY=30}
            Vector={Zero={}}
            p.Position={}
            spawned={}
            function game:GetRoom() return {FindFreePickupSpawnPosition=function(_, where) return where end} end
            function Isaac.Spawn(t,v,id,where,velocity,owner)
                assert(t==5 and id==1 and where==p.Position and velocity==Vector.Zero and owner==p)
                spawned[v]=(spawned[v] or 0)+1
                return {}
            end
        """)
        self.v3(1)
        self.v3(2, 'action=coins actionTicket=1 run=0-1')
        self.assertEqual(self.run_lua('return spawned[20],p.Coins'), (10, 1))
        self.v3(3, 'action=coins actionTicket=1 run=0-1')
        self.v3(4, 'action=keys actionTicket=2 run=1-9')
        self.assertEqual(self.run_lua('return spawned[20],spawned[30]'), (10, None))
        self.v3(5, 'action=keys actionTicket=2 run=0-1')
        self.v3(6, 'action=bombs actionTicket=3 run=0-1')
        self.assertEqual(self.run_lua('return spawned[30],spawned[40]'), (10, 10))
        self.run_lua('function game:IsNetCoop() return true end')
        self.v3(7, 'action=coins actionTicket=4 run=0-1')
        self.assertEqual(self.run_lua('return spawned[20]'), 10)


    def test_overlay_readonly_fields_forms_and_skip_history(self):
        self.test_context_fields_leave_legacy_fields_and_safety_intact()
        self.run_lua('''
            num=1; stage=1; seed=91; treasureVisited=0; game.Challenge=0
            EntityType.ENTITY_SHOPKEEPER=17; PlayerForm={PLAYERFORM_BOOK_WORM=10,PLAYERFORM_GUPPY=0}
            local old=game.GetLevel
            function game:GetLevel()
                local level=old(self)
                level.GetStage=function() return stage end
                level.GetDungeonPlacementSeed=function() return seed end
                level.GetCurses=function() return 12 end
                level.GetPlanetariumChance=function() return 0.21 end
                level.GetRooms=function() return {Size=1,Get=function() return {Data={Type=4},VisitedCount=treasureVisited} end} end
                return level
            end
            function p:GetPlayerType() return 21 end
            function p:GetCollectibleNum(id) return (id==81 or id==33 or id==619) and 1 or 0 end
            function p:HasCollectible(id) return id==619 end
            function p:HasPlayerForm(form) return form==10 end
            function p:GetTrinketMultiplier() return 1 end
            function Isaac.GetItemConfig() return {GetCollectible=function(_,id)
                if id==81 then return {Type=1,Tags=32} end
                if id==33 then return {Type=3,Tags=8192} end
                if id==619 then return {Type=1,Tags=0} end
            end} end
            local find=Isaac.FindByType
            function Isaac.FindByType(t,v) if t==17 then return {{IsDead=function() return false end}} end return find(t,v) end
            invoke(7)
        ''')
        self.v3(3)
        self.v3(4)
        packet=self.run_lua('return intel()')
        data=dict(part.split('=',1) for part in packet.split()[2:])
        self.assertEqual(data['curses'],'12')
        self.assertEqual(data['planetChance'],'2100')
        self.assertEqual(data['planetSkipped'],'0')
        self.assertEqual(data['skipPartial'],'0')
        self.assertEqual(data['passiveCapacity'],'12')
        self.assertEqual(data['passiveCount'],'1', 'Active item and Birthright do not consume passive slots')
        self.assertEqual(data['activeForms'],'bookworm')
        self.assertIn('guppy:1',data['ownedForms'])
        self.assertIn('bookworm:33',data['formItems'])
        self.assertEqual(data['shopkeeper'],'1')
        self.assertEqual(self.run_lua('return p.Coins,p.Bombs,p.Keys'),(1,2,3))
        self.run_lua('stage=2; seed=92; invoke(12); invoke(7)')
        self.v3(5)
        self.assertIn('planetSkipped=1',self.run_lua('return intel()'))
        self.run_lua('treasureVisited=1; invoke(7)')
        self.v3(6)
        self.run_lua('stage=3; seed=93; treasureVisited=0; invoke(12); invoke(7)')
        self.v3(7)
        self.assertIn('planetSkipped=1',self.run_lua('return intel()'))
        self.run_lua('invoke(2); invoke(1,true); invoke(7)')
        self.v3(1)
        self.v3(2)
        self.assertIn('skipPartial=1',self.run_lua('return intel()'))

    def test_optional_menu_reports_real_player_and_handles_random_or_missing_api(self):
        lua=LuaRuntime()
        lua.execute(STUB)
        lua.execute('''
            ModCallbacks.MC_MAIN_MENU_RENDER=13
            MainMenuType={CHARACTER=5}; selected=3; menu=5; status=0
            CharacterMenu={GetActiveStatus=function() return status end,GetSelectedCharacterPlayerType=function() return selected end}
            MenuManager={GetActiveMenu=function() return menu end}
        ''')
        lua.execute((Path(__file__).resolve().parents[1] / 'bridge' / 'main.lua').read_text(encoding='utf-8'))
        lua.execute('invoke(13)')
        self.assertIn('event=menu bridge=4.7 player=3',lua.execute('return lines[#lines]'))
        lua.execute('now=1100; status=2; invoke(13)')
        self.assertIn('player=-1',lua.execute('return lines[#lines]'))
        lua.execute('now=2200; status=0; menu=4; invoke(13)')
        self.assertIn('player=-1',lua.execute('return lines[#lines]'))
        lua.execute('now=3300; menu=5; CharacterMenu.GetSelectedCharacterPlayerType=function() error("missing") end; invoke(13)')
        self.assertIn('player=-1',lua.execute('return lines[#lines]'))

if __name__ == '__main__':
    unittest.main()
