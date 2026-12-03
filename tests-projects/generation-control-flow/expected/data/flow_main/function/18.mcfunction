execute unless score #kgvl kgvl.flow_19 matches ..5 run return 0
execute if score #kgvl kgvl.flow_19 > #kgvl kgvl.flow_16 run return 0
scoreboard players operation #kgvl kgvl.flow_18 = #kgvl kgvl.flow_16
scoreboard players operation #kgvl kgvl.flow_18 += #kgvl kgvl.flow_19
execute if score #kgvl kgvl.flow_18 = #kgvl kgvl.flow_f run return run function flow_main:19
scoreboard players add #kgvl kgvl.flow_15 1
scoreboard players set #kgvl kgvl.flow_18 14
scoreboard players operation #kgvl kgvl.flow_18 += #kgvl kgvl.flow_f
execute if score #kgvl kgvl.flow_15 > #kgvl kgvl.flow_18 run return run function flow_main:1a
scoreboard players add #kgvl kgvl.flow_19 1
return run function flow_main:18
