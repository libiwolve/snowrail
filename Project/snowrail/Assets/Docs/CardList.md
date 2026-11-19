# Card List — Draft 1 (100 cards)

Draft ideas for `CardData` assets. IDs follow the `kind_name` convention; Cost/Value are left for balancing.
Theme: atomic-age retro-futurism × class-divided survival train. Regions, terrain, weather and professions use the enums in `GameEnums.cs`.

## Event (20) — popups / disembark decisions

| Id | Name | Description | Regions / Terrain |
|---|---|---|---|
| event_ration_riot | Ration Riot | Tail passengers storm the gate between carriages. Feed them, fight them, or open the gate. | Any |
| event_whiteout | Whiteout | The headlamp shows nothing but white. Push on blind or stop and lose a day. | Any (Blizzard) |
| event_avalanche | Avalanche | The mountainside lets go above the tracks. Accelerate or brace. | Mountain |
| event_frozen_switch | Frozen Switch | The points ahead are iced solid. Someone has to go out and break them free. | Rail |
| event_dead_signal | Dead Signal | A radio tower still broadcasts a cheerful jingle on loop. Something powers it. | OldIndustrial |
| event_buried_diner | Buried Diner | A neon sign pokes out of a drift. The kitchen might still be stocked. | Ruins / Snowfield |
| event_wolf_pack | Wolves on the Line | Mutated wolves pace the train, waiting for someone to step off. | Wilderness / Forest |
| event_cracking_ice | Cracking Ice | The lake crossing groans under the locomotive's weight. | Ice |
| event_stowaway | Stowaway | A child is found hiding in the coal tender. | Any |
| event_mine_collapse | Shaft Collapse | A headframe creaks over a sealed mine. Voices below? | Mine |
| event_steam_vent | Geothermal Bloom | Warm vents keep a patch of ground green. Others have found it too. | Geothermal |
| event_greenhouse_lights | Greenhouse Lights | Glass domes glow on the horizon. Their keepers want payment in fuel. | Greenhouse |
| event_toll_gate | Settlement Toll | A barricade of rail cars blocks the line. The settlement wants a passenger. | Settlement |
| event_front_inspection | Front-Class Inspection | The conductor walks the tail with a clipboard. Someone will be reassigned. | Any |
| event_aurora_madness | Aurora Fever | Under the aurora a crewman swears the Ark is calling him. | Any (Aurora) |
| event_derailed_twin | Derailed Twin | Another train lies on its side, its engine still warm. | Rail |
| event_ice_fog_shapes | Shapes in the Fog | Silhouettes walk alongside the train in the ice fog. | Any (IceFog) |
| event_reactor_hum | Reactor Hum | An old atomic plant still ticks the Geiger counter. Salvage is rich. | OldIndustrial |
| event_ark_beacon | The Ark Beacon | A pulse on the long-range set, steady as a heartbeat. The way to the Ark. | ArkApproach |
| event_hail_storm | Hail Barrage | Hailstones dent the roof plates and shatter a window. | Any (Hail) |

## Item (18) — hand cards during expeditions

| Id | Name | Description |
|---|---|---|
| item_ration_block | Protein Ration Block | Grey, dense, filling. Restores hunger. |
| item_hot_stew | Hot Stew | Cooked on the carriage stove. Restores hunger and warmth. |
| item_canned_peaches | Canned Peaches | A pre-war luxury. Restores hunger and morale. |
| item_coal_sack | Sack of Coal | Fuel for the engine or a stove. |
| item_lantern_oil | Lantern Oil | Keeps the dark away for another night. |
| item_bandage_roll | Bandage Roll | Stops bleeding. |
| item_anti_rad_tablets | Anti-Rad Tablets | Clears radiation contamination from one card. |
| item_stim_syringe | Stim Syringe | A burst of stamina, paid for later. |
| item_scrap_metal | Scrap Metal | Crafting and repair material. |
| item_vacuum_tube | Vacuum Tube | Rare. Repairs radios, gauges and old machines. |
| item_rope_coil | Rope Coil | Climbing, hauling, binding. |
| item_fishing_rod | Fishing Rod | Catch food through ice holes. |
| item_seed_packet | Seed Packet | Worth a fortune to greenhouse keepers. |
| item_fuel_canister | Fuel Canister | Burns hot. Also explodes. |
| item_old_map | Pre-War Road Map | Reveals nearby hexes; the roads are long gone. |
| item_whiskey_flask | Whiskey Flask | Warmth now, poor judgement later. |
| item_ration_coupon | Ration Coupon | Front-class scrip. Buys favours from the conductor. |
| item_mascot_figurine | Mascot Figurine | A smiling corporate mascot. Settlements trade well for it. |
| item_fuse_box | Fuse Box | Restores power to one carriage system. |

## Action (12) — played into events, then discarded

| Id | Name | Description |
|---|---|---|
| action_dig_snow | Dig Out | Clear snow from tracks or a buried entrance. |
| action_break_ice | Break the Ice | Free a switch, coupling or door. |
| action_scavenge | Scavenge | Search a location for items. |
| action_negotiate | Negotiate | Try to talk your way through. |
| action_sneak | Sneak Past | Avoid notice in a hostile area. |
| action_barricade | Barricade | Seal a carriage door. |
| action_hotwire | Hotwire | Restart dead machinery. (Mechanic bonus) |
| action_triage | Triage | Treat several wounded at once. (Medic bonus) |
| action_scout_ahead | Scout Ahead | Reveal an event before it triggers. (Pathfinder bonus) |
| action_stand_watch | Stand Watch | Prevent an ambush tonight. (Guard bonus) |
| action_ration_cut | Cut Rations | Save food, lose morale. |
| action_full_steam | Full Steam | Burn extra fuel to outrun danger. |

## Combat (12) — dealt by equipment at the battle table

| Id | Name | Description |
|---|---|---|
| combat_wrench_swing | Wrench Swing | Heavy melee hit. |
| combat_pipe_jab | Pipe Jab | Quick melee hit. |
| combat_rifle_shot | Rifle Shot | Ranged damage; uses ammo. |
| combat_flare_blind | Flare | Blind enemies for a turn. |
| combat_steam_blast | Steam Blast | Vent the boiler at boarders. |
| combat_shove_off | Shove Off | Knock an enemy off the train. |
| combat_brace | Brace | Block incoming damage. |
| combat_molotov | Fuel Bomb | Area fire damage. |
| combat_shield_bash | Hatch Shield Bash | Block, then counter. |
| combat_rally | Rally the Tail | Allies gain an extra attack. |
| combat_sedative_dart | Sedative Dart | Put an animal to sleep. |
| combat_last_stand | Last Stand | Deal double damage while wounded. |

## Equipment (10) — goes to the backpack, adds a character tag

| Id | Name | Description |
|---|---|---|
| equip_fur_parka | Fur-Lined Parka | Reduces heat loss. |
| equip_snow_goggles | Snow Goggles | Ignore Blizzard/Whiteout penalties. |
| equip_geiger_counter | Geiger Counter | Warns of radiation before contamination. |
| equip_wrist_gauge | Wrist Gauge | Pip-sized dial: shows temperature, rads and heading. |
| equip_crampons | Crampons | Safe footing on Ice and Mountain. |
| equip_hunting_rifle | Hunting Rifle | Adds Rifle Shot to combat. |
| equip_big_wrench | Big Wrench | Adds Wrench Swing; repair bonus. |
| equip_med_satchel | Medic Satchel | Extra healing items carried. |
| equip_hatch_shield | Hatch-Door Shield | Adds Shield Bash and Brace. |
| equip_snowshoes | Snowshoes | Move further on Snowfield. |

## Character (10) — NPC / crew tokens

| Id | Name | Description |
|---|---|---|
| char_railway_mechanic | Railway Mechanic | Tail-born. Can fix anything with enough scrap. (Mechanic) |
| char_train_medic | Train Medic | Patched coat, steady hands. (Medic) |
| char_trail_scout | Trail Scout | Reads snow like a map. (Pathfinder) |
| char_brakeman_guard | Brakeman | Holds the gate between classes. (Guard) |
| char_conductor | The Conductor | Front-class authority. Keeps order, keeps the ledger. |
| char_child_firewood | Firewood Child | Small enough to crawl into the vents. |
| char_hooded_stranger | Hooded Stranger | Boarded at a dead station. Won't say where from. |
| char_greenhouse_keeper | Greenhouse Keeper | Trades seeds for fuel, never for people. |
| char_radio_preacher | Radio Preacher | Broadcasts sermons about the Ark from the back car. |
| char_front_heiress | Front-Class Heiress | Has never seen the tail. Has a lot of ration coupons. |

## Location (10) — reveal what a place is

| Id | Name | Description |
|---|---|---|
| loc_signal_station | Signal Station | Lamp-lit switching hut; repair tools inside. |
| loc_frozen_harbour | Frozen Harbour | Trawlers locked in ice; fish and fuel aboard. |
| loc_buried_hospital | Buried Hospital | Medicine, and whatever stayed behind. |
| loc_atomic_diner | Atomic Diner | Chrome booths under the snow; tinned food. |
| loc_mine_headframe | Mine Headframe | Coal below, collapse risk. |
| loc_geothermal_station | Geothermal Station | Warm halls; a settlement claims it. |
| loc_glass_greenhouse | Glass Greenhouse | Fresh food, guarded. |
| loc_collapsed_bridge | Collapsed Bridge | Rail ends in air. Find a way around. |
| loc_vault_depot | Sealed Depot | Steel blast door with a cheerful mascot painted on it. |
| loc_ark_gate | Ark Gate | The final landmark. Everything ends here. |

## Effect (8) — buffs / debuffs

| Id | Name | Description |
|---|---|---|
| effect_frostbite | Frostbite | Lose stamina each turn outside. |
| effect_irradiated | Irradiated | Contaminates carried food. |
| effect_well_fed | Well Fed | Extra stamina this day. |
| effect_hypothermia | Hypothermia | Can't act until warmed. |
| effect_high_morale | High Morale | Actions cost less. |
| effect_cabin_fever | Cabin Fever | Crew squabble; random morale loss. |
| effect_wounded | Wounded | Reduced combat and carry capacity. |
| effect_tail_uprising | Tail Uprising | Front carriages locked until resolved. |
