execute unless score #kgvl kgvl.flow_16 matches ..5 run return 0
scoreboard players operation #kgvl kgvl.flow_18 = #kgvl kgvl.flow_f
scoreboard players remove #kgvl kgvl.flow_18 3
execute if score #kgvl kgvl.flow_16 = #kgvl kgvl.flow_18 run return run function flow_main:17
scoreboard players set #kgvl kgvl.flow_19 0
execute if function flow_main:18 run return 1
execute if score #kgvl kgvl.flow_16 = #kgvl kgvl.flow_f run return 0
scoreboard players add #kgvl kgvl.flow_16 1
return run function flow_main:16
