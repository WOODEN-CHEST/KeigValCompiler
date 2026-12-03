execute unless score #kgvl kgvl.flow_18 matches ..5 run return 0
scoreboard players operation #kgvl kgvl.flow_1a = #kgvl kgvl.flow_f
scoreboard players remove #kgvl kgvl.flow_1a 3
execute if score #kgvl kgvl.flow_18 = #kgvl kgvl.flow_1a run return run function flow_main:16
scoreboard players set #kgvl kgvl.flow_1b 0
execute if function flow_main:17 run return 1
execute if score #kgvl kgvl.flow_18 = #kgvl kgvl.flow_f run return 0
scoreboard players add #kgvl kgvl.flow_18 1
return run function flow_main:15
