execute unless score #kgvl kgvl.flow_1b matches ..5 run return 0
execute if score #kgvl kgvl.flow_1b > #kgvl kgvl.flow_18 run return 0
scoreboard players operation #kgvl kgvl.flow_1a = #kgvl kgvl.flow_18
scoreboard players operation #kgvl kgvl.flow_1a += #kgvl kgvl.flow_1b
execute if score #kgvl kgvl.flow_1a = #kgvl kgvl.flow_f run return run function flow_main:18
scoreboard players add #kgvl kgvl.flow_17 1
scoreboard players set #kgvl kgvl.flow_1a 14
scoreboard players operation #kgvl kgvl.flow_1a += #kgvl kgvl.flow_f
execute if score #kgvl kgvl.flow_17 > #kgvl kgvl.flow_1a run return run function flow_main:19
scoreboard players add #kgvl kgvl.flow_1b 1
return run function flow_main:17
